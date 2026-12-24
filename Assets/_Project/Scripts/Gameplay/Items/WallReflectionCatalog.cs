using System;
using System.Collections.Generic;

namespace Necrocis
{
    public static class WallReflectionCatalog
    {
        public const string FamilyId = "vascular_reflection";

        public sealed class Definition : ITieredItemDefinition
        {
            internal Definition(string id, string name, int tier, int reflections, int beamBonusPercent, bool enabledForRewards)
            {
                Id = id;
                Name = name;
                Tier = tier;
                Reflections = reflections;
                BeamBonus = beamBonusPercent / 100m;
                EnabledForRewards = enabledForRewards;
                Description = $"W 원탄이 사거리·수명을 유지하며 벽에 최대 {reflections}회 반사. 횟수 소진 후 다음 벽에서 소멸. 유지형 광선은 반사 대신 피해 +{beamBonusPercent}%";
                CardDescription = $"탄이 벽에서 최대 {reflections}회 반사";
            }

            public string Id { get; }
            public string Name { get; }
            public string FamilyId => WallReflectionCatalog.FamilyId;
            public int Tier { get; }
            public int Reflections { get; }
            public decimal BeamBonus { get; }
            public string Description { get; }
            public string CardDescription { get; }
            public bool EnabledForRewards { get; }
        }

        public static IReadOnlyList<Definition> Items { get; } = Array.AsReadOnly(new[]
        {
            new Definition("elastic_vessel", "탄성 혈관", 1, 1, 5, enabledForRewards: true),
            new Definition("vascular_reflection", "혈관 반사", 2, 3, 15, enabledForRewards: true),
            new Definition("layered_vessel", "겹벽 혈관", 3, 4, 20, enabledForRewards: true)
        });

        public static bool TryGet(string id, out Definition definition)
        {
            for (int i = 0; i < Items.Count; i++)
            {
                if (!string.Equals(id, Items[i].Id, StringComparison.OrdinalIgnoreCase)) continue;
                definition = Items[i];
                return true;
            }
            definition = null;
            return false;
        }
    }
}
