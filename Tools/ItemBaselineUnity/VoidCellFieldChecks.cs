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
    public static class VoidCellFieldChecks
    {
        private const string Id = "void_cell";
        [Serializable]
        private class Frame
        {
            public float seconds, loss;
            public int shots, children;
            public bool melee;
        }
        [Serializable]
        private class Report : HubItemReport
        {
            public float entryHeightAboveTerrain;
            public double switchedToQ;
            public List<double> childLaunches = new List<double>();
            public List<Frame> frames = new List<Frame>();
            public List<double> launches = new List<double>(), contacts = new List<double>();
            public List<float> contactDamage = new List<float>();
        }
        private static Report report;
        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("voidField", report, RunTrials, allowGameView: true);
        }

        private static IEnumerator RunTrials(PlayerController owner)
        {
            Begin(owner);
            Reset();
            Time.captureDeltaTime = 1f / 60;
            var portal = UnityEngine.Object.FindObjectsByType<HubBiomePortal>(FindObjectsSortMode.None)
                             .First(p => p.IsActive && p.TargetBiome == BiomeType.Intestine);
            portal.TryEnterPortal(owner.gameObject);
            while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading)
                yield return null;
            for (int i = 0; i < 60; i++)
                yield return null;
            var biome = BiomeManager.Active;
            var entry = owner.transform.position;
            report.entryHeightAboveTerrain = entry.y - biome.GetGroundHeight(entry);
            var lane = FindFlatFieldLane(biome, entry, report.entryHeightAboveTerrain, -10, 10);
            foreach (var s in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None))
                s.enabled = false;
            foreach (var s in UnityEngine.Object.FindObjectsByType<BiomeEliteFieldSpawner>(FindObjectsSortMode.None))
                s.enabled = false;
            foreach (var h in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None))
                h.enabled = false;
            foreach (var e in EnemyController.ActiveEnemyControllers.ToArray())
                if (e != null)
                    e.gameObject.SetActive(false);
            var rule = AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset")
                           .GetEnemySpawnRules()
                           .First(r => r.name == "BCell");
            var catalog = Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            var camera = DontStarveCamera.GetActiveCamera();
            camera.orthographicSize = 7.5f;
            var original = InputSystem.settings;
            var settings = UnityEngine.Object.Instantiate(original);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = settings;
            var keyboard = InputSystem.AddDevice<Keyboard>("VoidField");
            try
            {
                owner.SpawnAt(lane);
                owner.FaceDirection(PlayerController.Direction.Right);
                var stats = owner.Stats.RuntimeStats;
                stats.SetBaseStat(CharacterStatType.MaxHealth, 10, true);
                stats.SetCurrentHealth(10);
                stats.SetBaseStat(CharacterStatType.AttackPower, 10);
                stats.SetBaseStat(CharacterStatType.AttackSpeed, 1);
                yield return new WaitForSeconds(2);
                var mouth = FieldMuzzle(owner);
                var pos = mouth + Vector3.right * 4.5f;
                pos.y = biome.GetGroundHeight(pos) + rule.heightOffset;
                var obj = new GameObject("060 field BCell");
                fixtures.Add(obj);
                var enemy = obj.AddComponent<EnemyController>();
                enemy.Configure(null, rule, pos, pos,
                                new MonsterBalanceRuntime(rule.monsterDefinition, catalog.difficultyCatalog.Get(GameDifficulty.Normal),
                                                          catalog.progression, 0));
                enemy.SetAiSuppressed(true);
                enemy.Stats.SetBaseStat(CharacterStatType.MaxHealth, 10000, true);
                yield return new WaitForSeconds(.35f);
                Check(enemy.WorldQueries.HasTerrain &&
                          Mathf.Abs(enemy.transform.position.y - biome.GetGroundHeight(enemy.transform.position)) < .01f,
                      "terrain-bound BCell");
                Acquire(Id);
                owner.FaceDirection(PlayerController.Direction.Left);
                yield return new WaitForSeconds(.3f);
                UnityEngine.Random.InitState(60027);
                var g = new Gate();
                float initial = enemy.Stats.CurrentHealth;
                string folder = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), "frames");
                Directory.CreateDirectory(folder);
                double begin = Time.timeAsDouble;
                double lastShot = Get<double>(attack, "lastAttackTime");
                double lastMelee = Get<double>(attack, "lastMeleeTime");
                int qStartFrame = -1;
                var observed = new HashSet<(int, uint)>();
                using (enemy.BindDamageGate(g))
                {
                    g.Callback = source =>
                    {
                        if (!source.EffectId.Contains(Id)) throw new InvalidOperationException("Front W hit the rear test target: " + source.EffectId);
                        var hit = g.Hits.Last();
                        report.contacts.Add(hit.time - begin);
                        report.contactDamage.Add(hit.damage);
                    };
                    for (int i = 0; i < 3300; i++)
                    {
                        double elapsed = Time.timeAsDouble - begin;
                        if (qStartFrame < 0 && report.contacts.Count >= 2 && elapsed - report.contacts.Last() > .6)
                        {
                            qStartFrame = i;
                            report.switchedToQ = elapsed;
                        }
                        bool melee = qStartFrame >= 0;
                        bool press = melee ? (i - qStartFrame) % 37 == 0 : i >= 10 && (i - 10) % 48 == 0;
                        var key = melee ? Key.Q : Key.W;
                        InputSystem.QueueStateEvent(keyboard, press ? new KeyboardState(key) : new KeyboardState());
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        double time = Time.timeAsDouble - begin;
                        double stamp = Get<double>(attack, "lastAttackTime");
                        double qStamp = Get<double>(attack, "lastMeleeTime");
                        if (lastShot != stamp || lastMelee != qStamp)
                        {
                            lastShot = stamp;
                            lastMelee = qStamp;
                            report.launches.Add(time);
                        }
                        foreach (var p in UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None))
                        {
                            if (Get<Projectile.SpawnKind>(p, "spawnKind") != Projectile.SpawnKind.VoidCellChild) continue;
                            if (observed.Add((p.GetInstanceID(), Get<uint>(p, "launchGeneration")))) report.childLaunches.Add(time);
                        }
                        report.frames.Add(new Frame { seconds = (float)time, shots = report.launches.Count,
                            children = report.childLaunches.Count, melee = melee, loss = initial - enemy.Stats.CurrentHealth });
                        var texture = ScreenCapture.CaptureScreenshotAsTexture();
                        File.WriteAllBytes(Path.Combine(folder, i.ToString("D4") + ".jpg"), texture.EncodeToJPG(91));
                        UnityEngine.Object.Destroy(texture);
                        if (melee && report.contacts.Last() > report.switchedToQ && time - report.contacts.Last() >= .55) break;
                    }
                }
                Check(report.switchedToQ > 0 && report.contacts.Any(x => x > report.switchedToQ), "actual short-range Q child hits the rear target");
                Check(report.launches.Count > report.childLaunches.Count && report.childLaunches.Count >= 1,
                      "ordinary 20% W attacks include procs and non-procs");
                Check(report.contacts.Count == report.childLaunches.Count && report.contactDamage.All(d => Mathf.Abs(d - 7) < .0001f),
                      "off-axis target hit for seven by each observed void projectile");
                Equal(7 * report.contacts.Count, initial - enemy.Stats.CurrentHealth, "BCell HP ledger");
                // Use the same validated floor lane for an exact inclusive 12 m eligibility check.
                Vector3 savedPlayer = owner.transform.position, savedEnemy = enemy.transform.position;
                float previousChance = Get<float>(effects, "voidCellChance");
                try
                {
                    Set(effects, "voidCellChance", 1f);
                    owner.transform.position = savedPlayer + Vector3.left * 6;
                    enemy.transform.position = owner.transform.position + Vector3.right * 12;
                    enemy.transform.position = new Vector3(enemy.transform.position.x, savedEnemy.y, enemy.transform.position.z);
                    Physics.SyncTransforms();
                    effects.NotifyBasicAttackPerformed(10f, ~0, 8f, Vector3.left);
                    var children = UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None)
                        .Where(p => Get<Projectile.SpawnKind>(p, "spawnKind") == Projectile.SpawnKind.VoidCellChild).ToArray();
                    Check(children.Length == 1, "visible enemy at exactly 12m on real biome path");
                    children[0].gameObject.SetActive(false);
                    enemy.transform.position += Vector3.right * .02f;
                    Physics.SyncTransforms();
                    effects.NotifyBasicAttackPerformed(10f, ~0, 8f, Vector3.left);
                    Check(!UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None)
                        .Any(p => Get<Projectile.SpawnKind>(p, "spawnKind") == Projectile.SpawnKind.VoidCellChild), "12.02m excluded on same floor");
                }
                finally
                {
                    Set(effects, "voidCellChance", previousChance);
                    owner.transform.position = savedPlayer;
                    enemy.transform.position = savedEnemy;
                }
                Check(Mathf.Abs(owner.transform.position.y - biome.GetGroundHeight(owner.transform.position) -
                                report.entryHeightAboveTerrain) < .01f,
                      "native player height");
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings = original;
                UnityEngine.Object.Destroy(settings);
            }
            Reset();
            SceneLoader.Instance.ReturnToHub();
            while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_HUB || SceneLoader.Instance.IsLoading)
                yield return null;
        }
    }
}
