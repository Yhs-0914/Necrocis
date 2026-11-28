using System;
using System.Collections.Generic;

namespace Necrocis
{
    public interface ITieredItemDefinition
    {
        string Id { get; }
        string FamilyId { get; }
        int Tier { get; }
        bool EnabledForRewards { get; }
    }

    public interface IPeriodicDamageItem : ITieredItemDefinition
    {
        double DurationSeconds { get; }
        double IntervalSeconds { get; }
        float TickDamage(float hitDamage);
    }

    // Ownership and publication share this narrow registry; effect settings stay in each catalog.
    public static class ItemTierCatalog
    {
        public static bool TryGet(string id, out ITieredItemDefinition definition)
        {
            if (PiercingItemCatalog.TryGet(id, out var piercing))
            {
                definition = piercing;
                return true;
            }
            if (BeamItemCatalog.TryGet(id, out var beam))
            {
                definition = beam;
                return true;
            }
            if (SplitItemCatalog.TryGet(id, out var split))
            {
                definition = split;
                return true;
            }
            if (AcidItemCatalog.TryGet(id, out var acid))
            {
                definition = acid;
                return true;
            }
            if (BleedItemCatalog.TryGet(id, out var bleed))
            {
                definition = bleed;
                return true;
            }
            if (ShieldItemCatalog.TryGet(id, out var shield))
            {
                definition = shield;
                return true;
            }
            if (RecoveryItemCatalog.TryGet(id, out var recovery))
            {
                definition = recovery;
                return true;
            }
            if (SlowItemCatalog.TryGet(id, out var slow))
            {
                definition = slow;
                return true;
            }
            if (PoisonItemCatalog.TryGet(id, out var poison))
            {
                definition = poison;
                return true;
            }
            if (WallReflectionCatalog.TryGet(id, out var reflection))
            {
                definition = reflection;
                return true;
            }
            definition = null;
            return false;
        }

        public static bool IsHigher(ITieredItemDefinition candidate, ITieredItemDefinition owned)
            => candidate != null && (owned == null
                || string.Equals(candidate.FamilyId, owned.FamilyId, StringComparison.OrdinalIgnoreCase)
                    && candidate.Tier > owned.Tier);

        public static ITieredItemDefinition FindHighest(string familyId, IEnumerable<string> ownedIds)
        {
            ITieredItemDefinition highest = null;
            if (ownedIds != null)
                foreach (string id in ownedIds)
                    if (TryGet(id, out var candidate)
                        && string.Equals(candidate.FamilyId, familyId, StringComparison.OrdinalIgnoreCase)
                        && IsHigher(candidate, highest)) highest = candidate;
            return highest;
        }

        public static Dictionary<string, ITieredItemDefinition> FindHighestByFamily(IEnumerable<string> ownedIds)
        {
            var result = new Dictionary<string, ITieredItemDefinition>(StringComparer.OrdinalIgnoreCase);
            if (ownedIds != null)
                foreach (string id in ownedIds)
                {
                    if (!TryGet(id, out var candidate)) continue;
                    result.TryGetValue(candidate.FamilyId, out var highest);
                    if (IsHigher(candidate, highest)) result[candidate.FamilyId] = candidate;
                }
            return result;
        }

        public static bool IsRewardCandidate(string id, IReadOnlyDictionary<string, ITieredItemDefinition> highestOwned)
        {
            if (!TryGet(id, out var candidate)) return true;
            ITieredItemDefinition highest = null;
            highestOwned?.TryGetValue(candidate.FamilyId, out highest);
            return candidate.EnabledForRewards && IsHigher(candidate, highest);
        }
    }
}
