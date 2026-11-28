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
using UnityEngine.UI;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class RuptureMuscleFieldChecks
    {
        [Serializable]
        private class Sample
        {
            public int frame;
            public float seconds, distance, screenX, screenY;
        }
        [Serializable]
        private class Walk
        {
            public string name;
            public float speed, distance, elapsed;
            public List<Sample> frames = new List<Sample>();
        }
        [Serializable]
        private class Frame
        {
            public int index, attacks, accepted;
            public float damage, move, seconds, hpLost;
        }
        [Serializable]
        private class Report : HubItemReport
        {
            public List<Walk> trials = new List<Walk>();
            public List<float> hits = new List<float>();
            public List<string> types = new List<string>();
            public List<Frame> fight = new List<Frame>();
            public List<string> decay = new List<string>();
            public List<double> decaySeconds = new List<double>();
            public List<float> stageWalkSpeeds = new List<float>();
        }
        private static Report report;
        private static void Keys(Keyboard keyboard, params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));

        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("ruptureField", report, Cases, allowGameView: true);
        }
        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            Reset();
            float oldCapture = Time.captureDeltaTime, oldFixed = Time.fixedDeltaTime;
            var original = InputSystem.settings;
            var settings = UnityEngine.Object.Instantiate(original);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = settings;
            var keyboard = InputSystem.AddDevice<Keyboard>("066 field keyboard");
            Time.fixedDeltaTime = Time.captureDeltaTime = .02f;
            DontStarveCamera follow = null;
            try
            {
                var portal = UnityEngine.Object.FindObjectsByType<HubBiomePortal>(FindObjectsSortMode.None)
                                 .First(p => p.IsActive && p.TargetBiome == BiomeType.Intestine);
                portal.TryEnterPortal(owner.gameObject);
                while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading)
                    yield return null;
                for (int i = 0; i < 60; i++)
                    yield return null;
                var biome = BiomeManager.Active;
                var entry = owner.transform.position;
                float terrainOffset = entry.y - biome.GetGroundHeight(entry);
                foreach (var spawner in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None))
                    spawner.enabled = false;
                foreach (var spawner in UnityEngine.Object.FindObjectsByType<BiomeEliteFieldSpawner>(FindObjectsSortMode.None))
                    spawner.enabled = false;
                foreach (var hazard in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None))
                    hazard.enabled = false;
                foreach (var enemy in EnemyController.ActiveEnemyControllers.ToArray())
                    if (enemy != null)
                        enemy.gameObject.SetActive(false);

                var stats = owner.Stats.RuntimeStats;
                stats.SetBaseStat(CharacterStatType.MaxHealth, 10, true);
                stats.SetCurrentHealth(10);
                stats.SetBaseStat(CharacterStatType.AttackPower, 10);
                stats.SetBaseStat(CharacterStatType.AttackSpeed, 1);
                float baseSpeed = stats.MoveSpeed;
                int halfLane = Mathf.CeilToInt((baseSpeed + 2) / 2f) + 2;
                var centre = FindFlatFieldLane(biome, entry, terrainOffset, -halfLane, halfLane);
                var start = centre - Vector3.right * (baseSpeed + 2) / 2f;
                owner.SpawnAt(centre);
                follow = DontStarveCamera.Instance;
                var camera = DontStarveCamera.GetActiveCamera();
                follow.SnapToTarget();
                follow.enabled = false;
                camera.orthographicSize = 7.5f;
                var body = owner.GetComponent<Rigidbody>();
                Vector3 Position() =>
                    owner.GetComponent<CharacterController>() == null && body != null ? body.position : owner.transform.position;
                for (int trial = 0; trial < 2; trial++)
                {
                    Keys(keyboard);
                    owner.SpawnAt(start);
                    owner.FaceDirection(PlayerController.Direction.Right);
                    if (trial == 1)
                    {
                        var ui = owner.GetComponent<PlayerItemInventoryUI>();
                        Check(ui.RequestReward(new[] { "rupture_muscle" },
                                               _ =>
                                               {}),
                              "open 066 reward");
                        Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
                        Check(inv.ContainsItem("rupture_muscle") && !ui.IsOpen, "066 acquired through its actual reward card");
                        var rule =
                            AssetDatabase
                                .LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset")
                                .GetEnemySpawnRules()
                                .First(r => r.name == "BCell");
                        var catalog = Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
                        var pos = FieldMuzzle(owner);
                        pos.x = start.x + 1.6f;
                        pos.y = biome.GetGroundHeight(pos) + rule.heightOffset;
                        var go = new GameObject("066 BCell");
                        fixtures.Add(go);
                        var foe = go.AddComponent<EnemyController>();
                        foe.Configure(null, rule, pos, pos,
                                      new MonsterBalanceRuntime(rule.monsterDefinition,
                                                                catalog.difficultyCatalog.Get(GameDifficulty.Normal), catalog.progression,
                                                                0));
                        foe.SetAiSuppressed(true);
                        foe.SuppressExperienceReward = true;
                        foe.Stats.SetBaseStat(CharacterStatType.MaxHealth, 1000, true);
                        yield return new WaitForSeconds(.4f);
                        var folderPath = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), "fight");
                        Directory.CreateDirectory(folderPath);
                        var gate = new Gate();
                        using (foe.BindDamageGate(gate))
                        {
                            gate.Callback = source =>
                            {
                                report.hits.Add(gate.Hits.Last().damage);
                                report.types.Add(source.EffectId.Contains("basic/melee") ? "Q" : "W");
                            };
                            var startTime = Time.timeAsDouble;
                            double lastQ = Get<double>(attack, "lastMeleeTime"), lastW = Get<double>(attack, "lastAttackTime");
                            int accepted = 0;
                            for (int i = 0; i < 164; i++)
                            {
                                bool press = i >= 10 && (i - 10) % 20 == 0;
                                int index = (i - 10) / 20;
                                Keys(keyboard, press ? new[] { index % 2 == 0 ? Key.Q : Key.W } : Array.Empty<Key>());
                                yield return null;
                                yield return new WaitForEndOfFrame();
                                double qTime = Get<double>(attack, "lastMeleeTime"), wTime = Get<double>(attack, "lastAttackTime");
                                if (qTime != lastQ || wTime != lastW)
                                    accepted++;
                                lastQ = qTime;
                                lastW = wTime;
                                report.fight.Add(new Frame { index = i, seconds = (float)(Time.timeAsDouble - startTime),
                                                             attacks = report.hits.Count, accepted = accepted,
                                                             damage = attack.ReadBasicAttackDisplay().MeleeDamage, move = stats.MoveSpeed,
                                                             hpLost = 1000 - foe.Stats.CurrentHealth });
                                if (i % 2 == 0)
                                {
                                    var tex = ScreenCapture.CaptureScreenshotAsTexture();
                                    File.WriteAllBytes(Path.Combine(folderPath, (i / 2).ToString("D3") + ".jpg"), tex.EncodeToJPG(93));
                                    UnityEngine.Object.Destroy(tex);
                                }
                            }
                        }
                        Check(report.types.SequenceEqual(new[] { "Q", "W", "Q", "W", "Q", "W", "Q", "W" }),
                              "all eight alternating keypresses hit the BCell");
                        foe.gameObject.SetActive(false);
                    }
                    yield return new WaitForSeconds(.5f);
                    var result = new Walk { name = trial == 0 ? "before" : "charged", speed = stats.MoveSpeed };
                    report.trials.Add(result);
                    string folder = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), result.name);
                    Directory.CreateDirectory(folder);
                    var origin = Position();
                    double lastFixed = Time.fixedTimeAsDouble, begin = lastFixed;
                    float lastDistance = 0f;
                    int steps = 0;
                    void Capture(int index, float elapsed)
                    {
                        var pos = Position();
                        Vector3 screen = camera.WorldToScreenPoint(owner.transform.position);
                        result.frames.Add(new Sample { frame = index, seconds = elapsed, distance = pos.x - origin.x, screenX = screen.x,
                                                       screenY = Screen.height - screen.y });
                        var image = ScreenCapture.CaptureScreenshotAsTexture();
                        File.WriteAllBytes(Path.Combine(folder, index.ToString("D3") + ".jpg"), image.EncodeToJPG(94));
                        UnityEngine.Object.Destroy(image);
                    }
                    yield return new WaitForEndOfFrame();
                    Capture(0, 0);
                    lastFixed = Time.fixedTimeAsDouble;
                    Keys(keyboard, Key.RightArrow);
                    for (int frame = 0; frame < 65 && steps < 50; frame++)
                    {
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        double now = Time.fixedTimeAsDouble;
                        float distance = Position().x - origin.x;
                        if (distance > lastDistance + .0001f)
                        {
                            if (steps == 0)
                                begin = lastFixed;
                            steps++;
                            if (Mathf.Abs((distance - lastDistance) - result.speed * (float)(now - lastFixed)) > .002f)
                                throw new InvalidOperationException("unexpected physics step " + steps + " distance=" +
                                                                    (distance - lastDistance) + " dt=" + (now - lastFixed));
                            Capture(steps, (float)(now - begin));
                            lastDistance = distance;
                        }
                        lastFixed = now;
                    }
                    Keys(keyboard);
                    result.elapsed = (float)(lastFixed - begin);
                    result.distance = lastDistance;
                    Check(steps == 50 && Mathf.Abs(result.elapsed - 1f) < .0001f, "one second of actual walking " + result.name);
                    Check(Mathf.Abs(result.distance - result.speed) < .003f && Mathf.Abs(Position().z - origin.z) < .005f,
                          "distance on real level lane matches speed " + result.name);
                    yield return new WaitForSeconds(.2f);
                }
                Check(report.trials[0].distance > report.trials[1].distance, "full stack slows actual travel");
                float previous = stats.MoveSpeed;
                double finalAttack = Get<double>(attack, "lastAttackTime");
                for (int i = 0; i < 510; i++)
                {
                    yield return null;
                    if (Mathf.Abs(previous - stats.MoveSpeed) > .0001f)
                    {
                        previous = stats.MoveSpeed;
                        report.decaySeconds.Add(Time.timeAsDouble - finalAttack);
                        report.decay.Add("speed=" + previous.ToString("F2") +
                                         ", next Q=" + attack.ReadBasicAttackDisplay().MeleeDamage.ToString("F2"));
                    }
                }
                Check(report.decaySeconds.Count == 3 && report.decaySeconds.Select((v, i) => Math.Abs(v - 3 * (i + 1)) < .021).All(x => x),
                      "decays after three, six and nine game seconds, within one rendered frame");
                Equal(baseSpeed, stats.MoveSpeed, "full release restores walking speed");
                Equal(10, attack.ReadBasicAttackDisplay().MeleeDamage, "full release restores base damage");
                // Measure the two middle ranks on the same unobstructed ground as the recorded comparison.
                foreach (int rank in new[] { 1, 2 })
                {
                    inv.RestoreSavedItems(new[] { new SavedItemStateData { itemId = "rupture_muscle", ruptureMuscleAttacks = 2 * rank,
                                                                           ruptureMuscleDecayRemaining = 3d } });
                    Keys(keyboard);
                    owner.SpawnAt(start);
                    yield return new WaitForSeconds(.1f);
                    Keys(keyboard, Key.RightArrow);
                    yield return new WaitForSeconds(.15f);
                    yield return new WaitForEndOfFrame();
                    double since = Time.fixedTimeAsDouble;
                    float from = Position().x;
                    for (int i = 0; i < 25; i++)
                    {
                        yield return null;
                        yield return new WaitForEndOfFrame();
                    }
                    float measured = (Position().x - from) / (float)(Time.fixedTimeAsDouble - since);
                    report.stageWalkSpeeds.Add(measured);
                    Check(Mathf.Abs(measured - (baseSpeed - rank * .15f)) < .004f, "actual movement at intermediate rank " + rank);
                    Keys(keyboard);
                    yield return null;
                }
                Keys(keyboard);
                owner.SpawnAt(start);
                yield return new WaitForSeconds(.1f);
                Keys(keyboard, Key.RightArrow);
                yield return new WaitForSeconds(.14f);
                yield return new WaitForEndOfFrame();
                inv.RestoreSavedItems(new[] { new SavedItemStateData { itemId = "rupture_muscle", ruptureMuscleAttacks = 6,
                                                                       ruptureMuscleDecayRemaining = .125d } });
                double deadline = Time.timeAsDouble + .125d;
                for (int i = 0; i < 12; i++)
                {
                    float from = Position().x;
                    double since = Time.fixedTimeAsDouble;
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    double stamp = Time.fixedTimeAsDouble;
                    float v = (Position().x - from) / (float)(stamp - since);
                    Check(Math.Abs(v - (stamp + 1e-9 < deadline ? baseSpeed - .45f : baseSpeed - .3f)) < .004,
                          "actual moving physics step settles expired 066 rank");
                }
                Keys(keyboard);
                yield return null;
            }
            finally
            {
                if (follow != null)
                    follow.enabled = true;
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings = original;
                UnityEngine.Object.Destroy(settings);
                Time.fixedDeltaTime = oldFixed;
                Time.captureDeltaTime = oldCapture;
            }
            Reset();
            SceneLoader.Instance.ReturnToHub();
            while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_HUB || SceneLoader.Instance.IsLoading)
                yield return null;
        }
    }
}
