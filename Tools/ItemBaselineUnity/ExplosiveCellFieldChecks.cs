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
    public static class ExplosiveCellFieldChecks
    {
        [Serializable] private sealed class Frame
        {
            public float directLoss, nearbyLoss, distantLoss;
            public bool showsBurst;
        }

        [Serializable] private sealed class Trial
        {
            public string name, burstTexture;
            public int peakDropCount;
            public float farthestDrop;
            public Vector3 playerPosition, primary, nearby, distant;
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
            HubItemPlayMode.Run("blastField", report, RunTrials, allowGameView: true);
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
            var keyboard=InputSystem.AddDevice<Keyboard>("ExplosiveCellFieldTrial");
            try
            {
                foreach (string name in new[] { "baseline", "explosion", "beam" })
                {
                    bool explosive = name != "baseline", beam = name == "beam";
                    Reset();
                    if (explosive) Acquire("explosive_blood_cell");
                    if (beam) Acquire("beam_organ");
                    Check(inv.AcquiredItems.Count == (beam ? 2 : explosive ? 1 : 0), "only shown items equipped");
                    owner.SpawnAt(lane);
                    owner.FaceDirection(PlayerController.Direction.Right);
                    owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 40);
                    yield return new WaitForSeconds(2.5f);
                    var trial = new Trial { name = name, playerPosition = owner.transform.position };
                    var targets = new List<EnemyController>();
                    foreach (var offset in new[] { new Vector3(5,0,0), new Vector3(5,0,1.8f), new Vector3(8,0,2.1f) })
                    {
                        Vector3 position = lane + offset;
                        position.y = biome.GetGroundHeight(position) + rule.heightOffset;
                        var obj = new GameObject("049 field BCell " + targets.Count);
                        fixtures.Add(obj);
                        obj.transform.position = position;
                        var actor = obj.AddComponent<EnemyController>();
                        var balance = new MonsterBalanceRuntime(rule.monsterDefinition, catalog.difficultyCatalog.Get(GameDifficulty.Normal), catalog.progression, 0);
                        actor.Configure(null, rule, position, position, balance);
                        actor.SetAiSuppressed(true);
                        actor.Stats.SetBaseStat(CharacterStatType.MaxHealth, 10000, true);
                        targets.Add(actor);
                    }
                    yield return new WaitForSeconds(.35f);
                    Equal(biome.GetGroundHeight(lane) + report.entryHeightAboveTerrain, owner.transform.position.y, "player at actual entry height");
                    foreach (var e in targets)
                    {
                        Check(e.WorldQueries != null && e.WorldQueries.HasTerrain, "BCell bound to campaign terrain");
                        Equal(biome.GetGroundHeight(e.transform.position), e.transform.position.y, "BCell stands on ground");
                    }
                    trial.primary = targets[0].transform.position;
                    trial.nearby = targets[1].transform.position;
                    trial.distant = targets[2].transform.position;
                    var hp = targets.Select(t => t.Stats.CurrentHealth).ToArray();
                    Set(attack, "lastAttackTime", float.NegativeInfinity);
                    string folder = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), name);
                    Directory.CreateDirectory(folder);
                    bool held = beam && Environment.GetCommandLineArgs().Contains("-holdBlastBeam");
                    var particles = new ParticleSystem.Particle[16];
                    for (int i = 0; i < 44; i++)
                    {
                        if (i == 4) InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                        if (i == (held ? 28 : 7)) InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        var burst = GameObject.Find("ExplosiveBloodCellFx");
                        var spray = burst != null ? burst.GetComponent<ParticleSystem>() : null;
                        int count = spray != null ? spray.GetParticles(particles) : 0;
                        if (count > 0)
                        {
                            trial.burstTexture = spray.GetComponent<ParticleSystemRenderer>().sharedMaterial.mainTexture.name;
                            trial.peakDropCount = Mathf.Max(trial.peakDropCount, count);
                            for (int j = 0; j < count; j++)
                                trial.farthestDrop = Mathf.Max(trial.farthestDrop, particles[j].position.magnitude);
                        }
                        trial.frames.Add(new Frame {
                            directLoss = hp[0] - targets[0].Stats.CurrentHealth,
                            nearbyLoss = hp[1] - targets[1].Stats.CurrentHealth,
                            distantLoss = hp[2] - targets[2].Stats.CurrentHealth,
                            showsBurst = count > 0
                        });
                        var image = ScreenCapture.CaptureScreenshotAsTexture();
                        File.WriteAllBytes(Path.Combine(folder, i.ToString("D3") + ".jpg"), image.EncodeToJPG(94));
                        UnityEngine.Object.Destroy(image);
                    }
                    report.trials.Add(trial);
                    float expected = held ? 28 : beam ? 7 : explosive ? 28 : 40;
                    Equal(expected, trial.frames.Last().directLoss, "actual direct HP loss");
                    Equal(explosive ? expected : 0, trial.frames.Last().nearbyLoss, "actual splash-only HP loss");
                    Equal(0, trial.frames.Last().distantLoss, "outside radius");
                    Check(trial.frames.Any(f => f.showsBurst) == explosive, "burst visible on explosive attacks");
                    if (explosive)
                    {
                        int impactFrames = 0;
                        float lastLoss = 0;
                        foreach (var frame in trial.frames)
                        {
                            if (frame.directLoss > lastLoss)
                            {
                                Check(frame.showsBurst, "visible burst on the actual damage frame");
                                impactFrames++;
                            }
                            lastLoss = frame.directLoss;
                        }
                        Check(impactFrames == (held ? 4 : 1), "expected number of visible impacts");
                        Check(trial.peakDropCount == 7 && trial.farthestDrop > .65f, "seven moving blood drops spread out");
                    }
                    Check(!trial.frames.Last().showsBurst, "burst expires");
                }
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings = original;
                UnityEngine.Object.Destroy(settings);
            }
            Reset();
            SceneLoader.Instance.ReturnToHub();
            while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_HUB || SceneLoader.Instance.IsLoading) yield return null;
        }
    }
}
