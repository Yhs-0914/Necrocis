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
    public static class HyperplasiaHeartFieldChecks
    {
        private const string Id = "hyperplasia_heart";
        [Serializable]
        private class Frame
        {
            public int frame, hp, maximum;
            public float targetHealth, damage, seconds;
            public string hearts;
        }
        [Serializable]
        private class Contact
        {
            public string attack;
            public int frame, hp, maximum;
            public float damage, hpLost;
        }
        [Serializable]
        private class Report : HubItemReport
        {
            public float entryHeightAboveTerrain;
            public int hudX, hudY, hudWidth, hudHeight;
            public List<Frame> frames = new List<Frame>();
            public List<Contact> hits = new List<Contact>();
        }
        private static Report report;
        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("heartField", report, RunTrials, allowGameView: true);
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
            var keyboard = InputSystem.AddDevice<Keyboard>("HeartField");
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
                var pos = mouth;
                pos.x = owner.transform.position.x + 1.6f;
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
                var shooter = FieldEnemy("064 incoming projectile source", lane + Vector3.left * 5, 100);
                var target = FieldEnemy("064 BCell recipient", pos, 100);
                target.Stats.SetBaseStat(CharacterStatType.MaxHealth, 1000, true);
                var ui = owner.GetComponent<PlayerItemInventoryUI>();
                Check(ui.RequestReward(new[] { Id },
                                       _ =>
                                       {}),
                      "open 064 reward");
                Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
                Check(inv.ContainsItem(Id) && !ui.IsOpen, "selected actual heart reward");
                yield return new WaitForSeconds(.4f);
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
                string folder = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), "frames");
                Directory.CreateDirectory(folder);
                int tick = 0;
                double begin = Time.timeAsDouble;
                Contact last = null;
                var gate = new Gate();
                void OnTargetHP(CharacterStats _, CharacterHealthChangedEventArgs e)
                {
                    if (last != null && e.PreviousValue > e.CurrentValue)
                        last.hpLost += e.PreviousValue - e.CurrentValue;
                }
                target.Stats.HealthChanged += OnTargetHP;
                using (target.BindDamageGate(gate))
                {
                    gate.Callback = source =>
                    {
                        string kind = source.EffectId;
                        if (!kind.Contains("basic/melee") && !kind.Contains("basic/ranged"))
                            throw new InvalidOperationException("Unexpected target damage " + kind);
                        last = new Contact { attack = kind.Contains("basic/melee") ? "Q" : "W", frame = tick, hp = (int)stats.CurrentHealth,
                                             maximum = (int)stats.MaxHealth, damage = gate.Hits.Last().damage };
                        report.hits.Add(last);
                    };
                    try
                    {
                        for (tick = 0; tick < 480; tick++)
                        {
                            int stage = tick / 120, local = tick % 120;
                            if (local == 0 && (stage == 1 || stage == 2))
                            {
                                float amount = stage == 1 ? 5 : 4;
                                var from = shooter.transform.position;
                                from.y = owner.HitCollider.bounds.center.y;
                                var direction = owner.transform.position - from;
                                direction.y = 0;
                                var incoming = EnemyProjectile.Acquire(from, rule.projectileSprite, Vector3.one * .55f);
                                incoming.Launch(direction.normalized, amount / shooter.CreateAttackDamage(1f).Amount, 12f, 2f, shooter);
                            }
                            if (tick == 360)
                            {
                                var spot = owner.transform.position;
                                WorldRecoveryPickup.Spawn(new WorldRewardSaveData { id = "064-field-heart", biome = BiomeType.Intestine,
                                                                                    x = spot.x, y = spot.y, z = spot.z });
                            }
                            var keys = local == 38   ? new KeyboardState(Key.Q)
                                       : local == 81 ? new KeyboardState(Key.W)
                                                     : new KeyboardState();
                            InputSystem.QueueStateEvent(keyboard, keys);
                            yield return null;
                            yield return new WaitForEndOfFrame();
                            string hearts = string.Concat(heartImages.Select(h => h.sprite == half                             ? "1"
                                                                                  : h.sprite == full && h.color == Color.white ? "2"
                                                                                                                               : "0"));
                            report.frames.Add(new Frame { frame = tick, hp = (int)stats.CurrentHealth, maximum = (int)stats.MaxHealth,
                                                          hearts = hearts, targetHealth = target.Stats.CurrentHealth,
                                                          damage = attack.ReadBasicAttackDisplay().MeleeDamage,
                                                          seconds = (float)(Time.timeAsDouble - begin) });
                            if (tick % 2 == 0)
                            {
                                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                                File.WriteAllBytes(Path.Combine(folder, (tick / 2).ToString("D3") + ".jpg"), tex.EncodeToJPG(92));
                                UnityEngine.Object.Destroy(tex);
                            }
                        }
                    }
                    finally
                    {
                        target.Stats.HealthChanged -= OnTargetHP;
                    }
                }
                Check(report.hits.Count == 8, "four Q and four W hits on the same terrain BCell: " + report.hits.Count);
                var expectedHp = new[] { 10, 5, 1, 3 };
                var expectedDamage = new[] { 10f, 11.5f, 12.7f, 12.1f };
                for (int i = 0; i < 8; i++)
                {
                    var h = report.hits[i];
                    int n = i / 2;
                    Check(h.attack == (i % 2 == 0 ? "Q" : "W") && h.hp == expectedHp[n] && h.maximum == 10,
                          "native hit and HP at stage " + n + " actual " + h.attack + " " + h.hp);
                    Equal(expectedDamage[n], h.damage, "actual target hit damage after HP change");
                }
                Equal(92, 1000 - target.Stats.CurrentHealth, "separate Q and W ledgers each settled 46 HP");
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
