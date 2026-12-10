using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
public static class MutationRampageItemChecks
{
    const string Id = "mutation_rampage", Growth = "grotesque_growth", Macro = "macrophage", Organ = "gluttonous_organ";
    static readonly string[] ColdOrder = { Id, Growth, Macro, Organ };
    [Serializable]
    sealed class Report : HubItemReport
    {
        public List<string> orders = new List<string>();
        public int slotOrders, speedOrders, armorOrders, combinationCases;
        public int[] draws = new int[4], weakDraws = new int[4];
        public int repeats;
        public double savedEffect, savedNext, coldEffect, coldNext;
        public float coldW;
    }
    static Report r;
    static object Timed => Get<object>(effects, "timed");
    static SavedItemStateData Row(string id = Id) => inv.CaptureSavedItems().Single(v => v.itemId == id);
    static void Near(double expected, double actual, string why,
                     double tolerance = .001) => Check(Math.Abs(expected - actual) < tolerance,
                                                       why + " expected=" + expected + " actual=" + actual);
    internal static int Seed(MutationRampageStat stat, bool weak = false)
    {
        var previous = UnityEngine.Random.state;
        try
        {
            for (int i = 0; i < 10000; i++)
            {
                UnityEngine.Random.InitState(i);
                bool debuff = UnityEngine.Random.value >= .6f;
                if (UnityEngine.Random.Range(1, 4) == (int)stat && weak == debuff)
                    return i;
            }
        }
        finally
        {
            UnityEngine.Random.state = previous;
        }
        throw new InvalidOperationException("No seed");
    }
    static MutationRampageStat Choice => Row().mutationRampageStat;
    static void Times(double active, double next, string why)
    {
        var row = Row();
        Near(active, row.mutationRampageEffectRemaining, why + " active");
        Near(next, row.mutationRampageRollRemaining, why + " next");
    }
    static void Fresh()
    {
        Reset();
        Check(SaveService.TryBeginNewGame(GameDifficulty.Normal, out var why), "new isolated Normal run " + why);
        Check(SaveService.TryRestorePendingSession(out _, out why), "start new Normal run " + why);
        Begin(player);
        Reset();
        player.SpawnAt(Origin);
        Time.captureDeltaTime = .125f;
    }
    static void Grant(string[] order, MutationRampageStat pick, GrotesqueGrowthForm form = GrotesqueGrowthForm.Large,
                      bool weak = false)
    {
        foreach (var id in order)
        {
            float power = player.Stats.AttackPower, move = player.MoveSpeed, rate = player.Stats.AttackSpeed;
            if (id == Id)
                UnityEngine.Random.InitState(Seed(pick, weak));
            if (id == Growth)
                UnityEngine.Random.InitState(GrotesqueGrowthItemChecks.SeedFor(form));
            Acquire(id);
            if (id == Id)
            {
                if (pick == MutationRampageStat.AttackPower)
                    Near(power + (weak ? -.5 : 1), player.Stats.AttackPower,
                         "attack on acquisition before any update/readback");
                if (pick == MutationRampageStat.MoveSpeed)
                    Near(move + (weak ? -.75 : 1) * (inv.ContainsItem("exoskeleton") ? .6 : 1), player.MoveSpeed,
                         "move on acquisition before any update/readback");
                if (pick == MutationRampageStat.AttackSpeed)
                    Near(rate + (weak ? -.25f : .5f), player.Stats.AttackSpeed,
                         "attack speed on acquisition before any update/readback");
                Check(Choice == pick && Row().mutationRampageIsDebuff == weak, "expected stat and sign on acquisition");
                Times(7, 15, "on receipt");
            }
        }
    }
    static EnemyController Mob(float x = 2)
    {
        var e = Enemy(player.transform.position + Vector3.right * x);
        e.SuppressExperienceReward = true;
        return e;
    }
    static void Prime()
    {
        for (int i = 0; i < 3; i++)
        {
            var e = Mob(20 + i * 3);
            e.TakeDamage(e.Stats.CurrentHealth, player.GetHealthEffectSource("basic/melee"));
        }
    }
    static float W(EnemyController e)
    {
        var gate = new Gate();
        using (e.BindDamageGate(gate))
        {
            Call(attack, "RangedAttack");
            Hit(UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Single(), e);
        }
        return gate.Hits.Single().damage;
    }
    static IEnumerator Wait(double seconds)
    {
        double until = Time.timeAsDouble + seconds;
        while (Time.timeAsDouble < until - .000001)
            yield return null;
    }
    static void Save() => Check(SaveService.TrySaveActiveRun(out var why), "write actual Normal slot " + why);
    static void Load()
    {
        SaveService.UseStorageRootForTests(r.saveRoot);
        Check(SaveService.TryContinue(GameDifficulty.Normal, out var why) &&
                  SaveService.TryRestorePendingSession(out _, out why),
              "load actual Normal slot " + why);
    }
    static void CheckCombo(bool active, MutationRampageStat pick, float power, float move, EnemyController e)
    {
        var big = Row(Growth).grotesqueGrowthForm == GrotesqueGrowthForm.Large;
        bool weak = Row().mutationRampageIsDebuff;
        int ma = Row(Macro).macrophageStacks, sp = Row(Organ).gluttonousOrganStacks;
        Near(power + .2f * ma + (big ? .5f : 0) +
                 (active && pick == MutationRampageStat.AttackPower ? (weak ? -.5f : 1f) : 0),
             W(e), "actual W including 079,087 and 088");
        Near(move + .5f * sp + (big ? -.5f : 1) +
                 (active && pick == MutationRampageStat.MoveSpeed ? (weak ? -.75f : 1f) : 0),
             player.MoveSpeed, "movement including 080,087 and 088");
        float rate = active && pick == MutationRampageStat.AttackSpeed ? (weak ? .75f : 1.5f) : 1f;
        Near(.75f / rate, attack.ReadBasicAttackDisplay().RangedInterval, "W uses attack speed");
        Near(.55f / rate, attack.ReadBasicAttackDisplay().MeleeInterval, "Q uses attack speed");
    }
    static void Restore(MutationRampageStat stat, double active, double next, bool weak = false)
    {
        effects.RestorePersistentItemStates(new[] {
            new SavedItemStateData { itemId = Id, mutationRampageStat = stat, mutationRampageIsDebuff = weak,
                                     mutationRampageEffectRemaining = active, mutationRampageRollRemaining = next }
        });
    }
    static void Edges()
    {
        Fresh();
        Grant(new[] { Id }, MutationRampageStat.AttackPower);
        Check(!inv.TryAcquireItem(Id, out _), "088 is unique");
        UnityEngine.Random.InitState(88021);
        var previous = Choice;
        bool previousWeak = Row().mutationRampageIsDebuff;
        for (int i = 0; i < 1024; i++)
        {
            var before = UnityEngine.Random.state;
            bool weak = UnityEngine.Random.value >= .6f;
            var expected = (MutationRampageStat)UnityEngine.Random.Range(1, 4);
            float next = UnityEngine.Random.value;
            UnityEngine.Random.state = before;
            Set(Timed, "mutationRampageNextRollTime", Time.timeAsDouble);
            Call(Timed, "UpdateMutationRampageState");
            var after = UnityEngine.Random.state;
            Check(Choice == expected && weak == Row().mutationRampageIsDebuff && UnityEngine.Random.value == next,
                  "native polarity and independent stat draws " + i);
            UnityEngine.Random.state = after;
            if (Choice == previous && weak == previousWeak)
                r.repeats++;
            previous = Choice;
            previousWeak = weak;
            (weak ? r.weakDraws : r.draws)[(int)Choice]++;
            Near(Choice == MutationRampageStat.AttackPower ? (weak ? .5 : 2) : 1, player.Stats.AttackPower,
                 "one attack effect");
            Near(Choice == MutationRampageStat.MoveSpeed ? (weak ? 9.25 : 11) : 10, player.MoveSpeed,
                 "one move effect");
            Near(Choice == MutationRampageStat.AttackSpeed ? (weak ? .75 : 1.5) : 1, player.Stats.AttackSpeed,
                 "one attack speed effect");
        }
        foreach (bool weak in new[] { false, true })
            foreach (var pick in new[] { MutationRampageStat.AttackPower, MutationRampageStat.MoveSpeed,
                                         MutationRampageStat.AttackSpeed })
            {
                var state = UnityEngine.Random.state;
                float next = UnityEngine.Random.value;
                UnityEngine.Random.state = state;
                Restore(pick, 3, 11, weak);
                Restore(pick, 3, 11, weak);
                Check(Choice == pick && Row().mutationRampageIsDebuff == weak && UnityEngine.Random.value == next,
                      "valid restore does not reroll");
                Times(3, 11, "valid active restore");
                Restore(pick, 0, 3, weak);
                Check(Choice == pick && Row().mutationRampageIsDebuff == weak, "rest retains stat and sign");
                Times(0, 3, "restore in rest");
                Near(1, player.Stats.AttackPower, "no attack during rest");
                Near(10, player.MoveSpeed, "no move during rest");
                Near(1, player.Stats.AttackSpeed, "no speed during rest");
            }
        Restore(MutationRampageStat.AttackPower, 8, 13);
        Times(5, 13, "ten-second save keeps only remaining part of seven-second effect");
        Restore(MutationRampageStat.AttackPower, 3, 8);
        Times(0, 8, "ten-second save beyond new expiry resumes in rest");
        Restore(MutationRampageStat.MoveSpeed, 200, 400);
        Times(7, 15, "clamp impossible oversized timers");
        Restore(MutationRampageStat.AttackSpeed, double.NaN, -1);
        Times(7, 15, "invalid timers initialize a fresh cycle");
        Reset();
        foreach (bool weak in new[] { false, true })
            foreach (var order in Orders(new[] { Id, "exoskeleton" }))
            {
                Reset();
                Grant(order, MutationRampageStat.MoveSpeed, weak: weak);
                Near(weak ? 5.55 : 6.6, player.MoveSpeed, "070 multiplies 088 flat movement after addition");
                r.armorOrders++;
            }
        foreach (bool weak in new[] { false, true })
            foreach (var order in Orders(new[] { Id, "swift_cell", "bloodflow_acceleration" }))
            {
                Reset();
                Grant(order, MutationRampageStat.AttackSpeed, weak: weak);
                var boss = Mob(4);
                boss.name = "test_MidBoss";
                Near(weak ? .9 : 1.65, player.Stats.AttackSpeed, "005 plus 088 on the same stat");
                Near(.75 / ((weak ? .9 : 1.65) * 1.25), attack.ReadBasicAttackDisplay().RangedInterval,
                     "082 conditional modifier after stat");
                r.speedOrders++;
            }
        Reset();
        Grant(new[] { Id }, MutationRampageStat.AttackPower);
        var target = Mob();
        Call(attack, "RangedAttack");
        var shot = UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Single();
        Restore(MutationRampageStat.AttackPower, 0, 3);
        var gate = new Gate();
        using (target.BindDamageGate(gate)) Hit(shot, target);
        Near(2, gate.Hits.Single().damage, "in-flight W keeps attack buff");
        Near(1, W(target), "new W uses resting attack");
        Check(inv.RemoveItem(Id), "remove during rest");
        Grant(new[] { Id }, MutationRampageStat.MoveSpeed);
        Check(inv.RemoveItem(Id), "remove active buff");
        Near(10, player.MoveSpeed, "remove active move effect");
    }
    public static void Run()
    {
        r = new Report();
        HubItemPlayMode.Run("rampageItem", r, Cases);
    }
    public static void SaveBuff()
    {
        r = new Report();
        HubItemPlayMode.Run("rampageBuffSlot", r, p => Slot(p, false, false));
    }
    public static void SaveRest()
    {
        r = new Report();
        HubItemPlayMode.Run("rampageRestSlot", r, p => Slot(p, true));
    }
    public static void Continue()
    {
        r = new Report();
        var args = Environment.GetCommandLineArgs();
        bool rest = args.Contains("-restRampage"), legacy = args.Contains("-legacyRampage"),
             buff = args.Contains("-buffRampage"), oldTen = args.Contains("-oldTen");
        HubItemPlayMode.Run(oldTen   ? "rampageOldTen"
                            : buff   ? "rampageBuffCold"
                            : legacy ? "rampageLegacy"
                            : rest   ? "rampageRestCold"
                                     : "rampageCold",
                            r, p => Cold(p, rest, legacy, buff, oldTen),
                            continueFrom: args[Array.IndexOf(args, "-rampageSave") + 1]);
    }
    static IEnumerator Cases(PlayerController owner)
    {
        Begin(owner);
        var rng = UnityEngine.Random.state;
        try
        {
            Edges();
            foreach (var order in Orders(ColdOrder))
            {
                Fresh();
                var p = owner.Stats.AttackPower;
                var m = owner.MoveSpeed;
                var pick = (MutationRampageStat)(r.slotOrders % 3 + 1);
                bool weak = (r.slotOrders / 3) % 2 != 0;
                Grant(order, pick, r.slotOrders % 2 == 0 ? GrotesqueGrowthForm.Large : GrotesqueGrowthForm.Small, weak);
                var wait = Wait(3);
                while (wait.MoveNext())
                    yield return wait.Current;
                Prime();
                wait = Wait(1);
                while (wait.MoveNext())
                    yield return wait.Current;
                var target = Mob();
                Times(3, 11, "active at four seconds");
                CheckCombo(true, pick, p, m, target);
                Save();
                // Exercise every stat and sign in this acquisition order, then reload the untouched slot.
                foreach (var outcome in new[] { MutationRampageStat.AttackPower, MutationRampageStat.MoveSpeed,
                                                MutationRampageStat.AttackSpeed })
                    foreach (bool debuff in new[] { false, true })
                    {
                        Set(Timed, "mutationRampageNextRollTime", Time.timeAsDouble);
                        UnityEngine.Random.InitState(Seed(outcome, debuff));
                        Call(Timed, "UpdateMutationRampageState");
                        Check(Choice == outcome && Row().mutationRampageIsDebuff == debuff,
                              "native roll selects intended stat and sign");
                        CheckCombo(true, outcome, p, m, target);
                        r.combinationCases++;
                    }
                Load();
                Load();
                Check(inv.AcquiredItems.Select(v => v.ItemId).SequenceEqual(order), "active slot restores order");
                Times(3, 11, "two active loads preserve both timers");
                Check(Choice == pick && Row().mutationRampageIsDebuff == weak, "same stat and polarity after restore");
                Near(6, Row(Growth).grotesqueGrowthSecondsRemaining, "087 independently restores six seconds");
                Near(4, Row(Macro).macrophageSecondsRemaining, "079 independent four seconds");
                Near(2, Row(Organ).gluttonousOrganSecondsRemaining, "080 independent two seconds");
                CheckCombo(true, pick, p, m, target);
                wait = Wait(2.875);
                while (wait.MoveNext())
                    yield return wait.Current;
                Times(.125, 8.125, "just before expiration");
                wait = Wait(.125);
                while (wait.MoveNext())
                    yield return wait.Current;
                Times(0, 8, "expiration at exactly seven");
                CheckCombo(false, pick, p, m, target);
                wait = Wait(5);
                while (wait.MoveNext())
                    yield return wait.Current;
                Save();
                Load();
                Load();
                Times(0, 3, "two resting loads preserve remaining gap");
                Check(Choice == pick && Row().mutationRampageIsDebuff == weak, "rest slot remembers stat and polarity");
                Check(inv.AcquiredItems.Select(v => v.ItemId).SequenceEqual(order), "resting slot restores order");
                CheckCombo(false, pick, p, m, target);
                float prevScale = Time.timeScale;
                try
                {
                    Time.timeScale = 0;
                    for (int i = 0; i < 3; i++)
                        yield return null;
                    Times(0, 3, "pause preserves gap");
                }
                finally
                {
                    Time.timeScale = prevScale;
                }
                wait = Wait(2.875);
                while (wait.MoveNext())
                    yield return wait.Current;
                Times(0, .125, "just before new roll");
                wait = Wait(.125);
                while (wait.MoveNext())
                    yield return wait.Current;
                Times(7, 15, "exactly fifteen seconds grants next window");
                CheckCombo(true, Choice, p, m, target);
                r.orders.Add(string.Join("/", order));
                r.slotOrders++;
            }
            var slot = Slot(owner, false);
            while (slot.MoveNext())
                yield return slot.Current;
        }
        finally
        {
            UnityEngine.Random.state = rng;
        }
    }
    static IEnumerator Slot(PlayerController owner, bool rest, bool weak = true)
    {
        Begin(owner);
        Fresh();
        Grant(ColdOrder, MutationRampageStat.AttackPower, weak: weak);
        var wait = Wait(rest ? 11 : 3);
        while (wait.MoveNext())
            yield return wait.Current;
        Prime();
        wait = Wait(1);
        while (wait.MoveNext())
            yield return wait.Current;
        var row = Row();
        r.savedEffect = row.mutationRampageEffectRemaining;
        r.savedNext = row.mutationRampageRollRemaining;
        Times(rest ? 0 : 3, rest ? 3 : 11, "before restart");
        Save();
    }
    static IEnumerator Cold(PlayerController owner, bool rest, bool legacy, bool buff, bool oldTen)
    {
        Begin(owner);
        Time.captureDeltaTime = .0625f;
        Check(inv.AcquiredItems.Select(v => v.ItemId).SequenceEqual(ColdOrder), "fresh Unity process restored order");
        var row = Row();
        r.coldEffect = row.mutationRampageEffectRemaining;
        r.coldNext = row.mutationRampageRollRemaining;
        if (legacy)
        {
            Check(Choice != MutationRampageStat.None && r.coldEffect > 6.6 && r.coldNext > 14.6,
                  "old item-only slot starts one fresh cycle");
            yield break;
        }
        if (oldTen)
        {
            Check(!row.mutationRampageIsDebuff && Choice == MutationRampageStat.AttackPower,
                  "old ten-second slot reads as buff");
            Check(r.coldEffect == 0 && r.coldNext > 7.7 && r.coldNext <= 8.001,
                  "old t=7 slot keeps schedule and enters new rest");
            yield break;
        }
        Check(Choice == MutationRampageStat.AttackPower && row.mutationRampageIsDebuff == !buff,
              "stat and sign survive restart");
        Check(r.coldNext > (rest ? 2.7 : 10.7) && r.coldNext <= (rest ? 3.001 : 11.001),
              "remaining roll time after cold Continue");
        if (rest)
            Near(0, r.coldEffect, "no effect during saved gap");
        else
            Near(8, r.coldNext - r.coldEffect, "both native deadlines survived");
        var e = Mob();
        CheckCombo(!rest, Choice, 1, 10, e);
        r.coldW = W(e);
        double deadline = Time.timeAsDouble + r.coldNext, expires = Time.timeAsDouble + r.coldEffect;
        while (Time.timeAsDouble < deadline - .00001)
        {
            var now = Time.timeAsDouble;
            Check(Choice == MutationRampageStat.AttackPower, "no reroll before saved deadline");
            Near(Math.Max(0, expires - now), Row().mutationRampageEffectRemaining, "active clock across restart");
            if (now >= expires)
                Near(0, Row().mutationRampageEffectRemaining, "saved window correctly in rest");
            yield return null;
        }
        Check(Row().mutationRampageEffectRemaining > 6.8 && Row().mutationRampageRollRemaining > 14.8,
              "new roll occurs when saved countdown ends");
    }
}
}
