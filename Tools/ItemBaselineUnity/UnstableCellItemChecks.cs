using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
public static class UnstableCellItemChecks
{
    const string Id = "unstable_cell", Core = "unstable_core", Focus = "focused_nerve", Double = "double_core";
    static readonly string[] ColdOrder = { Id, Focus, Core, Double };
    [Serializable]
    sealed class Report : HubItemReport
    {
        public List<string> orders = new List<string>();
        public int randomChecks, slowCount, mixedVolleys, slotOrders, healthOrders;
        public double savedCoreLeft, coldCoreLeft;
        public float coldCore;
        public List<float> coldHits = new List<float>();
    }
    static Report r;
    static SavedItemStateData CoreState() => inv.CaptureSavedItems().Single(i => i.itemId == Core);
    static Projectile[] Shots() => UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
    static void Clear()
    {
        foreach (var x in Shots())
            x.gameObject.SetActive(false);
    }
    static void Fire()
    {
        Physics.SyncTransforms();
        Call(attack, "RangedAttack");
    }
    static float Ratio(Projectile p) => Get<float>(p, "currentSpeed") / Get<float>(p, "speed");
    static void Lock(float min, float max)
    {
        Set(effects, "unstableCellMinProjectileSpeedMultiplier", min);
        Set(effects, "unstableCellMaxProjectileSpeedMultiplier", max);
    }
    static void Window(float mult, double left) =>
        Call(Get<object>(Get<object>(effects, "timed"), "unstableCore"), "Acquire", Time.timeAsDouble, .7f, 1.5f, 5f,
             new SavedItemStateData { itemId = Core, hasUnstableCoreRoll = true, unstableCoreMultiplier = mult,
                                      unstableCoreSecondsRemaining = left });
    static float Land(Projectile p, EnemyController e)
    {
        var g = new Gate();
        using (e.BindDamageGate(g)) Hit(p, e);
        Check(g.Hits.Count == 1, "real projectile impact");
        return g.Hits[0].damage;
    }
    static void Near(double exp, double actual, string label,
                     double epsilon = .001) => Check(Math.Abs(exp - actual) < epsilon,
                                                     label + " expected=" + exp + " actual=" + actual);
    static void Save() => Check(SaveService.TrySaveActiveRun(out var why), "write real Normal slot " + why);
    static void Load()
    {
        SaveService.UseStorageRootForTests(r.saveRoot);
        Check(SaveService.TryContinue(GameDifficulty.Normal, out var why) &&
                  SaveService.TryRestorePendingSession(out _, out why),
              "restore real Normal slot " + why);
    }
    public static void Run()
    {
        r = new Report();
        HubItemPlayMode.Run("unstableCellItem", r, Cases);
    }
    public static void Continue()
    {
        r = new Report();
        var args = Environment.GetCommandLineArgs();
        HubItemPlayMode.Run("unstableCellCold", r, Cold,
                            continueFrom: args[Array.IndexOf(args, "-unstableCellSave") + 1]);
    }
    static void RollChecks()
    {
        Reset();
        UnityEngine.Random.InitState(86002);
        var state = UnityEngine.Random.state;
        float next = UnityEngine.Random.value;
        UnityEngine.Random.state = state;
        Near(1, effects.RollUnstableCellProjectileSpeedMultiplier(out var bonus), "no 086 speed");
        Near(1, bonus, "no 086 damage");
        Check(UnityEngine.Random.value == next, "no roll without 086");
        Acquire(Id);
        Check(!inv.TryAcquireItem(Id, out _), "086 unique");
        for (int seed = 0; seed < 1024; seed++)
        {
            UnityEngine.Random.InitState(seed);
            var saved = UnityEngine.Random.state;
            float expected = UnityEngine.Random.Range(.5f, 1.5f), following = UnityEngine.Random.value;
            UnityEngine.Random.state = saved;
            float factor = effects.RollUnstableCellProjectileSpeedMultiplier(out bonus);
            Check(factor == expected && bonus == (expected <= .8f ? 1.3f : 1f) && UnityEngine.Random.value == following,
                  "one draw and same-draw damage seed " + seed);
            if (expected <= .8f)
                r.slowCount++;
            r.randomChecks++;
        }
        Reset(Id);
        var target = Enemy(player.transform.position + Vector3.forward * 2);
        foreach (float v in new[] { .5f, .7999f, .8f, .8001f, 1.5f })
        {
            // At the inclusive boundary, exercise a shot measured at exactly 12 m/s (80% of 15).
            Lock(v, v);
            Projectile shot = null;
            for (int seed = 1; seed <= 64; seed++)
            {
                UnityEngine.Random.InitState(seed);
                Fire();
                shot = Shots().Single();
                if (v != .8f || Get<float>(shot, "currentSpeed") == 12f)
                    break;
                Clear();
            }
            Check(shot.gameObject.activeSelf, "exact requested launch speed exists");
            Near(v, Ratio(shot), "launch roll", 1e-6);
            Near(v <= .8f ? 13 : 10, Land(shot, target), "threshold contact " + v);
        }
        Lock(.65f, .65f);
        Fire();
        var flying = Shots().Single();
        float speed = Get<float>(flying, "currentSpeed");
        Check(inv.RemoveItem(Id), "remove 086 after launch");
        Near(speed, Get<float>(flying, "currentSpeed"), "preserved airborne speed");
        Near(13, Land(flying, target), "airborne bonus survives removal");
        Fire();
        flying = Shots().Single();
        Acquire(Id);
        Near(1, Ratio(flying), "old W stays at baseline");
        Near(10, Land(flying, target), "in-flight acquisition not retroactive");
        Lock(.5f, 1.5f);
        Reset(Id, Double);
        UnityEngine.Random.InitState(8630);
        for (int n = 0; n < 64; n++)
        {
            Fire();
            var shots = Shots();
            Check(shots.Length == 2, "two normal shots");
            if (shots.Any(x => Ratio(x) <= .8f) && shots.Any(x => Ratio(x) > .8f))
                r.mixedVolleys++;
            foreach (var p in shots)
                Near(7 * (Ratio(p) <= .8f ? 1.3 : 1), Get<float>(p, "damage"), "independent double core");
            Clear();
        }
        Check(r.mixedVolleys > 0, "slow and fast in the same volley");
    }
    static void TargetHealthOrders()
    {
        int successSeed = ExecutionInstinctItemChecks.SeedFor(true);
        foreach (var order in Orders(new[] { Id, "heart_sniper", "execution_instinct" }))
        {
            Reset(order);
            var target = Enemy(player.transform.position + Vector3.forward * 2);
            target.Stats.SetBaseStat(CharacterStatType.MaxHealth, 100, true);
            target.Stats.SetCurrentHealth(60);
            Lock(.65f, .65f);
            Fire();
            Near(16.25, Land(Shots().Single(), target), "086 at launch and 081 at exactly 60 percent");
            target.Stats.SetCurrentHealth(22);
            Lock(1.4f, 1.4f);
            Fire();
            Near(10, Land(Shots().Single(), target), "unboosted W cannot reach 084 threshold from 22");
            Near(12, target.Stats.CurrentHealth, "ordinary W ends above threshold");
            target.Stats.SetCurrentHealth(22);
            Lock(.65f, .65f);
            Fire();
            var p = Shots().Single();
            var gate = ExecutionInstinctItemChecks.Trace(target, () => Hit(p, target), successSeed);
            Check(gate.Hits.Count == 2 && target.IsDead, "successful 084 after slow-shot crossing");
            Near(13, gate.Hits[0].damage, "086 initial contact");
            Near(9, gate.Hits[1].damage, "084 uses remaining HP");
            r.healthOrders++;
        }
        Reset(Id);
        var melee = Enemy(player.transform.position + Vector3.forward * 1.25f);
        var q = new Gate();
        using (melee.BindDamageGate(q)) Call(attack, "MeleeAttack");
        Near(10, q.Hits.Single().damage, "slow W setting does not affect Q");
        Lock(.5f, 1.5f);
    }
    static void CheckVolley(EnemyController target, float core, List<float> hits = null)
    {
        Fire();
        var shots = Shots();
        Check(shots.Length == 2, "native double-core volley");
        float power = player.Stats.AttackPower;
        foreach (var p in shots)
        {
            var factor = Ratio(p);
            var got = Land(p, target);
            Near((power + .5f) * core * .7f * (factor <= .8f ? 1.3f : 1f), got,
                 "083 base then 057 then multi-shot and individual 086");
            hits?.Add(got);
        }
        Near(core, CoreState().unstableCoreMultiplier, "086 does not reroll 057");
    }
    static IEnumerator Cases(PlayerController owner)
    {
        Begin(owner);
        Reset();
        owner.SpawnAt(Origin);
        owner.FaceDirection(PlayerController.Direction.Up);
        var rng = UnityEngine.Random.state;
        float native = owner.Stats.AttackPower;
        Time.captureDeltaTime = .0625f;
        try
        {
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 10);
            RollChecks();
            TargetHealthOrders();
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, native);
            foreach (var order in Orders(ColdOrder))
            {
                Reset(order);
                Window(1.25f, 3.5);
                var e = Enemy(owner.transform.position + Vector3.forward * 2);
                Lock(.65f, .65f);
                CheckVolley(e, 1.25f);
                Lock(1.4f, 1.4f);
                CheckVolley(e, 1.25f);
                Save();
                Load();
                Load();
                Check(inv.AcquiredItems.Select(x => x.ItemId).SequenceEqual(order),
                      "exact acquisition order after repeated restore");
                Near(3.5, CoreState().unstableCoreSecondsRemaining, "057 remaining window");
                Lock(.65f, .65f);
                CheckVolley(e, 1.25f);
                Lock(.5f, 1.5f);
                r.orders.Add(string.Join("/", order));
                r.slotOrders++;
            }
            Reset(ColdOrder);
            Window(1.25f, 3.5);
            var until = Time.timeAsDouble + 1;
            while (Time.timeAsDouble < until - .000001)
                yield return null;
            r.savedCoreLeft = CoreState().unstableCoreSecondsRemaining;
            Near(2.5, r.savedCoreLeft, "partial 057 before restart");
            // Leave a live volley on screen at save time; it belongs only to this scene/session.
            Fire();
            Check(Shots().Length == 2, "two live shots when saving");
            Save();
        }
        finally
        {
            UnityEngine.Random.state = rng;
            Lock(.5f, 1.5f);
        }
    }
    static IEnumerator Cold(PlayerController owner)
    {
        Begin(owner);
        Check(inv.AcquiredItems.Select(i => i.ItemId).SequenceEqual(ColdOrder), "fresh process restored exact order");
        Check(!Shots().Any(), "no previous projectile restored");
        var state = CoreState();
        r.coldCoreLeft = state.unstableCoreSecondsRemaining;
        r.coldCore = state.unstableCoreMultiplier;
        Near(1.25, r.coldCore, "057 persisted");
        Check(r.coldCoreLeft > 2 && r.coldCoreLeft <= 2.501, "057 retained only remaining time");
        var e = Enemy(owner.transform.position + Vector3.forward * 2);
        Lock(.65f, .65f);
        CheckVolley(e, r.coldCore, r.coldHits);
        Lock(1.4f, 1.4f);
        CheckVolley(e, r.coldCore, r.coldHits);
        Lock(.5f, 1.5f);
        yield break;
    }
}
}
