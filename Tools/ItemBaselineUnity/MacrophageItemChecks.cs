using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class MacrophageItemChecks
    {
        private const string Buff = "macrophage", Chain = "electric_neural_network",
                             Infection = "infection_transference";
        private const string Contract = "blood_contract", Muscle = "dense_muscle";
        private static readonly string[] ColdOrder = { Chain, Buff, Infection };
        [Serializable]
        private sealed class Report : HubItemReport
        {
            public int combatOrders, slotOrders, savedStacks, resumedStacks;
            public double savedBuff, savedChain, savedInfection, resumedBuff, resumedChain, resumedInfection;
            public float passiveBase, resumedAttack, expiredAttack, powerAfterElectric, powerAfterInfection;
            public double leftBeforeElectric, leftAfterElectric;
            public List<string> restoredOrders = new List<string>();
        }
        private static Report report;
        private static double Now => Time.timeAsDouble;
        private static float Power => player.Stats.AttackPower;
        private static SavedItemStateData Saved(string id) => inv.CaptureSavedItems().Single(x => x.itemId == id);
        private static double Left => Saved(Buff).macrophageSecondsRemaining;
        private static int Count => Saved(Buff).macrophageStacks;
        private static int Credits => Saved(Contract).bloodContractKillProgress;
        private static EnemyController Mob(float x, float hp = 20)
        {
            var e = Enemy(Origin + Vector3.right * x);
            e.Stats.SetBaseStat(CharacterStatType.MaxHealth, hp, true);
            return e;
        }
        private static void Kill(EnemyController e) => e.TakeDamage(e.Stats.CurrentHealth + 1,
                                                                    player.GetHealthEffectSource("basic/melee"));
        private static IEnumerator Until(double end)
        {
            while (Now < end - .000001)
                yield return null;
        }
        private static void Near(double expected, double actual,
                                 string label) => Check(Math.Abs(expected - actual) < .002,
                                                        label + " expected=" + expected + " actual=" + actual);
        private static void Save() => Check(SaveService.TrySaveActiveRun(out var reason),
                                            "write actual Normal slot " + reason);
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
            HubItemPlayMode.Run("macroItem", report, Cases);
        }
        public static void Continue()
        {
            report = new Report();
            var args = Environment.GetCommandLineArgs();
            HubItemPlayMode.Run("macroContinue", report, Cold,
                                continueFrom: args[Array.IndexOf(args, "-macroSave") + 1]);
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            Reset();
            float naturalBase = Power, oldStep = Time.captureDeltaTime;
            Time.captureDeltaTime = .0625f;
            try
            {
                owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 10);
                foreach (var order in Orders(new[] { Buff, Chain, Infection, Contract }))
                {
                    Reset(order);
                    Kill(Mob(-30, 1)); // No proc target. One older stack makes a spurious timer refresh observable.
                    var wait = Until(Now + 2);
                    while (wait.MoveNext())
                        yield return wait.Current;
                    var first = Mob(0, 1);
                    var chainVictim = Mob(1, 1);
                    var infectedVictim = Mob(2, 2);
                    Mob(3);
                    Mob(4);
                    var original = EnemyDefeatBindings.PlayerKillReaction;
                    bool sawChain = false;
                    EnemyDefeatBindings.PlayerKillReaction = (e, allowsHost) =>
                    {
                        if (e != chainVictim)
                        {
                            original(e, allowsHost);
                            return;
                        }
                        report.leftBeforeElectric = Left;
                        int before = Count;
                        float power = Power;
                        original(e, allowsHost);
                        report.leftAfterElectric = Left;
                        Check(before == 1 && Count == 1 && Math.Abs(report.leftBeforeElectric - 3) < .002,
                              "electric last hit arrives during an older stack");
                        Near(report.leftBeforeElectric, Left, "electric last hit never refreshes timer");
                        Near(power, Power, "electric last hit never adds attack");
                        sawChain = true;
                    };
                    try
                    {
                        Kill(first);
                    }
                    finally
                    {
                        EnemyDefeatBindings.PlayerKillReaction = original;
                    }
                    Check(sawChain && chainVictim.IsDead && Count == 2 && Credits == 3,
                          "only primary kill earns next stack " + string.Join("/", order));
                    Near(10.4, Power, "two stacks after initial kill and electric follow-up");
                    report.powerAfterElectric = Power;
                    Near(5, Left, "primary kill refreshes all five seconds");
                    double delayedAt = double.NaN;
                    infectedVictim.Defeated +=
                        _ => delayedAt = Now;
                    double deadline = Now + 2.25;
                    while (!infectedVictim.IsDead && Now < deadline)
                        yield return null;
                    Check(infectedVictim.IsDead && Credits == 4 && Count == 3,
                          "delayed infection last hit adds exactly one stack");
                    Near(10.6, Power, "attack after delayed infection kill");
                    Near(5, Left + (Now - delayedAt), "delayed infection resets all five seconds at the kill");
                    report.powerAfterInfection = Power;
                    report.combatOrders++;
                }

                Reset(Chain, Infection, Buff, Contract);
                Mob(-24.5f);
                Kill(Mob(-30, 1));
                double started = Now;
                var waitForKill = Until(started + 4);
                while (waitForKill.MoveNext())
                    yield return waitForKill.Current;
                var weak = Mob(2, 1);
                var further = Mob(7, 1);
                Kill(Mob(0, 1));
                Check(Count == 2 && weak.StatusEffects.IsPoisoned && !further.IsDead,
                      "only infection ready on second primary");
                double stop = Now + 2.25;
                while (!weak.IsDead && Now < stop)
                    yield return null;
                Check(weak.IsDead && further.IsDead && Count == 3 && Credits == 4,
                      "78 kill plus its nested 77 kill add only one stack");
                Near(10.6, Power, "delayed compound kill contributes one attack increment");

                Reset(Buff);
                for (int i = 1; i <= 5; i++)
                {
                    Kill(Mob(0, 1));
                    Check(Count == i, "stack " + i);
                    Near(10 + .2 * i, Power, "attack at each stack");
                }
                double capped = Now;
                var nearEnd = Until(capped + 4);
                while (nearEnd.MoveNext())
                    yield return nearEnd.Current;
                Near(1, Left, "last second at five stacks");
                Kill(Mob(0, 1));
                Check(Count == 5, "sixth qualifying kill is capped");
                Near(11, Power, "no sixth modifier");
                Near(5, Left, "cap refreshes five seconds");
                float oldScale = Time.timeScale;
                try
                {
                    Time.timeScale = 0;
                    for (int i = 0; i < 5; i++)
                        yield return null;
                    Near(5, Left, "pause freezes full stack timer");
                }
                finally
                {
                    Time.timeScale = oldScale;
                }
                var beforeExpiry = Until(Now + 4.875);
                while (beforeExpiry.MoveNext())
                    yield return beforeExpiry.Current;
                Check(Count == 5 && Power == 11, "all five survive until common expiry");
                var expire = Until(Now + .25);
                while (expire.MoveNext())
                    yield return expire.Current;
                Check(Count == 0 && Power == 10, "all five expire together");
                Kill(Mob(0, 1));
                Kill(Mob(0, 1));
                Set(Get<object>(Get<object>(effects, "killState"), "Macrophage"), "expires", Now);
                Kill(Mob(0, 1));
                Check(Count == 1, "kill exactly at expired deadline starts anew before Update");
                Near(10.2, Power, "boundary cannot resurrect expired stacks");
                Acquire(Muscle);
                Near(11.2, Power, "permanent attack item adds to active buff");
                Check(inv.RemoveItem(Buff), "remove active macrophage");
                Near(11, Power, "only temporary bonus retired");
                Acquire(Buff);
                Check(Count == 0 && Left == 0, "fresh purchase has no stale stacks");

                Reset();
                owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, naturalBase);
                foreach (var order in Orders(ColdOrder))
                {
                    Reset(order);
                    Acquire(Muscle);
                    float passive = Power;
                    var slot = PrepareSlot();
                    while (slot.MoveNext())
                        yield return slot.Current;
                    Save();
                    for (int repeat = 0; repeat < 2; repeat++)
                    {
                        Load();
                        Check(inv.AcquiredItems.Select(i => i.ItemId).SequenceEqual(order.Concat(new[] { Muscle })),
                              "actual restore preserves order");
                        Check(Count == 5, "five stacks restored");
                        Near(passive + 1, Power, "one temporary modifier after repeated load");
                        Near(3.75, Left, "restore partial macrophage deadline");
                        Near(2.25, Saved(Chain).electricChainCooldownRemaining, "separate electric deadline");
                        Near(3.25, Saved(Infection).infectionTransferCooldownRemaining, "separate infection deadline");
                    }
                    var end = Until(Now + 3.875);
                    while (end.MoveNext())
                        yield return end.Current;
                    Check(Count == 0, "restored stacks expire");
                    Near(passive, Power, "permanent modifier survives expiry");
                    report.restoredOrders.Add(string.Join(" / ", order));
                    report.slotOrders++;
                }
                Reset(Buff);
                inv.RestoreSavedItems(new[] { new SavedItemStateData { itemId = Buff, macrophageStacks = 20,
                                                                       macrophageSecondsRemaining = 90 } });
                Check(Count == 5, "oversized saved stacks capped");
                Near(5, Left, "oversized saved timer capped");
                inv.RestoreSavedItems(new[] { new SavedItemStateData { itemId = Buff, macrophageStacks = 4,
                                                                       macrophageSecondsRemaining = 0 } });
                Check(Count == 0 && Left == 0, "expired save restores no bonus");
                inv.RestoreSavedItems(new[] { new SavedItemStateData { itemId = Buff, macrophageStacks = 4,
                                                                       macrophageSecondsRemaining = double.NaN } });
                Check(Count == 0 && Left == 0, "invalid timer restores no bonus");
                Reset(ColdOrder);
                Acquire(Muscle);
                report.passiveBase = Power;
                var cold = PrepareSlot();
                while (cold.MoveNext())
                    yield return cold.Current;
                report.savedStacks = Count;
                report.savedBuff = Left;
                report.savedChain = Saved(Chain).electricChainCooldownRemaining;
                report.savedInfection = Saved(Infection).infectionTransferCooldownRemaining;
                Save();
            }
            finally
            {
                Time.captureDeltaTime = oldStep;
            }
        }

        private static IEnumerator PrepareSlot()
        {
            double t = Now;
            Kill(Mob(-60, 1));
            Kill(Mob(-30, 1));
            var wait = Until(t + .5);
            while (wait.MoveNext())
                yield return wait.Current;
            Mob(5.5f);
            Kill(Mob(0, 1)); // Only 77 finds a target.
            wait = Until(t + 1.5);
            while (wait.MoveNext())
                yield return wait.Current;
            Mob(23);
            Kill(Mob(20, 1)); // 78 finds a target, 77 still cooling.
            wait = Until(t + 2);
            while (wait.MoveNext())
                yield return wait.Current;
            Kill(Mob(55, 1));
            wait = Until(t + 3.25);
            while (wait.MoveNext())
                yield return wait.Current;
            Check(Count == 5, "stored fixture reaches cap from five real primary kills");
            Near(3.75, Left, "partly elapsed five-stack timer");
        }

        private static IEnumerator Cold(PlayerController owner)
        {
            Begin(owner);
            Time.captureDeltaTime = .03125f;
            Check(inv.AcquiredItems.Select(i => i.ItemId).SequenceEqual(ColdOrder.Concat(new[] { Muscle })),
                  "fresh process restores inventory in order");
            report.resumedStacks = Count;
            report.resumedBuff = Left;
            report.resumedChain = Saved(Chain).electricChainCooldownRemaining;
            report.resumedInfection = Saved(Infection).infectionTransferCooldownRemaining;
            report.resumedAttack = Power;
            if (Environment.GetCommandLineArgs().Contains("-legacyMacro"))
            {
                Check(Count == 0 && Left == 0 && report.resumedChain > 0 && report.resumedInfection > 0,
                      "legacy starts unstacked with 77 and 78 waits intact");
                float passive = Power;
                Kill(Mob(0, 1));
                Check(Count == 1, "legacy first eligible kill grants one stack");
                Near(passive + .2, Power, "legacy attack increment");
            }
            else
            {
                Check(Count == 5 && Left > 0 && Left <= 3.75,
                      "fresh process recovered five stacks and only remaining time");
                Near(1.5, Left - report.resumedChain, "offset from electric deadline");
                Near(.5, Left - report.resumedInfection, "offset from infection deadline");
                var wait = Until(Now + Left + .065);
                while (wait.MoveNext())
                    yield return wait.Current;
                report.expiredAttack = Power;
                Check(Count == 0, "fresh process reaches saved deadline");
                Near(1, report.resumedAttack - Power, "exact restored 5-stack bonus removed");
                Kill(Mob(0, 1));
                Check(Count == 1, "post-expiry kill starts with one");
            }
        }
    }
}
