using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace Necrocis
{
    // 직업 종류 (레벨 10에서 선택)


    /// <summary>
    /// 경험치, 레벨업, 직업 선택을 관리하는 정적 클래스.
    /// 적 처치 → AddExp() → 레벨업 시 OnLevelUp 이벤트 → LevelUpUI에서 스탯 선택.
    /// </summary>
    public static class LevelUpManager
    {
        private static int currentLevel = 1;   // 현재 레벨
        private static int currentExp = 0;     // 현재 누적 경험치
        private static int expRequired = 100;  // 다음 레벨까지 필요 경험치

        private static LevelProgressionConfig progressionConfig;
        private static LevelProgressionConfig expRequirementConfig;
        private static bool expRequirementInitialized;

        public static Action OnLevelUp;       // 레벨업 이벤트 (LevelUpUI가 구독)
        public static Action OnJobSelect;     // 직업 선택 이벤트 (config의 jobSelectionLevel에서 발생)
        public static Action<JobType> OnJobChanged; // 직업 확정 이벤트 (전직 완료 시 발생)
        public static Action<int> OnExpGained; // 경험치 획득 이벤트 (ExpBarUI가 구독)

        // 경험치 추가 (레벨별 배율 적용 후 누적)
        public static void AddExp(int baseAmount)
        {
            EnsureExpRequirementInitialized();
            if (currentLevel >= Config.MaxLevel) return;

            float multiplier = GetExpMultiplier();                     // 레벨 구간별 경험치 배율
            int actualExp = Mathf.RoundToInt(baseAmount * multiplier); // 실제 획득 경험치

            CreditExperience(actualExp);
        }

        // 이전 호출부 호환용: 전역 기본 처치 경험치를 지급합니다.
        public static void AddEnemyKillExp()
        {
            AddEnemyKillExp(Config.EnemyKillExp);
        }

        // 적 설정에 지정된 개별 경험치를 지급합니다.
        public static void AddEnemyKillExp(int amount)
        {
            AddEnemyKillExp(amount, 1f);
        }

        // 적별 보상값과 난이도별 경험치 배율을 함께 적용합니다.
        public static void AddEnemyKillExp(int amount, float rewardMultiplier)
        {
            AddResolvedEnemyKillExp(Mathf.Max(0, Mathf.RoundToInt(Mathf.Max(0, amount) * Mathf.Max(0f, rewardMultiplier))));
        }

        // Already rounded by MonsterBalanceResolver; never apply the player's level gain multiplier.
        public static void AddResolvedEnemyKillExp(int enemyKillExp)
        {
            EnsureExpRequirementInitialized();
            if (currentLevel >= Config.MaxLevel) return;
            if (enemyKillExp <= 0) return;

            CreditExperience(enemyKillExp);
        }

        private static void CreditExperience(int amount)
        {
            currentExp += amount;
            // Save callbacks from the XP HUD must see thresholds and unspent choices together.
            AdvanceEarnedLevels();
            OnExpGained?.Invoke(amount);
            ProcessNextPendingLevelUp();
        }

        private static float GetExpMultiplier()
        {
            return Config.GetExpGainMultiplier(currentLevel, currentJob);
        }

        private static bool statChoiceOpen, jobChoiceDispatched, restoreChoicePresentation;
        private static List<LevelUpRewardType> openStatChoices;
        private static List<LevelUpStatChoice> openLegacyChoices;
        internal static event Action ChoicePresentationReset;
        internal static bool HasOpenStatChoice => statChoiceOpen && !IsWaitingForJobSelection();
        private static int pendingLevelUps; // 대기 중인 레벨업 수 (한번에 여러 레벨 오를 때)

        // 레벨업 가능 여부 확인 (한번에 여러 레벨 오를 수 있으므로 while 사용)
        private static void AdvanceEarnedLevels()
        {
            EnsureExpRequirementInitialized();
            while (currentExp >= expRequired && currentLevel < Config.MaxLevel && !IsWaitingForJobSelection())
            {
                currentExp -= expRequired;
                currentLevel++;
                CalculateExpRequired();
                pendingLevelUps++;
            }

        }

        public static bool HasPendingLevelUp() => pendingLevelUps > 0;

        public static void ProcessNextPendingLevelUp()
        {
            if (pendingLevelUps <= 0) return;
            if (IsWaitingForJobSelection())
            {
                if (jobChoiceDispatched) return;
                jobChoiceDispatched = true;
                pendingLevelUps--;
                OnJobSelect?.Invoke();
                return;
            }
            // A second reward in the same frame queues behind the choice already on screen.
            if (statChoiceOpen) return;
            restoreChoicePresentation = false;
            pendingLevelUps--;
            statChoiceOpen = true;
            AudioManager.Instance?.PlaySFX("LevelUp");
            OnLevelUp?.Invoke();
        }

        internal static void ResumeChoicePresentation()
        {
            if (!restoreChoicePresentation || IsWaitingForJobSelection()) return;
            restoreChoicePresentation = false;
            if (statChoiceOpen) OnLevelUp?.Invoke();
            else ProcessNextPendingLevelUp();
        }

        internal static List<LevelUpRewardType> GetStatChoices(Func<List<LevelUpRewardType>> build)
        {
            if (!statChoiceOpen) return build();
            return openStatChoices ??= build();
        }

        private static void CalculateExpRequired()
        {
            expRequired = Config.GetRequiredExpForCurrentLevel(currentLevel);
            expRequirementConfig = Config;
            expRequirementInitialized = true;
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        internal static void DebugLevelUp()
        {
            EnsureExpRequirementInitialized();
            if (currentLevel >= Config.MaxLevel) return;
            currentLevel++;
            CalculateExpRequired();
            pendingLevelUps++;
            ProcessNextPendingLevelUp();
        }
#endif

        public static int GetCurrentLevel() => currentLevel;
        public static int GetCurrentExp() => currentExp;
        public static int GetExpRequired()
        {
            EnsureExpRequirementInitialized();
            return expRequired;
        }
        public static float GetExpProgress()
        {
            EnsureExpRequirementInitialized();
            return (float)currentExp / expRequired;
        }
        public static int GetJobSelectionLevel() => Config.JobSelectionLevel;
        public static int GetSkillUnlockLevel(int skillSlotIndex) => Config.GetSkillUnlockLevel(skillSlotIndex);
        public static bool IsSkillUnlocked(int skillSlotIndex)
        {
            return currentJob != JobType.None
                && currentLevel >= GetSkillUnlockLevel(skillSlotIndex);
        }

        // ─────────────────────────────────
        // 직업 시스템
        // ─────────────────────────────────

        private static JobType currentJob = JobType.None;                        // 현재 선택한 직업
        private static List<LevelUpStatChoice> selectionHistory = new List<LevelUpStatChoice>(); // 지금까지 선택한 스탯 기록
        private static readonly List<SavedStatModifierData> resolvedModifiers = new List<SavedStatModifierData>();

        public static readonly object RestoredModifierSource = new object();

        // 직업별 고유 스탯 매핑 (레벨 11+ 선택지에서 1번째로 고정 등장)
        private static Dictionary<JobType, LevelUpStatChoice> jobStatMap = new Dictionary<JobType, LevelUpStatChoice>
        {
            [JobType.Warrior] = LevelUpStatChoice.AttackPowerUp,     // 전사 → 공격력
            [JobType.Mage] = LevelUpStatChoice.MagicUp,              // 마법사 → 마력
            [JobType.Archer] = LevelUpStatChoice.AttackSpeedRangeUp  // 궁수 → 공격속도/사거리
        };

        public static List<LevelUpStatChoice> GetRandomChoices()
        {
            if (statChoiceOpen && openLegacyChoices != null) return new List<LevelUpStatChoice>(openLegacyChoices);
            var offers = currentLevel >= Config.JobBasedChoiceStartLevel && currentJob != JobType.None
                ? GetJobBasedChoices() : GetRandomFourChoices();
            if (statChoiceOpen) openLegacyChoices = new List<LevelUpStatChoice>(offers);
            return offers;
        }

        private static List<LevelUpStatChoice> GetRandomFourChoices()
        {
            List<LevelUpStatChoice> allChoices = Enum.GetValues(typeof(LevelUpStatChoice))
                                               .Cast<LevelUpStatChoice>()
                                               .ToList();
            Shuffle(allChoices);
            return allChoices.Take(4).ToList();
        }

        private static List<LevelUpStatChoice> GetJobBasedChoices()
        {
            List<LevelUpStatChoice> result = new List<LevelUpStatChoice>();

            LevelUpStatChoice jobStat = jobStatMap[currentJob];
            result.Add(jobStat);

            LevelUpStatChoice mostSelected = GetMostSelectedStat(exclude: jobStat);
            result.Add(mostSelected);

            List<LevelUpStatChoice> remaining = GetRemainingChoices(result);
            Shuffle(remaining);
            result.Add(remaining[0]);

            remaining = GetRemainingChoices(result);
            Shuffle(remaining);
            result.Add(remaining[0]);

            return result;
        }

        private static LevelUpStatChoice GetMostSelectedStat(LevelUpStatChoice exclude)
        {
            Dictionary<LevelUpStatChoice, int> counts = new Dictionary<LevelUpStatChoice, int>();

            foreach (LevelUpStatChoice choice in selectionHistory)
            {
                if (choice == exclude) continue;
                if (!counts.ContainsKey(choice))
                    counts[choice] = 0;
                counts[choice]++;
            }

            int maxCount = 0;
            List<LevelUpStatChoice> mostSelectedList = new List<LevelUpStatChoice>();

            foreach (var kvp in counts)
            {
                if (kvp.Value > maxCount)
                {
                    maxCount = kvp.Value;
                    mostSelectedList.Clear();
                    mostSelectedList.Add(kvp.Key);
                }
                else if (kvp.Value == maxCount)
                {
                    mostSelectedList.Add(kvp.Key);
                }
            }

            if (mostSelectedList.Count > 0)
                return mostSelectedList[UnityEngine.Random.Range(0, mostSelectedList.Count)];

            List<LevelUpStatChoice> allChoices = Enum.GetValues(typeof(LevelUpStatChoice))
                                               .Cast<LevelUpStatChoice>()
                                               .Where(c => c != exclude)
                                               .ToList();
            return allChoices[UnityEngine.Random.Range(0, allChoices.Count)];
        }

        private static List<LevelUpStatChoice> GetRemainingChoices(List<LevelUpStatChoice> alreadySelected)
        {
            return Enum.GetValues(typeof(LevelUpStatChoice))
                        .Cast<LevelUpStatChoice>()
                        .Where(c => !alreadySelected.Contains(c))
                        .ToList();
        }

        private static void Shuffle<T>(List<T> list)
        {
            for (int i = list.Count - 1; i > 0; i--)
            {
                int randomIndex = UnityEngine.Random.Range(0, i + 1);
                T temp = list[i];
                list[i] = list[randomIndex];
                list[randomIndex] = temp;
            }
        }

        public static void RecordSelection(LevelUpStatChoice choice)
        {
            selectionHistory.Add(choice);
            statChoiceOpen = false;
            openStatChoices = null;
            openLegacyChoices = null;
        }
        public static void RecordResolvedModifier(
            CharacterStatType statType,
            float value,
            CharacterStatModifierMode mode)
        {
            resolvedModifiers.Add(new SavedStatModifierData
            {
                statType = statType,
                value = value,
                mode = mode
            });
        }

        internal static void TrimCapacityGrants(CharacterStats stats, float excess)
        {
            float removed = 0;
            for (int i = resolvedModifiers.Count - 1; i >= 0 && removed < excess; i--)
            {
                var modifier = resolvedModifiers[i];
                if (modifier.statType != CharacterStatType.MaxHealth || modifier.mode != CharacterStatModifierMode.Flat || modifier.value <= 0f) continue;
                float trim = Mathf.Min(excess - removed, modifier.value);
                modifier.value -= trim;
                removed += trim;
            }
            if (removed > 0f)
                stats.AddModifier(CharacterStatType.MaxHealth, -removed, CharacterStatModifierMode.Flat, RestoredModifierSource);
        }

        public static void CaptureProgress(PlayerProgressSaveData target)
        {
            if (target == null)
            {
                return;
            }

            target.level = Mathf.Clamp(currentLevel, 1, Config.MaxLevel);
            target.experience = Mathf.Max(0, currentExp);
            target.job = currentJob;
            // An unchosen job is already recoverable from level and job; count only the remaining stat choices.
            bool unpresentedJob = IsWaitingForJobSelection() && !jobChoiceDispatched && pendingLevelUps > 0;
            target.pendingLevelUpChoices = pendingLevelUps - (unpresentedJob ? 1 : 0);
            target.hasOpenLevelUpChoice = statChoiceOpen;
            target.openStatChoices = statChoiceOpen && openStatChoices != null ? new List<LevelUpRewardType>(openStatChoices) : null;
            target.openLegacyChoices = statChoiceOpen && openLegacyChoices != null ? new List<LevelUpStatChoice>(openLegacyChoices) : null;
            target.selectionHistory = new List<LevelUpStatChoice>(selectionHistory);
            target.levelUpModifiers = new List<SavedStatModifierData>(resolvedModifiers.Count);
            for (int i = 0; i < resolvedModifiers.Count; i++)
            {
                SavedStatModifierData source = resolvedModifiers[i];
                target.levelUpModifiers.Add(new SavedStatModifierData
                {
                    statType = source.statType,
                    value = source.value,
                    mode = source.mode
                });
            }
        }

        public static void RestoreProgress(PlayerProgressSaveData source)
        {
            source ??= new PlayerProgressSaveData();
            bool jobChanged = currentJob != source.job;
            currentJob = source.job;
            currentLevel = Mathf.Clamp(source.level, 1, Config.MaxLevel);
            currentExp = Mathf.Max(0, source.experience);
            statChoiceOpen = source.hasOpenLevelUpChoice && currentLevel > 1;
            pendingLevelUps = Mathf.Clamp(source.pendingLevelUpChoices, 0, Math.Max(0, currentLevel - 1 - (statChoiceOpen ? 1 : 0)));
            jobChoiceDispatched = IsWaitingForJobSelection();
            openStatChoices = statChoiceOpen && source.openStatChoices?.Count == 5
                && source.openStatChoices.Distinct().Count() == 5 && source.openStatChoices.All(choice => Enum.IsDefined(typeof(LevelUpRewardType), choice))
                ? new List<LevelUpRewardType>(source.openStatChoices) : null;
            openLegacyChoices = statChoiceOpen && source.openLegacyChoices?.Count == 4
                && source.openLegacyChoices.Distinct().Count() == 4 && source.openLegacyChoices.All(choice => Enum.IsDefined(typeof(LevelUpStatChoice), choice))
                ? new List<LevelUpStatChoice>(source.openLegacyChoices) : null;
            restoreChoicePresentation = statChoiceOpen || pendingLevelUps > 0;
            ChoicePresentationReset?.Invoke();
            CalculateExpRequired();
            if (currentLevel < Config.MaxLevel)
            {
                if (!IsWaitingForJobSelection()) currentExp = Mathf.Min(currentExp, Mathf.Max(0, expRequired - 1));
            }
            else
            {
                currentExp = 0;
            }

            selectionHistory.Clear();
            if (source.selectionHistory != null)
            {
                selectionHistory.AddRange(source.selectionHistory);
            }

            resolvedModifiers.Clear();
            if (source.levelUpModifiers != null)
            {
                for (int i = 0; i < source.levelUpModifiers.Count; i++)
                {
                    SavedStatModifierData modifier = source.levelUpModifiers[i];
                    if (modifier == null)
                    {
                        continue;
                    }

                    resolvedModifiers.Add(new SavedStatModifierData
                    {
                        statType = modifier.statType,
                        value = modifier.value,
                        mode = modifier.mode
                    });
                }
            }

            if (jobChanged)
            {
                OnJobChanged?.Invoke(currentJob);
            }

            OnExpGained?.Invoke(0);
        }

        public static void ResetProgress()
        {
            RestoreProgress(new PlayerProgressSaveData());
        }

        public static void SetJob(JobType job)
        {
            if (job == JobType.None || currentJob == job)
            {
                return;
            }

            currentJob = job;
            jobChoiceDispatched = false;
            AudioManager.Instance?.PlaySFX("JobSelect");
            OnJobChanged?.Invoke(currentJob);
            AdvanceEarnedLevels();
        }
        public static void ResetSelectionHistory() => selectionHistory.Clear();
        public static JobType GetCurrentJob() => currentJob;

        internal static LevelProgressionConfig Config
        {
            get
            {
                LevelProgressionConfig difficultyConfig = ProgressionPolicyBindings.ResolveActiveConfig?.Invoke();
                if (difficultyConfig != null)
                {
                    return difficultyConfig;
                }

                if (progressionConfig == null)
                {
                    progressionConfig = Resources.Load<LevelProgressionConfig>(LevelProgressionConfig.DefaultResourcePath);
                    if (progressionConfig == null)
                    {
                        progressionConfig = ScriptableObject.CreateInstance<LevelProgressionConfig>();
                        progressionConfig.hideFlags = HideFlags.HideAndDontSave;
                    }
                }

                return progressionConfig;
            }
        }

        private static void EnsureExpRequirementInitialized()
        {
            LevelProgressionConfig activeConfig = Config;
            if (expRequirementInitialized && expRequirementConfig == activeConfig)
            {
                return;
            }

            CalculateExpRequired();
        }

        private static bool IsWaitingForJobSelection()
        {
            return currentLevel >= Config.JobSelectionLevel && currentJob == JobType.None;
        }
    }
}
