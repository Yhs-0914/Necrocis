// Run from a marked disposable project with HubItemPlayMode and HubCombatFixture.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;
using static Necrocis.PlayerItemIds;
using Rand = UnityEngine.Random;

namespace NecrocisEditor
{
    public static class CombatOrderChecks
    {
        [Serializable] private sealed class Report : HubItemReport
        {
            public int basicOrders, skillOrders, defenseOrders, killOrders, statusOrders, reactionOrders, statOrders;
            public List<string> discrepancies = new List<string>();
        }
        private static Report report;
        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("combatOrder", report, Trial);
        }

        private static void Expect(bool condition, string label)
        {
            if (!condition) report.discrepancies.Add(label);
            else Check(true, label);
        }

        private static EnemyController Target(float hp = 100, float distance = 2)
        {
            var target = Enemy(Origin + Vector3.forward * distance);
            target.SuppressExperienceReward = true;
            target.Stats.SetBaseStat(CharacterStatType.MaxHealth, 100, true);
            target.Stats.SetCurrentHealth(hp);
            return target;
        }

        private static SavedItemStateData Row(string id) => inv.CaptureSavedItems().Single(x => x.itemId == id);

        private static IEnumerator Trial(PlayerController owner)
        {
            Begin(owner);
            Reset();
            var body = owner.GetComponent<Rigidbody>();
            body.constraints = RigidbodyConstraints.FreezeAll;
            owner.SpawnAt(Origin);
            body.position = Origin;
            owner.FaceDirection(PlayerController.Direction.Up);
            Set(attack, "meleeTargetMask", (LayerMask)~0);
            Set(attack, "rangedTargetMask", (LayerMask)~0);
            var stats = owner.Stats.RuntimeStats;
            stats.SetBaseStat(CharacterStatType.AttackPower, 20);
            stats.SetBaseStat(CharacterStatType.Magic, 0);
            var skills = owner.GetComponent<PlayerClassSkillController>();
            Set(skills, "enemyMask", (LayerMask)~0);
            Set(Get<object>(skills, "warriorSkill1"), "range", 7f);
            Set(Get<object>(skills, "warriorSkill1"), "damage", 50f);
            var original = Rand.state;
            float chance = Get<float>(effects, "executionInstinctChance");
            Set(effects, "executionInstinctChance", 1f);
            foreach (var order in Orders(new[]{ExecutionInstinctId, ClotDisruptorId, SlowCoagulumId}))
            {
                string tag = string.Join("/", order);
                foreach (string channel in new[]{"Q", "W", "beam"})
                {
                    Reset(order);
                    var target = Target(30);
                    target.StatusEffects.ApplyBleed(3.2f, .8f, 2f);
                    target.StatusEffects.ApplyMoveSpeedSlow(.3f, 3);
                    var gate = new Gate();
                    using (target.BindDamageGate(gate))
                    {
                        if (channel == "Q") Call(attack, "MeleeAttack");
                        else if (channel == "W") Inflict(target, 20);
                        else Call(attack, "FireBeam", Vector3.forward, 20f, 6f);
                    }
                    // The direct hit reaches exactly 10%. Only the accelerated bleed crosses that threshold.
                    Expect(target.Stats.CurrentHealth == 8 && gate.Hits.Count == 2,
                        $"{channel} execution before bleed, HP={target.Stats.CurrentHealth} {tag}");
                }
                report.basicOrders++;
                yield return null;
            }
            Set(effects, "executionInstinctChance", chance);
            foreach (var order in Orders(new[]{HeartSniperId, CompoundAntigenId, FrozenFissureId, FreezingNerveId}))
            {
                Reset(order);
                var target = Target();
                Inflict(target, 1);
                target.StatusEffects.ApplyBleed(5, 5, 1);
                var gate = new Gate();
                using (target.BindDamageGate(gate)) Call(skills, "ExecuteWarriorSkill1Cleave");
                string tag = string.Join("/", order);
                Expect(gate.Hits.Count == 2 && gate.Hits[0].damage == 76.25f && gate.Hits[1].damage == 11,
                    "081 x 125 with a separate 122 hit " + tag);
                // 122 consumes the old slow, then the current E supplies its full two seconds.
                yield return new WaitForSeconds(1.45f);
                Expect(target.StatusEffects.IsSlowed, "026 refresh after 122 " + tag);
                report.skillOrders++;
            }

            // Warrior E keeps its native contact bleed. A blocked hit must not apply item statuses.
            Reset(FreezingNerveId, HemorrhageOrganId, ToxicMucosaId);
            var blocked = Target();
            using (blocked.BindDamageGate(new Gate { Block = DamageBlockReason.Immune }))
                Call(skills, "ExecuteWarriorSkill1Cleave");
            Expect(blocked.StatusEffects.IsBleeding && !blocked.StatusEffects.IsSlowed && !blocked.StatusEffects.IsPoisoned &&
                blocked.StatusEffects.GetBleedTickDamage(effects.GetItemHealthEffectSource(HemorrhageOrganId, "bleed")) == 0,
                "blocked warrior E keeps only native bleed");

            CharacterStatType? roll = null;
            foreach (var order in Orders(new[]{ExoskeletonId, PlateletMembraneId, ReflectiveSkinId,
                         SeveranceReflexId, FrenzyHormoneId}))
            {
                Reset(order);
                owner.HealthComponent.ResetHealth();
                var foe = Target();
                var gate = new Gate();
                using (foe.BindDamageGate(gate))
                {
                    Rand.InitState(704);
                    var first = owner.TryTakeDamage(new EnemyDamageRequest(7, foe));
                    Expect(first.HpBlock == DamageBlockReason.Absorbed && gate.Hits.Count == 0 &&
                        Row(FrenzyHormoneId).frenzyHormoneCooldownRemaining == 0 && Row(SeveranceReflexId).severanceReflexSecondsRemaining == 0,
                        "070 plus shield blocks all reactions");
                    var second = owner.TryTakeDamage(new EnemyDamageRequest(7, foe));
                    var frenzy = Row(FrenzyHormoneId);
                    roll ??= frenzy.frenzyHormoneStat;
                    Expect(second.HpApplied == 1 && gate.Hits.Count == 1 && gate.Hits[0].damage == .75f &&
                        Row(SeveranceReflexId).severanceReflexSecondsRemaining == 3 &&
                        frenzy.frenzyHormoneStat == roll && frenzy.frenzyHormoneEffectRemaining == 3,
                        "071/068/090 after one HP loss " + string.Join("/",order));
                }
                report.defenseOrders++;
                yield return null;
            }

            foreach (var order in Orders(new[]{ImperfectRegenerationId, SeveranceReflexId, FrenzyHormoneId}))
            {
                Reset(order);
                owner.HealthComponent.ResetHealth();
                bool captured = false;
                void OnStat(CharacterStats _, CharacterStatChangedEventArgs args)
                {
                    if (captured) return;
                    captured = true;
                    var pending = Row(ImperfectRegenerationId);
                    Expect(pending.imperfectRegenHealPending && pending.imperfectRegenHealRemaining == 2 &&
                        Row(SeveranceReflexId).severanceReflexSecondsRemaining == 3 &&
                        Row(FrenzyHormoneId).frenzyHormoneCooldownRemaining == 8,
                        "090 stat callbacks see 067/068 timers " + string.Join("/", order));
                }
                stats.StatChanged += OnStat;
                try
                {
                    Rand.InitState(704);
                    owner.TryTakeDamage(new EnemyDamageRequest(1, null));
                }
                finally { stats.StatChanged -= OnStat; }
                Expect(captured,"one 090 roll published");
                report.reactionOrders++;
                yield return null;
            }

            // Use the same saved attack buff, debuff and flat bonus in different slot orders.
            Reset();
            stats.SetBaseStat(CharacterStatType.AttackPower, 1);
            float? power = null;
            foreach (var order in Orders(new[]{MacrophageId, ForbiddenGrowthId, MutationRampageId}))
            {
                inv.RestoreSavedItems(order.Select(id => new SavedItemStateData
                {
                    itemId = id, macrophageStacks = 1, macrophageSecondsRemaining = 4,
                    mutationRampageStat = MutationRampageStat.AttackPower, mutationRampageIsDebuff = true,
                    mutationRampageEffectRemaining = 7, mutationRampageRollRemaining = 15
                }).ToList());
                power ??= stats.AttackPower;
                Expect(stats.AttackPower == power && Mathf.Abs(stats.AttackPower - 3.7f) < .00001f,
                    "bit-identical 061 + 079 + 088 attack " + string.Join("/", order));
                Expect(inv.AcquiredItems.Select(x=>x.ItemId).SequenceEqual(order), "inventory order unchanged");
                report.statOrders++;
            }
            Reset();
            stats.SetBaseStat(CharacterStatType.AttackPower, 20);

            foreach (bool poisonFirst in new[]{false,true})
            {
                var target = Target();
                var source = HealthEffectSource.ForOwner(target,"order");
                var ven = source.WithEffect("poison");
                var wound = source.WithEffect("bleed");
                if (poisonFirst) target.StatusEffects.ApplyPoison(2,1,3,ven);
                target.StatusEffects.ApplyBleed(2,.5f,1,wound);
                if (!poisonFirst) target.StatusEffects.ApplyPoison(2,1,3,ven);
                var gate = new Gate();
                using (target.BindDamageGate(gate))
                    Call(target.StatusEffects, "AdvanceDots", Time.timeAsDouble + 2d);
                Expect(gate.Hits.Select(h=>h.source).SequenceEqual(new[]{wound,ven,wound,wound,ven,wound})
                    && target.Stats.CurrentHealth == 90, "chronological catch-up with poison first on ties " + poisonFirst);
                Reset();
            }

            foreach (var order in Orders(new[]{FreezingNerveId, FrozenFissureId, ClotDisruptorId, SlowCoagulumId}))
            {
                Reset(order);
                var target = Target();
                target.Stats.SetBaseStat(CharacterStatType.MaxHealth, 1000, true);
                var wound = HealthEffectSource.ForOwner(target, "order/old-bleed");
                target.StatusEffects.ApplyBleed(3.2f, .8f, 2, wound);
                target.StatusEffects.ApplyMoveSpeedSlow(.5f, .65f);
                var gate = new Gate();
                using (target.BindDamageGate(gate))
                {
                    Call(attack, "MeleeAttack");
                    Expect(gate.Ticks(wound) == 1, "124 advances exactly one old tick");
                    Call(skills, "ExecuteWarriorSkill1Cleave");
                    Expect(gate.Hits.Count(x=>x.source.EffectId.Contains(FrozenFissureId)) == 1,
                        "122 resolves exactly once during same-frame Q and E");
                    Call(target.StatusEffects, "AdvanceDots", Time.timeAsDouble + 4.1d);
                    Expect(gate.Ticks(wound) == 5, "four old ticks plus 128 bonus " + string.Join("/",order));
                }
                report.statusOrders++;
                yield return null;
            }
            Set(effects, "parasiticBombChance", 1f);
            foreach (var order in Orders(new[]{BloodContractId, MacrophageId, ParasiticBombId, SerumLeechId}))
            {
                Reset(order);
                var first = Target(1);
                var second = Target(1, 3);
                var witness = Target(100, 4);
                foreach (var e in new[]{first,second})
                {
                    e.StatusEffects.ApplyBleed(3, 1, 1);
                    e.StatusEffects.ApplyPoison(3, 1, 1);
                }
                var gate = new Gate();
                using (witness.BindDamageGate(gate)) first.TakeDamage(2);
                Expect(first.IsDead && second.IsDead && Row(BloodContractId).bloodContractKillProgress==2
                    && Row(MacrophageId).macrophageStacks==1 && Row(SerumLeechId).serumLeechKillProgress==1
                    && gate.Hits.Count == 1 && Mathf.Abs(gate.Hits[0].damage - 20.2f) < .001f,
                    "063 alone counts the second kill " + string.Join("/",order));
                report.killOrders++;
                yield return null;
            }
            Reset(BloodContractId, MacrophageId);
            var tagged = Target(2);
            tagged.TakeDamage(1);
            tagged.TakeFloodDamage(2);
            Expect(Row(BloodContractId).bloodContractKillProgress == 0 && Row(MacrophageId).macrophageStacks == 0,
                "an environmental finishing hit triggers no player item");
            Reset();
            Rand.state = original;
            Check(report.discrepancies.Count == 0, string.Join(" | ",report.discrepancies.Take(6)));
        }
    }
}
