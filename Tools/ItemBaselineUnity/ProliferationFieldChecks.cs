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
    public static class ProliferationFieldChecks
    {
        [Serializable] private sealed class Frame
        {
            public float loss;
            public bool originalShot, extraShot, channel, extraBeam;
            public string pose;
        }
        [Serializable] private sealed class Trial
        {
            public string name;
            public int attempts, originalHits, extraHits;
            public double firstHit, extraHit;
            public Vector3 playerPosition, targetPosition;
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
            HubItemPlayMode.Run("proliferationField", report, RunTrials, allowGameView: true);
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
            var keyboard=InputSystem.AddDevice<Keyboard>("ProliferationFieldTrial");
            try
            {
                foreach (string name in new[] { "basic", "repeat", "beam", "channel" })
                {
                    bool beam = name=="beam" || name=="channel";
                    bool equipped = name!="basic";
                    bool captured = false;
                    for (int attempt=1; attempt<=36 && !captured; attempt++)
                    {
                        Reset();
                        if (equipped) Acquire("cell_proliferation");
                        if (beam) Acquire("beam_organ");
                        Equal(.25f,Get<float>(effects,"cellProliferationChance"),"native chance during filming");
                        owner.SpawnAt(lane);
                        owner.FaceDirection(PlayerController.Direction.Right);
                        owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower,40);
                        yield return new WaitForSeconds(2.5f);
                        var pos=lane+Vector3.right*4.5f;
                        pos.y=biome.GetGroundHeight(pos)+rule.heightOffset;
                        var obj=new GameObject("050 field BCell");fixtures.Add(obj);obj.transform.position=pos;
                        var target=obj.AddComponent<EnemyController>();
                        target.Configure(null,rule,pos,pos,new MonsterBalanceRuntime(rule.monsterDefinition,
                            catalog.difficultyCatalog.Get(GameDifficulty.Normal),catalog.progression,0));
                        target.SetAiSuppressed(true);
                        target.Stats.SetBaseStat(CharacterStatType.MaxHealth,10000,true);
                        yield return new WaitForSeconds(.35f);
                        var trial=new Trial{name=name,attempts=attempt,playerPosition=owner.transform.position,targetPosition=target.transform.position};
                        Equal(biome.GetGroundHeight(lane)+report.entryHeightAboveTerrain,owner.transform.position.y,"native player height");
                        Equal(biome.GetGroundHeight(pos),target.transform.position.y,"native target height");
                        Set(attack,"lastAttackTime",float.NegativeInfinity);Set(attack,"lastBasicAttackEventTime",double.NegativeInfinity);
                        var g=new Gate();float initial=target.Stats.CurrentHealth;
                        var pictures=new List<byte[]>();
                        int release=name=="channel"?42:7;
                        int samples=release+29;
                        using(target.BindDamageGate(g))
                        {
                            for(int i=0;i<samples;i++)
                            {
                                if(i==3)InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));
                                if(i==release)InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                                yield return null; yield return new WaitForEndOfFrame();
                                var shots=UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
                                var frame=new Frame{loss=initial-target.Stats.CurrentHealth,pose=owner.CurrentVisualSprite.name,
                                    channel=Get<bool>(attack,"sustainedBeamActive")};
                                foreach(var p in shots)
                                {
                                    if(Get<HealthEffectSource>(p,"damageSource").EffectId.Contains("cell_proliferation"))frame.extraShot=true;
                                    else frame.originalShot=true;
                                }
                                frame.extraBeam=UnityEngine.Object.FindObjectsByType<LineRenderer>(FindObjectsSortMode.None)
                                    .Any(l=>l.enabled && l.GetComponent("PlayerBeamVisual")!=null && l.TryGetComponent<RuntimePoolAutoReturn>(out var timer) && timer.enabled);
                                trial.frames.Add(frame);
                                var image=ScreenCapture.CaptureScreenshotAsTexture();
                                pictures.Add(image.EncodeToJPG(94));UnityEngine.Object.Destroy(image);
                            }
                        }
                        var originalHits=g.Hits.Where(h=>!h.source.EffectId.Contains("cell_proliferation")).ToArray();
                        var extras=g.Hits.Where(h=>h.source.EffectId.Contains("cell_proliferation")).ToArray();
                        Check(originalHits.Length==(name=="channel"?6:1),"correct real W/held-pulse count");
                        Check(originalHits.All(h=>h.damage==(beam?10:40)),"actual source-tagged original damage");
                        if (equipped && extras.Length==0) continue;
                        Check(extras.Length<=originalHits.Length && extras.All(h=>h.damage==(beam?7:28)),"extra hits use 70%");
                        if(!equipped)Check(extras.Length==0,"baseline no extra attack");
                        trial.originalHits=originalHits.Length;trial.extraHits=extras.Length;
                        trial.firstHit=originalHits[0].time;trial.extraHit=extras.Length>0?extras[0].time:0;
                        if (equipped && name!="channel")
                        {
                            double delay=trial.extraHit-trial.firstHit;
                            Check(delay>=.499 && delay<=.57,"actual direct hit separation "+delay);
                            Check(trial.frames.Any(f=>beam?f.extraBeam:f.extraShot),"extra attack is visible");
                        }
                        Equal((beam?10:40)*originalHits.Length+(beam?7:28)*extras.Length,trial.frames.Last().loss,"actual final target HP");
                        if(name=="channel")
                        {
                            Check(trial.frames.Skip(9).Take(release-9).All(f=>f.channel && f.pose=="Channel_Right_3"),"channel holds dedicated directional pose across damage pulses");
                            Check(!trial.frames.Last().channel && !trial.frames.Last().pose.StartsWith("Channel_"),"channel released to idle");
                        }
                        string folder=Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath),name);
                        Directory.CreateDirectory(folder);
                        for(int i=0;i<pictures.Count;i++)File.WriteAllBytes(Path.Combine(folder,i.ToString("D3")+".jpg"),pictures[i]);
                        report.trials.Add(trial);captured=true;
                    }
                    Check(captured,"recorded ordinary RNG success for "+name);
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
