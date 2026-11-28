using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Necrocis;
using UnityEngine;
using UnityEngine.UI;
using static NecrocisEditor.HubCombatFixture;
namespace NecrocisEditor
{
    public static class BloodContractItemChecks
    {
        private const string Contract = "blood_contract", Pressure = "blood_pressure_burst", Growth = "forbidden_growth",
                             Nerve = "overclock_nerve";
        private static readonly string[] SetOfFour = { Contract, Pressure, Growth, Nerve };
        private static CharacterStats Stats => player.Stats.RuntimeStats;
        private static PlayerHeartUI hud;
        private static Report report;
        [Serializable]
        private class Report : HubItemReport
        {
            public int acquisitionOrders, diskRestores, realKills;
            public List<string> milestones = new List<string>(), defenses = new List<string>(), edge = new List<string>();
        }
        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("contractItem", report, Cases);
        }
        private static SavedItemStateData Saved() => inv.CaptureSavedItems().Single(s => s.itemId == Contract);
        private static void Start(int capacity, int hp, params string[] ids)
        {
            Reset();
            player.HealthComponent.ResetHealth();
            player.GetComponent<PlayerDamageCoordinator>().BeginLifetime();
            Stats.SetBaseStat(CharacterStatType.MaxHealth, capacity, true);
            Stats.SetBaseStat(CharacterStatType.AttackPower, 10);
            Stats.SetBaseStat(CharacterStatType.AttackSpeed, 1);
            Stats.SetBaseStat(CharacterStatType.MoveSpeed, 10);
            Stats.SetCurrentHealth(hp);
            foreach (var id in ids)
                Acquire(id);
        }
        private static EnemyController EnemyAt(float x = 4) => Enemy(player.transform.position + Vector3.right * x);
        private static void Kill()
        {
            var e = EnemyAt();
            e.SuppressExperienceReward = true;
            e.Stats.SetCurrentHealth(1);
            e.TakeDamage(1);
            if (!e.IsDead)
                throw new InvalidOperationException("fixture kill not credited");
            report.realKills++;
            e.gameObject.SetActive(false);
        }
        private static void Count(int n)
        {
            for (int i = 0; i < n; i++)
                Kill();
        }
        private static DamageResult HitBy(EnemyController attacker, float amount = 1f, bool allow = true)
        {
            if (allow)
                Call(player.HealthComponent, "StopInvincibilityRoutine");
            return player.GetComponent<PlayerDamageCoordinator>().TryApplyIncoming(new EnemyDamageRequest(amount, attacker));
        }
        private static void Bar(int hp, int maximum, string label)
        {
            Equal(hp, Stats.CurrentHealth, label + " current");
            Equal(maximum, Stats.MaxHealth, label + " maximum");
            var hearts = Get<List<Image>>(hud, "heartImages");
            var full = Get<Sprite>(hud, "fullHeartSprite");
            var half = Get<Sprite>(hud, "halfHeartSprite");
            var empty = Get<Sprite>(hud, "emptyHeartSprite");
            var tint = Get<Color>(hud, "emptyHeartTint");
            bool match = hearts.Count == (maximum + 1) / 2;
            for (int i = 0; i < hearts.Count; i++)
            {
                int units = Mathf.Clamp(hp - i * 2, 0, 2);
                match &= hearts[i].gameObject.activeInHierarchy &&
                         hearts[i].sprite == (units == 2      ? full
                                              : units == 1    ? half
                                              : empty != null ? empty
                                                              : full) &&
                         hearts[i].color == (units == 0 && empty == null ? tint : Color.white);
            }
            Check(match, label + " full/half/empty sprites");
        }
        private static void Progress(int total, int hits, string label)
        {
            var s = Saved();
            int gains = Math.Min(total / 20, 4);
            Check(s.bloodContractHealthGainCount == gains && s.bloodContractKillProgress == (gains == 4 ? 0 : total % 20) &&
                      s.bloodContractHitProgress == (gains == 4 ? 0 : hits),
                  label + " saved kill/reward/hit state");
        }
        private static void PrimeThree(EnemyController e)
        {
            for (int i = 0; i < 3; i++)
                HitBy(e, .125f);
            Check(Saved().bloodContractHitProgress == 3, "three eligible fractional hits");
        }
        private static void Hits()
        {
            foreach (float amount in new[] { 1f, 2f })
                foreach (bool identical in new[] { false, true })
                {
                    Start(24, 24, Contract);
                    var source = EnemyAt();
                    for (int i = 1; i <= 8; i++)
                    {
                        Equal(amount + (i % 4 == 0 ? 1 : 0), HitBy(identical ? source : EnemyAt(), amount).HpApplied,
                              "every fourth eligible hit on shared count");
                        Progress(0, i % 4, "regular hit");
                    }
                }
            Start(10, 10, Contract);
            var enemy = EnemyAt();
            foreach (float expected in new[] { 0f, 0f, 0f, 2f })
                Equal(expected, HitBy(enemy, .25f).HpApplied, "same-source quarter damage");
            Bar(8, 10, "fractional fourth hit");
            Progress(0, 0, "after fraction");
            Start(10, 10, Contract);
            enemy = EnemyAt();
            PrimeThree(enemy);
            Acquire("platelet_membrane");
            player.HealthComponent.GrantTemporaryInvincibility(1f);
            Check(HitBy(enemy, 9, false).HpBlock == DamageBlockReason.Invincible, "invincible skips entire charge");
            Check(HitBy(enemy, .5f).HpBlock == DamageBlockReason.Absorbed, "fully shielded contact");
            Progress(0, 3, "blocked contacts do not consume count");
            Equal(2, HitBy(enemy, 1.5f).HpApplied, "partial shield: remaining one plus fourth-hit one");
            Progress(0, 0, "partly shielded fourth hit");
            Start(20, 20, Contract, "exoskeleton", "reflective_skin");
            enemy = EnemyAt();
            var g = new Gate();
            using (enemy.BindDamageGate(g))
            {
                for (int i = 0; i < 3; i++)
                    HitBy(enemy, 4);
                Equal(4, HitBy(enemy, 4).HpApplied, "fourth armored hit adds one after the 25 percent reduction");
            }
            Equal(3, g.Hits.Last().damage, "reflection uses actual fourth hit HP loss");
            Start(10, 10, Contract, "overheated_organ");
            enemy = EnemyAt(9);
            PrimeThree(enemy);
            for (int i = 0; i < 10; i++)
                effects.NotifyBasicAttackPerformed(10, ~0, 8, Vector3.forward);
            Progress(0, 3, "overheat HP cost excluded");
            Bar(9, 10, "overheat fixed cost");
            Start(10, 2, Contract, "split_regeneration");
            inv.SplitRegenerationUsedForRun = false;
            enemy = EnemyAt();
            PrimeThree(enemy);
            var revive = HitBy(enemy, 1);
            Check(revive.Revived && Stats.CurrentHealth == 4, "fourth hit respects actual revival");
            report.defenses.Add(
                "source changes, fractions, shield full/partial, invulnerability, exoskeleton, reflection, 052 cost, revival");
        }

