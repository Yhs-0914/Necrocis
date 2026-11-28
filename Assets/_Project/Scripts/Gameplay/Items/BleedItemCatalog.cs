using System;
using System.Collections.Generic;

namespace Necrocis
{
    public static class BleedItemCatalog
    {
        public const string FamilyId = "hemorrhage_organ";
        public const double TickInterval = 0.8d;

        public sealed class Definition : IPeriodicDamageItem
        {
            internal Definition(string id, string name, int tier, int ticks, int damagePercent, bool enabledForRewards)
            {
                Id = id;
                Name = name;
                Tier = tier;
                Duration = ticks * TickInterval;
                DamagePercent = damagePercent;
                EnabledForRewards = enabledForRewards;
                Description = FormattableString.Invariant($"Q/W/E/R 직접 적중·분열탄의 피해가 차단되지 않으면 {Duration:0.#}초간 {TickInterval:0.#}초마다 적중 피해의 {damagePercent}% 출혈 피해. 재적중 시 더 강한 출혈 피해를 유지하고 지속시간만 갱신. 스킬 출혈은 별도 적용");
                CardDescription = FormattableString.Invariant($"{Duration:0.#}초간 출혈\n{TickInterval:0.#}초마다 적중 피해의 {damagePercent}%");
            }

            public string Id { get; }
            public string Name { get; }
            public string FamilyId => BleedItemCatalog.FamilyId;
            public int Tier { get; }
            public double Duration { get; }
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
            new Definition("ruptured_capillary", "파열 모세혈관", 1, 2, 15, enabledForRewards: true),
            new Definition("hemorrhage_organ", "출혈 기관", 2, 4, 15, enabledForRewards: true),
            new Definition("spurting_vessel", "분출 혈관", 3, 5, 15, enabledForRewards: true)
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
