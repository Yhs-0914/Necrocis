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
    public static class RampageFieldChecks
    {
        private const string Id = "rampage_bloodflow";
        [Serializable] private class Frame
        {
            public int index, stacks;
            public string input;
            public float time, walk, rest, melee, ranged, x, qLanded, wLanded;
        }
        [Serializable] private class Report : HubItemReport
        {
            public float entryHeightAboveTerrain, qHit, wHit;
            public List<Frame> frames = new List<Frame>();
            public List<Frame> transitions = new List<Frame>();
        }
        private static Report report;
        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("bloodField", report, RunTrials, allowGameView: true);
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
            var keyboard=InputSystem.AddDevice<Keyboard>("BloodflowField");
            try
            {
                owner.SpawnAt(lane);
                owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,10);
                owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.MoveSpeed,4);
                yield return new WaitForSeconds(2.0f);
                Acquire(Id);
                var folder = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath),"frames");
                Directory.CreateDirectory(folder);
                var targetSet = new List<EnemyController>();
                var contacts = new List<Gate>();
                var bindings = new List<IDisposable>();
                int previousStacks = 0;
                try
                {
                    for(int i=0;i<1290;i++)
                    {
                        // Five seconds of walking, a pause, then enough walking to earn all three stacks.
                        bool walking = i<150 || i>=210 && i<310 || i>=352 && i<842 || i>=912 && i<925;
                        bool q=i==853, w=i==888;
                        bool right=i%72<36;
                        var keys=walking ? new KeyboardState(right ? Key.RightArrow : Key.LeftArrow)
                            : q ? new KeyboardState(Key.Q) : w ? new KeyboardState(Key.W) : new KeyboardState();
                        if (i==849)
                        {
                            owner.FaceDirection(PlayerController.Direction.Right);
                            foreach(float x in new[]{1.4f,5.3f})
                            {
                                var pos=owner.transform.position+Vector3.right*x;
                                pos.y=biome.GetGroundHeight(pos)+rule.heightOffset;
                                var obj=new GameObject("055 field BCell"); fixtures.Add(obj);
                                var target=obj.AddComponent<EnemyController>();
                                target.Configure(null,rule,pos,pos,new MonsterBalanceRuntime(rule.monsterDefinition,catalog.difficultyCatalog.Get(GameDifficulty.Normal),catalog.progression,0));
                                target.SetAiSuppressed(true);target.Stats.SetBaseStat(CharacterStatType.MaxHealth,500,true);
                                targetSet.Add(target);
                                var gate=new Gate(); contacts.Add(gate);bindings.Add(target.BindDamageGate(gate));
                            }
                            Physics.SyncTransforms();
                        }
                        if (i==870) targetSet[0].gameObject.SetActive(false);
                        InputSystem.QueueStateEvent(keyboard,keys);
                        yield return null;yield return new WaitForEndOfFrame();
                        var saved=inv.CaptureSavedItems().Single(s=>s.itemId==Id);
                        var display=attack.ReadBasicAttackDisplay();
                        var frame=new Frame{index=i,time=(i+1)/30f,input=q?"Q":w?"W":walking?"walk":"rest",
                            stacks=saved.rampageStacks, walk=saved.rampageWalkSeconds,rest=saved.rampageRestSeconds,
                            melee=display.MeleeDamage,ranged=display.RangedDamage,x=owner.transform.position.x-lane.x,
                            qLanded=contacts.Count==2?contacts[0].Hits.Where(hit=>hit.source.EffectId.Contains("basic/melee")).Sum(hit=>hit.damage):0,
                            wLanded=contacts.Count==2?contacts[1].Hits.Where(hit=>hit.source.EffectId.Contains("basic/ranged")).Sum(hit=>hit.damage):0};
                        report.frames.Add(frame);
                        if(previousStacks!=frame.stacks){report.transitions.Add(frame);previousStacks=frame.stacks;}
                        if(i%2==0)
                        {
                            var image=ScreenCapture.CaptureScreenshotAsTexture();
                            File.WriteAllBytes(Path.Combine(folder,(i/2).ToString("D3")+".jpg"),image.EncodeToJPG(88));
                            UnityEngine.Object.Destroy(image);
                        }
                    }
                    var steps=report.transitions.Select(frame=>frame.stacks).ToArray();
                    Check(steps.SequenceEqual(new[]{1,2,3,2,1,0}),"real walk and stop thresholds in both directions: "+string.Join(",",steps));
                    var firstStop=report.frames[170];var endStop=report.frames[208];
                    Check(firstStop.walk>4.85f && firstStop.walk<5.15f && Mathf.Abs(firstStop.walk-endStop.walk)<.001f,"partial walk held at zero stacks through actual rest");
                    Check(report.frames[910].rest>2 && report.frames[930].rest<.4f,"walking at cap resets pending decay");
                    Check(report.frames[853].stacks==3 && report.frames[888].stacks==3,"max stacks at both inputs");
                    report.qHit=contacts[0].Hits.Single(h=>h.source.EffectId.Contains("basic/melee")).damage;
                    report.wHit=contacts[1].Hits.Single(h=>h.source.EffectId.Contains("basic/ranged")).damage;
                    Equal(10.75f,report.qHit,"native Q accepted damage");Equal(10.75f,report.wHit,"native W accepted damage");
                    Check(report.frames.All(frame=>Mathf.Abs(frame.melee-10-.25f*frame.stacks)<.0001f
                        && Mathf.Abs(frame.ranged-frame.melee)<.0001f),"display consistent throughout walk/stop");
                    Check(Mathf.Abs(owner.transform.position.y-biome.GetGroundHeight(owner.transform.position)-report.entryHeightAboveTerrain)<.01f,"moving player retained native terrain-relative height within 1cm");
                }
                finally { foreach(var binding in bindings)binding.Dispose(); }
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
