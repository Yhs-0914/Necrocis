using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
public static class FocusedNerveItemChecks
{
    private const string Focus = "focused_nerve", Macro = "macrophage", Heart = "heart_sniper",
                         Flow = "bloodflow_acceleration";
    private static readonly string[] SlotItems = { Heart, Macro, Focus, Flow };

    [Serializable]
    private sealed class Report : HubItemReport
    {
        public int combatOrders, saveOrders, restoredStacks;
        public double savedSeconds, restoredSeconds;
        public float coldOne, coldFour, beamOne, beamFour, skillBase, skillFocus;
        public List<float> bonuses = new List<float>();
        public List<string> orders = new List<string>();
    }
    private static Report report;
    private static float Power => player.Stats.AttackPower;
    private static SavedItemStateData MacroState => inv.CaptureSavedItems().Single(i => i.itemId == Macro);
    private static Vector3 At(float x) => player.transform.position + Vector3.right * x;
    private static void EqualTo(double expected, double actual, string label)
    {
        Check(Math.Abs(expected - actual) < .001, label + " expected=" + expected + " actual=" + actual);
    }
    private static EnemyController Mob(Vector3 point)
    {
        var e = Enemy(point);
        e.GetComponent<Rigidbody>().interpolation = RigidbodyInterpolation.None;
        e.GetComponent<Rigidbody>().constraints = RigidbodyConstraints.FreezeAll;
        e.SuppressExperienceReward = true;
        return e;
    }
    private static EnemyController MeleeTarget()
    {
        float distance =
            PlayerCombatCalculator.GetBasicAttackRange(Get<float>(attack, "meleeAttackOffset"), player.Stats);
        return Mob(player.transform.position + Vector3.forward * distance);
    }
    private static EnemyController Boss(float distance)
    {
        Vector3 point = At(distance);
        var e = Mob(point);
        var rule = new EnemySpawnRuleConfig { name = "083 role boss", maxHealth = 100, moveSpeed = 0,
                                              enableContactDamage = false };
        e.ConfigureWithContext(null, rule, point, point, new EnemySpawnContext(null, null, EnemyEncounterRole.Boss));
        e.SetAiSuppressed(true);
        Check(e.IsBossEncounter, "live boss encounter role");
        return e;
    }
    private static void Position(EnemyController e, Vector3 point)
    {
        e.SetPositionFromExternalPattern(point);
        e.transform.position = point;
        Physics.SyncTransforms();
    }
    private static Projectile Fire()
    {
        Call(attack, "RangedAttack");
        return UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Single();
    }
    private static float Impact(Projectile shot, EnemyController e)
    {
        var gate = new Gate();
        using (e.BindDamageGate(gate)) Hit(shot, e);
        Check(gate.Hits.Count == 1, "one real projectile impact");
        return gate.Hits[0].damage;
    }
    private static float W(EnemyController e) => Impact(Fire(), e);
    private static float Direct(EnemyController e, object receiver, string method)
    {
        var gate = new Gate();
        Physics.SyncTransforms();
        using (e.BindDamageGate(gate)) Call(receiver, method);
        Check(gate.Hits.Count == 1, "one direct hit from " + method);
        return gate.Hits[0].damage;
    }
    private static void Prime()
    {
        for (int i = 0; i < 3; i++)
        {
            var donor = Mob(At(18 + i * 2));
            donor.TakeDamage(donor.Stats.CurrentHealth, player.GetHealthEffectSource("basic/melee"));
        }
        Check(MacroState.macrophageStacks == 3, "three valid kills for 079");
    }
    private static void Health(EnemyController e, int hp)
    {
        e.Stats.SetBaseStat(CharacterStatType.MaxHealth, 100, true);
        e.Stats.SetCurrentHealth(hp);
    }
    private static void Save() => Check(SaveService.TrySaveActiveRun(out var why), "write disk slot " + why);
    private static void Load()
    {
        SaveService.UseStorageRootForTests(report.saveRoot);
        Check(SaveService.TryContinue(GameDifficulty.Normal, out var why) &&
                  SaveService.TryRestorePendingSession(out _, out why),
              "load actual slot " + why);
    }
    public static void Run()
    {
        report = new Report();
        HubItemPlayMode.Run("focusItem", report, Cases);
    }
    public static void Continue()
    {
        report = new Report();
        var args = Environment.GetCommandLineArgs();
        HubItemPlayMode.Run("focusContinue", report, Cold, continueFrom: args[Array.IndexOf(args, "-focusSave") + 1]);
    }

