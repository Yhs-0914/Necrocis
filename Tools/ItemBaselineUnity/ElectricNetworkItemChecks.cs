using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class ElectricNetworkItemChecks
    {
        private const string Chain = "electric_neural_network", Contract = "blood_contract", Host = "infected_host";
        private const string AttackBuff = "macrophage", SpeedBuff = "gluttonous_organ", Bind = "tentacle_colony";
        private static readonly string[] ColdOrder = { Contract, Chain, AttackBuff };

        [Serializable]
        private sealed class Report : HubItemReport
        {
            public int combatOrders, companionOrders, poisonBombOrders, slotOrders;
            public List<string> savedOrders = new List<string>();
            public double savedRemaining, resumedRemaining, elapsedUntilHit;
        }

        private static Report report;
        private static SavedItemStateData Saved(string id) => inv.CaptureSavedItems().Single(x => x.itemId == id);
        private static double Remaining => Saved(Chain).electricChainCooldownRemaining;
        private static EnemyController Mob(Vector3 point, float hp = 20)
        {
            var enemy = Enemy(point);
            enemy.Stats.SetBaseStat(CharacterStatType.MaxHealth, hp, true);
            return enemy;
        }
        private static void Kill(EnemyController enemy) =>
            enemy.TakeDamage(enemy.Stats.CurrentHealth + 1, player.GetHealthEffectSource("basic/melee"));
        private static void Near(double a, double b, string label) =>
            Check(Math.Abs(a - b) < .001, label + " expected=" + a + " actual=" + b);
        private static void Save() => Check(SaveService.TrySaveActiveRun(out var why), "write Normal slot " + why);

        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("electricItem", report, Cases);
        }

        public static void Continue()
        {
            report = new Report();
            var args = Environment.GetCommandLineArgs();
            HubItemPlayMode.Run("electricContinue", report, Continued,
                continueFrom: args[Array.IndexOf(args, "-electricSave") + 1]);
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            float oldStep = Time.captureDeltaTime;
            float oldChance = Get<float>(effects, "infectedHostChance");
            Time.captureDeltaTime = .0625f;
            try
            {
                foreach (float power in new[] { 0f, 1f, 10f, 40f })
                {
                    Reset(Chain);
                    owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, power);
                    var first = Mob(Origin);
                    // Register in reverse order. The first hop includes exactly 6m, later hops reach beyond the origin.
                    var targets = Enumerable.Range(1, 4).Reverse().Select(i => Mob(Origin + Vector3.right * (6 * i))).Reverse().ToArray();
                    var hitOrder = new List<EnemyController>();
                    foreach (var target in targets)
                        target.DamageTaken += (enemy, damage) => hitOrder.Add(enemy);
                    Kill(first);
                    Check(first.IsDead && hitOrder.SequenceEqual(targets.Take(3)), "three unique nearest hops in path order at power " + power);
                    Check(targets.Select(x => x.Stats.CurrentHealth).SequenceEqual(new[] { 19f, 19f, 19f, 20f }), "HP loss 1,1,1,0 at power " + power);
                    Near(5, Remaining, "internal cooldown reserved");
                }
                Reset(Chain);
                var origin = Mob(Origin);
                var exterior = Mob(Origin + Vector3.right * 6.02f);
                Kill(origin);
                Near(20, exterior.Stats.CurrentHealth, "outside radius");
                Near(0, Remaining, "no target leaves the chain ready");
                Reset(Chain);
                var guarded = Mob(Origin + Vector3.right * 2);
                var next = Mob(Origin + Vector3.right * 7);
                var gate = new Gate { Block = DamageBlockReason.Immune };
                using (guarded.BindDamageGate(gate))
                    Kill(Mob(Origin));
                Check(gate.Hits.Count == 1 && gate.Hits[0].source.EffectId.Contains(Chain), "one item hit routed through damage gate");
                Near(20, guarded.Stats.CurrentHealth, "immunity blocks damage");
                Near(19, next.Stats.CurrentHealth, "current continues from blocked target");
                Near(5, Remaining, "attempt consumed cooldown");

                Set(effects, "infectedHostChance", 1f);
                foreach (var order in Orders(new[] { Chain, Host, Contract, AttackBuff, SpeedBuff }))
                {
                    Reset();
                    // Let the natural update retire the previous kill buffs before the next independent run.
                    yield return null;
                    foreach (string id in order) Acquire(id);
                    var donor = Mob(Origin, 1);
                    var extras = Enumerable.Range(1, 4).Select(i => Mob(Origin + Vector3.right * i, 1)).ToArray();
                    Kill(donor);
                    string names = string.Join(" / ", order);
                    Check(extras.Take(3).All(e => e.IsDead) && !extras[3].IsDead, "only three chain kills " + names);
                    Check(Saved(Contract).bloodContractKillProgress == 4, "all four contract credits " + names);
                    Check(Saved(AttackBuff).macrophageStacks == 1 && Saved(SpeedBuff).gluttonousOrganStacks == 1, "primary kill alone grants each buff " + names);
                    Check(UnityEngine.Object.FindObjectsByType<PlayerBioSummon>(FindObjectsSortMode.None).Count(s => s.Kind == PlayerBioSummon.SummonKind.InfectedHost) == 1,
                        "only primary kill can raise a host " + names);
                    report.combatOrders++;
                }

                foreach (var order in Orders(new[] { Bind, Chain, Contract }))
                {
                    Reset(order);
                    owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 10);
                    Vector3 p = owner.transform.position;
                    var bound = Mob(p + Vector3.right * 4, 1);
                    var relay = Mob(p + Vector3.right * 8);
                    Call(effects, "ApplyTentacleBind");
                    Check(bound.IsDead && relay.Stats.CurrentHealth == 19 && Saved(Contract).bloodContractKillProgress == 1,
                        "a 076 kill starts one 077 chain " + string.Join(" / ", order));
                }

                var companions = CompanionKills(owner);
                while (companions.MoveNext()) yield return companions.Current;
                CheckOtherKillEffects();
                Reset(Chain);
                var close = Mob(Origin + Vector3.right);
                var far = Mob(Origin + Vector3.right * 3);
                var interrupt = new Gate { Callback = _ => inv.RemoveItem(Chain) };
                using (close.BindDamageGate(interrupt))
                    Kill(Mob(Origin));
                Near(19, close.Stats.CurrentHealth, "first hit accepted during removal");
                Near(20, far.Stats.CurrentHealth, "removal retires pending hops");
                Acquire(Chain);
                Near(0, Remaining, "reacquired item ready without stale cooldown");
                Kill(Mob(Origin));
                double leftAtPause = Remaining;
                float priorScale = Time.timeScale;
                try
                {
                    Time.timeScale = 0;
                    for (int i = 0; i < 5; i++) yield return null;
                    Near(leftAtPause, Remaining, "menu pause freezes cooldown");
                }
                finally { Time.timeScale = priorScale; }

                foreach (var order in Orders(ColdOrder))
                {
                    Reset(order);
                    var target = Mob(Origin + Vector3.right);
                    Kill(Mob(Origin, 1));
                    Check(target.Stats.CurrentHealth == 19, "initial chain before save");
                    double firedAt = Time.timeAsDouble;
                    while (Time.timeAsDouble < firedAt + 1.5 - .000001) yield return null;
                    double left = Remaining;
                    Near(3.5, left, "save partway through cooldown");
                    Save();
                    SaveService.UseStorageRootForTests(report.saveRoot);
                    Check(SaveService.TryContinue(GameDifficulty.Normal, out var why) && SaveService.TryRestorePendingSession(out _, out why), "restore Normal slot " + why);
                    Check(inv.AcquiredItems.Select(x => x.ItemId).SequenceEqual(order), "restore acquisition order");
                    Near(left, Remaining, "warm restore remaining time");
                    var deadline = CheckDeadline(target);
                    while (deadline.MoveNext()) yield return deadline.Current;
                    report.savedOrders.Add(string.Join(" / ", order));
                    report.slotOrders++;
                }

                Reset(ColdOrder);
                Kill(Mob(Origin, 1)); // no eligible target
                Near(0, Remaining, "fresh inventory starts ready");
                Mob(Origin + Vector3.right);
                Kill(Mob(Origin));
                double at = Time.timeAsDouble;
                while (Time.timeAsDouble - at < 3 - .000001) yield return null;
                report.savedRemaining = Remaining;
                Near(2, report.savedRemaining, "cold save has exactly two seconds left");
                Save();
            }
            finally
            {
                Time.captureDeltaTime = oldStep;
                Set(effects, "infectedHostChance", oldChance);
            }
        }

        private static IEnumerator CompanionKills(PlayerController owner)
        {
            foreach (var id in new[] { Host, "spore_colony" })
            foreach (var order in Orders(new[] { Chain, id }))
            {
                Reset(order);
                owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 10);
                if (id == Host) Kill(Mob(owner.transform.position + Vector3.right));
                double end = Time.timeAsDouble + 8.5;
                PlayerBioSummon summon = null;
                while (summon == null && Time.timeAsDouble < end)
                {
                    summon = UnityEngine.Object.FindFirstObjectByType<PlayerBioSummon>();
                    if (summon == null) yield return null;
                }
                var expectedKind = id == Host ? PlayerBioSummon.SummonKind.InfectedHost : PlayerBioSummon.SummonKind.Spore;
                Check(summon != null && summon.Kind == expectedKind, "natural companion ready " + id);
                var actualSource = Get<HealthEffectSource>(summon, "damageSource");
                var victim = Mob(summon.transform.position + Vector3.right * .1f, 1);
                var neighbor = Mob(victim.transform.position + Vector3.right * 4);
                var attackGate = new Gate();
                var chainGate = new Gate();
                using (victim.BindDamageGate(attackGate))
                using (neighbor.BindDamageGate(chainGate))
                {
                    double stopAt = Time.timeAsDouble + 1.5;
                    while (!victim.IsDead && Time.timeAsDouble < stopAt) yield return null;
                    Check(victim.IsDead && attackGate.Hits.Count == 1 && attackGate.Hits[0].source.Equals(actualSource),
                        "autonomous companion scores primary kill " + id);
                    Check(chainGate.Hits.Count == 1 && chainGate.Hits[0].source.EffectId.Contains(Chain)
                        && neighbor.Stats.CurrentHealth == 19, "companion kill starts the chain " + id);
                }
                report.companionOrders++;
            }
        }

        private static void CheckOtherKillEffects()
        {
            string[] items = { Chain, "infection_transference", "parasitic_bomb", Contract };
            float chance = Get<float>(effects, "parasiticBombChance");
            Set(effects, "parasiticBombChance", 1f);
            try
            {
                foreach (var order in new[] { items, items.Reverse().ToArray() })
                {
                    Reset(order);
                    var path = Enumerable.Range(1, 3).Select(i => Mob(Origin + Vector3.right * (5.5f * i), 1)).ToArray();
                    var witness = Mob(Origin + Vector3.right * 17.5f);
                    Kill(Mob(Origin));
                    Check(path.All(e => e.IsDead) && Saved(Contract).bloodContractKillProgress == 4,
                        "three credited electric kills beyond primary poison and bomb radii");
                    Check(witness.Stats.CurrentHealth == 20 && !witness.StatusEffects.IsPoisoned,
                        "electric kills cannot spread infection, detonate another bomb or restart electricity");
                    report.poisonBombOrders++;
                }
            }
            finally { Set(effects, "parasiticBombChance", chance); }
        }

        private static IEnumerator CheckDeadline(EnemyController target)
        {
            double left = Remaining, start = Time.timeAsDouble;
            float before = target.Stats.CurrentHealth;
            Kill(Mob(Origin));
            Near(before, target.Stats.CurrentHealth, "immediate kill while cooling cannot chain");
            while (Time.timeAsDouble + Time.captureDeltaTime < start + left - .0001)
                yield return null;
            Kill(Mob(Origin));
            Near(before, target.Stats.CurrentHealth, "last game step before deadline cannot chain");
            // The first eligible update is at or after the actual deadline, even for a sub-microsecond remainder.
            while (Remaining > 0d && Time.timeAsDouble - start <= left + Time.captureDeltaTime) yield return null;
            Check(Remaining == 0d, "cooldown actually reached zero before the next kill");
            Kill(Mob(Origin));
            Near(before - 1f, target.Stats.CurrentHealth, "first eligible kill at deadline chains");
            Near(5, Remaining, "next five-second cooldown begins on that kill");
            report.elapsedUntilHit = Time.timeAsDouble - start;
            Check(Math.Abs(report.elapsedUntilHit - left) <= Time.captureDeltaTime + .0001, "deadline accurate to one game step");
        }

        private static IEnumerator Continued(PlayerController owner)
        {
            Begin(owner);
            Time.captureDeltaTime = .03125f;
            Check(inv.AcquiredItems.Select(x => x.ItemId).SequenceEqual(ColdOrder), "Continue button restored all three items in order");
            report.resumedRemaining = Remaining;
            var target = Mob(Origin + Vector3.right);
            if (Environment.GetCommandLineArgs().Contains("-legacyChain"))
            {
                Near(0, Remaining, "legacy slot with no cooldown field starts ready");
                Kill(Mob(Origin));
                Near(19, target.Stats.CurrentHealth, "legacy first eligible kill chains");
            }
            else
            {
                Check(Remaining > 0 && Remaining <= 2, "only the unspent part of the saved two seconds remains");
                var deadline = CheckDeadline(target);
                while (deadline.MoveNext()) yield return deadline.Current;
            }
        }
    }
}
