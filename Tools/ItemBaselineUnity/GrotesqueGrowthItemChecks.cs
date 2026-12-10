using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
public static class GrotesqueGrowthItemChecks
{
    const string Id = "grotesque_growth", Macro = "macrophage", Speed = "gluttonous_organ", Berserk = "berserk_cell";
    static readonly string[] ColdOrder = { Id, Macro, Speed, Berserk };
    [Serializable]
    sealed class Report : HubItemReport
    {
        public List<string> orders = new List<string>();
        public int slots, small, large, repeat, armorOrders, projectileOrders;
        public double savedLeft, coldLeft, secondLeft;
        public float smallCombined, largeCombined, smallMove, largeMove, coldW;
        public float defaultWidth, smallWidth, largeWidth;
    }
    static Report r;
    static object Timed => Get<object>(effects, "timed");
    static SavedItemStateData Row(string key = Id) => inv.CaptureSavedItems().Single(x => x.itemId == key);
    static GrotesqueGrowthForm Form => Row().grotesqueGrowthForm;
    static double Left => Row().grotesqueGrowthSecondsRemaining;
    static void Near(double expected, double actual, string label,
                     double tolerance = .001) => Check(Math.Abs(expected - actual) < tolerance,
                                                       label + " expected=" + expected + " actual=" + actual);
    public static int SeedFor(GrotesqueGrowthForm form)
    {
        var state = UnityEngine.Random.state;
        try
        {
            for (int seed = 1; seed < 10000; seed++)
            {
                UnityEngine.Random.InitState(seed);
                if ((UnityEngine.Random.value < .5f) == (form == GrotesqueGrowthForm.Small))
                    return seed;
            }
            throw new InvalidOperationException("no seed");
        }
        finally
        {
            UnityEngine.Random.state = state;
        }
    }
    static float W(EnemyController victim)
    {
        var g = new Gate();
        using (victim.BindDamageGate(g))
        {
            Call(attack, "RangedAttack");
            Hit(UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Single(), victim);
        }
        return g.Hits.Single().damage;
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
            var e = Mob(20 + 3 * i);
            e.TakeDamage(e.Stats.CurrentHealth, player.GetHealthEffectSource("basic/melee"));
        }
    }
    static void Fresh()
    {
        Reset();
        Check(SaveService.TryBeginNewGame(GameDifficulty.Normal, out var why), "new Normal run " + why);
        Check(SaveService.TryRestorePendingSession(out _, out why), "restore new Normal run " + why);
        Begin(player);
        Reset();
        player.SpawnAt(Origin);
        Time.captureDeltaTime = .0625f;
    }
    static void Grant(string[] order, GrotesqueGrowthForm expected)
    {
        foreach (var id in order)
        {
            var before = player.transform.localScale;
            if (id == Id)
                UnityEngine.Random.InitState(SeedFor(expected));
            Acquire(id);
            if (id == Id)
            {
                Near(before.x * (expected == GrotesqueGrowthForm.Small ? .75f : 1.35f), player.transform.localScale.x,
                     "immediate scale before first update or save read");
                Check(Form == expected, "activation rolled expected form immediately");
            }
        }
    }
    static void Save() => Check(SaveService.TrySaveActiveRun(out var why), "write actual Normal slot " + why);
    static void Load()
    {
        SaveService.UseStorageRootForTests(r.saveRoot);
        Check(SaveService.TryContinue(GameDifficulty.Normal, out var why) &&
                  SaveService.TryRestorePendingSession(out _, out why),
              "load actual Normal slot " + why);
    }
    static IEnumerator Wait(double seconds)
    {
        double end = Time.timeAsDouble + seconds;
        while (Time.timeAsDouble < end - .000001)
            yield return null;
    }
    static void ForceDue(GrotesqueGrowthForm f)
    {
        Set(Timed, "grotesqueGrowthNextRollTime", Time.timeAsDouble);
        UnityEngine.Random.InitState(SeedFor(f));
        Call(Timed, "UpdateGrotesqueGrowthState");
    }
    static void SavedShape(GrotesqueGrowthForm f, double left)
    {
        effects.RestorePersistentItemStates(new[] {
            new SavedItemStateData { itemId = Id, grotesqueGrowthForm = f, grotesqueGrowthSecondsRemaining = left }
        });
    }
    static void GeometryAndRandom(PlayerController owner)
    {
        Fresh();
        var root = owner.transform.localScale;
        Physics.SyncTransforms();
        float normal = owner.HitCollider.bounds.size.x;
        r.defaultWidth = normal;
        var power = owner.Stats.AttackPower;
        float move = owner.MoveSpeed;
        Grant(new[] { Id }, GrotesqueGrowthForm.Small);
        Check(!inv.TryAcquireItem(Id, out _), "087 is unique");
        void Test(GrotesqueGrowthForm f)
        {
            bool small = f == GrotesqueGrowthForm.Small;
            float scale = small ? .75f : 1.35f;
            Near(root.x * scale, owner.transform.localScale.x, "absolute body scale");
            Near(root.z * scale, owner.transform.localScale.z, "absolute depth");
            Physics.SyncTransforms();
            var collider = owner.HitCollider;
            Near(normal * scale, collider.bounds.size.x, "physical hurtbox width");
            var point = collider.bounds.center + Vector3.right * (normal * .50f);
            Check(Physics.OverlapSphere(point, .005f, ~0, QueryTriggerInteraction.Collide).Contains(collider) == !small,
                  "same graze point overlaps large form only");
            Near(power + (small ? 0 : .5f), owner.Stats.AttackPower, "one attack modifier");
            Near(move + (small ? 1 : -.5f), owner.MoveSpeed, "one speed modifier");
            if (small)
                r.smallWidth = collider.bounds.size.x;
            else
                r.largeWidth = collider.bounds.size.x;
        }
        Test(GrotesqueGrowthForm.Small);
        ForceDue(GrotesqueGrowthForm.Large);
        Test(GrotesqueGrowthForm.Large);
        UnityEngine.Random.InitState(87012);
        var previous = Form;
        for (int i = 0; i < 1024; i++)
        {
            var state = UnityEngine.Random.state;
            var expected = UnityEngine.Random.value < .5f ? GrotesqueGrowthForm.Small : GrotesqueGrowthForm.Large;
            float next = UnityEngine.Random.value;
            UnityEngine.Random.state = state;
            Set(Timed, "grotesqueGrowthNextRollTime", Time.timeAsDouble);
            Call(Timed, "UpdateGrotesqueGrowthState");
            var afterProduction = UnityEngine.Random.state;
            Check(Form == expected && UnityEngine.Random.value == next, "one independent roll " + i);
            UnityEngine.Random.state = afterProduction;
            if (Form == GrotesqueGrowthForm.Small)
                r.small++;
            else
                r.large++;
            if (Form == previous)
                r.repeat++;
            previous = Form;
            if (i % 64 == 0)
                Test(Form);
        }
        Check(r.small > 0 && r.large > 0 && r.repeat > 0, "both forms can repeat");
        SavedShape(GrotesqueGrowthForm.Large, 3);
        var seed = UnityEngine.Random.state;
        float following = UnityEngine.Random.value;
        UnityEngine.Random.state = seed;
        SavedShape(GrotesqueGrowthForm.Large, 3);
        Check(UnityEngine.Random.value == following, "restoring known form consumes no draw");
        Near(3, Left, "restored direct state");
        SavedShape(GrotesqueGrowthForm.Small, 400);
        Near(10, Left, "cap malformed excess remaining");
        SavedShape((GrotesqueGrowthForm)123, float.NaN);
        Near(10, Left, "invalid state starts valid fresh window");
        Check(inv.RemoveItem(Id), "remove 087");
        Near(root.x, owner.transform.localScale.x, "restored root after removal");
        Physics.SyncTransforms();
        Near(normal, owner.HitCollider.bounds.size.x, "normal hurtbox after removal");
        Near(power, owner.Stats.AttackPower, "restored attack");
        Near(move, owner.MoveSpeed, "restored movement");
        foreach (var order in Orders(new[] { Id, "exoskeleton" }))
        {
            Reset();
            Grant(order, GrotesqueGrowthForm.Small);
            Near((move + 1) * .6f, owner.MoveSpeed, "070 scales total small speed");
            ForceDue(GrotesqueGrowthForm.Large);
            Near((move - .5f) * .6f, owner.MoveSpeed, "070 scales total large speed");
            r.armorOrders++;
        }
        Reset();
        var custom = new Vector3(root.x * .92f, root.y * 1.04f, root.z * .96f);
        owner.transform.localScale = custom;
        Acquire(Id);
        ForceDue(GrotesqueGrowthForm.Large);
        Near(custom.x * 1.35f, owner.transform.localScale.x, "new acquisition captures current base scale");
        Check(inv.RemoveItem(Id), "remove on custom scale");
        Check((owner.transform.localScale - custom).sqrMagnitude < .000001f, "restores nonuniform original scale");
        owner.transform.localScale = root;
    }
    static void Flight(PlayerController owner)
    {
        const string cell = "unstable_cell";
        float lo = Get<float>(effects, "unstableCellMinProjectileSpeedMultiplier");
        float hi = Get<float>(effects, "unstableCellMaxProjectileSpeedMultiplier");
        try
        {
            foreach (var order in Orders(new[] { cell, Id }))
            {
                Reset();
                Grant(order, GrotesqueGrowthForm.Large);
                Set(effects, "unstableCellMinProjectileSpeedMultiplier", .65f);
                Set(effects, "unstableCellMaxProjectileSpeedMultiplier", .65f);
                var e = Mob();
                Call(attack, "RangedAttack");
                var shot = UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Single();
                ForceDue(GrotesqueGrowthForm.Small);
                var g = new Gate();
                using (e.BindDamageGate(g)) Hit(shot, e);
                Near(1.5f * 1.3f, g.Hits.Single().damage,
                     "large 087 + slow 086 W retains launch damage after shrinking");
                Near(1.3, W(e), "new slow W uses current small form");
                r.projectileOrders++;
            }
        }
        finally
        {
            Set(effects, "unstableCellMinProjectileSpeedMultiplier", lo);
            Set(effects, "unstableCellMaxProjectileSpeedMultiplier", hi);
        }
    }
    static void CheckCombo(GrotesqueGrowthForm f, EnemyController victim, float power, float move)
    {
        bool small = f == GrotesqueGrowthForm.Small;
        float dmg = W(victim);
        Near(power + .6f + .5f + (small ? 0 : .5f), dmg, "079,085,087 native W");
        Near(move + 1.5f + .5f + (small ? 1 : -.5f), player.MoveSpeed, "080,085,087 move");
        if (small)
        {
            r.smallCombined = dmg;
            r.smallMove = player.MoveSpeed;
        }
        else
        {
            r.largeCombined = dmg;
            r.largeMove = player.MoveSpeed;
        }
    }
    public static void Run()
    {
        r = new Report();
        HubItemPlayMode.Run("growthItem", r, Cases);
    }
    public static void Continue()
    {
        r = new Report();
        var args = Environment.GetCommandLineArgs();
        HubItemPlayMode.Run(args.Contains("-legacyGrowth") ? "growthLegacy" : "growthCold", r, Cold,
                            continueFrom: args[Array.IndexOf(args, "-growthSave") + 1]);
    }
    static IEnumerator Cases(PlayerController owner)
    {
        Begin(owner);
        var rng = UnityEngine.Random.state;
        try
        {
            GeometryAndRandom(owner);
            Flight(owner);
            foreach (var order in Orders(ColdOrder))
            {
                Fresh();
                float power = owner.Stats.AttackPower, move = owner.MoveSpeed;
                var expected = r.slots % 2 == 0 ? GrotesqueGrowthForm.Small : GrotesqueGrowthForm.Large;
                Grant(order, expected);
                Near(10, Left, "ten seconds from acquisition");
                WorldProgressBindings.Encounters.BeginBossCombat(BiomeType.Intestine);
                var wait = Wait(6);
                while (wait.MoveNext())
                    yield return wait.Current;
                Prime();
                wait = Wait(1);
                while (wait.MoveNext())
                    yield return wait.Current;
                var target = Mob();
                CheckCombo(expected, target, power, move);
                Near(3, Left, "partial 087 window before save");
                Save();
                Load();
                Load();
                Check(inv.AcquiredItems.Select(v => v.ItemId).SequenceEqual(order), "repeat restore preserves order");
                Check(Form == expected, "saved shape preserved");
                Near(3, Left, "087 remaining three seconds");
                Near(4, Row(Macro).macrophageSecondsRemaining, "079 remaining four seconds");
                Near(2, Row(Speed).gluttonousOrganSecondsRemaining, "080 remaining two seconds");
                Near(8, Row(Berserk).berserkCellSecondsRemaining, "085 remaining eight seconds");
                CheckCombo(expected, target, power, move);
                Check(inv.RemoveItem(Id), "remove transformed 087 after load");
                Near(power + 1.1f, W(target), "remove 087 only");
                Near(move + 2f, owner.MoveSpeed, "other move buffs remain");
                r.slots++;
                r.orders.Add(string.Join("/", order));
            }
            Fresh();
            Grant(ColdOrder, GrotesqueGrowthForm.Large);
            WorldProgressBindings.Encounters.BeginBossCombat(BiomeType.Intestine);
            var t = Wait(6);
            while (t.MoveNext())
                yield return t.Current;
            Prime();
            t = Wait(1);
            while (t.MoveNext())
                yield return t.Current;
            float before = Time.timeScale;
            try
            {
                Time.timeScale = 0;
                for (int i = 0; i < 8; i++)
                    yield return null;
                Near(3, Left, "paused game freezes deadline");
            }
            finally
            {
                Time.timeScale = before;
            }
            r.savedLeft = Left;
            Check(Form == GrotesqueGrowthForm.Large, "large at cold save");
            Save();
        }
        finally
        {
            UnityEngine.Random.state = rng;
        }
    }
    static IEnumerator Cold(PlayerController owner)
    {
        Begin(owner);
        Check(inv.AcquiredItems.Select(v => v.ItemId).SequenceEqual(ColdOrder),
              "new Unity process read original acquisition order");
        bool legacy = Environment.GetCommandLineArgs().Contains("-legacyGrowth");
        r.coldLeft = Left;
        if (legacy)
        {
            Check(Form != GrotesqueGrowthForm.None && Left > 9.5 && Left <= 10,
                  "old item-only save rolls once for a full window");
            yield break;
        }
        Check(Form == GrotesqueGrowthForm.Large && Left > 2.5 && Left <= 3, "large restored with only remaining time");
        Near(Left + 1, Row(Macro).macrophageSecondsRemaining, "independent 079 timer");
        Near(Left - 1, Row(Speed).gluttonousOrganSecondsRemaining, "independent 080 timer");
        Near(Left + 5, Row(Berserk).berserkCellSecondsRemaining, "independent 085 timer");
        r.coldW = W(Mob());
        Near(2.6, r.coldW, "first actual W after restart");
        double start = Time.timeAsDouble, deadline = start + Left;
        while (Time.timeAsDouble + .00001 < deadline)
        {
            Check(Form == GrotesqueGrowthForm.Large, "large until original deadline");
            yield return null;
        }
        r.secondLeft = Left;
        Check(r.secondLeft > 9.8 && r.secondLeft <= 10.001, "one new roll when restored time elapses");
    }
}
}