    private static void BoundaryAndTiming()
    {
        Reset();
        var target = Mob(At(12));
        EqualTo(8, W(target), "unequipped W");
        Acquire(Focus);
        Check(!inv.TryAcquireItem(Focus, out _), "unique reward");
        for (int n = 0; n <= 5; n++)
        {
            if (n != 0)
                Mob(At(n));
            float bonus = W(target) - 8;
            report.bonuses.Add(bonus);
            EqualTo(n <= 1 ? .5 : n <= 3 ? .25 : 0, bonus, "actual W after immediate roster change, count=" + n);
        }
        Reset(Focus);
        target = MeleeTarget();
        var edge = Mob(At(6));
        EqualTo(8.25, Direct(target, attack, "MeleeAttack"), "Q at inclusive exactly 6m");
        Position(edge, At(6.01f));
        EqualTo(8.5, Direct(target, attack, "MeleeAttack"), "Q immediately after exit");
        Position(edge, At(5.99f) + Vector3.up * 8);
        Wall(At(3), new Vector3(.5f, 25, 5));
        var immune = new Gate { Block = DamageBlockReason.Immune };
        using (edge.BindDamageGate(immune))
        {
            edge.TakeDamage(2, player.GetHealthEffectSource("basic/melee"));
            EqualTo(8.25, W(target), "living immune foe behind wall at horizontal 5.99m");
        }
        var shot = Fire();
        edge.gameObject.SetActive(false);
        EqualTo(8.25, Impact(shot, target), "W keeps launch band after a foe leaves");
        shot = Fire();
        var extra = Mob(At(4));
        EqualTo(8.5, Impact(shot, target), "W keeps launch band after another foe enters");
        extra.TakeDamage(extra.Stats.CurrentHealth, player.GetHealthEffectSource("basic/melee"));
        EqualTo(8.5, W(target), "dead foe ignored on next immediate shot");
        shot = Fire();
        Check(inv.RemoveItem(Focus), "remove 083 during flight");
        EqualTo(8.5, Impact(shot, target), "removing 083 does not strip launched shot");
        shot = Fire();
        Acquire(Focus);
        EqualTo(8, Impact(shot, target), "in-flight pickup applies to the next shot");
        EqualTo(8.5, W(target), "first shot after reacquisition");
        EqualTo(8, Power, "083 changes basic damage only");

        Reset(Focus);
        target = Mob(At(2));
        float hp = target.Stats.CurrentHealth;
        W(target);
        W(target);
        EqualTo(17, hp - target.Stats.CurrentHealth, "two 8.5 hits commit seventeen HP");
        Mob(At(4));
        hp = target.Stats.CurrentHealth;
        for (int i = 0; i < 4; i++)
            W(target);
        EqualTo(33, hp - target.Stats.CurrentHealth, "four 8.25 hits commit thirty-three HP");
    }

    private static void OtherAttacks()
    {
        Reset();
        var victim = MeleeTarget();
        var skills = player.GetComponent<PlayerClassSkillController>();
        report.skillBase = Direct(victim, skills, "ExecuteWarriorSkill1Cleave");
        Acquire(Focus);
        report.skillFocus = Direct(victim, skills, "ExecuteWarriorSkill1Cleave");
        EqualTo(report.skillBase, report.skillFocus, "warrior E has no 083 flat bonus");

        Reset("beam_organ", Focus);
        victim = Mob(player.transform.position + Vector3.forward * 2);
        report.beamOne = Direct(victim, attack, "RangedAttack");
        Mob(At(3));
        Mob(At(4));
        Mob(At(5));
        report.beamFour = Direct(victim, attack, "RangedAttack");
        EqualTo(report.beamFour * 8.5 / 8, report.beamOne, "W beam scales the flat bonus in its own pulse");

        foreach (var order in Orders(new[] { Focus, "double_core" }))
        {
            Reset(order);
            victim = Mob(At(2));
            Call(attack, "RangedAttack");
            var shots = UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
            Check(shots.Length == 2, "double-core volley has two projectiles");
            Mob(At(3));
            Mob(At(4));
            Mob(At(5));
            foreach (var s in shots)
                EqualTo(8.5f * .7f, Impact(s, victim),
                        "double core scales the 8.5 launch value to 70 percent per shot");
        }
    }

