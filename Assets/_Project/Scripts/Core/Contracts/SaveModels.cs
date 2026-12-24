using System;
using System.Collections.Generic;

namespace Necrocis
{
    [Serializable]
    public sealed class ProfileSaveData
    {
        public int schemaVersion = SaveSchema.CurrentVersion;
        public bool normalCampaignCompleted;
        public bool hardUnlocked;
        public BossProgressSaveData bossDiscoveries = new BossProgressSaveData();
        public int normalClearCount;
        public int hardClearCount;
        public GameDifficulty lastSelectedDifficulty = GameDifficulty.Normal;
        public GameDifficulty lastPlayedDifficulty = GameDifficulty.Normal;
        public long lastSavedUtcTicks;
    }

    [Serializable]
    public sealed class RunSaveData
    {
        public int schemaVersion = SaveSchema.CurrentVersion;
        public string saveId;
        public GameDifficulty difficulty;
        public bool isActive;
        public bool campaignStarted;
        public bool campaignCompleted;
        public long currency;
        public PlayerProgressSaveData player = new PlayerProgressSaveData();
        public BossProgressSaveData bosses = new BossProgressSaveData();
        public ResumeCheckpointSaveData checkpoint = new ResumeCheckpointSaveData();
        public WorldRunSaveData world = new WorldRunSaveData();
        public CampaignBalanceMetrics balanceMetrics = new CampaignBalanceMetrics();
        public long playTimeSeconds;
        public long lastSavedUtcTicks;
    }

    [Serializable]
    public sealed class PlayerProgressSaveData
    {
        public int level = 1;
        public int experience;
        public JobType job = JobType.None;
        public float currentHealth = -1f;
        public float damageRemainder;
        public float healingRemainder;
        public bool splitRegenerationUsed;
        public double splitRevivalProtectionSecondsRemaining;
        public int pendingLevelUpChoices;
        public bool hasOpenLevelUpChoice;
        public List<LevelUpRewardType> openStatChoices;
        public List<LevelUpStatChoice> openLegacyChoices;
        public List<LevelUpStatChoice> selectionHistory = new List<LevelUpStatChoice>();
        public List<SavedStatModifierData> levelUpModifiers = new List<SavedStatModifierData>();
        public List<SavedItemStateData> items = new List<SavedItemStateData>();
        public List<HealthDeltaRemainderData> healthDeltas = new List<HealthDeltaRemainderData>();
    }

    [Serializable]
    public sealed class SavedStatModifierData
    {
        public CharacterStatType statType;
        public CharacterStatModifierMode mode;
        public float value;
    }

    public enum LinkAttackKind { None = 0, Melee = 1, Ranged = 2 }
    public enum GrotesqueGrowthForm { None = 0, Small = 1, Large = 2 }
    public enum MutationRampageStat { None = 0, AttackPower = 1, MoveSpeed = 2, AttackSpeed = 3 }

    [Serializable]
    public sealed class SavedItemStateData
    {
        public string itemId;
        // Separately stored from milestone counts. A reward earned at the HP cap can grant zero.
        public bool hasRecordedCapacity;
        public float recordedCapacity;
        public int bloodContractKillProgress;
        public int bloodContractHitProgress;
        public int bloodContractHealthGainCount;
        public bool splitRegenerationUsed;
        public double decayOrganElapsedSeconds;
        public int ruptureMuscleAttacks;
        public double ruptureMuscleDecayRemaining;
        public bool imperfectRegenHealPending;
        public double imperfectRegenHealRemaining;
        public double imperfectRegenCooldownRemaining;
        public double severanceReflexSecondsRemaining;
        public double ciliatedSoleBuffRemaining;
        public double ciliatedSoleCooldownRemaining;
        public double afterimageFiberWindowRemaining;
        public double afterimageFiberCooldownRemaining;
        public double elasticJointBuffRemaining;
        public double elasticJointCooldownRemaining;
        public int serumLeechKillProgress;
        public double serumLeechPauseRemaining;
        public double coldBloomCooldownRemaining;
        public double pressurePouchCooldownRemaining;
        public double twinStepCooldownRemaining;
        public LinkAttackKind linkItemLastAttack;
        public int linkItemCount;
        public double linkItemCooldownRemaining;
        public double linkItemWindowRemaining;
        public float plateletMembraneShield;
        public float plateletMembraneCooldownRemaining;
        public float recoveryFactorCooldownRemaining;
        public bool hasUnstableCoreRoll;
        public float unstableCoreMultiplier;
        public double unstableCoreSecondsRemaining;
        public int rampageStacks;
        public float rampageWalkSeconds;
        public float rampageRestSeconds;
        public int overheatStacks;
        public float overheatSecondsRemaining;
        public double electricChainCooldownRemaining;
        public double infectionTransferCooldownRemaining;
        public int macrophageStacks;
        public double macrophageSecondsRemaining;
        public int gluttonousOrganStacks;
        public double gluttonousOrganSecondsRemaining;
        public double berserkCellSecondsRemaining;
        public CharacterStatType frenzyHormoneStat;
        public double frenzyHormoneEffectRemaining;
        public double frenzyHormoneCooldownRemaining;
        public GrotesqueGrowthForm grotesqueGrowthForm;
        public double grotesqueGrowthSecondsRemaining;
        public MutationRampageStat mutationRampageStat;
        public bool mutationRampageIsDebuff;
        public double mutationRampageEffectRemaining;
        public double mutationRampageRollRemaining;
        public bool hasTentacleBindTimer;
        public double tentacleBindSecondsRemaining;
        public bool hasSporeSpawnTimer;
        public double sporeSpawnSecondsRemaining;
        public bool hasOrganTentacleTimer;
        public float organTentacleSecondsRemaining;
    }

