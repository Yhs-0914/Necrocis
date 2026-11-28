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
    public static class DecayOrganItemChecks
    {
        private const string Id = "decay_organ", Heart = "hyperplasia_heart", Contract = "blood_contract",
                             Pressure = "blood_pressure_burst", Growth = "forbidden_growth", Nerve = "overclock_nerve";
        [Serializable]
        private class Report : HubItemReport
        {
            public List<string> thresholds = new List<string>(), exits = new List<string>();
            public List<float> lateBeam = new List<float>();
            public int acquisitionOrders, diskRestores;
        }
        private static Report r;
        private static CharacterStats Stats => player.Stats.RuntimeStats;
        private static double Now => Time.timeAsDouble;
        private static double Elapsed() => inv.CaptureSavedItems().Single(x => x.itemId == Id).decayOrganElapsedSeconds;
        private static double Near(double expected, double observed, string label, double tolerance = .00002)
        {
            if (Math.Abs(expected - observed) > tolerance)
                throw new InvalidOperationException(label + " expected=" + expected + " actual=" + observed);
            Check(true, label);
            return observed;
        }
        public static void Run()
        {
            r = new Report();
            HubItemPlayMode.Run("decayItem", r, Cases);
        }
        private static void Start(params string[] ids)
        {
            Reset();
            Stats.SetBaseStat(CharacterStatType.MaxHealth, 10, true);
            Stats.SetBaseStat(CharacterStatType.AttackPower, 10);
            Stats.SetBaseStat(CharacterStatType.MoveSpeed, 10);
            Stats.SetBaseStat(CharacterStatType.AttackSpeed, 1);
            player.FaceDirection(PlayerController.Direction.Up);
            foreach (var id in ids)
                Acquire(id);
        }
        private static EnemyController At(float distance = 1.2f)
        {
            var e = Enemy(player.transform.position + Vector3.forward * distance);
            e.SuppressExperienceReward = true;
            return e;
        }
        private static void Combat(EnemyController e, bool engaged)
        {
            if (engaged)
                e.ChangeState(EnemyChaseState.Instance);
            else
                e.ChangeState(EnemyIdleState.Instance);
        }
        private static void Pair(EnemyController e, double expected)
        {
            var g = new Gate();
            using (e.BindDamageGate(g))
            {
                Call(attack, "MeleeAttack");
                Call(attack, "RangedAttack");
                var shot = UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Single();
                Hit(shot, e);
            }
            Check(g.Hits.Count == 2 && g.Hits[0].source.EffectId.Contains("basic/melee") &&
                      g.Hits[1].source.EffectId.Contains("basic/ranged") && g.Hits.All(v => Math.Abs(v.damage - expected) < .00002),
                  "Q/W native contact " + expected.ToString("F4"));
        }
        private static void Seed(double progress, params string[] order)
        {
            inv.RestoreSavedItems(
                order.Select(id => new SavedItemStateData { itemId = id, decayOrganElapsedSeconds = id == Id ? progress : 0 }).ToArray());
        }
        private static void Save() => Check(SaveService.TrySaveActiveRun(out var why), "write native slot " + why);
        private static void Continue()
        {
            SaveService.UseStorageRootForTests(r.saveRoot);
            Check(SaveService.TryContinue(GameDifficulty.Normal, out var why) && SaveService.TryRestorePendingSession(out _, out why),
                  "read native slot " + why);
            r.diskRestores++;
        }
        private static IEnumerator FullDuration()
        {
            Start();
            var e = At();
            Combat(e, true);
            Acquire(Id);
            double start = Now;
            for (int rank = 1; rank <= 6; rank++)
            {
                while (Now - start < rank * 90 - .25 - 1e-6)
                    yield return null;
                Near(rank * 90 - .25, Now - start, "sample just before threshold");
                Pair(e, 10 + (rank - 1) * .5);
                yield return null;
                Near(rank * 90, Now - start, "sample at threshold");
                Pair(e, 10 + rank * .5);
                r.thresholds.Add(rank * 90 + " combat seconds: Q/W " + (10 + rank * .5).ToString("F1"));
            }
            while (Now - start < 600 - 1e-6)
                yield return null;
            Pair(e, 13);
            Near(540, Elapsed(), "540s cap at 600 combat seconds");
            Check(Stats.AttackPower == 10, "base player attack stat independent");
        }
        private static IEnumerator ExitAndSave()
        {
            Start();
            var e = At();
            Combat(e, true);
            Seed(89.125, Id);
            e.transform.position = player.transform.position + Vector3.right * 15;
            Physics.SyncTransforms();
            double mark = Elapsed();
            Near(89.125, mark, "exit with 0.875 seconds remaining");
            yield return new WaitForSeconds(6);
            Near(mark, Elapsed(), "outside 14m pauses time");
            var ui = player.GetComponent<PlayerItemInventoryUI>();
            ui.SetOpen(true);
            double paused = Now;
            for (int i = 0; i < 10; i++)
                yield return null;
            Near(paused, Now, "inventory pauses scaled clock");
            Near(mark, Elapsed(), "inventory doesn't spend progress");
            ui.SetOpen(false);
            Save();
            Continue();
            Near(mark, Elapsed(), "slot restores exact partial elapsed");
            // A save contains ownership and time; use the restored player's actual base attack.
            float basis = Stats.AttackPower;
            for (int i = 0; i < 8; i++)
                yield return null;
            Near(mark, Elapsed(), "idle after continue");
            e.transform.position = player.transform.position + Vector3.forward * 1.2f;
            Combat(e, true);
            Physics.SyncTransforms();
            Elapsed();
            double entered = Now;
            for (int i = 0; i < 3; i++)
                yield return null;
            Near(mark + Now - entered, Elapsed(), "re-entry resumes from remaining time");
            Pair(e, basis);
            yield return null;
            Pair(e, basis + .5);
            r.exits.Add("89.125s stored, off-combat and pause frozen, after continue +0.5 only once remaining 0.875s was spent");
            e.transform.position = player.transform.position + Vector3.right * 14;
            Physics.SyncTransforms();
            Combat(e, false);
            effects.NotifyCombatInteraction();
            double from = Elapsed();
            double contact = Now;
            while (Now - contact < 6)
                yield return null;
            Near(5, Elapsed() - from, "recent contact at 14m only credits five seconds");
            e.transform.position += Vector3.right * .01f;
            Physics.SyncTransforms();
            effects.NotifyCombatInteraction();
            from = Elapsed();
            yield return new WaitForSeconds(1);
            Near(from, Elapsed(), "14.01m excluded even with fresh contact");
            effects.enabled = false;
            yield return new WaitForSeconds(2);
            effects.enabled = true;
            Near(from, Elapsed(), "disabled interval excluded");
            r.exits.Add("14m included, 14.01m excluded; five-second contact grace and disabled component checked");
        }
        private static IEnumerator FrozenAttacks()
        {
            Start();
            var e = At();
            Combat(e, true);
            Seed(89.75, Id);
            Call(attack, "RangedAttack");
            var shot = UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Single();
            // Move the recipient out of the projectile's path until the stage has grown.
            e.transform.position = player.transform.position + Vector3.left * 3;
            Physics.SyncTransforms();
            yield return null;
            var g = new Gate();
            using (e.BindDamageGate(g)) Hit(shot, e);
            Equal(10, g.Hits.Single().damage, "flight retains previous stage");
            e.transform.position = player.transform.position + Vector3.forward * 1.2f;
            Physics.SyncTransforms();
            Pair(e, 10.5);
            float chance = Get<float>(effects, "cellProliferationChance");
            Set(effects, "cellProliferationChance", 1f);
            try
            {
                foreach (bool beam in new[] { false, true })
                {
                    Start();
                    e = At(3);
                    Combat(e, true);
                    Seed(89.75, beam ? new[] { Id, "cell_proliferation", "beam_organ" } : new[] { Id, "cell_proliferation" });
                    var gate = new Gate();
                    using (e.BindDamageGate(gate))
                    {
                        Call(attack, "RangedAttack");
                        if (!beam)
                        {
                            UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Single().gameObject.SetActive(false);
                        }
                        yield return new WaitForSeconds(.55f);
                        if (!beam && !gate.Hits.Any(v => v.source.EffectId.Contains("cell_proliferation")))
                            Hit(UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Single(), e);
                    }
                    var reserved = gate.Hits.Where(v => v.source.EffectId.Contains("cell_proliferation")).ToArray();
                    Check(reserved.Length == 1 && Math.Abs(reserved[0].damage - (beam ? 1.75 : 7)) < .00002,
                          "065 crossing doesn't rewrite reserved " + (beam ? "beam" : "volley"));
                }
            }
            finally
            {
                Set(effects, "cellProliferationChance", chance);
            }
        }
        private static IEnumerator BeamHistory()
        {
            Start(Id, "beam_organ");
            var e = At(3);
            Combat(e, true);
            var original = InputSystem.settings;
            var config = UnityEngine.Object.Instantiate(original);
            config.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            config.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = config;
            var keyboard = InputSystem.AddDevice<Keyboard>("065 channel");
            try
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return new WaitForSeconds(1);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                yield return null;
                Check(Get<bool>(attack, "sustainedBeamActive"), "native W channel started");
                double now = Now;
                var clock = Get<object>(Get<object>(effects, "timed"), "decayRuntime");
                Call(clock, "Start", now - .75, double.PositiveInfinity, 90d, 6,
                     new SavedItemStateData { itemId = Id, decayOrganElapsedSeconds = 89.5 });
                Set(attack, "lastSustainedPulseTime", now - .75);
                var gate = new Gate();
                using (e.BindDamageGate(gate)) Call(attack, "TickSustainedBeam", now, .75f);
                r.lateBeam.AddRange(gate.Hits.Select(h => h.damage));
                Check(r.lateBeam.SequenceEqual(new[] { 2.5f, 2.625f, 2.625f }),
                      "queued beam pulses retain scheduled stages, including boundary");
                // Repeated HUD/capture queries cannot advance the clock again.
                double at = Elapsed();
                for (int i = 0; i < 10; i++)
                {
                    attack.ReadBasicAttackDisplay();
                    Near(at, Elapsed(), "same-time reads are idempotent");
                }
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings = original;
                UnityEngine.Object.Destroy(config);
                Call(attack, "StopSustainedBeam", false);
            }
        }
        private static IEnumerator Loadouts()
        {
            var original = new PlayerProgressSaveData();
            LevelUpManager.CaptureProgress(original);
            try
            {
                foreach (var ids in Orders(new[] { Id, Heart, Pressure, Growth, Nerve, Contract }))
                {
                    Reset();
                    player.Stats.ResetBaseStats(true);
                    player.Stats.ResetStats();
                    float basis = Stats.AttackPower;
                    foreach (string id in ids)
                    {
                        Acquire(id);
                        if (id == Id)
                        {
                            // Resume the 065 clock at a known balance, then acquire all later items normally.
                            var rows = inv.CaptureSavedItems();
                            rows.Single(v => v.itemId == Id).decayOrganElapsedSeconds = 269.75;
                            inv.RestoreSavedItems(rows);
                        }
                        if (inv.ContainsItem(Id))
                            Near(269.75, Elapsed(), "later acquisitions preserve the 065 balance");
                    }
                    Stats.SetCurrentHealth(3);
                    Check(inv.AcquiredItems.Select(v => v.ItemId).SequenceEqual(ids), "all six acquisitions retained");
                    var e = At();
                    Combat(e, false);
                    float expected = basis + 3 + 1.5f + 1;
                    Pair(e, expected);
                    Equal(.75f / 1.2f, attack.ReadBasicAttackDisplay().RangedInterval, "059 half health");
                    if (r.acquisitionOrders % 30 == 0)
                    {
                        Save();
                        Continue();
                        Check(inv.AcquiredItems.Select(v => v.ItemId).SequenceEqual(ids), "real save keeps six-item ownership order");
                        Near(269.75, Elapsed(), "fractional combat seconds after continue");
                        Pair(e, expected);
                        Combat(e, true);
                        Elapsed();
                        yield return null;
                        Near(270, Elapsed(), "remaining quarter second completed once after continue");
                        Pair(e, expected + .5f);
                    }
                    r.acquisitionOrders++;
                    if (r.acquisitionOrders % 8 == 0)
                        yield return null;
                }
            }
            finally
            {
                Reset();
                LevelUpManager.RestoreProgress(original);
                player.Stats.ResetBaseStats(true);
                player.Stats.ResetStats();
            }
        }
        private static void MultipliersAndSlots()
        {
            Start();
            Seed(180, Id, "mutant_eye", "rampage_bloodflow", "unstable_core", Heart);
            Stats.SetCurrentHealth(5);
            var rows = inv.CaptureSavedItems();
            var unstable = rows.Single(i => i.itemId == "unstable_core");
            unstable.hasUnstableCoreRoll = true;
            unstable.unstableCoreMultiplier = 1.2f;
            unstable.unstableCoreSecondsRemaining = 4;
            rows.Single(i => i.itemId == "rampage_bloodflow").rampageStacks = 3;
            inv.RestoreSavedItems(rows);
            Pair(At(), (10 + 1 + 2.5 + .75 + 1.5) * 1.2);
            Start();
            Seed(180, Id, "explosive_blood_cell", "double_core", "triple_core");
            Call(attack, "RangedAttack");
            var shots = UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
            Check(shots.Length == 4, "065 plus both cores: four actual projectiles");
            foreach (var shot in shots)
                Equal(11 * .7f * .5f, Get<float>(shot, "damage"), "065 before 049 and per-shot reduction");

            Start();
            Seed(270, Id, "overheated_organ");
            var target = At();
            for (int i = 0; i < 9; i++)
                effects.NotifyBasicAttackPerformed(10, ~0, 8, Vector3.forward);
            var g = new Gate();
            using (target.BindDamageGate(g)) Call(attack, "MeleeAttack");
            Check(g.Hits.Count == 2 && g.Hits[0].source.EffectId.Contains("overheated_organ"), "052 and 065 actual tenth Q");
            Equal(17.25f, g.Hits[0].damage, "overheat copies 150% of grown Q");
            Equal(11.5f, g.Hits[1].damage, "tenth Q retains original basis");
            Start();
            Seed(540, Id, "organ_tentacle");
            target = At();
            g = new Gate();
            var clock = Get<object>(Get<object>(effects, "timed"), "tentacleClock");
            Set(clock, "nextStrike", Now);
            using (target.BindDamageGate(g)) Call(effects, "UpdateTentacleAutoAttack");
            Equal(3, g.Hits.Single().damage, "054 clock uses character attack; no 065 bonus");

            Start(); // no enemy nearby while snapshotting a sub-frame boundary
            foreach (double value in new[] { 0d, 89.999999d, 90d, 449.625d, 539.999999d, 540d, 790d })
            {
                Seed(value, Id);
                double expected = Math.Min(value, 540);
                Save();
                Continue();
                Near(expected, Elapsed(), "serialized double combat time", 1e-9);
                Equal(Stats.AttackPower + (float)Math.Floor(expected / 90) * .5f, attack.ReadBasicAttackDisplay().MeleeDamage,
                      "first damage after continuing near boundary");
            }
            inv.RestoreSavedItems(
                new[] { JsonUtility.FromJson<SavedItemStateData>("{\"itemId\":\"decay_organ\",\"decayOrganElapsedSeconds\":179.75}") });
            Near(179.75, Elapsed(), "legacy saved float duration");
            foreach (double invalid in new[] { -10d, double.NaN, double.PositiveInfinity })
            {
                Seed(invalid, Id);
                Near(0, Elapsed(), "invalid legacy duration normalized");
            }
        }

        private static void ContractGrowth()
        {
            Start();
            Seed(180, Id, Contract, Heart, Pressure, Growth, Nerve);
            Stats.SetCurrentHealth(3);
            for (int i = 0; i < 19; i++)
            {
                var enemy = Enemy(player.transform.position + Vector3.left * 6);
                enemy.SuppressExperienceReward = true;
                enemy.Stats.SetCurrentHealth(1);
                enemy.TakeDamage(2);
                Check(enemy.IsDead, "063 setup credited kill");
                enemy.gameObject.SetActive(false);
            }
            var a = At();
            var b = At();
            b.transform.position += Vector3.right * .2f;
            a.Stats.SetCurrentHealth(1);
            b.Stats.SetCurrentHealth(1);
            Physics.SyncTransforms();
            var observed = new List<float>();
            var gate = new Gate();
            gate.Callback =
                _ => observed.Add(Stats.CurrentHealth);
            using (a.BindDamageGate(gate)) using (b.BindDamageGate(gate)) Call(attack, "MeleeAttack");
            Check(observed.SequenceEqual(new[] { 3f, 4f }) && gate.Hits.All(h => Math.Abs(h.damage - 15.5f) < .00002),
                  "same Q locks 065 and 064 damage as first kill triggers 063");
            Check(Stats.MaxHealth == 7 && Stats.CurrentHealth == 4 && Stats.AttackPower == 13 && Stats.MoveSpeed == 12,
                  "061 and 062 retained during 063 reward");
            Equal(.75f, attack.ReadBasicAttackDisplay().RangedInterval, "059 updates to 4/7");
            a.gameObject.SetActive(false);
            b.gameObject.SetActive(false);
            Pair(At(), 13 + 1 + 9d / 7d);
        }

        private static void FirstAttackAtBoundary()
        {
            Start(Id);
            var enemy = At();
            Combat(enemy, true);
            var clock = Get<object>(Get<object>(effects, "timed"), "decayRuntime");
            Call(clock, "Start", Now - .125d, double.PositiveInfinity, 90d, 6,
                 new SavedItemStateData { itemId = Id, decayOrganElapsedSeconds = 89.875d });
            // No passive Update has settled the threshold yet. The attack itself must settle it.
            float before = enemy.Stats.CurrentHealth;
            Call(attack, "MeleeAttack");
            Call(attack, "MeleeAttack");
            Equal(21, before - enemy.Stats.CurrentHealth, "two Q hits at the first boundary settle exactly 21 HP");
            before = enemy.Stats.CurrentHealth;
            for (int i = 0; i < 2; i++)
            {
                Call(attack, "RangedAttack");
                Hit(UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Single(), enemy);
            }
            Equal(21, before - enemy.Stats.CurrentHealth, "two W hits at the first boundary settle exactly 21 HP");
        }

        private static void ClockHistoryAndReset()
        {
            Start(Id);
            var runtime = Get<object>(Get<object>(effects, "timed"), "decayRuntime");
            const double start = 1000000d;
            Call(runtime, "Start", start, start + 5d, 90d, 6, new SavedItemStateData { itemId = Id, decayOrganElapsedSeconds = 88d });
            Call(runtime, "Observe", start + 130d, double.NegativeInfinity);
            Near(0, (int)Call(runtime, "StacksAt", start + 1.9999), "past pulse before threshold");
            Near(1, (int)Call(runtime, "StacksAt", start + 2d), "past pulse at threshold");
            var state = new SavedItemStateData { itemId = Id };
            Call(runtime, "Capture", state, start + 130d);
            Near(93, state.decayOrganElapsedSeconds, "one late update stops at five-second deadline");
            Call(runtime, "Observe", start + 131d, double.PositiveInfinity);
            Call(runtime, "Observe", start + 130.99d, double.NegativeInfinity);
            Call(runtime, "Capture", state, start + 200d);
            Near(93, state.decayOrganElapsedSeconds, "out-of-order physics exit cannot double-count or continue clock");
            Call(runtime, "Start", start, double.PositiveInfinity, 90d, 6, null);
            Call(runtime, "Observe", start + 540, double.NegativeInfinity);
            for (int rank = 1; rank <= 6; rank++)
            {
                double threshold = start + rank * 90d;
                Near(rank - 1, (int)Call(runtime, "StacksAt", threshold - .000001), "historical pulse just before stage " + rank);
                Near(rank, (int)Call(runtime, "StacksAt", threshold), "historical pulse on stage " + rank);
            }
            Seed(359.5, Id);
            effects.enabled = false;
            Check(inv.RemoveItem(Id), "test-only unequip");
            Acquire(Id);
            Near(0, Elapsed(), "fresh acquisition after disabled removal");
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            float frame = Time.captureDeltaTime, tick = Time.fixedDeltaTime;
            try
            {
                Time.captureDeltaTime = Time.fixedDeltaTime = .25f;
                yield return null;
                FirstAttackAtBoundary();
                ClockHistoryAndReset();
                ContractGrowth();
                MultipliersAndSlots();
                foreach (var cases in new[] { FullDuration(), ExitAndSave(), FrozenAttacks(), BeamHistory(), Loadouts() })
                    while (cases.MoveNext())
                        yield return cases.Current;
            }
            finally
            {
                Reset();
                Time.captureDeltaTime = frame;
                Time.fixedDeltaTime = tick;
            }
        }
    }
}
