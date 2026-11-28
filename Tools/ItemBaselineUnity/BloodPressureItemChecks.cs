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
    public static class BloodPressureItemChecks
    {
        private const string Id = "blood_pressure_burst", Heat = "overheated_organ", Spasm = "muscle_spasm", Heart = "hyperplasia_heart",
                             Core = "unstable_core", Flow = "rampage_bloodflow", Repeat = "cell_proliferation";
        [Serializable]
        private class Report : HubItemReport
        {
            public int healthPairs, acquisitionOrders, diskRestores;
            public List<string> cadence = new List<string>(), priority = new List<string>();
        }
        private static Report report;
        private static Keyboard keyboard;
        private static CharacterStats Stats => player.Stats.RuntimeStats;
        private static void Start(params string[] ids)
        {
            Call(attack, "StopSustainedBeam", false);
            Reset();
            Stats.SetBaseStat(CharacterStatType.MaxHealth, 10, true);
            Stats.SetBaseStat(CharacterStatType.AttackPower, 10);
            Stats.SetBaseStat(CharacterStatType.AttackSpeed, 1);
            player.HealthComponent.ResetHealth();
            player.GetComponent<PlayerDamageCoordinator>().BeginLifetime();
            player.FaceDirection(PlayerController.Direction.Up);
            foreach (var id in ids)
                Acquire(id);
        }
        private static float Tier(float hp, float max) => hp * 4 <= max ? 1.4f : hp * 2 <= max ? 1.2f : 1;
        private static void Period(float speed, string name, bool spasm = false, bool beam = false)
        {
            var v = attack.ReadBasicAttackDisplay();
            Equal(.55f / (speed * (spasm ? .8f : 1)), v.MeleeInterval, name + " Q");
            Equal(.75f / speed / (beam ? 3 : 1), v.RangedInterval, name + " W");
        }
        private static void LiveHP(string name) => Period(Tier(Stats.CurrentHealth, Stats.MaxHealth), name);
        private static void Fire()
        {
            Physics.SyncTransforms();
            Call(attack, "RangedAttack");
        }
        private static Projectile[] Shots() => UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None);
        private static void ClearShots()
        {
            foreach (var p in Shots())
                p.gameObject.SetActive(false);
        }
        private static DamageResult Incoming(EnemyController e, float amount, bool endProtection = true)
        {
            if (endProtection)
                Call(player.HealthComponent, "StopInvincibilityRoutine");
            return player.GetComponent<PlayerDamageCoordinator>().TryApplyIncoming(new EnemyDamageRequest(amount, e));
        }
        private static void Boundaries()
        {
            Start(Id);
            Check(!inv.TryAcquireItem(Id, out _), "059 unique");
            for (int max = 1; max <= PlayerHealthRules.MaximumHP; max++)
            {
                Stats.SetBaseStat(CharacterStatType.MaxHealth, max, true);
                for (int hp = 1; hp <= max; hp++)
                {
                    Stats.SetCurrentHealth(hp);
                    float expected = Tier(hp, max);
                    if (Math.Abs(1 / effects.GetAttackCooldownMultiplier() - expected) > .0001 ||
                        Math.Abs(1 / effects.GetAttackCooldownMultiplier(true) - expected) > .0001)
                        throw new InvalidOperationException("HP boundary " + hp + "/" + max);
                    report.healthPairs++;
                }
            }
            Start(Id);
            Stats.SetCurrentHealth(6);
            Period(1, "6/10");
            var e = Enemy(player.transform.position + Vector3.left * 4);
            for (int i = 0; i < 3; i++)
            {
                var hit = Incoming(e, .25f);
                Check(hit.IsUnblockedHit && hit.HpApplied == 0, "accepted fractional hit");
                Period(1, "actual HP still 6");
            }
            Equal(1, Incoming(e, .25f).HpApplied, "four quarters lose one HP");
            Equal(5, Stats.CurrentHealth, "5/10 half health");
            Period(1.2f, "actual threshold at 50%");
            Stats.SetCurrentHealth(3);
            Period(1.2f, "3/10");
            Equal(1, Incoming(e, 1).HpApplied, "one more HP spent");
            Period(1.4f, "last whole heart at 2/10");
            player.Stats.Heal(.6f);
            Period(1.4f, "fractional heal still 2");
            player.Stats.Heal(.4f);
            Period(1.2f, "whole heal to 3");
            player.Stats.Heal(3);
            Period(1, "heal to 6");
        }
        private static void DefensivePartners()
        {
            foreach (string other in new[] { "clot_membrane", "platelet_membrane", "aggregated_platelets", "exoskeleton",
                                             "reflective_skin" })
                foreach (var ids in Orders(new[] { Id, other }))
                {
                    Start(ids);
                    Stats.SetCurrentHealth(6);
                    var e = Enemy(player.transform.position + Vector3.left * 4);
                    if (other == "exoskeleton")
                    {
                        var first = Incoming(e, 1);
                        Check(first.IsUnblockedHit && first.HpApplied == 0, "075 after reduction accumulates");
                        Period(1, "fractional armor damage");
                        Equal(1, Incoming(e, 1).HpApplied, "second armor hit loses one HP");
                    }
                    else if (other == "reflective_skin")
                    {
                        var g = new Gate();
                        using (e.BindDamageGate(g)) Incoming(e, 1);
                        Equal(.75f, g.Hits.Single().damage, "reflection uses one real HP lost");
                    }
                    else
                    {
                        int capacity = other == "aggregated_platelets" ? 2 : 1;
                        var shielded = Incoming(e, capacity);
                        Check(shielded.HpBlock == DamageBlockReason.Absorbed && Stats.CurrentHealth == 6,
                              "shield consumed first without HP loss");
                        Period(1, "shield only");
                        Equal(1, Incoming(e, 1).HpApplied, "first exposed hit");
                    }
                    Period(1.2f, "5/10 after defenses");
                    player.HealthComponent.GrantTemporaryInvincibility(1);
                    Check(Incoming(e, 3, false).HpBlock == DamageBlockReason.Invincible, "invulnerability prevents threshold crossing");
                    Period(1.2f, "invincible");
                    inv.RemoveItem(other);
                    LiveHP("other removal holds tier");
                    inv.RemoveItem(Id);
                    Period(1, "059 removed");
                    report.acquisitionOrders++;
                }
            foreach (string other in new[] { "vital_cell", "vital_organ", "forbidden_growth", "overclock_nerve" })
                foreach (var ids in Orders(new[] { Id, other }))
                {
                    Start(ids);
                    Stats.SetCurrentHealth(5);
                    LiveHP("current maximum from " + other);
                    inv.RemoveItem(other);
                    Equal(10, Stats.MaxHealth, "max restored");
                    LiveHP("tier recomputed after max changed");
                    report.acquisitionOrders++;
                }
            Start(Id);
            Stats.SetCurrentHealth(3);
            Period(1.2f, "3/10");
            Acquire("vital_organ");
            Stats.SetCurrentHealth(3);
            Period(1.4f, "same 3 HP at 3/12");
            inv.RemoveItem("vital_organ");
            Period(1.2f, "3/10 immediately after max removal");
        }
        private static void OffensivePartners()
        {
            var partners = Beams.Concat(Piercing).Concat(Splits).Concat(Walls).Concat(
                new[] { "swift_cell", "elastic_fiber", Spasm, Heat, Core, Flow, Heart, "mutant_eye", "double_core", "triple_core",
                        "hypertrophy_cell", "homing_cell", "laryngeal_nerve", "explosive_blood_cell", "organ_tentacle" });
            foreach (string other in partners)
                foreach (var ids in Orders(new[] { Id, other }))
                {
                    Start(ids);
                    Stats.SetCurrentHealth(5);
                    bool beam = Beams.Contains(other);
                    if (other == Heat)
                        for (int i = 0; i < 4; i++)
                            effects.NotifyBasicAttackPerformed(10, ~0, 8, Vector3.forward);
                    if (other == Flow)
                        Call(Get<object>(Get<object>(effects, "timed"), "rampage"), "Advance", true, 24d, 8f, 4f, 3);
                    float speed = player.Stats.AttackSpeed * 1.2f * (other == Heat ? 1.24f : 1);
                    Period(speed, "live partner " + other, other == Spasm, beam);
                    float basis = other == Heart          ? 11.5f
                                  : other == Flow         ? 10.75f
                                  : other == "mutant_eye" ? 12.5f
                                  : other == Core         ? 10 * effects.GetUnstableCoreMultiplierAt(Time.timeAsDouble)
                                                          : 10;
                    Equal(basis, attack.ReadBasicAttackDisplay().MeleeDamage, "damage separate from 059 " + other);
                    var qTarget = Enemy(player.transform.position + Vector3.forward * 1.3f);
                    var qg = new Gate();
                    using (qTarget.BindDamageGate(qg)) Call(attack, "MeleeAttack");
                    Equal(basis, qg.Hits.Single().damage, "Q contact damage");
                    qTarget.gameObject.SetActive(false);
                    if (beam)
                    {
                        var target = Enemy(Origin + Vector3.forward * 4);
                        var g = new Gate();
                        using (target.BindDamageGate(g)) Fire();
                        Equal(basis * new[] { .2f, .25f, .3f }[Array.IndexOf(Beams, other)], g.Hits.Single().damage,
                              "beam per-pulse damage");
                    }
                    else
                    {
                        Fire();
                        var shots = Shots();
                        Check(shots.Length == (other == "double_core" || other == "laryngeal_nerve" ? 2
                                               : other == "triple_core"                             ? 3
                                                                                                    : 1),
                              "native volley count");
                        var front = shots.First(p => !Get<HealthEffectSource>(p, "damageSource").EffectId.Contains("laryngeal_nerve"));
                        float ratio = other == "double_core" || other == "explosive_blood_cell" ? .7f : other == "triple_core" ? .5f : 1;
                        Equal(basis * ratio, Get<float>(front, "damage"), "W unchanged damage");
                        if (other == "organ_tentacle")
                        {
                            var clock = Get<object>(Get<object>(effects, "timed"), "tentacleClock");
                            var target = Enemy(player.transform.position + Vector3.left);
                            var gate = new Gate();
                            Set(clock, "nextStrike", Time.timeAsDouble);
                            using (target.BindDamageGate(gate)) Call(effects, "UpdateTentacleAutoAttack");
                            Equal(3, gate.Hits.Single().damage, "054 separate damage");
                            Equal(1.2f, inv.CaptureSavedItems().Single(i => i.itemId == other).organTentacleSecondsRemaining,
                                  "054 independent period");
                        }
                    }
                    inv.RemoveItem(other);
                    Period(1.2f, "059 alone after partner removal");
                    inv.RemoveItem(Id);
                    Period(1, "next attack after 059 removal");
                    report.acquisitionOrders++;
                }
            Start(Id, Spasm, Heat, "swift_cell");
            Stats.SetCurrentHealth(2);
            for (int i = 0; i < 9; i++)
                effects.NotifyBasicAttackPerformed(10, ~0, 8, Vector3.forward);
            Period(1.15f * 1.54f * 1.4f, "multiplicative extreme", true);
            Start(Id, Heart);
            Stats.SetCurrentHealth(1);
            Period(1.4f, "059 high tier with heart");
            Equal(12.7f, attack.ReadBasicAttackDisplay().MeleeDamage, "heart continues its own missing-HP curve");
        }
        private static void SelfCostAndRevive()
        {
            foreach (var ids in Orders(new[] { Id, Heat }))
            {
                Start(ids);
                Stats.SetCurrentHealth(6);
                for (int i = 0; i < 9; i++)
                    effects.NotifyBasicAttackPerformed(10, ~0, 8, Vector3.forward);
                Period(1.54f, "before 10th W");
                Fire();
                Equal(5, Stats.CurrentHealth, "fixed 052 HP cost");
                Check(Shots().Length == 1, "accepted tenth W still fires");
                Period(1.2f, "new HP and spent heat reflected for next W");
                report.acquisitionOrders++;
            }
            foreach (var ids in Orders(new[] { Id, "split_regeneration" }))
            {
                Start(ids);
                inv.SplitRegenerationUsedForRun = false;
                Stats.SetCurrentHealth(1);
                Period(1.4f, "before lethal damage");
                var e = Enemy(player.transform.position + Vector3.right * 3);
                var result = Incoming(e, 5);
                Check(result.Revived && Stats.CurrentHealth == 4, "revival at HP 4");
                Period(1.2f, "instant revive went to middle tier");
                report.acquisitionOrders++;
            }
        }
        private static void LethalCostDuringBeam()
        {
            Start(Id, Heat, "split_regeneration", "aggregated_platelets", Beams[1]);
            inv.SplitRegenerationUsedForRun = false;
            Stats.SetCurrentHealth(1);
            for (int i = 0; i < 9; i++)
                effects.NotifyBasicAttackPerformed(10, ~0, 8, Vector3.forward);
            var shield = inv.CaptureSavedItems().Single(v => v.itemId == "aggregated_platelets");
            Equal(2, shield.plateletMembraneShield, "full shield before lethal cost");
            Period(1.4f * 1.54f, "HP 1 heat nine", beam: true);
            var e = Enemy(Origin + Vector3.forward * 3);
            var g = new Gate();
            Set(attack, "lastAttackTime", double.NegativeInfinity);
            Set(attack, "lastBasicAttackEventTime", double.NegativeInfinity);
            using (e.BindDamageGate(g)) Call(attack, "TickSustainedBeam", Time.timeAsDouble, .75f / (1.54f * 1.4f));
            Check(inv.SplitRegenerationUsedForRun && Stats.CurrentHealth == 4, "052 spends HP 1 and revives immediately at 4");
            Equal(2.5f, g.Hits.Single().damage, "already accepted tenth beam still lands after revival");
            Equal(2, inv.CaptureSavedItems().Single(v => v.itemId == "aggregated_platelets").plateletMembraneShield,
                  "HP cost leaves shield intact");
            Period(1.2f, "new 059 tier and spent heat for following pulse", beam: true);
            Call(attack, "StopSustainedBeam", false);
        }
        private static void Keys(params Key[] keys) => InputSystem.QueueStateEvent(keyboard, new KeyboardState(keys));
        private static IEnumerator NativeInputs()
        {
            var old = InputSystem.settings;
            var config = UnityEngine.Object.Instantiate(old);
            config.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            config.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = config;
            keyboard = InputSystem.AddDevice<Keyboard>("059 real keyboard");
            float dt = Time.captureDeltaTime;
            try
            {
                yield return new WaitForSeconds(.65f);
                foreach (int hp in new[] { 10, 5, 2 })
                    foreach (bool melee in new[] { false, true })
                    {
                        Start(Id);
                        Stats.SetCurrentHealth(hp);
                        float speed = Tier(hp, 10);
                        Time.captureDeltaTime = .0125f / speed;
                        Keys();
                        yield return null;
                        Set(attack, "lastMeleeTime", double.NegativeInfinity);
                        Set(attack, "lastAttackTime", float.NegativeInfinity);
                        double previous = double.NegativeInfinity;
                        var stamps = new List<double>();
                        for (int frame = 0; frame < 258; frame++)
                        {
                            if (frame % 2 == 0)
                                Keys(melee ? Key.Q : Key.W);
                            else
                                Keys();
                            yield return null;
                            double stamp = melee ? Get<double>(attack, "lastMeleeTime") : Get<double>(attack, "lastAttackTime");
                            if (stamp != previous)
                            {
                                previous = stamp;
                                stamps.Add(Time.timeAsDouble);
                            }
                        }
                        double expected = (melee ? .55 : .75) / speed;
                        Check(stamps.Count >= 4, "at least four real key attacks");
                        var gaps = stamps.Zip(stamps.Skip(1), (a, b) => b - a).ToArray();
                        Check(gaps.All(g => Math.Abs(g - expected) < .0001), "mapped input period");
                        report.cadence.Add(hp + "/10 " + (melee ? "Q " : "W ") + string.Join(", ", gaps.Select(x => x.ToString("F4"))));
                    }
                foreach (int hp in new[] { 10, 5, 2 })
                {
                    Start(Id, Beams[1]);
                    Stats.SetCurrentHealth(hp);
                    float speed = Tier(hp, 10);
                    Time.captureDeltaTime = .0125f / speed;
                    Keys();
                    yield return null;
                    var target = Enemy(Origin + Vector3.forward * 4);
                    var g = new Gate();
                    Set(attack, "lastAttackTime", double.NegativeInfinity);
                    Keys(Key.W);
                    using (target.BindDamageGate(g)) for (int i = 0; i < 74; i++) yield return null;
                    Check(g.Hits.Count >= 4 && g.Hits.All(h => Math.Abs(h.damage - 2.5) < .0001), "held beam actual contacts");
                    var gaps = g.Hits.Zip(g.Hits.Skip(1), (a, b) => b.time - a.time).ToArray();
                    Check(gaps.All(v => Math.Abs(v - .25f / speed) < .0001), "beam actual cadence at HP " + hp);
                    report.cadence.Add(hp + "/10 beam " + string.Join(", ", gaps.Select(v => v.ToString("F4"))));
                    Keys();
                    yield return null;
                }
                Time.captureDeltaTime = .01f;
                foreach (bool melee in new[] { false, true })
                    foreach (string change in new[] { "loseHP", "heal", "acquire", "remove" })
                    {
                        bool lowFirst = change == "heal" || change == "acquire" || change == "remove";
                        Start(change == "acquire" ? Array.Empty<string>() : new[] { Id });
                        Stats.SetCurrentHealth(lowFirst ? 5 : 10);
                        Keys();
                        yield return null;
                        Set(attack, "lastMeleeTime", double.NegativeInfinity);
                        Set(attack, "lastAttackTime", float.NegativeInfinity);
                        var key = melee ? Key.Q : Key.W;
                        Keys(key);
                        yield return null;
                        double first = melee ? Get<double>(attack, "lastMeleeTime") : Get<double>(attack, "lastAttackTime");
                        Keys();
                        yield return new WaitForSeconds(melee ? .47f : .64f);
                        if (change == "loseHP")
                            Incoming(Enemy(player.transform.position + Vector3.left * 4), 5);
                        if (change == "heal")
                            player.Stats.Heal(1);
                        if (change == "acquire")
                            Acquire(Id);
                        if (change == "remove")
                            inv.RemoveItem(Id);
                        Keys(key);
                        yield return null;
                        double next = melee ? Get<double>(attack, "lastMeleeTime") : Get<double>(attack, "lastAttackTime");
                        Check((next > first) == (change == "loseHP" || change == "acquire"), "mid-wait " + change + " " + key);
                        Keys();
                        yield return null;
                    }
                foreach (string recovery in new[] { "regeneration_fragment", "recovery_factor", "regenerative_marrow" })
                    foreach (var ids in Orders(new[] { Id, recovery }))
                    {
                        string mode = ids[0] == Id ? "Q" : "W";
                        Start(ids);
                        Stats.SetCurrentHealth(5);
                        Enemy(player.transform.position + Vector3.left * 3);
                        effects.NotifyCombatInteraction();
                        Keys();
                        yield return null;
                        Set(attack, "lastMeleeTime", Time.timeAsDouble);
                        Set(attack, "lastAttackTime", Time.time);
                        Keys(mode == "Q" ? Key.Q : Key.W);
                        yield return null;
                        DueRecovery(recovery);
                        double lastQ = Time.timeAsDouble - .50, lastW = Time.timeAsDouble - .68;
                        Set(attack, "lastMeleeTime", lastQ);
                        Set(attack, "lastAttackTime", lastW);
                        Call(attack, "HandleAttackInput");
                        Equal(6, Stats.CurrentHealth, "settle scheduled heal before " + mode);
                        Check(mode == "Q" ? Get<double>(attack, "lastMeleeTime") == lastQ : Get<double>(attack, "lastAttackTime") == lastW,
                              "same-frame healed HP rejects otherwise-ready " + mode);
                        report.priority.Add(recovery + " before " + mode);
                        report.acquisitionOrders++;
                        Keys();
                        yield return null;
                    }
                Start(Id, "recovery_factor");
                Stats.SetCurrentHealth(5);
                Enemy(player.transform.position + Vector3.left * 3);
                effects.NotifyCombatInteraction();
                Keys();
                yield return null;
                Set(attack, "lastAttackTime", Time.timeAsDouble);
                Keys(Key.W);
                Keys();
                yield return null;
                Check(InputManager.Instance.RangedAttackAction.WasPressedThisFrame() &&
                          !InputManager.Instance.RangedAttackAction.IsPressed(),
                      "W tapped and released within a single frame");
                DueRecovery("recovery_factor");
                double tapLast = Time.timeAsDouble - .68d;
                Set(attack, "lastAttackTime", tapLast);
                Call(attack, "HandleAttackInput");
                Check(Stats.CurrentHealth == 6 && Get<double>(attack, "lastAttackTime") == tapLast,
                      "due heal precedes same-frame W tap as well as held input");
                Start(Id, Beams[1], "regeneration_fragment");
                Stats.SetCurrentHealth(2);
                var enemy = Enemy(Origin + Vector3.forward * 4);
                Enemy(player.transform.position + Vector3.left * 3);
                effects.NotifyCombatInteraction();
                Keys();
                yield return null;
                Set(attack, "lastAttackTime", float.NegativeInfinity);
                var gate = new Gate();
                using (enemy.BindDamageGate(gate))
                {
                    Keys(Key.W);
                    yield return null;
                    Check(Get<bool>(attack, "sustainedBeamActive"), "native channel active");
                    DueRecovery("regeneration_fragment");
                    double last = Time.timeAsDouble - .19;
                    Set(attack, "lastSustainedPulseTime", last);
                    int hits = gate.Hits.Count;
                    Call(attack, "HandleAttackInput");
                    Equal(3, Stats.CurrentHealth, "same-frame heal before held beam");
                    Check(last == Get<double>(attack, "lastSustainedPulseTime") && gate.Hits.Count == hits,
                          "pulse waits for longer healed interval");
                    yield return new WaitForSeconds(.28f);
                    Check(gate.Hits.Count > hits, "beam resumes at middle tier");
                    report.priority.Add("recovery before beam; due pulse deferred");
                }
                Keys();
                yield return null;
                Start(Id, "vital_organ");
                Stats.SetCurrentHealth(3);
                Period(1.4f, "3/12 before saving");
                Check(SaveService.TrySaveActiveRun(out var why), "save low HP before native input " + why);
                inv.RemoveItem(Id);
                player.Stats.Heal(20);
                SaveService.UseStorageRootForTests(report.saveRoot);
                Check(SaveService.TryContinue(GameDifficulty.Normal, out why) && SaveService.TryRestorePendingSession(out _, out why),
                      "restore before native shots " + why);
                Equal(3, Stats.CurrentHealth, "saved 3 HP");
                Equal(12, Stats.MaxHealth, "saved 12 max");
                report.diskRestores++;
                Keys();
                yield return new WaitForSeconds(.15f);
                Set(attack, "lastAttackTime", double.NegativeInfinity);
                Keys(Key.W);
                yield return null;
                double firstShot = Get<double>(attack, "lastAttackTime");
                Keys();
                yield return new WaitForSeconds(.55f);
                Keys(Key.W);
                yield return null;
                double gap = Get<double>(attack, "lastAttackTime") - firstShot;
                Check(gap >= .5357 && gap < .62, "first two native W inputs after restore show critical tier");
                Keys();
                yield return null;
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings = old;
                UnityEngine.Object.Destroy(config);
                Time.captureDeltaTime = dt;
                Reset();
            }
        }
        private static void DueRecovery(string id)
        {
            var clock = Get<object>(Get<object>(effects, "timed"), "recoveryRuntime");
            var stage = clock.GetType().GetProperty("Stage").GetValue(clock);
            Call(clock, "SetStage", stage, Time.timeAsDouble, new SavedItemStateData { itemId = id, recoveryFactorCooldownRemaining = 0 });
        }
        private static IEnumerator OtherClocks()
        {
            float chance = Get<float>(effects, "cellProliferationChance");
            Set(effects, "cellProliferationChance", 1f);
            try
            {
                foreach (var ids in Orders(new[] { Repeat, Id }))
                {
                    Start(ids);
                    Stats.SetCurrentHealth(2);
                    Fire();
                    ClearShots();
                    yield return new WaitForSeconds(.33f);
                    Check(Shots().Length == 0, "extra shot not accelerated by +40%");
                    player.Stats.Heal(8);
                    yield return new WaitForSeconds(.21f);
                    Check(Shots().Length == 1, "one reserved shot after half second");
                    Equal(7, Get<float>(Shots().Single(), "damage"), "reserved attack remains 70%");
                    report.acquisitionOrders++;
                }
            }
            finally
            {
                Set(effects, "cellProliferationChance", chance);
            }
        }
        private static void SkillCooldowns()
        {
            var skills = player.GetComponent<PlayerClassSkillController>();
            var previous = new PlayerProgressSaveData();
            LevelUpManager.CaptureProgress(previous);
            try
            {
                LevelUpManager.RestoreProgress(new PlayerProgressSaveData { level = 20, job = JobType.Mage });
                skills.ApplyJob(JobType.Mage);
                var periods = new List<float>();
                foreach (bool equipped in new[] { false, true })
                {
                    Start(equipped ? new[] { Id } : Array.Empty<string>());
                    Stats.SetCurrentHealth(2);
                    Enemy(player.transform.position + Vector3.forward * 2);
                    Set(skills, "nextSkill1ReadyTime", float.NegativeInfinity);
                    Set(skills, "nextSkill2ReadyTime", float.NegativeInfinity);
                    Call(skills, "TryUseSkill1");
                    Call(skills, "TryUseSkill2");
                    float e = Get<float>(skills, "nextSkill1ReadyTime") - Time.time,
                          r = Get<float>(skills, "nextSkill2ReadyTime") - Time.time;
                    Check(e > 0 && r > 0, "both actual skill casts started their cooldowns");
                    if (equipped)
                    {
                        Equal(periods[0], e, "059 leaves E cooldown unchanged");
                        Equal(periods[1], r, "059 leaves R cooldown unchanged");
                    }
                    else
                    {
                        periods.Add(e);
                        periods.Add(r);
                    }
                    skills.StopAllCoroutines();
                }
            }
            finally
            {
                LevelUpManager.RestoreProgress(previous);
                skills.ApplyJob(previous.job);
            }
        }
        private static void Disk()
        {
            foreach (var ids in new[] { new[] { Id }, new[] { Id, "vital_organ" }, new[] { "vital_organ", Id }, new[] { Id, Heat, Spasm },
                                        new[] { Spasm, Heat, Id }, new[] { Id, Heart }, new[] { Beams[1], Id },
                                        new[] { Id, "platelet_membrane" }, new[] { "vital_organ" }, Array.Empty<string>() })
            {
                Start(ids);
                bool has = ids.Contains(Id);
                float hp = ids.Contains("vital_organ") ? 3 : ids.Contains(Heat) ? 5 : ids.Contains(Heart) ? 1 : 6;
                Stats.SetCurrentHealth(hp);
                if (ids.Contains(Heat))
                    for (int i = 0; i < 4; i++)
                        effects.NotifyBasicAttackPerformed(10, ~0, 8, Vector3.forward);
                var view = attack.ReadBasicAttackDisplay();
                float max = Stats.MaxHealth;
                Check(SaveService.TrySaveActiveRun(out var why), "write actual Normal slot " + why);
                inv.ClearAllItems();
                Acquire(Id);
                Stats.SetCurrentHealth(1);
                SaveService.UseStorageRootForTests(report.saveRoot);
                Check(SaveService.TryContinue(GameDifficulty.Normal, out why) && SaveService.TryRestorePendingSession(out _, out why),
                      "read actual Normal slot " + why);
                Check(inv.AcquiredItems.Select(x => x.ItemId).SequenceEqual(ids), "exact disk ownership/order");
                Equal(hp, Stats.CurrentHealth, "current HP restored");
                Equal(max, Stats.MaxHealth, "maximum HP restored");
                Equal(view.MeleeInterval, attack.ReadBasicAttackDisplay().MeleeInterval, "restored Q period");
                Equal(view.RangedInterval, attack.ReadBasicAttackDisplay().RangedInterval, "restored W period");
                float speed = (has ? Tier(hp, max) : 1) * (ids.Contains(Heat) ? 1.24f : 1);
                Period(speed, "saved tier derived from restored HP", ids.Contains(Spasm), ids.Contains(Beams[1]));
                Stats.SetCurrentHealth(max);
                Period(ids.Contains(Heat) ? 1.24f : 1, "restored passive responds to full HP", ids.Contains(Spasm), ids.Contains(Beams[1]));
                report.diskRestores++;
            }
        }
        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("pressureItem", report, Cases);
        }
        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            var point = Get<Transform>(attack, "firePoint");
            var anchor = new GameObject("059 beam fixture");
            anchor.transform.position = Origin;
            try
            {
                Set(attack, "firePoint", anchor.transform);
                Boundaries();
                DefensivePartners();
                OffensivePartners();
                SelfCostAndRevive();
                LethalCostDuringBeam();
                var native = NativeInputs();
                while (native.MoveNext())
                    yield return native.Current;
                var echoes = OtherClocks();
                while (echoes.MoveNext())
                    yield return echoes.Current;
                SkillCooldowns();
                Disk();
            }
            finally
            {
                Reset();
                Set(attack, "firePoint", point);
                UnityEngine.Object.Destroy(anchor);
                player.HealthComponent.ResetHealth();
            }
        }
    }
}
