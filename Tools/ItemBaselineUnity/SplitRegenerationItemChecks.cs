using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Necrocis;
using UnityEngine;
using UnityEngine.UI;
using static NecrocisEditor.HubCombatFixture;

namespace NecrocisEditor
{
    public static class SplitRegenerationItemChecks
    {
        private const string Split = "split_regeneration", Shield = "platelet_membrane", Armor = "exoskeleton",
            Skin = "reflective_skin", Contract = "blood_contract";
        [Serializable] private class Report : HubItemReport
        {
            public int defenseOrders, savedOrders;
            public string readySave, spentSave, removedSave;
            public double savedProtection, resumedProtection;
            public List<double> overlappedDeadlines = new List<double>();
        }
        private static Report report;
        private static CharacterStats Stats => player.Stats.RuntimeStats;
        private static bool Spent => inv.SplitRegenerationUsedForRun;

        public static void Run()
        {
            report = new Report();
            HubItemPlayMode.Run("revival", report, Cases);
        }

        private static bool resuming;
        private static string resumeCase;
        public static void Continue()
        {
            string[] args = Environment.GetCommandLineArgs();
            int root = Array.IndexOf(args, "-revivalSave"), scenario = Array.IndexOf(args, "-revivalCase");
            if (root < 0 || scenario < 0) throw new ArgumentException("Specify -revivalSave and -revivalCase");
            resumeCase = args[scenario + 1];
            resuming = true;
            report = new Report();
            HubItemPlayMode.Run("revivalContinue", report, Continued, continueFrom:args[root + 1]);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void SetResumeFrameStep()
        {
            if (resuming) Time.captureDeltaTime = 1f / 240;
        }

        private static double Remaining => (double)typeof(Health).GetProperty("RevivalProtectionRemaining",
            HubCombatFixture.Fields).GetValue(player.HealthComponent);

        private static string CopySlot(string name)
        {
            string dest = report.saveRoot + "-" + name;
            foreach (string file in Directory.GetFiles(report.saveRoot, "*", SearchOption.AllDirectories))
            {
                string copy = Path.Combine(dest, Path.GetRelativePath(report.saveRoot, file));
                Directory.CreateDirectory(Path.GetDirectoryName(copy));
                File.Copy(file, copy);
            }
            return dest;
        }

        private static void Arrange(params string[] order)
        {
            Reset();
            player.HealthComponent.ResetHealth();
            inv.SplitRegenerationUsedForRun = false;
            Stats.SetBaseStat(CharacterStatType.MaxHealth, 10, true);
            foreach (string id in order) Acquire(id);
            Stats.SetCurrentHealth(1);
        }

        private static DamageResult Take(float amount, EnemyController enemy = null) =>
            player.TryTakeDamage(new EnemyDamageRequest(amount, enemy));

        private static void Save()
        {
            Check(SaveService.TrySaveActiveRun(out var why), "write Normal slot " + why);
        }

        private static void Load()
        {
            SaveService.UseStorageRootForTests(report.saveRoot);
            Check(SaveService.TryContinue(GameDifficulty.Normal, out var why) &&
                SaveService.TryRestorePendingSession(out _, out why), "read Normal slot " + why);
        }

        private static IEnumerator Cases(PlayerController owner)
        {
            Begin(owner);
            foreach (var order in Orders(new[]{Split, Shield, Armor, Skin, Contract}))
            {
                Arrange(order);
                var enemy = Enemy(Origin);
                var gate = new Gate();
                using (enemy.BindDamageGate(gate))
                {
                    Check(Take(4, enemy).HpBlock == DamageBlockReason.Absorbed && !Spent, "full shield preserves revival");
                    Check(Take(4, enemy).Revived && Spent, "exposed armored hit revives at one HP");
                    Equal(4, Stats.CurrentHealth, "resurrected HP");
                    Check(gate.Hits.Count == 0, "shield and net-gain revival do not reflect");
                    Check(Take(4, enemy).HpBlock == DamageBlockReason.Invincible, "next hit meets revival protection");
                    Check(inv.CaptureSavedItems().Single(x => x.itemId == Contract).bloodContractHitProgress == 1, "only the exposed hit advances contract");
                }
                report.defenseOrders++;
            }
            foreach (var order in Orders(new[]{Split, Shield, Skin}))
            {
                Arrange(order);
                var enemy = Enemy(Origin);
                Check(Take(1, enemy).HpBlock == DamageBlockReason.Absorbed, "deplete shield before saving");
                Save();
                inv.ClearAllItems();
                Load();
                Check(inv.AcquiredItems.Select(x=>x.ItemId).SequenceEqual(order) && !Spent, "unused ticket and acquisition order restored");
                Equal(0, inv.CaptureSavedItems().Single(x=>x.itemId==Shield).plateletMembraneShield,"shield stays spent");
                Check(Take(1, enemy).Revived && Spent, "restored unused ticket works once");
                Save();
                inv.ClearAllItems();
                Load();
                Check(Spent && inv.AcquiredItems.Select(x=>x.ItemId).SequenceEqual(order), "spent ticket and item order restored");
                Equal(4, Stats.CurrentHealth,"restored actual HP");
                Check(inv.RemoveItem(Split), "remove after revival");
                Acquire(Split);
                Check(!effects.TryConsumeSplitRegeneration(4, 10, out _), "reacquisition cannot renew ticket");
                report.savedOrders++;
            }
            Arrange(Split);
            for (int max = 1; max <= 4; max++)
            {
                Stats.SetBaseStat(CharacterStatType.MaxHealth, max, true);
                Stats.SetCurrentHealth(1);
                Check(Take(2).Revived, "lethal at maximum " + max);
                Equal(max, Stats.CurrentHealth, "revival respects maximum " + max);
                if (max != 4) Arrange(Split);
            }
            Time.captureDeltaTime = 1f / 32;
            var timing = CheckTiming();
            while (timing.MoveNext()) yield return timing.Current;

            LevelUpManager.ResetProgress();
            Arrange(Armor, Split);
            Save();
            report.readySave = CopySlot("unused");
            Check(Take(4).Revived, "prepare a spent cold slot");
            double start = Time.timeAsDouble;
            while (Time.timeAsDouble < start + .5) yield return null;
            report.savedProtection = Remaining;
            Equal(1, (float)Remaining, "one second of revival protection saved");
            Save();
            report.spentSave = CopySlot("used");
            Check(inv.RemoveItem(Split), "remove 073 during protection");
            Save();
            report.removedSave = CopySlot("removed");
        }

        private static IEnumerator CheckTiming()
        {
            foreach (double delay in new[]{.125, 1.125})
            {
                LevelUpManager.ResetProgress();
                Arrange(Split);
                double start = Time.timeAsDouble;
                bool snapshot = false;
                void Observe(CharacterStats _, CharacterHealthChangedEventArgs change)
                {
                    if (snapshot || change.CurrentValue != 4) return;
                    snapshot = true;
                    Check(Spent && player.HealthComponent.IsInvincible, "HP observer sees spent ticket and protection");
                    Save();
                    Check(Take(9).HpBlock == DamageBlockReason.Invincible, "nested damage cannot defeat revived HP");
                }
                Stats.HealthChanged += Observe;
                try { Check(Take(4).Revived && snapshot, "revival published atomically"); }
                finally { Stats.HealthChanged -= Observe; }
                Load();
                Equal(1.5f, (float)Remaining, "slot written from revival HP callback");
                while (Time.timeAsDouble < start + delay) yield return null;
                LevelUpManager.AddResolvedEnemyKillExp(LevelUpManager.GetExpRequired());
                var ui = UnityEngine.Object.FindFirstObjectByType<LevelUpStackChoiceUI>();
                var panel = Get<GameObject>(ui, "stackChoicePanel");
                Check(panel.activeInHierarchy, "actual level-up menu opened within revival window");
                int choice = Get<List<LevelUpRewardType>>(ui, "currentChoices").FindIndex(type =>
                    type != LevelUpRewardType.MaxHealth && type != LevelUpRewardType.RestoreHealth);
                Get<Button[]>(ui, "statButtons")[choice].onClick.Invoke();
                Check(!panel.activeInHierarchy, "real stat choice grants post-level-up protection");
                double end = Math.Max(start + 1.5, Time.timeAsDouble + 1);
                Equal((float)(end - Time.timeAsDouble), (float)Remaining, "later of overlap deadlines");
                report.overlappedDeadlines.Add(Time.timeAsDouble + Remaining - start);
                Save();
                player.HealthComponent.ResetHealth();
                Load();
                Equal((float)(end - Time.timeAsDouble), (float)Remaining, "restore only the merged time left");
                double frozen = Remaining;
                Time.timeScale = 0;
                try { for (int i = 0; i < 4; i++) yield return null; }
                finally { Time.timeScale = 1; }
                Equal((float)frozen, (float)Remaining, "paused time does not spend protection");
                while (Time.timeAsDouble < end)
                {
                    Check(Take(1).HpBlock == DamageBlockReason.Invincible, "pre-deadline incoming blocked");
                    yield return null;
                }
                Equal(1, Take(1).HpApplied, "first hit on expiry");
                Equal(0, (float)Remaining, "ordinary i-frames are not saved as revival");
            }
        }

        private static IEnumerator Continued(PlayerController owner)
        {
            Begin(owner);
            if (resumeCase == "unused")
            {
                Check(inv.ContainsItem(Split) && !Spent && Stats.CurrentHealth == 1, "unused 073 restored");
                Check(Take(4).Revived && Spent && Stats.CurrentHealth == 4, "restored unused ticket rescues once");
            }
            else
            {
                Check(Spent && Stats.CurrentHealth == 4, "spent ticket and four HP restored");
                bool removed = resumeCase == "removed";
                Check(inv.ContainsItem(Split) != removed, "ownership restored independently of spent flag");
                if (resumeCase == "legacy")
                    Equal(0, (float)Remaining, "legacy slot without timer grants no extra protection");
                else
                {
                    report.resumedProtection = Remaining;
                    Check(Remaining > 0 && Remaining <= 1, "cold Continue preserves the time left after loading");
                    Check(Take(4).HpBlock == DamageBlockReason.Invincible, "first in-game hit after Continue blocked");
                    double end = Time.timeAsDouble + Remaining;
                    while (Time.timeAsDouble < end) yield return null;
                    Equal(0, (float)Remaining, "restored protection expires");
                }
                if (removed) Acquire(Split);
                Check(!effects.TryConsumeSplitRegeneration(1, Stats.MaxHealth, out _), "spent ticket never rearms");
            }
            // Keep the actual stats and lethal resolution; isolate the death presentation for the last assertion.
            while (player.HealthComponent.IsInvincible) yield return null;
            var coordinator = player.GetComponent<PlayerDamageCoordinator>();
            Stats.SetCurrentHealth(1);
            coordinator.Bind(null, player.Stats, null, effects);
            try
            {
                var last = coordinator.TryApplyIncoming(new EnemyDamageRequest(4, null));
                Check(last.Died && !last.Revived && Stats.IsDead, "next lethal hit really kills");
            }
            finally
            {
                coordinator.Bind(player, player.Stats, player.HealthComponent, effects);
                player.HealthComponent.ResetHealth();
            }
        }
    }
}
