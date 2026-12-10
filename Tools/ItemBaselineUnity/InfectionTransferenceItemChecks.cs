using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class InfectionTransferenceItemChecks
    {
        private const string Infection = "infection_transference", Chain = "electric_neural_network";
        private const string Contract = "blood_contract", Buff = "macrophage", Host = "infected_host";
        private static readonly string[] ColdOrder = { Chain, Infection, Contract };

        [Serializable]
        private sealed class Report : HubItemReport
        {
            public int combatOrders, slotOrders;
            public List<string> restoredOrders = new List<string>();
            public double savedChain, savedInfection, resumedChain, resumedInfection;
            public List<float> courseHealth = new List<float>();
        }
        private static Report report;
        private static double Now => Time.timeAsDouble;
        private static HealthEffectSource Source => effects.GetItemHealthEffectSource(Infection, "poison");
        private static SavedItemStateData Saved(string id) => inv.CaptureSavedItems().Single(i => i.itemId == id);
        private static double InfectionLeft => Saved(Infection).infectionTransferCooldownRemaining;
        private static double ChainLeft => Saved(Chain).electricChainCooldownRemaining;
        private static int Credits => Saved(Contract).bloodContractKillProgress;
        private static EnemyController Foe(float x, float hp = 20)
        {
            var e = Enemy(Origin + Vector3.right * x);
            e.Stats.SetBaseStat(CharacterStatType.MaxHealth, hp, true);
            return e;
        }
        private static void Kill(EnemyController e) => e.TakeDamage(e.Stats.CurrentHealth + 1f,
                                                                    player.GetHealthEffectSource("basic/melee"));
        private static IEnumerator Until(double end)
        {
            while (Now < end - .000001)
                yield return null;
        }
        private static void Near(double a, double b, string why) => Check(Math.Abs(a - b) < .002,
                                                                          why + " expected=" + a + " actual=" + b);
        private static void Save() => Check(SaveService.TrySaveActiveRun(out var message),
                                            "write real Normal slot " + message);
        private static void Load()
        {
            SaveService.UseStorageRootForTests(report.saveRoot);
            Check(SaveService.TryContinue(GameDifficulty.Normal, out var why) &&
                      SaveService.TryRestorePendingSession(out _, out why),
                  "read and apply Normal slot " + why);
        }

        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("infectionItem", report, Cases);
        }
        public static void Continue()
        {
            report = new Report();
            var args = Environment.GetCommandLineArgs();
            HubItemPlayMode.Run("infectionContinue", report, Cold,
                                continueFrom: args[Array.IndexOf(args, "-infectionSave") + 1]);
        }
        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            float priorStep = Time.captureDeltaTime, priorChance = Get<float>(effects, "infectedHostChance");
            Time.captureDeltaTime = .0625f;
            try
            {
                foreach (float power in new[] { 0f, 10f, 40f })
                {
                    Reset(Infection);
                    owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, power);
                    var target = Foe(4.5f);
                    var outside = Foe(4.52f);
                    double start = Now;
                    var ticks = new Gate();
                    using (target.BindDamageGate(ticks))
                    {
                        Kill(Foe(0));
                        Check(target.StatusEffects.IsPoisoned && !outside.StatusEffects.IsPoisoned &&
                                  ticks.Hits.Count == 0,
                              "inclusive 4.5m, no hit on application");
                        var wait = Until(start + 3.15);
                        while (wait.MoveNext())
                            yield return wait.Current;
                        Check(ticks.Hits.Count == 3 && ticks.Hits.All(h => h.source == Source && h.damage == .5f),
                              "three fixed ticks at power " + power);
                        for (int i = 0; i < 3; i++)
                            Check(Math.Abs(ticks.Hits[i].time - start - (i + 1)) <= .063, "actual one-second tick");
                        Near(19, target.Stats.CurrentHealth, "one whole HP after first course");
                        Near(.5, target.Stats.DamageRemainder(Source), "target retains half after natural expiry");
                        if (power == 10)
                            report.courseHealth.Add(target.Stats.CurrentHealth);
                        while (InfectionLeft > 0)
                            yield return null;
                        Kill(Foe(0));
                        start = Now;
                        wait = Until(start + 3.15);
                        while (wait.MoveNext())
                            yield return wait.Current;
                        Near(17, target.Stats.CurrentHealth, "two full infections cost exactly three HP");
                        Near(0, target.Stats.DamageRemainder(Source), "sixth tick settles last fraction");
                        Check(ticks.Hits.Count == 6, "exactly six ticks, no seventh tick");
                        if (power == 10)
                            report.courseHealth.Add(target.Stats.CurrentHealth);
                    }
                }
                Reset(Infection);
                var crowd = new[] { Foe(4.4f), Foe(2.9f), Foe(2.2f), Foe(.7f) };
                Kill(Foe(0));
                Check(!crowd[0].StatusEffects.IsPoisoned && crowd.Skip(1).All(e => e.StatusEffects.IsPoisoned),
                      "nearest three of four survivors independent of registration order");
                Reset(Infection);
                Kill(Foe(0));
                Near(0, InfectionLeft, "no targets does not spend cooldown");
                var other = player.GetHealthEffectSource("test/independent-skill-poison");
                var poisoned = Foe(2);
                poisoned.StatusEffects.ApplyPoison(6, 1, 2, other);
                Kill(Foe(0));
                var settle = Until(Now + 1.13);
                while (settle.MoveNext())
                    yield return settle.Current;
                Near(.5, poisoned.Stats.DamageRemainder(Source), "own pending fraction");
                Check(InfectionTransferenceFieldChecks.VisibleCysts(poisoned) == 2, "independent poison and two remaining cysts coexist");
                Near(2, poisoned.StatusEffects.GetPoisonTickDamage(other), "strong skill poison remains independent");
                var retired = Source;
                Check(inv.RemoveItem(Infection), "retire infection");
                Near(0, poisoned.Stats.DamageRemainder(retired), "removal retires fractional credit");
                Near(0, poisoned.StatusEffects.GetPoisonTickDamage(retired), "removal cancels pending ticks");
                Near(2, poisoned.StatusEffects.GetPoisonTickDamage(other), "other source survives removal");
                Check(InfectionTransferenceFieldChecks.VisibleCysts(poisoned) == 0, "removal immediately retires the cyst cluster");
                Acquire(Infection);
                Near(0, InfectionLeft, "fresh acquisition immediately ready");
                var untouched = Foe(3);
                Kill(Foe(0));
                double leftAtPause = InfectionLeft;
                float scale = Time.timeScale;
                try
                {
                    Time.timeScale = 0;
                    for (int i = 0; i < 4; i++)
                        yield return null;
                    Near(leftAtPause, InfectionLeft, "pause freezes cooldown");
                    Near(20, untouched.Stats.CurrentHealth, "pause freezes infection ticks");
                }
                finally
                {
                    Time.timeScale = scale;
                }

                foreach (var order in Orders(new[] { Chain, Infection, Contract, Buff }))
                {
                    Reset();
                    yield return null;
                    foreach (string id in order)
                        Acquire(id);
                    var electricVictim = Foe(.8f, 1);
                    var delayed = Foe(2, 2);
                    var second = Foe(3);
                    var third = Foe(4);
                    var outside = Foe(5.1f);
                    Kill(Foe(0));
                    Check(electricVictim.IsDead && delayed.Stats.CurrentHealth == 1 &&
                              second.Stats.CurrentHealth == 19 && third.Stats.CurrentHealth == 20,
                          "77 resolves before infection selection");
                    Check(
                        new[] { delayed, second, third }.All(e => e.StatusEffects.GetPoisonTickDamage(Source) == .5f) &&
                            !outside.StatusEffects.IsPoisoned,
                        "78 chooses nearest three survivors from primary death");
                    Check(Credits == 2 && Saved(Buff).macrophageStacks == 1,
                          "77 kill only adds contract credit");
                    double before = Now;
                    var wait = Until(before + 2.13);
                    while (wait.MoveNext())
                        yield return wait.Current;
                    Check(delayed.IsDead && Credits == 3 &&
                              Saved(Buff).macrophageStacks == 2,
                          "delayed 78 kill independently triggers ordinary kill buff " + string.Join("/", order));
                    Check(!outside.StatusEffects.IsPoisoned && outside.Stats.CurrentHealth == 20,
                          "cooling effects do not retrigger");
                    report.combatOrders++;
                }

                // Start only 77 at t=0: victim-to-neighbor distance is 5.5m. At t=4, only 78 is ready.
                Reset(Chain, Infection, Contract);
                Foe(-14.5f);
                Kill(Foe(-20));
                Near(5, ChainLeft, "only electric starts");
                Near(0, InfectionLeft, "no infection target");
                var later = Until(Now + 4);
                while (later.MoveNext())
                    yield return later.Current;
                var dotVictim = Foe(2, 1);
                var witness = Foe(7);
                Kill(Foe(0));
                Check(dotVictim.StatusEffects.IsPoisoned && ChainLeft > 0 && !witness.StatusEffects.IsPoisoned,
                      "infect while 77 is cooling");
                Acquire(Host);
                Set(effects, "infectedHostChance", 1f);
                var receiver = new Gate();
                using (witness.BindDamageGate(receiver))
                {
                    double deadline = Now + 2.25;
                    while (!dotVictim.IsDead && Now < deadline)
                        yield return null;
                    Check(dotVictim.IsDead && Credits == 3 && receiver.Hits.Count == 1 &&
                              receiver.Hits[0].source.EffectId.Contains(Chain),
                          "late 78 kill starts now-ready 77, one hit beyond original radius");
                    Check(UnityEngine.Object.FindObjectsByType<PlayerBioSummon>(FindObjectsSortMode.None)
                              .Any(s => s.Kind == PlayerBioSummon.SummonKind.InfectedHost),
                          "normal monster's delayed 78 kill qualifies for 74");
                    Check(InfectionLeft > 2 && ChainLeft > 4.8, "two cooldowns remain independent after late kill");
                }

                var resume = ResumedTick();
                while (resume.MoveNext())
                    yield return resume.Current;
                var nested = DueInsideAnotherKill();
                while (nested.MoveNext())
                    yield return nested.Current;
                foreach (var order in Orders(ColdOrder))
                {
                    Reset(order);
                    var setup = StaggeredSave(false);
                    while (setup.MoveNext())
                        yield return setup.Current;
                    Check(inv.AcquiredItems.Select(i => i.ItemId).SequenceEqual(order), "restored acquisition order");
                    var checks = CheckBothDeadlines();
                    while (checks.MoveNext())
                        yield return checks.Current;
                    report.restoredOrders.Add(string.Join(" / ", order));
                    report.slotOrders++;
                }
                Reset(ColdOrder);
                var cold = StaggeredSave(true);
                while (cold.MoveNext())
                    yield return cold.Current;
            }
            finally
            {
                Time.captureDeltaTime = priorStep;
                Set(effects, "infectedHostChance", priorChance);
            }
        }

        private static IEnumerator ResumedTick()
        {
            foreach (bool reload in new[] { false, true })
            {
                Reset(Infection, Chain, Contract);
                var victim = Foe(2, 2);
                Kill(Foe(0));
                var old = Source;
                var wait = Until(Now + 1.125);
                while (wait.MoveNext())
                    yield return wait.Current;
                Near(.5, victim.Stats.DamageRemainder(old), "pending 78 fraction before suspending the enemy");
                var snapshot = victim.CaptureSuspension();
                var context = victim.SpawnContext;
                victim.ReleaseForSuspension(snapshot);
                if (reload)
                {
                    Save();
                    Load();
                }
                while (InfectionLeft > 0 || ChainLeft > 0)
                    yield return null;
                var obj = new GameObject("Resumed infection recipient");
                obj.SetActive(false);
                fixtures.Add(obj);
                var resumed = obj.AddComponent<EnemyController>();
                resumed.PrepareSuspendedRestore(null, snapshot, context);
                Check(resumed.PublishSuspendedRestore(), "actual chunk restoration");
                var witness = Foe(5);
                if (reload)
                {
                    Check(!resumed.StatusEffects.IsPoisoned && resumed.Stats.DamageRemainder(old) == 0,
                          "slot restore clears old 78 even on suspended enemies");
                }
                else
                {
                    Check(resumed.StatusEffects.IsPoisoned && resumed.Stats.DamageRemainder(old) == .5f,
                          "same live enemy retains its course and fraction on chunk resume");
                    Check(InfectionTransferenceFieldChecks.VisibleCysts(resumed) == 2, "chunk resume shows the two remaining cysts without regrowth");
                    var due = Until(Now + 1.1);
                    while (due.MoveNext())
                        yield return due.Current;
                    Check(resumed.IsDead && Credits == 2 && witness.Stats.CurrentHealth == 19 &&
                              witness.StatusEffects.GetPoisonTickDamage(Source) == .5f,
                          "late resumed 78 kill starts both ready items from its own position");
                }
            }
        }

        private static IEnumerator DueInsideAnotherKill()
        {
            Reset(Infection);
            var victim = Foe(2, 1);
            Kill(Foe(0));
            double start = Now;
            var wait = Until(start + 1.125);
            while (wait.MoveNext())
                yield return wait.Current;
            Near(.5, victim.Stats.DamageRemainder(Source), "victim has one pending half");
            // Arrange the same-frame case in which reapplying a different poison settles a due 78 tick.
            victim.StatusEffects.StopAllCoroutines();
            wait = Until(start + 2.0625);
            while (wait.MoveNext())
                yield return wait.Current;
            Acquire(Chain);
            Acquire(Contract);
            Acquire(Buff);
            var link = Foe(62);
            var gate = new Gate { Callback =
                                      _ => victim.StatusEffects.ApplyPoison(
                                          1, 1, 1, player.GetHealthEffectSource("test/refresh")) };
            using (link.BindDamageGate(gate)) Kill(Foe(60));
            Check(victim.IsDead && Credits == 2 && Saved(Buff).macrophageStacks == 2,
                  "due 78 tick inside a 77 damage callback counts as an independent kill");
            Check(gate.Hits.Count == 1 && !link.StatusEffects.IsPoisoned,
                  "no recursive electricity or infection while cooling");
        }

        private static IEnumerator StaggeredSave(bool finishOnDisk)
        {
            Foe(5.5f);
            Kill(Foe(0));
            double first = Now;
            var wait = Until(first + 1);
            while (wait.MoveNext())
                yield return wait.Current;
            var live = Foe(42);
            Kill(Foe(40));
            wait = Until(first + 2.5);
            while (wait.MoveNext())
                yield return wait.Current;
            var old = Source;
            Check(live.StatusEffects.IsPoisoned && live.Stats.DamageRemainder(old) == .5f,
                  "save during live infection with half HP pending");
            Near(2.5, ChainLeft, "77 remaining at save");
            Near(3.5, InfectionLeft, "78 remaining at save");
            if (finishOnDisk)
            {
                report.savedChain = ChainLeft;
                report.savedInfection = InfectionLeft;
            }
            Save();
            if (finishOnDisk)
                yield break;
            Load();
            Near(2.5, ChainLeft, "warm restore 77");
            Near(3.5, InfectionLeft, "warm restore 78");
            Check(!live.StatusEffects.IsPoisoned && live.Stats.DamageRemainder(old) == 0,
                  "old enemy course and half HP cleared on load");
            Check(InfectionTransferenceFieldChecks.VisibleCysts(live) == 0, "slot restore clears old cyst artwork");
        }

        private static IEnumerator CheckBothDeadlines()
        {
            var target = Foe(82);
            double start = Now, electric = ChainLeft, infection = InfectionLeft;
            Kill(Foe(80));
            Near(20, target.Stats.CurrentHealth, "both cooling on first kill");
            Check(!target.StatusEffects.IsPoisoned, "78 still cooling");
            while (ChainLeft > 0 && Now < start + electric + .13)
                yield return null;
            Kill(Foe(80));
            Near(19, target.Stats.CurrentHealth, "77 first eligible kill fires");
            Check(!target.StatusEffects.IsPoisoned, "77 firing does not clear 78 wait");
            while (InfectionLeft > 0 && Now < start + infection + .13)
                yield return null;
            Kill(Foe(80));
            Near(19, target.Stats.CurrentHealth, "77 cannot fire a second time");
            Check(target.StatusEffects.IsPoisoned && InfectionLeft > 4.9 && ChainLeft > 0,
                  "78 independently fires at its own deadline");
        }

        private static IEnumerator Cold(PlayerController owner)
        {
            Begin(owner);
            Time.captureDeltaTime = .03125f;
            Check(inv.AcquiredItems.Select(x => x.ItemId).SequenceEqual(ColdOrder),
                  "new process restores all three items in order");
            report.resumedChain = ChainLeft;
            report.resumedInfection = InfectionLeft;
            Check(ChainLeft > 0 && ChainLeft <= 2.5, "cold 77 remaining");
            if (Environment.GetCommandLineArgs().Contains("-legacyInfection"))
            {
                Near(0, InfectionLeft, "old slot without new field starts 78 ready");
                var target = Foe(2);
                Kill(Foe(0));
                Check(target.StatusEffects.IsPoisoned && target.Stats.CurrentHealth == 20,
                      "legacy first eligible kill infects; 77 remains cooling");
            }
            else
            {
                Near(1, InfectionLeft - ChainLeft, "independent time difference survives process restart");
                var checks = CheckBothDeadlines();
                while (checks.MoveNext())
                    yield return checks.Current;
            }
        }
    }
}
