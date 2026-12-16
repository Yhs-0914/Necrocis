using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEngine;
using static NecrocisEditor.HubCombatFixture;
using Rand = UnityEngine.Random;

namespace NecrocisEditor
{
    public static class ParasiticBombItemChecks
    {
        const string Bomb = "parasitic_bomb", Macro = "macrophage", Speed = "gluttonous_organ";
        const string Contract = "blood_contract", Chain = "electric_neural_network", Infection = "infection_transference";
        static readonly string[] ColdOrder = { Infection, Bomb, Macro, Contract, Speed, Chain };
        [Serializable] sealed class Report : HubItemReport
        {
            public int trials, successes, failures, basicOrders, slotOrders, combinedOrders, delayedKills;
            public int chainCredits, bombCredits, fractionalHits, coldCredits;
            public float zeroHitCount, fractionalPerHit, fractionalHealthLost, atBoundary, outsideBoundary, sharedHit;
            public double macroLeft, speedLeft, chainLeft, infectionLeft;
            public bool zeroVisual, coldNextBomb, compoundOnce, centerPreserved;
        }

        static Report r;
        static SavedItemStateData Row(string id) => inv.CaptureSavedItems().Single(x => x.itemId == id);
        static int Credits => Row(Contract).bloodContractKillProgress;
        static int A => Row(Macro).macrophageStacks;
        static int S => Row(Speed).gluttonousOrganStacks;
        static void Power(float value) => player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, value);
        static EnemyController Mob(float dx, float hp = 50)
        {
            var e = Enemy(Origin + Vector3.right * dx);
            e.Stats.SetBaseStat(CharacterStatType.MaxHealth, hp, true);
            e.SuppressExperienceReward = true;
            return e;
        }
        static void Kill(EnemyController e) => e.TakeDamage(e.Stats.CurrentHealth + 2, player.GetHealthEffectSource("basic/melee"));
        static void Chance(float v) => Set(effects, "parasiticBombChance", v);
        static void Save() => Check(SaveService.TrySaveActiveRun(out var why), "write to real slot " + why);
        static void Load()
        {
            SaveService.UseStorageRootForTests(r.saveRoot);
            Check(SaveService.TryContinue(GameDifficulty.Normal, out var why) &&
                SaveService.TryRestorePendingSession(out _, out why), "read from real slot " + why);
        }
        static void InventoryOrder(string[] ids) => Check(inv.AcquiredItems.Select(x => x.ItemId).SequenceEqual(ids),
                                                         "restore exact acquisition order " + string.Join("/", ids));
        static bool IsBomb(HealthEffectSource source) => source.EffectId.Contains(Bomb);
        public static void Run()
        {
            r = new Report();
            HubItemPlayMode.Run("bombItem", r, Cases);
        }
        public static void Continue()
        {
            r = new Report();
            var args = Environment.GetCommandLineArgs();
            HubItemPlayMode.Run("bombCold", r, Cold, continueFrom: args[Array.IndexOf(args, "-bombSave") + 1]);
        }

