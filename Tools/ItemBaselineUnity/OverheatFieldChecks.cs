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
    public static class OverheatFieldChecks
    {
        private const string Heat = "overheated_organ";
        [Serializable] private class Frame
        {
            public int attacks, stacks;
            public float seconds, speedBonus, frontLoss, nearbyLoss, outsideLoss, selfLoss;
            public bool wave;
        }
        [Serializable] private class Trial
        {
            public string name;
            public Vector3 playerPosition;
            public double first, tenth;
            public List<double> attackTimes = new List<double>();
            public List<Frame> frames = new List<Frame>();
        }
        [Serializable] private class Report : HubItemReport
        {
            public float entryHeightAboveTerrain;
            public List<Trial> trials = new List<Trial>();
            public List<string> movementGaps = new List<string>();
        }
        private static int HeatStacks()
        {
            var heat = Get<object>(Get<object>(effects,"timed"),"overheatRuntime");
            return (int)Call(heat,"StacksAt",Time.timeAsDouble);
        }
        private static Report report;
        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("overheatField", report, RunTrials, allowGameView: true);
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
            var keyboard=InputSystem.AddDevice<Keyboard>("OverheatFieldTrial");
            try
            {
                foreach (var name in new[]{"baseline","heat","beam"})
                {
                    bool heat=name!="baseline", beam=name=="beam";
                    Reset(); if(heat)Acquire(Heat);if(beam)Acquire("beam_organ");
                    owner.SpawnAt(lane);owner.FaceDirection(PlayerController.Direction.Right);
                    owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,40);
                    yield return new WaitForSeconds(2.6f);
                    var targets=new List<EnemyController>();
                    foreach(float x in new[]{4.8f,-1.8f,-3.5f})
                    {
                        Vector3 pos=lane+Vector3.right*x;pos.y=biome.GetGroundHeight(pos)+rule.heightOffset;
                        var obj=new GameObject("052 BCell "+x);fixtures.Add(obj);obj.transform.position=pos;
                        var enemy=obj.AddComponent<EnemyController>();
                        enemy.Configure(null,rule,pos,pos,new MonsterBalanceRuntime(rule.monsterDefinition,catalog.difficultyCatalog.Get(GameDifficulty.Normal),catalog.progression,0));
                        enemy.SetAiSuppressed(true);enemy.Stats.SetBaseStat(CharacterStatType.MaxHealth,10000,true);
                        targets.Add(enemy);
                    }
                    yield return new WaitForSeconds(.35f);
                    Equal(biome.GetGroundHeight(lane)+report.entryHeightAboveTerrain,owner.transform.position.y,"native player height");
                    foreach(var e in targets)Equal(biome.GetGroundHeight(e.transform.position),e.transform.position.y,"native target on terrain");
                    owner.Stats.RuntimeStats.SetCurrentHealth(owner.Stats.MaxHealth);
                    float hp=owner.Stats.CurrentHealth;
                    var initial=targets.Select(e=>e.Stats.CurrentHealth).ToArray();
                    Set(attack,"lastAttackTime",float.NegativeInfinity);Set(attack,"lastBasicAttackEventTime",double.NegativeInfinity);
                    string folder=Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath),name);Directory.CreateDirectory(folder);
                    var trial=new Trial{name=name,playerPosition=owner.transform.position};
                    bool pressed=false;int count=0,endFrame=int.MaxValue;
                    double previous=double.NegativeInfinity;
                    var near=new Gate();var far=new Gate();
                    using(targets[1].BindDamageGate(near))using(targets[2].BindDamageGate(far))
                    for(int i=0;i<300 && i<endFrame;i++)
                    {
                        float cooldown=PlayerCombatCalculator.GetBasicAttackCooldown(Get<float>(attack,"attackCooldown"),owner.Stats)*effects.GetAttackCooldownMultiplier();
                        bool next=i>=4 && count<10 && (beam || (!pressed && Time.timeAsDouble+Time.captureDeltaTime>=Get<double>(attack,"lastAttackTime")+cooldown));
                        if(next!=pressed)InputSystem.QueueStateEvent(keyboard,next?new KeyboardState(Key.W):new KeyboardState());
                        pressed=next;
                        yield return null;yield return new WaitForEndOfFrame();
                        double stamp=Get<double>(attack,"lastBasicAttackEventTime");
                        if(stamp>previous)
                        {
                            previous=stamp;trial.attackTimes.Add(stamp);count++;
                            if(count==1)trial.first=stamp;
                            if(count==10){trial.tenth=stamp;endFrame=i+22;}
                        }
                        trial.frames.Add(new Frame{attacks=count, stacks=HeatStacks(),seconds=i*Time.captureDeltaTime,
                            speedBonus=1/effects.GetAttackCooldownMultiplier()-1,frontLoss=initial[0]-targets[0].Stats.CurrentHealth,
                            nearbyLoss=initial[1]-targets[1].Stats.CurrentHealth,outsideLoss=initial[2]-targets[2].Stats.CurrentHealth,
                            selfLoss=hp-owner.Stats.CurrentHealth,wave=GameObject.Find("OverheatExplosionFx")!=null});
                        var image=ScreenCapture.CaptureScreenshotAsTexture();
                        File.WriteAllBytes(Path.Combine(folder,i.ToString("D3")+".jpg"),image.EncodeToJPG(91));UnityEngine.Object.Destroy(image);
                    }
                    Check(count==10,"ten original attacks at native cooldowns");
                    Check(!pressed,"keyboard released");
                    var final=trial.frames.Last();
                    Equal(heat?60:0,final.nearbyLoss,"native 150% side damage");
                    Equal(0,final.outsideLoss,"outside 2.5m horizontal radius");
                    Equal(heat?1:0,final.selfLoss,"actual one HP cost");
                    if(!beam)Equal(400,final.frontLoss,"ten separate forward hits");
                    if(heat)
                    {
                        Check(near.Hits.Count==1 && near.Hits[0].source.EffectId.Contains(Heat) && far.Hits.Count==0,"only one sourced overheat blast");
                        Check(trial.frames.Any(f=>f.wave) && !final.wave,"heat wave visible then expired");
                        Check(trial.frames.Any(f=>f.stacks==9 && Mathf.Abs(f.speedBonus-.54f)<.001f) && final.stacks==0,"9 stacks +54% then reset");
                    }
                    report.trials.Add(trial);
                }

                // Leave the firing key up while actually walking; re-fire just before and just after expiry.
                foreach(int gapFrames in new[]{36,41,43,48,37})
                {
                    Reset(Heat);owner.SpawnAt(lane);owner.FaceDirection(PlayerController.Direction.Right);
                    yield return new WaitForSeconds(gapFrames==37?3f:.8f);
                    Set(attack,"lastAttackTime",float.NegativeInfinity);Set(attack,"lastBasicAttackEventTime",double.NegativeInfinity);
                    Vector3 start=owner.transform.position;double first=0,second=0;bool sawDash=false;
                    for(int i=0;i<=gapFrames+1;i++)
                    {
                        bool fire=i==0 || i==gapFrames;
                        var keys=fire?new KeyboardState(Key.W,Key.RightArrow):new KeyboardState(Key.RightArrow);
                        if(gapFrames==37 && i==5)keys=new KeyboardState(Key.RightArrow,Key.Space);
                        InputSystem.QueueStateEvent(keyboard,keys);
                        yield return null;
                        sawDash |= Get<bool>(owner,"isDashing");
                        if(i==0)first=Get<double>(attack,"lastBasicAttackEventTime");
                        if(i==gapFrames)second=Get<double>(attack,"lastBasicAttackEventTime");
                    }
                    InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                    double gap=second-first;float distance=Vector3.Distance(owner.transform.position,start);
                    int stacks=HeatStacks();
                    Check(double.IsFinite(gap) && Math.Abs(gap-gapFrames/30d)<.005 && distance>.1f,"real reposition and W input gap");
                    Check(stacks==(gap<1.4?2:1),"real W stacks after reposition");
                    if(gapFrames==37)Check(sawDash,"actual dash observed before next attack");
                    report.movementGaps.Add((sawDash?"dash ":"walk ")+gap.ToString("F3",System.Globalization.CultureInfo.InvariantCulture)+"s, "+distance.ToString("F2",System.Globalization.CultureInfo.InvariantCulture)+"m, stacks="+stacks);
                    yield return null;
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
