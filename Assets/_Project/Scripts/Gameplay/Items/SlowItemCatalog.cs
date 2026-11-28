using System;
using System.Collections.Generic;

namespace Necrocis
{
    public static class SlowItemCatalog
    {
        public const string FamilyId = "freezing_nerve";

        public sealed class Definition : ITieredItemDefinition
        {
            internal Definition(string id, string name, int tier, int seconds, int slowPercent, bool enabledForRewards)
            {
                Id = id;
                Name = name;
                Tier = tier;
                Duration = seconds;
                SlowPercent = slowPercent;
                EnabledForRewards = enabledForRewards;
                Description = $"Q/W/E/R 직접 적중·분열탄의 피해가 차단되지 않으면 {seconds}초간 적 이동속도 {slowPercent}% 감소. 둔화는 가장 강한 하나만 적용, 재적중은 해당 출처의 지속시간만 갱신";
                CardDescription = $"{seconds}초간 적 이동속도 {slowPercent}% 감소";
            }

            public string Id { get; }
            public string Name { get; }
            public string FamilyId => SlowItemCatalog.FamilyId;
            public int Tier { get; }
            public int Duration { get; }
            public int SlowPercent { get; }
            public string Description { get; }
            public string CardDescription { get; }
            public bool EnabledForRewards { get; }

            public float Ratio => SlowPercent / 100f;
        }

        public static IReadOnlyList<Definition> Items { get; } = Array.AsReadOnly(new[]
        {
            new Definition("cooling_nerve", "냉각 신경", 1, 2, 15, enabledForRewards: true),
            new Definition("freezing_nerve", "빙결 신경", 2, 2, 30, enabledForRewards: true),
            new Definition("frost_ganglion", "서리 신경절", 3, 3, 30, enabledForRewards: true)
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
