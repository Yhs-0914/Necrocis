using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class VoidCellItemChecks
    {
        private const string Cell = "void_cell";
        private const string Repeat = "cell_proliferation";
        private static readonly string[] Beams = { "luminous_tissue", "beam_organ", "focusing_organ" };
        private static readonly string[] Splits = { "split_fragment", "split_tissue", "radial_tissue" };

        [Serializable]
        private class Report : HubItemReport
        {
            public int acquisitionOrders;
            public int diskRestores;
            public int rateTrials;
            public int rateSuccesses;
            public int exactRolls;
            public int channelRolls, channelPrimaryContacts, channelRepeatContacts, channelSplitLaunches;
            public List<double> channelProcSeconds = new List<double>();
            public List<string> priority = new List<string>();
        }

        private static Report report;

        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("voidItem", report, Cases);
        }

        private static Projectile[] Shots() => UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);

        private static Projectile[] Children(Projectile.SpawnKind kind = Projectile.SpawnKind.VoidCellChild)
            => Shots().Where(p => Get<Projectile.SpawnKind>(p, "spawnKind") == kind).ToArray();

        private static void ClearShots()
        {
            foreach (var p in Shots()) p.gameObject.SetActive(false);
        }

        private static EnemyController Setup(params string[] ids)
        {
            Call(attack, "StopSustainedBeam", false);
            Reset(ids);
            player.FaceDirection(PlayerController.Direction.Up);
            return Enemy(player.transform.position + Vector3.right * 3);
        }

        private static void Ranged() => Call(attack, "RangedAttack");

        private static void NativeOdds()
        {
            Setup(Cell);
            float configured = Get<float>(effects, "voidCellChance");
            Equal(.2f, configured, "Hub proc probability");
            Equal(.7f, Get<float>(effects, "voidCellDamageMultiplier"), "Hub damage ratio");
            UnityEngine.Random.InitState(602027);
            for (int i = 0; i < 20000; i++)
            {
                var state = UnityEngine.Random.state;
                bool expected = UnityEngine.Random.value < .2f;
                UnityEngine.Random.state = state;
                effects.NotifyBasicAttackPerformed(10, ~0, 8, Vector3.forward);
                int count = Children().Length;
                if (count > 1) throw new InvalidOperationException("Multiple children for one proc.");
                if (count != (expected ? 1 : 0)) throw new InvalidOperationException("Spawn disagrees with the eligible 20% roll at trial " + i);
                report.exactRolls++;
                report.rateTrials++;
                report.rateSuccesses += count;
                ClearShots();
            }
            // Five binomial standard deviations at p=.2, n=20000, with one fixed simulation seed.
            Check(Math.Abs(report.rateSuccesses - 4000) <= 283, "empirical proc frequency at the configured 20%");
        }

        private static void Equipment()
        {
            foreach (var other in Beams.Concat(Splits).Concat(new[] { "double_core", "triple_core", "laryngeal_nerve", Repeat,
                         "explosive_blood_cell", "muscle_spasm", "bio_resonance", "blood_pressure_burst" }))
            foreach (var order in Orders(new[] { Cell, other }))
            {
                var target = Setup(order);
                Ranged();
                Check(Children().Length == 1, "one initial proc in " + string.Join("/", order));
                var child = Children().Single();
                var gate = new Gate();
                using (target.BindDamageGate(gate))
                {
                    inv.RemoveItem(Cell);
                    Hit(child, target);
                    Check(gate.Hits.Count == 1, "in-flight child still deals one hit after unequip");
                }
                ClearShots();
                Ranged();
                Check(Children().Length == 0, "removed item gives no further proc");
                Acquire(Cell);
                ClearShots();
                Ranged();
                Check(Children().Length == 1, "reacquired item activates on next eligible attack");
                inv.RemoveItem(other);
                ClearShots();
                Ranged();
                Check(Children().Length == 1, "partner removal preserves 060");
                report.acquisitionOrders++;
            }
        }

        private static IEnumerator SecondaryAttacks()
        {
            foreach (var order in Orders(new[] { Cell, "double_core", "triple_core" }))
            {
                Setup(order);
                Ranged();
                Check(Children().Length == 1 && Children(Projectile.SpawnKind.Normal).Length == 4, "four front projectiles share one proc");
                report.acquisitionOrders++;
            }

            foreach (var split in Splits)
            {
                var target = Setup(Cell, split);
                Ranged();
                var original = Children(Projectile.SpawnKind.Normal).Single();
                var voidChild = Children().Single();
                Hit(original, target);
                var splitChildren = Children(Projectile.SpawnKind.SplitChild);
                Check(splitChildren.Length == 2, "original hit produces two split children");
                foreach (var splitChild in splitChildren) Hit(splitChild, target);
                Check(Children().Length == 1 && Children().Single() == voidChild, "split contacts do not roll 060");
                Hit(voidChild, target);
                Check(Children().Length == 0 && Children(Projectile.SpawnKind.SplitChild).Length == 0, "void contact cannot split or proc itself");
            }

            foreach (var ids in new[] { new[] { Cell, Repeat, "double_core", "triple_core" }, new[] { Cell, Repeat, Beams[1] } })
            {
                Setup(ids);
                Ranged();
                Check(Children().Length == 1, "original before 050 reservation");
                ClearShots();
                var beam = ids.Contains(Beams[1]);
                var target = Enemy(player.transform.position + Vector3.forward * 3);
                var gate = new Gate();
                using (target.BindDamageGate(gate))
                {
                    for (int frame = 0; frame < 35; frame++)
                    {
                        Check(Children().Length == 0, "reserved 050 attack does not proc 060");
                        yield return null;
                    }
                }
                if (beam) Check(gate.Hits.Count > 0, "reserved beam actually hit");
                else Check(Children(Projectile.SpawnKind.Normal).Length == 4, "reserved four-shot volley actually fired");
            }
        }

        private static void Disk()
        {
            var cases = new[] { new[] { Cell }, new[] { Cell, "double_core", "triple_core" }, new[] { "triple_core", "double_core", Cell },
                new[] { Cell, Beams[1] }, new[] { Beams[1], Cell }, new[] { Cell, Repeat, Splits[1] }, new[] { Repeat }, Array.Empty<string>() };
            foreach (var ids in cases)
            {
                Setup(ids);
                Ranged();
                Check(Children().Length == (ids.Contains(Cell) ? 1 : 0), "actual flight before saving");
                Check(SaveService.TrySaveActiveRun(out var why), "save native Normal slot " + why);
                Reset(ids.Contains(Cell) ? Array.Empty<string>() : new[] { Cell });
                SaveService.UseStorageRootForTests(report.saveRoot);
                Check(SaveService.TryContinue(GameDifficulty.Normal, out why) && SaveService.TryRestorePendingSession(out _, out why),
                    "continue native Normal slot " + why);
                Check(inv.AcquiredItems.Select(i => i.ItemId).SequenceEqual(ids), "disk restores acquisition order");
                Enemy(player.transform.position + Vector3.right * 3);
                Check(Children().Length == 0, "no child generated by restore");
                Ranged();
                Check(Children().Length == (ids.Contains(Cell) ? 1 : 0), "first manual W after restore");
                report.diskRestores++;
            }
        }

        private static void Geometry()
        {
            var target = Setup(Cell);
            Vector3 p = player.transform.position;
            target.transform.position = p + Vector3.right * 3;
            Physics.SyncTransforms();
            var wall = Wall(p + Vector3.right * 1.5f + Vector3.up, new Vector3(.3f, 5, 6));
            effects.NotifyBasicAttackPerformed(10, ~0, 8, Vector3.forward);
            Check(Children().Length == 0, "only target behind a wall: no child");
            var visible = Enemy(p + Vector3.left * 3);
            for (int i = 0; i < 24; i++)
            {
                effects.NotifyBasicAttackPerformed(10, ~0, 8, Vector3.forward);
                var shot = Children().Single();
                Vector3 delta = visible.transform.position - shot.transform.position;
                delta.y = 0;
                Equal(2.2f, delta.magnitude, "visible enemy selected instead of occluded enemy");
                Check(Vector3.Dot(delta.normalized, Get<Vector3>(shot, "moveDirection")) > .999f, "child aimed at selected enemy");
                ClearShots();
            }
            wall.gameObject.SetActive(false);
            visible.gameObject.SetActive(false);
            target.transform.position = p + Vector3.right * 12.01f;
            Physics.SyncTransforms();
            effects.NotifyBasicAttackPerformed(10, ~0, 8, Vector3.forward);
            Check(Children().Length == 0, "no target outside horizontal 12m");
            target.transform.position = p + Vector3.right * 3;
            var adjacent = Wall(target.transform.position + Vector3.forward * 1.3f + Vector3.up, new Vector3(3, 4, .6f));
            for (int i = 0; i < 96; i++)
            {
                effects.NotifyBasicAttackPerformed(10, ~0, 8, Vector3.forward);
                var shot = Children().Single();
                var from = shot.transform.position;
                var to = target.transform.position;
                to.y = from.y;
                var radius = PlayerAttackGeometry.ColliderRadius(shot.GetComponent<Collider>());
                Check(!Physics.OverlapCapsule(from, to, radius).Contains(adjacent), "entire spawn and flight body clears nearby wall");
                ClearShots();
            }
            adjacent.gameObject.SetActive(false);

            // A clear center ray is insufficient when the projectile's physical width cannot reach the target.
            var narrowA = Wall(target.transform.position + new Vector3(0, 1, .24f), new Vector3(2, 4, .2f));
            var narrowB = Wall(target.transform.position + new Vector3(0, 1, -.24f), new Vector3(2, 4, .2f));
            effects.NotifyBasicAttackPerformed(10, ~0, 8, Vector3.forward);
            Check(Children().Length == 0, "visible but enclosed target has no safe projectile path");
            visible = Enemy(p + Vector3.left * 3);
            Physics.SyncTransforms();
            for (int i = 0; i < 24; i++)
            {
                effects.NotifyBasicAttackPerformed(10, ~0, 8, Vector3.forward);
                var p2 = Children().Single();
                Vector3 delta = visible.transform.position - p2.transform.position;
                delta.y = 0;
                Check(Vector3.Dot(delta.normalized, Get<Vector3>(p2, "moveDirection")) > .999f, "another visible target has a safe path");
                ClearShots();
            }
            visible.gameObject.SetActive(false);
            narrowA.gameObject.SetActive(false);
            narrowB.gameObject.SetActive(false);
            target.gameObject.SetActive(false);
            effects.NotifyBasicAttackPerformed(10, ~0, 8, Vector3.forward);
            Check(Children().Length == 0, "no targets: no queued future child");
        }

        private static void DamageAndPriority()
        {
            Setup(Cell);
            effects.NotifyBasicAttackPerformed(.04f, ~0, 8, Vector3.forward);
            Equal(.028f, Get<float>(Children().Single(), "damage"), "no floor on 70% damage");
            foreach (var partner in new[] { "double_core", "triple_core", "luminous_tissue", "focusing_organ", "explosive_blood_cell" })
            {
                Setup(Cell, partner);
                Ranged();
                Equal(partner == "explosive_blood_cell" ? 4.9f : 7f, Get<float>(Children().Single(), "damage"),
                    "pre-volley damage for " + partner);
            }
            foreach (bool startWithCell in new[] { false, true })
            foreach (bool melee in new[] { false, true })
            {
                var target = Setup("overheated_organ");
                target.transform.position = player.transform.position + Vector3.right * 1.6f;
                Physics.SyncTransforms();
                player.Stats.RuntimeStats.SetCurrentHealth(player.Stats.MaxHealth);
                for (int i = 0; i < 9; i++) effects.NotifyBasicAttackPerformed(10, ~0, 8, Vector3.forward);
                if (startWithCell) Acquire(Cell);
                var gate = new Gate();
                bool swapped = false;
                using (target.BindDamageGate(gate))
                {
                    gate.Callback = source =>
                    {
                        if (swapped || !source.EffectId.Contains("overheated_organ")) return;
                        swapped = true;
                        if (startWithCell) inv.RemoveItem(Cell); else Acquire(Cell);
                    };
                    if (melee) Call(attack, "MeleeAttack"); else Ranged();
                }
                Check(swapped, "synchronous inventory change during 052 explosion");
                Check(Children().Length == (startWithCell ? 1 : 0), "060 roll survives equipment change after attack began");
                report.priority.Add((melee ? "Q" : "W") + (startWithCell ? ": removed during 052; child fired" : ": acquired during 052; no child"));
            }
        }

        private static IEnumerator CombinedChannel()
        {
            Setup(Cell, "double_core", "triple_core", "beam_organ", Splits[1], Repeat);
            var target = Enemy(player.transform.position + Vector3.forward * 2.5f);
            var previous = InputSystem.settings;
            var settings = UnityEngine.Object.Instantiate(previous);
            settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = settings;
            var keyboard = InputSystem.AddDevice<Keyboard>("060 held W");
            var gate = new Gate();
            var generations = new HashSet<(int, uint)>();
            try
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return new WaitForSeconds(.7f);
                Set(attack, "lastAttackTime", double.NegativeInfinity);
                Set(attack, "lastBasicAttackEventTime", double.NegativeInfinity);
                Set(attack, "sustainedNeedsRelease", false);
                double begin = Time.timeAsDouble;
                using (target.BindDamageGate(gate))
                {
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    for (int i = 0; i < 99; i++)
                    {
                        yield return null;
                        if (i == 2) Check(Get<bool>(attack, "sustainedBeamActive"), "held beam started, input=" +
                            InputManager.Instance.RangedAttackAction.IsPressed() + ", readable=" + InputManager.Instance.Gameplay.CanReadGameplay +
                            ", dead=" + player.IsDead + ", frame=" + Time.frameCount);
                        foreach (var p in Shots())
                        {
                            if (!generations.Add((p.GetInstanceID(), Get<uint>(p, "launchGeneration")))) continue;
                            var kind = Get<Projectile.SpawnKind>(p, "spawnKind");
                            if (kind == Projectile.SpawnKind.SplitChild) report.channelSplitLaunches++;
                            if (kind != Projectile.SpawnKind.VoidCellChild) continue;
                            report.channelRolls++;
                            report.channelProcSeconds.Add(Time.timeAsDouble - begin);
                        }
                    }
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    yield return null;
                }
                report.channelPrimaryContacts = gate.Hits.Count(h => h.source.EffectId.Contains("basic/beam"));
                report.channelRepeatContacts = gate.Hits.Count(h => h.source.EffectId.Contains("cell_proliferation"));
                Check(report.channelRolls == 3, "held W with four lines, splitting and reserved beams gives three 060 procs in seven periods");
                Check(report.channelPrimaryContacts >= 7 && report.channelRepeatContacts > 0 && report.channelSplitLaunches > 0,
                    "multi-beam direct, split children and 050 repeats all present in the same channel");
                for (int n = 1; n < report.channelProcSeconds.Count; n++)
                    Check(Math.Abs(report.channelProcSeconds[n] - report.channelProcSeconds[n-1] - .75) < .02, "060 clock remains the W interval");
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings = previous;
                UnityEngine.Object.Destroy(settings);
                Call(attack, "StopSustainedBeam", false);
            }
        }

        private static void LastHitPoint()
        {
            var coord = player.GetComponent<PlayerDamageCoordinator>();
            var health = player.HealthComponent;
            try
            {
                foreach (bool revive in new[] { false, true })
                {
                    health.ResetHealth();
                    coord.BeginLifetime();
                    var target = Setup("overheated_organ");
                    if (revive) Acquire("split_regeneration");
                    inv.SplitRegenerationUsedForRun = false;
                    coord.Bind(null, player.Stats, null, effects);
                    player.Stats.RuntimeStats.SetCurrentHealth(1);
                    for (int i = 0; i < 9; i++) effects.NotifyBasicAttackPerformed(10, ~0, 8, Vector3.forward);
                    Acquire(Cell);
                    Ranged();
                    Check(player.Stats.IsDead == !revive, "tenth 052 attack uses normal death or instant revival");
                    Check(Children().Length == (revive ? 1 : 0), "successful 060 roll spawns only if alive after 052 cost");
                }
            }
            finally
            {
                coord.Bind(player, player.Stats, health, effects);
                health.ResetHealth();
                coord.BeginLifetime();
            }
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackPower, 10);
            player.Stats.RuntimeStats.SetBaseStat(CharacterStatType.AttackSpeed, 1);
            var random = UnityEngine.Random.state;
            float chance = Get<float>(effects, "voidCellChance");
            float repeatChance = Get<float>(effects, "cellProliferationChance");
            try
            {
                NativeOdds();
                Set(effects, "voidCellChance", 1f);
                Set(effects, "cellProliferationChance", 1f);
                Geometry();
                DamageAndPriority();
                Equipment();
                var secondary = SecondaryAttacks();
                while (secondary.MoveNext()) yield return secondary.Current;
                var channel = CombinedChannel();
                while (channel.MoveNext()) yield return channel.Current;
                LastHitPoint();
                Disk();
            }
            finally
            {
                Set(effects, "voidCellChance", chance);
                Set(effects, "cellProliferationChance", repeatChance);
                UnityEngine.Random.state = random;
                Reset();
            }
        }
    }
}
