// Copied into an isolated project's Editor folder by run.mjs. Never installed in gameplay.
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

namespace NecrocisEditor
{
    public static class ItemBaselineW0Checks
    {
        private const string MainMenu = "Assets/_Project/Scenes/MainMenu.unity";
        private const string Fallback = "Assets/_Project/Art/Generated/FinalBoss/FinalBossPlayerFallback.prefab";
        private static Report report;
        private static string outputDirectory, saveRoot;
        private static double deadline, beginPlayAt;
        private static int phase, initialFrame, hubFrame;
        private static bool active, finishing;
        private static bool previousOptionsEnabled;
        private static EnterPlayModeOptions previousOptions;

        [Serializable] private sealed class Report
        {
            public string unityVersion, sourceProject, saveRoot, playerPrefsCompany, playerPrefsProduct;
            public string status = "RUNNING", failure;
            public int menuFrame, hubFrame, finalFrame, runtimeCatalogCount;
            public bool headless = true, visualLayoutVerified = false;
            public List<string> checks = new List<string>();
            public List<string> consoleErrors = new List<string>();
            public List<NumericValue> values = new List<NumericValue>();
            public List<CatalogEntry> catalog = new List<CatalogEntry>();
            public int hubDefaultDifferences, fallbackDefaultDifferences;
        }
        [Serializable] private sealed class NumericValue
        {
            public string field;
            public double codeDefault, hubRuntime, fallbackAsset;
        }
        [Serializable] private sealed class CatalogEntry
        {
            public string id, name, description, category;
            public bool hasIcon;
        }
        [Serializable] private sealed class SavedBundle
        {
            public List<SavedItemStateData> items;
        }

        [Serializable] private sealed class IsolationMarker
        {
            public string sourceRoot, projectRoot;
        }

        private static void RequireIsolatedCopy()
        {
            string root = Path.GetFullPath(Path.GetDirectoryName(Application.dataPath));
            string markerPath = Path.Combine(root, ".w0-isolated-project.json");
            if (!Application.isBatchMode || !File.Exists(markerPath))
                throw new InvalidOperationException("W0 checks require the marked disposable batch copy created by run.mjs.");
            var marker = JsonUtility.FromJson<IsolationMarker>(File.ReadAllText(markerPath));
            if (marker == null || string.IsNullOrEmpty(marker.sourceRoot) || string.IsNullOrEmpty(marker.projectRoot)
                || Path.GetFullPath(marker.projectRoot) != root || Path.GetFullPath(marker.sourceRoot) == root)
                throw new InvalidOperationException("Invalid W0 isolation marker.");
        }

        public static void RunExistingItemChecks()
        {
            RequireIsolatedCopy();
            PlayerSettings.companyName = "NecrocisW0";
            PlayerSettings.productName = "ExistingItemChecks_" + Guid.NewGuid().ToString("N");
            SaveService.UseStorageRootForTests(Path.GetFullPath("tmp/w0-existing-item-saves"));
            double readyAt = EditorApplication.timeSinceStartup + 2.0;
            EditorApplication.CallbackFunction start = null;
            start = () =>
            {
                if (EditorApplication.timeSinceStartup < readyAt || EditorApplication.isCompiling) return;
                EditorApplication.update -= start;
                ItemBalanceReviewChecks.Run();
            };
            EditorApplication.update += start;
        }

        public static void RunCampaignChecks()
        {
            RequireIsolatedCopy();
            PlayerSettings.companyName = "NecrocisW0";
            PlayerSettings.productName = "CampaignChecks_" + Guid.NewGuid().ToString("N");
            SaveService.UseStorageRootForTests(Path.GetFullPath("tmp/w0-campaign-saves"));
            CampaignBalanceChecks.Run();
        }

