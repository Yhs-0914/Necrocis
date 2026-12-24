using System.Collections.Generic;
using UnityEngine;

namespace Necrocis
{
    // Active five-choice policy. Legacy four-choice callers keep their existing adapter.
    public static partial class LevelUpChoiceService
    {
        public static List<LevelUpRewardType> BuildChoices()
        {
            var pool = new List<LevelUpRewardType>
            {
                LevelUpRewardType.AttackPower, LevelUpRewardType.AttackRange, LevelUpRewardType.AttackSpeed,
                LevelUpRewardType.Magic, LevelUpRewardType.MoveSpeed, LevelUpRewardType.MaxHealth, LevelUpRewardType.RestoreHealth
            };
            // Draw without replacement. Healing stays eligible at full HP.
            const int offered = 5;
            for (int i = 0; i < offered; i++)
            {
                int j = Random.Range(i, pool.Count);
                (pool[i], pool[j]) = (pool[j], pool[i]);
            }
            return pool.GetRange(0, offered);
        }

        public static int? ApplyChoiceTo(IPlayerGrowthRecipient player, bool ownsBioGamble, LevelProgressionConfig config,
            CharacterStatType stat, string source, System.Action<CharacterStatType,float,CharacterStatModifierMode> recordResolved)
            => ApplyRewardTo(player, ownsBioGamble, config, (LevelUpRewardType)stat, source, recordResolved);

        public static int? ApplyRewardTo(IPlayerGrowthRecipient player, bool ownsBioGamble, LevelProgressionConfig config,
            LevelUpRewardType reward, string source, System.Action<CharacterStatType,float,CharacterStatModifierMode> recordResolved)
        {
            if (player == null || !player.IsAvailable || config == null) return null;
            bool heal = reward == LevelUpRewardType.RestoreHealth;
            var stat = (CharacterStatType)reward;
            LevelUpStatValueConfig setting = null;
            if (!heal && !config.TryGetLevelUpStatValue(stat, out setting)) return null;
            int? roll = ownsBioGamble && config.bioGambleEnabled ? config.RollGrowthMultiplier() : (int?)null;
            int multiplier = roll ?? 1;
            if (heal)
            {
                float amount = Mathf.Max(0, config.levelUpHealAmount) * multiplier;
                if (amount > 0f) player.Heal(amount);
            }
            else
            {
                float value = config.GetRuntimeModifierValue(setting) * multiplier;
                if (stat == CharacterStatType.MaxHealth) value = PlayerHealthRules.CapacityGrant(player.MaxHealth, value);
                player.ApplyModifier(new CharacterStatModifier(stat, value, setting.mode, source));
                recordResolved(stat, value, setting.mode);
            }
            return roll;
        }

        public static void RecordSelection(LevelUpRewardType reward)
        {
            LevelUpManager.RecordSelection(reward == LevelUpRewardType.RestoreHealth
                ? LevelUpStatChoice.RestoreHealth : ToLegacyChoice((CharacterStatType)reward));
        }

        public static LevelUpStatChoice ToLegacyChoice(CharacterStatType stat) => stat switch
        {
            CharacterStatType.AttackPower=>LevelUpStatChoice.AttackPowerUp,
            CharacterStatType.AttackRange=>LevelUpStatChoice.AttackSpeedRangeUp,
            CharacterStatType.AttackSpeed=>LevelUpStatChoice.AttackSpeedRangeUp,
            CharacterStatType.Magic=>LevelUpStatChoice.MagicUp,
            CharacterStatType.MoveSpeed=>LevelUpStatChoice.SpeedUp,
            _=>LevelUpStatChoice.HealthUp
        };
        public static void RecordSelection(CharacterStatType stat) => LevelUpManager.RecordSelection(ToLegacyChoice(stat));
    }
}
