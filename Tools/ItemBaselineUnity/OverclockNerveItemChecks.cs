using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class OverclockNerveItemChecks
    {
        private const string Nerve = "overclock_nerve", Growth = "forbidden_growth", Pressure = "blood_pressure_burst";
        private static readonly string[] Trio = { Pressure, Growth, Nerve };
        [Serializable]
        private class Report : HubItemReport
        {
            public int healthPairs, acquisitionOrders, diskRestores, callbackSnapshots;
            public List<string> inputChecks = new List<string>();
        }
        private static Report report;
        private static PlayerHeartUI hud;
        private static CharacterStats Stats => player.Stats.RuntimeStats;
        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("nerveItem", report, Cases);
        }

        private static void Start(int max, int hp)
        {
            Reset();
            Stats.SetBaseStat(CharacterStatType.MaxHealth, max, true);
            Stats.SetBaseStat(CharacterStatType.MoveSpeed, 10);
            Stats.SetBaseStat(CharacterStatType.AttackPower, 10);
            Stats.SetBaseStat(CharacterStatType.AttackSpeed, 1);
            Stats.SetCurrentHealth(hp);
        }
        private static float Bonus(int hp, int max, bool owned) => !owned ? 0f : 4 * hp <= max ? .4f : 2 * hp <= max ? .2f : 0f;
        private static void Verify(int hp, int max, float move, float power, bool pressure, string label)
        {
            var view = attack.ReadBasicAttackDisplay();
            float multiplier = 1 + Bonus(hp, max, pressure);
            var hearts = Get<List<Image>>(hud, "heartImages");
            var full = Get<Sprite>(hud, "fullHeartSprite");
            var half = Get<Sprite>(hud, "halfHeartSprite");
            var empty = Get<Sprite>(hud, "emptyHeartSprite");
            var emptyTint = Get<Color>(hud, "emptyHeartTint");
            if (Stats.CurrentHealth != hp || Stats.MaxHealth != max || Stats.IsDead || player.HealthComponent.CurrentHealth != hp ||
                player.HealthComponent.MaxHealth != max || Mathf.Abs(Stats.MoveSpeed - move) > .0001f || Stats.AttackPower != power ||
                Mathf.Abs(view.MeleeInterval - .55f / multiplier) > .0001f || Mathf.Abs(view.RangedInterval - .75f / multiplier) > .0001f)
                throw new InvalidOperationException(label + " actual " + Stats.CurrentHealth + "/" + Stats.MaxHealth +
                                                    " move=" + Stats.MoveSpeed + " power=" + Stats.AttackPower +
                                                    " Q=" + view.MeleeInterval + " W=" + view.RangedInterval);
            bool correct = hearts.Count == (max + 1) / 2;
            for (int i = 0; i < hearts.Count; i++)
            {
                int units = Mathf.Clamp(hp - i * 2, 0, 2);
                Sprite sprite = units == 2 ? full : units == 1 ? half : empty != null ? empty : full;
                Color tint = units == 0 && empty == null ? emptyTint : Color.white;
                correct &= hearts[i].sprite == sprite && hearts[i].color == tint && hearts[i].gameObject.activeInHierarchy;
            }
            Check(correct, label + " HP, movement, attack power, Q/W timers and HUD");
        }

        private static void OrdersAndHealth(int minimum)
        {
            for (int max = minimum; max <= 16; max++)
                for (int hp = 1; hp <= max; hp++)
                {
                    foreach (var ids in Orders(Trio))
                    {
                        Start(max, hp);
                        bool nerve = false, growth = false, pressure = false;
                        int current = hp;
                        foreach (string id in ids)
                        {
                            Acquire(id);
                            nerve |= id == Nerve;
                            growth |= id == Growth;
                            pressure |= id == Pressure;
                            int capacity = Math.Max(1, max - (nerve ? 2 : 0) - (growth ? 2 : 0));
                            current = Math.Min(capacity, current);
                            Verify(current, capacity, nerve ? 12 : 10, growth ? 13 : 10, pressure,
                                   "after " + id + " from " + hp + "/" + max);
                        }
                        Check(inv.AcquiredItems.Select(x => x.ItemId).SequenceEqual(ids) && !inv.TryAcquireItem(Nerve, out _),
                              "ownership order and non-stacking 062");
                        report.acquisitionOrders++;
                    }
                    report.healthPairs++;
                }
        }

        private static void Partners()
        {
            foreach (string moveItem in new[] { "elastic_fiber", "active_fiber" })
                foreach (var order in Orders(new[] { moveItem, Nerve }))
                {
                    Start(10, 5);
                    foreach (var id in order)
                        Acquire(id);
                    Verify(5, 8, moveItem == "active_fiber" ? 13 : 12.5f, 10, false, "flat move partner");
                    report.acquisitionOrders++;
                }
            Start(10, 5);
            var source = new object();
            Stats.AddModifier(CharacterStatType.MoveSpeed, .5f, CharacterStatModifierMode.PercentAdd, source);
            Acquire(Nerve);
            Verify(5, 8, 18, 10, false, "flat +2 before +50%");
            var status =
                player.GetComponent<PlayerStatusEffectController>() ?? player.gameObject.AddComponent<PlayerStatusEffectController>();
            status.ApplyMoveSpeedSlow(.25f, 1f);
            Verify(5, 8, 15f, 10, false, "player slow applies to increased speed");
            status.CleanseTemporaryDebuffs();
            Stats.RemoveModifiersFromSource(source);
            Verify(5, 8, 12, 10, false, "temporary multipliers released");
        }
        private static void Atomic(int maximum, int hp, bool growth)
        {
            Start(maximum, hp);
            Acquire(Pressure);
            if (growth)
                Acquire(Growth);
            int oldMax = (int)Stats.MaxHealth, nextMax = Math.Max(1, maximum - (growth ? 4 : 2)),
                nextHp = Math.Min((int)Stats.CurrentHealth, nextMax);
            int statSignals = 0, hpSignals = 0;
            void OnChange()
            {
                float speed = 1 + Bonus(nextHp, nextMax, true);
                var v = attack.ReadBasicAttackDisplay();
                Check(Stats.MoveSpeed == 12 && player.MoveSpeed == 12 && Stats.MaxHealth == nextMax && Stats.CurrentHealth == nextHp &&
                          Mathf.Abs(v.MeleeInterval - .55f / speed) < .0001f && Mathf.Abs(v.RangedInterval - .75f / speed) < .0001f,
                      "new HP, movement and 059 cadence inside synchronous notification");
            }
            void StatChanged(CharacterStats _, CharacterStatChangedEventArgs e)
            {
                if (e.StatType != CharacterStatType.MaxHealth && e.StatType != CharacterStatType.MoveSpeed)
                    return;
                statSignals++;
                OnChange();
            }
            void HealthChanged(CharacterStats _, CharacterHealthChangedEventArgs e)
            {
                hpSignals++;
                OnChange();
                Check(!e.IsHealthCost, "maximum HP transition is not an attack cost");
            }
            Stats.StatChanged += StatChanged;
            Stats.HealthChanged += HealthChanged;
            try
            {
                Acquire(Nerve);
            }
            finally
            {
                Stats.StatChanged -= StatChanged;
                Stats.HealthChanged -= HealthChanged;
            }
            Check(statSignals == (oldMax != nextMax ? 2 : 1) && hpSignals == (oldMax != nextMax ? 1 : 0),
                  "one signal per changed stat or capacity");
            report.callbackSnapshots += statSignals + hpSignals;
        }

        private static IEnumerator WaitingInputs()
        {
            var original = InputSystem.settings;
            var config = UnityEngine.Object.Instantiate(original);
            config.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            config.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = config;
            var keyboard = InputSystem.AddDevice<Keyboard>("062 cooldown inputs");
            float old = Time.captureDeltaTime;
            Time.captureDeltaTime = .01f;
            try
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return new WaitForSeconds(.7f);
                foreach (bool growth in new[] { false, true })
                    foreach (bool melee in new[] { false, true })
                    {
                        // 5/10 -> 5/8 or 3/12 -> 3/10, the latter with 061 already held.
                        Start(growth ? 14 : 10, growth ? 3 : 5);
                        Acquire(Pressure);
                        if (growth)
                            Acquire(Growth);
                        string clock = melee ? "lastMeleeTime" : "lastAttackTime";
                        Key key = melee ? Key.Q : Key.W;
                        Set(attack, clock, double.NegativeInfinity);
                        InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                        yield return null;
                        double first = Get<double>(attack, clock);
                        Check(!double.IsNegativeInfinity(first), "native first attack input fired");
                        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                        float fast = (melee ? .55f : .75f) / (growth ? 1.4f : 1.2f), slow = (melee ? .55f : .75f) / (growth ? 1.2f : 1f);
                        while (Time.timeAsDouble - first < (fast + slow) / 2 - .015d)
                            yield return null;
                        Acquire(Nerve);
                        InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                        yield return null;
                        double elapsed = Time.timeAsDouble - first;
                        Check(elapsed >= fast && elapsed < slow && Get<double>(attack, clock) == first,
                              "new HP lengthens existing attack wait");
                        report.inputChecks.Add(key + " after 062 at " + elapsed.ToString("F2") + "s, threshold " +
                                               (growth ? "25%" : "50%"));
                        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                        while (Time.timeAsDouble - first < slow + .015d)
                            yield return null;
                        InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                        yield return null;
                        Check(Get<double>(attack, clock) > first, "native attack fires after new deadline");
                        InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                        yield return null;
                    }
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings = original;
                Time.captureDeltaTime = old;
                UnityEngine.Object.Destroy(config);
            }
        }

        private static void Disk(int minimum)
        {
            var original = new PlayerProgressSaveData();
            LevelUpManager.CaptureProgress(original);
            try
            {
                foreach (int baseMaximum in new[] { 10, minimum })
                    foreach (var ids in Orders(Trio).Concat(new[] { new[] { Nerve }, new[] { Pressure, Nerve }, new[] { Nerve, Pressure },
                                                                    new[] { Pressure, Growth } }))
                    {
                        Reset();
                        player.Stats.ResetBaseStats(true);
                        player.Stats.ResetStats();
                        float baseMove = Stats.MoveSpeed, basePower = Stats.AttackPower;
                        var progress = new PlayerProgressSaveData { level = 1, levelUpModifiers = new List<SavedStatModifierData>() };
                        if (Stats.MaxHealth != baseMaximum)
                        {
                            var change =
                                new SavedStatModifierData { statType = CharacterStatType.MaxHealth, mode = CharacterStatModifierMode.Flat,
                                                            value = baseMaximum - Stats.MaxHealth };
                            progress.levelUpModifiers.Add(change);
                            Stats.AddModifier(change.statType, change.value, change.mode, LevelUpManager.RestoredModifierSource);
                        }
                        LevelUpManager.RestoreProgress(progress);
                        int hp = baseMaximum == 10 ? 3 : 1;
                        Stats.SetCurrentHealth(hp);
                        foreach (string id in ids)
                            Acquire(id);
                        bool nerve = ids.Contains(Nerve), growth = ids.Contains(Growth), pressure = ids.Contains(Pressure);
                        int max = Math.Max(1, baseMaximum - (nerve ? 2 : 0) - (growth ? 2 : 0));
                        hp = Math.Min(max, hp);
                        Verify(hp, max, baseMove + (nerve ? 2 : 0), basePower + (growth ? 3 : 0), pressure, "before writing Normal slot");
                        Check(SaveService.TrySaveActiveRun(out var why), "write Normal slot " + why);
                        inv.ClearAllItems();
                        for (int pass = 0; pass < 2; pass++)
                        {
                            SaveService.UseStorageRootForTests(report.saveRoot);
                            Check(SaveService.TryContinue(GameDifficulty.Normal, out why) &&
                                      SaveService.TryRestorePendingSession(out _, out why),
                                  "read Normal slot " + why);
                            Check(inv.AcquiredItems.Select(i => i.ItemId).SequenceEqual(ids), "disk ownership and acquisition order");
                            Verify(hp, max, baseMove + (nerve ? 2 : 0), basePower + (growth ? 3 : 0), pressure, "after continue");
                            report.diskRestores++;
                        }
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

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            hud = UnityEngine.Object.FindFirstObjectByType<PlayerHeartUI>();
            OrdersAndHealth(1);
            Partners();
            Atomic(10, 10, false);
            Atomic(10, 5, false);
            Atomic(14, 3, true);
            Atomic(2, 1, false);
            Atomic(2, 1, true);
            var inputs = WaitingInputs();
            while (inputs.MoveNext())
                yield return inputs.Current;
            Disk(2);
            yield return null;
        }
    }
}