        public static void Run()
        {
            RequireIsolatedCopy();
            if (!Application.isBatchMode || EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Use an isolated batch project in Edit Mode.");
            outputDirectory = Path.GetFullPath(Argument("-w0Report") ?? "output/w0-hub");
            Directory.CreateDirectory(outputDirectory);
            saveRoot = Path.GetFullPath("tmp/w0-hub-saves-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(saveRoot);
            // These identities are changed only in the disposable test copy, before any menu Awake.
            PlayerSettings.companyName = "NecrocisW0";
            PlayerSettings.productName = "ItemBaseline_" + Guid.NewGuid().ToString("N");
            report = new Report
            {
                unityVersion = Application.unityVersion,
                sourceProject = Directory.GetCurrentDirectory(),
                saveRoot = saveRoot,
                playerPrefsCompany = PlayerSettings.companyName,
                playerPrefsProduct = PlayerSettings.productName
            };
            active = true;
            SaveService.UseStorageRootForTests(saveRoot);
            previousOptionsEnabled = EditorSettings.enterPlayModeOptionsEnabled;
            previousOptions = EditorSettings.enterPlayModeOptions;
            EditorSettings.enterPlayModeOptionsEnabled = true;
            EditorSettings.enterPlayModeOptions = EnterPlayModeOptions.DisableDomainReload;
            Application.runInBackground = true;
            Application.logMessageReceived += ObserveLog;
            EditorApplication.playModeStateChanged += OnPlayState;
            EditorApplication.update += Tick;
            deadline = EditorApplication.timeSinceStartup + 180;
            EditorSceneManager.OpenScene(MainMenu, OpenSceneMode.Single);
            // Let startup/index callbacks finish in Edit Mode; still record any console error.
            beginPlayAt = EditorApplication.timeSinceStartup + 2.0;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void IsolateRuntimeStorage()
        {
            if (active) SaveService.UseStorageRootForTests(saveRoot);
        }

        private static void Tick()
        {
            if (!active || finishing) return;
            try
            {
                if (EditorApplication.timeSinceStartup > deadline)
                    throw new TimeoutException("MainMenu/Hub probe did not finish within 180 seconds.");
                if (EditorApplication.isCompiling) return;
                if (!EditorApplication.isPlaying)
                {
                    if (!EditorApplication.isPlayingOrWillChangePlaymode && phase == 0
                        && EditorApplication.timeSinceStartup >= beginPlayAt) EditorApplication.isPlaying = true;
                    return;
                }
                if (phase == 0)
                {
                    initialFrame = Time.frameCount;
                    phase = 1;
                    return;
                }
                if (phase == 1)
                {
                    if (Time.frameCount < initialFrame + 5) return;
                    var menu = UnityEngine.Object.FindFirstObjectByType<MainMenuController>();
                    if (menu == null || menu.NewGameButton == null || menu.NormalDifficultyButton == null) return;
                    Check(SceneManager.GetActiveScene().name == "MainMenu", "real MainMenu scene is active");
                    report.menuFrame = Time.frameCount;
                    Check(!SaveService.HasContinueSave(GameDifficulty.Normal), "fresh isolated save has no continue slot");
                    menu.NewGameButton.onClick.Invoke();
                    Check(menu.DifficultyOverlay.activeSelf, "New Game callback opens difficulty selection");
                    menu.NormalDifficultyButton.onClick.Invoke();
                    phase = 2;
                    return;
                }
                if (phase == 2)
                {
                    if (SceneManager.GetActiveScene().name != "Hub") return;
                    hubFrame = Time.frameCount;
                    phase = 3;
                    return;
                }
                if (Time.frameCount < hubFrame + 30) return;
                report.hubFrame = hubFrame;
                report.finalFrame = Time.frameCount;
                Check(report.finalFrame >= hubFrame + 30, "Hub advances at least 30 frames");
                var players = UnityEngine.Object.FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
                Check(players.Length == 1, "Hub has exactly one active PlayerController");
                var inventory = players[0].GetComponent<PlayerItemManager>();
                var effects = players[0].GetComponent<PlayerItemCombatEffects>();
                var stats = players[0].GetComponent<PlayerStats>();
                Check(inventory != null && effects != null && stats != null, "Hub gameplay bindings are present");
                Check(SaveService.HasActiveSession, "Normal new-game callback creates an active session");
                CaptureValues(effects);
                CaptureCatalog(inventory);
                Check(inventory.ItemCount == 0, "fresh Hub starts without acquired items");
                CheckRepeatingStats(inventory, stats);
                Stop(null);
            }
            catch (Exception exception) { Stop(exception.ToString()); }
        }

        private static void CaptureValues(PlayerItemCombatEffects runtime)
        {
            var inactive = new GameObject("W0.DefaultFieldProbe");
            inactive.SetActive(false);
            try
            {
                var defaults = inactive.AddComponent<PlayerItemCombatEffects>();
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Fallback);
                Check(prefab != null, "actual FinalBoss fallback prefab loads");
                var fallback = prefab.GetComponent<PlayerItemCombatEffects>();
                Check(fallback != null, "fallback has item effects component");
                foreach (var field in typeof(PlayerItemCombatEffects)
                    .GetFields(BindingFlags.NonPublic | BindingFlags.Public | BindingFlags.Instance)
                    .Where(field => field.IsDefined(typeof(SerializeField), false)
                        && (field.FieldType == typeof(float) || field.FieldType == typeof(int)))
                    .OrderBy(field => field.Name, StringComparer.Ordinal))
                {
                    var value = new NumericValue
                    {
                        field = field.Name,
                        codeDefault = Convert.ToDouble(field.GetValue(defaults), CultureInfo.InvariantCulture),
                        hubRuntime = Convert.ToDouble(field.GetValue(runtime), CultureInfo.InvariantCulture),
                        fallbackAsset = Convert.ToDouble(field.GetValue(fallback), CultureInfo.InvariantCulture)
                    };
                    report.values.Add(value);
                    if (Math.Abs(value.codeDefault - value.hubRuntime) > 0.000001) report.hubDefaultDifferences++;
                    if (Math.Abs(value.codeDefault - value.fallbackAsset) > 0.000001) report.fallbackDefaultDifferences++;
                }
                Check(report.values.Count > 0, "serialized numeric values captured through actual Unity objects");
            }
            finally { UnityEngine.Object.Destroy(inactive); }
        }

        private static void CaptureCatalog(PlayerItemManager inventory)
        {
            report.runtimeCatalogCount = inventory.ItemEntries.Count;
            Check(report.runtimeCatalogCount == 108, "catalog includes recovery stages (108 total)");
            Check(inventory.ItemEntries.Select(entry => entry.ItemId).Distinct(StringComparer.OrdinalIgnoreCase).Count() == inventory.ItemEntries.Count,
                "actual Hub runtime catalog IDs are unique");
            foreach (var entry in inventory.ItemEntries.OrderBy(entry => entry.ItemId, StringComparer.Ordinal))
            {
                report.catalog.Add(new CatalogEntry
                {
                    id = entry.ItemId, name = entry.DisplayName, description = entry.Description,
                    category = entry.Category.ToString(), hasIcon = entry.Icon != null
                });
            }
            Check(report.catalog.All(entry => !string.IsNullOrWhiteSpace(entry.description)), "all runtime description strings are present");
        }

        private static void CheckRepeatingStats(PlayerItemManager inventory, PlayerStats stats)
        {
            float initial = stats.AttackPower;
            Acquire(inventory, "dense_muscle");
            Acquire(inventory, "hardened_muscle");
            Acquire(inventory, "dense_muscle");
            Equal(initial + 4f, stats.AttackPower, "001 + 002 + 001 adds four attack");
            Check(inventory.RemoveItem("dense_muscle"), "remove one repeatable instance");
            Equal(initial + 3f, stats.AttackPower, "one removal preserves the other attack sources");
            var saved = JsonUtility.FromJson<SavedBundle>(JsonUtility.ToJson(new SavedBundle { items = inventory.CaptureSavedItems() }));
            Check(saved.items.Count == 2, "item DTO JSON preserves two acquisition instances");
            inventory.ClearAllItems();
            Equal(initial, stats.AttackPower, "clear returns attack to the initial value");
            inventory.RestoreSavedItems(saved.items);
            Equal(initial + 3f, stats.AttackPower, "restoring item JSON applies attack once");
            Check(SaveService.TrySaveActiveRun(out string error), "save actual Hub session: " + error);
            string normalFile = new SaveFileStore(saveRoot).GetPath("normal.json");
            Check(File.Exists(normalFile), "normal run written under isolated storage root");
            var run = JsonUtility.FromJson<RunSaveData>(File.ReadAllText(normalFile));
            Check(run != null && run.schemaVersion == SaveSchema.CurrentVersion, "saved run schema matches current schema");
            Check(run.player.items.Count == 2, "actual session save retains the two inventory entries");
            inventory.ClearAllItems();
        }

        private static void Acquire(PlayerItemManager inventory, string id)
            => Check(inventory.TryAcquireItem(id, out _), "acquire " + id);
        private static void Equal(float expected, float actual, string message)
            => Check(Math.Abs(expected - actual) < 0.0001f, message + " actual=" + actual.ToString(CultureInfo.InvariantCulture));
        private static void Check(bool value, string message)
        {
            if (!value) throw new InvalidOperationException(message);
            report.checks.Add(message);
        }
        private static string Argument(string name)
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, name);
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
            report.failure = failure;
            finishing = true;
            if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
            else Finish();
        }
        private static void OnPlayState(PlayModeStateChange state)
        {
            if (finishing && state == PlayModeStateChange.EnteredEditMode) Finish();
        }
        private static void Finish()
        {
            active = false;
            EditorApplication.update -= Tick;
            EditorApplication.playModeStateChanged -= OnPlayState;
            Application.logMessageReceived -= ObserveLog;
            EditorSettings.enterPlayModeOptionsEnabled = previousOptionsEnabled;
            EditorSettings.enterPlayModeOptions = previousOptions;
            bool executionFailed = report.failure != null || report.consoleErrors.Count > 0;
            bool conflict = report.hubDefaultDifferences != 0 || report.fallbackDefaultDifferences != 0;
            report.status = executionFailed ? "FAIL" : conflict ? "MEASURED_WITH_VALUE_CONFLICTS" : "PASS";
            File.WriteAllText(Path.Combine(outputDirectory, "hub-runtime.json"), JsonUtility.ToJson(report, true));
            SaveService.ResetStaticStateForTests();
            EditorApplication.Exit(executionFailed ? 1 : conflict ? 2 : 0);
        }
    }
}
