using System;
using System.Collections.Generic;

namespace Necrocis
{
    public static class ShieldItemCatalog
    {
        public const string FamilyId = "platelet_membrane";

        public sealed class Definition : ITieredItemDefinition, IShieldStage
        {
            internal Definition(string id, string name, int tier, int capacity, int rechargeSeconds, bool enabledForRewards)
            {
                Id = id;
                Name = name;
                Tier = tier;
                Capacity = capacity;
                RechargeSeconds = rechargeSeconds;
                EnabledForRewards = enabledForRewards;
                Description = $"첫 획득 시 보호막 {capacity} 충전. 받은 피해를 잔량만큼 흡수하며, 완전히 소진하면 {rechargeSeconds}초 후 전량 재충전. 상위 단계 교체 시 잔량 유지, 남은 대기는 새 주기를 넘지 않음";
                CardDescription = $"보호막이 피해 {capacity} 흡수\n소진 {rechargeSeconds}초 후 재충전";
            }

            public string Id { get; }
            public string Name { get; }
            public string FamilyId => ShieldItemCatalog.FamilyId;
            public int Tier { get; }
            public int Capacity { get; }
            public int RechargeSeconds { get; }
            public string Description { get; }
            public string CardDescription { get; }
            public bool EnabledForRewards { get; }
        }

        public static IReadOnlyList<Definition> Items { get; } = Array.AsReadOnly(new[]
        {
            new Definition("clot_membrane", "응고막", 1, 1, 28, enabledForRewards: true),
            new Definition("platelet_membrane", "혈소판 막", 2, 1, 20, enabledForRewards: true),
            new Definition("aggregated_platelets", "응집 혈소판", 3, 2, 20, enabledForRewards: true)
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
