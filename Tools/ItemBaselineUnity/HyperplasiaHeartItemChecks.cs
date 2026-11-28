using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;
namespace NecrocisEditor
{
    public static class HyperplasiaHeartItemChecks
    {
        private const string Heart = "hyperplasia_heart", Pressure = "blood_pressure_burst", Growth = "forbidden_growth",
                             Nerve = "overclock_nerve", Contract = "blood_contract";
        private static readonly string[] Five = { Heart, Pressure, Growth, Nerve, Contract };
        [Serializable]
        private class Report : HubItemReport
        {
            public int hpPairs, orders, restores, exactContacts;
            public List<string> boundary = new List<string>(), snapshots = new List<string>();
        }
        private static Report r;
        private static CharacterStats Stats => player.Stats.RuntimeStats;
        public static void Run()
        {
            r = new Report();
            HubItemPlayMode.Run("heartItem", r, Cases);
        }
        private static EnemyController Target(float side = 0f)
        {
            var target = Enemy(player.transform.position + Vector3.forward * 1.2f + Vector3.right * side);
            target.SuppressExperienceReward = true;
            return target;
        }
        private static void Start(int maximum, int hp, params string[] ids)
        {
            Reset();
            player.GetComponent<PlayerDamageCoordinator>().BeginLifetime();
            player.HealthComponent.ResetHealth();
            Stats.SetBaseStat(CharacterStatType.AttackPower, 10);
            Stats.SetBaseStat(CharacterStatType.MoveSpeed, 10);
            Stats.SetBaseStat(CharacterStatType.AttackSpeed, 1);
            Stats.SetBaseStat(CharacterStatType.MaxHealth, maximum, true);
            Stats.SetCurrentHealth(hp);
            player.FaceDirection(PlayerController.Direction.Up);
            foreach (string id in ids)
                Acquire(id);
        }
        private static Projectile[] Shots() => UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
        private static void Q() => Call(attack, "MeleeAttack");
        private static void W() => Call(attack, "RangedAttack");
        private static void Land(EnemyController target)
        {
            W();
            Hit(Shots().Single(), target);
        }
        private static double Expected(float power, int hp, int max, bool heart = true) => power + (heart ? 3d * (max - hp) / max : 0d);
        private static void Pair(EnemyController target, double expected, string label)
        {
            var gate = new Gate();
            using (target.BindDamageGate(gate))
            {
                Q();
                Land(target);
            }
            Check(gate.Hits.Count == 2 && gate.Hits[0].source.EffectId.Contains("basic/melee") &&
                      gate.Hits[1].source.EffectId.Contains("basic/ranged") && gate.Hits.All(x => Math.Abs(x.damage - expected) < .00002),
                  label + " physical Q/W damage " + expected.ToString("F5"));
        }
        private static void Kill(int count)
        {
            for (int i = 0; i < count; i++)
            {
                var e = Enemy(player.transform.position + Vector3.left * 7);
                e.SuppressExperienceReward = true;
                e.Stats.SetCurrentHealth(1);
                e.TakeDamage(5);
                if (!e.IsDead)
                    throw new InvalidOperationException("expected credited kill");
                e.gameObject.SetActive(false);
            }
        }
        private static IEnumerator Ledger()
        {
            Start(10, 10, Heart);
            for (int max = 1; max <= 16; max++)
            {
                Stats.SetBaseStat(CharacterStatType.MaxHealth, max, true);
                for (int hp = 1; hp <= max; hp++)
                {
                    Stats.SetCurrentHealth(hp);
                    var target = Target();
                    var gate = new Gate();
                    double amount = Expected(10, hp, max);
                    int total = 10 * max + 3 * (max - hp);
                    using (target.BindDamageGate(gate))
                    {
                        for (int mode = 0; mode < 2; mode++)
                        {
                            float before = target.Stats.CurrentHealth;
                            for (int i = 1; i <= max; i++)
                            {
                                if (mode == 0)
                                    Q();
                                else
                                    Land(target);
                                double expectedLoss = Math.Floor(i * amount + 1e-8);
                                if (Math.Abs(before - target.Stats.CurrentHealth - expectedLoss) > .0001)
                                    throw new InvalidOperationException("HP ledger mismatch at " + hp + "/" + max + " hit " + i + " of " +
                                                                        mode);
                            }
                            Equal(total, before - target.Stats.CurrentHealth, "source total " + hp + "/" + max + " " + mode);
                            r.exactContacts += max;
                        }
                    }
                    Check(gate.Hits.Count == 2 * max && gate.Hits.All(x => Math.Abs(x.damage - amount) < .00002),
                          "all contacts use HP ratio " + hp + "/" + max);
                    target.gameObject.SetActive(false);
                    r.hpPairs++;
                }
                yield return null;
            }
            Start(10, 10, Heart);
            Stats.SetBaseStat(CharacterStatType.AttackPower, 10.99999f);
            var edge = Target();
            var start = edge.Stats.CurrentHealth;
            Q();
            Equal(10, start - edge.Stats.CurrentHealth, "legitimate just-below-integer hit stays below");
            Start(10, 7, Heart);
            edge = Target();
            var veto = new Gate { Block = DamageBlockReason.Immune };
            using (edge.BindDamageGate(veto))
            {
                Q();
                Land(edge);
            }
            start = edge.Stats.CurrentHealth;
            Q();
            Land(edge);
            Equal(20, start - edge.Stats.CurrentHealth, "blocked attempts did not prime either source");
            r.boundary.Add("136 live HP/max pairs, per-hit integer losses checked independently for Q and W");
        }

