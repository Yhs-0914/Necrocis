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
    public static class BloodPressureFieldChecks
    {
        private const string Id = "blood_pressure_burst";
        [Serializable]
        private class Frame
        {
            public float seconds, hp, bonus, interval, loss;
            public int shots;
        }
        [Serializable]
        private class Report : HubItemReport
        {
            public float entryHeightAboveTerrain;
            public List<Frame> frames = new List<Frame>();
            public List<double> launches = new List<double>(), contacts = new List<double>();
            public List<float> contactDamage = new List<float>();
        }
        private static Report report;
        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("pressureField", report, RunTrials, allowGameView: true);
        }

        private static IEnumerator RunTrials(PlayerController owner)
        {
            Begin(owner);
            Reset();
            Time.captureDeltaTime = 1f / 112;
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
            var keyboard = InputSystem.AddDevice<Keyboard>("PressureField");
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
                var obj = new GameObject("059 field BCell");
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
                var g = new Gate();
                float initial = enemy.Stats.CurrentHealth;
                var coordinator = owner.GetComponent<PlayerDamageCoordinator>();
                string folder = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), "frames");
                Directory.CreateDirectory(folder);
                Set(attack, "lastAttackTime", float.NegativeInfinity);
                double begin = Time.timeAsDouble;
                double last = double.NegativeInfinity;
                using (enemy.BindDamageGate(g))
                {
                    g.Callback = source =>
                    {
                        var hit = g.Hits.Last();
                        report.contacts.Add(hit.time - begin);
                        report.contactDamage.Add(hit.damage);
                    };
                    for (int i = 0; i < 1456; i++)
                    {
                        if (i == 364 || i == 728)
                        {
                            float amount = i == 364 ? 5 : 3;
                            var hit = coordinator.TryApplyIncoming(new EnemyDamageRequest(amount, enemy));
                            Equal(amount, hit.HpApplied, "real HP loss");
                        }
                        if (i == 1092)
                            owner.Stats.Heal(4);
                        bool press = i >= 8 && i < 1420 && i % 2 == 0;
                        InputSystem.QueueStateEvent(keyboard, press ? new KeyboardState(Key.W) : new KeyboardState());
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        double stamp = Get<double>(attack, "lastAttackTime");
                        if (stamp != last)
                        {
                            last = stamp;
                            report.launches.Add(Time.timeAsDouble - begin);
                        }
                        var view = attack.ReadBasicAttackDisplay();
                        float hp = stats.CurrentHealth;
                        report.frames.Add(new Frame { seconds = (float)(Time.timeAsDouble - begin), hp = hp,
                                                      bonus = 1 / effects.GetAttackCooldownMultiplier() - 1, interval = view.RangedInterval,
                                                      shots = report.launches.Count, loss = initial - enemy.Stats.CurrentHealth });
                        if (i % 4 == 0)
                        {
                            var tex = ScreenCapture.CaptureScreenshotAsTexture();
                            File.WriteAllBytes(Path.Combine(folder, (i / 4).ToString("D3") + ".jpg"), tex.EncodeToJPG(91));
                            UnityEngine.Object.Destroy(tex);
                        }
                    }
                }
                float[] expectedHp = { 10, 5, 2, 6 }, bonus = { 0, .2f, .4f, 0 };
                for (int j = 0; j < 4; j++)
                {
                    var samples = report.frames.Skip(364 * j).Take(364);
                    Check(samples.All(v => v.hp == expectedHp[j] && Mathf.Abs(v.bonus - bonus[j]) < .0001f &&
                                           Mathf.Abs(v.interval - .75f / (1 + bonus[j])) < .0001f),
                          "HUD, HP, tier and cooldown throughout section " + j);
                    var times = report.launches.Where(v => v > j * 3.25 + .1 && v < (j + 1) * 3.25).ToArray();
                    Check(times.Length >= 3, "at least three native W launches per health band");
                    for (int n = 1; n < times.Length; n++)
                    {
                        double gap = times[n] - times[n - 1], nominal = .75 / (1 + bonus[j]);
                        Check(Math.Abs(gap - nominal) < .0001, "native W accepted at nominal interval: " + gap.ToString("F4"));
                    }
                }
                Check(report.contacts.Count == report.launches.Count && report.contactDamage.All(v => Mathf.Abs(v - 10) < .00001f),
                      "every fired W actually hit for unchanged damage");
                Equal(10 * report.launches.Count, report.frames.Last().loss, "native BCell HP loss");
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
