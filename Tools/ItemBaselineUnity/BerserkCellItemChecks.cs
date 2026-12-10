using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
public static class BerserkCellItemChecks
{
    const string Id = "berserk_cell", Flow = "bloodflow_acceleration", Macro = "macrophage", Speed = "gluttonous_organ";
    static readonly string[] ColdOrder = { Id, Macro, Flow, Speed };
    [Serializable]
    sealed class Report : HubItemReport
    {
        public List<string> orders = new List<string>();
        public int slotOrders;
        public float combinedW, combinedQ, hit;
        public double savedRemaining, coldRemaining, loadedMacro, loadedSpeed;
    }
    static Report r;
    static SavedItemStateData Row(string id) => inv.CaptureSavedItems().Single(x => x.itemId == id);
    static double Left => Row(Id).berserkCellSecondsRemaining;
    static void Near(double expected, double actual, string why,
                     double tolerance = .0006) => Check(Math.Abs(expected - actual) < tolerance,
                                                        why + " expected=" + expected + " actual=" + actual);
    static void StartBoss(BiomeType? region) => WorldProgressBindings.Encounters.BeginBossCombat(region);
    static void Fresh(params string[] order)
    {
        Reset();
        Check(SaveService.TryBeginNewGame(GameDifficulty.Normal, out var why), "fresh isolated Normal run " + why);
        Check(SaveService.TryRestorePendingSession(out _, out why), "restore new Normal state " + why);
        Begin(player);
        Time.captureDeltaTime = .0625f;
        Reset(order);
        player.SpawnAt(Origin);
    }
    static EnemyController Target(float x, bool boss = false)
    {
        var e = Enemy(player.transform.position + Vector3.right * x);
        e.SuppressExperienceReward = true;
        if (boss)
            e.name = "sample_MidBoss";
        return e;
    }
    static void Prime()
    {
        for (int i = 0; i < 3; i++)
        {
            var e = Target(24 + i * 3);
            e.TakeDamage(e.Stats.CurrentHealth, player.GetHealthEffectSource("basic/melee"));
        }
        Check(Row(Macro).macrophageStacks == 3 && Row(Speed).gluttonousOrganStacks == 3,
              "both kill buffs have three stacks");
    }
    static float W(EnemyController e)
    {
        var gate = new Gate();
        using (e.BindDamageGate(gate))
        {
            Call(attack, "RangedAttack");
            Hit(UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Single(), e);
        }
        Check(gate.Hits.Count == 1, "one actual W impact");
        return gate.Hits[0].damage;
    }
    static void Period(float q, float w, string label)
    {
        var s = attack.ReadBasicAttackDisplay();
        Near(q, s.MeleeInterval, label + " Q");
        Near(w, s.RangedInterval, label + " W");
    }
    static void Save() => Check(SaveService.TrySaveActiveRun(out var why), "write real slot " + why);
    static void Load()
    {
        SaveService.UseStorageRootForTests(r.saveRoot);
        Check(SaveService.TryContinue(GameDifficulty.Normal, out var why) &&
                  SaveService.TryRestorePendingSession(out _, out why),
              "restore from real slot " + why);
    }
    static IEnumerator Wait(double duration)
    {
        double end = Time.timeAsDouble + duration;
        while (Time.timeAsDouble < end - .000001)
            yield return null;
    }
    public static void Run()
    {
        r = new Report();
        HubItemPlayMode.Run("berserkItem", r, Cases);
    }
    public static void Continue()
    {
        r = new Report();
        var args = Environment.GetCommandLineArgs();
        HubItemPlayMode.Run(args.Contains("-legacyBerserk") ? "berserkLegacy" : "berserkCold", r, Cold,
                            continueFrom: args[Array.IndexOf(args, "-berserkSave") + 1]);
    }
    static IEnumerator Cases(PlayerController owner)
    {
        Begin(owner);
        Time.captureDeltaTime = .0625f;
        foreach (var order in Orders(ColdOrder))
        {
            Fresh(order);
            float power = owner.Stats.AttackPower, move = owner.MoveSpeed;
            var boss = Target(4, true);
            Period(.44f, .6f, "only 082 active near boss before entry");
            Near(0, Left, "no proximity proc");
            StartBoss(BiomeType.Intestine);
            Near(15, Left, "085 starts once");
            // The encounter start itself saves the award and its timer in the same disk snapshot.
            Load();
            Near(15, Left, "automatic start save contains full pending time");
            Prime();
            var s = attack.ReadBasicAttackDisplay();
            r.combinedQ = s.MeleeInterval;
            r.combinedW = s.RangedInterval;
            r.hit = W(boss);
            Near(power + 1.1, r.hit, "079 and 085 increase W damage");
            Near(move + 2, owner.MoveSpeed, "080 and 085 increase move speed");
            Period(.352f, .48f, "082 times 085");
            double until = Time.timeAsDouble + 1.5;
            while (Time.timeAsDouble < until - .000001)
                yield return null;
            StartBoss(BiomeType.Intestine);
            Near(13.5, Left, "repeat entry keeps deadline");
            Save();
            boss.gameObject.SetActive(false);
            Load();
            Load();
            Check(inv.AcquiredItems.Select(x => x.ItemId).SequenceEqual(order),
                  "exact order survives two disk restores");
            Near(13.5, Left, "saved remaining duration");
            Near(3.5, Row(Macro).macrophageSecondsRemaining, "079 restored independently");
            Near(1.5, Row(Speed).gluttonousOrganSecondsRemaining, "080 restored independently");
            Near(power + 1.1, owner.Stats.AttackPower, "no double stat application on restore");
            Near(move + 2, owner.MoveSpeed, "no double movement on restore");
            Period(.44f, .6f, "082 reevaluates on load");
            StartBoss(BiomeType.Intestine);
            Near(13.5, Left, "used encounter restored");
            Check(inv.RemoveItem(Id), "remove active 085");
            Near(power + .6, owner.Stats.AttackPower, "remove only 085");
            Acquire(Id);
            Near(0, Left, "reacquire during encounter cannot restart");
            StartBoss(BiomeType.Intestine);
            Near(0, Left, "old fight remains consumed");
            StartBoss(BiomeType.Liver);
            Near(15, Left, "new encounter starts fresh");
            r.orders.Add(string.Join("/", order));
            r.slotOrders++;
        }
        Fresh();
        StartBoss(BiomeType.Lung);
        Acquire(Id);
        StartBoss(BiomeType.Lung);
        Near(0, Left, "late pickup after start, including empty inventory");
        Save();
        Load();
        StartBoss(BiomeType.Lung);
        Near(0, Left, "late pickup plus continue has no proc");
        StartBoss(BiomeType.Stomach);
        Near(15, Left, "next fight after late pickup");
        var originalScale = Time.timeScale;
        try
        {
            Time.timeScale = 0;
            for (int i = 0; i < 6; i++)
                yield return null;
            Near(15, Left, "paused game consumes no time");
        }
        finally
        {
            Time.timeScale = originalScale;
        }
        var wait = Wait(15);
        while (wait.MoveNext())
            yield return wait.Current;
        yield return null;
        Near(0, Left, "expires once");
        Near(1, owner.Stats.AttackPower, "attack baseline after deadline");
        Period(.55f, .75f, "normal after deadline");
        StartBoss(BiomeType.Stomach);
        Near(0, Left, "expired fight cannot refresh");
        Fresh(Id);
        SaveService.TryUseBerserkEncounter("region.Intestine.legacy-visit");
        Save();
        Load();
        StartBoss(BiomeType.Intestine);
        Near(0, Left, "legacy visit key prevents duplicate start");
        StartBoss(BiomeType.Liver);
        Near(15, Left, "legacy record does not consume other regions");

        Fresh(Id);
        effects.RestorePersistentItemStates(
            new[] { new SavedItemStateData { itemId = Id, berserkCellSecondsRemaining = 7 } });
        Near(7, Left, "direct item-state restore applies saved time");
        effects.RestorePersistentItemStates(
            new[] { new SavedItemStateData { itemId = Id, berserkCellSecondsRemaining = 70 } });
        Near(15, Left, "oversized remaining time clamps to one duration");
        effects.RestorePersistentItemStates(new[] { new SavedItemStateData { itemId = Id } });
        Near(0, Left, "old item-only state removes stale buff");
        Fresh(ColdOrder);
        StartBoss(BiomeType.Intestine);
        wait = Wait(2);
        while (wait.MoveNext())
            yield return wait.Current;
        Prime();
        wait = Wait(1);
        while (wait.MoveNext())
            yield return wait.Current;
        r.savedRemaining = Left;
        Near(12, Left, "cold fixture has twelve seconds left");
        Save();
    }
    static IEnumerator Cold(PlayerController owner)
    {
        Begin(owner);
        Time.captureDeltaTime = .0625f;
        Check(inv.AcquiredItems.Select(x => x.ItemId).SequenceEqual(ColdOrder), "new process keeps acquisition order");
        if (Environment.GetCommandLineArgs().Contains("-legacyBerserk"))
        {
            Near(0, Left, "older slot without a timer restores 085 inactive");
            StartBoss(BiomeType.Intestine);
            Near(0, Left, "old visit key prevents replay after restart");
            StartBoss(BiomeType.Liver);
            Near(15, Left, "fresh regional fight works with older slot");
            yield break;
        }
        r.coldRemaining = Left;
        r.loadedMacro = Row(Macro).macrophageSecondsRemaining;
        r.loadedSpeed = Row(Speed).gluttonousOrganSecondsRemaining;
        Check(Left > 11.5 && Left <= 12.001, "new process retains only remaining seconds");
        Near(Left - 8, r.loadedMacro, "079 independent timer");
        Near(Left - 10, r.loadedSpeed, "080 independent timer");
        Check(Row(Macro).macrophageStacks == 3 && Row(Speed).gluttonousOrganStacks == 3, "restored 079 and 080 stacks");
        var lone = Target(3);
        Near(2.1, W(lone), "first W after restart with 079 and 085");
        var before = Left;
        StartBoss(BiomeType.Intestine);
        Near(before, Left, "repeat same encounter after restart");
        var wait = Wait(4.125);
        while (wait.MoveNext())
            yield return wait.Current;
        Near(1.5, owner.Stats.AttackPower, "085 persists after other two buffs expire");
        Near(10.5, owner.MoveSpeed, "only berserk move remains");
        wait = Wait(8.125);
        while (wait.MoveNext())
            yield return wait.Current;
        Near(0, Left, "resumed buff expires");
        Near(1, W(lone), "damage after expiry in a fresh process");
        StartBoss(BiomeType.Intestine);
        Near(0, Left, "after expiry same encounter cannot restart");
        StartBoss(null);
        Near(15, Left, "different final encounter grants new window");
    }
}
}
