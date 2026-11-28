using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Necrocis;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class MuscleSpasmFieldChecks
    {
        private const string Id = "muscle_spasm";
        [Serializable] private class Frame
        {
            public float seconds, slashSize;
            public int swings;
            public float[] hpLost;
        }
        [Serializable] private class Trial
        {
            public string name;
            public Vector3 playerPosition;
            public float qInterval, wInterval, slashSize, slashCenter;
            public List<Vector3> targetPositions = new List<Vector3>();
            public List<Vector2> screenCenters = new List<Vector2>();
            public List<double> times = new List<double>();
            public List<float> edgeDistances = new List<float>();
            public List<Frame> frames = new List<Frame>();
        }
        [Serializable] private class Report : HubItemReport
        {
            public float entryHeightAboveTerrain;
            public List<Trial> trials = new List<Trial>();
        }
        private static Report report;
        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("spasmField", report, RunTrials, allowGameView: true);
        }

        private static IEnumerator RunTrials(PlayerController owner)
        {
            Begin(owner); Reset();
            Time.captureDeltaTime=1f/160;
            var portal=UnityEngine.Object.FindObjectsByType<HubBiomePortal>(FindObjectsSortMode.None).First(p=>p.IsActive && p.TargetBiome==BiomeType.Intestine);
            portal.TryEnterPortal(owner.gameObject);
            while(SceneManager.GetActiveScene().name!=SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading) yield return null;
            for(int i=0;i<60;i++) yield return null;
            var biome=BiomeManager.Active;
            var entry=owner.transform.position;
            report.entryHeightAboveTerrain=entry.y-biome.GetGroundHeight(entry);
            var lane=FindFlatFieldLane(biome,entry,report.entryHeightAboveTerrain, -10, 10);
            foreach(var s in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None)) s.enabled=false;
            foreach(var s in UnityEngine.Object.FindObjectsByType<BiomeEliteFieldSpawner>(FindObjectsSortMode.None)) s.enabled=false;
            foreach(var h in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None)) h.enabled=false;
            foreach(var e in EnemyController.ActiveEnemyControllers.ToArray()) if(e!=null)e.gameObject.SetActive(false);
            var rule=AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset").GetEnemySpawnRules().First(r=>r.name=="BCell");
            var catalog=Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            var camera=DontStarveCamera.GetActiveCamera();
            camera.orthographicSize=7.5f;
            var original=InputSystem.settings;
            var settings=UnityEngine.Object.Instantiate(original);
            settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings=settings;
            var keyboard=InputSystem.AddDevice<Keyboard>("SpasmField");
            try
            {
                foreach (bool equipped in new[]{false,true})
                {
                    Reset();
                    if (equipped) Acquire(Id);
                    owner.SpawnAt(lane);
                    owner.FaceDirection(PlayerController.Direction.Right);
                    owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,10);
                    owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackRange,1);
                    owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackSpeed,1);
                    yield return new WaitForSeconds(2f);
                    var trial = new Trial { name=equipped ? "equipped":"baseline", playerPosition=owner.transform.position,
                        qInterval=attack.ReadBasicAttackDisplay().MeleeInterval, wInterval=attack.ReadBasicAttackDisplay().RangedInterval };
                    var targets=new List<EnemyController>();
                    for(int index=0;index<4;index++)
                    {
                        // Define distances at the BCell's receiving surface, independently of the Q calculation.
                        var delta = new[]{new Vector3(1.15f,0,-.55f),new Vector3(3.42f,0,1f),
                            new Vector3(1.2f,0,-1.73f),new Vector3(3.50f,0,-.92f)}[index];
                        var pos=owner.transform.position+delta;pos.y=biome.GetGroundHeight(pos)+rule.heightOffset;
                        var obj=new GameObject("056 field BCell "+index);fixtures.Add(obj);
                        var target=obj.AddComponent<EnemyController>();
                        var balance=new MonsterBalanceRuntime(rule.monsterDefinition,catalog.difficultyCatalog.Get(GameDifficulty.Normal),catalog.progression,0);
                        target.Configure(null,rule,pos,pos,balance);target.SetAiSuppressed(true);
                        target.Stats.SetBaseStat(CharacterStatType.MaxHealth,10000,true);
                        Physics.SyncTransforms();
                        var bounds=CombatHitGeometry.EnemyBodyBounds(target);
                        Vector3 align=index==2 ? Vector3.forward*(pos.z-bounds.max.z) : Vector3.right*(pos.x-bounds.min.x);
                        target.transform.position+=align;
                        targets.Add(target);
                    }
                    yield return new WaitForSeconds(.35f);
                    var probes=new List<Gate>();var bindings=new List<IDisposable>();
                    var hp=targets.Select(e=>e.Stats.CurrentHealth).ToArray();
                    double began=Time.timeAsDouble;
                    try
                    {
                        for (int j=0;j<targets.Count;j++)
                        {
                            var e=targets[j];int index=j;
                            Check(e.WorldQueries.HasTerrain,"native biome target");
                            var bounds=CombatHitGeometry.EnemyBodyBounds(e);
                            trial.edgeDistances.Add(index==2?owner.transform.position.z-bounds.max.z:bounds.min.x-owner.transform.position.x);
                            trial.targetPositions.Add(e.transform.position);
                            var body=e.GetComponentsInChildren<SpriteRenderer>().First(sr=>sr.sprite!=null);
                            var pixel=camera.WorldToScreenPoint(body.bounds.center);
                            trial.screenCenters.Add(new Vector2(pixel.x,Screen.height-pixel.y));
                            var g=new Gate();probes.Add(g);bindings.Add(e.BindDamageGate(g));
                            if(j==0)g.Callback=source=>{if(source.EffectId.Contains("basic/melee"))trial.times.Add(Time.timeAsDouble-began);};
                        }
                        var folder=Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath),trial.name);Directory.CreateDirectory(folder);
                        Set(attack,"lastMeleeTime",double.NegativeInfinity);
                        for(int i=0;i<480;i++)
                        {
                            bool press=i>=24 && i%2==0;
                            InputSystem.QueueStateEvent(keyboard,press?new KeyboardState(Key.Q):new KeyboardState());
                            yield return null;yield return new WaitForEndOfFrame();
                            var visual=UnityEngine.Object.FindFirstObjectByType<BasicMeleeSlashVisual>();
                            float size=0;
                            if(visual!=null)
                            {
                                var sr=visual.GetComponent<SpriteRenderer>();
                                if(sr.enabled && sr.sprite!=null)
                                {
                                    size=visual.transform.lossyScale.x*Mathf.Max(sr.sprite.bounds.size.x,sr.sprite.bounds.size.y);
                                    if(trial.slashSize==0){trial.slashSize=size;trial.slashCenter=Vector3.Dot(visual.transform.position-owner.transform.position,Vector3.right);}
                                }
                            }
                            if(i%4==0)
                            {
                                trial.frames.Add(new Frame{seconds=(float)(Time.timeAsDouble-began),swings=trial.times.Count,slashSize=size,
                                    hpLost=targets.Select((e,j)=>hp[j]-e.Stats.CurrentHealth).ToArray()});
                                var image=ScreenCapture.CaptureScreenshotAsTexture();
                                File.WriteAllBytes(Path.Combine(folder,(i/4).ToString("D3")+".jpg"),image.EncodeToJPG(92));UnityEngine.Object.Destroy(image);
                            }
                        }
                        Check(trial.times.Count>=4,"native repeated Q actually lands");
                        for(int j=1;j<trial.times.Count;j++)
                            Check(Math.Abs(trial.times[j]-trial.times[j-1]-trial.qInterval)<.0001,"measured interval between real Q hits");
                        for(int j=0;j<4;j++)
                        {
                            int expected=j==0 || equipped && j<3 ? trial.times.Count : 0;
                            Check(probes[j].Hits.Count==expected && probes[j].Hits.All(h=>Mathf.Abs(h.damage-10)<.0002f),"recipient "+j+" contacts "+probes[j].Hits.Count+" expected "+expected);
                            Equal(expected*10,trial.frames.Last().hpLost[j],"actual BCell HP loss");
                        }
                        Equal(equipped?1.7f:1,trial.slashCenter,"native slash forward offset");
                        Equal(equipped?3.23f:1.90f,trial.slashSize,"actual sprite drawn scale");
                        Check(Mathf.Abs(owner.transform.position.y-biome.GetGroundHeight(owner.transform.position)-report.entryHeightAboveTerrain)<.01f,"native terrain height");
                        report.trials.Add(trial);
                    }
                    finally {foreach(var binding in bindings)binding.Dispose();InputSystem.QueueStateEvent(keyboard,new KeyboardState());}
                }
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);InputSystem.settings=original;UnityEngine.Object.Destroy(settings);
            }
            Reset();SceneLoader.Instance.ReturnToHub();
            while(SceneManager.GetActiveScene().name!=SceneLoader.SCENE_HUB || SceneLoader.Instance.IsLoading)yield return null;
        }
    }
}
