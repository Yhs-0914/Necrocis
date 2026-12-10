using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static partial class HeartSniperItemChecks
    {
        private const string Heart = "heart_sniper", Buff = "macrophage", Muscle = "dense_muscle",
                             Contract = "blood_contract";
        private static readonly string[] ColdOrder = { Heart, Muscle, Buff };
        [Serializable]
        private sealed class SkillRow
        {
            public string skill;
            public float control, exact, below, stacked, controlTick, heartTick;
        }
        [Serializable]
        private sealed class Report : HubItemReport
        {
            public int combatOrders, slotOrders, savedStacks, resumedStacks;
            public float savedPower, resumedPower, coldHigh, coldLow;
            public double savedSeconds, resumedSeconds;
            public List<string> restoredOrders = new List<string>();
            public List<SkillRow> skills = new List<SkillRow>();
        }
        private static Report report;
        private static double Now => Time.timeAsDouble;
        private static float Power => player.Stats.AttackPower;
        private static SavedItemStateData BuffSave() => inv.CaptureSavedItems().Single(x => x.itemId == Buff);
        private static EnemyController Foe(float hp, float maxHP = 100, Vector3 offset = default)
        {
            var e = Enemy(Origin + offset);
            e.Stats.SetBaseStat(CharacterStatType.MaxHealth, maxHP, true);
            e.Stats.SetCurrentHealth(hp);
            return e;
        }
        private static void Prime(int stacks)
        {
            for (int i = 0; i < stacks; i++)
            {
                var e = Foe(1, 100, Vector3.left * (20 + 10 * i));
                e.TakeDamage(1, player.GetHealthEffectSource("basic/melee"));
            }
        }
        private static Projectile Fire()
        {
            Call(attack, "RangedAttack");
            return UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Single();
        }
        private static float Impact(Projectile projectile, EnemyController e)
        {
            var gate = new Gate();
            using (e.BindDamageGate(gate)) Hit(projectile, e);
            Check(gate.Hits.Count == 1, "one registered W hit");
            return gate.Hits[0].damage;
        }
        private static float W(EnemyController e) => Impact(Fire(), e);
        private static void Near(double expected, double actual,
                                 string label) => Check(Math.Abs(expected - actual) < .002,
                                                        label + " expected=" + expected + " actual=" + actual);
        private static IEnumerator Until(double end)
        {
            while (Now < end - .000001)
                yield return null;
        }
        private static void Save() => Check(SaveService.TrySaveActiveRun(out var why),
                                            "write actual Normal slot " + why);
        private static void Load()
        {
            SaveService.UseStorageRootForTests(report.saveRoot);
            Check(SaveService.TryContinue(GameDifficulty.Normal, out var why) &&
                      SaveService.TryRestorePendingSession(out _, out why),
                  "restore actual Normal slot " + why);
        }
        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("heartItem", report, Cases);
        }
        public static void Continue()
        {
            report = new Report();
            var args = Environment.GetCommandLineArgs();
            HubItemPlayMode.Run("heartContinue", report, Cold,
                                continueFrom: args[Array.IndexOf(args, "-heartSave") + 1]);
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            Reset();
            float natural = Power, oldStep = Time.captureDeltaTime;
            Time.captureDeltaTime = .0625f;
            try
            {
                owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 8);
                Reset(Heart);
                Check(!inv.TryAcquireItem(Heart, out _), "unique heart sniper cannot multiply twice");
                foreach (int max in new[] { 5, 10, 35, 100, 1000 })
                {
                    int exact = max * 3 / 5;
                    foreach (int delta in new[] { -1, 0, 1 })
                    {
                        var e = Foe(exact + delta, max);
                        Near(delta < 0 ? 8 : 10, W(e), "integer HP ratio at " + (exact + delta) + "/" + max);
                    }
                }
                var crossed = Foe(66);
                Near(10, W(crossed), "crossing impact receives whole bonus");
                Near(56, crossed.Stats.CurrentHealth, "HP after crossing");
                Near(8, W(crossed), "next W immediately sees under 60 percent");
                Near(48, crossed.Stats.CurrentHealth, "HP after follow-up");
                var landed = Foe(70);
                Near(10, W(landed), "lands exactly on threshold");
                Near(60, landed.Stats.CurrentHealth, "70 to 60");
                Near(10, W(landed), "next hit beginning exactly at 60 is still boosted");
                Near(8, W(landed), "following hit starts at 50");

                Reset(Heart, Buff);
                var launched = Fire();
                Prime(5);
                Near(9, Power, "five 79 stacks before old projectile lands");
                Near(10, Impact(launched, Foe(60)), "in-flight W retains base 8; target check at impact");
                var healthy = Foe(60);
                launched = Fire();
                healthy.Stats.SetCurrentHealth(59);
                Near(9, Impact(launched, healthy), "enemy fell below threshold during flight");
                launched = Fire();
                healthy.Stats.SetCurrentHealth(60);
                Near(11.25, Impact(launched, healthy), "healed to equality during flight receives 25 percent");
                Near(49, healthy.Stats.CurrentHealth, "fractional high hit settles integer HP");
                Near(9, W(healthy), "stacked next hit is base nine");
                Near(40, healthy.Stats.CurrentHealth, "stacked follow-up HP");
                launched = Fire();
                Check(inv.RemoveItem(Heart), "remove 81 in flight");
                Near(9, Impact(launched, Foe(60)), "impact reads current 81 ownership");
                launched = Fire();
                Acquire(Heart);
                Near(11.25, Impact(launched, Foe(60)), "81 acquired in flight applies once");
                var immune = Foe(60);
                var immuneGate = new Gate { Block = DamageBlockReason.Immune };
                using (immune.BindDamageGate(immuneGate)) Hit(Fire(), immune);
                Near(11.25, immuneGate.Hits.Single().damage, "qualified hit reaches immunity gate");
                Near(60, immune.Stats.CurrentHealth, "immune HP preserved");

                Reset(Heart, "double_core");
                var wave = Foe(60);
                Call(attack, "RangedAttack");
                var volley = UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
                Check(volley.Length == 2, "native two-shot volley");
                float first = Impact(volley[0], wave), second = Impact(volley[1], wave);
                Near(second * 1.25f, first, "same volley reevaluates threshold independently");

                foreach (var order in Orders(new[] { Heart, Buff, Muscle, Contract }))
                {
                    Reset(order);
                    Near(9, Power, "permanent muscle included");
                    Near(11.25, W(Foe(60)), "unstacked high target " + string.Join("/", order));
                    Prime(5);
                    Near(10, Power, "permanent and temporary attack add up before 81");
                    var e = Foe(61);
                    Near(12.5, W(e), "79 and permanent attack then one 1.25 factor");
                    Near(49, e.Stats.CurrentHealth, "crossing stacked hit commits twelve");
                    Near(10, W(e), "same target now ineligible");
                    Check(BuffSave().macrophageStacks == 5 &&
                              inv.CaptureSavedItems().Single(x => x.itemId == Contract).bloodContractKillProgress == 5,
                          "81 damage alone creates no kills");
                    var expire = Until(Now + 5.15);
                    while (expire.MoveNext())
                        yield return expire.Current;
                    Near(9, Power, "79 expires but 81 remains");
                    Near(11.25, W(Foe(60)), "expired stack never contributes to future W");
                    report.combatOrders++;
                }

                foreach (bool ownHeart in new[] { false, true })
                {
                    Reset("electric_neural_network", "infection_transference");
                    if (ownHeart)
                        Acquire(Heart);
                    var donor = Foe(1);
                    var target = Foe(95, 100, Vector3.right * 2);
                    var log = new Gate();
                    using (target.BindDamageGate(log))
                    {
                        W(donor);
                        var end = Until(Now + 3.15);
                        while (end.MoveNext())
                            yield return end.Current;
                        Check(log.Hits.Count(h => h.source.EffectId.Contains("electric_neural_network") &&
                                                  h.damage == 1) == 1,
                              "77 keeps fixed one damage on high-health target");
                        Check(log.Hits.Count(h => h.source.EffectId.Contains("infection_transference") &&
                                                  h.damage == .5f) == 3,
                              "78 retains three fixed half-damage ticks above threshold");
                    }
                }

                var jobs = SkillCases(owner);
                while (jobs.MoveNext())
                    yield return jobs.Current;
                Reset();
                owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, natural);
                foreach (var order in Orders(ColdOrder))
                {
                    Reset(order);
                    float passive = Power;
                    var setup = PartialSlot();
                    while (setup.MoveNext())
                        yield return setup.Current;
                    var wounded = Foe(60);
                    Near(Power * 1.25f, W(wounded), "cross threshold immediately before saving");
                    Check(wounded.Stats.CurrentHealth < 60, "saved while an existing target is below threshold");
                    Save();
                    for (int repeat = 0; repeat < 2; repeat++)
                    {
                        Load();
                        Check(inv.AcquiredItems.Select(i => i.ItemId).SequenceEqual(order), "saved order restored");
                        Near(passive + .6, Power, "no duplicated attack bonus");
                        Near(3.5, BuffSave().macrophageSecondsRemaining, "79 partial timer restored");
                        Near(Power, W(wounded), "old wounded target stays unqualified on in-place restore");
                        var target = Foe(60);
                        Near(Power * 1.25f, W(target), "restored 81 equality hit");
                        Near(Power, W(target), "next restored hit uses new HP");
                    }
                    var expired = Until(Now + 3.65);
                    while (expired.MoveNext())
                        yield return expired.Current;
                    Near(passive, Power, "saved stacks expire independently");
                    Near(passive * 1.25f, W(Foe(60)), "permanent heart remains after expiry");
                    report.restoredOrders.Add(string.Join(" / ", order));
                    report.slotOrders++;
                }
                Reset(ColdOrder);
                var cold = PartialSlot();
                while (cold.MoveNext())
                    yield return cold.Current;
                report.savedPower = Power;
                report.savedStacks = BuffSave().macrophageStacks;
                report.savedSeconds = BuffSave().macrophageSecondsRemaining;
                Save();
            }
            finally
            {
                Time.captureDeltaTime = oldStep;
            }
        }
        private static IEnumerator PartialSlot()
        {
            Prime(3);
            var wait = Until(Now + 1.5);
            while (wait.MoveNext())
                yield return wait.Current;
            Check(BuffSave().macrophageStacks == 3, "real partial buff at save");
            Near(3.5, BuffSave().macrophageSecondsRemaining, "known save remainder");
        }
        private static IEnumerator Cold(PlayerController owner)
        {
            Begin(owner);
            Time.captureDeltaTime = .03125f;
            Check(inv.AcquiredItems.Select(i => i.ItemId).SequenceEqual(ColdOrder),
                  "Continue restored 81 and other items in order");
            report.resumedPower = Power;
            report.resumedStacks = BuffSave().macrophageStacks;
            report.resumedSeconds = BuffSave().macrophageSecondsRemaining;
            if (Environment.GetCommandLineArgs().Contains("-legacyHeart"))
            {
                Check(report.resumedStacks == 0 && report.resumedSeconds == 0,
                      "old item-only slot restores no 79 stacks");
                var legacyTarget = Foe(60);
                report.coldHigh = W(legacyTarget);
                report.coldLow = W(legacyTarget);
                Near(Power * 1.25f, report.coldHigh, "81 works on first hit of old-format continue");
                Near(Power, report.coldLow, "old-format next hit uses current HP");
                yield break;
            }
            Check(report.resumedStacks == 3 && report.resumedSeconds > 3 && report.resumedSeconds <= 3.501,
                  "three active 79 stacks in fresh process");
            var target = Foe(60);
            report.coldHigh = W(target);
            report.coldLow = W(target);
            Near(Power * 1.25f, report.coldHigh, "cold hitting equality");
            Near(Power, report.coldLow, "cold hit after crossing");
            var wait = Until(Now + report.resumedSeconds + .07);
            while (wait.MoveNext())
                yield return wait.Current;
            Near(report.resumedPower - .6f, Power, "restored 79 expires");
            Near(Power * 1.25f, W(Foe(60)), "81 still owned after 79 expiry");
        }
    }
}