        static IEnumerator Cases(PlayerController p)
        {
            Begin(p);
            Reset(Bomb);
            float basePower = p.Stats.AttackPower;
            var random = Rand.state;
            float oldStep = Time.captureDeltaTime;
            try
            {
                Time.captureDeltaTime = .125f;
                Equal(.2f, Get<float>(effects, "parasiticBombChance"), "campaign chance");
                Equal(4, Get<float>(effects, "parasiticBombRadius"), "campaign radius");
                Equal(1, Get<float>(effects, "parasiticBombDamageMultiplier"), "campaign multiplier");
                var killEffects = effects.GetType().GetProperty("KillEffects", Fields).GetValue(effects);
                // Compare the native roll against the exact same Unity RNG state before each call.
                Power(1);
                var witness = Mob(2, 5000);
                var gate = new Gate();
                using (witness.BindDamageGate(gate))
                {
                    for (int seed = 1; seed <= 1024; seed++)
                    {
                        Rand.InitState(seed);
                        bool expected = Rand.value < .2f;
                        Rand.InitState(seed);
                        int before = gate.Hits.Count;
                        Call(killEffects, "TriggerParasiticBomb", Origin);
                        int count = gate.Hits.Count - before;
                        Check(count == (expected ? 1 : 0), "native 20% roll, seed " + seed);
                        r.trials++; r.successes += count;
                        if (seed % 16 == 0) yield return null;
                    }
                    r.failures = r.trials - r.successes;
                    Check(r.successes > 0 && r.failures > 0, "observed both outcomes");
                }
                Chance(1);
                Reset(Bomb);
                Power(0);
                yield return new WaitForSeconds(.4f);
                witness = Mob(2);
                gate = new Gate();
                using (witness.BindDamageGate(gate))
                {
                    Kill(Mob(0, 1));
                    r.zeroVisual = GameObject.Find("ParasiticBombVisual") != null;
                    r.zeroHitCount = gate.Hits.Count;
                    Check(r.zeroVisual && gate.Hits.Count == 0 && witness.Stats.CurrentHealth == 50, "zero power visual without a hit");
                    Power(.05f);
                    for (int i = 0; i < 20; i++) Kill(Mob(0, 1));
                    r.fractionalHits = gate.Hits.Count;
                    r.fractionalPerHit = gate.Hits.First().damage;
                    r.fractionalHealthLost = 50 - witness.Stats.CurrentHealth;
                    Check(gate.Hits.Count == 20 && gate.Hits.All(x => IsBomb(x.source) && Mathf.Abs(x.damage - .05f) < .000001f),
                          "twenty real fractional admissions");
                    Equal(1, r.fractionalHealthLost, "0.05 * 20 settles as 1 HP");
                }
                // A secondary bomb kill carries contract credit only, even on a dual-status enemy.
                Reset(Bomb, Contract, PlayerItemIds.SerumLeechId, PlayerItemIds.ColdBloomId);
                Power(4);
                var infected = Mob(1, 1);
                infected.StatusEffects.ApplyBleed(4, .8f, 1);
                infected.StatusEffects.ApplyPoison(4, 1, 1);
                infected.StatusEffects.ApplyMoveSpeedSlow(.3f, 4);
                var neighbor = Mob(2, 50);
                Kill(Mob(0, 1));
                Check(infected.IsDead && Credits == 2, "089 secondary kill counts once for 063");
                Check(Row(PlayerItemIds.SerumLeechId).serumLeechKillProgress == 0 && !neighbor.StatusEffects.IsSlowed,
                    "089 cannot trigger 129 or propagate slow via 130");
                Geometry();
                foreach (var ids in Orders(new[] { Bomb, Macro, Speed, Contract }))
                {
                    Reset(ids);
                    Power(basePower);
                    var secondary = Mob(2.5f, 1);
                    var outside = Mob(6, 20);
                    witness = Mob(-2);
                    gate = new Gate();
                    using (witness.BindDamageGate(gate)) Kill(Mob(0, 1));
                    Check(secondary.IsDead && Credits == 2 && A == 1 && S == 1, "bomb credits only 63");
                    Equal(20, outside.Stats.CurrentHealth, "no secondary explosion at 6m");
                    Equal(basePower+.2f, gate.Hits.Single().damage, "same defeat 79 bonus");
                    r.basicOrders++;
                    Save();
                    for (int i = 0; i < 2; i++)
                    {
                        Load(); InventoryOrder(ids);
                        Check(A == 1 && S == 1 && Credits == 2, "independent restored stacks and credits");
                        Equal(basePower+.2f, p.Stats.AttackPower, "no double buff after load");
                    }
                    gate = new Gate();
                    using (witness.BindDamageGate(gate)) Kill(Mob(0,1));
                    Equal(basePower+.4f, gate.Hits.Single().damage, "immediate next kill after restore");
                    r.slotOrders++;
                    yield return null;
                }
                foreach (var order in new[] { ColdOrder, ColdOrder.Reverse().ToArray() })
                for (int i = 0; i < order.Length; i++)
                {
                    var ids = order.Skip(i).Concat(order.Take(i)).ToArray();
                    Combined(ids);
                    var delayed = Delayed(ids);
                    while (delayed.MoveNext()) yield return delayed.Current;
                }

                Reset(ColdOrder); Power(basePower);
                var last = Mob(2, 100);
                Kill(Mob(0, 1));
                yield return new WaitForSeconds(.75f);
                Check(A == 1 && S == 1 && Credits == 1 && last.StatusEffects.IsPoisoned, "slot while neighbor infected");
                CaptureTimers();
                Check(r.speedLeft > 1 && r.chainLeft > 3 && r.infectionLeft > 3, "live partial timers");
                Save();
            }
            finally
            {
                Chance(.2f);
                Time.captureDeltaTime = oldStep;
                Rand.state = random;
            }
        }

