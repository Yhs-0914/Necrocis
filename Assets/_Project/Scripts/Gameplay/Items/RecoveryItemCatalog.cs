using System;
using System.Collections.Generic;

namespace Necrocis
{
    public static class RecoveryItemCatalog
    {
        public const string FamilyId = "recovery_factor";

        public sealed class Definition : ITieredItemDefinition
        {
            internal Definition(string id, string name, int tier, int healAmount, int intervalSeconds, bool enabledForRewards)
            {
                Id = id;
                Name = name;
                Tier = tier;
                HealAmount = healAmount;
                IntervalSeconds = intervalSeconds;
                EnabledForRewards = enabledForRewards;
                Description = $"전투 시간 {intervalSeconds}초마다 체력 {healAmount} 회복. 최대 체력에서는 회차 소모";
                CardDescription = $"전투 {intervalSeconds}초마다 체력 {healAmount} 회복";
            }

            public string Id { get; }
            public string Name { get; }
            public string FamilyId => RecoveryItemCatalog.FamilyId;
            public int Tier { get; }
            public int HealAmount { get; }
            public int IntervalSeconds { get; }
            public string Description { get; }
            public string CardDescription { get; }
            public bool EnabledForRewards { get; }
        }

        public static IReadOnlyList<Definition> Items { get; } = Array.AsReadOnly(new[]
        {
            new Definition("regeneration_fragment", "재생 조각", 1, 1, 60, enabledForRewards: true),
            new Definition("recovery_factor", "회복 인자", 2, 1, 45, enabledForRewards: true),
            new Definition("regenerative_marrow", "재생 골수", 3, 1, 32, enabledForRewards: true)
        });

        public static bool TryGet(string id, out Definition definition)
        {
            for (int i = 0; i < Items.Count; i++)
            {
                if (!string.Equals(Items[i].Id, id, StringComparison.OrdinalIgnoreCase)) continue;
                definition = Items[i];
                return true;
            }
            definition = null;
            return false;
        }
    }
}
