using System;
using System.Collections;
using System.Linq;
using Necrocis;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class ReflectiveSkinSlotChecks
    {
        private const string Skin = "reflective_skin", Shield = "platelet_membrane", Contract = "blood_contract";
        private static readonly string[] ColdOrder = { Contract, Skin, Shield };
        [Serializable] private class Report : HubItemReport { public int savedOrders; }
        private static Report report;

        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("skinSlots", report, Cases);
        }

        public static void Continue()
        {
            var args = Environment.GetCommandLineArgs();
            int index = Array.IndexOf(args, "-skinSave");
            if (index < 0 || index + 1 >= args.Length) throw new ArgumentException("Provide the previous run's saveRoot with -skinSave.");
            HubItemPlayMode.Run("skinContinue", new Report(), Restored, continueFrom: args[index + 1]);
        }

        private static DamageResult Take(EnemyController enemy, float amount)
        {
            Call(player.HealthComponent, "StopInvincibilityRoutine");
            return player.TryTakeDamage(enemy.CreateAttackDamage(amount));
        }

        private static void PrepareSlot(string[] ids)
        {
            Reset();
            player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.MaxHealth, 10, true);
            player.HealthComponent.ResetHealth();
            foreach (var id in ids) Acquire(id);
            var enemy = Enemy(Origin);
            var gate = new Gate();
            using (enemy.BindDamageGate(gate))
            {
                Check(Take(enemy, 1).HpBlock == DamageBlockReason.Absorbed && gate.Hits.Count == 0, "shield consumes first hit");
                for (int i = 0; i < 3; i++) Equal(1, Take(enemy, 1).HpApplied, "three ordinary HP losses");
                Check(gate.Hits.Count == 3 && gate.Hits.All(hit => hit.damage == .75f), "three reflections");
                Equal(.25f, enemy.Stats.DamageRemainder(effects.GetItemHealthEffectSource(Skin, "reflection")), "fraction remains with this attacker");
            }
            Check(SaveService.TrySaveActiveRun(out var error), "write actual Normal slot " + error);
        }

        private static void CheckRestored(string[] ids)
        {
            Check(inv.AcquiredItems.Select(x => x.ItemId).SequenceEqual(ids), "restored inventory order " + string.Join("/", ids));
            var rows = inv.CaptureSavedItems();
            Equal(0, rows.Single(x => x.itemId == Shield).plateletMembraneShield, "saved shield is spent");
            Check(rows.Single(x => x.itemId == Contract).bloodContractHitProgress == 3, "saved third contract hit");
            Equal(7, player.Stats.CurrentHealth, "saved current HP");
            Equal(10, player.Stats.MaxHealth, "saved max HP");
            var enemy = Enemy(Origin);
            float start = enemy.Stats.CurrentHealth;
            var gate = new Gate();
            using (enemy.BindDamageGate(gate))
            {
                Equal(3, Take(enemy, 2).HpApplied, "fourth contract hit adds one");
                Equal(2.25f, gate.Hits.Single().damage, "reflect actual three HP");
                Equal(start - 2, enemy.Stats.CurrentHealth, "two whole HP lost by new attacker");
                Equal(.25f, enemy.Stats.DamageRemainder(effects.GetItemHealthEffectSource(Skin, "reflection")), "new attacker's own remainder");
                Equal(1, Take(enemy, 1).HpApplied, "next ordinary hit");
                Equal(.75f, gate.Hits.Last().damage, "next hit completes a point");
                Check(gate.Hits.Count == 2, "exactly one reflection per exposed hit after continue");
                Equal(start - 3, enemy.Stats.CurrentHealth, "cumulative reflected HP");
                Check(inv.RemoveItem(Skin), "remove skin after restore");
                Take(enemy, 1);
                Check(gate.Hits.Count == 2, "item removal stops reflection");
            }
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            foreach (var ids in Orders(new[] { Skin, Shield, Contract }))
            {
                PrepareSlot(ids);
                inv.ClearAllItems();
                SaveService.UseStorageRootForTests(report.saveRoot);
                Check(SaveService.TryContinue(GameDifficulty.Normal, out var why) &&
                    SaveService.TryRestorePendingSession(out _, out why), "read and apply the saved slot " + why);
                CheckRestored(ids);
                report.savedOrders++;
            }
            PrepareSlot(ColdOrder);
            yield break;
        }

        private static IEnumerator Restored(PlayerController owner)
        {
            Begin(owner);
            CheckRestored(ColdOrder);
            yield break;
        }
    }
}