        private static void ReflectedCompletion()
        {
            Start(12, 4, Contract);
            Count(79);
            var attacker = EnemyAt();
            PrimeThree(attacker);
            Acquire("reflective_skin");
            attacker.Stats.SetCurrentHealth(1);
            var hit = HitBy(attacker, 1);
            Equal(2, hit.HpApplied, "fourth hit before kill 80 keeps its surcharge");
            Check(attacker.IsDead, "reflection from fourth hit delivers credited kill 80");
            Progress(80, 0, "completion from reflected damage");
            Bar(6, 16, "fourth hit 7 to 5 plus 80th kill heal to 6");
            Equal(1, HitBy(EnemyAt(7), 1).HpApplied, "next ordinary hit after reflection is normal");
        }

        private static void Credits()
        {
            Start(12, 4);
            Count(3);
            Acquire(Contract);
            Progress(0, 0, "pre-acquisition kills");
            var unmarked = EnemyAt();
            unmarked.Stats.SetCurrentHealth(1);
            unmarked.TakeFloodDamage(2);
            Progress(0, 0, "environment only");
            var marked = EnemyAt();
            marked.Stats.SetCurrentHealth(2);
            marked.TakeDamage(1);
            marked.TakeFloodDamage(2);
            Progress(1, 0, "marked enemy killed by flood receives game kill credit");
            marked.TakeDamage(20);
            Progress(1, 0, "corpse cannot be counted again");
            var companion = EnemyAt();
            companion.Stats.SetCurrentHealth(1);
            companion.TakeCompanionDamage(2, HealthEffectSource.Legacy);
            Progress(2, 0, "companion shared credit");
            foreach (string proc in new[] { "parasitic_bomb", "electric_neural_network" })
            {
                Start(12, 4, Contract);
                Count(78);
                Acquire(proc);
                const string chance = "parasiticBombChance";
                float previous = Get<float>(effects, chance);
                Set(effects, chance, 1f);
                try
                {
                    var first = EnemyAt(2);
                    var second = EnemyAt(2.25f);
                    first.Stats.SetCurrentHealth(1);
                    second.Stats.SetCurrentHealth(1);
                    Physics.SyncTransforms();
                    var gate = new Gate();
                    using (second.BindDamageGate(gate))
                    {
                        gate.Callback =
                            _ =>
                        {
                            var s = Saved();
                            Check(s.bloodContractHealthGainCount == 3 && s.bloodContractKillProgress == 19,
                                  "outer kill registered before " + proc);
                        };
                        first.TakeDamage(3);
                    }
                    Check(first.IsDead && second.IsDead && gate.Hits.Count == 1, "actual nested kill " + proc);
                    Progress(80, 0, "both deaths counted exactly once");
                }
                finally
                {
                    Set(effects, chance, previous);
                }
            }
        }

