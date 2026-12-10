using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEngine;
using UnityEngine.LowLevel;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class GluttonousOrganItemChecks
    {
        private const string Speed = "gluttonous_organ", Attack = "macrophage", Chain = "electric_neural_network";
        private const string Infection = "infection_transference", Contract = "blood_contract", Fiber = "active_fiber";
        private static readonly string[] ColdOrder = { Infection, Speed, Chain, Attack };
        [Serializable]
        private sealed class Report : HubItemReport
        {
            public int combatOrders, slotOrders, boundarySpeed, boundaryAttack, savedSpeed, savedAttack, coldSpeed,
                coldAttack;
            public double boundaryLateness, savedSpeedLeft, savedAttackLeft, savedChainLeft, savedInfectionLeft;
            public double coldSpeedLeft, coldAttackLeft, coldChainLeft, coldInfectionLeft;
            public double electricAttackLeftBefore, electricAttackLeftAfter, electricSpeedLeftBefore,
                electricSpeedLeftAfter;
            public float baseMove, coldMove, coldPower, expiredMove, expiredPower;
            public List<string> restoredOrders = new List<string>();
        }
        private static Report report;
        private static double Now => Time.timeAsDouble;
        private static float Move => player.MoveSpeed;
        private static float Power => player.Stats.AttackPower;
        private static SavedItemStateData Saved(string id) => inv.CaptureSavedItems().Single(x => x.itemId == id);
        private static int S => Saved(Speed).gluttonousOrganStacks;
        private static int A => Saved(Attack).macrophageStacks;
        private static double ST => Saved(Speed).gluttonousOrganSecondsRemaining;
        private static double AT => Saved(Attack).macrophageSecondsRemaining;
        private static int Credits => Saved(Contract).bloodContractKillProgress;
        private static void Near(double a, double b, string label) => Check(Math.Abs(a - b) < .002,
                                                                            label + " expected=" + a + " actual=" + b);
        private static EnemyController Mob(float x, float hp = 20)
        {
            var e = Enemy(Origin + Vector3.right * x);
            e.Stats.SetBaseStat(CharacterStatType.MaxHealth, hp, true);
            return e;
        }
        private static void Kill(EnemyController e) => e.TakeDamage(e.Stats.CurrentHealth + 1,
                                                                    player.GetHealthEffectSource("basic/melee"));
        private static IEnumerator Until(double time)
        {
            while (Now < time - .000001)
                yield return null;
        }
        private static void Save() => Check(SaveService.TrySaveActiveRun(out var why), "write Normal slot " + why);
        private static void Load()
        {
            SaveService.UseStorageRootForTests(report.saveRoot);
            Check(SaveService.TryContinue(GameDifficulty.Normal, out var why) &&
                      SaveService.TryRestorePendingSession(out _, out why),
                  "read actual slot " + why);
        }

        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("glutItem", report, Cases);
        }
        public static void Continue()
        {
            report = new Report();
            var args = Environment.GetCommandLineArgs();
            HubItemPlayMode.Run("glutContinue", report, Cold, continueFrom: args[Array.IndexOf(args, "-glutSave") + 1]);
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            Reset();
            float naturalPower = Power;
            report.baseMove = Move;
            float previousStep = Time.captureDeltaTime;
            Time.captureDeltaTime = .125f;
            try
            {
                owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 10);
                foreach (var order in Orders(new[] { Speed, Attack, Chain, Infection, Contract }))
                {
                    Reset(order);
                    Kill(Mob(-30, 1));
                    double start = Now;
                    var wait = Until(start + 2);
                    while (wait.MoveNext())
                        yield return wait.Current;
                    var first = Mob(0, 1);
                    var secondary = Mob(1, 1);
                    var delayed = Mob(2, 2);
                    Mob(3);
                    Mob(4);
                    var prior = EnemyDefeatBindings.PlayerKillReaction;
                    bool observed = false;
                    double dotAt = double.NaN;
                    delayed.Defeated +=
                        _ => dotAt = Now;
                    EnemyDefeatBindings.PlayerKillReaction = (e, host) =>
                    {
                        if (e != secondary)
                        {
                            prior(e, host);
                            return;
                        }
                        report.electricSpeedLeftBefore = ST;
                        report.electricAttackLeftBefore = AT;
                        float speed = Move, power = Power;
                        Check(S == 1 && A == 1, "pre-existing attack and movement stack at 77 last hit");
                        Near(1, ST, "80 had one second left before nested electricity");
                        Near(3, AT, "79 had three seconds left");
                        prior(e, host);
                        report.electricSpeedLeftAfter = ST;
                        report.electricAttackLeftAfter = AT;
                        Check(S == 1 && A == 1, "77 last hit does not add either stack");
                        Near(report.electricSpeedLeftBefore, ST, "77 leaves movement timer untouched");
                        Near(report.electricAttackLeftBefore, AT, "77 leaves attack timer untouched");
                        Near(speed, Move, "77 leaves actual move speed untouched");
                        Near(power, Power, "77 leaves actual attack untouched");
                        observed = true;
                    };
                    try
                    {
                        Kill(first);
                    }
                    finally
                    {
                        EnemyDefeatBindings.PlayerKillReaction = prior;
                    }
                    Check(observed && secondary.IsDead && S == 2 && A == 2 && Credits == 3,
                          "only primary kill increments both buffs " + string.Join("/", order));
                    Near(report.baseMove + 1, Move, "two movement stacks");
                    Near(10.4, Power, "two attack stacks");
                    Near(3, ST, "movement refreshed");
                    Near(5, AT, "attack refreshed");
                    double stop = Now + 2.5;
                    while (!delayed.IsDead && Now < stop)
                        yield return null;
                    Check(delayed.IsDead && S == 3 && A == 3 && Credits == 4,
                          "78 last hit grants exactly one stack to each");
                    Near(3, ST + Now - dotAt, "78 renews movement for three seconds");
                    Near(5, AT + Now - dotAt, "78 renews attack for five");
                    Near(report.baseMove + 1.5, Move, "movement after 78");
                    Near(10.6, Power, "attack after 78");
                    report.combatOrders++;
                }

                Reset(Chain, Infection, Speed, Attack, Contract);
                Mob(-24.5f);
                Kill(Mob(-30, 1));
                var prime = Until(Now + 4);
                while (prime.MoveNext())
                    yield return prime.Current;
                Check(S == 0 && A == 1, "different durations before primary kill");
                var weak = Mob(2, 1);
                var witness = Mob(7, 1);
                Kill(Mob(0, 1));
                Check(S == 1 && A == 2 && weak.StatusEffects.IsPoisoned, "early 80 expiry leaves fewer stacks");
                double limit = Now + 2.4;
                while (!weak.IsDead && Now < limit)
                    yield return null;
                Check(weak.IsDead && witness.IsDead && S == 2 && A == 3 && Credits == 4,
                      "78 kill triggering another 77 kill raises each stack once");
                Near(report.baseMove + 1, Move, "movement after compound kill");
                Near(10.6, Power, "attack after compound kill");

                Reset(Speed, Attack);
                var boundary = BoundaryCase();
                while (boundary.MoveNext())
                    yield return boundary.Current;
                for (int i = 0; i < 6; i++)
                    Kill(Mob(0, 1));
                Check(S == 4 && A == 5, "separate caps");
                Near(report.baseMove + 2, Move, "movement at cap");
                Near(11, Power, "attack at cap");
                var nearCap = Until(Now + 2);
                while (nearCap.MoveNext())
                    yield return nearCap.Current;
                Near(1, ST, "movement cap running down");
                Near(3, AT, "attack cap running down");
                Kill(Mob(0, 1));
                Check(S == 4 && A == 5, "no extra stack at caps");
                Near(3, ST, "refresh speed at cap");
                Near(5, AT, "refresh attack at cap");
                float oldScale = Time.timeScale;
                try
                {
                    Time.timeScale = 0;
                    for (int i = 0; i < 5; i++)
                        yield return null;
                    Near(3, ST, "speed pause");
                    Near(5, AT, "attack pause");
                }
                finally
                {
                    Time.timeScale = oldScale;
                }
                Check(inv.RemoveItem(Speed), "remove active movement item");
                Near(report.baseMove, Move, "only speed boost retired");
                Check(A == 5, "attack stays active after speed removal");
                Acquire(Speed);
                Check(S == 0 && ST == 0, "reacquisition has no speed stacks");

                foreach (var order in Orders(new[] { Speed, Fiber, "exoskeleton" }))
                {
                    Reset(order);
                    float before = Move;
                    Kill(Mob(0, 1));
                    Near(before + .3, Move,
                         "40 percent exoskeleton slowdown applies to 0.5 flat speed " + string.Join("/", order));
                    Check(inv.RemoveItem(Speed), "remove speed beside exoskeleton");
                    Near(before, Move, "removal restores existing speed exactly");
                }

                Reset();
                owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, naturalPower);
                foreach (var order in Orders(ColdOrder))
                {
                    Reset(order);
                    Acquire(Fiber);
                    float baseSpeed = Move, baseAttack = Power;
                    var setup = PrepareSlot();
                    while (setup.MoveNext())
                        yield return setup.Current;
                    Save();
                    for (int i = 0; i < 2; i++)
                    {
                        Load();
                        Check(inv.AcquiredItems.Select(x => x.ItemId).SequenceEqual(order.Concat(new[] { Fiber })),
                              "disk restores acquisition order");
                        Check(A == 5 && S == 3, "disk restores distinct attack and speed counts");
                        Near(4.25, AT, "disk attack timer");
                        Near(2.25, ST, "disk speed timer");
                        Near(2.75, Saved(Chain).electricChainCooldownRemaining, "disk electric timer");
                        Near(3.75, Saved(Infection).infectionTransferCooldownRemaining, "disk infection timer");
                        Near(baseSpeed + 1.5, Move, "three speed stacks applied exactly once");
                        Near(baseAttack + 1, Power, "five attack stacks applied exactly once");
                    }
                    double loaded = Now;
                    var wait = Until(loaded + 2.4);
                    while (wait.MoveNext())
                        yield return wait.Current;
                    Check(S == 0 && A == 5, "speed expires first after restore");
                    Near(baseSpeed, Move, "permanent move bonus survives");
                    Near(baseAttack + 1, Power, "attack remains");
                    wait = Until(loaded + 4.4);
                    while (wait.MoveNext())
                        yield return wait.Current;
                    Check(S == 0 && A == 0, "attack later expires");
                    Near(baseAttack, Power, "restored base attack");
                    report.restoredOrders.Add(string.Join(" / ", order));
                    report.slotOrders++;
                }
                Reset(Speed, Attack);
                inv.RestoreSavedItems(new[] { new SavedItemStateData { itemId = Speed, gluttonousOrganStacks = 19,
                                                                       gluttonousOrganSecondsRemaining = 55 },
                                              new SavedItemStateData { itemId = Attack, macrophageStacks = 3,
                                                                       macrophageSecondsRemaining = 1 } });
                Check(S == 4 && A == 3, "invalid speed count capped independently");
                Near(3, ST, "saved speed timer capped");
                foreach (double invalid in new[] { 0d, -1d, double.NaN, double.PositiveInfinity })
                {
                    inv.RestoreSavedItems(
                        new[] { new SavedItemStateData { itemId = Speed, gluttonousOrganStacks = 3,
                                                         gluttonousOrganSecondsRemaining = invalid } });
                    Check(S == 0 && ST == 0, "expired or nonfinite speed duration clears buff");
                }
                Reset(ColdOrder);
                Acquire(Fiber);
                var cold = PrepareSlot();
                while (cold.MoveNext())
                    yield return cold.Current;
                report.savedSpeed = S;
                report.savedAttack = A;
                report.savedSpeedLeft = ST;
                report.savedAttackLeft = AT;
                report.savedChainLeft = Saved(Chain).electricChainCooldownRemaining;
                report.savedInfectionLeft = Saved(Infection).infectionTransferCooldownRemaining;
                Save();
            }
            finally
            {
                Time.captureDeltaTime = previousStep;
            }
        }

        private static IEnumerator BoundaryCase()
        {
            Kill(Mob(0));
            Kill(Mob(0));
            var victim = Mob(0);
            double due = Now + ST;
            // Insert before ordinary Update for this comparison, then restore the original player loop.
            var original = PlayerLoop.GetCurrentPlayerLoop();
            var testLoop = original;
            testLoop.subSystemList = (PlayerLoopSystem[])original.subSystemList.Clone();
            int i = Array.FindIndex(testLoop.subSystemList, x => x.type == typeof(UnityEngine.PlayerLoop.Update));
            var update = testLoop.subSystemList[i];
            bool settled = false;
            var probe = new PlayerLoopSystem { type = typeof(GluttonousOrganItemChecks), updateDelegate = () =>
                                                                                         {
                                                                                             if (settled || Now < due)
                                                                                                 return;
                                                                                             settled = true;
                                                                                             report.boundaryLateness =
                                                                                                 Now - due;
                                                                                             Kill(victim);
                                                                                             report.boundarySpeed = S;
                                                                                             report.boundaryAttack = A;
                                                                                         } };
            update.subSystemList = new[] { probe }.Concat(update.subSystemList).ToArray();
            testLoop.subSystemList[i] = update;
            PlayerLoop.SetPlayerLoop(testLoop);
            try
            {
                while (!settled && Now < due + .3)
                    yield return null;
                Check(settled && victim.IsDead && report.boundaryLateness < Time.captureDeltaTime + .001,
                      "actual kill before item Update on due frame");
                Check(S == 1 && A == 3, "expired speed starts at one; live attack rises to three");
                Near(report.baseMove + .5, Move, "no resurrection of old speed stacks");
            }
            finally
            {
                PlayerLoop.SetPlayerLoop(original);
            }
        }

        private static IEnumerator PrepareSlot()
        {
            double t = Now;
            Kill(Mob(-60, 1));
            Kill(Mob(-30, 1));
            var wait = Until(t + 3.25);
            while (wait.MoveNext())
                yield return wait.Current;
            Mob(5.5f);
            Kill(Mob(0, 1)); // Only electricity in range, speed starts over.
            wait = Until(t + 4.25);
            while (wait.MoveNext())
                yield return wait.Current;
            Mob(23);
            Kill(Mob(20, 1)); // Only infection ready.
            wait = Until(t + 4.75);
            while (wait.MoveNext())
                yield return wait.Current;
            Kill(Mob(55, 1));
            wait = Until(t + 5.5);
            while (wait.MoveNext())
                yield return wait.Current;
            Check(A == 5 && S == 3, "five attack and three speed stacks before save");
            Near(4.25, AT, "partial attack timer");
            Near(2.25, ST, "partial speed timer");
        }

        private static IEnumerator Cold(PlayerController owner)
        {
            Begin(owner);
            Time.captureDeltaTime = .03125f;
            Check(inv.AcquiredItems.Select(x => x.ItemId).SequenceEqual(ColdOrder.Concat(new[] { Fiber })),
                  "fresh process, exact inventory order");
            report.coldAttack = A;
            report.coldSpeed = S;
            report.coldAttackLeft = AT;
            report.coldSpeedLeft = ST;
            report.coldChainLeft = Saved(Chain).electricChainCooldownRemaining;
            report.coldInfectionLeft = Saved(Infection).infectionTransferCooldownRemaining;
            report.coldMove = Move;
            report.coldPower = Power;
            Near(1.5, AT - report.coldChainLeft, "old or new 77 offset");
            Near(.5, AT - report.coldInfectionLeft, "old or new 78 offset");
            if (Environment.GetCommandLineArgs().Contains("-legacyGlut"))
            {
                Check(S == 0 && ST == 0 && A == 5, "legacy restores 79 and starts 80 unstacked");
                float baseSpeed = Move;
                Kill(Mob(0));
                Check(S == 1 && A == 5, "legacy first eligible kill works");
                Near(baseSpeed + .5, Move, "legacy actual speed");
            }
            else
            {
                Check(S == 3 && A == 5 && ST > 0 && ST <= 2.251, "cold counts and remaining time");
                Near(2, AT - ST, "independent duration gap in fresh process");
                double t = Now, st = ST, at = AT;
                var wait = Until(t + st + .07);
                while (wait.MoveNext())
                    yield return wait.Current;
                report.expiredMove = Move;
                Check(S == 0 && A == 5, "fresh process speed expires while attack active");
                Near(1.5, report.coldMove - Move, "exactly three restored speed contributions gone");
                Near(report.coldPower, Power, "attack survives speed expiry");
                wait = Until(t + at + .07);
                while (wait.MoveNext())
                    yield return wait.Current;
                report.expiredPower = Power;
                Check(A == 0, "fresh process attack expires separately");
                Near(1, report.coldPower - Power, "exactly five restored attack contributions gone");
            }
        }
    }
}
