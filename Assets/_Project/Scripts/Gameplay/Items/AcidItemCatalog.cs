using System;
using System.Collections.Generic;
using System.Globalization;

namespace Necrocis
{
    public static class AcidItemCatalog
    {
        public const string FamilyId = "acidic_rupture";

        public sealed class Definition : ITieredItemDefinition
        {
            public string Id { get; }
            public string FamilyId => AcidItemCatalog.FamilyId;
            public string Name { get; }
            public int Tier { get; }
            public float Radius { get; }
            public int MaxPuddles { get; }
            public float Duration { get; }
            public float TickInterval { get; }
            public float TickDamage { get; }
            public bool EnabledForRewards { get; }
            public string Description { get; }
            public string CardDescription { get; }

            public Definition(string id, string name, int tier, float radius, int maxPuddles,
                float duration, float tickInterval, float tickDamage, bool enabledForRewards = false)
            {
                if (string.IsNullOrEmpty(id) || id[0] < 'a' || id[0] > 'z') throw new ArgumentException("A stable lowercase acid item ID is required.", nameof(id));
                foreach (char c in id)
                    if ((c < 'a' || c > 'z') && (c < '0' || c > '9') && c != '_') throw new ArgumentException("Invalid acid item ID.", nameof(id));
                if (string.IsNullOrWhiteSpace(name) || name != name.Trim()) throw new ArgumentException("A trimmed item name is required.", nameof(name));
                if (tier < 1) throw new ArgumentOutOfRangeException(nameof(tier));
                if (maxPuddles < 1) throw new ArgumentOutOfRangeException(nameof(maxPuddles));
                Validate(radius, nameof(radius)); Validate(duration, nameof(duration));
                Validate(tickInterval, nameof(tickInterval)); Validate(tickDamage, nameof(tickDamage));
                if (tickInterval > duration) throw new ArgumentOutOfRangeException(nameof(tickInterval));
                Id = id; Name = name; Tier = tier; Radius = radius; MaxPuddles = maxPuddles;
                Duration = duration; TickInterval = tickInterval; TickDamage = tickDamage; EnabledForRewards = enabledForRewards;
                Description = $"Q/W/E/R 직접 적중·분열탄 적중 지점에 {F(duration)}초 산성 장판 (반경 {F(radius)}m, 최대 {maxPuddles}개). {F(tickInterval)}초마다 장판별 {F(tickDamage)} 피해, 근처 재적중은 지속시간만 갱신. 파생 공격 재발동 없음";
                CardDescription = $"적중 지점에 산성 장판\n반경 {F(radius)}m · 최대 {maxPuddles}개";
            }
            private static void Validate(float value, string name)
            {
                if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0) throw new ArgumentOutOfRangeException(name);
                decimal display;
                try { display = (decimal)value; } catch (OverflowException) { throw new ArgumentOutOfRangeException(name); }
                if ((float)display != value) throw new ArgumentOutOfRangeException(name, "Value must retain its displayed amount.");
            }
            private static string F(float value) => ((decimal)value).ToString("0.############################", CultureInfo.InvariantCulture);
        }

        public static IReadOnlyList<Definition> Items { get; } = Array.AsReadOnly(new[]
        {
            new Definition("acid_leak", "산성 누출", 1, 1.5f, 1, 4f, 1f, .5f, enabledForRewards: true),
            new Definition("acidic_rupture", "산성 파열", 2, 2f, 2, 4f, 1f, .5f, enabledForRewards: true),
            new Definition("acid_cyst", "위산 낭종", 3, 2.5f, 2, 4f, 1f, .5f, enabledForRewards: true)
        });
        private static readonly Dictionary<string, Definition> byId = BuildIndex();
        private static Dictionary<string, Definition> BuildIndex()
        {
            var index = new Dictionary<string, Definition>(StringComparer.OrdinalIgnoreCase); var tiers = new HashSet<int>();
            foreach (var definition in Items)
            {
                if (definition == null || index.ContainsKey(definition.Id) || !tiers.Add(definition.Tier)) throw new InvalidOperationException("Acid IDs and tiers must be unique.");
                index.Add(definition.Id, definition);
            }
            return index;
        }
        public static bool TryGet(string id, out Definition definition)
        { definition = null; return !string.IsNullOrWhiteSpace(id) && byId.TryGetValue(id, out definition); }
        public static Definition FindHighest(IEnumerable<string> ids)
        {
            Definition highest = null;
            if (ids != null) foreach (string id in ids) if (TryGet(id, out var candidate) && (highest == null || candidate.Tier > highest.Tier)) highest = candidate;
            return highest;
        }
    }
}