        private static IEnumerator OrdersAndRewards()
        {
            foreach (var ids in Orders(SetOfFour))
            {
                Start(4, 1, ids);
                foreach (int n in new[] { 19, 1, 20, 20, 19, 1, 1 })
                {
                    int prior = Saved().bloodContractHealthGainCount * 20 + Saved().bloodContractKillProgress;
                    Count(n);
                    int total = prior + n;
                    int gain = Math.Min(4, total / 20);
                    if (report.acquisitionOrders == 0)
                        report.milestones.Add(total + " kills, rewards=" + Saved().bloodContractHealthGainCount +
                                              ", HP=" + Stats.CurrentHealth + "/" + Stats.MaxHealth);
                    Progress(total, 0, "all acquisition orders");
                    Bar(1 + gain, 1 + gain, "one-heart-floor rewards " + total);
                    var view = attack.ReadBasicAttackDisplay();
                    Equal(.75f, view.RangedInterval, "059 sees full HP");
                    Equal(13, Stats.AttackPower, "061 attack preserved");
                    Equal(12, Stats.MoveSpeed, "062 walking preserved");
                }
                Check(inv.AcquiredItems.Select(x => x.ItemId).SequenceEqual(ids), "original acquisition order");
                report.acquisitionOrders++;
                yield return null;
            }
            Start(10, 1, Pressure, Growth, Nerve, Contract);
            Count(19);
            Equal(.75f / 1.4f, attack.ReadBasicAttackDisplay().RangedInterval, "059 critical before 20th");
            Kill();
            Bar(2, 7, "20th");
            Equal(.75f / 1.2f, attack.ReadBasicAttackDisplay().RangedInterval, "059 uses hp2/7");
            Start(10, 3, Growth, Nerve, Pressure, Contract);
            Count(20);
            Bar(4, 7, "half health before reward");
            Equal(.75f, attack.ReadBasicAttackDisplay().RangedInterval, "059 leaves half-health tier");
            Start(4, 1, Contract);
            Count(20);
            Acquire(Growth);
            Acquire(Nerve);
            Bar(2, 2, "earned capacity survives subsequent acquisition of both penalties");
        }