    private static IEnumerator Cases(PlayerController owner)
    {
        Begin(owner);
        Reset();
        float naturalPower = Power;
        var rb = owner.GetComponent<Rigidbody>();
        rb.constraints = RigidbodyConstraints.FreezeAll;
        owner.SpawnAt(Origin);
        rb.position = Origin;
        owner.FaceDirection(PlayerController.Direction.Up);
        owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 8);
        owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackSpeed, 1);
        Time.captureDeltaTime = .0625f;
        BoundaryAndTiming();
        OtherAttacks();
        owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, naturalPower);
        foreach (var order in Orders(SlotItems))
        {
            Reset(order);
            var victim = Mob(At(2));
            var boss = Boss(8);
            Prime();
            EqualTo(naturalPower + .6, Power, "079 attack after three kills");
            EqualTo(.60, attack.ReadBasicAttackDisplay().RangedInterval, "082 boss inside 9m and outside 6m");
            Health(victim, 60);
            EqualTo((Power + .5f) * 1.25f, W(victim), "079 then solo 083 then 081 at exactly 60 percent");
            EqualTo(Power + .5f, W(victim), "next hit below 60 percent");
            Position(boss, At(6));
            Health(victim, 60);
            EqualTo((Power + .25f) * 1.25f, W(victim), "boss enters 6m and counts toward 083");
            Position(boss, At(10));
            EqualTo(.75, attack.ReadBasicAttackDisplay().RangedInterval, "082 ends while solo 083 remains");
            Health(victim, 59);
            EqualTo(Power + .5f, W(victim), "independent 82 and 83 radii");
            report.combatOrders++;

            double until = Time.timeAsDouble + 1.5;
            while (Time.timeAsDouble < until - .000001)
                yield return null;
            EqualTo(3.5, MacroState.macrophageSecondsRemaining, "partial 079 timer before save");
            Save();
            var adds = new[] { Mob(At(3)), Mob(At(4)), Mob(At(5)) };
            Load();
            Check(inv.AcquiredItems.Select(i => i.ItemId).SequenceEqual(order), "restore acquisition order");
            Check(MacroState.macrophageStacks == 3, "079 stacks restored");
            EqualTo(3.5, MacroState.macrophageSecondsRemaining, "079 remaining time restored");
            Health(victim, 59);
            EqualTo(Power, W(victim), "saved solo, first W after load sees four");
            Save();
            foreach (var e in adds)
                e.gameObject.SetActive(false);
            Load();
            Health(victim, 59);
            EqualTo(Power + .5f, W(victim), "saved crowded, loaded solo");
            Load();
            Health(victim, 59);
            EqualTo(Power + .5f, W(victim), "repeat restore never duplicates 083");
            report.saveOrders++;
            report.orders.Add(string.Join("/", order));
        }
        Reset(SlotItems);
        Prime();
        var wait = Time.timeAsDouble + 1.5;
        while (Time.timeAsDouble < wait - .000001)
            yield return null;
        for (int i = 1; i <= 4; i++)
            Mob(At(i));
        EqualTo(Power, attack.ReadBasicAttackDisplay().RangedDamage, "crowded at cold fixture save");
        report.savedSeconds = MacroState.macrophageSecondsRemaining;
        Save();
    }

    private static IEnumerator Cold(PlayerController owner)
    {
        Begin(owner);
        Check(inv.AcquiredItems.Select(x => x.ItemId).SequenceEqual(SlotItems),
              "fresh process restored acquisition order");
        report.restoredStacks = MacroState.macrophageStacks;
        report.restoredSeconds = MacroState.macrophageSecondsRemaining;
        Check(report.restoredStacks == 3 && report.restoredSeconds > 3 && report.restoredSeconds <= 3.501,
              "079 partial buff survived restart");
        var victim = Mob(At(1));
        Health(victim, 59);
        report.coldOne = W(victim);
        EqualTo(Power + .5, report.coldOne, "crowded save starts solo after cold Continue");
        Mob(At(2));
        Mob(At(3));
        Mob(At(4));
        report.coldFour = W(victim);
        EqualTo(Power, report.coldFour, "newly arrived crowd immediately ends focus");
        yield break;
    }
}
}
