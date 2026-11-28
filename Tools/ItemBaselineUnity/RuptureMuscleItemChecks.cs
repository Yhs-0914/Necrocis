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
    public static class RuptureMuscleItemChecks
    {
        private const string Id = "rupture_muscle", Repeat = "cell_proliferation", Heat = "overheated_organ", Beam = "beam_organ";
        [Serializable]
        private class Report : HubItemReport
        {
            public int orders, diskRestores, combinedHits, repeatHits, splitLaunches, combinedCount;
            public List<float> latePulses = new List<float>();
            public List<string> priorities = new List<string>();
        }
        private static Report r;
        private static CharacterStats Stats => player.Stats.RuntimeStats;
        private static double Now => Time.timeAsDouble;
        private static SavedItemStateData Saved() => inv.CaptureSavedItems().Single(v => v.itemId == Id);
        public static void Run()
        {
            r = new Report();
            HubItemPlayMode.Run("ruptureItem", r, Cases);
        }
        private static void Start(params string[] ids)
        {
            Call(attack, "StopSustainedBeam", false);
            Reset();
            player.HealthComponent.ResetHealth();
            player.GetComponent<PlayerDamageCoordinator>().BeginLifetime();
            Stats.SetBaseStat(CharacterStatType.MaxHealth, 10, true);
            Stats.SetBaseStat(CharacterStatType.AttackSpeed, 1);
            Stats.SetBaseStat(CharacterStatType.AttackPower, 10);
            Stats.SetBaseStat(CharacterStatType.MoveSpeed, 10);
            player.FaceDirection(PlayerController.Direction.Up);
            foreach (var id in ids)
                Acquire(id);
        }
        private static void Near(double expected, double actual, string label, double tolerance = .00002)
        {
            if (Math.Abs(expected - actual) > tolerance)
                throw new InvalidOperationException(label + " expected=" + expected + " actual=" + actual);
            Check(true, label);
        }
        private static void Q() => Call(attack, "MeleeAttack");
        private static void W() => Call(attack, "RangedAttack");
        private static Projectile[] Shots() => UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
        private static EnemyController At(float distance = 1.2f) => Enemy(player.transform.position + Vector3.forward * distance);
        private static void CombatCheck(int attacks, float basis = 10, float movement = 10)
        {
            Check(Saved().ruptureMuscleAttacks == attacks, "exact number of retained attack units " + attacks);
            Near(movement - (attacks / 2) * .15f, Stats.MoveSpeed, "live walking stat");
            Near(basis + (attacks / 2), attack.ReadBasicAttackDisplay().MeleeDamage, "next Q damage");
        }
        private static void Seed(int count, double remaining, params string[] ids) =>
            inv.RestoreSavedItems(ids.Select(id => new SavedItemStateData { itemId = id, ruptureMuscleAttacks = id == Id ? count : 0,
                                                                            ruptureMuscleDecayRemaining = id == Id ? remaining : 0 })
                                      .ToArray());
        private static void Alternating()
        {
            foreach (int mode in new[] { 0, 1, 2 })
            {
                Start(Id);
                var foe = At();
                var gate = new Gate();
                using (foe.BindDamageGate(gate)) for (int i = 0; i < 9; i++)
                {
                    if (mode == 0 || mode == 2 && i % 2 == 0)
                        Q();
                    else
                    {
                        W();
                        Hit(Shots().Single(), foe);
                    }
                    Near(10 + Math.Min(3, i / 2), gate.Hits.Last().damage, "current hit retains its pre-count damage");
                    CombatCheck(Math.Min(6, i + 1));
                }
            }
            Start(Id);
            Q();
            W();
            CombatCheck(2);
            Check(!inv.TryAcquireItem(Id, out _), "one equipment instance");
            var before = new List<float>();
            void Observe(CharacterStats _, CharacterStatChangedEventArgs ev)
            {
                if (ev.StatType == CharacterStatType.MoveSpeed)
                    before.Add(Stats.MoveSpeed);
            }
            Stats.StatChanged += Observe;
            try
            {
                Q();
                Q();
            }
            finally
            {
                Stats.StatChanged -= Observe;
            }
            Check(before.Count == 1 && Math.Abs(before[0] - 9.7f) < .00002, "no intermediate unmodified speed when replacing penalty");
        }
        private static IEnumerator Decay()
        {
            Start(Id);
            Q();
            Q();
            Q();
            CombatCheck(3);
            double start = Now;
            while (Now - start < 2.875 - 1e-6)
                yield return null;
            Near(.125, Saved().ruptureMuscleDecayRemaining, "one eighth second left");
            CombatCheck(3);
            yield return null;
            Near(3, Now - start, "exactly three seconds");
            CombatCheck(1);
            while (Now - start < 6 - 1e-6)
                yield return null;
            CombatCheck(0);
            Seed(6, .5, Id);
            yield return null;
            yield return null;
            yield return null;
            CombatCheck(6);
            var ui = player.GetComponent<PlayerItemInventoryUI>();
            ui.SetOpen(true);
            start = Now;
            for (int i = 0; i < 8; i++)
                yield return null;
            Near(start, Now, "pause freezes clock");
            Near(.125, Saved().ruptureMuscleDecayRemaining, "pause freezes remaining");
            ui.SetOpen(false);
            yield return null;
            var foe = At();
            var gate = new Gate();
            using (foe.BindDamageGate(gate)) Q();
            Near(12, gate.Hits.Single().damage, "decay processed before attack exactly at deadline");
            CombatCheck(5);
            Near(3, Saved().ruptureMuscleDecayRemaining, "accepted attack restarts delay");
            Q();
            CombatCheck(6);
            yield return null;
            Q();
            CombatCheck(6);
            Near(3, Saved().ruptureMuscleDecayRemaining, "attack at cap refreshes only the deadline");
            Seed(5, .125, Id);
            var clock = Get<object>(Get<object>(effects, "timed"), "rupture");
            int CountAt(double time) => (int)Call(clock, "AttacksAt", time);
            Check(CountAt(Now + .125) == 3 && CountAt(Now + 3.125) == 1 && CountAt(Now + 6.125) == 0,
                  "long idle frame resolves all elapsed decays including pending odd attack");
            Start(Id);
            Q();
            W();
            CombatCheck(2);
            inv.RemoveItem(Id);
            Near(10, Stats.MoveSpeed, "internal equipment cleanup");
            Acquire(Id);
            CombatCheck(0);
        }
        private static IEnumerator VolleyAndBeam()
        {
            float chance = Get<float>(effects, "cellProliferationChance");
            Set(effects, "cellProliferationChance", 1f);
            try
            {
                Start(Id, "double_core", "triple_core", "laryngeal_nerve", "split_tissue", Repeat);
                var e = At();
                W();
                var initial = Shots();
                Check(initial.Length == 5, "four original forward shots and one rear");
                CombatCheck(1);
                Hit(initial.First(p => !Get<HealthEffectSource>(p, "damageSource").EffectId.Contains("laryngeal_nerve")), e);
                var children = Shots().Where(p => Get<Projectile.SpawnKind>(p, "spawnKind") == Projectile.SpawnKind.SplitChild).ToArray();
                Check(children.Length == 2, "two real split children");
                foreach (var child in children)
                    Hit(child, e);
                CombatCheck(1);
                foreach (var shot in Shots())
                    shot.gameObject.SetActive(false);
                e.gameObject.SetActive(false);
                yield return new WaitForSeconds(.55f);
                Check(Shots().Length == 5, "reserved five-shot volley fired");
                CombatCheck(1);
                Q();
                CombatCheck(2);
                // A normal projectile already in flight and its reserved clone share the old damage even if Q forms a stack.
                Start(Id, Repeat);
                var target = At();
                W();
                var parent = Shots().Single();
                Q();
                CombatCheck(2);
                var g = new Gate();
                using (target.BindDamageGate(g)) Hit(parent, target);
                Near(10, g.Hits.Single().damage, "in-flight damage retained after second attack");
                target.gameObject.SetActive(false);
                yield return new WaitForSeconds(.55f);
                Near(7, Get<float>(Shots().Single(), "damage"), "reserved 050 damage retains launch stage");
                CombatCheck(2);
                Start(Id, Beam, "double_core", "triple_core", "split_tissue", Repeat);
                var recipient = At(2.5f);
                var keyboardSettings = InputSystem.settings;
                var config = UnityEngine.Object.Instantiate(keyboardSettings);
                config.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                config.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                InputSystem.settings = config;
                var keyboard = InputSystem.AddDevice<Keyboard>("066 beam");
                float dt = Time.captureDeltaTime;
                Time.captureDeltaTime = 1f / 60f;
                try
                {
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    yield return new WaitForSeconds(.7f);
                    Set(attack, "lastAttackTime", double.NegativeInfinity);
                    Set(attack, "lastBasicAttackEventTime", double.NegativeInfinity);
                    Set(attack, "sustainedNeedsRelease", false);
                    var gate = new Gate();
                    var seen = new HashSet<(int, uint)>();
                    using (recipient.BindDamageGate(gate))
                    {
                        InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                        for (int i = 0; i < 99; i++)
                        {
                            yield return null;
                            foreach (var p in Shots())
                                if (Get<Projectile.SpawnKind>(p, "spawnKind") == Projectile.SpawnKind.SplitChild &&
                                    seen.Add((p.GetInstanceID(), Get<uint>(p, "launchGeneration"))))
                                    r.splitLaunches++;
                        }
                        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                        yield return null;
                    }
                    var primary = gate.Hits.Where(h => h.source.EffectId.Contains("basic/beam")).ToArray();
                    var repeats = gate.Hits.Where(h => h.source.EffectId.Contains("cell_proliferation")).ToArray();
                    Check(repeats.Length == 20 && repeats.Take(16).All(h => Math.Abs(h.damage - .875) < .00001) &&
                              repeats.Skip(16).All(h => Math.Abs(h.damage - .9625) < .00001),
                          "reserved beam copies its original stack damage");
                    r.combinedHits = primary.Length;
                    r.repeatHits = gate.Hits.Count(h => h.source.EffectId.Contains("cell_proliferation"));
                    r.combinedCount = Saved().ruptureMuscleAttacks;
                    Check(primary.Length == 28 && r.repeatHits > 0 && r.splitLaunches > 0 && r.combinedCount == 3,
                          "seven four-line pulses, real split and repeats, three basic notifications");
                    Check(primary.Take(16).All(h => Math.Abs(h.damage - 1.25) < .00001) &&
                              primary.Skip(16).All(h => Math.Abs(h.damage - 1.375) < .00001),
                          "second counted beam keeps old basis, next pulse benefits");
                    Start(Id, Beam);
                    recipient = At(3);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    yield return new WaitForSeconds(.35f);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.W));
                    yield return null;
                    Check(Get<bool>(attack, "sustainedBeamActive"), "channel for late-pulse check");
                    double now = Now;
                    var timer = Get<object>(Get<object>(effects, "timed"), "rupture");
                    Call(timer, "SetOwned", true, now - 1.5, 3, 3d,
                         new SavedItemStateData { itemId = Id, ruptureMuscleAttacks = 5, ruptureMuscleDecayRemaining = .5 });
                    Set(attack, "lastSustainedPulseTime", now - 1.5);
                    Set(attack, "lastBasicAttackEventTime", now - 1.5);
                    gate = new Gate();
                    using (recipient.BindDamageGate(gate)) Call(attack, "TickSustainedBeam", now, .75f);
                    r.latePulses.AddRange(gate.Hits.Select(h => h.damage));
                    Check(r.latePulses.SequenceEqual(new[] { 3f, 2.75f, 2.75f, 3f, 3f, 3f }),
                          "missed beam periods use scheduled decay and attack counts");
                    CombatCheck(5);
                    Near(3, Saved().ruptureMuscleDecayRemaining, "last scheduled basic timestamp");
                }
                finally
                {
                    InputSystem.RemoveDevice(keyboard);
                    InputSystem.settings = keyboardSettings;
                    Time.captureDeltaTime = dt;
                    UnityEngine.Object.Destroy(config);
                    Call(attack, "StopSustainedBeam", false);
                }
            }
            finally
            {
                Set(effects, "cellProliferationChance", chance);
            }
        }
        private static void OverheatPriority()
        {
            foreach (bool initial in new[] { false, true })
                foreach (bool melee in new[] { false, true })
                {
                    Start(Heat);
                    var e = At();
                    for (int i = 0; i < 9; i++)
                        effects.NotifyBasicAttackPerformed(10, ~0, 8, Vector3.forward);
                    if (initial)
                        Acquire(Id);
                    var gate = new Gate();
                    bool changed = false;
                    using (e.BindDamageGate(gate))
                    {
                        gate.Callback = s =>
                        {
                            if (changed || !s.EffectId.Contains(Heat))
                                return;
                            changed = true;
                            if (initial)
                                inv.RemoveItem(Id);
                            Acquire(Id);
                        };
                        if (melee)
                            Q();
                        else
                            W();
                    }
                    Check(changed && Saved().ruptureMuscleAttacks == 0, "new 066 during tenth attack cannot inherit that attack");
                }
            var coord = player.GetComponent<PlayerDamageCoordinator>();
            var health = player.HealthComponent;
            try
            {
                foreach (bool revive in new[] { false, true })
                {
                    Start(Heat);
                    if (revive)
                        Acquire("split_regeneration");
                    inv.SplitRegenerationUsedForRun = false;
                    coord.Bind(null, player.Stats, null, effects);
                    Stats.SetCurrentHealth(1);
                    for (int i = 0; i < 9; i++)
                        effects.NotifyBasicAttackPerformed(10, ~0, 8, Vector3.forward);
                    Acquire(Id);
                    W();
                    Check(player.Stats.IsDead == !revive && Saved().ruptureMuscleAttacks == (revive ? 1 : 0) &&
                              Shots().Length == (revive ? 1 : 0),
                          "only surviving or instantly revived tenth W counts");
                    coord.Bind(player, player.Stats, health, effects);
                    health.ResetHealth();
                    player.ReviveRuntimeStateAfterLoad();
                }
            }
            finally
            {
                coord.Bind(player, player.Stats, health, effects);
            }
            r.priorities.Add("052 lethal cost, instant revival and mid-explosion acquisition/lifetime");
        }
        private static void Save() => Check(SaveService.TrySaveActiveRun(out var why), "write Normal slot " + why);
        private static void Continue()
        {
            SaveService.UseStorageRootForTests(r.saveRoot);
            Check(SaveService.TryContinue(GameDifficulty.Normal, out var why) && SaveService.TryRestorePendingSession(out _, out why),
                  "continue Normal slot " + why);
            r.diskRestores++;
        }
        private static IEnumerator OrdersAndSlots()
        {
            foreach (var group in new[] { new[] { Id, "double_core", "triple_core", Beam, Repeat },
                                          new[] { Id, "blood_pressure_burst", "overclock_nerve", "hyperplasia_heart", "decay_organ" } })
                foreach (var order in Orders(group))
                {
                    Start();
                    player.Stats.ResetBaseStats(true);
                    player.Stats.ResetStats();
                    var basis = Stats.AttackPower;
                    foreach (var id in order)
                    {
                        Acquire(id);
                        if (id == Id)
                            Q(); // Start a half-built stack partway through acquisition order.
                    }
                    var rows = inv.CaptureSavedItems();
                    var decay = rows.FirstOrDefault(x => x.itemId == "decay_organ");
                    if (decay != null)
                    {
                        decay.decayOrganElapsedSeconds = 180;
                        inv.RestoreSavedItems(rows);
                    }
                    Stats.SetCurrentHealth(group.Contains(Beam) ? 5 : 4);
                    bool beam = group.Contains(Beam);
                    float baseMove = beam ? 10 : 12;
                    float expected = beam ? basis : basis + 1.5f + 1;
                    CombatCheck(1, expected, baseMove);
                    var target = At(beam ? 2.5f : 1.2f);
                    var g = new Gate();
                    using (target.BindDamageGate(g))
                    {
                        if (beam)
                            W();
                        else
                            Q();
                    }
                    Check(g.Hits.Count == (beam ? 4 : 1) && g.Hits.All(h => Math.Abs(h.damage - expected * (beam ? .125f : 1)) < .0001),
                          "actual combined pre-count damage");
                    CombatCheck(2, expected, baseMove);
                    Save();
                    Continue();
                    Check(inv.AcquiredItems.Select(i => i.ItemId).SequenceEqual(order), "slot restores exact order");
                    CombatCheck(2, expected, baseMove);
                    Near(3, Saved().ruptureMuscleDecayRemaining, "restored fresh decay clock");
                    if (!beam)
                        Near(.625, attack.ReadBasicAttackDisplay().RangedInterval, "059 stays independent");
                    r.orders++;
                    if (r.orders % 8 == 0)
                        yield return null;
                }
            foreach (int count in new[] { 1, 3, 5, 6 })
            {
                Start();
                Seed(count, .375, Id);
                Save();
                Continue();
                CombatCheck(count, Stats.AttackPower);
                Near(.375, Saved().ruptureMuscleDecayRemaining, "saved partial wait");
                yield return null;
                yield return null;
                yield return null;
                CombatCheck(Math.Max(0, count - 2), Stats.AttackPower);
                Q();
                CombatCheck(Math.Min(6, Math.Max(0, count - 2) + 1), Stats.AttackPower);
            }
            inv.RestoreSavedItems(new[] { JsonUtility.FromJson<SavedItemStateData>("{\"itemId\":\"rupture_muscle\"}") });
            CombatCheck(0, Stats.AttackPower);
        }
        private static IEnumerator OtherAttacks()
        {
            var settings = InputSystem.settings;
            var config = UnityEngine.Object.Instantiate(settings);
            config.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            config.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = config;
            var keyboard = InputSystem.AddDevice<Keyboard>("066 input priority");
            float dt = Time.captureDeltaTime;
            try
            {
                Start(Id);
                Time.captureDeltaTime = .01f;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return new WaitForSeconds(.8f);
                Set(attack, "lastMeleeTime", double.NegativeInfinity);
                Set(attack, "lastAttackTime", double.NegativeInfinity);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Q, Key.W));
                yield return null;
                CombatCheck(1);
                Check(Shots().Length == 0, "simultaneous ready Q/W counts only accepted Q");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Q, Key.W));
                yield return null;
                CombatCheck(2);
                Check(Shots().Length == 1, "cooling Q allows one W");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.Q, Key.W));
                yield return null;
                CombatCheck(2);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings = settings;
                UnityEngine.Object.Destroy(config);
                Time.captureDeltaTime = dt;
            }
            Start(Id);
            var skills = player.GetComponent<PlayerClassSkillController>();
            var e = At();
            var gate = new Gate();
            using (e.BindDamageGate(gate))
            {
                Call(skills, "ExecuteWarriorSkill1Cleave");
                Check(gate.Hits.Count > 0 && Saved().ruptureMuscleAttacks == 0, "real warrior E makes no attack count");
                var cfg = Get<object>(skills, "mageSkill2");
                float prev = Get<float>(cfg, "detonationDelay");
                try
                {
                    Set(cfg, "detonationDelay", .1f);
                    int before = gate.Hits.Count;
                    skills.StartCoroutine((IEnumerator)Call(skills, "ExecuteMageSkill2", e));
                    yield return new WaitForSeconds(.4f);
                    Check(gate.Hits.Count > before && Saved().ruptureMuscleAttacks == 0, "real mage R makes no attack count");
                }
                finally
                {
                    Set(cfg, "detonationDelay", prev);
                }
            }
            Start();
            Seed(4, 3, Id, "rampage_bloodflow", "mutant_eye", "unstable_core", "decay_organ", "overclock_nerve", "hyperplasia_heart");
            var rows = inv.CaptureSavedItems();
            rows.Single(v => v.itemId == "decay_organ").decayOrganElapsedSeconds = 180;
            rows.Single(v => v.itemId == "rampage_bloodflow").rampageStacks = 3;
            var core = rows.Single(v => v.itemId == "unstable_core");
            core.hasUnstableCoreRoll = true;
            core.unstableCoreMultiplier = 1.2f;
            core.unstableCoreSecondsRemaining = 4;
            inv.RestoreSavedItems(rows);
            Stats.SetCurrentHealth(4);
            e = At();
            gate = new Gate();
            using (e.BindDamageGate(gate)) Q();
            Near((10 + 2 + .75 + 2.5 + 1 + 1.5) * 1.2, gate.Hits.Single().damage, "066 is added before 057 multiplier");
            Near(11.7, Stats.MoveSpeed, "062 movement and two full 066 stacks");
            var status =
                player.GetComponent<PlayerStatusEffectController>() ?? player.gameObject.AddComponent<PlayerStatusEffectController>();
            status.ApplyMoveSpeedSlow(.25f, 1);
            Near(11.7 * .75, Stats.MoveSpeed, "flat 066 then percent movement reduction");
            status.CleanseTemporaryDebuffs();
            Start();
            Seed(6, 3, Id, Heat, "explosive_blood_cell");
            for (int i = 0; i < 9; i++)
                effects.NotifyBasicAttackPerformed(10, ~0, 8, Vector3.forward);
            e = At();
            gate = new Gate();
            using (e.BindDamageGate(gate)) W();
            Near(13 * .7 * 1.5, gate.Hits.Single().damage, "052 and 049 use tenth W basis including earlier 066 stacks");
            Near(13 * .7, Get<float>(Shots().Single(), "damage"), "049 actual direct volley at max");
        }

        private static IEnumerator OddSlot()
        {
            Start();
            player.Stats.ResetBaseStats(true);
            player.Stats.ResetStats();
            Acquire(Id);
            Q();
            W();
            Q();
            W();
            Q();
            double attackTime = Now;
            while (Now - attackTime < 2.5 - 1e-9)
                yield return null;
            Near(.5, Saved().ruptureMuscleDecayRemaining, "five natural attacks then idle");
            Save();
            Continue();
            CombatCheck(5, Stats.AttackPower);
            Near(.5, Saved().ruptureMuscleDecayRemaining, "five attacks, half a second remaining after disk restore");
            for (int i = 0; i < 4; i++)
                yield return null;
            CombatCheck(3, Stats.AttackPower);
            Q();
            CombatCheck(4, Stats.AttackPower);
            Seed(6, 0, Id);
            CombatCheck(4, Stats.AttackPower);
            Seed(300, 100, Id);
            CombatCheck(6, Stats.AttackPower);
            Near(3, Saved().ruptureMuscleDecayRemaining, "out-of-range saved data is bounded");
            Start(Id);
            Q();
            W();
            effects.enabled = false;
            Check(inv.RemoveItem(Id), "internal removal while unbound");
            Acquire(Id);
            CombatCheck(0);
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            float dt = Time.captureDeltaTime, fixedDt = Time.fixedDeltaTime;
            try
            {
                Time.captureDeltaTime = Time.fixedDeltaTime = .125f;
                yield return null;
                Alternating();
                OverheatPriority();
                foreach (var test in new[] { Decay(), VolleyAndBeam(), OtherAttacks(), OrdersAndSlots(), OddSlot() })
                    while (test.MoveNext())
                        yield return test.Current;
            }
            finally
            {
                Reset();
                Time.captureDeltaTime = dt;
                Time.fixedDeltaTime = fixedDt;
            }
        }
    }
}
