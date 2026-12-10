using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class BloodflowAccelerationItemChecks
    {
        private const string Flow = "bloodflow_acceleration", Pressure = "blood_pressure_burst",
                             Heat = "overheated_organ";
        private const string Spasm = "muscle_spasm", Swift = "swift_cell", Heart = "heart_sniper", Macro = "macrophage";
        private static readonly string[] ColdOrder = { Heart, Flow, Swift, Macro };
        [Serializable]
        private sealed class Report : HubItemReport
        {
            public int combatOrders, slotOrders;
            public float baselineQ, baselineW, nearQ, nearW, beamOutside, beamInside, skillOutside, skillInside;
            public double entryGap, exitGap, saved79Seconds, resumed79Seconds;
            public List<string> restoredOrders = new List<string>();
        }

        private static Report report;
        private static MonsterDefinition bossDef, eliteDef, normalDef;
        private static MonsterBalanceCatalog catalog;
        private static CharacterStats Stats => player.Stats.RuntimeStats;
        private static double Now => Time.timeAsDouble;
        private static void Near(double expected, double actual, string why,
                                 double slack = .0003) => Check(Math.Abs(expected - actual) < slack,
                                                                why + " expected=" + expected + " actual=" + actual);
        private static void Period(float speed, string why, bool spasm = false, bool beam = false)
        {
            var view = attack.ReadBasicAttackDisplay();
            Near(.55f / (speed * (spasm ? .8f : 1f)), view.MeleeInterval, why + " Q");
            Near(.75f / speed / (beam ? 3f : 1f), view.RangedInterval, why + " W");
        }
        private static void Catalog()
        {
            var spawn = AssetDatabase.LoadAssetAtPath<EnemySpawnConfig>(
                "Assets/_Project/Data/BiomeConfigs/IntestineEnemySpawnConfig.asset");
            normalDef = spawn.GetEnemySpawnRules().First(x => x.name == "BCell").monsterDefinition;
            eliteDef = AssetDatabase
                           .LoadAssetAtPath<BiomeEliteSpawnConfig>(
                               "Assets/_Project/Data/BiomeElites/IntestineBiomeEliteSpawnConfig.asset")
                           .monsters.First()
                           .monsterDefinition;
            bossDef = AssetDatabase.LoadAssetAtPath<MonsterDefinition>(
                "Assets/_Project/Data/MonsterBalance/Definitions/boss.intestine.asset");
            catalog = Resources.Load<MonsterBalanceCatalog>("Balance/MonsterBalanceCatalog");
        }
        private static EnemySpawnContext Context(MonsterDefinition def, EnemyEncounterRole role) =>
            new EnemySpawnContext(def != null
                                      ? new MonsterBalanceRuntime(def,
                                                                  catalog.difficultyCatalog.Get(GameDifficulty.Normal),
                                                                  catalog.progression, 0)
                                      : null,
                                  null, role);
        private static EnemyController Mob(float x, MonsterDefinition def = null,
                                           EnemyEncounterRole role = EnemyEncounterRole.Field,
                                           string label = "082 target", bool legacyElite = false)
        {
            var p = player.transform.position + Vector3.right * x;
            var obj = new GameObject(label);
            fixtures.Add(obj);
            var e = obj.AddComponent<EnemyController>();
            var rule = new EnemySpawnRuleConfig {
                name = label,  monsterDefinition = def, isElite = legacyElite,      maxHealth = 100,
                moveSpeed = 0, attackDamage = 0,        enableContactDamage = false
            };
            e.ConfigureWithContext(null, rule, p, p, Context(def, role));
            e.SetAiSuppressed(true);
            var mover = e.GetComponent<GasSacElitePattern>();
            if (mover != null) mover.enabled = false;
            e.SuppressExperienceReward = true;
            e.GetComponent<Rigidbody>().interpolation = RigidbodyInterpolation.None;
            obj.name = label;
            return e;
        }
        private static void Position(EnemyController e, float x, float y = 0)
        {
            var p = player.transform.position + new Vector3(x, y, 0);
            e.SetPositionFromExternalPattern(p);
            e.transform.position = p;
            Physics.SyncTransforms();
        }
        private static void Kill(EnemyController e) => e.TakeDamage(e.Stats.CurrentHealth + 1,
                                                                    player.GetHealthEffectSource("basic/melee"));
        private static SavedItemStateData Buff() => inv.CaptureSavedItems().Single(x => x.itemId == Macro);
        private static IEnumerator Until(double end)
        {
            while (Now < end - .000001)
                yield return null;
        }
        private static void Save() => Check(SaveService.TrySaveActiveRun(out var why),
                                            "write actual Normal slot " + why);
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
            HubItemPlayMode.Run("bloodflowItem", report, Cases);
        }
        public static void Continue()
        {
            report = new Report();
            var args = Environment.GetCommandLineArgs();
            HubItemPlayMode.Run("bloodflowContinue", report, Cold,
                                continueFrom: args[Array.IndexOf(args, "-bloodflowSave") + 1]);
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            Reset();
            Catalog();
            owner.SpawnAt(Origin);
            var rb = owner.GetComponent<Rigidbody>();
            rb.constraints = RigidbodyConstraints.FreezeAll;
            rb.position = Origin;
            owner.FaceDirection(PlayerController.Direction.Up);
            float oldStep = Time.captureDeltaTime;
            Time.captureDeltaTime = .0625f;
            try
            {
                Stats.SetBaseStat(CharacterStatType.AttackSpeed, 1);
                Stats.SetBaseStat(CharacterStatType.MaxHealth, 10, true);
                Reset(Flow);
                Period(1, "empty range");
                report.baselineQ = attack.ReadBasicAttackDisplay().MeleeInterval;
                report.baselineW = attack.ReadBasicAttackDisplay().RangedInterval;
                Check(!inv.TryAcquireItem(Flow, out _), "unique, cannot acquire twice");
                var normal = Mob(1, normalDef, label: "ordinary_MidBoss", legacyElite: true);
                Period(1, "formal Normal supersedes both legacy suffix and legacy elite flag");
                normal.gameObject.AddComponent<IntestineBossPattern>().enabled = false;
                Period(1, "formal normal supersedes pattern fallback");
                var e = Mob(9, eliteDef);
                Period(1.25f, "formal Elite exactly 9m");
                report.nearQ = attack.ReadBasicAttackDisplay().MeleeInterval;
                report.nearW = attack.ReadBasicAttackDisplay().RangedInterval;
                Position(e, 9.01f);
                Period(1, "9.01m outside");
                Position(e, 8.99f, 12);
                Period(1.25f, "8.99m horizontal despite height offset");
                Wall(player.transform.position + Vector3.right * 4, new Vector3(.5f, 30f, 4));
                Period(1.25f, "line of sight not required");
                var shield = new Gate { Block = DamageBlockReason.Immune };
                using (e.BindDamageGate(shield))
                {
                    e.TakeDamage(2, owner.GetHealthEffectSource("basic/melee"));
                    Check(shield.Hits.Count == 1, "real immune gate reached");
                    Period(1.25f, "immune but living elite still qualifies");
                }
                var boss = Mob(3, bossDef);
                Check(!boss.IsBossEncounter && boss.Balance.Current.Tier == MonsterTier.Boss,
                      "standalone authored Boss rank");
                Period(1.25f, "multiple strong targets apply once");
                e.gameObject.SetActive(false);
                Period(1.25f, "formal Boss alone without role or suffix");
                Kill(boss);
                Period(1, "dead boss and inactive elite ignored");
                var roleBoss = Mob(4, normalDef, EnemyEncounterRole.Boss);
                Period(1.25f, "boss encounter role overrides regular rank");
                roleBoss.gameObject.SetActive(false);
                var dataOnly = Mob(2);
                dataOnly.Config.monsterDefinition = bossDef;
                Period(1.25f, "definition without runtime balance supplies tier");
                dataOnly.gameObject.SetActive(false);
                var legacy = Mob(2, label: "Ancient_MidBoss");
                Period(1.25f, "old suffix with no tier");
                legacy.name = "plain";
                Period(1, "unmarked legacy target");
                legacy.gameObject.AddComponent<IntestineBossPattern>().enabled = false;
                Period(1.25f, "old pattern with no tier");
                legacy.gameObject.SetActive(false);
                var oldElite = Mob(2, legacyElite: true);
                Period(1.25f, "legacy elite flag without data");
                oldElite.gameObject.SetActive(false);
                var at = player.transform.position + Vector3.right * 2;
                e.gameObject.SetActive(true);
                e.ConfigureWithContext(null, new EnemySpawnRuleConfig { name="new elite", monsterDefinition=eliteDef },
                    at, at, Context(eliteDef, EnemyEncounterRole.Field));
                Period(1.25f, "reactivated and reconfigured elite lifetime");
                e.ConfigureWithContext(null, new EnemySpawnRuleConfig { name="same actor", monsterDefinition=normalDef },
                    at, at, Context(normalDef, EnemyEncounterRole.Field));
                e.name = "reused_MidBoss";
                e.SetAiSuppressed(true);
                Period(1, "pool reuse with formal normal stops the bonus");
                Reset(Flow);
                var sk = owner.GetComponent<PlayerClassSkillController>();
                report.skillOutside = StartSkillClock(sk, "Skill1");
                Mob(3, eliteDef);
                report.skillInside = StartSkillClock(sk, "Skill1");
                Near(report.skillOutside, report.skillInside, "E cooldown independent");
                Near(report.skillInside, StartSkillClock(sk, "Skill2"), "R uses independent skill cooldown");
                foreach (var order in Orders(new[] { Flow, Swift, Pressure, Spasm, Heat }))
                {
                    Reset(order);
                    owner.HealthComponent.ResetHealth();
                    Stats.SetCurrentHealth(5);
                    var strong = Mob(9, eliteDef);
                    float stat = owner.Stats.AttackSpeed;
                    Near(1.15, stat, "swift cell adds ordinary speed");
                    Period(stat * 1.2f * 1.25f, "50% HP and elite " + string.Join("/", order), spasm: true);
                    for (int i = 0; i < 4; i++)
                        Call(attack, "RangedAttack");
                    Period(stat * 1.2f * 1.25f * 1.24f, "four real 052 attack notifications", spasm: true);
                    Stats.SetCurrentHealth(2);
                    Period(stat * 1.4f * 1.25f * 1.24f, "critical pressure replaces low tier", spasm: true);
                    Position(strong, 9.1f);
                    Period(stat * 1.4f * 1.24f, "only bloodflow multiplier removed on exit", spasm: true);
                    Check(inv.RemoveItem(Flow), "remove 082 while conditions change");
                    Position(strong, 2);
                    Period(stat * 1.4f * 1.24f, "retired 082 cannot reactivate", spasm: true);
                    Acquire(Flow);
                    Period(stat * 1.4f * 1.24f * 1.25f, "reacquired near previously present strong target",
                           spasm: true);
                    report.combatOrders++;
                }
                Reset(Flow);
                owner.HealthComponent.ResetHealth();
                var cadence = InputChecks();
                while (cadence.MoveNext())
                    yield return cadence.Current;

                foreach (var order in Orders(ColdOrder))
                {
                    Reset(order);
                    float basic = Power();
                    var elite = Mob(2, eliteDef);
                    var setup = Prime();
                    while (setup.MoveNext())
                        yield return setup.Current;
                    Save();
                    Position(elite, 9.5f);
                    Load();
                    Check(inv.AcquiredItems.Select(v => v.ItemId).SequenceEqual(order),
                          "restore item acquisition order");
                    float rate = owner.Stats.AttackSpeed;
                    Period(rate, "saved active, loaded outside");
                    Near(basic + .6, Power(), "unchanged independent 79 bonus");
                    Near(3.5, Buff().macrophageSecondsRemaining, "79 time independently restored");
                    Position(elite, 9);
                    Period(rate * 1.25f, "fresh proximity after load");
                    Load();
                    Period(rate * 1.25f, "second restore never doubles conditional speed");
                    Position(elite, 10);
                    Save();
                    Position(elite, 5);
                    Load();
                    Period(rate * 1.25f, "saved outside, loaded inside");
                    var hitTarget = Mob(1);
                    hitTarget.Stats.SetBaseStat(CharacterStatType.MaxHealth, 100, true);
                    hitTarget.Stats.SetCurrentHealth(60);
                    var gate = new Gate();
                    using (hitTarget.BindDamageGate(gate)) Inflict(hitTarget, Power());
                    Near(Power() * 1.25f, gate.Hits.Single().damage, "81 threshold damage orthogonal to 82 speed");
                    report.restoredOrders.Add(string.Join(" / ", order));
                    report.slotOrders++;
                }
                Reset(ColdOrder);
                Mob(2, eliteDef);
                var cold = Prime();
                while (cold.MoveNext())
                    yield return cold.Current;
                Period(owner.Stats.AttackSpeed * 1.25f, "actual disk fixture active before cold restart");
                report.saved79Seconds = Buff().macrophageSecondsRemaining;
                Save();
            }
            finally
            {
                Time.captureDeltaTime = oldStep;
            }
        }
        private static float Power() => player.Stats.AttackPower;
        private static float StartSkillClock(PlayerClassSkillController skills, string slot)
        {
            var method = skills.GetType().GetMethod("TryStartCooldown", Fields);
            var kind = Enum.Parse(method.GetParameters()[3].ParameterType, slot);
            object[] args = { float.NegativeInfinity, 7f, "082 " + slot, kind };
            Check((bool)method.Invoke(skills, args), "native skill cooldown started " + slot);
            return (float)args[0] - Time.time;
        }
        private static IEnumerator Prime()
        {
            for (int i = 0; i < 3; i++)
                Kill(Mob(18 + i * 9, normalDef));
            var wait = Until(Now + 1.5);
            while (wait.MoveNext())
                yield return wait.Current;
            Check(Buff().macrophageStacks == 3, "three saved 79 stacks");
            Near(3.5, Buff().macrophageSecondsRemaining, "partial 79 timer");
        }

        private static IEnumerator InputChecks()
        {
            var original = InputSystem.settings;
            var settings = UnityEngine.Object.Instantiate(original);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = settings;
            var keyboard = InputSystem.AddDevice<Keyboard>("082 input transitions");
            float step = Time.captureDeltaTime;
            try
            {
                Time.captureDeltaTime = .0050001f;
                var elite = Mob(10, eliteDef);
                Set(attack, "lastAttackTime", double.NegativeInfinity);
                var times = new List<double>();
                double last = double.NegativeInfinity;
                for (int n = 0; n < 335; n++)
                {
                    if (n == 128)
                        Position(elite, 8);
                    if (n == 214)
                        Position(elite, 10);
                    InputSystem.QueueStateEvent(keyboard, n % 2 == 0 ? new KeyboardState(Key.W) : new KeyboardState());
                    yield return null;
                    var stamp = Get<double>(attack, "lastAttackTime");
                    if (stamp > last)
                    {
                        times.Add(stamp);
                        last = stamp;
                    }
                }
                Check(times.Count == 3, "three actual W presses accepted around transitions");
                report.entryGap = times[1] - times[0];
                report.exitGap = times[2] - times[1];
                Near(.64, report.entryGap, "entry during cooldown immediately uses shorter deadline", .021);
                Near(.75, report.exitGap, "exit before next shot uses normal deadline", .011);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                Acquire(Beams[1]);
                Set(attack, "lastAttackTime", double.NegativeInfinity);
                Set(attack, "lastBasicAttackEventTime", double.NegativeInfinity);
                var beamTarget = Enemy(player.transform.position + Vector3.forward * 2);
                var log = new Gate();
                using (beamTarget.BindDamageGate(log))
                {
                    foreach (bool near in new[] { false, true })
                    {
                        Position(elite, near ? 9 : 10);
                        Period(near ? 1.25f : 1f, "held W beam display", beam: true);
                        var pulses = new List<double>();
                        int count = log.Hits.Count;
                        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                        double until = Now + 1.65;
                        while (Now < until)
                            yield return null;
                        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                        yield return null;
                        pulses.AddRange(log.Hits.Skip(count).Select(h => h.time));
                        Check(pulses.Count >= 5, "real beam contacts on ordinary target");
                        double average = (pulses.Last() - pulses.First()) / (pulses.Count - 1);
                        Near(near ? .2 : .25, average, "sustained damage pulse period", .006);
                        if (near)
                            report.beamInside = (float)average;
                        else
                            report.beamOutside = (float)average;
                    }
                }
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings = original;
                UnityEngine.Object.Destroy(settings);
                Time.captureDeltaTime = step;
            }
        }
        private static IEnumerator Cold(PlayerController owner)
        {
            Begin(owner);
            Catalog();
            Time.captureDeltaTime = .03125f;
            Check(inv.AcquiredItems.Select(x => x.ItemId).SequenceEqual(ColdOrder), "new process restored exact order");
            report.resumed79Seconds = Buff().macrophageSecondsRemaining;
            Check(Buff().macrophageStacks == 3 && report.resumed79Seconds > 3 && report.resumed79Seconds <= 3.501,
                  "retained 79 companion timer");
            float rate = owner.Stats.AttackSpeed;
            Period(rate, "cold hub has no previous proximity flag");
            var regular = Mob(2, normalDef);
            Period(rate, "cold normal target");
            var boss = Mob(9, bossDef);
            Period(rate * 1.25f, "first eligible new target after Continue");
            Position(boss, 9.01f);
            Period(rate, "leaving disables restored item");
            regular.gameObject.SetActive(false);
            yield break;
        }
    }
}
