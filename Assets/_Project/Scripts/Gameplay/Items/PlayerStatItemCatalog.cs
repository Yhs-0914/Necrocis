using System;
using System.Collections.Generic;
using System.Globalization;

namespace Necrocis
{
    // Repeatable rewards share one definition for display, modifiers, and acquisition healing.
    public static class PlayerStatItemCatalog
    {
        public sealed class Definition
        {
            public string Id { get; }
            public string Name { get; }
            public string Description { get; }
            public string CardDescription { get; }
            public PlayerItemStatType ItemStat { get; }
            public CharacterStatType Stat => ItemStat.ToCharacterStatType();
            public float Amount { get; }
            public CharacterStatModifierMode Mode { get; }
            public float HealOnAcquire { get; }
            public bool EnabledForRewards { get; }
            public IReadOnlyList<PlayerItemStatModifierData> Modifiers { get; }

            public Definition(string id, string name, PlayerItemStatType stat, float amount,
                CharacterStatModifierMode mode = CharacterStatModifierMode.Flat, bool enabledForRewards = false)
            {
                ValidateIdentity(id, name);
                ValidateStatMode(stat, mode);
                decimal displayAmount = ValidateAmount(stat, amount);

                Id = id;
                Name = name;
                ItemStat = stat;
                Amount = amount;
                Mode = mode;
                EnabledForRewards = enabledForRewards;
                HealOnAcquire = stat == PlayerItemStatType.MaxHealth ? amount : 0f;
                CardDescription = FormatCardDescription(stat, displayAmount);
                if (stat == PlayerItemStatType.MaxHealth)
                {
                    string hearts = displayAmount == 1m ? "반 칸" : displayAmount == 2m ? "한 칸" : Format(displayAmount / 2m) + "칸";
                    Description = $"최대 체력 +{Format(displayAmount)} ({hearts}), 최대 HP 20까지 실제 증가분만큼 회복 (중복 누적)";
                }
                else
                {
                    Description = CardDescription + (mode == CharacterStatModifierMode.PercentAdd ? " (중복 획득 시 합산)" : " (중복 획득 시 누적)");
                }
                Modifiers = Array.AsReadOnly(new[] { new PlayerItemStatModifierData(stat, amount, mode) });
            }

            private static void ValidateIdentity(string id, string name)
            {
                if (string.IsNullOrEmpty(id) || id[0] < 'a' || id[0] > 'z')
                    throw new ArgumentException("A stat item ID must start with a lowercase ASCII letter.", nameof(id));
                foreach (char character in id)
                {
                    if ((character < 'a' || character > 'z')
                        && (character < '0' || character > '9') && character != '_')
                        throw new ArgumentException("A stat item ID may contain only lowercase ASCII letters, digits, and underscores.", nameof(id));
                }
                if (string.IsNullOrWhiteSpace(name) || !string.Equals(name, name.Trim(), StringComparison.Ordinal))
                    throw new ArgumentException("A stat item name must be nonempty and have no surrounding whitespace.", nameof(name));
            }

            private static void ValidateStatMode(PlayerItemStatType stat, CharacterStatModifierMode mode)
            {
                CharacterStatModifierMode expectedMode;
                switch (stat)
                {
                    case PlayerItemStatType.MaxHealth:
                    case PlayerItemStatType.AttackPower:
                    case PlayerItemStatType.MoveSpeed:
                        expectedMode = CharacterStatModifierMode.Flat;
                        break;
                    case PlayerItemStatType.AttackSpeed:
                    case PlayerItemStatType.AttackRange:
                        expectedMode = CharacterStatModifierMode.PercentAdd;
                        break;
                    default:
                        throw new ArgumentOutOfRangeException(nameof(stat), stat, "Unsupported repeatable stat item type.");
                }
                if (!Enum.IsDefined(typeof(CharacterStatModifierMode), mode))
                    throw new ArgumentOutOfRangeException(nameof(mode), mode, "Unknown stat modifier mode.");
                if (mode != expectedMode)
                    throw new ArgumentException("The repeatable stat item type and modifier mode do not match.", nameof(mode));
            }

