using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Necrocis;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class ImperfectRegenFieldChecks
    {
        private const string Id = "imperfect_regeneration";
        [Serializable] private class Frame
        {
            public double time, wait, cooldown;
            public int hp;
            public string hearts;
        }
        [Serializable] private class Report : HubItemReport
        {
            public List<Frame> frames = new List<Frame>();
            public List<double> hits = new List<double>(), heals = new List<double>();
            public int hudX, hudY, hudWidth, hudHeight, playerX, playerY, enemyX, enemyY;
        }
        private static Report r;
        public static void Run()
        {
            r = new Report();
            HubItemPlayMode.Run("imperfectField", r, Trial, allowGameView: true);
        }

        private static IEnumerator Trial(PlayerController owner)
        {
            Begin(owner);
            Reset();
            var portal = UnityEngine.Object.FindObjectsByType<HubBiomePortal>(FindObjectsSortMode.None)
                .First(p => p.IsActive && p.TargetBiome == BiomeType.Intestine);
            portal.TryEnterPortal(owner.gameObject);
            while (SceneManager.GetActiveScene().name != SceneLoader.SCENE_INTESTINE || SceneLoader.Instance.IsLoading) yield return null;
            for (int i = 0; i < 60; i++) yield return null;
            var biome = BiomeManager.Active;
            var entry = owner.transform.position;
            var ground = FindFlatFieldLane(biome, entry, entry.y - biome.GetGroundHeight(entry));
            foreach (var s in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None)) s.enabled = false;
            foreach (var s in UnityEngine.Object.FindObjectsByType<BiomeEliteFieldSpawner>(FindObjectsSortMode.None)) s.enabled = false;
            foreach (var h in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None)) h.enabled = false;
            foreach (var e in EnemyController.ActiveEnemyControllers.ToArray()) if (e != null) e.gameObject.SetActive(false);
            owner.SpawnAt(ground);
            owner.FaceDirection(PlayerController.Direction.Right);
            var stats = owner.Stats.RuntimeStats;
            stats.SetBaseStat(CharacterStatType.MaxHealth, 10, true);
            stats.SetCurrentHealth(10);
            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            Check(ui.RequestReward(new[] { Id }, _ => {}), "present 067 reward on terrain");
            Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Check(inv.ContainsItem(Id) && !ui.IsOpen && stats.CurrentHealth == 8 && stats.MaxHealth == 8, "actual reward selected, full 8/8");
            var rule = AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset")
                .GetEnemySpawnRules().First(x => x.name == "BCell");
            var catalog = Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            var pos = ground + Vector3.right * 3.5f;
            pos.y = biome.GetGroundHeight(pos) + rule.heightOffset;
            var go = new GameObject("067 BCell");
            fixtures.Add(go);
            var enemy = go.AddComponent<EnemyController>();
            enemy.Configure(null, rule, pos, pos, new MonsterBalanceRuntime(rule.monsterDefinition,
                catalog.difficultyCatalog.Get(GameDifficulty.Normal), catalog.progression, 0));
            enemy.SetAiSuppressed(true);
            enemy.Stats.SetBaseStat(CharacterStatType.AttackPower, 1);
            var camera = DontStarveCamera.GetActiveCamera();
            DontStarveCamera.Instance.SnapToTarget();
            yield return new WaitForSeconds(.6f);
            var hud = UnityEngine.Object.FindFirstObjectByType<PlayerHeartUI>();
            var hearts = Get<List<Image>>(hud, "heartImages");
            var full = Get<Sprite>(hud, "fullHeartSprite");
            var half = Get<Sprite>(hud, "halfHeartSprite");
            var corners = new Vector3[4];
            var points = new List<Vector2>();
            foreach (var heart in hearts)
            {
                heart.rectTransform.GetWorldCorners(corners);
                points.AddRange(corners.Select(p => RectTransformUtility.WorldToScreenPoint(null, p)));
            }
            r.hudX = Mathf.FloorToInt(points.Min(p => p.x)) - 3;
            r.hudY = Screen.height - Mathf.CeilToInt(points.Max(p => p.y)) - 3;
            r.hudWidth = Mathf.CeilToInt(points.Max(p => p.x)) + 3 - r.hudX;
            r.hudHeight = Screen.height - Mathf.FloorToInt(points.Min(p => p.y)) + 3 - r.hudY;
            var screenPlayer = camera.WorldToScreenPoint(owner.transform.position);
            var screenEnemy = camera.WorldToScreenPoint(enemy.transform.position);
            r.playerX = (int)screenPlayer.x; r.playerY = Screen.height - (int)screenPlayer.y;
            r.enemyX = (int)screenEnemy.x; r.enemyY = Screen.height - (int)screenEnemy.y;
            string dir = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath),"frames");
            Directory.CreateDirectory(dir);
            Time.captureDeltaTime = 1f / 32;
            double start = Time.timeAsDouble;
            void Record(CharacterStats _, CharacterHealthChangedEventArgs e)
            {
                if (e.CurrentValue < e.PreviousValue) r.hits.Add(Time.timeAsDouble - start);
                if (e.CurrentValue > e.PreviousValue) r.heals.Add(Time.timeAsDouble - start);
            }
            stats.HealthChanged += Record;
            try
            {
                for (int i = 0; i < 740; i++)
                {
                    if (i == 16 || i == 52 || i == 166 || i == 600)
                        Check(enemy.TryPerformAttack(10f), "BCell starts its attack at frame " + i);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    if (i % 2 != 0) continue;
                    var state = inv.CaptureSavedItems().Single(s => s.itemId == Id);
                    string units = string.Concat(hearts.Select(h => h.sprite == half ? "1" : h.sprite == full && h.color == Color.white ? "2" : "0"));
                    int hp = (int)stats.CurrentHealth;
                    Check(units.Sum(ch => ch - '0') == hp, "native HUD matches current HP");
                    var frame = new Frame { time = Time.timeAsDouble - start, hp = hp, hearts = units,
                        wait = state.imperfectRegenHealRemaining, cooldown = state.imperfectRegenCooldownRemaining };
                    r.frames.Add(frame);
                    var tex = ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(dir,(i/2).ToString("D3")+".jpg"), tex.EncodeToJPG(90));
                    UnityEngine.Object.Destroy(tex);
                }
            }
            finally { stats.HealthChanged -= Record; }
            Check(r.hits.Count == 4 && r.heals.Count == 2, "four BCell hits and two recovery events");
            Check(r.hits[1] - r.hits[0] < 2 && r.hits[2] < r.heals[0] + 15 && r.hits[3] >= r.heals[0] + 15, "pending, cooldown, rearmed hit");
            for (int i = 0; i < 2; i++)
                Check(Math.Abs(r.heals[i] - r.hits[i*3] - 2) <= .032, "heal at two seconds of its trigger");
            Check(stats.CurrentHealth == 6, "final HP after four hits and two half-heart heals");
        }
    }
}