        private static void Continue()
        {
            SaveService.UseStorageRootForTests(report.saveRoot);
            Check(SaveService.TryContinue(GameDifficulty.Normal, out var why) && SaveService.TryRestorePendingSession(out _, out why),
                  "real Normal slot continue " + why);
            report.diskRestores++;
        }
        private static void Save() => Check(SaveService.TrySaveActiveRun(out var why), "disk save " + why);
        private static IEnumerator DiskAndCompletion()
        {
            foreach (var ids in Orders(SetOfFour))
            {
                Reset();
                player.Stats.ResetBaseStats(true);
                player.Stats.ResetStats();
                Stats.SetCurrentHealth(3);
                foreach (var id in ids)
                    Acquire(id);
                Count(79);
                var e = EnemyAt(6);
                PrimeThree(e);
                Bar(6, 9, "79 before save");
                Progress(79, 3, "79 before save");
                Save();
                Continue();
                Progress(79, 3, "79 after resume");
                Bar(6, 9, "79 after resume");
                Check(inv.AcquiredItems.Select(x => x.ItemId).SequenceEqual(ids), "disk item order");
                Equal(2, HitBy(e, 1).HpApplied, "saved third hit means next hit gets one extra");
                Continue();
                Progress(79, 3, "second resume does not double modifiers");
                Kill();
                Progress(80, 0, "80 clears queued fourth hit");
                Bar(7, 10, "completion after 79 restored");
                for (int i = 0; i < 4; i++)
                    Equal(1, HitBy(e, 1).HpApplied, "no extra damage once complete");
                Save();
                Continue();
                Bar(3, 10, "completed save");
                Progress(80, 0, "completed state restored");
                yield return null;
            }
            Start(12, 4, Contract);
            Count(79);
            var enemy = EnemyAt(7);
            PrimeThree(enemy);
            bool sawStat = false, sawHealth = false, testedBoundary = false;
            void OnStat(CharacterStats _, CharacterStatChangedEventArgs args)
            {
                if (args.StatType != CharacterStatType.MaxHealth || testedBoundary)
                    return;
                testedBoundary = true;
                sawStat = true;
                Progress(80, 0, "completion inside max HP notification");
                Equal(8, Stats.CurrentHealth, "heal committed before stat callback");
                // Saving inside this first notification must capture both the increased capacity and heal.
                Save();
                Equal(1, HitBy(enemy, 1).HpApplied, "incoming hit inside 80th kill sees completed contract");
            }
            void OnHealth(CharacterStats _, CharacterHealthChangedEventArgs args)
            {
                sawHealth = true;
                Progress(80, 0, "completed within health callbacks");
            }
            Stats.StatChanged += OnStat;
            Stats.HealthChanged += OnHealth;
            try
            {
                Kill();
            }
            finally
            {
                Stats.StatChanged -= OnStat;
                Stats.HealthChanged -= OnHealth;
            }
            Check(sawStat && sawHealth, "synchronous boundary was exercised");
            Bar(7, 16, "normal hit during completion");
            // This synthetic base 12 is not stored. The slot restores the game's Normal base plus all four bonuses.
            Continue();
            Progress(80, 0, "callback save is complete");
            Bar(8, 14, "callback save includes heal and all four earned HP");
            var legacy = JsonUtility.FromJson<SavedItemStateData>(
                "{\"itemId\":\"blood_contract\",\"bloodContractHealthGainCount\":3,\"bloodContractKillProgress\":19}");
            inv.RestoreSavedItems(new[] { legacy });
            Progress(79, 0, "old slots start with zero hit progress");
            report.edge.Add("kill 80 before same-callback save and incoming hit; reread this slot and legacy 79-kill data");
        }

        private static void FloorRestore()
        {
            Reset();
            player.Stats.ResetBaseStats(true);
            player.Stats.ResetStats();
            var previous = new PlayerProgressSaveData();
            LevelUpManager.CaptureProgress(previous);
            try
            {
                var cap = new SavedStatModifierData { statType = CharacterStatType.MaxHealth, mode = CharacterStatModifierMode.Flat,
                                                      value = 4 - Stats.MaxHealth };
                LevelUpManager.RestoreProgress(
                    new PlayerProgressSaveData { level = 1, levelUpModifiers = new List<SavedStatModifierData> { cap } });
                Stats.AddModifier(cap.statType, cap.value, cap.mode, LevelUpManager.RestoredModifierSource);
                Stats.SetCurrentHealth(1);
                Acquire(Nerve);
                Acquire(Growth);
                Acquire(Contract);
                Acquire(Pressure);
                Count(79);
                Bar(4, 4, "three rewards above actual saved HP floor");
                Save();
                Continue();
                Bar(4, 4, "79 kills saved with floor-binding modifiers");
                Progress(79, 0, "saved floor before completion");
                Kill();
                Bar(5, 5, "fourth reward after low-base continue");
                Save();
                Continue();
                Bar(5, 5, "all four rewards persist above floor");
                Progress(80, 0, "completed floor restore");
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
            Hits();
            ReflectedCompletion();
            Credits();
            var orders = OrdersAndRewards();
            while (orders.MoveNext())
                yield return orders.Current;
            var disk = DiskAndCompletion();
            while (disk.MoveNext())
                yield return disk.Current;
            FloorRestore();
            Reset();
            yield return null;
        }
    }
}
