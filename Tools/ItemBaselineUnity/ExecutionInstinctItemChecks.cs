using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEditor;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;
namespace NecrocisEditor
{
public static class ExecutionInstinctItemChecks
{
    private const string Id = "execution_instinct", Macro = "macrophage", Heart = "heart_sniper",
                         Focus = "focused_nerve";
    [Serializable]
    private sealed class Report : HubItemReport
    {
        public int rolls, successes, combatOrders, resonanceOrders;
        public float threshold, chance, bossScale;
        public List<string> orders = new List<string>();
    }
    private static Report report;
    private static int win, miss;
    public static void Run()
    {
        report = new Report();
        HubItemPlayMode.Run("executionItem", report, Cases);
    }
    internal static int SeedFor(bool success)
    {
        var saved = UnityEngine.Random.state;
        try
        {
            for (int seed = 1; seed < 100000; seed++)
            {
                UnityEngine.Random.InitState(seed);
                bool fits = true;
                for (int i = 0; i < 4; i++)
                    fits &= (UnityEngine.Random.value < .2f) == success;
                if (fits)
                    return seed;
            }
            throw new InvalidOperationException("no suitable sample");
        }
        finally
        {
            UnityEngine.Random.state = saved;
        }
    }
    private static EnemyController Mob(int hp, float x = 2, string kind = "ordinary", Vector3 offset = default)
    {
        var p = player.transform.position + (offset == default ? Vector3.right * x : offset);
        var e = Enemy(p);
        if (kind == "tierBoss" || kind == "namedNormal" || kind == "roleBoss")
        {
            var defs = AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>(
                "Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset");
            var def = kind == "tierBoss" ? AssetDatabase.LoadAssetAtPath<MonsterDefinition>(
                                               "Assets/_Project/Data/MonsterBalance/Definitions/boss.intestine.asset")
                                         : defs.GetEnemySpawnRules().First(r => r.name == "BCell").monsterDefinition;
            var lib = Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
            var bal =
                new MonsterBalanceRuntime(def, lib.difficultyCatalog.Get(GameDifficulty.Normal), lib.progression, 0);
            var rule = new EnemySpawnRuleConfig { name = "verification", monsterDefinition = def,
                                                  enableContactDamage = false };
            e.ConfigureWithContext(
                null, rule, p, p,
                new EnemySpawnContext(bal, null,
                                      kind == "roleBoss" ? EnemyEncounterRole.Boss : EnemyEncounterRole.Field));
            e.SetAiSuppressed(true);
            e.name = kind == "namedNormal" ? "BCell_MidBoss" : "unmarked";
        }
        if (kind == "oldElite")
            e.Config.isElite = true;
        if (kind == "oldBoss")
            e.name = "Legacy_MidBoss";
        e.SuppressExperienceReward = true;
        e.Stats.SetBaseStat(CharacterStatType.MaxHealth, 100, true);
        e.Stats.SetCurrentHealth(hp);
        return e;
    }
    private static Projectile Fire()
    {
        Call(attack, "RangedAttack");
        return UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Single();
    }
    internal static Gate Trace(EnemyController e, Action hit, int seed,
                               DamageBlockReason block = DamageBlockReason.None)
    {
        var gate = new Gate { Block = block };
        gate.Callback = source =>
        {
            if (gate.Hits.Count == 1)
                UnityEngine.Random.InitState(seed);
        };
        using (e.BindDamageGate(gate)) hit();
        return gate;
    }
    private static Gate W(EnemyController e, bool success = true,
                          DamageBlockReason block = DamageBlockReason.None) => Trace(e, () => Hit(Fire(), e),
                                                                                     success ? win : miss, block);
    private static bool From84(HealthEffectSource source) => source.EffectId.Contains("item/" + Id + "/");
    private static void Hits(Gate gate, string label, params float[] damage)
    {
        Check(gate.Hits.Count == damage.Length, label + " contact count " + gate.Hits.Count);
        for (int i = 0; i < damage.Length; i++)
            Equal(damage[i], gate.Hits[i].damage, label + " hit " + (i + 1));
        if (damage.Length > 1)
            Check(From84(gate.Hits[1].source), label + " secondary source is 084");
    }
    private static void Boundaries()
    {
        Reset(Id);
        report.threshold = Get<float>(effects, "executionInstinctHealthThreshold");
        report.chance = Get<float>(effects, "executionInstinctChance");
        report.bossScale = Get<float>(effects, "executionInstinctBossDamageMultiplier");
        Equal(.1f, report.threshold, "threshold");
        Equal(.2f, report.chance, "chance");
        Equal(1.5f, report.bossScale, "boss multiplier");
        foreach (int max in new[] { 10, 50, 100, 1000 })
        {
            int border = max / 10;
            for (int offset = -1; offset <= 1; offset++)
            {
                if (border + offset <= 0)
                    continue;
                var e = Mob(1);
                e.Stats.SetBaseStat(CharacterStatType.MaxHealth, max, true);
                e.Stats.SetCurrentHealth(border + offset + 4);
                var g = W(e);
                if (offset < 0)
                    Hits(g, "below " + max, 4, border + offset);
                else
                    Hits(g, "at/above " + max, 4);
                e.gameObject.SetActive(false);
            }
        }
        var failed = Mob(13);
        Hits(W(failed, false), "failed sample", 4);
        Equal(9, failed.Stats.CurrentHealth, "failed draw keeps target");
        var k = Mob(4);
        Hits(W(k), "base hit already lethal", 4);
        foreach (var kind in new[] { "oldElite", "oldBoss", "tierBoss", "roleBoss", "namedNormal" })
        {
            var e = Mob(13, kind: kind);
            var g = W(e);
            bool protectedTarget = kind != "namedNormal";
            Hits(g, kind, 4, protectedTarget ? 2 : 9);
            Check(g.Hits[1].source.EffectId.EndsWith(protectedTarget ? "/bonus" : "/execution"), "84 branch " + kind);
            Equal(protectedTarget ? 7 : 0, e.Stats.CurrentHealth, "end HP " + kind);
        }
        foreach (var block in new[] { DamageBlockReason.Immune, DamageBlockReason.Reflected, DamageBlockReason.Absorbed,
                                      DamageBlockReason.Invincible })
        {
            var e = Mob(9);
            Hits(W(e, true, block), block.ToString(), 4);
            Equal(9, e.Stats.CurrentHealth, "blocked W preserves HP");
        }
        var elite = Mob(9, kind: "oldElite");
        var fractional = Trace(elite, () => Inflict(elite, .5f), win);
        Hits(fractional, "accepted fractional hit at low HP", .5f, .25f);
        Equal(9, elite.Stats.CurrentHealth, "fractional ledgers preserve integer HP");
        var flying = Fire();
        Check(inv.RemoveItem(Id), "remove 84 during flight");
        var plain = Mob(13);
        Hits(Trace(plain, () => Hit(flying, plain), win), "84 absent at impact", 4);
        flying = Fire();
        Acquire(Id);
        var fresh = Mob(13);
        Hits(Trace(fresh, () => Hit(flying, fresh), win), "84 acquired before impact", 4, 9);
    }
    private static void Probability()
    {
        Reset(Id);
        var e = Mob(9, kind: "oldElite");
        for (int seed = 0; seed < 1024; seed++)
        {
            e.Stats.SetCurrentHealth(9);
            UnityEngine.Random.InitState(seed);
            var state = UnityEngine.Random.state;
            float roll = UnityEngine.Random.value;
            UnityEngine.Random.state = state;
            effects.TryApplyPostDamageExecutionInstinct(e, 4, new DamageResult(true, 4), e.SpawnGeneration);
            bool fired = e.Stats.CurrentHealth < 9;
            Check(fired == (roll < .2f), "seed " + seed + " roll " + roll + " proc " + fired);
            report.rolls++;
            if (fired)
                report.successes++;
        }
        foreach (var mode in new[] { "blocked", "equal", "stale", "inactive", "zero" })
        {
            e.Stats.SetCurrentHealth(mode == "equal" ? 10 : 9);
            if (mode == "inactive")
                e.gameObject.SetActive(false);
            UnityEngine.Random.InitState(win);
            var s = UnityEngine.Random.state;
            float first = UnityEngine.Random.value;
            UnityEngine.Random.state = s;
            effects.TryApplyPostDamageExecutionInstinct(
                e, mode == "zero" ? 0 : 4,
                new DamageResult(true, 0, mode == "blocked" ? DamageBlockReason.Immune : DamageBlockReason.None),
                mode == "stale" ? e.SpawnGeneration + 1 : e.SpawnGeneration);
            Check(UnityEngine.Random.value == first, "no roll consumed on " + mode);
            if (mode == "inactive")
                e = Mob(9, kind: "oldElite");
        }
    }
    private static void ResonanceOrders()
    {
        player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 10);
        foreach (var order in Orders(new[] { Id, "bio_resonance", Heart }))
        {
            Reset(order);
            var elite = Mob(100, kind: "oldElite");
            elite.Stats.SetBaseStat(CharacterStatType.MaxHealth, 1000, true);
            elite.Stats.SetCurrentHealth(120);
            Hits(W(elite), "058 first contact", 10);
            Equal(110, elite.Stats.CurrentHealth, "over 10 percent, no roll");
            Hits(W(elite), "058 second contact crosses ten percent, then 084 uses the adjusted hit", 11, 5.5f);
            Equal(94, elite.Stats.CurrentHealth, "084 fractional boss bonus on 11");
            Hits(W(elite, false), "084 secondary contact did not build another resonance stack", 12);
            report.resonanceOrders++;
        }
        player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 4);
    }
    private static void Origins()
    {
        Reset(Id);
        var melee = Mob(13, offset: Vector3.forward * PlayerCombatCalculator.GetBasicAttackRange(
                                                          Get<float>(attack, "meleeAttackOffset"), player.Stats));
        Hits(Trace(melee, () => Call(attack, "MeleeAttack"), win), "melee crosses threshold", 4, 9);
        Reset(Id, "beam_organ");
        var beam = Mob(10, offset: Vector3.forward * 2);
        Hits(Trace(beam, () => Call(attack, "RangedAttack"), win), "beam pulse", 1, 9);
        Reset(Id);
        var split = Mob(13);
        Hits(Trace(split,
                   () => Hit(Shot(split.transform.position, Vector3.right, 4, Projectile.SpawnKind.SplitChild), split),
                   win),
             "split child", 4, 9);
        Reset(Id, "explosive_blood_cell");
        var primary = Mob(100, offset: Vector3.forward * 2);
        var splash = Mob(10, offset: Vector3.forward * 2 + Vector3.right * .8f);
        var geo = Trace(splash, () => Hit(Fire(), primary), win);
        Check(geo.Hits.Count == 2 && From84(geo.Hits[1].source) && splash.IsDead,
              "explosive blood cell splash procs once");
        Reset(Id, "overheated_organ");
        var hot = Mob(10, x: 1);
        var burn = Trace(hot, () => Call(effects, "TriggerOverheatExplosion", 2f), win);
        Check(burn.Hits.Count == 2 && From84(burn.Hits[1].source) && hot.IsDead, "052 overheat explosion procs once");
        var immune = Mob(8, x: 1);
        var blocked = Trace(immune, () => Call(effects, "TriggerOverheatExplosion", 2f), win, DamageBlockReason.Immune);
        Check(blocked.Hits.Count == 1 && immune.Stats.CurrentHealth == 8, "blocked explosion cannot proc");
        Reset(Id, "organ_tentacle");
        var t = Mob(10, x: 1);
        var timed = Get<object>(effects, "timed");
        Set(Get<object>(timed, "tentacleClock"), "nextStrike", Time.timeAsDouble);
        var tg = Trace(t, () => Call(effects, "UpdateTentacleAutoAttack"), win);
        Check(tg.Hits.Count == 2 && From84(tg.Hits[1].source) && t.IsDead, "054 strike procs once");
        Reset(Id);
        var warrior = Mob(13, offset: Vector3.forward * 1.2f);
        var g = Trace(warrior,
                      () => Call(player.GetComponent<PlayerClassSkillController>(), "ExecuteWarriorSkill1Cleave"), win);
        Check(g.Hits.Count == 1 && warrior.Stats.CurrentHealth < 10 && !warrior.IsDead, "E direct attack excluded");
        var ally = Mob(13);
        Hits(Trace(ally,
                   () => ally.TakeCompanionDamage(4, effects.GetItemHealthEffectSource("infected_host", "strike")),
                   win),
             "companion damage excluded", 4);
    }
    private static IEnumerator ClassSkills(PlayerController owner)
    {
        var skills = owner.GetComponent<PlayerClassSkillController>();
        Set(skills, "enemyMask", (LayerMask)(~0));
        HeartSniperItemChecks.ConfigureSkill(skills, "warriorSkill1", "range", 10f);
        HeartSniperItemChecks.ConfigureSkill(skills, "warriorSkill2", "searchRange", .01f);
        HeartSniperItemChecks.ConfigureSkill(skills, "mageSkill1", "radius", 10f);
        HeartSniperItemChecks.ConfigureSkill(skills, "mageSkill2", "detonationDelay", .1f);
        HeartSniperItemChecks.ConfigureSkill(skills, "archerSkill2", "aimDuration", 0f);
        foreach (var key in new[] { "warrior/E", "warrior/R", "mage/E", "mage/R", "archer/E", "archer/R" })
        {
            Reset(Id);
            owner.SpawnAt(Origin);
            owner.GetComponent<Rigidbody>().position = Origin;
            owner.FaceDirection(PlayerController.Direction.Up);
            var victim = Mob(90, offset: Vector3.forward * 2);
            victim.Stats.SetBaseStat(CharacterStatType.MaxHealth, 1000, true);
            victim.Stats.SetCurrentHealth(90);
            var g = new Gate();
            g.Callback =
                _ => UnityEngine.Random.InitState(win);
            using (victim.BindDamageGate(g))
            {
                var cast = HeartSniperItemChecks.Cast(skills, key, victim);
                while (cast.MoveNext())
                    yield return cast.Current;
                if (key == "archer/E" || key == "warrior/E")
                    yield return new WaitForSeconds(1.25f);
            }
            Check(g.Hits.Count > 0 && g.Hits.All(h => !From84(h.source)) && !victim.IsDead &&
                      victim.Stats.CurrentHealth < 90,
                  "live class attack does not invoke 084: " + key);
            if (key == "archer/E" || key == "warrior/E")
                Check(g.Hits.Select(h => h.source).Distinct().Count() > 1,
                      "class damage-over-time also reached " + key);
        }
    }
    private static IEnumerator KillInteractions()
    {
        Reset(Id, "electric_neural_network", "infection_transference", Macro, "gluttonous_organ");
        var donor = Mob(13, x: 1);
        var witness = Mob(9, x: 2);
        var log = new Gate();
        log.Callback =
            _ => UnityEngine.Random.InitState(win);
        using (witness.BindDamageGate(log))
        {
            Hits(W(donor), "eligible 084 execution", 4, 9);
            Equal(8, witness.Stats.CurrentHealth, "077 deals exactly one, cannot execute");
            Check(witness.StatusEffects.IsPoisoned, "078 on living witness");
            double until = Time.timeAsDouble + 3.25;
            while (Time.timeAsDouble < until)
                yield return null;
        }
        Check(log.Hits.Count == 4 && log.Hits.All(h => !From84(h.source)),
              "one electric hit and three infection ticks, no 084");
        Equal(7, witness.Stats.CurrentHealth, "infection fractions settle separately from chain");
        Check(inv.CaptureSavedItems().Single(i => i.itemId == Macro).macrophageStacks == 1,
              "one 079 stack for 084 kill");
    }
    private static IEnumerator Cases(PlayerController owner)
    {
        Begin(owner);
        Reset();
        owner.SpawnAt(Origin);
        var rb = owner.GetComponent<Rigidbody>();
        rb.constraints = RigidbodyConstraints.FreezeAll;
        rb.position = Origin;
        owner.FaceDirection(PlayerController.Direction.Up);
        owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 4);
        Time.captureDeltaTime = .0625f;
        var original = UnityEngine.Random.state;
        try
        {
            win = SeedFor(true);
            miss = SeedFor(false);
            Boundaries();
            ResonanceOrders();
            Probability();
            Origins();
            var allSkills = ClassSkills(owner);
            while (allSkills.MoveNext())
                yield return allSkills.Current;
            var cases = KillInteractions();
            while (cases.MoveNext())
                yield return cases.Current;
            owner.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 42);
            foreach (var order in Orders(new[] { Id, Macro, Heart, Focus }))
            {
                Reset(order);
                for (int i = 0; i < 3; i++)
                {
                    var feed = Mob(1, x: 18 + i * 2);
                    feed.TakeDamage(1, owner.GetHealthEffectSource("basic/melee"));
                }
                Equal(42.6f, owner.Stats.AttackPower, "79 at three stacks");
                var victim = Mob(60);
                Hits(W(victim), "79 then 83 then 81 then 84", 53.875f, 7);
                Check(inv.CaptureSavedItems().Single(i => i.itemId == Macro).macrophageStacks == 4,
                      "execution is one effective kill");
                var next = Mob(59);
                Hits(W(next), "below 81 threshold, above 84 threshold after W", 43.3f);
                report.orders.Add(string.Join("/", order));
                report.combatOrders++;
            }
        }
        finally
        {
            UnityEngine.Random.state = original;
        }
    }
}
}