        private static void VolleyLedger()
        {
            Start(10, 7, Heart, "double_core", "triple_core");
            var target = Target();
            float before = target.Stats.CurrentHealth;
            for (int i = 0; i < 5; i++)
            {
                W();
                var shots = Shots();
                Check(shots.Length == 4, "four front shots");
                foreach (var shot in shots)
                    Hit(shot, target);
            }
            Equal(109, before - target.Stats.CurrentHealth, "20 half-damage pellets settle 109 HP");
            Start(10, 7, Heart, "beam_organ");
            target = Enemy(player.transform.position + Vector3.forward * 3);
            var gate = new Gate();
            before = target.Stats.CurrentHealth;
            using (target.BindDamageGate(gate)) for (int i = 0; i < 40; i++) W();
            Check(gate.Hits.Count == 40, "40 beam contacts");
            Equal(109, before - target.Stats.CurrentHealth, "40 quarter-damage pulses settle 109 HP");
            Start(10, 7, Heart, "piercing_mucus");
            var front = Target();
            target = Enemy(player.transform.position + Vector3.forward * 2.5f);
            target.Stats.SetBaseStat(CharacterStatType.MaxHealth, 2000, true);
            front.Stats.SetBaseStat(CharacterStatType.MaxHealth, 2000, true);
            before = target.Stats.CurrentHealth;
            for (int i = 0; i < 100; i++)
            {
                W();
                var shot = Shots().Single();
                Hit(shot, front);
                Hit(shot, target);
                shot.gameObject.SetActive(false);
            }
            float ratio = effects.CapturePiercingProfile().SubsequentDamageRatio;
            Equal((float)decimal.Floor(10.9m * (decimal)ratio * 100), before - target.Stats.CurrentHealth,
                  "piercing attenuation preserves fractional HP");
        }

