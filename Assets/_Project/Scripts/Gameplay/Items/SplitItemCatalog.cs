using System;
using System.Collections.Generic;
using System.Globalization;

namespace Necrocis
{
    public static class SplitItemCatalog
    {
        public const string FamilyId = "split_tissue";
        public const float SideAngleDegrees = 90f;
        public const float ChildRangeRatio = .65f;

        public sealed class Definition : ITieredItemDefinition
        {
            public string Id { get; }
            public string FamilyId => SplitItemCatalog.FamilyId;
            public string Name { get; }
            public int Tier { get; }
            public float ChildDamageRatio { get; }
            public bool EnabledForRewards { get; }
            public string Description { get; }
            public string CardDescription { get; }

            public Definition(string id, string name, int tier, float childDamageRatio,
                bool enabledForRewards = false)
            {
                if (string.IsNullOrEmpty(id) || id[0] < 'a' || id[0] > 'z')
                    throw new ArgumentException("A split item requires a stable lowercase ID.", nameof(id));
                foreach (char character in id)
                    if ((character < 'a' || character > 'z') && (character < '0' || character > '9') && character != '_')
                        throw new ArgumentException("A split item ID may contain only lowercase ASCII letters, digits, and underscores.", nameof(id));
                if (string.IsNullOrWhiteSpace(name) || name != name.Trim())
                    throw new ArgumentException("An item name without surrounding whitespace is required.", nameof(name));
                if (tier < 1) throw new ArgumentOutOfRangeException(nameof(tier));
                if (float.IsNaN(childDamageRatio) || float.IsInfinity(childDamageRatio) || childDamageRatio <= 0f)
                    throw new ArgumentOutOfRangeException(nameof(childDamageRatio));
                decimal ratio;
                try { ratio = (decimal)childDamageRatio; }
                catch (OverflowException) { throw new ArgumentOutOfRangeException(nameof(childDamageRatio)); }
                if ((float)ratio != childDamageRatio || ratio > decimal.MaxValue / 100m)
                    throw new ArgumentOutOfRangeException(nameof(childDamageRatio), "The damage ratio must retain its exact displayed amount.");

                Id = id; Name = name; Tier = tier; ChildDamageRatio = childDamageRatio;
                EnabledForRewards = enabledForRewards;
                string percentage = (ratio * 100m).ToString("0.############################", CultureInfo.InvariantCulture);
                Description = $"W 탄은 1발당, 광선은 피해 주기별 1줄당 첫 적중 때 한 번, 양옆에 대상별 보정 전 피해의 {percentage}%인 추가 탄 1발씩 생성 (조건 피해 보정·적중 효과 적용, 재분열·추가 탄 자체 폭발 없음)";
                CardDescription = $"W 적중 시 양옆으로 분열\n추가 탄 피해 {percentage}%";
            }
        }

        public static IReadOnlyList<Definition> Items { get; } = Array.AsReadOnly(new[]
        {
            new Definition("split_fragment", "갈라진 조직", 1, .20f, enabledForRewards: true),
            new Definition("split_tissue", "분열 조직", 2, .35f, enabledForRewards: true),
            new Definition("radial_tissue", "방사 조직", 3, .45f, enabledForRewards: true)
        });

        private static readonly Dictionary<string, Definition> byId = BuildIndex();

        private static Dictionary<string, Definition> BuildIndex()
        {
            var result = new Dictionary<string, Definition>(StringComparer.OrdinalIgnoreCase);
            var tiers = new HashSet<int>();
            foreach (var definition in Items)
            {
                if (definition == null || result.ContainsKey(definition.Id) || !tiers.Add(definition.Tier))
                    throw new InvalidOperationException("Split definitions must have unique IDs and tiers.");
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