        static void Geometry()
        {
            Reset(Bomb); Power(4);
            EnemyController Surface(float x)
            {
                var e = Mob(x+.5f);
                var child = new GameObject("Receiving part");
                child.transform.SetParent(e.transform, false);
                var part = child.AddComponent<BoxCollider>();
                var second = child.AddComponent<BoxCollider>();
                EnemyReceivingShape.BindParts(e, new Collider[] {part, second});
                Physics.SyncTransforms();
                return e;
            }
            var edge = Surface(4);
            var beyond = Surface(4.01f);
            var near = Mob(-1);
            var g = new Gate { Callback = source => Power(14) };
            var h = new Gate { Callback = source => Power(14) };
            using (near.BindDamageGate(g))
            using (edge.BindDamageGate(h))
                Kill(Mob(0,1));
            Equal(4, g.Hits.Single().damage, "one snapshotted value for first recipient");
            Equal(4, h.Hits.Single().damage, "same snapshotted value, two colliders on edge");
            r.sharedHit = g.Hits.Single().damage; r.compoundOnce = h.Hits.Count==1;
            r.atBoundary = 50-edge.Stats.CurrentHealth; r.outsideBoundary = 50-beyond.Stats.CurrentHealth;
            Equal(4, r.atBoundary, "touching the sphere");
            Equal(0, r.outsideBoundary, "outside the sphere");

            Reset(Bomb); Power(4);
            var shielded = Mob(2);
            var immune = new Gate { Block = DamageBlockReason.Immune };
            using (shielded.BindDamageGate(immune)) Kill(Mob(0, 1));
            Check(immune.Hits.Count == 1 && shielded.Stats.CurrentHealth == 50, "blocked blast preserves enemy HP");
            Check(inv.RemoveItem(Bomb), "remove bomb");
            var absent = new Gate();
            using (shielded.BindDamageGate(absent)) Kill(Mob(0, 1));
            Check(absent.Hits.Count == 0, "unequipped bomb cannot deal damage");
        }

