using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class ExoskeletonItemChecks
    {
        private const string Armor = "exoskeleton", Shield = "platelet_membrane", Skin = "reflective_skin";
        private const string Contract = "blood_contract", Barrier = "bio_barrier", Speed = "active_fiber";
        private static readonly string[] SlotOrder = { Skin, Speed, Armor, Shield, Contract };
        [Serializable] private class Report : HubItemReport { public int defenseOrders, speedOrders; }
        private static Report report;
        private static CharacterStats Stats => player.Stats.RuntimeStats;
        private static SavedItemStateData Row(string id) => inv.CaptureSavedItems().Single(x => x.itemId == id);
        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("armor", report, Cases);
        }
        public static void Continue()
        {
            string[] args = Environment.GetCommandLineArgs();
            string root = args[Array.IndexOf(args, "-armorSave") + 1];
            HubItemPlayMode.Run("armorContinue", new Report(), Continued, continueFrom:root);
        }

        private static void Start(params string[] ids)
        {
            Reset();
            Stats.SetBaseStat(CharacterStatType.MaxHealth, 10, true);
            Stats.SetBaseStat(CharacterStatType.MoveSpeed, 10);
            player.HealthComponent.ResetHealth();
            foreach (string id in ids) Acquire(id);
        }

        private static DamageResult Take(float damage, EnemyController enemy = null)
        {
            Call(player.HealthComponent, "StopInvincibilityRoutine");
            return player.TryTakeDamage(new EnemyDamageRequest(damage, enemy));
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            Start();
            Equal(4, Take(4).HpApplied, "unarmored heavy hit");
            Start(Armor);
            foreach (float incoming in new[] { .125f, .5f, 1f, 2f, 3f, 4f, 100f })
                Equal(1, Take(incoming).HpApplied, "unshielded damage " + incoming);
            Equal(0, Take(0).HpApplied, "zero damage");
            player.HealthComponent.GrantTemporaryInvincibility(1);
            Check(player.TryTakeDamage(new EnemyDamageRequest(4, null)).HpBlock == DamageBlockReason.Invincible, "i-frames");
            Call(player.HealthComponent, "StopInvincibilityRoutine");
            foreach (bool armored in new[] { false, true })
            {
                Start(armored ? new[] { Armor } : Array.Empty<string>());
                player.FaceDirection(PlayerController.Direction.Right);
                var dash = player.StartCoroutine((IEnumerator)Call(player, "DashCoroutine"));
                Check(player.IsDashInvincible, "actual dash starts with protection");
                Equal(20, Get<Vector3>(player, "dashVelocity").magnitude, "dash speed with armor=" + armored);
                Check(player.TryTakeDamage(new EnemyDamageRequest(4, null)).HpBlock == DamageBlockReason.Invincible, "damage during dash");
                yield return dash;
                Check(!player.IsDashInvincible, "dash protection expires");
            }

            Start(Armor);
            var status = player.GetComponent<PlayerStatusEffectController>();
            if (status == null) status = player.gameObject.AddComponent<PlayerStatusEffectController>();
            status.ApplyDamageOverTime(.2f, .2f, .25f);
            yield return new WaitForSeconds(.3f);
            Equal(9, Stats.CurrentHealth, "actual fractional status tick costs one HP");

            foreach (var order in Orders(new[]{Armor, Speed, "overclock_nerve"}))
            {
                Start(order);
                Equal(7.8f, Stats.MoveSpeed, "flat bonuses added before walking multiplier");
                Check(!inv.TryAcquireItem(Armor, out _), "unique armor cannot stack");
                Check(inv.RemoveItem(Armor), "remove armor through inventory");
                Equal(13, Stats.MoveSpeed, "remove only armor multiplier");
                Equal(3, Take(3).HpApplied, "normal incoming after removal");
                Acquire(Armor);
                Equal(7.8f, Stats.MoveSpeed, "reacquired exactly once");
                report.speedOrders++;
            }

            foreach (var order in Orders(new[] { Armor, Shield, Skin, Barrier, Contract }))
                CheckOrder(order);

            Start(Shield, Skin);
            var target = Enemy(Origin);
            Take(.5f, target);
            Equal(.5f, Row(Shield).plateletMembraneShield, "partial charge before armor acquisition");
            Acquire(Armor);
            var reflection = new Gate();
            using (target.BindDamageGate(reflection))
            {
                Equal(0, Take(4, target).HpApplied, "partial shield leaves half of the normalized point pending");
                Equal(0, Row(Shield).plateletMembraneShield, "partial shield exhausted");
                Equal(.5f, Stats.DamageRemainder(target.GetHealthEffectSource("attack")), "post-shield fraction still belongs to attacker");
                Equal(1, Take(.25f, target).HpApplied, "next normalized hit removes one HP");
                Check(reflection.Hits.Count == 1, "only the committed HP loss reflects");
            }
            Start(Contract, Armor);
            for (int i = 0; i < 3; i++) Take(1);
            Check(inv.RemoveItem(Armor), "remove before fourth contract hit");
            Equal(2, Take(1).HpApplied, "ordinary contract penalty returns on the next eligible hit");

            Start();
            inv.RestoreSavedItems(new[] {JsonUtility.FromJson<SavedItemStateData>("{\"itemId\":\"exoskeleton\"}")});
            Equal(6, Stats.MoveSpeed, "old ownership-only save restores armor");
            Equal(1, Take(4).HpApplied, "old item ID adopts fixed damage");

            Start(Armor, "overheated_organ", Shield, Skin);
            for (int i = 0; i < 10; i++) effects.NotifyBasicAttackPerformed(10, ~0, 8, Vector3.forward);
            Equal(9, Stats.CurrentHealth, "overheat fixed HP cost");
            Equal(1, Row(Shield).plateletMembraneShield, "HP cost bypasses shield");
            Start(Armor, "split_regeneration");
            Stats.SetCurrentHealth(1);
            Check(Take(4).Revived, "fixed half heart remains lethal at one HP and triggers revival");
            Equal(4, Stats.CurrentHealth,"revival health");
            inv.SplitRegenerationUsedForRun = false;
            Start(SlotOrder);
            Equal(0, Take(4).HpApplied, "shield depleted before save");
            Equal(1, Take(3).HpApplied, "exposed damage before save");
            Check(SaveService.TrySaveActiveRun(out string why), "write Normal slot " + why);
        }

        private static IEnumerator Continued(PlayerController owner)
        {
            Begin(owner);
            Check(inv.AcquiredItems.Select(x => x.ItemId).SequenceEqual(SlotOrder), "actual Continue restores acquisition order");
            Equal(6.6f, Stats.MoveSpeed, "restored movement bonus and armor multiplier");
            Equal(10, Stats.MaxHealth, "restored max HP");
            Equal(9, Stats.CurrentHealth, "restored current HP");
            Equal(0, Row(Shield).plateletMembraneShield, "shield stays spent");
            Check(Row(Contract).bloodContractHitProgress == 1, "contract count restored exactly once");
            Equal(1, Take(.25f).HpApplied, "fractional incoming fixed after cold restart");
            Check(inv.RemoveItem(Armor), "remove after Continue");
            Equal(11, Stats.MoveSpeed, "speed restored without leftover multiplier");
            Equal(4, Take(4).HpApplied, "ordinary damage after removal");
            yield break;
        }

        private static void CheckOrder(string[] order)
        {
            Start(order);
            var enemy = Enemy(Origin);
            var gate = new Gate();
            Set(Get<object>(effects, "timed"), "bioBarrierIdleTime", 10f);
            using (enemy.BindDamageGate(gate))
            {
                Check(Take(4, enemy).HpBlock == DamageBlockReason.Absorbed, "shield first on fixed damage");
                Equal(0, Row(Shield).plateletMembraneShield, "spent shield");
                Check(Row(Contract).bloodContractHitProgress == 0 && gate.Hits.Count == 0, "no reflected loss or contract on full absorb");
                for (int i = 0; i < 4; i++) Equal(1, Take(4, enemy).HpApplied, "four exposed hits at full barrier");
                Check(Row(Contract).bloodContractHitProgress == 0, "contract fourth hit consumed");
                Check(gate.Hits.Count == 4 && gate.Hits.All(h => Mathf.Approximately(h.damage,.75f)), "reflection uses actual HP loss");
                Equal(6, Stats.CurrentHealth, "identical equipment outcome in " + string.Join("/", order));
            }
            report.defenseOrders++;
        }
    }
}
