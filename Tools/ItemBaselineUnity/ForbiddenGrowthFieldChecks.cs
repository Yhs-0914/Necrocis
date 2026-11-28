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
    public static class ForbiddenGrowthFieldChecks
    {
        private const string Id = "forbidden_growth";
        [Serializable]
        private class Frame
        {
            public float seconds, hp, maximum, power, bonus, interval, loss;
            public int stage;
            public string hearts;
        }
        [Serializable]
        private class Report : HubItemReport
        {
            public float entryHeightAboveTerrain;
            public int hudX, hudY, hudWidth, hudHeight;
            public List<Frame> frames = new List<Frame>();
            public List<double> launches = new List<double>(), contacts = new List<double>();
            public List<float> contactDamage = new List<float>();
        }
        private static Report report;
        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("growthField", report, RunTrials, allowGameView: true);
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
            var keyboard = InputSystem.AddDevice<Keyboard>("GrowthField");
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
                var obj = new GameObject("061 field BCell");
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
                Acquire("blood_pressure_burst");
                var hud = UnityEngine.Object.FindFirstObjectByType<PlayerHeartUI>();
                var heartImages = Get<List<Image>>(hud, "heartImages");
                var full = Get<Sprite>(hud, "fullHeartSprite");
                var half = Get<Sprite>(hud, "halfHeartSprite");
                var corners = new Vector3[4];
                var points = new List<Vector2>();
                foreach (var heart in heartImages)
                {
                    heart.rectTransform.GetWorldCorners(corners);
                    points.AddRange(corners.Select(p => RectTransformUtility.WorldToScreenPoint(null, p)));
                }
                report.hudX = Mathf.Max(0, Mathf.FloorToInt(points.Min(p => p.x)) - 4);
                report.hudY = Mathf.Max(0, Screen.height - Mathf.CeilToInt(points.Max(p => p.y)) - 4);
                report.hudWidth = Mathf.CeilToInt(points.Max(p => p.x)) - report.hudX + 4;
                report.hudHeight = Screen.height - Mathf.FloorToInt(points.Min(p => p.y)) - report.hudY + 4;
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
                    for (int i = 0; i < 8 * 72; i++)
                    {
                        int stage = i / 72, local = i % 72;
                        if (local == 0)
                        {
                            if (stage == 2 || stage == 4 || stage == 6)
                            {
                                // Begin the next independent HP case on the same terrain.
                                inv.ClearAllItems();
                                Acquire("blood_pressure_burst");
                                if (stage == 6) stats.SetBaseStat(CharacterStatType.MaxHealth, 2);
                                else
                                {
                                    float amount = stage == 2 ? 3 : 4;
                                    var taken = coordinator.TryApplyIncoming(new EnemyDamageRequest(amount, enemy));
                                    Equal(amount, taken.HpApplied, "field damage sets next starting HP");
                                }
                            }
                            if (stage % 2 == 1)
                            {
                                var ui = owner.GetComponent<PlayerItemInventoryUI>();
                                Check(ui.RequestReward(new[] { Id }, _ => {}), "open 061 reward");
                                var cards = Get<Transform>(ui, "cardContainer");
                                var button = cards.GetComponentsInChildren<Button>().Single();
                                button.onClick.Invoke();
                                Check(!ui.IsOpen && inv.ContainsItem(Id), "acquire 061 through reward card");
                            }
                        }
                        InputSystem.QueueStateEvent(keyboard, local == 8 ? new KeyboardState(Key.W) : new KeyboardState());
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        double stamp = Get<double>(attack, "lastAttackTime");
                        if (stamp != last)
                        {
                            last = stamp;
                            report.launches.Add(Time.timeAsDouble - begin);
                        }
                        var view = attack.ReadBasicAttackDisplay();
                        string visible = string.Concat(heartImages.Select(h =>
                            h.sprite == half ? "1" : h.sprite == full && h.color == Color.white ? "2" : "0"));
                        report.frames.Add(new Frame { seconds = (float)(Time.timeAsDouble - begin), stage = stage,
                            hp = stats.CurrentHealth, maximum = stats.MaxHealth, power = stats.AttackPower, hearts = visible,
                            bonus = 1 / effects.GetAttackCooldownMultiplier() - 1, interval = view.RangedInterval, loss = initial - enemy.Stats.CurrentHealth });
                        if (i % 2 == 0)
                        {
                            var tex = ScreenCapture.CaptureScreenshotAsTexture();
                            File.WriteAllBytes(Path.Combine(folder, (i / 2).ToString("D3") + ".jpg"), tex.EncodeToJPG(93));
                            UnityEngine.Object.Destroy(tex);
                        }
                    }
                }
                int[] hp = { 10,8,5,5,1,1,1,1 };
                int[] maximum = { 10,8,10,8,10,8,2,1 };
                for (int stage = 0; stage < 8; stage++)
                {
                    float expectedPower = stage % 2 == 1 ? 13 : 10;
                    float speed = hp[stage] * 4 <= maximum[stage] ? 1.4f : hp[stage] * 2 <= maximum[stage] ? 1.2f : 1f;
                    string expectedHearts = string.Concat(Enumerable.Range(0, (maximum[stage]+1)/2)
                        .Select(n => Mathf.Clamp(hp[stage]-n*2,0,2).ToString()));
                    Check(report.frames.Skip(stage*72).Take(72).All(v => v.hp == hp[stage] && v.maximum == maximum[stage] &&
                        v.power == expectedPower && v.hearts == expectedHearts && Mathf.Abs(v.interval-.75f/speed)<.0001f),
                        "native HUD, actual HP, power and attack timing for stage " + stage);
                    Equal(expectedPower, report.contactDamage[stage], "actual BCell damage in stage " + stage);
                }
                Check(report.launches.Count == 8 && report.contacts.Count == 8, "all eight W inputs launched and hit once");
                Equal(92, initial - enemy.Stats.CurrentHealth, "actual BCell total HP lost");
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