    [Serializable]
    public sealed class BossProgressSaveData
    {
        public bool intestineDefeated;
        public bool liverDefeated;
        public bool stomachDefeated;
        public bool lungDefeated;
        public bool finalBossDefeated;

        public bool IsDefeated(BiomeType biome)
        {
            return biome switch
            {
                BiomeType.Intestine => intestineDefeated,
                BiomeType.Liver => liverDefeated,
                BiomeType.Stomach => stomachDefeated,
                BiomeType.Lung => lungDefeated,
                _ => false
            };
        }

        public void SetDefeated(BiomeType biome, bool defeated)
        {
            switch (biome)
            {
                case BiomeType.Intestine:
                    intestineDefeated = defeated;
                    break;
                case BiomeType.Liver:
                    liverDefeated = defeated;
                    break;
                case BiomeType.Stomach:
                    stomachDefeated = defeated;
                    break;
                case BiomeType.Lung:
                    lungDefeated = defeated;
                    break;
            }
        }

        public int DefeatedCount =>
            (intestineDefeated ? 1 : 0)
            + (liverDefeated ? 1 : 0)
            + (stomachDefeated ? 1 : 0)
            + (lungDefeated ? 1 : 0);
    }

    [Serializable]
    public sealed class ResumeCheckpointSaveData
    {
        public string sceneName = SceneNames.Hub;
        public BiomeType biome = BiomeType.None;
        public bool wasInBossRoom;
    }

    [Serializable]
    public sealed class MerchantShopSaveData
    {
        public BiomeType biome;
        public int mapSeed;
        public List<string> itemIds = new List<string>();
        public List<string> purchasedItemIds = new List<string>();
    }

    [Serializable]
    public sealed class WorldMerchantSaveData
    {
        public BiomeType biome;
        public int mapSeed;
        public int x;
        public int y;
    }

    [Serializable]
    public sealed class WorldRunSaveData
    {
        public MonsterVisitSaveData monsterVisit;
        public List<WorldMerchantSaveData> merchants = new List<WorldMerchantSaveData>();
        public List<MerchantShopSaveData> merchantShops = new List<MerchantShopSaveData>();
        public List<BiomeElitePlan> biomeElitePlans = new List<BiomeElitePlan>();
        public List<string> defeatedBiomeEliteIds = new List<string>();
        public List<BiomeType> rewardedRegionBosses = new List<BiomeType>();
        public List<WorldRewardSaveData> rewards = new List<WorldRewardSaveData>();
        public List<RegionRecoverySaveData> recoveryProgress = new List<RegionRecoverySaveData>();
        public List<string> berserkEncounters = new List<string>();
        public int intestineSeed;
        public int liverSeed;
        public int stomachSeed;
        public int lungSeed;
        public int intestineEntryCount;
        public int liverEntryCount;
        public int stomachEntryCount;
        public int lungEntryCount;

        public int GetSeed(BiomeType biome)
        {
            return biome switch
            {
                BiomeType.Intestine => intestineSeed,
                BiomeType.Liver => liverSeed,
                BiomeType.Stomach => stomachSeed,
                BiomeType.Lung => lungSeed,
                _ => 0
            };
        }

        public void SetSeed(BiomeType biome, int value)
        {
            switch (biome)
            {
                case BiomeType.Intestine:
                    intestineSeed = value;
                    break;
                case BiomeType.Liver:
                    liverSeed = value;
                    break;
                case BiomeType.Stomach:
                    stomachSeed = value;
                    break;
                case BiomeType.Lung:
                    lungSeed = value;
                    break;
            }
        }

        public int GetEntryCount(BiomeType biome)
        {
            return biome switch
            {
                BiomeType.Intestine => intestineEntryCount,
                BiomeType.Liver => liverEntryCount,
                BiomeType.Stomach => stomachEntryCount,
                BiomeType.Lung => lungEntryCount,
                _ => 0
            };
        }

        public void SetEntryCount(BiomeType biome, int value)
        {
            value = Math.Max(0, value);
            switch (biome)
            {
                case BiomeType.Intestine:
                    intestineEntryCount = value;
                    break;
                case BiomeType.Liver:
                    liverEntryCount = value;
                    break;
                case BiomeType.Stomach:
                    stomachEntryCount = value;
                    break;
                case BiomeType.Lung:
                    lungEntryCount = value;
                    break;
            }
        }
    }

    public readonly struct ContinueSaveSummary
    {
        public ContinueSaveSummary(
            GameDifficulty difficulty,
            int level,
            JobType job,
            int defeatedBossCount,
            string sceneName,
            long lastSavedUtcTicks)
        {
            Difficulty = difficulty;
            Level = level;
            Job = job;
            DefeatedBossCount = defeatedBossCount;
            SceneName = sceneName;
            LastSavedUtcTicks = lastSavedUtcTicks;
        }

        public GameDifficulty Difficulty { get; }
        public int Level { get; }
        public JobType Job { get; }
        public int DefeatedBossCount { get; }
        public string SceneName { get; }
        public long LastSavedUtcTicks { get; }
    }
}
