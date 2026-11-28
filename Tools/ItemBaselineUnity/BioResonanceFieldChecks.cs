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
    public static class BioResonanceFieldChecks
    {
        private const string Id = "bio_resonance";
        [Serializable] private class Frame
        {
            public float seconds, lossA, lossB;
        }
        [Serializable] private class Contact
        {
            public int target;
            public double seconds;
            public bool blocked;
            public float damage;
        }
        [Serializable] private class Report : HubItemReport
        {
            public float entryHeightAboveTerrain;
            public List<Frame> frames = new List<Frame>();
            public List<Contact> hits = new List<Contact>();
        }
        private static Report report;
        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("resField", report, RunTrials, allowGameView: true);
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
            var keyboard=InputSystem.AddDevice<Keyboard>("ResonanceField");
            try
            {
                owner.SpawnAt(lane);owner.FaceDirection(PlayerController.Direction.Right);
                owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,10);
                yield return new WaitForSeconds(2);
                var targets = new List<EnemyController>();
                foreach (var side in new[]{1,-1})
                {
                    var pos=owner.transform.position + Vector3.right*(4.6f*side);
                    pos.y=biome.GetGroundHeight(pos)+rule.heightOffset;
                    var obj=new GameObject("058 field BCell");fixtures.Add(obj);
                    var e=obj.AddComponent<EnemyController>();
                    e.Configure(null,rule,pos,pos,new MonsterBalanceRuntime(rule.monsterDefinition,catalog.difficultyCatalog.Get(GameDifficulty.Normal),catalog.progression,0));
                    e.SetAiSuppressed(true);e.Stats.SetBaseStat(CharacterStatType.MaxHealth,10000,true);targets.Add(e);
                }
                yield return new WaitForSeconds(.35f);
                foreach(var e in targets) Check(e.WorldQueries.HasTerrain && Mathf.Abs(e.transform.position.y-biome.GetGroundHeight(e.transform.position))<.01f,"terrain-bound BCell");
                var gates=new[]{new Gate(),new Gate()};
                var hp=targets.Select(e=>e.Stats.CurrentHealth).ToArray();
                double begin=Time.timeAsDouble;
                using(targets[0].BindDamageGate(gates[0]))using(targets[1].BindDamageGate(gates[1]))
                {
                    for(int j=0;j<2;j++)
                    {
                        int index=j;var g=gates[j];
                        g.Callback=source=>{
                            Check(source.EffectId.Contains("basic/ranged"),"hit came from real W");
                            var hit=g.Hits.Last();
                            report.hits.Add(new Contact{target=index,seconds=hit.time-begin,damage=hit.damage,blocked=g.Block!=DamageBlockReason.None});
                        };
                    }
                    Acquire(Id);
                    var folder=Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath),"frames");Directory.CreateDirectory(folder);
                    int[] attacks={19,53,87,121,155,189,255,325};
                    for(int i=0;i<362;i++)
                    {
                        if(i==51)owner.FaceDirection(PlayerController.Direction.Left);
                        if(i==85)owner.FaceDirection(PlayerController.Direction.Right);
                        if(i==253)gates[0].Block=DamageBlockReason.Immune;
                        if(i==307)gates[0].Block=DamageBlockReason.None;
                        InputSystem.QueueStateEvent(keyboard,Array.IndexOf(attacks,i)>=0?new KeyboardState(Key.W):new KeyboardState());
                        yield return null;yield return new WaitForEndOfFrame();
                        report.frames.Add(new Frame{seconds=(float)(Time.timeAsDouble-begin),lossA=hp[0]-targets[0].Stats.CurrentHealth,lossB=hp[1]-targets[1].Stats.CurrentHealth});
                        if(i%2==0)
                        {
                            var tex=ScreenCapture.CaptureScreenshotAsTexture(); File.WriteAllBytes(Path.Combine(folder,(i/2).ToString("D3")+".jpg"),tex.EncodeToJPG(91));UnityEngine.Object.Destroy(tex);
                        }
                    }
                    Check(report.hits.Select(h=>h.target).SequenceEqual(new[]{0,1,0,0,0,0,0,0}),"native W switched then returned to A");
                    var expectedDamage=new float[]{10,10,10,11,12,13,13,10};
                    for(int j=0;j<expectedDamage.Length;j++)
                        Equal(expectedDamage[j],report.hits[j].damage,"actual per-contact damage "+j);
                    Equal(66,report.frames.Last().lossA,"A HP loss excludes immune contact");
                    Equal(10,report.frames.Last().lossB,"B HP loss");
                    Check(report.hits[6].blocked && report.hits.Count(h=>h.blocked)==1,"one controlled immune contact");
                    Check(report.hits[7].seconds-report.hits[5].seconds>3 && report.hits[7].seconds-report.hits[6].seconds<3,"last attack crosses three seconds since last accepted strike");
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
