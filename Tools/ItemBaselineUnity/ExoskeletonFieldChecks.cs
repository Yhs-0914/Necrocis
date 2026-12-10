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
    public static class ExoskeletonFieldChecks
    {
        [Serializable] private class Trial
        {
            public float speed, distance, incoming, hpBefore, hpAfter;
            public List<float> frameHp = new List<float>();
        }
        [Serializable] private class Report : HubItemReport
        {
            public List<Trial> trials = new List<Trial>();
        }
        private static Report report;
        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("armorField", report, Compare, allowGameView: true);
        }

        private static IEnumerator Compare(PlayerController owner)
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
            var start = FindFlatFieldLane(biome, entry, entry.y - biome.GetGroundHeight(entry));
            foreach (var s in UnityEngine.Object.FindObjectsByType<EnemySpawner>(FindObjectsSortMode.None)) s.enabled = false;
            foreach (var s in UnityEngine.Object.FindObjectsByType<BiomeEliteFieldSpawner>(FindObjectsSortMode.None)) s.enabled = false;
            foreach (var hazard in UnityEngine.Object.FindObjectsByType<IntestineTransitHazard>(FindObjectsSortMode.None)) hazard.enabled = false;
            foreach (var e in EnemyController.ActiveEnemyControllers.ToArray()) e.gameObject.SetActive(false);

            var rule = AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>("Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset")
                .GetEnemySpawnRules().First(r => r.name == "BCell");
            var catalog = Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            var settings = InputSystem.settings;
            var local = UnityEngine.Object.Instantiate(settings);
            local.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            local.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = local;
            var keyboard = InputSystem.AddDevice<Keyboard>("070 walking comparison");
            var stats = owner.Stats.RuntimeStats;
            float fixedStep = Time.fixedDeltaTime, captureStep = Time.captureDeltaTime;
            Time.fixedDeltaTime = Time.captureDeltaTime = 1f / 32;
            try
            {
                for (int n = 0; n < 2; n++)
                {
                    owner.SpawnAt(start);
                    owner.FaceDirection(PlayerController.Direction.Right);
                    owner.HealthComponent.ResetHealth();
                    if (n == 1)
                    {
                        var ui = owner.GetComponent<PlayerItemInventoryUI>();
                        Check(ui.RequestReward(new[] { "exoskeleton" }, _ => {}), "070 offered on terrain");
                        Get<Transform>(ui, "cardContainer").GetComponentsInChildren<Button>().Single().onClick.Invoke();
                        Check(!ui.IsOpen && inv.ContainsItem("exoskeleton"), "actual reward button grants 070");
                    }
                    DontStarveCamera.Instance.SnapToTarget();
                    yield return new WaitForSeconds(.75f);
                    var trial = new Trial { speed = stats.MoveSpeed, hpBefore = stats.CurrentHealth };
                    report.trials.Add(trial);
                    var pos = owner.transform.position;
                    var dir = Path.Combine(Path.GetDirectoryName(HubItemPlayMode.ReportPath), n == 0 ? "before" : "after");
                    Directory.CreateDirectory(dir);
                    EnemyController enemy = null;
                    for (int frame = 0; frame < 112; frame++)
                    {
                        if (frame == 10) InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.RightArrow));
                        if (frame == 32) InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                        if (frame == 41)
                        {
                            trial.distance = owner.transform.position.x - pos.x;
                            Vector3 spawn = owner.transform.position - Vector3.right * 3.5f;
                            spawn.y = biome.GetGroundHeight(spawn) + rule.heightOffset;
                            var obj = new GameObject("070 BCell damage comparison");
                            enemy = obj.AddComponent<EnemyController>();
                            var balance = new MonsterBalanceRuntime(rule.monsterDefinition, catalog.difficultyCatalog.Get(GameDifficulty.Normal), catalog.progression, 0);
                            enemy.Configure(null, rule, spawn, spawn, balance);
                            enemy.SetAiSuppressed(true);
                            // Control projectile power in both trials so the half-heart comparison is visible.
                            enemy.Stats.SetBaseStat(CharacterStatType.AttackPower, 4);
                            trial.incoming = enemy.Stats.AttackPower;
                        }
                        if (frame == 54) Check(enemy.TryPerformAttack(10f), "BCell fires its projectile");
                        yield return null;
                        yield return new WaitForEndOfFrame();
                        if (frame % 2 != 0) continue;
                        trial.frameHp.Add(stats.CurrentHealth);
                        var screen = ScreenCapture.CaptureScreenshotAsTexture();
                        File.WriteAllBytes(Path.Combine(dir, frame.ToString("D3") + ".jpg"), screen.EncodeToJPG(90));
                        UnityEngine.Object.Destroy(screen);
                    }
                    trial.hpAfter = stats.CurrentHealth;
                    Equal(n == 0 ? 4 : 1, trial.hpBefore - trial.hpAfter, "actual projectile HP loss");
                    enemy.gameObject.SetActive(false);
                    UnityEngine.Object.Destroy(enemy.gameObject);
                }
                var a = report.trials[0];
                var b = report.trials[1];
                Equal(a.speed * .6f, b.speed, "walking stat with armor");
                Check(a.distance > 1 && Math.Abs(b.distance / a.distance - .6f) < .035f,
                    "equal-duration input measures walking distance ratio " + b.distance / a.distance);
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings = settings;
                UnityEngine.Object.Destroy(local);
                Time.fixedDeltaTime = fixedStep;
                Time.captureDeltaTime = captureStep;
            }
        }
    }
}