        private static void PersistFixtureStats(int maximum)
        {
            Reset();
            player.Stats.ResetBaseStats(true);
            player.Stats.ResetStats();
            var mods = new List<SavedStatModifierData>();
            void SetPersisted(CharacterStatType type, float desired)
            {
                var amount = desired - Stats.GetValue(type);
                if (amount == 0)
                    return;
                mods.Add(new SavedStatModifierData { statType = type, mode = CharacterStatModifierMode.Flat, value = amount });
                Stats.AddModifier(type, amount, CharacterStatModifierMode.Flat, LevelUpManager.RestoredModifierSource);
            }
            SetPersisted(CharacterStatType.MaxHealth, maximum);
            SetPersisted(CharacterStatType.AttackPower, 10);
            SetPersisted(CharacterStatType.MoveSpeed, 10);
            SetPersisted(CharacterStatType.AttackSpeed, 1);
            LevelUpManager.RestoreProgress(new PlayerProgressSaveData { level = 1, levelUpModifiers = mods });
            player.FaceDirection(PlayerController.Direction.Up);
        }
        private static void Save() => Check(SaveService.TrySaveActiveRun(out var why), "write real Normal slot " + why);
        private static void Continue()
        {
            SaveService.UseStorageRootForTests(r.saveRoot);
            Check(SaveService.TryContinue(GameDifficulty.Normal, out var why) && SaveService.TryRestorePendingSession(out _, out why),
                  "continue real Normal slot " + why);
            r.restores++;
        }
        private static void State(int hp, int maximum, bool heart, bool pressure, bool growth, bool nerve, string label)
        {
            float power = growth ? 13f : 10f;
            var display = attack.ReadBasicAttackDisplay();
            float rate = !pressure ? 1f : 4 * hp <= maximum ? 1.4f : 2 * hp <= maximum ? 1.2f : 1f;
            Check(Stats.CurrentHealth == hp && Stats.MaxHealth == maximum && Stats.AttackPower == power &&
                      Stats.MoveSpeed == (nerve ? 12 : 10) &&
                      Math.Abs(display.MeleeDamage - Expected(power, hp, maximum, heart)) < .00002 &&
                      Math.Abs(display.MeleeInterval - .55f / rate) < .0001 && Math.Abs(display.RangedInterval - .75f / rate) < .0001,
                  "HP, power, speed, Q damage and Q/W cadence " + label);
        }
        private static IEnumerator OrdersAndSlots()
        {
            var old = new PlayerProgressSaveData();
            LevelUpManager.CaptureProgress(old);
            try
            {
                foreach (var order in Orders(Five))
                {
                    PersistFixtureStats(10);
                    Stats.SetCurrentHealth(3);
                    int reward = 0;
                    var held = new HashSet<string>();
                    foreach (string id in order)
                    {
                        Acquire(id);
                        held.Add(id);
                        if (id == Contract)
                        {
                            Kill(20);
                            reward = 1;
                        }
                        bool growth = held.Contains(Growth), nerve = held.Contains(Nerve);
                        int maximum = 10 - (growth ? 2 : 0) - (nerve ? 2 : 0) + reward;
                        State(3 + reward, maximum, held.Contains(Heart), held.Contains(Pressure), growth, nerve, id);
                    }
                    var target = Target();
                    Pair(target, Expected(13, 4, 7), "both passives plus first contract reward");
                    Save();
                    Continue();
                    Check(inv.AcquiredItems.Select(x => x.ItemId).SequenceEqual(order), "disk order exactly restored");
                    State(4, 7, true, true, true, true, "all five restored");
                    Pair(target, Expected(13, 4, 7), "real attacks after continue");
                    r.orders++;
                    yield return null;
                }
                foreach (int maximum in new[] { 4, 10 })
                {
                    PersistFixtureStats(maximum);
                    Stats.SetCurrentHealth(1);
                    foreach (var id in Five.Reverse())
                        Acquire(id);
                    Kill(79);
                    int cap = Math.Max(1, maximum - 4) + 3;
                    State(4, cap, true, true, true, true, "79");
                    Save();
                    Continue();
                    State(4, cap, true, true, true, true, "79 resumed");
                    Kill(1);
                    State(5, cap + 1, true, true, true, true, "80 resumed");
                    Save();
                    Continue();
                    State(5, cap + 1, true, true, true, true, "completed");
                    Pair(Target(), Expected(13, 5, cap + 1), "actual hits after 80th kill and continue");
                }
            }
            finally
            {
                Reset();
                LevelUpManager.RestoreProgress(old);
                player.Stats.ResetBaseStats(true);
                player.Stats.ResetStats();
            }
        }

        private static void FractionalPlayerHP()
        {
            Start(10, 8, Heart, "clot_membrane");
            var attacker = Enemy(player.transform.position + Vector3.left * 5);
            var recipient = Target();
            var coordinator = player.GetComponent<PlayerDamageCoordinator>();
            DamageResult Incoming(float amount)
            {
                Call(player.HealthComponent, "StopInvincibilityRoutine");
                return coordinator.TryApplyIncoming(new EnemyDamageRequest(amount, attacker));
            }
            Check(Incoming(1).HpBlock == DamageBlockReason.Absorbed, "shield absorbs one HP before 064 ratio");
            Pair(recipient, 10.6, "shielded HP 8/10");
            for (int i = 0; i < 3; i++)
                Equal(0, Incoming(.25f).HpApplied, "accepted quarter before integer loss");
            Pair(recipient, 10.6, "unsettled fractions do not change 064");
            Equal(1, Incoming(.25f).HpApplied, "four quarters reduce current HP");
            Pair(recipient, 10.9, "actual loss to 7/10");
            player.Stats.Heal(.75f);
            Pair(recipient, 10.9, "unsettled healing");
            player.Stats.Heal(.25f);
            Pair(recipient, 10.6, "settled healing back to 8/10");
        }

