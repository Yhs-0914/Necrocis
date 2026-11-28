// Diagnostic only: copy into a marked disposable project's Editor/W0 folder.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using Necrocis;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace NecrocisEditor
{
    public static class HealthHeartUnitChecks
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        [Serializable] private sealed class IsolationMarker { public string sourceRoot, projectRoot; }
        [Serializable] private sealed class ItemBundle { public List<SavedItemStateData> items; }
        [Serializable] private sealed class Report
        {
            public string status = "RUNNING", failure, unityVersion, projectRoot, saveRoot;
            public string scope = "Actual isolated MainMenu-to-Hub HP and heart sprite/state checks. No screenshot or visual layout approval. Combat observations do not adopt new policy.";
            public int menuFrame, hubFrame, finalFrame, integerStates, zeroSpriteStates, itemTransitions, saveRestores, fractionalSteps;
            public bool headless = true;
            public List<string> checks = new List<string>();
            public List<string> consoleErrors = new List<string>();
        }
        private static Report report;
        private static string reportPath, saveRoot;
        private static double deadline, beginPlayAt;
        private static int phase, initialFrame, hubFrame;
        private static bool active, finishing, previousOptionsEnabled;
        private static EnterPlayModeOptions previousOptions;

        public static void Run()
        {
            string projectRoot = RequireIsolatedCopy();
            if (EditorApplication.isPlayingOrWillChangePlaymode) throw new InvalidOperationException("Begin checks in Edit Mode.");
            reportPath = Path.GetFullPath(Argument("-healthReport") ?? "output/health-heart-unit-checks.json");
            if (Within(reportPath, Path.Combine(projectRoot, "Assets")) || Within(reportPath, Path.Combine(projectRoot, "Packages"))
                || Within(reportPath, Path.Combine(projectRoot, "ProjectSettings")))
                throw new InvalidOperationException("Report cannot be written into game assets/settings.");
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
            saveRoot = Path.Combine(projectRoot, "tmp", "health-unit-saves-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(saveRoot);
            PlayerSettings.companyName = "NecrocisHealthAudit";
            PlayerSettings.productName = "HeartUnitChecks_" + Guid.NewGuid().ToString("N");
            report = new Report { unityVersion = Application.unityVersion, projectRoot = projectRoot, saveRoot = saveRoot };
            phase = 0; active = true; finishing = false;
            SaveService.UseStorageRootForTests(saveRoot);
            previousOptionsEnabled = EditorSettings.enterPlayModeOptionsEnabled;
            previousOptions = EditorSettings.enterPlayModeOptions;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            Application.runInBackground = true;
            Application.logMessageReceived += ObserveLog;
            EditorApplication.playModeStateChanged += OnPlayState;
            EditorApplication.update += Tick;
            deadline = EditorApplication.timeSinceStartup + 240;
            EditorSceneManager.OpenScene("Assets/_Project/Scenes/MainMenu.unity", OpenSceneMode.Single);
            beginPlayAt = EditorApplication.timeSinceStartup + 2;
        }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void IsolateStorage() { if (active) SaveService.UseStorageRootForTests(saveRoot); }
        private static void Tick()
        {
            if (!active || finishing) return;
            try
            {
                if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Health audit timed out.");
                if (EditorApplication.isCompiling) return;
                if (!EditorApplication.isPlaying)
                {
                    if (!EditorApplication.isPlayingOrWillChangePlaymode && phase == 0
                        && EditorApplication.timeSinceStartup >= beginPlayAt) EditorApplication.isPlaying = true;
                    return;
                }
                if (phase == 0) { initialFrame = Time.frameCount; phase = 1; return; }
                if (phase == 1)
                {
                    if (Time.frameCount < initialFrame + 5) return;
                    var menu = UnityEngine.Object.FindFirstObjectByType<MainMenuController>();
                    if (menu == null || menu.NewGameButton == null || menu.NormalDifficultyButton == null) return;
                    Check(SceneManager.GetActiveScene().name == "MainMenu", "actual MainMenu scene is active");
                    Check(!SaveService.HasContinueSave(GameDifficulty.Normal), "fresh isolated save has no continue slot");
                    report.menuFrame = Time.frameCount;
                    menu.NewGameButton.onClick.Invoke();
                    Check(menu.DifficultyOverlay.activeSelf, "New Game opens difficulty selection");
                    menu.NormalDifficultyButton.onClick.Invoke(); phase = 2; return;
                }
                if (phase == 2)
                {
                    if (SceneManager.GetActiveScene().name != "Hub") return;
                    hubFrame = Time.frameCount; phase = 3; return;
                }
                if (Time.frameCount < hubFrame + 30) return;
                report.hubFrame = hubFrame; report.finalFrame = Time.frameCount;
                Check(report.finalFrame >= hubFrame + 30, "Hub advances at least 30 frames");
                var players = UnityEngine.Object.FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
                Check(players.Length == 1, "exactly one active player");
                var player = players[0];
                var inventory = player.GetComponent<PlayerItemManager>();
                var stats = player.GetComponent<PlayerStats>();
                var health = player.GetComponent<Health>();
                var hud = UnityEngine.Object.FindFirstObjectByType<PlayerHeartUI>();
                Check(inventory != null && stats != null && health != null && hud != null, "actual Hub HP/inventory/UI components exist");
                Check(SaveService.HasActiveSession && !SaveService.IsRestorePending, "Normal session restoration completed");
                Check(inventory.ItemCount == 0, "fresh Hub has no items");
                Check(Get<MonoBehaviour>(hud, "health") == health, "actual HUD is bound to the active player's Health");
                Check(Get<int>(hud, "healthPerHeart") == 2, "actual Hub heart mapping is two HP per heart");
                Check(Get<Sprite>(hud, "fullHeartSprite") != null && Get<Sprite>(hud, "halfHeartSprite") != null,
                    "actual full and half heart sprites are assigned");
                Check(Get<Sprite>(hud, "fullHeartSprite") != Get<Sprite>(hud, "halfHeartSprite"), "full and half sprites are distinct");
                CheckFallback();
                CheckIntegerStates(stats, health, hud);
                CheckRepeatableHealthItems(inventory, stats, health, hud);
                CheckFractionalEffects(inventory, stats, health, hud);
                CheckPenaltyItems(inventory, stats, health, hud);
                CheckRevival(inventory, stats, health, hud);
                CheckReflectionUsesActualLoss(player, inventory, stats, health, hud);
                Stop(null);
            }
            catch (Exception error) { Stop(error.ToString()); }
        }
        private static void CheckFallback()
        {
            var fallback = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Art/Generated/FinalBoss/FinalBossPlayerFallback.prefab");
            Check(fallback != null, "actual FinalBoss fallback asset exists");
            var hud = fallback.GetComponentInChildren<PlayerHeartUI>(true);
            Check(hud != null && Get<int>(hud, "healthPerHeart") == 2, "fallback HUD uses two HP per heart");
            Check(Get<Sprite>(hud, "fullHeartSprite") != null && Get<Sprite>(hud, "halfHeartSprite") != null,
                "fallback full/half sprites assigned");
        }
        private static void CheckIntegerStates(PlayerStats stats, Health health, PlayerHeartUI hud)
        {
            foreach (int maximum in new[] { 10, 11, 12, 19, 20 })
            {
                stats.RuntimeStats.SetBaseStat(CharacterStatType.MaxHealth, maximum, true);
                for (int current = 1; current <= maximum; current++)
                {
                    stats.RuntimeStats.SetCurrentHealth(current);
                    AssertState(stats, health, hud, current, maximum, "integer " + current + "/" + maximum);
                    report.integerStates++;
                }
                // SetCurrentHealth deliberately preserves a living minimum. Probe zero display without killing the scene player.
                Invoke(hud, "RefreshHearts", 0f, (float)maximum);
                AssertSprites(hud, 0, maximum, "zero sprite-only boundary /" + maximum);
                report.zeroSpriteStates++;
                stats.RuntimeStats.SetCurrentHealth(maximum);

            }
            stats.RuntimeStats.SetBaseStat(CharacterStatType.MaxHealth, 25, true);
            AssertState(stats, health, hud, 20, 20, "player capacity capped at ten hearts");
        }
        private static void CheckRepeatableHealthItems(PlayerItemManager inventory, PlayerStats stats, Health health, PlayerHeartUI hud)
        {
            Reset(inventory, stats, health, 10, 6);
            for (int i = 1; i <= 3; i++)
            {
                Acquire(inventory, "vital_cell");
                AssertState(stats, health, hud, 6 + i, 10 + i, "vital_cell stack " + i);
                report.itemTransitions++;
            }
            Acquire(inventory, "vital_organ");
            AssertState(stats, health, hud, 11, 15, "vital_organ adds two HP and heals two HP");
            report.itemTransitions++;
            var saved = JsonUtility.FromJson<ItemBundle>(JsonUtility.ToJson(new ItemBundle { items = inventory.CaptureSavedItems() })).items;
            Check(saved.Count == 4 && saved.Count(item => item.itemId == "vital_cell") == 3, "JSON retains individual HP stacks");
            Check(inventory.RemoveItem("vital_cell"), "remove one cell");
            AssertState(stats, health, hud, 11, 14, "one-cell removal lowers maximum by one without removing other stacks");
            report.itemTransitions++;
            Check(inventory.RemoveItem("vital_organ"), "remove one organ");
            AssertState(stats, health, hud, 11, 12, "organ removal lowers maximum by two");
            report.itemTransitions++;
            for (int pass = 0; pass < 2; pass++)
            {
                inventory.ClearAllItems();
                stats.RuntimeStats.SetCurrentHealth(5);
                inventory.RestoreSavedItems(saved);
                AssertState(stats, health, hud, 5, 15, "manager restore adds maximum only; no acquisition healing pass " + pass);
                Check(inventory.ItemCount == 4, "restore retains four individual HP items");
                report.saveRestores++;
            }
            stats.RuntimeStats.SetCurrentHealth(15);
            Check(inventory.RemoveItem("vital_cell"), "remove one cell at full HP");
            AssertState(stats, health, hud, 14, 14, "full HP removal clamps one HP to the lower maximum");
            report.itemTransitions++;
            Reset(inventory, stats, health, 10, 10);
        }
        private static void CheckFractionalEffects(PlayerItemManager inventory, PlayerStats stats, Health health, PlayerHeartUI hud)
        {
            Reset(inventory, stats, health, 10, 6);
            var healSource = stats.GetHealthEffectSource("heart-audit-heal", "audit:heal");
            for (int step = 1; step <= 4; step++)
            {
                stats.Heal(.25f, healSource);
                AssertState(stats, health, hud, step == 4 ? 7 : 6, 10, "quarter HP healing step " + step);
                Equal(step == 4 ? 0 : .25f * step, stats.RuntimeStats.HealingRemainder(healSource), "healing remainder step " + step);
                report.fractionalSteps++;
            }
            Reset(inventory, stats, health, 10, 10);
            var damageSource = HealthEffectSource.ForOwner(stats, "heart-audit-damage");
            for (int step = 1; step <= 4; step++)
            {
                stats.RuntimeStats.ApplyDamage(.25f, damageSource);
                AssertState(stats, health, hud, step == 4 ? 9 : 10, 10, "quarter HP backend damage step " + step);
                Equal(step == 4 ? 0 : .25f * step, stats.RuntimeStats.DamageRemainder(damageSource), "damage remainder step " + step);
                report.fractionalSteps++;
            }
        }
        private static void CheckPenaltyItems(PlayerItemManager inventory, PlayerStats stats, Health health, PlayerHeartUI hud)
        {
            Reset(inventory, stats, health, 10, 10);
            var ids = new[] { "forbidden_growth", "overclock_nerve", "imperfect_regeneration" };
            for (int index = 0; index < ids.Length; index++)
            {
                Acquire(inventory, ids[index]);
                int expected = 10 - (index + 1) * 2;
                AssertState(stats, health, hud, expected, expected, ids[index] + " penalty removes one whole heart");
                report.itemTransitions++;
            }
            for (int index = 0; index < ids.Length; index++)
            {
                Check(inventory.RemoveItem(ids[index]), "remove penalty " + ids[index]);
                AssertState(stats, health, hud, 4, 4 + (index + 1) * 2, "penalty removal restores maximum without healing " + ids[index]);
                report.itemTransitions++;
            }
        }
        private static void CheckRevival(PlayerItemManager inventory, PlayerStats stats, Health health, PlayerHeartUI hud)
        {
            foreach (int maximum in new[] { 10, 3 })
            {
                Reset(inventory, stats, health, maximum, maximum);
                inventory.SplitRegenerationUsedForRun = false;
                Acquire(inventory, "split_regeneration");
                var coordinator = stats.GetComponent<PlayerDamageCoordinator>();
                var result = coordinator.ApplyBypassDamage(100f, HealthEffectSource.ForOwner(stats, "heart-audit-revival-" + maximum));
                Check(result.Revived && !result.Died, "actual damage coordinator consumes revival at MaxHP " + maximum);
                AssertState(stats, health, hud, Math.Min(4, maximum), maximum, "revival uses four HP (two hearts) capped by MaxHP " + maximum);
                Check(inventory.SplitRegenerationUsedForRun, "revival consumed once at MaxHP " + maximum);
                report.itemTransitions++;
            }
        }
        private static void CheckReflectionUsesActualLoss(PlayerController player, PlayerItemManager inventory, PlayerStats stats, Health health, PlayerHeartUI hud)
        {
            Reset(inventory, stats, health, 10, 10);
            Acquire(inventory, "exoskeleton"); Acquire(inventory, "reflective_skin");
            var go = new GameObject("HealthAuditEnemy");
            try
            {
                var enemy = go.AddComponent<EnemyController>();
                var position = player.transform.position + new Vector3(10, 0, 0);
                enemy.Configure(null, new EnemySpawnRuleConfig { name = "HealthUnitAudit", maxHealth = 100, expReward = 0 }, position, position);
                var request = new EnemyDamageRequest(1f, enemy);
                var effects = player.GetComponent<PlayerItemCombatEffects>();
                var result = player.GetComponent<PlayerDamageCoordinator>().TryApplyIncoming(request);
                Check(result.HitAccepted && result.HpBlock == DamageBlockReason.None, "reflection observation accepts incoming hit");
                float reflected = enemy.Stats.DamageRemainder(effects.GetItemHealthEffectSource("reflective_skin", "reflection"));
                float pending = stats.RuntimeStats.DamageRemainder(request.EffectSource);
                AssertState(stats, health, hud, 10, 10, "first reduced fractional hit does not remove a half-heart yet");
                Equal(0, result.HpApplied, "observed actual HP loss after first reduced hit");
                Equal(.75f, pending, "observed reduced player damage remainder");
                Equal(0, reflected, "no reflection accumulates when actual HP loss is zero");
            }
            finally { UnityEngine.Object.Destroy(go); }
        }
        private static void Reset(PlayerItemManager inventory, PlayerStats stats, Health health, int maximum, int current)
        {
            inventory.ClearAllItems();
            stats.RuntimeStats.SetBaseStat(CharacterStatType.MaxHealth, maximum, true);
            health.ResetHealth();
            stats.RuntimeStats.SetCurrentHealth(current);
        }
        private static void AssertState(PlayerStats stats, Health health, PlayerHeartUI hud, int current, int maximum, string label)
        {
            Equal(maximum, stats.MaxHealth, label + " PlayerStats maximum");
            Equal(current, stats.CurrentHealth, label + " PlayerStats current");
            Equal(maximum, health.MaxHealth, label + " Health maximum");
            Equal(current, health.CurrentHealth, label + " Health current");
            AssertSprites(hud, current, maximum, label);
        }
        private static void AssertSprites(PlayerHeartUI hud, int current, int maximum, string label)
        {
            var images = Get<List<Image>>(hud, "heartImages");
            var full = Get<Sprite>(hud, "fullHeartSprite");
            var half = Get<Sprite>(hud, "halfHeartSprite");
            var empty = Get<Sprite>(hud, "emptyHeartSprite");
            var emptyTint = Get<Color>(hud, "emptyHeartTint");
            Check(images.Count == (maximum + 1) / 2, label + " heart count is ceil(MaxHP/2)");
            for (int index = 0; index < images.Count; index++)
            {
                int expected = Math.Max(0, Math.Min(2, current - index * 2));
                Sprite expectedSprite = expected == 2 ? full : expected == 1 ? half : empty != null ? empty : full;
                Color expectedColor = expected == 0 && empty == null ? emptyTint : Color.white;
                Check(images[index] != null && images[index].sprite == expectedSprite && images[index].color == expectedColor,
                    label + " heart " + (index + 1) + " HP units=" + expected);
            }
        }
        private static T Get<T>(object instance, string field)
        {
            var info = instance.GetType().GetField(field, Fields);
            if (info == null) throw new MissingFieldException(instance.GetType().FullName, field);
            return (T)info.GetValue(instance);
        }
        private static void Invoke(object instance, string method, params object[] args)
            => instance.GetType().GetMethod(method, Fields).Invoke(instance, args);
        private static void Acquire(PlayerItemManager inventory, string id)
            => Check(inventory.TryAcquireItem(id, out var reason), "acquire " + id + " result=" + reason);
        private static void Check(bool value, string message)
        {
            if (!value) throw new InvalidOperationException(message);
            report.checks.Add(message);
        }
        private static void Equal(float expected, float actual, string label)
            => Check(!float.IsNaN(actual) && !float.IsInfinity(actual) && Math.Abs(expected - actual) < .00001f,
                label + " expected=" + expected.ToString("R", CultureInfo.InvariantCulture) + " actual=" + actual.ToString("R", CultureInfo.InvariantCulture));
        private static string RequireIsolatedCopy()
        {
            string root = Path.GetFullPath(Path.GetDirectoryName(Application.dataPath));
            string markerPath = Path.Combine(root, ".w0-isolated-project.json");
            if (!Application.isBatchMode || !File.Exists(markerPath)) throw new InvalidOperationException("Marked isolated batch project required.");
            var marker = JsonUtility.FromJson<IsolationMarker>(File.ReadAllText(markerPath));
            if (marker == null || string.IsNullOrEmpty(marker.sourceRoot) || string.IsNullOrEmpty(marker.projectRoot)
                || Path.GetFullPath(marker.projectRoot) != root || Path.GetFullPath(marker.sourceRoot) == root)
                throw new InvalidOperationException("Invalid isolation marker.");
            return root;
        }
        private static bool Within(string candidate, string parent)
            => candidate == parent || candidate.StartsWith(parent + Path.DirectorySeparatorChar, StringComparison.Ordinal);
        private static string Argument(string name)
        {
            var args = Environment.GetCommandLineArgs(); int index = Array.IndexOf(args, name);
            return index >= 0 && index + 1 < args.Length ? args[index + 1] : null;
        }
        private static void ObserveLog(string message, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                report.consoleErrors.Add(type + ": " + message + "\n" + stack);
        }
        private static void Stop(string failure)
        {
            if (finishing) return;
            report.failure = failure; finishing = true;
            if (EditorApplication.isPlaying) EditorApplication.isPlaying = false; else Finish();
        }
        private static void OnPlayState(PlayModeStateChange state)
        { if (finishing && state == PlayModeStateChange.EnteredEditMode) Finish(); }
        private static void Finish()
        {
            active = false;
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= OnPlayState;
            Application.logMessageReceived -= ObserveLog;
            EditorSettings.enterPlayModeOptionsEnabled = previousOptionsEnabled;
            EditorSettings.enterPlayModeOptions = previousOptions;
            report.status = report.failure != null || report.consoleErrors.Count != 0 ? "FAIL" : "PASS";
            File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
            SaveService.ResetStaticStateForTests();
            EditorApplication.Exit(report.failure == null && report.consoleErrors.Count == 0 ? 0 : 1);
        }
    }
}
