// W1 regression checks: copy into a marked disposable project's Editor/W0 folder.
// The expected values below are the accepted eight-item contract, not computed from catalog data.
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
    public static class RepeatableStatItemChecks
    {
        private const string MainMenuPath = "Assets/_Project/Scenes/MainMenu.unity";
        private static readonly CharacterStatType[] StatTypes =
        {
            CharacterStatType.MaxHealth, CharacterStatType.MoveSpeed, CharacterStatType.AttackPower,
            CharacterStatType.AttackSpeed, CharacterStatType.AttackRange, CharacterStatType.Magic,
            CharacterStatType.SkillCooldownReduction
        };
        private sealed class ExpectedItem
        {
            public readonly string Id, Name, Description;
            public readonly CharacterStatType Stat;
            public readonly float Amount, Heal;
            public readonly CharacterStatModifierMode Mode;
            public ExpectedItem(string id, string name, string description, CharacterStatType stat,
                float amount, CharacterStatModifierMode mode, float heal = 0f)
            {
                Id = id; Name = name; Description = description; Stat = stat;
                Amount = amount; Mode = mode; Heal = heal;
            }
        }
        private static readonly ExpectedItem[] Expected =
        {
            new ExpectedItem("dense_muscle", "응축 근육", "공격력 +1 (중복 획득 시 누적)", CharacterStatType.AttackPower, 1f, CharacterStatModifierMode.Flat),
            new ExpectedItem("hardened_muscle", "경화 근육", "공격력 +2 (중복 획득 시 누적)", CharacterStatType.AttackPower, 2f, CharacterStatModifierMode.Flat),
            new ExpectedItem("vital_cell", "생명 세포", "최대 체력 +1 (반 칸), 최대 HP 20까지 실제 증가분만큼 회복 (중복 누적)", CharacterStatType.MaxHealth, 1f, CharacterStatModifierMode.Flat, 1f),
            new ExpectedItem("vital_organ", "생명 장기", "최대 체력 +2 (한 칸), 최대 HP 20까지 실제 증가분만큼 회복 (중복 누적)", CharacterStatType.MaxHealth, 2f, CharacterStatModifierMode.Flat, 2f),
            new ExpectedItem("swift_cell", "신속 세포", "공격속도 +15% (중복 획득 시 합산)", CharacterStatType.AttackSpeed, .15f, CharacterStatModifierMode.PercentAdd),
            new ExpectedItem("elastic_fiber", "탄성 섬유", "이동속도 +0.5 (중복 획득 시 누적)", CharacterStatType.MoveSpeed, .5f, CharacterStatModifierMode.Flat),
            new ExpectedItem("elongated_fiber", "신장 섬유", "공격 범위 +10% (중복 획득 시 합산)", CharacterStatType.AttackRange, .1f, CharacterStatModifierMode.PercentAdd),
            new ExpectedItem("active_fiber", "활성 섬유", "이동속도 +1 (중복 획득 시 누적)", CharacterStatType.MoveSpeed, 1f, CharacterStatModifierMode.Flat)
        };

        [Serializable] private sealed class IsolationMarker
        {
            public string sourceRoot = string.Empty, projectRoot = string.Empty;
        }
        [Serializable] private sealed class ItemBundle
        {
            public List<SavedItemStateData> items = new List<SavedItemStateData>();
        }
        [Serializable] private sealed class Report
        {
            public string status = "RUNNING", failure, unityVersion, projectRoot, saveRoot;
            public string scope = "Actual isolated MainMenu-to-Hub runtime; eight repeatable stat items only. No visual layout or unrelated combat-effect verification.";
            public int menuFrame, hubFrame, finalFrame, singleItemCases, unorderedPairs, orderSequences, fullSessionRestores, publicationGateEntryPoints, independentStatAcquisitions;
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
        private static Action<IItemStatRecipient, float> originalHeal;
        private static bool observingHeal;
        private static int healCalls;
        private static float healRequested;

        public static void Run()
        {
            string projectRoot = RequireIsolatedCopy();
            if (EditorApplication.isPlayingOrWillChangePlaymode)
                throw new InvalidOperationException("Begin W1 checks in Edit Mode.");
            reportPath = Path.GetFullPath(Argument("-w1Report") ?? "output/w1-repeatable-items.json");
            if (Within(reportPath, Path.Combine(projectRoot, "Assets"))
                || Within(reportPath, Path.Combine(projectRoot, "Packages"))
                || Within(reportPath, Path.Combine(projectRoot, "ProjectSettings")))
                throw new InvalidOperationException("W1 report cannot be written into game assets/settings.");
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
            saveRoot = Path.Combine(projectRoot, "tmp", "w1-saves-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(saveRoot);
            PlayerSettings.companyName = "NecrocisW1";
            PlayerSettings.productName = "RepeatableChecks_" + Guid.NewGuid().ToString("N");
            report = new Report
            {
                unityVersion = Application.unityVersion, projectRoot = projectRoot, saveRoot = saveRoot
            };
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
            EditorSceneManager.OpenScene(MainMenuPath, OpenSceneMode.Single);
            beginPlayAt = EditorApplication.timeSinceStartup + 2;
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void IsolateStorage()
        {
            if (active) SaveService.UseStorageRootForTests(saveRoot);
        }

        private static void Tick()
        {
            if (!active || finishing) return;
            try
            {
                if (EditorApplication.timeSinceStartup > deadline)
                    throw new TimeoutException("W1 checks timed out.");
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
                    menu.NormalDifficultyButton.onClick.Invoke();
                    phase = 2; return;
                }
                if (phase == 2)
                {
                    if (SceneManager.GetActiveScene().name != "Hub") return;
                    hubFrame = Time.frameCount; phase = 3; return;
                }
                if (Time.frameCount < hubFrame + 30) return;
                report.hubFrame = hubFrame; report.finalFrame = Time.frameCount;
                Check(report.finalFrame >= hubFrame + 30, "Hub advances at least30 frames");
                var players = UnityEngine.Object.FindObjectsByType<PlayerController>(FindObjectsSortMode.None);
                Check(players.Length == 1, "exactly one active player");
                var inventory = players[0].GetComponent<PlayerItemManager>();
                var stats = players[0].GetComponent<PlayerStats>();
                Check(inventory != null && stats != null, "actual Hub inventory and stats are bound");
                Check(SaveService.HasActiveSession && !SaveService.IsRestorePending, "Normal session restoration completed");
                Check(inventory.ItemCount == 0, "fresh Hub has no acquired items");
                CheckDefinitions(inventory);
                var baseline = Snapshot(stats);
                Check(baseline[0] >= 8f, "baseline health permits damaged-HP acquisition tests");
                BeginHealObservation();
                foreach (var item in Expected) CheckSingleItem(item, inventory, stats, baseline);
                CheckPairOrders(inventory, stats, baseline);
                CheckPreflightFailures(inventory, stats, baseline);
                CheckIndependentStatAcquisitions(inventory, stats, baseline);
                CheckRewardCandidates();
                CheckPublicationGate(inventory, stats, baseline);
                CheckUnrelatedSource(inventory, stats, baseline);
                CheckHealingSourceContinuity(inventory, stats, baseline);
                CheckUnlimitedAndSpecialUniqueness(inventory, stats, baseline);
                CheckActualSaveRoundtrip(inventory, stats, baseline);
                EndHealObservation();
                Stop(null);
            }
            catch (Exception error) { Stop(error.ToString()); }
        }

        private static void CheckDefinitions(PlayerItemManager inventory)
        {
            Check(PlayerStatItemCatalog.Items.Count == 8, "exactly eight repeatable definitions");
            Check(ItemDefinitions.All.Count == 108 && inventory.ItemEntries.Count == 108, "catalog includes recovery stages (108 total)");
            Check(inventory.ItemEntries.Select(item => item.ItemId).Distinct(StringComparer.OrdinalIgnoreCase).Count() == inventory.ItemEntries.Count,
                "catalog IDs remain unique");
            for (int i = 0; i < Expected.Length; i++)
            {
                var expected = Expected[i];
                Check(PlayerStatItemCatalog.Items[i].Id == expected.Id, "repeatable catalog order preserved: " + expected.Id);
                Check(PlayerStatItemCatalog.TryGet(expected.Id.ToUpperInvariant(), out var definition), "case-insensitive definition lookup: " + expected.Id);
                Check(definition.Name == expected.Name && definition.Description == expected.Description, "exact accepted name/text: " + expected.Id);
                Check(definition.Stat == expected.Stat && definition.Mode == expected.Mode, "typed stat and modifier mode: " + expected.Id);
                Equal(expected.Amount, definition.Amount, "accepted amount: " + expected.Id);
                Equal(expected.Heal, definition.HealOnAcquire, "definition heal amount: " + expected.Id);
                Check(PlayerStatItemCatalog.IsRepeatable(expected.Id), "repeatability: " + expected.Id);
                Check(definition.EnabledForRewards && PlayerStatItemCatalog.IsRewardEligible(definition)
                    && PlayerStatItemCatalog.IsRewardCandidate(expected.Id), "existing repeatable remains reward enabled: " + expected.Id);
                Check(inventory.TryGetItemEntry(expected.Id, out var entry), "actual Hub entry exists: " + expected.Id);
                Check(entry.Description == expected.Description, "actual Hub description agrees with definition: " + expected.Id);
                Check(ItemDefinitions.TryGet(expected.Id, out var shared) && shared.LegacyDescription == expected.Description,
                    "shared catalog description agrees: " + expected.Id);
                Check(definition.Modifiers.Count == 1, "one typed modifier per repeatable definition: " + expected.Id);
                var modifier = definition.Modifiers[0];
                Check(modifier.statType.ToCharacterStatType() == expected.Stat && modifier.mode == expected.Mode,
                    "applied modifier contract: " + expected.Id);
                Equal(expected.Amount, modifier.value, "applied modifier amount: " + expected.Id);
                modifier.value = 9876;
                Equal(expected.Amount, definition.Modifiers[0].value, "caller cannot mutate modifier by editing its copy: " + expected.Id);
                var mutable = definition.Modifiers as IList<PlayerItemStatModifierData>;
                Check(mutable != null && mutable.IsReadOnly, "modifier list is read-only: " + expected.Id);
                Expect<NotSupportedException>(() => mutable[0] = modifier, "modifier collection rejects writes: " + expected.Id);
            }
            Check(!PlayerStatItemCatalog.IsRepeatable("double_core"), "special item is not repeatable");
            Check(!PlayerStatItemCatalog.TryGet(null, out _) && !PlayerStatItemCatalog.TryGet("unknown_w1", out _), "unknown definition lookup is false");
            CheckInvalidDefinitions();
            var disabled = new PlayerStatItemCatalog.Definition("w1_unpublished", "검사", PlayerItemStatType.AttackPower, 1f);
            Check(!disabled.EnabledForRewards && !PlayerStatItemCatalog.IsRewardEligible(disabled), "new definitions default to reward disabled");
            var enabled = new PlayerStatItemCatalog.Definition("w1_published", "검사", PlayerItemStatType.AttackPower, 1f, enabledForRewards: true);
            Check(PlayerStatItemCatalog.IsRewardEligible(enabled), "explicit publication enables repeatable definition");
            Check(!PlayerStatItemCatalog.IsRewardEligible(null), "null definition is never reward eligible");
            Check(PlayerStatItemCatalog.IsRewardCandidate("double_core"), "existing non-stat reward policy remains intact");
        }

        private static void CheckInvalidDefinitions()
        {
            Expect<ArgumentException>(() => new PlayerStatItemCatalog.Definition("", "검사", PlayerItemStatType.AttackPower, 1), "empty definition ID rejected");
            Expect<ArgumentException>(() => new PlayerStatItemCatalog.Definition("UPPER_ID", "검사", PlayerItemStatType.AttackPower, 1), "noncanonical definition ID rejected");
            Expect<ArgumentException>(() => new PlayerStatItemCatalog.Definition("bad-id", "검사", PlayerItemStatType.AttackPower, 1), "invalid definition ID token rejected");
            Expect<ArgumentException>(() => new PlayerStatItemCatalog.Definition("w1_test", " ", PlayerItemStatType.AttackPower, 1), "empty definition name rejected");
            foreach (float amount in new[] { 0f, -1f, float.NaN, float.PositiveInfinity })
                Expect<ArgumentException>(() => new PlayerStatItemCatalog.Definition("w1_test", "검사", PlayerItemStatType.AttackPower, amount), "invalid amount rejected: " + amount);
            Expect<ArgumentException>(() => new PlayerStatItemCatalog.Definition("w1_test", "검사", PlayerItemStatType.MaxHealth, 1.5f), "fractional maximum-HP amount rejected");
            Expect<ArgumentException>(() => new PlayerStatItemCatalog.Definition("w1_test", "검사", PlayerItemStatType.AttackPower, 1, CharacterStatModifierMode.PercentAdd), "unsupported stat/mode pair rejected");
            Expect<ArgumentException>(() => new PlayerStatItemCatalog.Definition("w1_test", "검사", (PlayerItemStatType)999, 1), "unknown stat enum rejected");
            Expect<ArgumentException>(() => new PlayerStatItemCatalog.Definition("w1_test", "검사", PlayerItemStatType.AttackPower, 1, (CharacterStatModifierMode)999), "unknown modifier enum rejected");
            var oldCulture = CultureInfo.CurrentCulture;
            try
            {
                CultureInfo.CurrentCulture = new CultureInfo("fr-FR");
                var sample = new PlayerStatItemCatalog.Definition("w1_test_move", "검사", PlayerItemStatType.MoveSpeed, .75f);
                Check(sample.Description == "이동속도 +0.75 (중복 획득 시 누적)", "description numeric formatting is culture independent");
            }
            finally { CultureInfo.CurrentCulture = oldCulture; }
        }

        private static void CheckSingleItem(ExpectedItem item, PlayerItemManager inventory, PlayerStats stats, float[] baseline)
        {
            ClearToBaseline(inventory, stats, baseline, "single start " + item.Id);
            stats.RuntimeStats.SetCurrentHealth(2);
            int startCalls = healCalls;
            float startRequested = healRequested;
            var instances = new List<PlayerItemManager.AcquiredPlayerItem>();
            for (int count = 1; count <= 3; count++)
            {
                Acquire(inventory, item.Id);
                instances.Add(inventory.AcquiredItems[inventory.ItemCount - 1]);
                Check(inventory.ItemCount == count, "stack count " + item.Id + "=" + count);
                AssertStats(ExpectedStats(baseline, Enumerable.Repeat(item, count)), stats, "stacked stats " + item.Id + "×" + count);
                Equal(2 + item.Heal * count, stats.CurrentHealth, "acquisition HP exactly once " + item.Id + "×" + count);
            }
            Check(instances.Distinct().Count() == 3, "each acquired item is its own source object: " + item.Id);
            Check(healCalls - startCalls == (item.Heal > 0 ? 3 : 0), "heal dispatch count for three acquisitions: " + item.Id);
            Equal(item.Heal * 3, healRequested - startRequested, "heal dispatch amount for three acquisitions: " + item.Id);
            int beforeRemoveCalls = healCalls;
            Check(inventory.RemoveItem(item.Id), "remove one instance: " + item.Id);
            Check(inventory.ItemCount == 2, "one removal leaves two items: " + item.Id);
            Check(!inventory.AcquiredItems.Contains(instances[0]) && inventory.AcquiredItems.Contains(instances[1]) && inventory.AcquiredItems.Contains(instances[2]),
                "single removal preserves the other acquisition instances: " + item.Id);
            Check(healCalls == beforeRemoveCalls, "removal does not request healing: " + item.Id);
            AssertStats(ExpectedStats(baseline, new[] { item, item }), stats, "after one removal " + item.Id);
            var saved = Roundtrip(inventory.CaptureSavedItems());
            Check(saved.Count == 2 && saved.All(value => value.itemId == item.Id), "JSON keeps duplicate saved IDs: " + item.Id);
            for (int cycle = 1; cycle <= 3; cycle++)
            {
                stats.RuntimeStats.SetCurrentHealth(2);
                int calls = healCalls;
                inventory.RestoreSavedItems(saved);
                Check(inventory.ItemCount == 2, "repeated restore count " + item.Id + " cycle" + cycle);
                AssertStats(ExpectedStats(baseline, new[] { item, item }), stats, "repeated restore " + item.Id + " cycle" + cycle);
                Equal(2, stats.CurrentHealth, "inventory restore adds no HP " + item.Id + " cycle" + cycle);
                Check(healCalls == calls, "restore does not dispatch acquisition healing " + item.Id + " cycle" + cycle);
            }
            Check(inventory.RemoveItem(item.Id) && inventory.RemoveItem(item.Id), "remove remaining duplicates: " + item.Id);
            Check(!inventory.RemoveItem(item.Id), "removing absent instance fails without mutation: " + item.Id);
            Check(inventory.ItemCount == 0, "all instances removed: " + item.Id);
            AssertStats(baseline, stats, "final baseline " + item.Id);
            report.singleItemCases++;
        }

        private static void CheckPairOrders(PlayerItemManager inventory, PlayerStats stats, float[] baseline)
        {
            for (int i = 0; i < Expected.Length; i++)
            for (int j = i + 1; j < Expected.Length; j++)
            {
                ExpectedItem a = Expected[i], b = Expected[j];
                var expected = ExpectedStats(baseline, new[] { a, b });
                ClearToBaseline(inventory, stats, baseline, "pair start " + a.Id + "/" + b.Id);
                stats.RuntimeStats.SetCurrentHealth(2);
                Acquire(inventory, a.Id); Acquire(inventory, b.Id);
                var first = Snapshot(stats);
                AssertStats(expected, stats, "A→B " + a.Id + "/" + b.Id);
                float firstHealth = stats.CurrentHealth;
                Equal(2 + a.Heal + b.Heal, firstHealth, "A→B one-shot heal " + a.Id + "/" + b.Id);
                ClearToBaseline(inventory, stats, baseline, "pair reverse " + a.Id + "/" + b.Id);
                stats.RuntimeStats.SetCurrentHealth(2);
                Acquire(inventory, b.Id); Acquire(inventory, a.Id);
                AssertStats(expected, stats, "B→A " + a.Id + "/" + b.Id);
                AssertStats(first, stats, "order independence " + a.Id + "/" + b.Id);
                Equal(firstHealth, stats.CurrentHealth, "healing order independence below HP cap " + a.Id + "/" + b.Id);
                var remaining = inventory.AcquiredItems.First(value => value.ItemId == b.Id);
                Check(inventory.RemoveItem(a.Id), "pair remove A " + a.Id + "/" + b.Id);
                Check(inventory.ItemCount == 1 && ReferenceEquals(inventory.AcquiredItems[0], remaining), "pair removal retains B instance " + a.Id + "/" + b.Id);
                AssertStats(ExpectedStats(baseline, new[] { b }), stats, "pair removal preserves B effect " + a.Id + "/" + b.Id);
                report.unorderedPairs++; report.orderSequences += 2;
            }
            ClearToBaseline(inventory, stats, baseline, "after all pairs");
        }

        private sealed class UnavailableRecipient : IItemStatRecipient
        {
            public float MaxHealth => 0;
            public void CommitGrowthChoice(System.Action resolve) => throw new InvalidOperationException("Unavailable recipient");
            public bool IsAvailable => false;
            public void ApplyPlayerItemStatModifiers(IEnumerable<PlayerItemStatModifierData> values, object source)
                => throw new InvalidOperationException("Unavailable recipient must not be called.");
            public int RemoveModifiersFromSource(object source)
                => throw new InvalidOperationException("Unavailable recipient must not be called.");
        }

        private static void CheckPreflightFailures(PlayerItemManager inventory, PlayerStats stats, float[] baseline)
        {
            var bind = typeof(PlayerItemManager).GetMethod("BindRuntime", BindingFlags.Instance | BindingFlags.NonPublic);
            Check(bind != null, "manager binding seam exists for isolated failure injection");
            var lifecycle = inventory.GetComponent<PlayerItemCombatEffects>() as IItemEffectLifecycle;
            int notifications = 0;
            Action<PlayerItemManager, PlayerItemManager.AcquiredPlayerItem> changed = (_, __) => notifications++;
            inventory.ItemAcquired += changed;
            inventory.ItemRemoved += changed;
            try
            {
                foreach (IItemStatRecipient unavailable in new IItemStatRecipient[] { null, new UnavailableRecipient() })
                {
                    bind.Invoke(inventory, new object[] { unavailable, lifecycle });
                    int before = notifications, calls = healCalls;
                    Check(!inventory.CanAcquireItem("dense_muscle"), "CanAcquire rejects unavailable stat recipient");
                    Check(!inventory.TryAcquireItem("dense_muscle", out var reason)
                        && reason == PlayerItemAcquireFailureReason.StatRecipientUnavailable,
                        "TryAcquire reports unavailable stat recipient");
                    Check(inventory.ItemCount == 0 && notifications == before && healCalls == calls,
                        "unavailable recipient failure leaves inventory/events/healing unchanged");
                    AssertStats(baseline, stats, "unavailable recipient preserves all real player stats");
                }
            }
            finally
            {
                bind.Invoke(inventory, new object[] { stats, lifecycle });
                inventory.ItemAcquired -= changed;
                inventory.ItemRemoved -= changed;
            }

            var savedHeal = ItemInventoryBindings.Heal;
            try
            {
                ItemInventoryBindings.Heal = null;
                Check(!inventory.CanAcquireItem("vital_cell"), "CanAcquire rejects HP item without a heal binding");
                Check(!inventory.TryAcquireItem("vital_cell", out var reason)
                    && reason == PlayerItemAcquireFailureReason.StatRecipientUnavailable,
                    "HP acquisition reports missing heal binding before mutation");
                Check(inventory.ItemCount == 0, "missing heal binding does not add inventory entry");
                AssertStats(baseline, stats, "missing heal binding preserves all stats");
                stats.RuntimeStats.SetCurrentHealth(2);
                inventory.RestoreSavedItems(new[] { new SavedItemStateData { itemId = "vital_cell" } });
                Check(inventory.ItemCount == 1 && !inventory.IsRestoringSavedItems,
                    "restore can recover HP item without acquisition-heal binding");
                AssertStats(ExpectedStats(baseline, new[] { Expected[2] }), stats, "restore applies HP modifier without heal binding");
                Equal(2, stats.CurrentHealth, "restore does not need or invent an acquisition heal");
                inventory.ClearAllItems();
            }
            finally { ItemInventoryBindings.Heal = savedHeal; }
            AssertStats(baseline, stats, "after missing-heal fixture cleanup");

            Check(inventory.TryGetItemEntry("hardened_muscle", out var entry), "conflict fixture has existing stat entry");
            var field = typeof(PlayerItemManager.PlayerItemEntry).GetField("implementation", BindingFlags.Instance | BindingFlags.NonPublic);
            Check(field != null, "entry implementation seam exists for conflict fixture");
            var prior = field.GetValue(entry);
            var implementation = ScriptableObject.CreateInstance<RepeatableStatProbeImplementation>();
            Acquire(inventory, "dense_muscle");
            var retained = inventory.AcquiredItems[0];
            var beforeStats = Snapshot(stats);
            int beforeHeal = healCalls;
            try
            {
                field.SetValue(entry, implementation);
                Check(!inventory.CanAcquireItem("hardened_muscle"), "CanAcquire rejects duplicate stat implementation path");
                Check(!inventory.TryAcquireItem("hardened_muscle", out var reason)
                    && reason == PlayerItemAcquireFailureReason.ConflictingStatImplementation,
                    "TryAcquire reports conflicting stat implementation");
                Check(inventory.ItemCount == 1 && ReferenceEquals(inventory.AcquiredItems[0], retained),
                    "failed acquisition keeps prior acquisition instance");
                AssertStats(beforeStats, stats, "conflicting implementation preserves previous stat effect");
                Check(healCalls == beforeHeal && implementation.ApplyCalls == 0 && implementation.RemoveCalls == 0,
                    "conflicting implementation never runs either legacy effect or heal");
            }
            finally
            {
                field.SetValue(entry, prior);
                UnityEngine.Object.DestroyImmediate(implementation);
                inventory.ClearAllItems();
            }
            AssertStats(baseline, stats, "after conflicting implementation fixture cleanup");
        }

        private static void CheckIndependentStatAcquisitions(PlayerItemManager inventory, PlayerStats stats, float[] baseline)
        {
            ClearToBaseline(inventory, stats, baseline, "independent acquisitions");
            Acquire(inventory, "dense_muscle"); Acquire(inventory, "dense_muscle");
            var previous = inventory.AcquiredItems.ToArray();
            float beforeHealth = stats.CurrentHealth;
            int beforeHeal = healCalls;
            Acquire(inventory, "hardened_muscle");
            Check(previous.SequenceEqual(inventory.AcquiredItems.Take(2)) && inventory.ItemCount == 3,
                "new stat item preserves both earlier acquisitions");
            AssertStats(ExpectedStats(baseline, new[] { Expected[0], Expected[0], Expected[1] }), stats, "all three stat sources apply");
            Check(inventory.RemoveItem("dense_muscle") && ReferenceEquals(inventory.AcquiredItems[0], previous[1]),
                "test-panel removal still releases only one repeated acquisition");
            AssertStats(ExpectedStats(baseline, new[] { Expected[0], Expected[1] }), stats, "other two sources remain");
            Equal(beforeHealth, stats.CurrentHealth, "attack stat acquisitions preserve health");
            Check(healCalls == beforeHeal, "attack stat acquisitions do not heal");
            inventory.ClearAllItems();
            AssertStats(baseline, stats, "independent acquisitions cleanup");
            report.independentStatAcquisitions++;
        }

        private static void CheckRewardCandidates()
        {
            var catalog = ItemDefinitions.All.Select(item => item.ItemId).ToArray();
            var allOwned = catalog.ToArray();
            var expected = new HashSet<string>(Expected.Select(item => item.Id), StringComparer.OrdinalIgnoreCase);
            var observed = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int seed = 0; seed < 32; seed++)
            {
                var offers = CampaignRewardRules.ChooseOffers(catalog, allOwned, null, seed);
                Check(offers.Count == 3 && offers.Distinct(StringComparer.OrdinalIgnoreCase).Count() == 3,
                    "exhausted-owned special pool still offers three distinct repeatables seed=" + seed);
                Check(offers.All(expected.Contains), "exhausted-owned pool contains only the existing eight repeatables seed=" + seed);
                foreach (string id in offers) observed.Add(id);
                var starter = CampaignRewardRules.ChooseStarterOffers(catalog, allOwned, seed);
                Check(starter.Count == 3 && starter.Distinct(StringComparer.OrdinalIgnoreCase).Count() == 3
                    && starter.All(expected.Contains), "starter fallback retains distinct repeatables seed=" + seed);
            }
            Check(observed.SetEquals(expected), "deterministic seed sweep exposes all eight repeated reward variants");
        }

        private static void CheckUnrelatedSource(PlayerItemManager inventory, PlayerStats stats, float[] baseline)
        {
            var outside = new object();
            stats.ApplyModifier(new CharacterStatModifier(CharacterStatType.AttackPower, 7f, CharacterStatModifierMode.Flat, outside));
            stats.ApplyModifier(new CharacterStatModifier(CharacterStatType.MoveSpeed, .2f, CharacterStatModifierMode.PercentMultiply, outside));
            var outsideBaseline = Snapshot(stats);
            try
            {
                Equal(baseline[2] + 7, stats.AttackPower, "unrelated modifier fixture applied");
                Acquire(inventory, "dense_muscle"); Acquire(inventory, "dense_muscle");
                Equal(baseline[2] + 9, stats.AttackPower, "item and unrelated sources both contribute");
                Check(inventory.RemoveItem("dense_muscle"), "remove one item beside unrelated source");
                Equal(baseline[2] + 8, stats.AttackPower, "one removal preserves unrelated modifier");
                var saved = Roundtrip(inventory.CaptureSavedItems());
                inventory.RestoreSavedItems(saved);
                Equal(baseline[2] + 8, stats.AttackPower, "item restore preserves unrelated modifier");
                inventory.ClearAllItems();
                AssertStats(outsideBaseline, stats, "clear only removes item-owned sources");
                Acquire(inventory, "elastic_fiber");
                Equal((baseline[1] + .5f) * 1.2f, stats.MoveSpeed, "flat item modifier precedes unrelated multiplicative modifier");
                Acquire(inventory, "active_fiber");
                Equal((baseline[1] + 1.5f) * 1.2f, stats.MoveSpeed, "two flat items retain external multiplier order");
                Check(inventory.RemoveItem("elastic_fiber"), "remove one flat item beside external multiplier");
                Equal((baseline[1] + 1f) * 1.2f, stats.MoveSpeed, "removal preserves multiplier and remaining flat item");
                inventory.ClearAllItems();
                AssertStats(outsideBaseline, stats, "clear preserves external multiplier source");
            }
            finally
            {
                inventory.ClearAllItems();
                stats.RemoveModifiersFromSource(outside);
            }
            AssertStats(baseline, stats, "unrelated fixture cleanup");
        }

        private static void CheckPublicationGate(PlayerItemManager inventory, PlayerStats stats, float[] baseline)
        {
            ClearToBaseline(inventory, stats, baseline, "publication fixture start");
            const string id = "vital_cell";
            var indexField = typeof(PlayerStatItemCatalog).GetField("byId", BindingFlags.Static | BindingFlags.NonPublic);
            Check(indexField != null, "catalog lookup seam exists for isolated publication fixture");
            var index = indexField.GetValue(null) as Dictionary<string, PlayerStatItemCatalog.Definition>;
            Check(index != null && index.TryGetValue(id, out _), "publication fixture finds the existing HP definition");
            var original = index[id];
            Check(original.EnabledForRewards, "publication fixture begins with the existing enabled definition");
            Check(CampaignRewardRules.Role(id) == CampaignRewardRole.Survival, "HP reward keeps its existing survival role");
            var disabled = new PlayerStatItemCatalog.Definition(original.Id, original.Name, original.ItemStat,
                original.Amount, original.Mode, enabledForRewards: false);
            // Test-only replacement of a lookup row. No new game mutation/registration API is introduced.
            // Public selection and restoration paths below must still respect their separate policies.
            try
            {
                index[id] = disabled;
                Check(PlayerStatItemCatalog.TryGet(id, out var current) && ReferenceEquals(current, disabled),
                    "public lookup observes unpublished fixture definition");
                Check(!PlayerStatItemCatalog.IsRewardCandidate(id) && PlayerStatItemCatalog.IsRepeatable(id),
                    "publication status is separate from definition and repeatability");
                Check(CampaignRewardRules.Role(id) == CampaignRewardRole.Survival,
                    "unpublished status does not change the existing reward role");
                string[] only = { id };
                string[] owned = { id };
                Check(CampaignRewardRules.ChooseStarterOffers(only, Array.Empty<string>(), 17).Count == 0,
                    "starter selection rejects unpublished item even when it is the only candidate");
                Check(CampaignRewardRules.ChooseOffers(only, Array.Empty<string>(), id, 17).Count == 0,
                    "normal selection rejects unpublished preferred item even when it is the only candidate");
                Check(CampaignRewardRules.RefreshOffers(only, only, owned, id, 17).Count == 0,
                    "refresh removes unpublished saved offer even when it is the only repeatable candidate");
                report.publicationGateEntryPoints = 3;

                string[] available = { id, "dense_muscle", "elastic_fiber", "double_core" };
                var expectedOffers = new HashSet<string>(available.Where(value => value != id), StringComparer.OrdinalIgnoreCase);
                var starter = CampaignRewardRules.ChooseStarterOffers(available, owned, 23);
                var normal = CampaignRewardRules.ChooseOffers(available, owned, id, 23);
                var refreshed = CampaignRewardRules.RefreshOffers(new[] { id, "dense_muscle", "elastic_fiber" }, available, owned, id, 23);
                foreach (var pair in new[]
                {
                    new KeyValuePair<string, List<string>>("starter", starter),
                    new KeyValuePair<string, List<string>>("normal", normal),
                    new KeyValuePair<string, List<string>>("refresh", refreshed)
                })
                {
                    Check(pair.Value.Count == 3 && pair.Value.Distinct(StringComparer.OrdinalIgnoreCase).Count() == 3
                        && expectedOffers.SetEquals(pair.Value), pair.Key + " keeps valid repeatable and special alternatives while filtering unpublished item");
                }

                stats.RuntimeStats.SetCurrentHealth(2);
                int calls = healCalls;
                var saved = Roundtrip(new List<SavedItemStateData> { new SavedItemStateData { itemId = id } });
                inventory.RestoreSavedItems(saved);
                Check(inventory.ItemCount == 1 && inventory.AcquiredItems[0].ItemId == id,
                    "owned unpublished repeatable restores from the existing item-ID save format");
                AssertStats(ExpectedStats(baseline, new[] { Expected[2] }), stats,
                    "owned unpublished repeatable still restores its approved modifier");
                Equal(2, stats.CurrentHealth, "unpublished saved item restoration does not heal");
                Check(healCalls == calls && !inventory.IsRestoringSavedItems,
                    "unpublished restoration dispatches no acquisition healing and releases restore guard");
                Check(inventory.AcquiredItems[0].Description == original.Description,
                    "publication fixture does not alter the item's approved description");
            }
            finally
            {
                index[id] = original;
                inventory.ClearAllItems();
            }
            Check(PlayerStatItemCatalog.TryGet(id, out var restored) && ReferenceEquals(restored, original)
                && PlayerStatItemCatalog.Items.All(item => item.EnabledForRewards),
                "publication fixture restores original lookup and all eight positive definitions");
            Check(PlayerStatItemCatalog.IsRewardCandidate(id), "restored original item is reward eligible again");
            AssertStats(baseline, stats, "publication fixture cleanup preserves base stats");
        }

        private static void CheckHealingSourceContinuity(PlayerItemManager inventory, PlayerStats stats, float[] baseline)
        {
            var source = stats.GetHealthEffectSource("legacy-heal", "player:legacy-heal");
            stats.RuntimeStats.SetCurrentHealth(2);
            Equal(0, stats.RuntimeStats.HealingRemainder(source), "legacy heal fixture begins without a remainder");
            try
            {
                stats.Heal(.75f);
                Equal(2, stats.CurrentHealth, "fractional fixture heal waits for whole HP");
                Equal(.75f, stats.RuntimeStats.HealingRemainder(source), "fixture records remainder in existing heal source");
                Acquire(inventory, "vital_cell");
                Equal(3, stats.CurrentHealth, "HP item still heals exactly one whole HP beside a fractional remainder");
                Equal(.75f, stats.RuntimeStats.HealingRemainder(source), "HP item preserves the existing fractional heal source");
                Check(inventory.RemoveItem("vital_cell"), "remove HP item beside heal remainder");
                Equal(.75f, stats.RuntimeStats.HealingRemainder(source), "removing an item does not retire the player healing source");
                AssertStats(baseline, stats, "heal-source fixture leaves base stats intact");
            }
            finally
            {
                inventory.ClearAllItems();
                stats.RuntimeStats.RemoveHealthEffectSource(source);
            }
        }

        private static void CheckUnlimitedAndSpecialUniqueness(PlayerItemManager inventory, PlayerStats stats, float[] baseline)
        {
            for (int i = 0; i < 12; i++) Acquire(inventory, "dense_muscle");
            Check(inventory.ItemCount == 12 && !inventory.IsFull && inventory.MaxItemSlots == int.MaxValue,
                "inventory has no old three-slot limit after twelve acquisitions");
            Equal(baseline[2] + 12, stats.AttackPower, "twelve repeatables accumulate");
            Acquire(inventory, "double_core");
            Check(!inventory.TryAcquireItem("double_core", out var reason) && reason == PlayerItemAcquireFailureReason.DuplicateNotAllowed,
                "special duplicate rejection remains separate from capacity");
            Check(inventory.ItemCount == 13, "rejected special duplicate does not change inventory");
            Check(!inventory.TryAcquireItem("unknown_w1", out reason) && reason == PlayerItemAcquireFailureReason.NotFoundInCatalog,
                "unknown item rejection remains intact");
            Check(inventory.ItemCount == 13, "unknown item does not change inventory");
            ClearToBaseline(inventory, stats, baseline, "after capacity/special checks");
            Acquire(inventory, "DENSE_MUSCLE");
            Check(inventory.AcquiredItems[0].ItemId == "dense_muscle", "case-insensitive acquisition keeps canonical ID");
            ClearToBaseline(inventory, stats, baseline, "after case-insensitive acquisition");
        }

        private static void CheckActualSaveRoundtrip(PlayerItemManager inventory, PlayerStats stats, float[] baseline)
        {
            var all = new List<ExpectedItem>();
            for (int copy = 0; copy < 3; copy++)
            foreach (var item in Expected) { Acquire(inventory, item.Id); all.Add(item); }
            Check(inventory.ItemCount == 24 && !inventory.IsFull, "all eight items stack three times beyond any old slot cap");
            var expected = ExpectedStats(baseline, all);
            AssertStats(expected, stats, "all eight items combined");
            float savedHealth = stats.MaxHealth - 2;
            Check(savedHealth > baseline[0], "saved HP is above the base maximum to test full session ordering");
            stats.RuntimeStats.SetCurrentHealth(savedHealth);
            Check(SaveService.TrySaveActiveRun(out string error), "write actual isolated session: " + error);
            string file = new SaveFileStore(saveRoot).GetPath("normal.json");
            Check(File.Exists(file), "real save file exists only under isolated root");
            var disk = JsonUtility.FromJson<RunSaveData>(File.ReadAllText(file));
            Check(disk != null && disk.schemaVersion == 2, "schema2 save compatibility retained");
            AssertSavedCounts(disk.player.items, 3, "actual disk save");
            Equal(savedHealth, disk.player.currentHealth, "saved current HP retained");
            for (int pass = 0; pass < 2; pass++)
            {
                inventory.ClearAllItems();
                stats.RuntimeStats.SetCurrentHealth(2);
                // Reopen from disk, then use the real session adapter; manager-only restore does not own CurrentHP.
                SaveService.UseStorageRootForTests(saveRoot);
                Check(SaveService.TryContinue(GameDifficulty.Normal, out error), "continue actual disk save: " + error);
                int calls = healCalls;
                Check(SaveService.TryRestorePendingSession(out var biome, out error), "restore actual pending session: " + error);
                Check(biome == BiomeType.None, "Hub checkpoint restores without a biome transition");
                AssertSavedCounts(inventory.CaptureSavedItems(), 3, "full session restore pass" + pass);
                AssertStats(expected, stats, "full session restore stats pass" + pass);
                Equal(savedHealth, stats.CurrentHealth, "full session restores saved HP after item maxHP pass" + pass);
                Check(healCalls == calls, "full session restore dispatches no acquisition heals pass" + pass);
                Check(!inventory.IsRestoringSavedItems && !SaveService.IsRestorePending, "restore guards released pass" + pass);
                report.fullSessionRestores++;
            }
            Check(SaveService.TrySaveActiveRun(out error), "resave restored session: " + error);
            var resaved = JsonUtility.FromJson<RunSaveData>(File.ReadAllText(file));
            AssertSavedCounts(resaved.player.items, 3, "resaved session");
            Equal(savedHealth, resaved.player.currentHealth, "resaving does not add HP");
            Check(inventory.RemoveItem("vital_cell"), "remove one HP stack after full restore");
            all.Remove(Expected.First(item => item.Id == "vital_cell"));
            AssertStats(ExpectedStats(baseline, all), stats, "remove one restored HP source only");
            Check(inventory.ItemCount == 23, "one restored instance removed from24");
        }

        private static void AssertSavedCounts(IReadOnlyList<SavedItemStateData> saved, int each, string label)
        {
            Check(saved != null && saved.Count == Expected.Length * each, label + " total count");
            foreach (var item in Expected)
                Check(saved.Count(value => value.itemId == item.Id) == each, label + " count " + item.Id);
        }
        private static List<SavedItemStateData> Roundtrip(List<SavedItemStateData> saved)
            => JsonUtility.FromJson<ItemBundle>(JsonUtility.ToJson(new ItemBundle { items = saved })).items;
        private static void ClearToBaseline(PlayerItemManager inventory, PlayerStats stats, float[] baseline, string label)
        {
            inventory.ClearAllItems();
            Check(inventory.ItemCount == 0 && !inventory.IsFull, label + " empty unlimited inventory");
            AssertStats(baseline, stats, label + " baseline");
        }
        private static float[] Snapshot(PlayerStats stats)
            => new[] { stats.MaxHealth, stats.MoveSpeed, stats.AttackPower, stats.AttackSpeed, stats.AttackRange, stats.Magic, stats.SkillCooldownReduction };
        private static float[] ExpectedStats(float[] baseline, IEnumerable<ExpectedItem> items)
        {
            var result = (float[])baseline.Clone();
            var entries = items.ToArray();
            for (int i = 0; i < StatTypes.Length; i++)
            {
                double flat = 0, percent = 0;
                foreach (var item in entries.Where(item => item.Stat == StatTypes[i]))
                {
                    if (item.Mode == CharacterStatModifierMode.Flat) flat += item.Amount;
                    else percent += item.Amount;
                }
                result[i] = (float)((baseline[i] + flat) * (1d + percent));
            }
            return result;
        }
        private static void AssertStats(float[] expected, PlayerStats stats, string label)
        {
            var actual = Snapshot(stats);
            for (int i = 0; i < StatTypes.Length; i++) Equal(expected[i], actual[i], label + "/" + StatTypes[i]);
        }
        private static void Acquire(PlayerItemManager inventory, string id)
            => Check(inventory.TryAcquireItem(id, out var reason), "acquire " + id + " result=" + reason);
        private static void BeginHealObservation()
        {
            originalHeal = ItemInventoryBindings.Heal;
            Check(originalHeal != null, "actual heal binding is installed");
            healCalls = 0; healRequested = 0;
            ItemInventoryBindings.Heal = (recipient, amount) =>
            {
                healCalls++; healRequested += amount;
                originalHeal(recipient, amount);
            };
            observingHeal = true;
        }
        private static void EndHealObservation()
        {
            if (!observingHeal) return;
            ItemInventoryBindings.Heal = originalHeal;
            observingHeal = false;
        }
        private static void Check(bool value, string message)
        {
            if (!value) throw new InvalidOperationException(message);
            report.checks.Add(message);
        }
        private static void Equal(float expected, float actual, string label)
            => Check(!float.IsNaN(actual) && !float.IsInfinity(actual) && Math.Abs(expected - actual) <= Math.Max(.00001f, Math.Abs(expected) * .00001f),
                label + " expected=" + expected.ToString("R", CultureInfo.InvariantCulture) + " actual=" + actual.ToString("R", CultureInfo.InvariantCulture));
        private static void Expect<T>(Action action, string label) where T : Exception
        {
            try { action(); }
            catch (T) { Check(true, label); return; }
            throw new InvalidOperationException(label + " did not throw " + typeof(T).Name);
        }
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
            EndHealObservation();
            report.failure = failure; finishing = true;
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
            EndHealObservation();
            EditorSettings.enterPlayModeOptionsEnabled = previousOptionsEnabled;
            EditorSettings.enterPlayModeOptions = previousOptions;
            report.status = report.failure == null && report.consoleErrors.Count == 0 ? "PASS" : "FAIL";
            File.WriteAllText(reportPath, JsonUtility.ToJson(report, true));
            SaveService.ResetStaticStateForTests();
            EditorApplication.Exit(report.status == "PASS" ? 0 : 1);
        }
    }

    public sealed class RepeatableStatProbeImplementation : PlayerItemBase
    {
        public int ApplyCalls, RemoveCalls;
        public override void ApplyTo(PlayerStats stats) => ApplyCalls++;
        public override void ApplyToRecipient(IItemStatRecipient recipient) => ApplyCalls++;
        public override void RemoveFrom(PlayerStats stats) => RemoveCalls++;
        public override void RemoveFromRecipient(IItemStatRecipient recipient) => RemoveCalls++;
    }
}