        private static IEnumerator AttackBoundaries()
        {
            Start(10, 5, Heart, Contract);
            Kill(19);
            var a = Target(-.2f);
            var b = Target(.2f);
            a.Stats.SetCurrentHealth(1);
            b.Stats.SetCurrentHealth(1);
            var g = new Gate();
            var hpAtContact = new List<float>();
            g.Callback =
                _ => hpAtContact.Add(Stats.CurrentHealth);
            using (a.BindDamageGate(g)) using (b.BindDamageGate(g)) Q();
            Check(g.Hits.Count == 2 && g.Hits.All(x => x.damage == 11.5f) && hpAtContact.SequenceEqual(new[] { 5f, 6f }),
                  "same Q keeps old damage across 063 growth/heal");
            Check(Stats.MaxHealth == 11 && Stats.CurrentHealth == 6, "one contract reward within Q");
            a.gameObject.SetActive(false);
            b.gameObject.SetActive(false);
            Pair(Target(), Expected(10, 6, 11), "next attack after 063 reward");
            Start(10, 5, Heart, Contract);
            Kill(19);
            var crossingTarget = Target();
            W();
            var crossing = Shots().Single();
            Kill(1);
            var crossingGate = new Gate();
            using (crossingTarget.BindDamageGate(crossingGate)) Hit(crossing, crossingTarget);
            Equal(11.5f, crossingGate.Hits.Single().damage, "W already in flight when contract granted maximum HP and healed");
            Pair(crossingTarget, Expected(10, 6, 11), "W after contract sees both new HP values");
            Start(10, 5, Heart);
            var recipient = Target();
            W();
            var shot = Shots().Single();
            player.Stats.Heal(5);
            g = new Gate();
            using (recipient.BindDamageGate(g)) Hit(shot, recipient);
            Equal(11.5f, g.Hits.Single().damage, "already flying W retains launch HP");
            Pair(recipient, 10, "new W after heal");
            var contractChance = Get<float>(effects, "cellProliferationChance");
            try
            {
                Set(effects, "cellProliferationChance", 1f);
                foreach (bool beam in new[] { false, true })
                {
                    Start(10, 5, Heart, "cell_proliferation");
                    if (beam)
                        Acquire("beam_organ");
                    recipient = Target();
                    var cloneGate = new Gate();
                    using (recipient.BindDamageGate(cloneGate))
                    {
                        W();
                        if (!beam)
                            Shots().Single().gameObject.SetActive(false);
                        player.Stats.Heal(5);
                        yield return new WaitForSeconds(.52f);
                        if (!beam && !cloneGate.Hits.Any(h => h.source.EffectId.Contains("cell_proliferation")))
                            Hit(Shots().Single(), recipient);
                    }
                    var repeated = cloneGate.Hits.Where(h => h.source.EffectId.Contains("cell_proliferation")).ToArray();
                    Check(repeated.Length == 1 && Math.Abs(repeated[0].damage - 11.5 * .7 * (beam ? .25 : 1)) < .00002,
                          "reserved W/beam uses original HP " + beam);
                }
            }
            finally
            {
                Set(effects, "cellProliferationChance", contractChance);
            }
            r.snapshots.Add("one Q across kill 20, in-flight W and reserved projectile/beam retain original HP");
        }
        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            var ledger = Ledger();
            while (ledger.MoveNext())
                yield return ledger.Current;
            VolleyLedger();
            FractionalPlayerHP();
            var positions = AttackBoundaries();
            while (positions.MoveNext())
                yield return positions.Current;
            var slots = OrdersAndSlots();
            while (slots.MoveNext())
                yield return slots.Current;
            Reset();
        }
    }
}
