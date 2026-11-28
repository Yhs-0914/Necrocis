using System;
using System.Collections.Generic;
using System.Globalization;

namespace Necrocis
{
    public static class BeamItemCatalog
    {
        public const string FamilyId = "beam_organ";
        public const int DamagePeriodsPerBasicAttack = 3;

        public sealed class Definition : ITieredItemDefinition
        {
            public string Id { get; }
            public string FamilyId => BeamItemCatalog.FamilyId;
            public string Name { get; }
            public int Tier { get; }
            public float DamageMultiplier { get; }
            public int MaxTargets { get; }
            public bool EnabledForRewards { get; }
            public string Description { get; }
            public string CardDescription { get; }

            public Definition(string id, string name, int tier, float damageMultiplier, int maxTargets,
                bool enabledForRewards = false)
            {
                if (string.IsNullOrEmpty(id) || id[0] < 'a' || id[0] > 'z')
                    throw new ArgumentException("A beam item requires a stable lowercase ID.", nameof(id));
                foreach (char character in id)
                    if ((character < 'a' || character > 'z') && (character < '0' || character > '9') && character != '_')
                        throw new ArgumentException("A beam item ID may contain only lowercase ASCII letters, digits, and underscores.", nameof(id));
                if (string.IsNullOrWhiteSpace(name) || name != name.Trim())
                    throw new ArgumentException("An item name without surrounding whitespace is required.", nameof(name));
                if (tier < 1) throw new ArgumentOutOfRangeException(nameof(tier));
                if (maxTargets < 1) throw new ArgumentOutOfRangeException(nameof(maxTargets));
                if (float.IsNaN(damageMultiplier) || float.IsInfinity(damageMultiplier) || damageMultiplier <= 0f)
                    throw new ArgumentOutOfRangeException(nameof(damageMultiplier));
                decimal ratio;
                try { ratio = (decimal)damageMultiplier; }
                catch (OverflowException) { throw new ArgumentOutOfRangeException(nameof(damageMultiplier)); }
                if ((float)ratio != damageMultiplier || ratio > decimal.MaxValue / 100m)
                    throw new ArgumentOutOfRangeException(nameof(damageMultiplier), "The damage multiplier must retain its exact displayed amount.");

                Id = id; Name = name; Tier = tier; DamageMultiplier = damageMultiplier;
                MaxTargets = maxTargets; EnabledForRewards = enabledForRewards;
                string percentage = (ratio * 100m).ToString("0.############################", CultureInfo.InvariantCulture);
                string attack = maxTargets == int.MaxValue ? "관통 광선 공격"
                    : maxTargets == 1 ? "광선 공격 (한 줄당 가장 가까운 적 1명 직접 타격)"
                    : $"광선 공격 (한 줄당 가까운 적 최대 {maxTargets}명 직접 타격)";
                Description = $"W를 누르는 동안 {attack} 유지, W 공격 간격의 1/3마다 {percentage}% 피해 (공격속도 적용, 기본 공격 시 효과는 기존 W 간격, 증식·분열은 피해 주기마다, 다중핵·후방·폭발 적용, 궤도 효과는 광선 보너스로 전환)";
                CardDescription = maxTargets == int.MaxValue
                    ? $"W를 누르는 동안 관통 광선\n타격당 {percentage}% 피해"
                    : $"W를 누르는 동안 광선 유지\n최대 {maxTargets}명 · 타격당 {percentage}% 피해";
            }
        }

        public static IReadOnlyList<Definition> Items { get; } = Array.AsReadOnly(new[]
        {
            new Definition("luminous_tissue", "발광 조직", 1, .20f, int.MaxValue, enabledForRewards: true),
            new Definition("beam_organ", "광선 기관", 2, .25f, int.MaxValue, enabledForRewards: true),
            new Definition("focusing_organ", "집광 기관", 3, .30f, int.MaxValue, enabledForRewards: true)
        });

        private static readonly Dictionary<string, Definition> byId = BuildIndex();

        private static Dictionary<string, Definition> BuildIndex()
        {
            var result = new Dictionary<string, Definition>(StringComparer.OrdinalIgnoreCase);
            var tiers = new HashSet<int>();
            foreach (var definition in Items)
            {
                if (definition == null || result.ContainsKey(definition.Id) || !tiers.Add(definition.Tier))
                    throw new InvalidOperationException("Beam definitions must have unique IDs and tiers.");
                result.Add(definition.Id, definition);
            }
            return result;
        }

        public static bool TryGet(string id, out Definition definition)
        {
            definition = null;
            return !string.IsNullOrWhiteSpace(id) && byId.TryGetValue(id, out definition);
        }

        public static Definition FindHighest(IEnumerable<string> ownedIds)
        {
            Definition highest = null;
            if (ownedIds != null)
                foreach (string id in ownedIds)
                    if (TryGet(id, out var candidate) && IsHigher(candidate, highest)) highest = candidate;
            return highest;
        }

        public static bool IsHigher(Definition candidate, Definition owned)
            => candidate != null && (owned == null || candidate.Tier > owned.Tier);

        public static bool IsRewardCandidate(string id, Definition highestOwned)
            => !TryGet(id, out var candidate) || candidate.EnabledForRewards && IsHigher(candidate, highestOwned);
    }
}
