using System;
using System.Collections.Generic;
using System.Globalization;

namespace Necrocis
{
    // One exclusive family. Existing saved piercing_mucus IDs remain the second tier.
    public static class PiercingItemCatalog
    {
        public const string FamilyId = "piercing_mucus";

        public sealed class Definition : ITieredItemDefinition
        {
            public string Id { get; }
            public string FamilyId => PiercingItemCatalog.FamilyId;
            public string Name { get; }
            public int Tier { get; }
            public int MaxTargets { get; }
            public float SubsequentDamageRatio { get; }
            public float ConversionDamageBonus { get; }
            public bool EnabledForRewards { get; }
            public string Description { get; }
            public string CardDescription { get; }

            public Definition(string id, string name, int tier, int maxTargets,
                float subsequentDamageRatio, float conversionDamageBonus, bool enabledForRewards = false)
            {
                if (string.IsNullOrEmpty(id) || id[0] < 'a' || id[0] > 'z')
                    throw new ArgumentException("A piercing item requires a stable lowercase ID.", nameof(id));
                foreach (char character in id)
                    if ((character < 'a' || character > 'z') && (character < '0' || character > '9') && character != '_')
                        throw new ArgumentException("A piercing item ID may contain only lowercase ASCII letters, digits, and underscores.", nameof(id));
                if (string.IsNullOrWhiteSpace(name) || name != name.Trim())
                    throw new ArgumentException("An item name without surrounding whitespace is required.", nameof(name));
                if (tier < 1) throw new ArgumentOutOfRangeException(nameof(tier));
                if (maxTargets < 1) throw new ArgumentOutOfRangeException(nameof(maxTargets));
                if (float.IsNaN(subsequentDamageRatio) || float.IsInfinity(subsequentDamageRatio)
                    || subsequentDamageRatio <= 0f || subsequentDamageRatio > 1f)
                    throw new ArgumentOutOfRangeException(nameof(subsequentDamageRatio));
                if (float.IsNaN(conversionDamageBonus) || float.IsInfinity(conversionDamageBonus) || conversionDamageBonus < 0f)
                    throw new ArgumentOutOfRangeException(nameof(conversionDamageBonus));

                Id = id; Name = name; Tier = tier; MaxTargets = maxTargets;
                SubsequentDamageRatio = subsequentDamageRatio;
                ConversionDamageBonus = conversionDamageBonus;
                EnabledForRewards = enabledForRewards;
                decimal retained = DecimalValue(subsequentDamageRatio);
                decimal conversion = DecimalValue(conversionDamageBonus);
                Description = $"최대 {maxTargets}대상 관통(최초 대상 포함), 관통마다 피해 {Percent(1m - retained)}% 감소 (왕복·광선 사용 시 피해 +{Percent(conversion)}%)";
                CardDescription = $"최대 {maxTargets}명 관통\n관통할 때마다 피해 -{Percent(1m - retained)}%";
            }

            private static decimal DecimalValue(float value)
            {
                decimal result;
                try { result = (decimal)value; }
                catch (OverflowException) { throw new ArgumentOutOfRangeException(nameof(value), "The item value cannot be displayed."); }
                if ((float)result != value || result > decimal.MaxValue / 100m)
                    throw new ArgumentOutOfRangeException(nameof(value), "The item value must retain its exact displayed amount.");
                return result;
            }

            private static string Percent(decimal ratio)
                => (ratio * 100m).ToString("0.############################", CultureInfo.InvariantCulture);
        }

        public static IReadOnlyList<Definition> Items { get; } = Array.AsReadOnly(new[]
        {
            new Definition("dilute_mucus", "묽은 점액", 1, 2, .75f, .10f, enabledForRewards: true),
            new Definition("piercing_mucus", "관통 점액", 2, 3, .75f, .20f, enabledForRewards: true),
            new Definition("binding_mucus", "결속 점액", 3, 3, .90f, .30f, enabledForRewards: true)
        });

        private static readonly Dictionary<string, Definition> byId = BuildIndex();

        private static Dictionary<string, Definition> BuildIndex()
        {
            var result = new Dictionary<string, Definition>(StringComparer.OrdinalIgnoreCase);
            var tiers = new HashSet<int>();
            foreach (var definition in Items)
            {
                if (definition == null || result.ContainsKey(definition.Id) || !tiers.Add(definition.Tier))
                    throw new InvalidOperationException("Piercing definitions must have unique IDs and tiers.");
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
