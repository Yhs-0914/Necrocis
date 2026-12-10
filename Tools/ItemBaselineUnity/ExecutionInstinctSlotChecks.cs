using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Necrocis;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
public static class ExecutionInstinctSlotChecks
{
    const string Id = "execution_instinct", Macro = "macrophage", Speed = "gluttonous_organ", Focus = "focused_nerve";
    static readonly string[] Ids = { Focus, Macro, Speed, Id };
    [Serializable]
    sealed class Report : HubItemReport
    {
        public List<string> orders = new List<string>();
        public int macroStacks, speedStacks;
        public float firstDamage, executionDamage;
        public double macroSeconds, speedSeconds;
    }
    static Report report;
    public static void Run()
    {
        report = new Report();
        HubItemPlayMode.Run("executionSlots", report, RunSlots);
    }
    public static void Continue()
    {
        report = new Report();
        var args = Environment.GetCommandLineArgs();
        HubItemPlayMode.Run("executionCold", report, Cold,
                            continueFrom: args[Array.IndexOf(args, "-executionSave") + 1]);
    }
    static SavedItemStateData Row(string id) => inv.CaptureSavedItems().Single(x => x.itemId == id);
    static void Save() => Check(SaveService.TrySaveActiveRun(out var why), "write Normal slot " + why);
    static void Load()
    {
        SaveService.UseStorageRootForTests(report.saveRoot);
        Check(SaveService.TryContinue(GameDifficulty.Normal, out var why) &&
                  SaveService.TryRestorePendingSession(out _, out why),
              "restore Normal slot " + why);
    }
    static void Confirm(string[] order, int stacks)
    {
        Check(inv.AcquiredItems.Select(x => x.ItemId).SequenceEqual(order), "exact item order after restore");
        Check(!inv.TryAcquireItem(Id, out _), "84 remains unique");
        Check(Row(Macro).macrophageStacks == stacks && Row(Speed).gluttonousOrganStacks == stacks,
              "two restored buffs at " + stacks + " stacks");
    }
    static void FirstAttacks(PlayerController owner, bool record, int initialStacks)
    {
        var victim = Enemy(owner.transform.position + Vector3.forward * 2);
        var read = attack.ReadBasicAttackDisplay();
        int units = Mathf.FloorToInt(read.RangedDamage);
        victim.SuppressExperienceReward = true;
        victim.Stats.SetBaseStat(CharacterStatType.MaxHealth, 100, true);
        victim.Stats.SetCurrentHealth(10 + units);
        void FireAtTarget()
        {
            Call(attack, "RangedAttack");
            Hit(UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Single(), victim);
        }
        var win = ExecutionInstinctItemChecks.SeedFor(true);
        var one = ExecutionInstinctItemChecks.Trace(victim, FireAtTarget, win);
        Check(one.Hits.Count == 1 && victim.Stats.CurrentHealth == 10,
              "first post-load W ends at exactly ten, no proc");
        var two = ExecutionInstinctItemChecks.Trace(victim, FireAtTarget, win);
        Check(two.Hits.Count == 2 && two.Hits[1].source.EffectId.EndsWith("/execution") && victim.IsDead,
              "next below-threshold W executes once after restore");
        Check(Row(Macro).macrophageStacks == initialStacks + 1 && Row(Speed).gluttonousOrganStacks == Math.Min(4, initialStacks + 1),
              "one kill advances each buff up to its own cap");
        if (record)
        {
            report.firstDamage = one.Hits[0].damage;
            report.executionDamage = two.Hits[1].damage;
        }
    }
    static IEnumerator RunSlots(PlayerController owner)
    {
        Begin(owner);
        owner.SpawnAt(Origin);
        Time.captureDeltaTime = .0625f;
        foreach (var order in Orders(Ids))
        {
            Reset(order);
            for (int n = 0; n < 3; n++)
            {
                var e = Enemy(owner.transform.position + Vector3.right * (10 + n * 2));
                e.SuppressExperienceReward = true;
                e.TakeDamage(e.Stats.CurrentHealth, owner.GetHealthEffectSource("basic/melee"));
            }
            double until = Time.timeAsDouble + 1.0;
            while (Time.timeAsDouble < until - .000001)
                yield return null;
            Save();
            Load();
            Confirm(order, 3);
            Load();
            Confirm(order, 3);
            Check(Math.Abs(Row(Macro).macrophageSecondsRemaining - 4) < .01, "079 restores four remaining seconds");
            Check(Math.Abs(Row(Speed).gluttonousOrganSecondsRemaining - 2) < .01, "080 restores two remaining seconds");
            FirstAttacks(owner, false, 3);
            report.orders.Add(string.Join("/", order));
        }
        // Save after the last verified execution and one second of game time.
        double saveAt = Time.timeAsDouble + 1.0;
        while (Time.timeAsDouble < saveAt - .000001)
            yield return null;
        Save();
        Confirm(Orders(Ids).Last(), 4);
    }
    static IEnumerator Cold(PlayerController owner)
    {
        Begin(owner);
        var last = Orders(Ids).Last();
        Confirm(last, 4);
        report.orders.Add(string.Join("/", last));
        report.macroStacks = Row(Macro).macrophageStacks;
        report.speedStacks = Row(Speed).gluttonousOrganStacks;
        report.macroSeconds = Row(Macro).macrophageSecondsRemaining;
        report.speedSeconds = Row(Speed).gluttonousOrganSecondsRemaining;
        Check(report.macroSeconds > 3.5 && report.macroSeconds <= 4.001 && report.speedSeconds > 1.5 &&
                  report.speedSeconds <= 2.001,
              "partial buff timers survive restart");
        FirstAttacks(owner, true, 4);
        yield break;
    }
}
}
