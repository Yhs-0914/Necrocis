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
    public static class HypertrophyFieldChecks
    {
        private const string SizeItem = "hypertrophy_cell";
        [Serializable] private sealed class Frame
        {
            public bool flying;
            public Vector2 position, screen;
            public float hp;
        }
        [Serializable] private sealed class Trial
        {
            public string name, sprite;
            public bool equipped;
            public float radius, budget, width, hpLost, endDistance;
            public int hits;
            public Vector3 mouth, target, boxSize;
            public List<Frame> frames = new List<Frame>();
        }
        [Serializable] private sealed class Report : HubItemReport
        {
            public float entryHeightAboveTerrain;
            public List<Trial> trials = new List<Trial>();
        }
        private static Report report;
        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("sizeField",report,RunTrials,allowGameView:true);
        }

        private static IEnumerator RunTrials(PlayerController owner)
        {
            Begin(owner); Reset();
            Time.captureDeltaTime=1f/30;
            var portal=UnityEngine.Object.FindObjectsByType<HubBiomePortal>(FindObjectsSortMode.None).First(p=>p.IsActive && p.TargetBiome==BiomeType.Intestine);
            portal.TryEnterPortal(owner.gameObject);
            while(SceneManager.GetActiveScene().name!=SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading) yield return null;
            for(int i=0;i<60;i++) yield return null;
            var biome=BiomeManager.Active;
            var entry=owner.transform.position;
            report.entryHeightAboveTerrain=entry.y-biome.GetGroundHeight(entry);
            var lane=FindFlatFieldLane(biome,entry,report.entryHeightAboveTerrain);
            foreach(var s in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None)) s.enabled=false;
            foreach(var s in UnityEngine.Object.FindObjectsByType<BiomeEliteFieldSpawner>(FindObjectsSortMode.None)) s.enabled=false;
            foreach(var h in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None)) h.enabled=false;
            foreach(var e in EnemyController.ActiveEnemyControllers.ToArray()) if(e!=null)e.gameObject.SetActive(false);
            var rule=AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset").GetEnemySpawnRules().First(r=>r.name=="BCell");
            var catalog=Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            var camera=DontStarveCamera.GetActiveCamera();
            camera.orthographicSize=7.5f;
            bool capture=Environment.GetCommandLineArgs().Contains("-captureSize");
            var original=InputSystem.settings;
            var settings=UnityEngine.Object.Instantiate(original);
            settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings=settings;
            var keyboard=InputSystem.AddDevice<Keyboard>("SizeTrial");
            try
            {
                foreach (var name in new[]{"front","edge","range","empty"})
                foreach (var equipped in new[]{false,true})
                {
                    Reset(equipped?new[]{SizeItem}:Array.Empty<string>());
                    owner.SpawnAt(lane);
                    owner.FaceDirection(PlayerController.Direction.Right);
                    owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,4);
                    yield return new WaitForSeconds(2.5f);
                    var mouth=FieldMuzzle(owner);
                    var dest=mouth+new Vector3(name=="range"?9.65f:5f,0,name=="edge"?1.27f:name=="empty"?3f:0f);
                    dest.y=biome.GetGroundHeight(dest)+rule.heightOffset;
                    var obj=new GameObject("Size test BCell");fixtures.Add(obj);obj.transform.position=dest;
                    var target=obj.AddComponent<EnemyController>();
                    var balance=new MonsterBalanceRuntime(rule.monsterDefinition,catalog.difficultyCatalog.Get(GameDifficulty.Normal),catalog.progression,0);
                    target.Configure(null,rule,dest,dest,balance);target.SetAiSuppressed(true);
                    target.Stats.SetBaseStat(CharacterStatType.MaxHealth,10000,true);
                    var trial=new Trial{name=name,equipped=equipped,mouth=mouth};
                    target.DamageAccepted+=_=>trial.hits++;
                    yield return new WaitForSeconds(.35f);
                    Check(target.WorldQueries!=null && target.WorldQueries.HasTerrain,"native terrain-bound BCell");
                    Equal(biome.GetGroundHeight(owner.transform.position)+report.entryHeightAboveTerrain,owner.transform.position.y,"native player height");
                    Equal(biome.GetGroundHeight(dest),target.transform.position.y,"native BCell height");
                    trial.target=target.transform.position;trial.boxSize=target.GetComponent<BoxCollider>().bounds.size;
                    var hp=target.Stats.CurrentHealth;
                    Set(attack,"lastAttackTime",float.NegativeInfinity);
                    Projectile shot=null;
                    string folder=Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath),name+(equipped?"-on":"-off"));
                    if(capture && name!="empty") Directory.CreateDirectory(folder);
                    for(int i=0;i<32;i++)
                    {
                        if(i==4)InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));
                        if(i==7)InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                        yield return null;
                        if(capture)yield return new WaitForEndOfFrame();
                        if(shot==null)
                        {
                            shot=UnityEngine.Object.FindFirstObjectByType<Projectile>();
                            if(shot!=null)
                            {
                                var sr=shot.GetComponentInChildren<SpriteRenderer>();
                                trial.sprite=sr.sprite.name;
                                trial.radius=(float)Call(shot,"GetScaledHitCheckRadius");
                                trial.budget=Get<float>(shot,"pulseRangeBudget");
                                trial.width=sr.bounds.size.x;
                                Check(Vector3.Distance(shot.transform.position,mouth)<.01f,"actual W starts at calibrated mouth");
                            }
                        }
                        var pos=shot!=null?shot.transform.position:mouth;
                        var px=camera.WorldToScreenPoint(pos);
                        trial.frames.Add(new Frame{flying=shot!=null && shot.gameObject.activeInHierarchy,position=new Vector2(pos.x-mouth.x,pos.z-mouth.z),screen=new Vector2(px.x,Screen.height-px.y),hp=target.Stats.CurrentHealth});
                        if(capture && name!="empty")
                        {
                            var image=ScreenCapture.CaptureScreenshotAsTexture();
                            File.WriteAllBytes(Path.Combine(folder,i.ToString("D3")+".jpg"),image.EncodeToJPG(94));
                            UnityEngine.Object.Destroy(image);
                        }
                    }
                    Check(shot!=null && !shot.gameObject.activeSelf,"shot ended");
                    trial.hpLost=hp-target.Stats.CurrentHealth;
                    trial.endDistance=Vector3.Distance(mouth,shot.transform.position);
                    bool hit=name=="front" || equipped && (name=="edge" || name=="range");
                    Check(trial.hits==(hit?1:0) && trial.hpLost==(hit?4:0),"contact / HP "+name+" "+equipped+" hits="+trial.hits);
                    Equal((equipped?.841f:.58f)*1.06f,trial.radius,"horizontal radius");
                    if(name=="empty")Check(Mathf.Abs(trial.endDistance-(equipped?10:8))<.002f,"observed actual full travel "+trial.endDistance);
                    report.trials.Add(trial);
                }
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);InputSystem.settings=original;UnityEngine.Object.Destroy(settings);
            }
            Reset();
            SceneLoader.Instance.ReturnToHub();
            while(SceneManager.GetActiveScene().name!=SceneLoader.SCENE_HUB || SceneLoader.Instance.IsLoading)yield return null;
        }
    }
}