        static void Combined(string[] order)
        {
            Reset(order); Power(4); Chance(1);
            var primary = Mob(0,1);
            var chainVictim = Mob(.8f,1);
            var bombVictim = Mob(1.9f,2);
            var witness = Mob(3,100);
            var far = Mob(30);
            var g = new Gate(); var farGate = new Gate();
            var prior = EnemyDefeatBindings.PlayerKillReaction;
            bool chain = false, bomb = false;
            EnemyDefeatBindings.PlayerKillReaction = (enemy, host) =>
            {
                if (enemy == chainVictim || enemy == bombVictim)
                {
                    bool electric = enemy == chainVictim;
                    var source = (HealthEffectSource)typeof(EnemyDefeatBindings).GetProperty("PlayerKillSource",
                        System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic).GetValue(null);
                    Check(electric ? source.EffectId.Contains(Chain) : IsBomb(source), "cause of nested death " + source.EffectId);
                    int a = A, s = S, credits = Credits;
                    var at = Row(Macro).macrophageSecondsRemaining;
                    var st = Row(Speed).gluttonousOrganSecondsRemaining;
                    prior(enemy,host);
                    Check(Credits == credits + 1 && A == a && S == s &&
                          Row(Macro).macrophageSecondsRemaining == at && Row(Speed).gluttonousOrganSecondsRemaining == st,
                          "secondary death only credits 63");
                    if (electric)
                    {
                        chain = true; r.chainCredits++;
                        primary.transform.position = far.transform.position; Physics.SyncTransforms();
                    }
                    else { bomb = true; r.bombCredits++; }
                }
                else prior(enemy,host);
            };
            try
            {
                using (far.BindDamageGate(farGate))
                using (witness.BindDamageGate(g)) Kill(primary);
            }
            finally { EnemyDefeatBindings.PlayerKillReaction = prior; }
            Check(chain && bomb && A == 1 && S == 1 && Credits == 3, "77/89 nested kills plus original");
            Check(witness.StatusEffects.IsPoisoned && g.Hits.Count == 2 && g.Hits[0].source.EffectId.Contains(Chain) &&
                  IsBomb(g.Hits[1].source) && farGate.Hits.Count == 0, "77 then 78 then 89 at the original center");
            Equal(4.2f,g.Hits[1].damage,"79 included after chain");
            r.centerPreserved = true; r.combinedOrders++;
        }

        static IEnumerator Delayed(string[] ids)
        {
            Reset(ids); Power(4); Chance(0);
            var patient = Mob(2,2);
            Kill(Mob(0,1)); // Electricity leaves 1 HP, infection is applied afterwards.
            Check(patient.Stats.CurrentHealth == 1 && patient.StatusEffects.IsPoisoned && A == 1 && S == 1, "78 carrier");
            Chance(1);
            var witness = Mob(4);
            var gate = new Gate();
            using (witness.BindDamageGate(gate))
            {
                double stop = Time.timeAsDouble + 3.25;
                while (!patient.IsDead && Time.timeAsDouble < stop) yield return null;
                Check(patient.IsDead && A == 2 && S == 2 && Credits == 2, "delayed infection is a new primary kill");
                Equal(4.4f, gate.Hits.Single(x => IsBomb(x.source)).damage, "new 89 roll after infection death and 79 refresh");
            }
            r.delayedKills++;
        }
        static void CaptureTimers()
        {
            r.macroLeft = Row(Macro).macrophageSecondsRemaining; r.speedLeft = Row(Speed).gluttonousOrganSecondsRemaining;
            r.chainLeft = Row(Chain).electricChainCooldownRemaining; r.infectionLeft = Row(Infection).infectionTransferCooldownRemaining;
        }
        static IEnumerator Cold(PlayerController owner)
        {
            Begin(owner);
            InventoryOrder(ColdOrder);
            CaptureTimers(); r.coldCredits = Credits;
            Check(A == 1 && S == 1 && Credits == 1 && r.speedLeft > 0 && r.macroLeft > r.speedLeft &&
                  r.chainLeft > 0 && r.infectionLeft > 0, "fresh Unity partial timers and exact stacks");
            Equal(2f, (float)(r.macroLeft-r.speedLeft), "remaining 79 and 80 offset");
            Check(GameObject.Find("ParasiticBombVisual") == null, "no replay on continue");
            float oldChance = Get<float>(effects, "parasiticBombChance");
            try
            {
                Chance(1);
                var witness = Mob(2);
                var gate = new Gate();
                using (witness.BindDamageGate(gate)) Kill(Mob(0,1));
                Equal(owner.Stats.AttackPower, gate.Hits.Single(x => IsBomb(x.source)).damage, "first post-continue blast");
                Check(A == 2 && S == 2 && Credits == 2, "exactly one valid primary");
                r.coldNextBomb = true;
            }
            finally { Chance(oldChance); }
            yield break;
        }
    }
}
