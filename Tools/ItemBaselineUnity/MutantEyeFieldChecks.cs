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
    public static class MutantEyeFieldChecks
    {
        private const string Eye = "mutant_eye";
        [Serializable] private sealed class Frame
        {
            public int shot;
            public float angle, hpLost;
        }
        [Serializable] private sealed class Trial
        {
            public string name;
            public Vector3 mouth, target;
            public List<float> angles = new List<float>();
            public List<float> hitDamage = new List<float>();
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
            HubItemPlayMode.Run("eyeField",report,RunTrials,allowGameView:true);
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

            var original=InputSystem.settings;
            var settings=UnityEngine.Object.Instantiate(original);
            settings.backgroundBehavior=InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode=InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings=settings;
            var keyboard=InputSystem.AddDevice<Keyboard>("MutantEyeField");
            try
            {
                foreach (var name in new[] { "baseline", "eye", "cores", "beam", "guided" })
                {
                    Reset();
                    bool beam = name == "beam" || name == "guided";
                    if (name != "baseline") Acquire(Eye);
                    if (beam) Acquire(Beams[1]);
                    if (name == "guided") Acquire("homing_cell");
                    if (name == "cores") { Acquire("double_core"); Acquire("triple_core"); }
                    owner.SpawnAt(lane);
                    owner.FaceDirection(PlayerController.Direction.Right);
                    owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 10);
                    yield return new WaitForSeconds(2.5f);
                    var mouth = FieldMuzzle(owner);
                    var beamOrigin = (Vector3)Call(attack, "BeamOrigin");
                    var dest = beam ? beamOrigin + Quaternion.Euler(0, -18f, 0) * Vector3.right * 6.7f : mouth + 6.7f * Vector3.right;
                    dest.y = biome.GetGroundHeight(dest) + rule.heightOffset;
                    var obj = new GameObject("053 BCell");
                    fixtures.Add(obj);
                    var target = obj.AddComponent<EnemyController>();
                    var balance = new MonsterBalanceRuntime(rule.monsterDefinition, catalog.difficultyCatalog.Get(GameDifficulty.Normal), catalog.progression, 0);
                    target.Configure(null, rule, dest, dest, balance);
                    target.SetAiSuppressed(true);
                    target.Stats.SetBaseStat(CharacterStatType.MaxHealth, 10000, true);
                    yield return new WaitForSeconds(.35f);
                    Equal(biome.GetGroundHeight(lane) + report.entryHeightAboveTerrain, owner.transform.position.y, "native player height");
                    Equal(biome.GetGroundHeight(dest), target.transform.position.y, "native target height");
                    Check(target.WorldQueries.HasTerrain, "campaign BCell has terrain");
                    var trial = new Trial { name = name, mouth = mouth, target = target.transform.position };
                    var gate = new Gate();
                    float hp = target.Stats.CurrentHealth;
                    Set(attack,"lastAttackTime",float.NegativeInfinity);
                    string folder = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath),name);
                    Directory.CreateDirectory(folder);
                    int shots = 0;
                    float angle = 0;
                    var oldRandom = UnityEngine.Random.state;
                    try
                    {
                        double lastPulse = double.NaN;
                        using (target.BindDamageGate(gate))
                        for (int i = 0; i < 132; i++)
                        {
                            if (beam ? i == 3 : i % 32 == 3 && i < 130)
                            {
                                UnityEngine.Random.InitState(530 + i / 32);
                                InputSystem.QueueStateEvent(keyboard,new KeyboardState(Key.W));
                            }
                            if (beam ? i == 120 : i % 32 == 5) InputSystem.QueueStateEvent(keyboard,new KeyboardState());
                            yield return null;
                            yield return new WaitForEndOfFrame();
                            if (beam && Get<bool>(attack, "sustainedBeamActive"))
                            {
                                var line = ((IEnumerable)Get<object>(attack,"sustainedVisuals")).Cast<Component>().First().GetComponent<LineRenderer>();
                                angle = Vector3.SignedAngle(Vector3.right, BeamSegment(line), Vector3.up);
                                if(name=="guided")
                                {
                                    var toEnemy=target.transform.position-line.GetPosition(0);toEnemy.y=0;
                                    Check(Vector3.Angle(toEnemy,BeamSegment(line))<.05f,"guided ray tracks target from current mouth");
                                }
                                var stamp = Get<double>(attack,"lastSustainedPulseTime");
                                if (stamp != lastPulse)
                                {
                                    lastPulse = stamp;
                                    shots++;
                                    trial.angles.Add(angle);
                                }
                            }
                            if (!beam && i % 32 == 3 && i < 130)
                            {
                                var volley = UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
                                Check(volley.Length == (name == "cores" ? 4 : 1), "one native W and expected front count " + i);
                                angle = volley.Average(p=>Vector3.SignedAngle(Vector3.right,Get<Vector3>(p,"moveDirection"),Vector3.up));
                                trial.angles.Add(angle);
                                shots++;
                            }
                            trial.frames.Add(new Frame { shot = shots, angle = angle, hpLost = hp - target.Stats.CurrentHealth });
                            var image = ScreenCapture.CaptureScreenshotAsTexture();
                            File.WriteAllBytes(Path.Combine(folder,i.ToString("D3")+".jpg"),image.EncodeToJPG(92));
                            UnityEngine.Object.Destroy(image);
                        }
                    }
                    finally { UnityEngine.Random.state = oldRandom; InputSystem.QueueStateEvent(keyboard,new KeyboardState()); }
                    trial.hitDamage.AddRange(gate.Hits.Select(hit=>hit.damage));
                    if (beam)
                    {
                        Check(shots >= 15 && shots <= 17, "native held W pulses");
                        if (name == "guided")
                        {
                            Check(gate.Hits.Count == shots, "every guided pulse contacts the BCell");
                            Check(trial.angles.Count==shots, "every guided damage direction recorded");
                        }
                    }
                    else Check(shots == 4, "four W volleys");
                    float damage = name == "baseline" ? 10f : name == "cores" ? 6.25f : beam ? 3.125f : 12.5f;
                    Check(trial.hitDamage.All(hit => Mathf.Abs(hit - damage) < .0002f), "contact damage matches the volley");
                    if (name == "eye") Check(gate.Hits.Count > 0 && gate.Hits.Count < shots, "eye both hits and misses");
                    if (name == "cores") Check(gate.Hits.Count > 0, "multi-shot actually hits");
                    if (name == "baseline") Check(gate.Hits.Count == 4 && trial.angles.All(a=>Mathf.Abs(a) < .001f), "four unmodified straight hits");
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
