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
    public static class ForbiddenGrowthItemChecks
    {
        private const string Growth = "forbidden_growth", Pressure = "blood_pressure_burst";
        private static Report report;
        private static PlayerHeartUI hud;
        private static CharacterStats Stats => player.Stats.RuntimeStats;

        [Serializable]
        private class Report : HubItemReport
        {
            public int healthPairs, acquisitionOrders, diskRestores, notifications;
            public List<string> cooldownInputs = new List<string>();
            public int stackedFloorRestores;
            public List<string> strikes = new List<string>();
        }

        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("growthItem", report, Cases);
        }

        private static float Speed(int hp, int max, bool pressure)
        {
            if (!pressure) return 1f;
            if (4 * hp <= max) return 1.4f;
            return 2 * hp <= max ? 1.2f : 1f;
        }

        private static void Start(int maximum, int hp)
        {
            Reset();
            Stats.SetBaseStat(CharacterStatType.MaxHealth, maximum, true);
            Stats.SetBaseStat(CharacterStatType.AttackPower, 10f);
            Stats.SetBaseStat(CharacterStatType.AttackSpeed, 1f);
            Stats.SetCurrentHealth(hp);
        }

        private static void VerifyState(int hp, int maximum, float power, bool pressure, string label)
        {
            float speed = Speed(hp, maximum, pressure);
            var display = attack.ReadBasicAttackDisplay();
            var health = player.HealthComponent;
            bool matches = Stats.CurrentHealth == hp && Stats.MaxHealth == maximum && health.CurrentHealth == hp &&
                health.MaxHealth == maximum && !Stats.IsDead && Mathf.Abs(Stats.AttackPower - power) < .0001f &&
                Mathf.Abs(1f / effects.GetAttackCooldownMultiplier() - speed) < .0001f &&
                Mathf.Abs(display.MeleeInterval - .55f / speed) < .0001f && Mathf.Abs(display.RangedInterval - .75f / speed) < .0001f;
            if (!matches) throw new InvalidOperationException(label + " expected=" + hp + "/" + maximum + " power=" + power + " speed=" + speed +
                " actual=" + Stats.CurrentHealth + "/" + Stats.MaxHealth + " power=" + Stats.AttackPower + " speed=" + (1f / effects.GetAttackCooldownMultiplier()) +
                " basePower=" + Stats.GetBaseValue(CharacterStatType.AttackPower) + " Q=" + display.MeleeInterval + " W=" + display.RangedInterval);
            Check(matches, label + " HP " + hp + "/" + maximum + ", power " + power + ", speed " + speed);
            var images = Get<List<Image>>(hud, "heartImages");
            var full = Get<Sprite>(hud, "fullHeartSprite");
            var half = Get<Sprite>(hud, "halfHeartSprite");
            var empty = Get<Sprite>(hud, "emptyHeartSprite");
            var tint = Get<Color>(hud, "emptyHeartTint");
            bool heartsMatch = images.Count == (maximum + 1) / 2;
            for (int i = 0; i < images.Count; i++)
            {
                int units = Mathf.Clamp(hp - i * 2, 0, 2);
                Sprite expected = units == 2 ? full : units == 1 ? half : empty != null ? empty : full;
                Color color = units == 0 && empty == null ? tint : Color.white;
                heartsMatch &= images[i].sprite == expected && images[i].color == color && images[i].gameObject.activeInHierarchy;
            }
            Check(heartsMatch, label + " native HUD sprites");
        }

        private static void HealthMatrix()
        {
            for (int maximum = 1; maximum <= 16; maximum++)
            for (int hp = 1; hp <= maximum; hp++)
            {
                int reduced = Math.Max(1, maximum - 2);
                int current = Math.Min(hp, reduced);
                foreach (bool growthFirst in new[] { false, true })
                {
                    Start(maximum, hp);
                    Acquire(growthFirst ? Growth : Pressure);
                    Acquire(growthFirst ? Pressure : Growth);
                    VerifyState(current, reduced, 13f, true, "equipped from " + hp + "/" + maximum);
                    Check(!inv.TryAcquireItem(Growth, out _), "unique item rejects duplicate");
                    if (growthFirst)
                    {
                        inv.RemoveItem(Pressure);
                        VerifyState(current, reduced, 13f, false, "remove pressure first");
                    }
                    inv.RemoveItem(Growth);
                    VerifyState(current, maximum, 10f, !growthFirst, "remove growth without healing");
                    report.acquisitionOrders++;
                }
                report.healthPairs++;
            }
        }

        private static void AtomicChange(int hp)
        {
            Start(10, hp);
            Acquire(Pressure);
            bool equipped = true;
            int count = 0;
            void Observe()
            {
                int maximum = equipped ? 8 : 10;
                int current = Math.Min(8, hp);
                float power = equipped ? 13f : 10f;
                var display = attack.ReadBasicAttackDisplay();
                Check(Stats.MaxHealth == maximum && Stats.CurrentHealth == current && Stats.AttackPower == power &&
                      Mathf.Abs(display.MeleeDamage - power) < .0001f &&
                      Mathf.Abs(display.RangedInterval - .75f / Speed(current, maximum, true)) < .0001f,
                    "complete stats and 059 interval inside synchronous callback");
                count++;
            }
            void OnStat(CharacterStats _, CharacterStatChangedEventArgs args)
            {
                if (args.StatType == CharacterStatType.MaxHealth || args.StatType == CharacterStatType.AttackPower) Observe();
            }
            void OnHealth(CharacterStats _, CharacterHealthChangedEventArgs args)
            {
                Observe();
                Check(!args.IsHealthCost && args.MaxValue != args.PreviousMaxValue, "capacity event");
            }
            Stats.StatChanged += OnStat;
            Stats.HealthChanged += OnHealth;
            try
            {
                Acquire(Growth);
                equipped = false;
                inv.RemoveItem(Growth);
            }
            finally
            {
                Stats.StatChanged -= OnStat;
                Stats.HealthChanged -= OnHealth;
            }
            Check(count == 6, "one max, one power and one health notification per transition");
            report.notifications += count;
        }

        private static void FloorAndPartners()
        {
            Start(2, 1);
            Acquire(Growth);
            VerifyState(1, 1, 13, false, "floor with two base HP");
            Acquire("vital_organ");
            VerifyState(2, 2, 13, false, "growing past floor uses full original penalty");
            inv.RemoveItem("vital_organ");
            VerifyState(1, 1, 13, false, "back to minimum");
            inv.RemoveItem(Growth);
            VerifyState(1, 2, 10, false, "no healing or unearned capacity on removal");
            foreach (var order in Orders(new[] { "vital_organ", Growth, Pressure }))
            {
                Start(10, 5);
                foreach (string id in order) Acquire(id);
                Stats.SetCurrentHealth(3);
                VerifyState(3, 10, 13, true, "heart + both passives");
                inv.RemoveItem(Growth);
                VerifyState(3, 12, 10, true, "exact quarter boosts 059 to +40%");
                Acquire(Growth);
                VerifyState(3, 10, 13, true, "059 back to +20%");
                report.acquisitionOrders++;
            }
            foreach (var order in Orders(new[] { Growth, "overclock_nerve" }))
            {
                Start(4, 1);
                foreach (string id in order) Acquire(id);
                VerifyState(1, 1, 13, false, "two capacity penalties");
                inv.RemoveItem(Growth);
                VerifyState(1, 2, 10, false, "remaining independent penalty");
                report.acquisitionOrders++;
            }
            Start(10, 10);
            Acquire("platelet_membrane");
            Acquire("reflective_skin");
            var shield = inv.CaptureSavedItems().Single(v => v.itemId == "platelet_membrane").plateletMembraneShield;
            var foe = Enemy(player.transform.position + Vector3.left * 2);
            var gate = new Gate();
            using (foe.BindDamageGate(gate)) Acquire(Growth);
            VerifyState(8, 8, 13, false, "full HP after capacity loss");
            Equal(shield, inv.CaptureSavedItems().Single(v => v.itemId == "platelet_membrane").plateletMembraneShield, "capacity change leaves shield full");
            Check(gate.Hits.Count == 0, "no reflected hit from capacity reduction");
        }

        private static void DirectHits()
        {
            Start(10, 5);
            Acquire(Pressure);
            player.FaceDirection(PlayerController.Direction.Up);
            var target = Enemy(player.transform.position + Vector3.forward * 1.2f);
            foreach (string action in new[] { "before", "acquire", "remove" })
            {
                if (action == "acquire") Acquire(Growth);
                if (action == "remove") inv.RemoveItem(Growth);
                var gate = new Gate();
                using (target.BindDamageGate(gate))
                {
                    Call(attack, "MeleeAttack");
                    Call(attack, "RangedAttack");
                    var shot = UnityEngine.Object.FindObjectsByType<Projectile>(FindObjectsSortMode.None).Single();
                    Hit(shot, target);
                }
                float expected = action == "acquire" ? 13 : 10;
                Check(gate.Hits.Count == 2 && gate.Hits.All(h => Mathf.Abs(h.damage - expected) < .0001f), "actual Q and W contact " + action);
                report.strikes.Add(action + ": Q " + gate.Hits[0].damage + ", W " + gate.Hits[1].damage);
            }
        }

        private static IEnumerator Cooldowns()
        {
            var original = InputSystem.settings;
            var config = UnityEngine.Object.Instantiate(original);
            config.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            config.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            InputSystem.settings = config;
            var keyboard = InputSystem.AddDevice<Keyboard>("061 cooldown inputs");
            float originalDelta = Time.captureDeltaTime;
            Time.captureDeltaTime = .01f;
            try
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return new WaitForSeconds(.7f);
                foreach (bool quarter in new[] { false, true })
                foreach (bool equip in new[] { false, true })
                foreach (bool melee in new[] { false, true })
                {
                    int hp = quarter ? 3 : 5;
                    Start(quarter ? 12 : 10, hp);
                    Acquire(Pressure);
                    if (!equip) Acquire(Growth);
                    string clock = melee ? "lastMeleeTime" : "lastAttackTime";
                    var key = melee ? Key.Q : Key.W;
                    Set(attack, clock, double.NegativeInfinity);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                    yield return null;
                    double first = Get<double>(attack, clock);
                    Check(!double.IsNegativeInfinity(first), "first physical keypress fires");
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    double window = quarter ? (melee ? .425 : .58) : (melee ? .50 : .68);
                    while (Time.timeAsDouble < first + window - .015) yield return null;
                    if (equip) Acquire(Growth); else inv.RemoveItem(Growth);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(key));
                    yield return null;
                    double elapsed = Time.timeAsDouble - first;
                    bool fired = Get<double>(attack, clock) > first;
                    float slow = (melee ? .55f : .75f) / (quarter ? 1.2f : 1f);
                    float fast = (melee ? .55f : .75f) / (quarter ? 1.4f : 1.2f);
                    Check(elapsed >= fast && elapsed < slow && fired == !equip, "mid-cooldown input uses new 059 tier");
                    report.cooldownInputs.Add(key + " " + (quarter ? "25%" : "50%") + " " + (equip ? "equip" : "remove")
                        + " at " + elapsed.ToString("F2") + "s fired=" + fired);
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    yield return null;
                }
            }
            finally
            {
                InputSystem.RemoveDevice(keyboard);
                InputSystem.settings = original;
                Time.captureDeltaTime = originalDelta;
                UnityEngine.Object.Destroy(config);
                Reset();
            }
        }

        private static void Disk()
        {
            var original = new PlayerProgressSaveData();
            LevelUpManager.CaptureProgress(original);
            try
            {
                foreach (var ids in new[] { new[] { Growth }, new[] { Pressure, Growth }, new[] { Growth, Pressure },
                    new[] { "vital_organ", Growth, Pressure }, new[] { Pressure, Growth, "vital_organ" }, new[] { Pressure }, Array.Empty<string>() })
                foreach (bool lowMaximum in new[] { false, true })
                {
                    Reset();
                    LevelUpManager.RestoreProgress(new PlayerProgressSaveData());
                    player.Stats.ResetBaseStats(true);
                    player.Stats.ResetStats();
                    float defaultPower = Stats.AttackPower;
                    if (lowMaximum)
                    {
                        // A persisted stat modifier supplies a reproducible pre-item max of 2, including across disk restores.
                        var modifier = new SavedStatModifierData { statType = CharacterStatType.MaxHealth,
                            mode = CharacterStatModifierMode.Flat, value = 2 - Stats.MaxHealth };
                        var progress = new PlayerProgressSaveData { level = 1, levelUpModifiers = new List<SavedStatModifierData> { modifier } };
                        LevelUpManager.RestoreProgress(progress);
                        Stats.AddModifier(modifier.statType, modifier.value, modifier.mode, LevelUpManager.RestoredModifierSource);
                    }
                    foreach (string id in ids) Acquire(id);
                    int max = (int)Stats.MaxHealth;
                    int hp = lowMaximum ? 1 : (int)Math.Ceiling(max / 2f);
                    Stats.SetCurrentHealth(hp);
                    bool hasGrowth = ids.Contains(Growth), hasPressure = ids.Contains(Pressure);
                    if (!hasGrowth)
                    {
                        Acquire(Growth);
                        inv.RemoveItem(Growth);
                    }
                    VerifyState(hp, max, defaultPower + (hasGrowth ? 3 : 0), hasPressure, "before saving");
                    Check(SaveService.TrySaveActiveRun(out var why), "write Normal slot " + why);
                    inv.ClearAllItems();
                    Acquire(Growth);
                    Stats.SetCurrentHealth(1);
                    for (int n = 0; n < 2; n++)
                    {
                        SaveService.UseStorageRootForTests(report.saveRoot);
                        Check(SaveService.TryContinue(GameDifficulty.Normal, out why) && SaveService.TryRestorePendingSession(out _, out why),
                            "continue actual Normal slot " + why);
                        Check(inv.AcquiredItems.Select(e => e.ItemId).SequenceEqual(ids), "restored ownership and exact order");
                        VerifyState(hp, max, defaultPower + (hasGrowth ? 3 : 0), hasPressure, "after disk restore " + n);
                        report.diskRestores++;
                    }
                    if (hasGrowth)
                    {
                        inv.RemoveItem(Growth);
                        VerifyState(hp, (lowMaximum ? 2 : 10) + (ids.Contains("vital_organ") ? 2 : 0),
                            defaultPower, hasPressure, "remove restored acquisition");
                    }
                }
            }
            finally { Reset(); LevelUpManager.RestoreProgress(original); player.Stats.ResetStats(); }
        }

        private static void RetainedFloor()
        {
            var previous = new PlayerProgressSaveData();
            LevelUpManager.CaptureProgress(previous);
            try
            {
                Reset();
                player.Stats.ResetBaseStats(true);
                player.Stats.ResetStats();
                float power = Stats.AttackPower;
                var reducedBase = new SavedStatModifierData { statType = CharacterStatType.MaxHealth,
                    mode = CharacterStatModifierMode.Flat, value = 2 - Stats.MaxHealth };
                LevelUpManager.RestoreProgress(new PlayerProgressSaveData { level = 1, levelUpModifiers = new List<SavedStatModifierData> { reducedBase } });
                Stats.AddModifier(reducedBase.statType, reducedBase.value, reducedBase.mode, LevelUpManager.RestoredModifierSource);
                Stats.SetCurrentHealth(1);
                Acquire(Pressure);
                Acquire(Growth);
                Acquire("overclock_nerve");
                VerifyState(1, 1, power + 3, true, "second HP penalty with retained 061");
                Check(SaveService.TrySaveActiveRun(out var why), "save both penalties at half a heart " + why);
                for (int i = 0; i < 2; i++)
                {
                    SaveService.UseStorageRootForTests(report.saveRoot);
                    Check(SaveService.TryContinue(GameDifficulty.Normal, out why) && SaveService.TryRestorePendingSession(out _, out why),
                        "continue both penalties from disk " + why);
                    Check(inv.AcquiredItems.Select(v => v.ItemId).SequenceEqual(new[] { Pressure, Growth, "overclock_nerve" }),
                        "both penalties and pressure retain ownership and order");
                    VerifyState(1, 1, power + 3, true, "retained floor after continue");
                    report.diskRestores++;
                    report.stackedFloorRestores++;
                }
            }
            finally
            {
                Reset();
                LevelUpManager.RestoreProgress(previous);
                player.Stats.ResetBaseStats(true);
                player.Stats.ResetStats();
            }
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            hud = UnityEngine.Object.FindFirstObjectByType<PlayerHeartUI>();
            HealthMatrix();
            AtomicChange(5);
            AtomicChange(10);
            FloorAndPartners();
            DirectHits();
            var cooldowns = Cooldowns();
            while (cooldowns.MoveNext()) yield return cooldowns.Current;
            Disk();
            RetainedFloor();
            yield return null;
        }
    }
}
