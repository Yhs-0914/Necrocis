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
    public static class SplitRegenerationFieldChecks
    {
        [Serializable] private class Sample
        {
            public float hp;
            public double seconds;
            public bool used, invincible;
            public int impacts;
        }
        [Serializable] private class Report : HubItemReport
        {
            public List<Sample> frames = new List<Sample>();
            public List<Sample> impacts = new List<Sample>();
            public double observedRevivalSeconds;
            public float playerMaxHealth;
        }
        private static Report report;
        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("revivalField", report, Trial, allowGameView: true);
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
            var lane = FindFlatFieldLane(biome, entry, entry.y - biome.GetGroundHeight(entry));
            foreach (var spawner in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None)) spawner.enabled = false;
            foreach (var spawner in UnityEngine.Object.FindObjectsByType<BiomeEliteFieldSpawner>(FindObjectsSortMode.None)) spawner.enabled = false;
            foreach (var hazard in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None)) hazard.enabled = false;
            foreach (var e in EnemyController.ActiveEnemyControllers.ToArray()) e.gameObject.SetActive(false);
            owner.SpawnAt(lane);
            owner.FaceDirection(PlayerController.Direction.Left);
            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            Check(ui.RequestReward(new[] { "split_regeneration" }, _ => {}), "open 073 reward on terrain");
            Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
            Check(inv.ContainsItem("split_regeneration") && !ui.IsOpen, "normal reward button acquired 073");
            owner.Stats.RuntimeStats.SetCurrentHealth(1);
            report.playerMaxHealth = owner.Stats.MaxHealth;
            var rule = AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset")
                .GetEnemySpawnRules().First(r => r.name == "BCell");
            var catalog = Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            var pos = lane - Vector3.right * 3.5f;
            pos.y = biome.GetGroundHeight(pos) + rule.heightOffset;
            var obj = new GameObject("073 BCell projectile source");
            var enemy = obj.AddComponent<EnemyController>();
            enemy.Configure(null, rule, pos, pos, new MonsterBalanceRuntime(rule.monsterDefinition,
                catalog.difficultyCatalog.Get(GameDifficulty.Normal), catalog.progression, 0));
            enemy.SetAiSuppressed(true);
            Equal(1, enemy.Stats.AttackPower, "ordinary BCell attack power");
            DontStarveCamera.Instance.SnapToTarget();
            yield return new WaitForSeconds(.75f);

            var health = owner.HealthComponent;
            float oldStep = Time.captureDeltaTime;
            Time.captureDeltaTime = 1f / 32;
            var dir = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), "frames");
            Directory.CreateDirectory(dir);
            double start = Time.timeAsDouble, revivedAt = 0;
            bool inFlight = false;
            int count = 0;
            Sample Read() => new Sample { seconds = Time.timeAsDouble-start, hp = owner.Stats.CurrentHealth, used = inv.SplitRegenerationUsedForRun,
                invincible = health.IsInvincible, impacts = count };
            try
            {
                for (int frame = 0; frame < 150; frame++)
                {
                    if (frame == 12 || frame == 44 || frame == 94) Check(enemy.TryPerformAttack(10f), "fire real projectile " + frame);
                    yield return null;
                    yield return new WaitForEndOfFrame();
                    bool flying = EnemyProjectile.ActiveEnemyProjectiles.Any(p => p != null && p.IsLaunched);
                    if (inFlight && !flying)
                    {
                        count++;
                        report.impacts.Add(Read());
                        if (count == 1) revivedAt = Time.timeAsDouble;
                    }
                    inFlight = flying;
                    if (count > 0 && report.observedRevivalSeconds == 0 && !health.IsInvincible)
                        report.observedRevivalSeconds = Time.timeAsDouble - revivedAt;
                    if (frame % 2 != 0) continue;
                    report.frames.Add(Read());
                    var capture = ScreenCapture.CaptureScreenshotAsTexture();
                    File.WriteAllBytes(Path.Combine(dir, frame.ToString("D3") + ".jpg"), capture.EncodeToJPG(90));
                    UnityEngine.Object.Destroy(capture);
                }
            }
            finally { Time.captureDeltaTime = oldStep; }
            Check(count == 3, "all three projectiles hit the stationary player");
            Check(report.impacts.All(x => x.used) && report.impacts.Select(x => x.hp).SequenceEqual(new float[]{4,4,3}),
                "lethal hit revives, protected hit ignored, post-protection hit costs one");
            Check(report.impacts[1].seconds - report.impacts[0].seconds < 1.5 && report.impacts[2].seconds - report.impacts[0].seconds > 1.5,
                "impacts straddle revival deadline");
            Check(Math.Abs(report.observedRevivalSeconds - 1.5) <= 1d / 32 + 1e-6, "visible revival window is 1.5 game seconds to frame precision");
        }
    }
}
