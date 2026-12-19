using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Necrocis;
using UnityEngine;
using UnityEngine.UI;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class RemovedItemsChecks
    {
        private static readonly string[] Removed =
        {
            PlayerItemIds.LandingPadId, PlayerItemIds.CornerNerveId, PlayerItemIds.SteadyStepId,
            PlayerItemIds.EscapeVeinId, PlayerItemIds.InfectiousMucusId, PlayerItemIds.AcidSealId,
            "spiral_fiber", "spinal_hook", "impact_marrow", "clasping_tendon", "rehearsal_tissue", "retaliation_cortex"
        };

        private static readonly string[] LegacyOnly =
        {
            "blood_drone", "guardian_organ", "reflux_organ", "pulse_bullet", "bio_barrier"
        };

        private static readonly string[] Names = { "착지 연골", "모서리 감각", "안정 족궁", "도주 정맥", "전염 점액", "산성 밀봉포",
            "나선 섬유", "척추 갈고리", "충격 골수", "집게 힘줄", "복기 조직", "반격 피질" };
        private const string Retained = PlayerItemIds.CiliatedSoleId;
        private const string OldBox = "removed-items-old-box";
        private const string MixedBox = "removed-items-mixed-box";
        private static HubItemReport report;

        public static void Run()
        {
            report = new HubItemReport();
            HubItemPlayMode.Run("removedItems", report, Cases);
        }

        public static void RunContinue()
        {
            string[] args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-removedItemsPriorReport");
            if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("Missing -removedItemsPriorReport.");
            var previous = JsonUtility.FromJson<HubItemReport>(File.ReadAllText(args[index + 1]));
            if (previous.status != "PASS") throw new InvalidOperationException("The legacy save fixture did not pass.");
            HubItemPlayMode.Run("removedItemsContinue", new HubItemReport(), Continue,
                continueFrom: Path.Combine(previous.saveRoot, "legacy"));
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            Reset(Retained);
            Check(ItemDefinitions.All.Count == 114 && inv.ItemEntries.Count == 114, "Hub contains 114 items");
            var catalog = Get<List<PlayerItemManager.PlayerItemEntry>>(inv, "itemEntries");
            var starting = Get<List<string>>(inv, "startingItemIds");
            for (int i = 0; i < Removed.Length; i++)
            {
                string oldId = Removed[i].ToUpperInvariant();
                catalog.Add(new PlayerItemManager.PlayerItemEntry(oldId, Names[i], "Old description", PlayerItemCategory.BasicProjectile));
                starting.Add(oldId);
            }
            starting.AddRange(LegacyOnly);
            inv.RebuildCatalog();
            Check(inv.RewardItemIds.Count == 109 && inv.ItemEntries.Count == 114, "109 active items and 114 save definitions");
            Check(!starting.Any(PlayerItemIds.IsExcludedFromRewards), "serialized starting items cannot grant retired IDs");
            var all = inv.ItemEntries.Select(entry => entry.ItemId).ToArray();
            var excluded = Removed.Concat(LegacyOnly).Concat(new[] { "long_synapse", "opening_cartilage" }).ToArray();
            Check(new HashSet<string>(inv.RewardItemIds).SetEquals(all.Except(LegacyOnly)), "all and only eligible definitions enter the pool");
            var spawner = owner.gameObject.AddComponent<WorldItemSpawner>();
            spawner.SetAutoSpawnOnStart(false);
            foreach (string id in excluded)
            {
                string[] stale = { id.ToUpperInvariant() };
                Check(!inv.IsRewardCandidate(id) && !spawner.TrySpawnItemAt(id, Origin, false, true),
                    "reject a forced box for " + id);
                Check(CampaignRewardRules.ChooseStarterOffers(stale, null, 1).Count == 0
                    && CampaignRewardRules.ChooseOffers(stale, null, id, 1, level: 30).Count == 0
                    && CampaignRewardRules.RefreshOffers(stale, stale, null, id, 1, level: 30).Count == 0,
                    "retired-only catalog cannot grant " + id);
            }
            for (int seed = 0; seed < 512; seed++)
            {
                var starter = CampaignRewardRules.ChooseStarterOffers(all, null, seed);
                var drop = CampaignRewardRules.ChooseOffers(all, null, excluded[seed % excluded.Length], seed, JobType.Warrior, 30);
                Check(starter.Count == 3 && drop.Count == 3 && !starter.Concat(drop).Intersect(excluded).Any(),
                    "starter and drop exclude retired IDs for seed " + seed);
            }
            foreach (string id in Removed)
            {
                Check(CampaignRewardRules.IsRetiredReward(id)
                    && !CampaignRewardRules.ChooseStarterOffers(new[] { id }, null, 1).Contains(id)
                    && !CampaignRewardRules.ChooseOffers(new[] { id }, null, id, 1).Contains(id),
                    "removed item is ineligible for both rewards: " + id);
                Check(!ItemDefinitions.TryGet(id, out _) && !inv.TryGetItemEntry(id, out _)
                    && !inv.TryAcquireItem(id, out _) && !starting.Any(PlayerItemIds.IsExcludedFromRewards), "old serialized entry stays removed: " + id);
            }

            var panel = owner.GetComponent<PlayerItemTestPanel>();
            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            Check(!ui.RequestReward(excluded, null), "a reward draft with only excluded items cannot open");
            Check(ui.RequestReward(LegacyOnly.Concat(new[] { "homing_cell" }).ToList(), null), "mixed draft opens");
            Check(Get<List<string>>(ui, "rewardOptions").SequenceEqual(new[] { "homing_cell" }), "only a live reward is displayed");
            ui.SetOpen(false);
            Call(panel, "ShowPanel");
            var field = Get<InputField>(panel, "searchField");
            var rows = Get<Transform>(panel, "catalogContent");
            var held = Get<Transform>(panel, "acquiredContent");
            var summary = Get<Text>(panel, "summaryText");
            var visible = rows.GetComponentsInChildren<Button>();
            Check(visible.Length == 109 && summary.text.Contains("카탈로그: 109"), "F8 counts only active items");
            Check(inv.RewardItemIds.All(id => visible.Any(b => b.GetComponentInChildren<Text>().text.Contains("(" + id + ")"))),
                "F8 contains every active definition regardless of level");
            foreach (string id in LegacyOnly)
            {
                // Simulate stale selection state without relying on the row being visible.
                Set(panel, "selectedCatalogItemId", id.ToUpperInvariant());
                Call(panel, "AddSelectedCatalogItem");
                Call(panel, "SpawnSelectedCatalogItemAtPlayer");
                Check(!inv.ContainsItem(id), "F8 cannot grant retired item " + id);
            }

            var legacy = LegacyOnly.Select(id => new SavedItemStateData { itemId = id }).ToList();
            legacy.Add(new SavedItemStateData { itemId = Retained });
            inv.RestoreSavedItems(legacy);
            yield return null;
            Check(held.GetComponentsInChildren<Button>().Single().GetComponentInChildren<Text>().text.StartsWith("1. ")
                && summary.text.Contains("보유: 1개"), "F8 hides old holdings and numbers visible rows consecutively");
            foreach (string query in excluded.Concat(Names).Concat(LegacyOnly.Select(id => ItemDefinitions.All.Single(d => d.ItemId == id).DisplayName)))
            {
                field.text = query;
                yield return null;
                Check(rows.GetComponentsInChildren<Button>().Length == 0 && held.GetComponentsInChildren<Button>().Length == 0
                    && summary.text.Contains("0/109") && summary.text.Contains("0/1"), "F8 has no match for " + query);
            }
            field.text = Retained;
            yield return null;
            Check(rows.GetComponentsInChildren<Button>().Length == 1, "F8 still finds a retained item");
            Set(panel, "selectedAcquiredItemId", LegacyOnly[0]);
            Call(panel, "RemoveSelectedAcquiredItem");
            Check(inv.ContainsItem(LegacyOnly[0]), "stale F8 selection cannot remove hidden ownership");
            Call(panel, "ClearAllItems");
            Check(inv.AcquiredItems.Select(item => item.ItemId).SequenceEqual(LegacyOnly),
                "F8 clear removes active items only");
            Call(panel, "HidePanel");

            Reset(Retained);
            Check(inv.ItemCount == 1, "normal reset still clears all ownership");
            Check(SaveService.TrySaveActiveRun(out string error), "save an isolated Normal slot " + error);
            string path = Path.Combine(report.saveRoot, "Saves", "normal.json");
            var oldRun = JsonUtility.FromJson<RunSaveData>(File.ReadAllText(path));
            oldRun.player.items.AddRange(LegacyOnly.Select(id => new SavedItemStateData { itemId = id }));
            oldRun.player.items.AddRange(Removed.Select(id => new SavedItemStateData { itemId = id }));
            oldRun.world.rewards.Add(new WorldRewardSaveData
            {
                id = OldBox, itemChoices = Removed.Concat(LegacyOnly.Select(id => id.ToUpperInvariant())).ToList()
            });
            oldRun.world.rewards.Add(new WorldRewardSaveData
            {
                id = MixedBox, itemChoices = new List<string> { LegacyOnly[0], PlayerItemIds.AcidicRuptureId, Removed[0] }
            });
            string oldJson = JsonUtility.ToJson(oldRun, true);
            string legacyDirectory = Path.Combine(report.saveRoot, "legacy", "Saves");
            Directory.CreateDirectory(legacyDirectory);
            File.WriteAllText(Path.Combine(legacyDirectory, "normal.json"), oldJson);
            File.WriteAllText(path, oldJson);
            SaveService.UseStorageRootForTests(report.saveRoot);
            Check(SaveService.TryContinue(GameDifficulty.Normal, out error)
                && SaveService.TryRestorePendingSession(out _, out error), "load a Normal disk slot with all removed items " + error);
            CheckRestoredRun(owner);
            Check(SaveService.TrySaveActiveRun(out error), "write migrated Normal slot " + error);
            var migrated = JsonUtility.FromJson<RunSaveData>(File.ReadAllText(path));
            Check(migrated.player.items.Select(item => item.itemId).SequenceEqual(new[] { Retained }.Concat(LegacyOnly))
                && !migrated.world.rewards.Single(reward => reward.id == OldBox).itemChoices.Any(PlayerItemIds.IsExcludedFromRewards),
                "the next save physically drops removed item and reward entries");

            Reset(PlayerItemIds.AcidicRuptureId, PlayerItemIds.InfectionTransferenceId);
            var donor = Enemy(Origin);
            var neighbor = Enemy(Origin + Vector3.right);
            Inflict(donor, 10f);
            Check(GameObject.Find("AcidPuddle") != null, "017 still creates its ordinary acid pool");
            Inflict(donor, 9999f);
            Check(donor.IsDead && neighbor.StatusEffects != null && neighbor.StatusEffects.IsPoisoned, "078 still applies fresh poison after a kill");
        }

        private static IEnumerator Continue(PlayerController owner)
        {
            Begin(owner);
            CheckRestoredRun(owner);
            yield return null;
        }

        private static void CheckRestoredRun(PlayerController owner)
        {
            Check(inv.AcquiredItems.Select(item => item.ItemId).SequenceEqual(new[] { Retained }.Concat(LegacyOnly)),
                "legacy load keeps old ownership and skips removed IDs");
            var old = SaveService.FindWorldReward(OldBox);
            var mixed = SaveService.FindWorldReward(MixedBox);
            Check(old != null && old.itemChoices.Count == 0 && mixed != null
                && mixed.itemChoices.SequenceEqual(new[] { PlayerItemIds.AcidicRuptureId }), "old unopened drafts retain only valid choices");
            WorldItemRewardChoice.Prepare(old, inv, owner, null);
            WorldItemRewardChoice.Prepare(mixed, inv, owner, null);
            Check(old.itemChoices.Count == 3 && mixed.itemChoices.Count == 3
                && mixed.itemChoices[0] == PlayerItemIds.AcidicRuptureId
                && !old.itemChoices.Concat(mixed.itemChoices).Any(PlayerItemIds.IsExcludedFromRewards), "old boxes refill while keeping the valid previous choice");
        }
    }
}
