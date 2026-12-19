using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class RefluxItemChecks
    {
        private const string Reflux = "reflux_organ";
        private const string Size = "hypertrophy_cell";

        [Serializable] private sealed class Report : HubItemReport
        {
            public int acquisitionOrders, restores;
            public List<string> passHits = new List<string>();
        }

        private static Report report;
        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("refluxItem", report, Cases);
        }

        private static Projectile Launch()
        {
            var p = Shot(Origin, Vector3.right);
            p.Launch(Vector3.right, 100, (LayerMask)(~0), 8, effects);
            var anchor = new GameObject("047 return destination");
            fixtures.Add(anchor);
            anchor.transform.position = Origin;
            Set(p, "ownerTransform", anchor.transform);
            return p;
        }

        private static void TravelLeg(Projectile p, float length)
        {
            Physics.SyncTransforms();
            Call(p, "AdvanceFlightStep", length, Get<Vector3>(p, "moveDirection"), Get<uint>(p, "launchGeneration"));
        }

        private static void FourOnPath(bool sameDistance)
        {
            Reset(Reflux);
            var p = Launch();
            var actors = new EnemyController[4];
            var order = new List<int>();
            foreach (int i in new[] { 3, 2, 1, 0 })
            {
                var actor = Enemy(Origin + Vector3.right * (sameDistance ? 4 : 2 + i * 1.8f));
                actors[i] = actor;
                actor.DamageAccepted += _ => order.Add(i);
            }
            TravelLeg(p, 8);
            var outbound = sameDistance ? new[] { 3, 2, 1 } : new[] { 0, 1, 2 };
            Check(order.SequenceEqual(outbound), "earliest three outbound " + string.Join(",", order));
            Call(p, "BeginBoomerangReturn");
            TravelLeg(p, 8);
            var inbound = new[] { 3, 2, 1 };
            Check(order.Skip(3).SequenceEqual(inbound), "earliest three inbound " + string.Join(",", order.Skip(3)));
            for (int i = 0; i < actors.Length; i++)
            {
                int expected = outbound.Contains(i) ? 100 : 0;
                if (inbound.Contains(i)) expected += outbound.Contains(i) ? 60 : 100;
                Equal(1000 - expected, actors[i].Stats.CurrentHealth, "actual HP target " + i);
            }
            Check(!p.gameObject.activeSelf, "caught on long frame");
            Equal(.7f, p.transform.position.x - Origin.x, "caught at player radius");
            report.passHits.Add((sameDistance ? "equal distance: " : "travel order: ") + string.Join(",", order));
        }

        private static void TurnAndSnapshot()
        {
            Reset(Reflux);
            var p = Launch();
            var atTurn = Enemy(Origin + Vector3.right * 8);
            TravelLeg(p, 8);
            Check(inv.RemoveItem(Reflux), "remove only item in flight");
            Check(Get<int>(p, "maxTargetsPerLeg") == 3, "launched pass limit survives removal");
            // Exercise the actual Update transition with an enemy still touching the apex.
            Call(p, "Update");
            Equal(840, atTurn.Stats.CurrentHealth, "immediate turn hit 100 plus 60");
            TravelLeg(p, .1f);
            Equal(840, atTurn.Stats.CurrentHealth, "same enemy only once per pass");
            var plain = Launch();
            Acquire(Reflux);
            Check(Get<int>(plain, "maxTargetsPerLeg") == 0, "prior plain shot stays one-way");
            Equal(8, Get<float>(plain, "pulseRangeBudget"), "prior plain budget");
            var fresh = Launch();
            Equal(16, Get<float>(fresh, "pulseRangeBudget"), "new launch has round-trip budget");
            Check(!inv.TryAcquireItem(Reflux, out _), "047 rejects duplicate acquisition");
            inv.RemoveItem(Reflux);
            fresh.gameObject.SetActive(false);
            fresh.gameObject.SetActive(true);
            fresh.Launch(Vector3.right, 100, (LayerMask)(~0), 8, effects);
            Check(Get<int>(fresh, "maxTargetsPerLeg") == 0 && !Get<bool>(fresh, "returning"), "pooled shot has no stale pass");
        }

        private static void ReflectedPathAndBudget()
        {
            Reset(Reflux, Walls[1], Piercing[1], Splits[0]);
            var p = Launch();
            var e = Enemy(Origin + Vector3.right * 2);
            Wall(Origin + Vector3.right * 4, new Vector3(.2f, 5, 5));
            TravelLeg(p, 8);
            Equal(880, e.Stats.CurrentHealth, "bounce does not reopen the outbound hit list");
            Equal(8, Get<float>(p, "traveledDistance"), "turn after eight metres of reflected path");
            Check(p.transform.position.x < Origin.x && Get<int>(p, "remainingBounces") == 2, "one wall contact before turn");
            var anchor = Get<Transform>(p, "ownerTransform");
            anchor.position = Origin + Vector3.right * 20;
            Call(p, "BeginBoomerangReturn");
            TravelLeg(p, 8);
            Equal(808, e.Stats.CurrentHealth, "reflected return hits same enemy at 72");
            Check(!p.gameObject.activeSelf, "return ends at budget when owner is out of reach");
            var children = UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None)
                .Where(child => Get<Projectile.SpawnKind>(child, "spawnKind") == Projectile.SpawnKind.SplitChild).ToArray();
            Check(children.Length == 2, "only the first parent contact splits over the whole reflected round trip");
            foreach (var child in children)
            {
                Equal(24, Get<float>(child, "damage"), "split inherits outbound conversion once");
                Check(Get<int>(child, "maxTargetsPerLeg") == 0 && !Get<bool>(child, "reflectFlight"), "split child travels straight");
            }
        }

        private static void Ownership()
        {
            foreach (var partner in new[] { Size, "homing_cell", Piercing[2], Walls[1], Splits[1], Beams[1] })
            foreach (var ids in Orders(new[] { partner, Reflux }))
            {
                Reset(ids);
                var p = Launch();
                Equal(partner == Size ? 10 : 8, Get<float>(p, "returnDistance"), "outbound length both acquisition orders");
                Check(Get<int>(p, "maxTargetsPerLeg") == 3, "cap both orders");
                Check(inv.RemoveItem(partner) && inv.ContainsItem(Reflux), "partner removal preserves 047");
                Equal(16, Get<float>(Launch(), "pulseRangeBudget"), "047 alone after partner removal");
                Acquire(partner);
                Check(inv.RemoveItem(Reflux) && inv.ContainsItem(partner), "047 removal preserves partner");
                Check(Get<int>(Launch(), "maxTargetsPerLeg") == 0, "one-way after removal");
                report.acquisitionOrders++;
            }
            foreach (var ids in new[] { new[]{Reflux}, new[]{Size, Reflux, Piercing[2]}, new[]{Reflux, Size, Piercing[2]}, new[]{Size} })
            {
                Reset(ids);
                Check(SaveService.TrySaveActiveRun(out var error), "save Normal slot " + error);
                if (!inv.ContainsItem(Reflux)) Acquire(Reflux);
                var transient = Launch();
                Call(transient, "BeginBoomerangReturn");
                inv.ClearAllItems();
                SaveService.UseStorageRootForTests(report.saveRoot);
                Check(SaveService.TryContinue(GameDifficulty.Normal, out error) && SaveService.TryRestorePendingSession(out _, out error), "restore Normal slot " + error);
                Check(!transient.gameObject.activeSelf, "old flight retired on restore");
                Check(inv.AcquiredItems.Select(r => r.ItemId).SequenceEqual(ids), "restored inventory order");
                var p = Launch();
                bool enabled = ids.Contains(Reflux);
                float leg = ids.Contains(Size) ? 10 : 8;
                Equal(leg * (enabled ? 2 : 1), Get<float>(p, "pulseRangeBudget"), "restored budget");
                var e = Enemy(Origin + Vector3.right * 3);
                Hit(p, e);
                if (enabled) { Call(p, "BeginBoomerangReturn"); Hit(p, e); }
                Equal(1000 - (ids.Contains(Piercing[2]) ? 208 : enabled ? 160 : 100), e.Stats.CurrentHealth, "restored direct and repeated damage");
                report.restores++;
            }
        }

        private static void CheckRetiredRewards(PlayerController owner)
        {
            Reset();
            var catalog = inv.ItemEntries.Select(row => row.ItemId).ToArray();
            var active = catalog.Where(id => id != Reflux).ToArray();
            var oldChoices = new[] { Reflux, Size, "homing_cell" };
            for (int seed = 0; seed < 32; seed++)
            {
                Check(CampaignRewardRules.ChooseStarterOffers(catalog, null, seed)
                    .SequenceEqual(CampaignRewardRules.ChooseStarterOffers(active, null, seed)), "starter draws from active pool " + seed);
                Check(CampaignRewardRules.ChooseOffers(catalog, null, Reflux, seed)
                    .SequenceEqual(CampaignRewardRules.ChooseOffers(active, null, null, seed)), "preferred retired drop uses active pool " + seed);
            }
            var onlyRetired = new[] { Reflux.ToUpperInvariant() };
            Check(CampaignRewardRules.ChooseStarterOffers(onlyRetired, null, 1).Count == 0
                && CampaignRewardRules.ChooseOffers(onlyRetired, null, Reflux, 1).Count == 0
                && CampaignRewardRules.RefreshOffers(onlyRetired, onlyRetired, null, Reflux, 1).Count == 0,
                "retired item cannot occupy the last slot, including legacy casing");
            foreach (var id in Piercing)
                Check(CampaignRewardRules.ChooseOffers(new[] { Reflux, id }, null, Reflux, 1).SequenceEqual(new[] { id }),
                    "piercing stage still offered " + id);

            const string boxId = "test.retired-reflux-box";
            SaveService.RememberWorldReward(new WorldRewardSaveData { id = boxId, itemChoices = oldChoices.ToList() });
            Check(SaveService.TrySaveActiveRun(out var error), "save unopened old offer " + error);
            SaveService.UseStorageRootForTests(report.saveRoot);
            Check(SaveService.TryContinue(GameDifficulty.Normal, out error) && SaveService.TryRestorePendingSession(out _, out error),
                "continue with old unclaimed box " + error);
            var saved = SaveService.FindWorldReward(boxId);
            Check(saved != null && !saved.collected && saved.itemChoices.SequenceEqual(oldChoices.Skip(1)), "old box restored without 047");
            var obj = new GameObject("Restore unopened reward");
            fixtures.Add(obj);
            var spawner = obj.AddComponent<WorldItemSpawner>();
            Check((bool)Call(spawner, "SpawnStoredReward", saved), "restored world box spawns");
            var pickup = obj.GetComponentInChildren<WorldItemBoxPickup>();
            Check(pickup != null && Get<string>(pickup, "itemId") == Size, "box previews first eligible item");
            WorldItemRewardChoice.Prepare(saved, inv, pickup, Reflux);
            var choices = saved.itemChoices.ToArray();
            Check(choices.Length == 3 && choices.Distinct().Count() == 3 && choices.Take(2).SequenceEqual(oldChoices.Skip(1))
                && !choices.Contains(Reflux), "old choices kept and retired slot refilled");
            SaveService.UseStorageRootForTests(report.saveRoot);
            Check(SaveService.TryContinue(GameDifficulty.Normal, out error) && SaveService.TryRestorePendingSession(out _, out error),
                "reload refreshed reward " + error);
            Check(SaveService.FindWorldReward(boxId).itemChoices.SequenceEqual(choices), "replacement persists on disk");

            var ui = owner.GetComponent<PlayerItemInventoryUI>();
            Check(!ui.RequestReward(onlyRetired, null), "UI rejects retired-only offer");
            Check(ui.RequestReward(oldChoices, null), "UI opens remaining choices");
            Check(Get<List<string>>(ui, "rewardOptions").SequenceEqual(oldChoices.Skip(1)), "UI excludes retired card");
            Call(ui, "SelectReward", Reflux);
            Check(ui.IsOpen && !inv.ContainsItem(Reflux), "retired card cannot be claimed");
            Call(ui, "SelectReward", Size);
            Check(!ui.IsOpen && inv.ContainsItem(Size), "remaining card can be claimed");
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            CheckRetiredRewards(owner);
            FourOnPath(false);
            FourOnPath(true);
            TurnAndSnapshot();
            ReflectedPathAndBudget();
            Ownership();
            Reset();
            yield return null;
        }
    }
}