            private static decimal ValidateAmount(PlayerItemStatType stat, float amount)
            {
                if (float.IsNaN(amount) || float.IsInfinity(amount) || amount <= 0f)
                    throw new ArgumentOutOfRangeException(nameof(amount), amount, "Stat item amounts must be finite and positive.");
                if (stat == PlayerItemStatType.MaxHealth && amount != Math.Floor(amount))
                    throw new ArgumentOutOfRangeException(nameof(amount), amount, "Maximum-health rewards must use whole HP units.");

                decimal displayAmount;
                try { displayAmount = (decimal)amount; }
                catch (OverflowException)
                {
                    throw new ArgumentOutOfRangeException(nameof(amount), amount, "The amount cannot be represented in an item description.");
                }
                // Avoid hiding a numerical change behind rounded text. Current values round-trip exactly.
                if ((float)displayAmount != amount)
                    throw new ArgumentOutOfRangeException(nameof(amount), amount, "The amount must have a stable decimal display representation.");
                if ((stat == PlayerItemStatType.AttackSpeed || stat == PlayerItemStatType.AttackRange)
                    && displayAmount > decimal.MaxValue / 100m)
                    throw new ArgumentOutOfRangeException(nameof(amount), amount, "The percentage cannot be represented in an item description.");
                return displayAmount;
            }

            private static string FormatCardDescription(PlayerItemStatType stat, decimal amount)
            {
                string value = Format(amount);
                switch (stat)
                {
                    case PlayerItemStatType.AttackPower:
                        return $"공격력 +{value}";
                    case PlayerItemStatType.MaxHealth:
                        return $"최대 HP +{value} · 증가분 회복";
                    case PlayerItemStatType.AttackSpeed:
                        return $"공격속도 +{Format(amount * 100m)}%";
                    case PlayerItemStatType.MoveSpeed:
                        return $"이동속도 +{value}";
                    case PlayerItemStatType.AttackRange:
                        return $"공격 범위 +{Format(amount * 100m)}%";
                    default:
                        throw new ArgumentOutOfRangeException(nameof(stat), stat, null);
                }
            }

            private static string Format(decimal value)
                => value.ToString("0.############################", CultureInfo.InvariantCulture);
        }

        public static IReadOnlyList<Definition> Items { get; } = Array.AsReadOnly(new[]
        {
            new Definition("dense_muscle", "응축 근육", PlayerItemStatType.AttackPower, 1f, enabledForRewards: true),
            new Definition("hardened_muscle", "경화 근육", PlayerItemStatType.AttackPower, 2f, enabledForRewards: true),
            new Definition("vital_cell", "생명 세포", PlayerItemStatType.MaxHealth, 1f, enabledForRewards: true),
            new Definition("vital_organ", "생명 장기", PlayerItemStatType.MaxHealth, 2f, enabledForRewards: true),
            new Definition("swift_cell", "신속 세포", PlayerItemStatType.AttackSpeed, 0.15f, CharacterStatModifierMode.PercentAdd, enabledForRewards: true),
            new Definition("elastic_fiber", "탄성 섬유", PlayerItemStatType.MoveSpeed, 0.5f, enabledForRewards: true),
            new Definition("elongated_fiber", "신장 섬유", PlayerItemStatType.AttackRange, 0.1f, CharacterStatModifierMode.PercentAdd, enabledForRewards: true),
            new Definition("active_fiber", "활성 섬유", PlayerItemStatType.MoveSpeed, 1f, enabledForRewards: true)
        });

        private static readonly Dictionary<string, Definition> byId = BuildIndex();

        private static Dictionary<string, Definition> BuildIndex()
        {
            var result = new Dictionary<string, Definition>(StringComparer.OrdinalIgnoreCase);
            foreach (var definition in Items)
            {
                if (definition == null || result.ContainsKey(definition.Id))
                    throw new InvalidOperationException("Repeatable stat item definitions must have unique IDs.");
                result.Add(definition.Id, definition);
            }
            return result;
        }

        public static bool TryGet(string id, out Definition definition)
        {
            definition = null;
            return !string.IsNullOrWhiteSpace(id) && byId.TryGetValue(id, out definition);
        }

        public static bool IsRepeatable(string id) => TryGet(id, out _);

        public static bool IsRewardEligible(Definition definition)
            => definition != null && definition.EnabledForRewards;

        // Non-stat items keep their existing reward policy during this limited migration.
        public static bool IsRewardCandidate(string id)
            => !TryGet(id, out var definition) || IsRewardEligible(definition);
    }
}
