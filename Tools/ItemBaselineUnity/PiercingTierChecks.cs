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
    public static class PiercingTierChecks
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        [Serializable] private sealed class IsolationMarker { public string sourceRoot, projectRoot; }
        [Serializable] private sealed class ItemBundle { public List<SavedItemStateData> items; }
        [Serializable] private sealed class Report
        {
            public string status = "RUNNING", failure, unityVersion, projectRoot, saveRoot;
            public string scope = "Actual isolated MainMenu-to-Hub piercing family ownership, reward eligibility and schema2 save checks. Projectile/beam combat and visual layout are tested separately.";
            public int menuFrame, hubFrame, finalFrame, scenarios, acquisitionOrders, mixedSaveOrders, fullSessionRestores, publicationPaths, nestedMutationRejections, cardBindings;
            public bool headless = true;
            public List<string> enabledRewardIds = new List<string>();
            public List<string> iconAssetPaths = new List<string>();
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
            reportPath = Path.GetFullPath(Argument("-piercingReport") ?? "output/piercing-tier-checks.json");
            if (Within(reportPath, Path.Combine(projectRoot, "Assets")) || Within(reportPath, Path.Combine(projectRoot, "Packages"))
                || Within(reportPath, Path.Combine(projectRoot, "ProjectSettings")))
                throw new InvalidOperationException("Report cannot be written into game assets/settings.");
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
            saveRoot = Path.Combine(projectRoot, "tmp", "piercing-saves-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(saveRoot);
            PlayerSettings.companyName = "NecrocisPiercingChecks";
            PlayerSettings.productName = "PiercingChecks_" + Guid.NewGuid().ToString("N");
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
                if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Piercing tier checks timed out.");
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
                Check(SaveService.HasActiveSession && !SaveService.IsRestorePending, "Normal session restoration completed");
                ExecuteChecks(players[0]);
                Stop(null);
            }
            catch (Exception error) { Stop(error.ToString()); }
        }

        private static readonly string[] Family = { "dilute_mucus", "piercing_mucus", "binding_mucus" };
        private static readonly string[] Repeatables = { "dense_muscle", "hardened_muscle", "vital_cell", "vital_organ", "swift_cell", "elastic_fiber", "elongated_fiber", "active_fiber" };
        private static readonly int[][] Orders = { new[] { 1, 2, 3 }, new[] { 1, 3, 2 }, new[] { 2, 1, 3 }, new[] { 2, 3, 1 }, new[] { 3, 1, 2 }, new[] { 3, 2, 1 } };
        private static PlayerItemManager inventory;
        private static PlayerStats stats;
        private static PlayerItemCombatEffects effects;
        private static float[] baseline;

        private static void ExecuteChecks(PlayerController player)
        {
            inventory = player.GetComponent<PlayerItemManager>();
            stats = player.GetComponent<PlayerStats>();
            effects = player.GetComponent<PlayerItemCombatEffects>();
            Check(inventory != null && stats != null && effects != null, "actual Hub inventory/stat/effect bindings exist");
            Check(inventory.ItemCount == 0, "fresh Hub has no acquired items");
            baseline = Snapshot();
            CheckDefinitions();
            CheckCardBindings();
            CheckInitialTiersAndRejections();
            CheckAcquisitionOrders();
            CheckUpgradeSlot();
            CheckConflictingImplementation();
            CheckReplacementReentrancy();
            CheckSourceRetirement();
            CheckRewardRules();
            CheckPublicationGate();
            CheckLegacyAndMixedSaves();
            CheckFullSessionSave();
        }

        private static void CheckDefinitions()
        {
            Check(PiercingItemCatalog.Items.Count == 3, "only three piercing family stages are registered");
            Check(ItemDefinitions.All.Count == 108 && inventory.ItemEntries.Count == 108, "catalog includes recovery stages (108 total)");
            Check(inventory.ItemEntries.Select(x => x.ItemId).Distinct(StringComparer.OrdinalIgnoreCase).Count() == inventory.ItemEntries.Count, "runtime catalog IDs are unique");
            string[] names = { "묽은 점액", "관통 점액", "결속 점액" };
            int[] maxTargets = { 2, 3, 3 };
            float[] ratios = { .75f, .75f, .9f };
            for (int i = 0; i < Family.Length; i++)
            {
                Check(PiercingItemCatalog.TryGet(Family[i].ToUpperInvariant(), out var definition), "case-insensitive family lookup " + Family[i]);
                Check(definition.Id == Family[i] && definition.Name == names[i] && definition.Tier == i + 1, "stable family ID/name/tier " + Family[i]);
                Check(definition.MaxTargets == maxTargets[i], "approved total target count " + Family[i]);
                Equal(ratios[i], definition.SubsequentDamageRatio, "approved subsequent damage ratio " + Family[i]);
                Check(inventory.TryGetItemEntry(Family[i], out var entry) && !string.IsNullOrWhiteSpace(entry.Description), "actual Hub catalog has family description " + Family[i]);
                Check(entry.Icon != null, "actual Hub family icon is assigned " + Family[i]);
                report.iconAssetPaths.Add(AssetDatabase.GetAssetPath(entry.Icon));
                if (i != 1)
                {
                    var resource = Resources.Load<Sprite>("ItemIcons/" + definition.Id);
                    Check(resource != null && resource == entry.Icon && resource.name == definition.Id,
                        "new tier uses its exact named resource sprite " + definition.Id);
                    string assetPath = "Assets/Resources/ItemIcons/" + definition.Id + ".png";
                    Check(AssetDatabase.GetAssetPath(resource) == assetPath, "new sprite asset path is exact " + definition.Id);
                    var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                    Check(importer != null && importer.textureType == TextureImporterType.Sprite && importer.maxTextureSize == 512,
                        "new sprite importer uses the approved512 texture limit " + definition.Id);
                    Check(resource.texture != null && resource.texture.width > 0 && resource.texture.height > 0
                        && resource.texture.width <= 512 && resource.texture.height <= 512,
                        "new sprite loads within512 pixels per texture dimension " + definition.Id);
                }
                if (definition.EnabledForRewards) report.enabledRewardIds.Add(definition.Id);
                Check(CampaignRewardRules.Role(Family[i]) == CampaignRewardRole.Utility, "all family stages preserve008 Utility role " + Family[i]);
                Check(!PlayerStatItemCatalog.IsRepeatable(Family[i]), "family stages are not repeatable stat rewards " + Family[i]);
            }
            Check(!inventory.IsFull && inventory.MaxItemSlots == int.MaxValue, "inventory remains unlimited");
            report.scenarios++;
        }

        private static void CheckCardBindings()
        {
            var ui = inventory.GetComponent<PlayerItemInventoryUI>();
            Check(ui != null, "actual Hub inventory card component exists");
            var containerField = typeof(PlayerItemInventoryUI).GetField("cardContainer", Fields);
            var create = typeof(PlayerItemInventoryUI).GetMethod("CreateItemCard", Fields);
            Check(containerField != null && create != null, "actual inventory card construction path is available");
            var originalContainer = containerField.GetValue(ui);
            var holder = new GameObject("PiercingCardBindingProbe", typeof(RectTransform));
            try
            {
                // Use the real card builder with a detached test container; do not open a modal or alter input/time scale.
                containerField.SetValue(ui, holder.transform);
                for (int i = 0; i < Family.Length; i++)
                {
                    Check(inventory.TryGetItemEntry(Family[i], out var entry), "card fixture resolves tier entry " + Family[i]);
                    create.Invoke(ui, new object[] { new PlayerItemManager.AcquiredPlayerItem(entry), i, 360f, false });
                    var card = holder.transform.GetChild(i);
                    var icon = card.Find("IconFrame/Icon")?.GetComponent<Image>();
                    var name = card.Find("Name")?.GetComponent<Text>();
                    var description = card.Find("Description")?.GetComponent<Text>();
                    Check(icon != null && icon.sprite == entry.Icon && icon.preserveAspect,
                        "actual card image binds assigned tier sprite " + Family[i]);
                    Check(name != null && name.text == entry.DisplayName, "actual card binds tier display name " + Family[i]);
                    Check(description != null && description.text == entry.CardDescription, "actual card binds current tier description " + Family[i]);
                    report.cardBindings++;
                }
            }
            finally { containerField.SetValue(ui, originalContainer); UnityEngine.Object.Destroy(holder); }
            report.scenarios++;
        }

        private static void CheckInitialTiersAndRejections()
        {
            foreach (int tier in new[] { 1, 2, 3 })
            {
                Reset();
                int choices = ChoiceCount();
                Check(inventory.CanAcquireItem(Id(tier)), "initial tier is directly acquirable " + tier);
                Acquire(Id(tier));
                AssertFamily(tier, "initial stage " + tier);
                Check(ChoiceCount() == choices + 1, "direct acquisition records exactly one choice " + tier);
                var owned = inventory.AcquiredItems[0];
                foreach (int candidate in new[] { 1, 2, 3 })
                {
                    bool expected = candidate > tier;
                    Check(inventory.CanAcquireItem(Id(candidate)) == expected, "CanAcquire respects tier ordering " + tier + " -> " + candidate);
                    if (expected) continue;
                    int before = ChoiceCount();
                    Check(!inventory.TryAcquireItem(Id(candidate), out var reason)
                        && reason == PlayerItemAcquireFailureReason.HigherOrEqualFamilyTierOwned, "same/lower stage rejected with explicit reason " + tier + " -> " + candidate);
                    Check(inventory.ItemCount == 1 && ReferenceEquals(inventory.AcquiredItems[0], owned), "rejection retains same acquisition instance");
                    Check(ChoiceCount() == before, "rejected tier never records a choice");
                }
                var allow = typeof(PlayerItemManager).GetField("allowDuplicateItems", Fields);
                Check(allow != null, "legacy duplicate fixture field exists");
                bool original = (bool)allow.GetValue(inventory);
                try
                {
                    allow.SetValue(inventory, true);
                    Check(!inventory.TryAcquireItem(Id(tier), out var reason)
                        && reason == PlayerItemAcquireFailureReason.HigherOrEqualFamilyTierOwned,
                        "legacy duplicate option cannot duplicate a tier family");
                    Check(!inventory.CanAcquireItem(Id(tier)), "CanAcquire agrees under legacy duplicate option");
                }
                finally { allow.SetValue(inventory, original); }
                AssertSnapshot(baseline, "family owns no unrelated base-stat modifiers");
                report.scenarios++;
            }
        }

        private static void CheckAcquisitionOrders()
        {
            foreach (var order in Orders)
            {
                Reset(); Acquire("dense_muscle"); Acquire("dense_muscle"); Acquire("vital_cell");
                stats.RuntimeStats.SetCurrentHealth(3);
                var unrelated = inventory.AcquiredItems.ToArray();
                int highest = 0;
                foreach (int tier in order)
                {
                    int beforeChoice = ChoiceCount(), removed = 0, acquired = 0;
                    int expected = Math.Max(highest, tier);
                    Action<PlayerItemManager, PlayerItemManager.AcquiredPlayerItem> onRemove = (sender, item) =>
                    { removed++; AssertFamily(expected, "removal notification observes final highest stage"); Check(sender.ItemCount == 4, "removal notification has no temporary empty slot"); };
                    Action<PlayerItemManager, PlayerItemManager.AcquiredPlayerItem> onAcquire = (sender, item) =>
                    { acquired++; AssertFamily(expected, "acquisition notification observes final highest stage"); Check(sender.ItemCount == 4, "acquisition notification preserves unrelated inventory"); };
                    inventory.ItemRemoved += onRemove; inventory.ItemAcquired += onAcquire;
                    bool accepted;
                    try { accepted = inventory.TryAcquireItem(Id(tier), out _); }
                    finally { inventory.ItemRemoved -= onRemove; inventory.ItemAcquired -= onAcquire; }
                    Check(accepted == (tier > highest), "acquisition outcome follows highest-only contract " + string.Join("-", order) + " next=" + tier);
                    Check(acquired == (accepted ? 1 : 0) && removed == (accepted && highest != 0 ? 1 : 0), "one replacement removal/acquisition notification pair");
                    Check(ChoiceCount() == beforeChoice + (accepted ? 1 : 0), "upgrade records new choice once; rejection records none");
                    highest = expected;
                    AssertFamily(highest, "order retained stage");
                    foreach (var item in unrelated) Check(inventory.AcquiredItems.Contains(item), "upgrade preserves unrelated acquisition instance " + item.ItemId);
                    Equal(baseline[0] + 1, stats.MaxHealth, "upgrade preserves W1 maximum HP");
                    Equal(baseline[2] + 2, stats.AttackPower, "upgrade preserves duplicate W1 attack sources");
                    Equal(3, stats.CurrentHealth, "upgrade grants no new HP healing");
                }
                report.acquisitionOrders++; report.scenarios++;
            }
        }

        private static void CheckUpgradeSlot()
        {
            Reset(); Acquire("dense_muscle"); Acquire(Id(1)); Acquire("vital_cell");
            var before = inventory.AcquiredItems.ToArray();
            int choices = ChoiceCount();
            Acquire(Id(3));
            AssertFamily(3, "higher reward replaces the held tier");
            Check(inventory.ItemCount == 3 && ReferenceEquals(inventory.AcquiredItems[0], before[0])
                && inventory.AcquiredItems[1].ItemId == Id(3) && ReferenceEquals(inventory.AcquiredItems[2], before[2]),
                "tier upgrade reuses its original slot and retains adjacent acquisitions");
            Check(ChoiceCount() == choices + 1, "upgrade records a single choice");
            report.scenarios++;
        }

        private static void CheckReplacementReentrancy()
        {
            Reset(); Acquire(Id(1));
            Action<PlayerItemManager, PlayerItemManager.AcquiredPlayerItem> callback = (sender, item) =>
            {
                AssertFamily(2, "replacement callback sees completed stage2");
                Check(!sender.TryAcquireItem("hardened_muscle", out var reason)
                    && reason == PlayerItemAcquireFailureReason.ItemChangeInProgress, "nested acquisition rejected during replacement notification");
                Check(!sender.TryAcquireItem(Id(3), out _), "nested tier upgrade rejected during notification");
                Check(!sender.RemoveItem(Id(2)), "nested removal rejected during notification");
                sender.ClearAllItems();
                sender.RestoreSavedItems(new List<SavedItemStateData> { new SavedItemStateData { itemId = Id(3) } });
                AssertFamily(2, "nested clear/restore cannot alter in-flight replacement notification");
                report.nestedMutationRejections += 5;
            };
            inventory.ItemRemoved += callback; inventory.ItemAcquired += callback;
            try { Acquire(Id(2)); }
            finally { inventory.ItemRemoved -= callback; inventory.ItemAcquired -= callback; }
            Check(inventory.TryAcquireItem(Id(3), out _), "replacement guard releases after notification");
            AssertFamily(3, "next independent acquisition succeeds");
            report.scenarios++;
        }

        private static void CheckConflictingImplementation()
        {
            Reset(); Acquire(Id(1));
            Check(inventory.TryGetItemEntry(Id(2), out var entry), "conflicting implementation fixture resolves incoming definition");
            var field = typeof(PlayerItemManager.PlayerItemEntry).GetField("implementation", Fields);
            Check(field != null, "implementation fixture field exists");
            var original = field.GetValue(entry);
            var probe = ScriptableObject.CreateInstance<PiercingTierProbeImplementation>();
            var previous = inventory.AcquiredItems[0];
            int choices = ChoiceCount();
            try
            {
                field.SetValue(entry, probe);
                Check(!inventory.CanAcquireItem(Id(2)), "CanAcquire rejects conflicting family implementation");
                Check(!inventory.TryAcquireItem(Id(2), out var reason)
                    && reason == PlayerItemAcquireFailureReason.ConflictingFamilyImplementation,
                    "automatic upgrade rejects duplicate execution path before mutation");
                Check(inventory.ItemCount == 1 && ReferenceEquals(previous, inventory.AcquiredItems[0]), "invalid incoming configuration preserves old acquisition");
                Check(probe.ApplyCalls == 0 && probe.RemoveCalls == 0 && ChoiceCount() == choices, "failed preflight invokes no effect or choice recording");
            }
            finally { field.SetValue(entry, original); UnityEngine.Object.Destroy(probe); }
            Check(inventory.CanAcquireItem(Id(2)), "restoring valid entry makes upgrade available again");
            report.scenarios++;
        }

        private static void CheckSourceRetirement()
        {
            Reset(); Acquire(Id(1)); stats.RuntimeStats.SetCurrentHealth(2);
            var old = effects.GetItemHealthEffectSource(Id(1), "w2-retirement-fixture");
            var unrelated = stats.GetHealthEffectSource("w2-unrelated", "audit:w2-unrelated");
            stats.Heal(.25f, old); stats.Heal(.5f, unrelated);
            Equal(.25f, stats.RuntimeStats.HealingRemainder(old), "synthetic retired source fixture exists");
            try
            {
                Acquire(Id(2));
                Equal(0, stats.RuntimeStats.HealingRemainder(old), "upgrade retires only old acquisition's tracked health source");
                Equal(.5f, stats.RuntimeStats.HealingRemainder(unrelated), "upgrade preserves unrelated player's remainder");
                Equal(2, stats.CurrentHealth, "retirement does not grant or erase whole HP");
            }
            finally { stats.RuntimeStats.RemoveHealthEffectSource(unrelated); }
            report.scenarios++;
        }

        private static void CheckRewardRules()
        {
            for (int ownedTier = 0; ownedTier <= 3; ownedTier++)
            {
                var owned = ownedTier == 0 ? Array.Empty<string>() : new[] { Id(ownedTier) };
                var expected = new HashSet<string>(Family.Where((id, index) => index + 1 > ownedTier
                    && PiercingItemCatalog.TryGet(id, out var definition) && definition.EnabledForRewards), StringComparer.OrdinalIgnoreCase);
                for (int seed = 0; seed < 8; seed++)
                {
                    AssertOfferSet(CampaignRewardRules.ChooseStarterOffers(Family, owned, seed), expected, "starter owned tier " + ownedTier);
                    AssertOfferSet(CampaignRewardRules.ChooseOffers(Family, owned, Id(1), seed), expected, "normal preferred-lower owned tier " + ownedTier);
                    AssertOfferSet(CampaignRewardRules.RefreshOffers(Family.Reverse(), Family, owned, Id(1), seed), expected, "refresh saved lower offers owned tier " + ownedTier);
                }
            }
            string[] mixed = Family.Concat(new[] { "dense_muscle", "double_core", "exoskeleton" }).ToArray();
            var mixedOwned = new[] { Id(3), "dense_muscle", "double_core" };
            var mixedExpected = new HashSet<string>(new[] { "dense_muscle", "exoskeleton" });
            AssertOfferSet(CampaignRewardRules.ChooseStarterOffers(mixed, mixedOwned, 13), mixedExpected, "starter preserves unrelated repeatable/special policy");
            AssertOfferSet(CampaignRewardRules.ChooseOffers(mixed, mixedOwned, Id(1), 13), mixedExpected, "normal preserves unrelated repeatable/special policy");
            AssertOfferSet(CampaignRewardRules.RefreshOffers(Family, mixed, mixedOwned, Id(1), 13), mixedExpected, "refresh removes all stale lower family choices");
            report.publicationPaths = 3; report.scenarios++;
        }

        private static void CheckPublicationGate()
        {
            Reset();
            var field = typeof(PiercingItemCatalog).GetField("byId", BindingFlags.Static | BindingFlags.NonPublic);
            var index = field?.GetValue(null) as Dictionary<string, PiercingItemCatalog.Definition>;
            Check(index != null, "publication fixture can replace one isolated lookup definition");
            var original = index[Id(2)];
            var disabled = new PiercingItemCatalog.Definition(original.Id, original.Name, original.Tier, original.MaxTargets,
                original.SubsequentDamageRatio, original.ConversionDamageBonus, enabledForRewards: false);
            try
            {
                index[Id(2)] = disabled;
                AssertOfferSet(CampaignRewardRules.ChooseStarterOffers(new[] { Id(2) }, Array.Empty<string>(), 3), new HashSet<string>(), "disabled stage is not a starter reward");
                AssertOfferSet(CampaignRewardRules.ChooseOffers(new[] { Id(2) }, Array.Empty<string>(), Id(2), 3), new HashSet<string>(), "disabled preferred stage is not a normal reward");
                AssertOfferSet(CampaignRewardRules.RefreshOffers(new[] { Id(2) }, new[] { Id(2) }, Array.Empty<string>(), Id(2), 3), new HashSet<string>(), "disabled saved offer is refreshed away");
                int before = ChoiceCount();
                inventory.RestoreSavedItems(Roundtrip(new List<SavedItemStateData> { new SavedItemStateData { itemId = Id(2) } }));
                AssertFamily(2, "disabled publication does not delete existing saved ownership");
                Check(ChoiceCount() == before, "disabled saved restore records no fresh selection");
            }
            finally { index[Id(2)] = original; inventory.ClearAllItems(); }
            Check(PiercingItemCatalog.TryGet(Id(2), out var restored) && ReferenceEquals(restored, original), "publication fixture restores original definition");
            report.scenarios++;
        }

        private static void CheckLegacyAndMixedSaves()
        {
            Reset();
            var legacy = JsonUtility.FromJson<ItemBundle>("{\"items\":[{\"itemId\":\"piercing_mucus\"}]}");
            int choices = ChoiceCount();
            inventory.RestoreSavedItems(legacy.items);
            AssertFamily(2, "legacy008 ID restores as same stage2");
            Check(inventory.CaptureSavedItems()[0].itemId == "piercing_mucus", "legacy008 saved ID is not renamed");
            Check(ChoiceCount() == choices, "legacy restore has no acquisition record");
            foreach (var order in Orders)
            {
                var mixed = new List<SavedItemStateData>
                {
                    new SavedItemStateData { itemId = "dense_muscle" }, new SavedItemStateData { itemId = Id(order[0]) },
                    new SavedItemStateData { itemId = "vital_cell" }, new SavedItemStateData { itemId = Id(order[1]) },
                    new SavedItemStateData { itemId = "dense_muscle" }, new SavedItemStateData { itemId = Id(order[2]) },
                    new SavedItemStateData { itemId = "vital_cell" }, new SavedItemStateData { itemId = Id(3).ToUpperInvariant() }
                };
                var copy = Roundtrip(mixed);
                string original = JsonUtility.ToJson(new ItemBundle { items = copy });
                for (int pass = 0; pass < 2; pass++)
                {
                    inventory.ClearAllItems(); stats.RuntimeStats.SetCurrentHealth(2);
                    int before = ChoiceCount(), familyAcquired = 0;
                    Action<PlayerItemManager, PlayerItemManager.AcquiredPlayerItem> callback = (sender, item) => { if (Family.Contains(item.ItemId)) familyAcquired++; };
                    inventory.ItemAcquired += callback;
                    try { inventory.RestoreSavedItems(copy); }
                    finally { inventory.ItemAcquired -= callback; }
                    AssertFamily(3, "mixed save normalizes tohighest independently of source order");
                    Check(familyAcquired == 1, "mixed restore normalizes before installing any obsolete lower stages");
                    Check(inventory.ItemCount == 5, "mixed restore preserves duplicate repeatables and only one tier");
                    Check(inventory.AcquiredItems.Where(x => !Family.Contains(x.ItemId)).Select(x => x.ItemId)
                        .SequenceEqual(new[] { "dense_muscle", "vital_cell", "dense_muscle", "vital_cell" }), "mixed restore preserves unrelated item order");
                    Equal(baseline[2] + 2, stats.AttackPower, "mixed restore keeps two attack sources");
                    Equal(baseline[0] + 2, stats.MaxHealth, "mixed restore keeps two maximum-HP sources");
                    Equal(2, stats.CurrentHealth, "mixed restore never grants acquisition healing");
                    Check(ChoiceCount() == before && !inventory.IsRestoringSavedItems, "mixed restore records nochoices and releases restore guard");
                    Check(JsonUtility.ToJson(new ItemBundle { items = copy }) == original, "normalization does not mutate saved input DTOs");
                }
                report.mixedSaveOrders++;
            }
            report.scenarios++;
        }

        private static void CheckFullSessionSave()
        {
            Reset();
            for (int copy = 0; copy < 3; copy++) foreach (var id in Repeatables) Acquire(id);
            Acquire(Id(1)); Acquire(Id(2)); Acquire(Id(3));
            AssertSavedCounts(inventory.CaptureSavedItems(), "before real save");
            Check(inventory.ItemCount == 25 && !inventory.IsFull, "24 repeated stat acquisitions plus one family exceed old slot limits");
            float[] expectedStats = Snapshot();
            float expectedHp = stats.MaxHealth - 2;
            stats.RuntimeStats.SetCurrentHealth(expectedHp);
            Check(expectedHp > baseline[0], "saved HP exceeds base maximum to test full restore ordering");
            Check(SaveService.TrySaveActiveRun(out string error), "write isolated actual session: " + error);
            string file = new SaveFileStore(saveRoot).GetPath("normal.json");
            Check(File.Exists(file), "actual isolated save exists");
            var disk = JsonUtility.FromJson<RunSaveData>(File.ReadAllText(file));
            Check(disk.schemaVersion == 2, "existing schema2 remains compatible");
            AssertSavedCounts(disk.player.items, "actual saved file");
            int savedChoices = disk.balanceMetrics.events.Count(x => x.kind == "item");
            for (int pass = 0; pass < 2; pass++)
            {
                inventory.ClearAllItems(); stats.RuntimeStats.SetCurrentHealth(2);
                SaveService.UseStorageRootForTests(saveRoot);
                Check(SaveService.TryContinue(GameDifficulty.Normal, out error), "continue saved file pass " + pass + ": " + error);
                Check(SaveService.TryRestorePendingSession(out var biome, out error), "restore real pending session pass " + pass + ": " + error);
                Check(biome == BiomeType.None && !SaveService.IsRestorePending && !inventory.IsRestoringSavedItems, "Hub resume leaves restore guards released");
                AssertSavedCounts(inventory.CaptureSavedItems(), "full restore pass " + pass);
                AssertSnapshot(expectedStats, "full restore retains same cumulative stats");
                Equal(expectedHp, stats.CurrentHealth, "full restore sets saved HP after maximum is rebuilt");
                Check(ChoiceCount() == savedChoices, "full restore does not duplicate item-selection history");
                report.fullSessionRestores++;
            }
            Check(SaveService.TrySaveActiveRun(out error), "resave restored session: " + error);
            var resaved = JsonUtility.FromJson<RunSaveData>(File.ReadAllText(file));
            AssertSavedCounts(resaved.player.items, "resaved session");
            Check(resaved.balanceMetrics.events.Count(x => x.kind == "item") == savedChoices, "resave preserves item-choice count");
            Check(inventory.RemoveItem(Id(3)), "remove restored top tier");
            Check(!Family.Any(inventory.ContainsItem) && inventory.ItemCount == 24, "removing restored top tier does not resurrect lower tiers");
            AssertSnapshot(expectedStats, "removing family preserves all24 stat acquisitions");
            report.scenarios++;
        }

        private static void AssertSavedCounts(IReadOnlyList<SavedItemStateData> saved, string label)
        {
            Check(saved.Count == 25, label + " contains25 acquisition records");
            Check(saved.Count(x => Family.Contains(x.itemId)) == 1 && saved.Count(x => x.itemId == Id(3)) == 1,
                label + " contains only the highest family stage");
            foreach (var id in Repeatables) Check(saved.Count(x => x.itemId == id) == 3, label + " retains three " + id);
        }
        private static string OfferFamilyKey(string id)
            => ItemTierCatalog.TryGet(id,out var tier)?"family:"+tier.FamilyId:"item:"+id;
        private static void AssertOfferSet(IReadOnlyCollection<string> actual, HashSet<string> expected, string label)
            => AssertOfferEligibility(actual,expected,label);
        private static void AssertOfferEligibility(IReadOnlyCollection<string> actual, HashSet<string> expected, string label)
        {
            int availableGroups=expected.Select(OfferFamilyKey).Distinct(StringComparer.OrdinalIgnoreCase).Count();
            Check(actual.Count==Math.Min(3,availableGroups),label+" fills available family-distinct slots");
            Check(actual.Distinct(StringComparer.OrdinalIgnoreCase).Count()==actual.Count,label+" IDs remain unique");
            Check(actual.Select(OfferFamilyKey).Distinct(StringComparer.OrdinalIgnoreCase).Count()==actual.Count,label+" one slot per family");
            Check(actual.All(expected.Contains),label+" only eligible published stages are offered");
        }
        private static void AssertFamily(int tier, string label)
        {
            var family = inventory.AcquiredItems.Where(item => Family.Contains(item.ItemId)).ToArray();
            Check(family.Length == 1 && family[0].ItemId == Id(tier), label + " owns exactly " + Id(tier));
            for (int candidate = 1; candidate <= 3; candidate++) Check(inventory.ContainsItem(Id(candidate)) == (candidate == tier), label + " consistent ContainsItem tier " + candidate);
        }
        private static string Id(int tier) => Family[tier - 1];
        private static int ChoiceCount() => SaveService.BalanceMetrics.events.Count(x => x.kind == "item");
        private static List<SavedItemStateData> Roundtrip(List<SavedItemStateData> items)
            => JsonUtility.FromJson<ItemBundle>(JsonUtility.ToJson(new ItemBundle { items = items })).items;
        private static void Reset()
        {
            inventory.ClearAllItems(); stats.RuntimeStats.SetCurrentHealth(stats.MaxHealth);
            Check(inventory.ItemCount == 0, "fixture reset clears inventory");
            AssertSnapshot(baseline, "fixture reset returns base stats");
        }
        private static float[] Snapshot() => new[] { stats.MaxHealth, stats.MoveSpeed, stats.AttackPower, stats.AttackSpeed, stats.AttackRange, stats.Magic, stats.SkillCooldownReduction };
        private static void AssertSnapshot(float[] expected, string label)
        { var actual = Snapshot(); for (int i = 0; i < expected.Length; i++) Equal(expected[i], actual[i], label + " stat" + i); }
        private static void Acquire(string id) => Check(inventory.TryAcquireItem(id, out var reason), "acquire " + id + " reason=" + reason);
        private static void Check(bool value, string message)
        { if (!value) throw new InvalidOperationException(message); report.checks.Add(message); }
        private static void Equal(float expected, float actual, string label)
            => Check(!float.IsNaN(actual) && !float.IsInfinity(actual) && Math.Abs(expected - actual) <= Math.Max(.00001f, Math.Abs(expected) * .00001f),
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

    public sealed class PiercingTierProbeImplementation : PlayerItemBase
    {
        public int ApplyCalls, RemoveCalls;
        public override void ApplyTo(PlayerStats stats) => ApplyCalls++;
        public override void ApplyToRecipient(IItemStatRecipient recipient) => ApplyCalls++;
        public override void RemoveFrom(PlayerStats stats) => RemoveCalls++;
        public override void RemoveFromRecipient(IItemStatRecipient recipient) => RemoveCalls++;
    }
}
