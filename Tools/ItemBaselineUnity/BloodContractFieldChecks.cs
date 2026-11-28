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
    public static class BloodContractFieldChecks
    {
        private const string Id = "blood_contract";
        [Serializable]
        private class Frame
        {
            public float seconds, hp, max;
            public int kills, hit, stage, earned, progress;
            public string hearts;
        }
        [Serializable]
        private class Report : HubItemReport
        {
            public List<Frame> frames = new List<Frame>();
            public List<string> contacts = new List<string>();
            public List<float> beforeHits = new List<float>(), afterHits = new List<float>();
            public float entryHeightAboveTerrain;
            public int hudX, hudY, hudWidth, hudHeight;
        }
        private static Report report;
        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("contractField", report, RunTrials, allowGameView: true);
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
            var keyboard = InputSystem.AddDevice<Keyboard>("ContractField");
            try
            {
                owner.SpawnAt(lane);
                owner.FaceDirection(PlayerController.Direction.Right);
                var stats = owner.Stats.RuntimeStats;
                stats.SetBaseStat(CharacterStatType.MaxHealth, 16, true);
                stats.SetCurrentHealth(11);
                stats.SetBaseStat(CharacterStatType.AttackPower, 10);
                stats.SetBaseStat(CharacterStatType.AttackSpeed, 1);
                yield return new WaitForSeconds(2);
                var mouth = FieldMuzzle(owner);
                var pos = mouth + Vector3.right * 4.5f;
                pos.y = biome.GetGroundHeight(pos) + rule.heightOffset;
                EnemyController FieldEnemy(string name, Vector3 position, float hp)
                {
                    var obj = new GameObject(name);
                    fixtures.Add(obj);
                    var foe = obj.AddComponent<EnemyController>();
                    foe.Configure(null, rule, position, position,
                                  new MonsterBalanceRuntime(rule.monsterDefinition, catalog.difficultyCatalog.Get(GameDifficulty.Normal),
                                                            catalog.progression, 0));
                    foe.SetAiSuppressed(true);
                    foe.SuppressExperienceReward = true;
                    foe.Stats.SetCurrentHealth(hp);
                    return foe;
                }
                var damageSource = FieldEnemy("063 incoming hit source", lane + Vector3.left * 5, 50);
                Acquire(Id);
                int kills = 0;
                void FastForwardTo(int total)
                {
                    while (kills < total)
                    {
                        var e = Enemy(lane + Vector3.left * 9);
                        e.SuppressExperienceReward = true;
                        e.TakeDamage(e.Stats.MaxHealth);
                        Check(e.IsDead, "setup kill reaches native defeat");
                        e.gameObject.SetActive(false);
                        kills++;
                    }
                }
                FastForwardTo(19);
                var target = FieldEnemy("063 milestone BCell", pos, 1);
                yield return new WaitForSeconds(.25f);
                var hud = UnityEngine.Object.FindFirstObjectByType<PlayerHeartUI>();
                var heartImages = Get<List<Image>>(hud, "heartImages");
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
                var full = Get<Sprite>(hud, "fullHeartSprite");
                var half = Get<Sprite>(hud, "halfHeartSprite");
                int launchedHostile = 0;
                int lastHit = -1;
                string folder = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), "frames");
                Directory.CreateDirectory(folder);
                float baseHP = stats.CurrentHealth;
                double begin = Time.timeAsDouble;
                int hits = 0;
                var probe = new Gate();
                IDisposable bound = target.BindDamageGate(probe);
                try
                {
                    void OnHP(CharacterStats _, CharacterHealthChangedEventArgs change)
                    {
                        float lost = change.PreviousValue - change.CurrentValue;
                        if (lost <= 0 || change.MaxValue != change.PreviousMaxValue)
                            return;
                        (kills < 80 ? report.beforeHits : report.afterHits).Add(lost);
                        hits++;
                    }
                    stats.HealthChanged += OnHP;
                    try
                    {
                        for (int i = 0; i < 510; i++)
                        {
                            if (i == 100)
                            {
                                FastForwardTo(79);
                                target = FieldEnemy("063 completion BCell", pos, 1);
                                bound.Dispose();
                                bound = target.BindDamageGate(probe);
                            }
                            if (i == 122 || i == 171 || i == 220 || i == 269 || i == 333 || i == 382 || i == 431 || i == 480)
                            {
                                // Use a real enemy projectile and the normal collision, defense and invulnerability paths.
                                float projectileY = owner.HitCollider.bounds.center.y;
                                Vector3 from = damageSource.transform.position;
                                from.y = projectileY;
                                Vector3 aim = owner.transform.position - from;
                                aim.y = 0;
                                var shot = EnemyProjectile.Acquire(from, rule.projectileSprite, Vector3.one * .55f);
                                float baseAmount = 1f / damageSource.CreateAttackDamage(1f).Amount;
                                shot.Launch(aim.normalized, baseAmount, 12f, 2f, damageSource);
                                launchedHostile++;
                            }
                            bool fire = i == 22 || i == 300;
                            InputSystem.QueueStateEvent(keyboard, fire ? new KeyboardState(Key.W) : new KeyboardState());
                            yield return null;
                            yield return new WaitForEndOfFrame();
                            if (target.IsDead && (kills == 19 || kills == 79))
                            {
                                kills++;
                                report.contacts.Add(kills + "th kill from W, HP=" + stats.CurrentHealth + "/" + stats.MaxHealth);
                            }
                            var saved = inv.CaptureSavedItems().Single(x => x.itemId == Id);
                            string visible = string.Concat(heartImages.Select(h => h.sprite == half                             ? "1"
                                                                                   : h.sprite == full && h.color == Color.white ? "2"
                                                                                                                                : "0"));
                            if (lastHit != hits || i == 509)
                            {
                                string expected =
                                    string.Concat(Enumerable.Range(0, ((int)stats.MaxHealth + 1) / 2)
                                                      .Select(n => Mathf.Clamp((int)stats.CurrentHealth - 2 * n, 0, 2).ToString()));
                                Check(visible == expected, "live integer heart sprites at hit " + hits);
                                lastHit = hits;
                            }
                            report.frames.Add(new Frame { hearts = visible, seconds = (float)(Time.timeAsDouble - begin),
                                                          hp = stats.CurrentHealth, max = stats.MaxHealth, kills = kills,
                                                          earned = saved.bloodContractHealthGainCount,
                                                          progress = saved.bloodContractKillProgress, hit = hits, stage = i });
                            if (i % 2 == 0)
                            {
                                var texture = ScreenCapture.CaptureScreenshotAsTexture();
                                File.WriteAllBytes(Path.Combine(folder, (i / 2).ToString("D3") + ".jpg"), texture.EncodeToJPG(93));
                                UnityEngine.Object.Destroy(texture);
                            }
                        }
                    }
                    finally
                    {
                        stats.HealthChanged -= OnHP;
                    }
                }
                finally
                {
                    bound.Dispose();
                }
                Check(kills == 80 && report.contacts.Count == 2 && probe.Hits.Count == 2,
                      "20th and 80th actual W hits killed terrain-bound BCells");
                Check(report.beforeHits.SequenceEqual(new[] { 1f, 1f, 1f, 2f }) && report.afterHits.SequenceEqual(new[] { 1f, 1f, 1f, 1f }),
                      "four valid hits before and after completion");
                Equal(baseHP + 4 - 9, stats.CurrentHealth, "field HP after four growths and eight incoming hits");
                Equal(20, stats.MaxHealth, "field final maximum");
                Check(launchedHostile == 8 && hits == 8, "eight actual hostile projectiles landed before and after completion");
                heartImages.Last().rectTransform.GetWorldCorners(corners);
                report.hudWidth = Mathf.CeilToInt(RectTransformUtility.WorldToScreenPoint(null, corners[2]).x) - report.hudX + 4;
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
