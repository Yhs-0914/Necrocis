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
    public static class UnstableCoreFieldChecks
    {
        private const string Id = "unstable_core";
        [Serializable] private class Frame
        {
            public float time, ratio, melee, ranged, qDealt, wDealt, shotDamage;
            public int qContacts, wContacts;
            public Color tint;
        }
        [Serializable] private class Contact
        {
            public string attack;
            public double seconds;
            public float damage;
        }
        [Serializable] private class Report : HubItemReport
        {
            public float entryHeightAboveTerrain, initialRoll, crossingShotDamage;
            public double crossingShotLaunchSeconds;
            public List<Frame> frames = new List<Frame>();
            public List<Contact> hits = new List<Contact>();
            public List<float> windowRatios = new List<float>();
        }
        private static Report report;
        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("unstableField", report, RunTrials, allowGameView: true);
        }

        private static IEnumerator RunTrials(PlayerController owner)
        {
            Begin(owner); Reset();
            Time.captureDeltaTime=1f/40;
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
            var keyboard=InputSystem.AddDevice<Keyboard>("UnstableCoreField");
            try
            {
                owner.SpawnAt(lane);owner.FaceDirection(PlayerController.Direction.Right);
                owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,10);
                yield return new WaitForSeconds(2);
                var mouth=FieldMuzzle(owner);
                var targets=new List<EnemyController>();
                foreach(var pos0 in new[]{owner.transform.position+new Vector3(1.45f,0,-1.23f),mouth+Vector3.right*5})
                {
                    var pos=pos0;pos.y=biome.GetGroundHeight(pos)+rule.heightOffset;
                    var obj=new GameObject("057 field BCell");fixtures.Add(obj);
                    var target=obj.AddComponent<EnemyController>();
                    target.Configure(null,rule,pos,pos,new MonsterBalanceRuntime(rule.monsterDefinition,catalog.difficultyCatalog.Get(GameDifficulty.Normal),catalog.progression,0));
                    target.SetAiSuppressed(true);target.Stats.SetBaseStat(CharacterStatType.MaxHealth,10000,true);targets.Add(target);
                }
                yield return new WaitForSeconds(.3f);
                foreach(var e in targets)Check(e.WorldQueries.HasTerrain && Mathf.Abs(e.transform.position.y-biome.GetGroundHeight(e.transform.position))<.003f,"native BCell terrain");
                var before=UnityEngine.Random.state;
                var bindings=new List<IDisposable>();var gates=new[]{new Gate(),new Gate()};
                double start=Time.timeAsDouble;
                try
                {
                    for(int i=0;i<targets.Count;i++)
                    {
                        var g=gates[i];g.Callback=source=>{
                            var hit=g.Hits.Last();
                            report.hits.Add(new Contact{attack=source.EffectId,seconds=hit.time-start,damage=hit.damage});
                        };
                        bindings.Add(targets[i].BindDamageGate(g));
                    }
                    UnityEngine.Random.InitState(570);
                    Acquire(Id);
                    var initial=effects.ReadBasicAttackSummary();report.initialRoll=initial.CurrentRandomMultiplier;
                    Check(initial.RandomMultiplierInitialized,"ratio ready during pickup frame");
                    var folder=Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath),"frames");Directory.CreateDirectory(folder);
                    for(int i=0;i<684;i++)
                    {
                        bool q=i==19 || i==199 || i==599;
                        bool w=i==59 || i==195 || i==239 || i==639;
                        InputSystem.QueueStateEvent(keyboard,q?new KeyboardState(Key.Q):w?new KeyboardState(Key.W):new KeyboardState());
                        yield return null;yield return new WaitForEndOfFrame();
                        var view=attack.ReadBasicAttackDisplay();
                        var overlay=Get<SpriteRenderer>(effects,"unstableCoreOverlay");
                        float ratio=view.Items.CurrentRandomMultiplier;
                        var shot=UnityEngine.Object.FindFirstObjectByType<Projectile>();
                        var frame=new Frame { time=(float)(Time.timeAsDouble-start),ratio=ratio,melee=view.MeleeDamage,ranged=view.RangedDamage,
                            qDealt=gates[0].Hits.Sum(h=>h.damage),wDealt=gates[1].Hits.Sum(h=>h.damage),
                            qContacts=gates[0].Hits.Count,wContacts=gates[1].Hits.Count,tint=overlay.color,
                            shotDamage=shot!=null?Get<float>(shot,"damage"):0 };
                        if(i==195)
                        {
                            Check(shot!=null,"native projectile present on cross-boundary launch");
                            report.crossingShotLaunchSeconds=Time.timeAsDouble-start;report.crossingShotDamage=frame.shotDamage;
                        }
                        report.frames.Add(frame);
                        if(i==0 || report.frames[i-1].ratio!=ratio)report.windowRatios.Add(ratio);
                        if(i%2==0)
                        {
                            var tex=ScreenCapture.CaptureScreenshotAsTexture();
                            File.WriteAllBytes(Path.Combine(folder,(i/2).ToString("D3")+".jpg"),tex.EncodeToJPG(91));UnityEngine.Object.Destroy(tex);
                        }
                    }
                    Check(report.windowRatios.Count==4,"four distinct five-second windows");
                    Check(report.hits.Count==7 && gates[0].Hits.Count==3 && gates[1].Hits.Count==4,"three Q and four W actually landed; per-target contacts "+gates[0].Hits.Count+"/"+gates[1].Hits.Count);
                    foreach(var frame in report.frames)
                    {
                        int index=(int)Math.Floor((frame.time+.00001)/5d);
                        if(Math.Abs(frame.ratio-report.windowRatios[index])>.00001 || Math.Abs(frame.melee-10*frame.ratio)>.00002 || Math.Abs(frame.ranged-frame.melee)>.00002)
                            throw new InvalidOperationException("HUD/window disagrees at "+frame.time);
                        Color expected=Color.Lerp(new Color(.38f,.78f,1,.88f),new Color(1,.22f,.2f,.88f),Mathf.InverseLerp(.7f,1.5f,frame.ratio));
                        if (Mathf.Abs(frame.tint.r-expected.r)>.005f || Mathf.Abs(frame.tint.b-expected.b)>.005f)
                            throw new InvalidOperationException("body tint disagrees at "+frame.time);
                    }
                    Check(report.frames.All(v=>v.ratio>=.7f && v.ratio<=1.5f),"every rendered ratio in approved range");
                    for(int j=0;j<3;j++)Equal(10*report.windowRatios[new[]{0,1,3}[j]],gates[0].Hits[j].damage,"Q "+j);
                    for(int j=0;j<4;j++)Equal(10*report.windowRatios[new[]{0,0,1,3}[j]],gates[1].Hits[j].damage,"W "+j);
                    Check(report.hits.Where(h=>h.attack.Contains("basic/ranged")).Skip(1).First().seconds>5,"previously fired W hits after reroll");
                    Equal(report.crossingShotDamage,gates[1].Hits[1].damage,"flight preserved actual launch damage");
                    Check(report.hits.All(h=>h.seconds<10 || h.seconds>=15),"idle window changes without attacks");
                }
                finally{UnityEngine.Random.state=before;foreach(var binding in bindings)binding.Dispose();}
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
