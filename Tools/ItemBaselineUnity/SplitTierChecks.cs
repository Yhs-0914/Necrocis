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
    public static class SplitTierChecks
    {
        private const BindingFlags Fields = BindingFlags.Instance | BindingFlags.NonPublic;
        [Serializable] private sealed class IsolationMarker { public string sourceRoot, projectRoot; }
        [Serializable] private sealed class ItemBundle { public List<SavedItemStateData> items; }
        [Serializable] private sealed class Report
        {
            public string status = "RUNNING", failure, unityVersion, projectRoot, saveRoot;
            public string scope = "Actual isolated MainMenu-to-Hub split ownership, independent split/beam/piercing tiers, reward eligibility and schema2 save checks. Combat and visual layout are tested separately.";
            public int menuFrame, hubFrame, finalFrame, scenarios, acquisitionOrders, crossFamilyOrders, mixedSaveOrders, rewardConfigurations, fullSessionRestores, publicationPaths, nestedMutationRejections, cardBindings;
            public bool headless = true;
            public List<string> enabledSplitIds = new List<string>();
            public List<string> descriptionTexts = new List<string>();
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
            reportPath = Path.GetFullPath(Argument("-splitTierReport") ?? "output/split-tier-checks.json");
            if (Within(reportPath, Path.Combine(projectRoot, "Assets")) || Within(reportPath, Path.Combine(projectRoot, "Packages"))
                || Within(reportPath, Path.Combine(projectRoot, "ProjectSettings")))
                throw new InvalidOperationException("Report cannot be written into game assets/settings.");
            Directory.CreateDirectory(Path.GetDirectoryName(reportPath));
            saveRoot = Path.Combine(projectRoot, "tmp", "split-tier-saves-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(saveRoot);
            PlayerSettings.companyName = "NecrocisSplitChecks";
            PlayerSettings.productName = "SplitChecks_" + Guid.NewGuid().ToString("N");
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
                if (EditorApplication.timeSinceStartup > deadline) throw new TimeoutException("Split tier checks timed out.");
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

        private static readonly string[] Family = { "split_fragment", "split_tissue", "radial_tissue" };
        private static readonly string[] BeamFamily = { "luminous_tissue", "beam_organ", "focusing_organ" };
        private static readonly string[] PiercingFamily = { "dilute_mucus", "piercing_mucus", "binding_mucus" };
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
            CheckCrossFamilyIndependence();
            CheckUpgradeSlot();
            CheckConflictingImplementation();
            CheckReplacementReentrancy();
            CheckSourceRetirement();
            CheckRewardRules();
            CheckCombinedFamilyRewards();
            CheckPublicationGate();
            CheckLegacyAndMixedSaves();
            CheckFullSessionSave();
        }

        private static void CheckDefinitions()
        {
            Check(SplitItemCatalog.Items.Count == 3, "only three split family stages are registered");
            Check(ItemDefinitions.All.Count == 105 && inventory.ItemEntries.Count == 105, "catalog includes recovery stages (105 total)");
            Check(inventory.ItemEntries.Select(x => x.ItemId).Distinct(StringComparer.OrdinalIgnoreCase).Count() == inventory.ItemEntries.Count, "runtime catalog IDs are unique");
            string[] names = { "갈라진 조직", "분열 조직", "방사 조직" };
            float[] ratios = { .20f, .35f, .45f };
            string[] percentages = { "20%", "35%", "45%" };
            string[] descriptions =
            {
                "W 탄은 1발당, 광선은 피해 주기별 1줄당 첫 적중 때 한 번, 양옆에 대상별 보정 전 피해의 20%인 추가 탄 1발씩 생성 (조건 피해 보정·적중 효과 적용, 재분열·추가 탄 자체 폭발 없음)",
                "W 탄은 1발당, 광선은 피해 주기별 1줄당 첫 적중 때 한 번, 양옆에 대상별 보정 전 피해의 35%인 추가 탄 1발씩 생성 (조건 피해 보정·적중 효과 적용, 재분열·추가 탄 자체 폭발 없음)",
                "W 탄은 1발당, 광선은 피해 주기별 1줄당 첫 적중 때 한 번, 양옆에 대상별 보정 전 피해의 45%인 추가 탄 1발씩 생성 (조건 피해 보정·적중 효과 적용, 재분열·추가 탄 자체 폭발 없음)"
            };
            for (int i = 0; i < Family.Length; i++)
            {
                Check(SplitItemCatalog.TryGet(Family[i].ToUpperInvariant(), out var definition), "case-insensitive split lookup " + Family[i]);
                Check(definition.Id == Family[i] && definition.Name == names[i] && definition.Tier == i + 1, "stable split ID/name/tier " + Family[i]);
                Check(definition.FamilyId == "split_tissue", "split metadata has its own stable family ID " + Family[i]);
                Check(ItemTierCatalog.TryGet(Family[i], out var shared) && ReferenceEquals(shared, definition), "shared registry resolves the live split definition " + Family[i]);
                Equal(ratios[i], definition.ChildDamageRatio, "approved child damage ratio " + Family[i]);
                Check(!string.IsNullOrWhiteSpace(definition.Description) && definition.Description.Contains(percentages[i]), "split description includes the independent approved percentage " + Family[i]);
                Check(definition.Description == descriptions[i], "independent approved split wording " + Family[i]);
                report.descriptionTexts.Add(definition.Description);
                Check(inventory.TryGetItemEntry(Family[i], out var entry) && entry.Description == definition.Description, "actual Hub uses current split description " + Family[i]);
                Check(entry.Icon != null, "actual Hub split icon is assigned " + Family[i]);
                report.iconAssetPaths.Add(AssetDatabase.GetAssetPath(entry.Icon));
                if (i != 1)
                {
                    var resource = Resources.Load<Sprite>("ItemIcons/" + definition.Id);
                    Check(resource != null && resource == entry.Icon && resource.name == definition.Id, "new split tier uses exact named resource sprite " + definition.Id);
                    string assetPath = "Assets/Resources/ItemIcons/" + definition.Id + ".png";
                    Check(AssetDatabase.GetAssetPath(resource) == assetPath, "new sprite asset path is exact " + definition.Id);
                    var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
                    Check(importer != null && importer.textureType == TextureImporterType.Sprite && importer.maxTextureSize == 512, "new sprite importer uses512 texture limit " + definition.Id);
                    Check(resource.texture != null && resource.texture.width > 0 && resource.texture.height > 0 && resource.texture.width <= 512 && resource.texture.height <= 512, "new sprite loads within512 pixels " + definition.Id);
                }
                if (definition.EnabledForRewards) report.enabledSplitIds.Add(definition.Id);
                Check(CampaignRewardRules.Role(Family[i]) == CampaignRewardRole.Attack, "all split stages preserve014 Attack role " + Family[i]);
                Check(!PlayerStatItemCatalog.IsRepeatable(Family[i]), "split stages are not repeatable stat rewards " + Family[i]);
            }
            Equal(90f, SplitItemCatalog.SideAngleDegrees, "existing side angle is90 degrees");
            Equal(.65f, SplitItemCatalog.ChildRangeRatio, "existing child range ratio is65 percent");
            Check(!inventory.IsFull && inventory.MaxItemSlots == int.MaxValue, "inventory remains unlimited");
            Check(!ItemTierCatalog.TryGet("dense_muscle", out _) && !ItemTierCatalog.TryGet("double_core", out _), "tier registry does not absorb unrelated items");
            report.scenarios++;
        }

        private static void CheckCrossFamilyIndependence()
        {
            foreach (int piercingTier in new[] { 1, 2, 3 })
            foreach (int beamTier in new[] { 1, 2, 3 })
            foreach (var order in Orders)
            {
                Reset(); Acquire("dense_muscle"); Acquire("dense_muscle"); Acquire(PiercingFamily[piercingTier - 1]); Acquire(BeamFamily[beamTier - 1]);
                var piercing = inventory.AcquiredItems.Single(item => PiercingFamily.Contains(item.ItemId));
                var beam = inventory.AcquiredItems.Single(item => BeamFamily.Contains(item.ItemId));
                var statSources = inventory.AcquiredItems.Where(item => item.ItemId == "dense_muscle").ToArray();
                int highest = 0;
                foreach (int splitTier in order)
                {
                    bool accepted = inventory.TryAcquireItem(Id(splitTier), out _);
                    Check(accepted == (splitTier > highest), "split order is independent of other two families " + piercingTier + "/" + beamTier);
                    highest = Math.Max(highest, splitTier);
                    AssertFamily(highest, "mixed acquisition retains highest split");
                    AssertPiercing(piercingTier, "split acquisition preserves piercing");
                    AssertBeam(beamTier, "split acquisition preserves beam");
                    Check(inventory.AcquiredItems.Contains(piercing) && inventory.AcquiredItems.Contains(beam), "split upgrades retain exact other-family acquisition instances");
                    Check(inventory.ItemCount == 5, "three families and two repeated stat sources remain separate");
                    foreach (var item in statSources) Check(inventory.AcquiredItems.Contains(item), "split upgrade preserves repeated stat instance");
                    Equal(baseline[2] + 2, stats.AttackPower, "split upgrades preserve repeated stat total");
                }
                var split = inventory.AcquiredItems.Single(item => Family.Contains(item.ItemId));
                if (piercingTier < 3) Acquire(PiercingFamily[2]);
                if (beamTier < 3) Acquire(BeamFamily[2]);
                AssertPiercing(3, "piercing independently reaches highest"); AssertBeam(3, "beam independently reaches highest"); AssertFamily(3, "other upgrades preserve split highest");
                Check(inventory.AcquiredItems.Contains(split), "other-family upgrades retain exact split instance");
                Check(inventory.RemoveItem(Id(3)), "remove split without affecting others");
                Check(!effects.HasSplitTissue && effects.HasPiercingMucus && effects.HasBeamOrgan, "removing split disables only split capability");
                AssertPiercing(3, "piercing survives split removal"); AssertBeam(3, "beam survives split removal");
                report.crossFamilyOrders++;
            }

        }

        private static void CheckCardBindings()
        {
            var ui = inventory.GetComponent<PlayerItemInventoryUI>();
            Check(ui != null, "actual Hub inventory card component exists");
            var containerField = typeof(PlayerItemInventoryUI).GetField("cardContainer", Fields);
            var create = typeof(PlayerItemInventoryUI).GetMethod("CreateItemCard", Fields);
            Check(containerField != null && create != null, "actual inventory card construction path is available");
            var originalContainer = containerField.GetValue(ui);
            var holder = new GameObject("SplitCardBindingProbe", typeof(RectTransform));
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
            var probe = ScriptableObject.CreateInstance<SplitTierProbeImplementation>();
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
            var old = effects.GetItemHealthEffectSource(Id(1), "split-retirement-fixture");
            var unrelated = stats.GetHealthEffectSource("split-unrelated", "audit:split-unrelated");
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
                    && SplitItemCatalog.TryGet(id, out var definition) && definition.EnabledForRewards), StringComparer.OrdinalIgnoreCase);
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
            var field = typeof(SplitItemCatalog).GetField("byId", BindingFlags.Static | BindingFlags.NonPublic);
            var index = field?.GetValue(null) as Dictionary<string, SplitItemCatalog.Definition>;
            Check(index != null, "publication fixture can replace one isolated lookup definition");
            var original = index[Id(2)];
            var disabled = new SplitItemCatalog.Definition(original.Id, original.Name, original.Tier, original.ChildDamageRatio, enabledForRewards: false);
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
            Check(SplitItemCatalog.TryGet(Id(2), out var restored) && ReferenceEquals(restored, original), "publication fixture restores original definition");
            report.scenarios++;
        }

        private static void CheckCombinedFamilyRewards()
        {
            string[] catalog = Family.Concat(PiercingFamily).Concat(BeamFamily).ToArray();
            for (int splitTier = 0; splitTier <= 3; splitTier++)
            for (int piercingTier = 0; piercingTier <= 3; piercingTier++)
            for (int beamTier = 0; beamTier <= 3; beamTier++)
            {
                var owned = new List<string>();
                if (splitTier != 0) owned.Add(Id(splitTier));
                if (piercingTier != 0) owned.Add(PiercingFamily[piercingTier - 1]);
                if (beamTier != 0) owned.Add(BeamFamily[beamTier - 1]);
                var expected = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < 3; i++)
                {
                    if (i + 1 > splitTier && SplitItemCatalog.TryGet(Family[i], out var split) && split.EnabledForRewards) expected.Add(Family[i]);
                    if (i + 1 > piercingTier && PiercingItemCatalog.TryGet(PiercingFamily[i], out var pierce) && pierce.EnabledForRewards) expected.Add(PiercingFamily[i]);
                    if (i + 1 > beamTier && BeamItemCatalog.TryGet(BeamFamily[i], out var beam) && beam.EnabledForRewards) expected.Add(BeamFamily[i]);
                }
                string label = "reward families split" + splitTier + "/piercing" + piercingTier + "/beam" + beamTier;
                var seenStarter = new HashSet<string>(); var seenNormal = new HashSet<string>(); var seenRefresh = new HashSet<string>();
                for (int seed = 0; seed < 32; seed++)
                {
                    var starter = CampaignRewardRules.ChooseStarterOffers(catalog, owned, seed);
                    var normal = CampaignRewardRules.ChooseOffers(catalog, owned, null, seed);
                    var refresh = CampaignRewardRules.RefreshOffers(Array.Empty<string>(), catalog, owned, null, seed);
                    AssertOfferEligibility(starter, expected, label + " starter"); AssertOfferEligibility(normal, expected, label + " normal"); AssertOfferEligibility(refresh, expected, label + " refresh");
                    seenStarter.UnionWith(starter); seenNormal.UnionWith(normal); seenRefresh.UnionWith(refresh);
                }
                Check(expected.SetEquals(seenStarter), label + " starter exposes every eligible stage");
                Check(expected.SetEquals(seenNormal), label + " normal exposes every eligible stage");
                Check(expected.SetEquals(seenRefresh), label + " refresh exposes every eligible stage");
                AssertOfferEligibility(CampaignRewardRules.RefreshOffers(catalog.Reverse(), catalog, owned, Id(1), 7), expected, label + " saved obsolete candidates filtered independently");
                report.rewardConfigurations++;
            }
            report.scenarios++;
        }

        private static void CheckLegacyAndMixedSaves()
        {
            Reset();
            var legacy = JsonUtility.FromJson<ItemBundle>("{\"items\":[{\"itemId\":\"split_tissue\"},{\"itemId\":\"piercing_mucus\"},{\"itemId\":\"beam_organ\"}]}");
            int choices = ChoiceCount(); inventory.RestoreSavedItems(legacy.items);
            AssertFamily(2, "legacy014 restores as unchanged stage2"); AssertPiercing(2, "legacy008 restores independently"); AssertBeam(2, "legacy011 restores independently");
            Check(inventory.CaptureSavedItems().Select(item => item.itemId).SequenceEqual(new[] { "split_tissue", "piercing_mucus", "beam_organ" }), "legacy014/008/011 IDs and order are not renamed");
            Check(ChoiceCount() == choices, "legacy restore has no acquisition record");
            foreach (var order in Orders)
            foreach (var piercingOrder in Orders)
            foreach (var beamOrder in Orders)
            {
                var mixed = new List<SavedItemStateData> { new SavedItemStateData { itemId = "dense_muscle" } };
                for (int i = 0; i < 3; i++)
                {
                    mixed.Add(new SavedItemStateData { itemId = Id(order[i]) });
                    mixed.Add(new SavedItemStateData { itemId = PiercingFamily[piercingOrder[i] - 1] });
                    mixed.Add(new SavedItemStateData { itemId = BeamFamily[beamOrder[i] - 1] });
                    mixed.Add(new SavedItemStateData { itemId = i == 1 ? "dense_muscle" : "vital_cell" });
                }
                mixed.Add(new SavedItemStateData { itemId = Id(3).ToUpperInvariant() });
                mixed.Add(new SavedItemStateData { itemId = PiercingFamily[2].ToUpperInvariant() });
                mixed.Add(new SavedItemStateData { itemId = BeamFamily[2].ToUpperInvariant() });
                var copy = Roundtrip(mixed); string original = JsonUtility.ToJson(new ItemBundle { items = copy });
                for (int pass = 0; pass < 2; pass++)
                {
                    inventory.ClearAllItems(); stats.RuntimeStats.SetCurrentHealth(2);
                    int before = ChoiceCount(), splitAcquired = 0, piercingAcquired = 0, beamAcquired = 0;
                    Action<PlayerItemManager, PlayerItemManager.AcquiredPlayerItem> callback = (sender, item) =>
                    { if (Family.Contains(item.ItemId)) splitAcquired++; if (PiercingFamily.Contains(item.ItemId)) piercingAcquired++; if (BeamFamily.Contains(item.ItemId)) beamAcquired++; };
                    inventory.ItemAcquired += callback;
                    try { inventory.RestoreSavedItems(copy); } finally { inventory.ItemAcquired -= callback; }
                    AssertFamily(3, "mixed save normalizes highest split regardless of order");
                    AssertPiercing(3, "mixed save normalizes highest piercing independently"); AssertBeam(3, "mixed save normalizes highest split independently");
                    Check(splitAcquired == 1 && piercingAcquired == 1 && beamAcquired == 1, "mixed restore installs one stage per family");
                    Check(inventory.ItemCount == 7, "mixed restore preserves four repeatables and three families");
                    Check(inventory.AcquiredItems.Where(x => !Family.Contains(x.ItemId) && !PiercingFamily.Contains(x.ItemId) && !BeamFamily.Contains(x.ItemId)).Select(x => x.ItemId)
                        .SequenceEqual(new[] { "dense_muscle", "vital_cell", "dense_muscle", "vital_cell" }), "mixed restore preserves unrelated item order");
                    Equal(baseline[2] + 2, stats.AttackPower, "mixed restore retains two attack sources");
                    Equal(baseline[0] + 2, stats.MaxHealth, "mixed restore retains two maximum HP sources");
                    Equal(2, stats.CurrentHealth, "mixed restore grants no acquisition healing");
                    Check(ChoiceCount() == before && !inventory.IsRestoringSavedItems, "mixed restore does not record choices and releases guard");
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
            Acquire(PiercingFamily[0]); Acquire(PiercingFamily[1]); Acquire(PiercingFamily[2]);
            Acquire(BeamFamily[0]); Acquire(BeamFamily[1]); Acquire(BeamFamily[2]);
            AssertSavedCounts(inventory.CaptureSavedItems(), "before real save");
            Check(inventory.ItemCount == 27 && !inventory.IsFull, "24 repeatable acquisitions plus three families exceed old slot limits");
            float[] expectedStats = Snapshot(); float expectedHp = stats.MaxHealth - 2;
            stats.RuntimeStats.SetCurrentHealth(expectedHp);
            Check(expectedHp > baseline[0], "saved HP exceeds base maximum to test restore ordering");
            Check(SaveService.TrySaveActiveRun(out string error), "write isolated actual session: " + error);
            string file = new SaveFileStore(saveRoot).GetPath("normal.json"); Check(File.Exists(file), "actual isolated save exists");
            var disk = JsonUtility.FromJson<RunSaveData>(File.ReadAllText(file)); Check(disk.schemaVersion == 2, "existing schema2 remains compatible");
            AssertSavedCounts(disk.player.items, "actual saved file"); int savedChoices = disk.balanceMetrics.events.Count(x => x.kind == "item");
            for (int pass = 0; pass < 2; pass++)
            {
                inventory.ClearAllItems(); stats.RuntimeStats.SetCurrentHealth(2); SaveService.UseStorageRootForTests(saveRoot);
                Check(SaveService.TryContinue(GameDifficulty.Normal, out error), "continue saved file pass " + pass + ": " + error);
                Check(SaveService.TryRestorePendingSession(out var biome, out error), "restore actual pending session pass " + pass + ": " + error);
                Check(biome == BiomeType.None && !SaveService.IsRestorePending && !inventory.IsRestoringSavedItems, "Hub resume releases restore guards");
                AssertSavedCounts(inventory.CaptureSavedItems(), "full restore pass " + pass); AssertSnapshot(expectedStats, "full restore retains same cumulative stats");
                Equal(expectedHp, stats.CurrentHealth, "full restore sets saved HP after maximum rebuilt");
                Check(ChoiceCount() == savedChoices, "full restore does not duplicate selection history"); report.fullSessionRestores++;
            }
            Check(SaveService.TrySaveActiveRun(out error), "resave restored session: " + error);
            var resaved = JsonUtility.FromJson<RunSaveData>(File.ReadAllText(file)); AssertSavedCounts(resaved.player.items, "resaved session");
            Check(resaved.balanceMetrics.events.Count(x => x.kind == "item") == savedChoices, "resave preserves choice count");
            Check(inventory.RemoveItem(Id(3)), "remove restored split highest");
            Check(!Family.Any(inventory.ContainsItem) && inventory.ItemCount == 26, "removing split does not resurrect lower split stages");
            AssertPiercing(3, "split removal preserves piercing"); AssertBeam(3, "split removal preserves beam");
            Check(inventory.RemoveItem(PiercingFamily[2]), "remove restored piercing highest");
            Check(!PiercingFamily.Any(inventory.ContainsItem) && inventory.ItemCount == 25, "piercing lower stages do not return"); AssertBeam(3, "beam survives both other removals");
            Check(inventory.RemoveItem(BeamFamily[2]), "remove restored beam highest");
            Check(!BeamFamily.Any(inventory.ContainsItem) && inventory.ItemCount == 24, "beam lower stages do not return");
            AssertSnapshot(expectedStats, "removing three families preserves all24 stat acquisitions"); report.scenarios++;
        }

        private static void AssertSavedCounts(IReadOnlyList<SavedItemStateData> saved, string label)
        {
            Check(saved.Count == 27, label + " contains27 records");
            Check(saved.Count(x => Family.Contains(x.itemId)) == 1 && saved.Count(x => x.itemId == Id(3)) == 1, label + " only highest split stage");
            Check(saved.Count(x => PiercingFamily.Contains(x.itemId)) == 1 && saved.Count(x => x.itemId == PiercingFamily[2]) == 1, label + " only highest piercing stage");
            Check(saved.Count(x => BeamFamily.Contains(x.itemId)) == 1 && saved.Count(x => x.itemId == BeamFamily[2]) == 1, label + " only highest split stage");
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
            Check(effects.HasSplitTissue, label + " split capability recognizes every split tier");
        }
        private static void AssertPiercing(int tier, string label)
        {
            var items = inventory.AcquiredItems.Where(item => PiercingFamily.Contains(item.ItemId)).ToArray();
            Check(items.Length == 1 && items[0].ItemId == PiercingFamily[tier - 1], label + " owns one independent piercing tier");
            for (int candidate = 1; candidate <= 3; candidate++)
                Check(inventory.ContainsItem(PiercingFamily[candidate - 1]) == (candidate == tier), label + " consistent piercing ContainsItem tier " + candidate);
            Check(effects.HasPiercingMucus, label + " piercing capability remains available");
        }
        private static void AssertBeam(int tier, string label)
        {
            var items = inventory.AcquiredItems.Where(item => BeamFamily.Contains(item.ItemId)).ToArray();
            Check(items.Length == 1 && items[0].ItemId == BeamFamily[tier - 1], label + " owns one independent beam tier");
            for (int candidate = 1; candidate <= 3; candidate++)
                Check(inventory.ContainsItem(BeamFamily[candidate - 1]) == (candidate == tier), label + " consistent beam ContainsItem tier " + candidate);
            Check(effects.HasBeamOrgan, label + " beam capability remains available");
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

    public sealed class SplitTierProbeImplementation : PlayerItemBase
    {
        public int ApplyCalls, RemoveCalls;
        public override void ApplyTo(PlayerStats stats) => ApplyCalls++;
        public override void ApplyToRecipient(IItemStatRecipient recipient) => ApplyCalls++;
        public override void RemoveFrom(PlayerStats stats) => RemoveCalls++;
        public override void RemoveFromRecipient(IItemStatRecipient recipient) => RemoveCalls++;
    }
}
