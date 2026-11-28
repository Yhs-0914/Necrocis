using System;
using System.Collections.Generic;

namespace Necrocis
{
    public static class PoisonItemCatalog
    {
        public const string FamilyId = "toxic_mucosa";
        public const float TickInterval = 1f;

        public sealed class Definition : IPeriodicDamageItem
        {
            internal Definition(string id, string name, int tier, int seconds, int damagePercent, bool enabledForRewards)
            {
                Id = id;
                Name = name;
                Tier = tier;
                Duration = seconds;
                DamagePercent = damagePercent;
                EnabledForRewards = enabledForRewards;
                Description = $"Q/W/E/R 직접 적중·분열탄의 피해가 차단되지 않으면 {seconds}초간 1초마다 적중 피해의 {damagePercent}% 중독 피해. 재적중은 강한 독을 유지하고 지속시간만 갱신. 다른 출처의 독은 별도 적용";
                CardDescription = $"{seconds}초간 중독\n초당 적중 피해의 {damagePercent}%";
            }

            public string Id { get; }
            public string Name { get; }
            public string FamilyId => PoisonItemCatalog.FamilyId;
            public int Tier { get; }
            public int Duration { get; }
            public int DamagePercent { get; }
            public string Description { get; }
            public string CardDescription { get; }
            public bool EnabledForRewards { get; }

            double IPeriodicDamageItem.DurationSeconds => Duration;
            double IPeriodicDamageItem.IntervalSeconds => TickInterval;

            public float TickDamage(float hitDamage) => (float)((double)hitDamage * DamagePercent / 100d);
        }

        public static IReadOnlyList<Definition> Items { get; } = Array.AsReadOnly(new[]
        {
            new Definition("dilute_mucosa", "희석 점막", 1, 2, 15, enabledForRewards: true),
            new Definition("toxic_mucosa", "독성 점막", 2, 4, 15, enabledForRewards: true),
            new Definition("concentrated_mucosa", "농축 점막", 3, 4, 22, enabledForRewards: true)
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
