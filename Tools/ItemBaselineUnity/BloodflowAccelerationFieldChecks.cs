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
    public static class BloodflowAccelerationFieldChecks
    {
        private const string Id = "bloodflow_acceleration";
        [Serializable]
        private sealed class Frame
        {
            public double elapsed;
            public float distance, qInterval, wInterval;
            public string role;
            public int qAttacks, wAttacks, hits;
        }
        [Serializable]
        private sealed class Report : HubItemReport
        {
            public string eliteId, bossId;
            public List<double> q = new List<double>(), w = new List<double>(), hitTimes = new List<double>();
            public List<Frame> frames = new List<Frame>();
        }
        public static void Run()
        {
            var r = new Report();
            HubItemPlayMode.Run("bloodflowField", r, owner => Record(owner, r), allowGameView: true);
        }

        private static IEnumerator Record(PlayerController owner, Report r)
        {
            Begin(owner);
            Reset();
            var portal = UnityEngine.Object.FindObjectsByType<HubBiomePortal>(FindObjectsSortMode.None)
                             .First(p => p.IsActive && p.TargetBiome == BiomeType.Intestine);
            portal.TryEnterPortal(owner.gameObject);
            while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading)
                yield return null;
            for (int i = 0; i < 50; i++)
                yield return null;
            var biome = BiomeManager.Active;
            Vector3 entry = owner.transform.position;
            var lane = FindFlatFieldLane(biome, entry, entry.y - biome.GetGroundHeight(entry), -12, 5);
            foreach (var sp in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None))
                sp.enabled = false;
            foreach (var sp in UnityEngine.Object.FindObjectsByType<BiomeEliteFieldSpawner>(FindObjectsSortMode.None))
                sp.enabled = false;
            foreach (var h in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None))
                h.enabled = false;
            var arena = UnityEngine.Object.FindFirstObjectByType<MidBossArenaController>();
            var boss = Get<EnemyController>(arena, "activeBoss");
            Check(boss != null && boss.IsBossEncounter, "native intestine arena boss present");
            arena.enabled = false;
            foreach (var e in EnemyController.ActiveEnemyControllers.ToArray())
                if (e != boss)
                    e.gameObject.SetActive(false);
            var eliteRule = AssetDatabase
                                .LoadAssetAtPath<BiomeEliteSpawnConfig>(
                                    "Assets/_Project/Data/BiomeElites/IntestineBiomeEliteSpawnConfig.asset")
                                .monsters.First();
            var targetRule = AssetDatabase
                                 .LoadAssetAtPath<EnemySpawnConfig>(
                                     "Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset")
                                 .GetEnemySpawnRules()
                                 .First(x => x.name == "Macrophage");
            EnemyController Spawn(EnemySpawnRuleConfig rule, Vector3 point)
            {
                point.y = biome.GetGroundHeight(point) + rule.heightOffset;
                var mob = new GameObject("082 " + rule.name).AddComponent<EnemyController>();
                mob.ConfigureWithContext(null, rule, point, point,
                                         EnemySpawnContextFactory.CaptureForBiome(biome, rule, point));
                mob.SetAiSuppressed(true);
                mob.SuppressExperienceReward = true;
                mob.GetComponent<EnemyContactDamage>().enabled = false;
                return mob;
            }
            void Place(EnemyController mob, float distance)
            {
                Vector3 p = lane + Vector3.left * distance;
                p.y = biome.GetGroundHeight(p) + mob.Config.heightOffset;
                mob.SetPositionFromExternalPattern(p);
                mob.transform.position = p;
                Physics.SyncTransforms();
            }

            owner.SpawnAt(lane);
            owner.FaceDirection(PlayerController.Direction.Right);
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackSpeed, 1);
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 4);
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackRange, 1);
            owner.HealthComponent.GrantTemporaryInvincibility(30);
            var normal = Spawn(targetRule, FieldMuzzle(owner) + Vector3.right * 1.0f);
            normal.Stats.SetBaseStat(CharacterStatType.MaxHealth, 1000, true);
            var elite = Spawn(eliteRule, lane + Vector3.left * 10.5f);
            var elitePattern = elite.GetComponent<GasSacElitePattern>();
            if (elitePattern != null)
                elitePattern.enabled = false;
            elite.GetComponent<Rigidbody>().interpolation = RigidbodyInterpolation.None;
            boss.GetComponent<Rigidbody>().interpolation = RigidbodyInterpolation.None;
            r.eliteId = elite.Balance.Current.Tier + "/" + eliteRule.name;
            r.bossId = boss.name;
            Check(elite.IsElite && !normal.IsElite && !normal.IsBossEncounter, "native field tiers");
            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            for (int i = 0; i < 120 && (Time.timeScale <= 0 || InputManager.Instance.Contexts.CanOpenAuxiliary != true);
                 i++)
                yield return null;
            Check(ui.RequestReward(new[] { Id },
                                   _ =>
                                   {}),
                  "actual 082 field reward");
            Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Check(inv.ContainsItem(Id) && !ui.IsOpen, "selected 082 on actual reward screen");
            var cam = DontStarveCamera.GetActiveCamera();
            float zoom = cam.orthographicSize;
            cam.orthographicSize = 7.5f;
            DontStarveCamera.Instance.SnapToTarget();
            var original = InputSystem.settings;
            var settings = UnityEngine.Object.Instantiate(original);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = settings;
            var keyboard = InputSystem.AddDevice<Keyboard>("082 native attack keys");
            var dir = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), "frames");
            Directory.CreateDirectory(dir);
            float step = Time.captureDeltaTime;
            Time.captureDeltaTime = .0050001f;
            var gate = new Gate();
            try
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return new WaitForSeconds(.4f);
                var quiet = attack.ReadBasicAttackDisplay();
                Equal(.75f, quiet.RangedInterval, "out-of-range baseline W");
                Equal(.55f, quiet.MeleeInterval, "baseline Q");
                Set(attack, "lastAttackTime", double.NegativeInfinity);
                Set(attack, "lastMeleeTime", double.NegativeInfinity);
                double start = Time.timeAsDouble, lastQ = double.NegativeInfinity, lastW = double.NegativeInfinity;
                gate.Callback =
                    _ => r.hitTimes.Add(Time.timeAsDouble - start);
                using (normal.BindDamageGate(gate))
                {
                    for (int n = 0; n < 2930; n++)
                    {
                        if (n >= 500 && n <= 600)
                            Place(elite, Mathf.Lerp(10.5f, 9, (n - 500) / 100f));
                        if (n >= 1200 && n <= 1320)
                            Place(elite, Mathf.Lerp(9, 10.5f, (n - 1200) / 120f));
                        if (n == 1770)
                        {
                            elite.gameObject.SetActive(false);
                            Call(arena, "RevealBossVisuals");
                            boss.SetAiSuppressed(true);
                            Place(boss, 5f);
                        }
                        if (n >= 2340 && n <= 2460)
                            Place(boss, Mathf.Lerp(5, 10.5f, (n - 2340) / 120f));
                        var key = n < 1770 ? Key.W : Key.Q;
                        InputSystem.QueueStateEvent(keyboard, n >= 24 && n % 2 == 0 ? new KeyboardState(key)
                                                                                    : new KeyboardState());
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        var q = Get<double>(attack, "lastMeleeTime");
                        var w = Get<double>(attack, "lastAttackTime");
                        if (q > lastQ)
                        {
                            r.q.Add(q - start);
                            lastQ = q;
                        }
                        if (w > lastW)
                        {
                            r.w.Add(w - start);
                            lastW = w;
                        }
                        if (n % 10 != 0)
                            continue;
                        var test = n < 1770 ? elite : boss;
                        var delta = test.transform.position - owner.transform.position;
                        delta.y = 0;
                        var read = attack.ReadBasicAttackDisplay();
                        r.frames.Add(new Frame { elapsed = Time.timeAsDouble - start,
                                                 role = n < 1770 ? "elite" : "boss", distance = delta.magnitude,
                                                 qInterval = read.MeleeInterval, wInterval = read.RangedInterval,
                                                 qAttacks = r.q.Count, wAttacks = r.w.Count, hits = r.hitTimes.Count });
                        var screen = ScreenCapture.CaptureScreenshotAsTexture();
                        File.WriteAllBytes(Path.Combine(dir, (r.frames.Count - 1).ToString("D3") + ".jpg"),
                                           screen.EncodeToJPG(90));
                        UnityEngine.Object.Destroy(screen);
                    }
                }
                AssertPeriod(r.w, .05, 2.48, .75, "ordinary plus distant elite W");
                AssertPeriod(r.w, 3.05, 5.98, .6, "elite on inclusive boundary W");
                AssertPeriod(r.w, 6.68, 8.8, .75, "W after elite leaves");
                AssertPeriod(r.q, 8.92, 11.65, .44, "arena boss Q");
                AssertPeriod(r.q, 12.33, 14.55, .55, "Q after boss leaves");
                Check(r.hitTimes.Count >= 12, "real attacks land on nearby normal target");
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings = original;
                UnityEngine.Object.Destroy(settings);
                cam.orthographicSize = zoom;
                Time.captureDeltaTime = step;
            }
        }
        private static void AssertPeriod(List<double> events, double from, double to, double period, string name)
        {
            var stamps = events.Where(t => t >= from && t <= to).ToArray();
            Check(stamps.Length >= 2, name + " actual repeated input reached attack");
            for (int i = 1; i < stamps.Length; i++)
                Check(Math.Abs(stamps[i] - stamps[i - 1] - period) < .0101,
                      name + " measured=" + (stamps[i] - stamps[i - 1]) + " expected=" + period);
        }
    }
}
