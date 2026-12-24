using System;
using System.Collections.Generic;
using System.Linq;

namespace Necrocis
{
    public enum ItemDropScenario { OriginalTable, ReviewMemo }

    public enum CampaignRewardRole { Attack, Survival, Utility }

    public static class CampaignRewardRules
    {
        public const string StarterRewardId = "campaign.starter-mutation";
        public const int NormalKillsPerRecovery = 30;
        public const int RecoveriesPerRegion = 3;
        public const float RecoveryHealth = 2f;
        public const float NormalItemDropChance = 0f;
        public const float EliteItemDropChance = 0.15f;

        public static bool ShouldDropItem(MonsterTier tier, float roll) => tier == MonsterTier.Boss
            || (roll >= 0f && roll < (tier == MonsterTier.Elite ? EliteItemDropChance : NormalItemDropChance));

        public static bool ShouldDropItem(MonsterTier tier, float roll, ItemDropScenario scenario) => tier == MonsterTier.Boss
            || (roll >= 0f && roll < (scenario == ItemDropScenario.OriginalTable
                ? (tier == MonsterTier.Elite ? .10f : .01f) : (tier == MonsterTier.Elite ? EliteItemDropChance : NormalItemDropChance)));

        // The starter uses the same eligibility rules and draws without role quotas.
        public static List<string> ChooseStarterOffers(IEnumerable<string> catalog, IEnumerable<string> owned, int seed, JobType job = JobType.None, int level = 1)
        {
            var available = AvailableRewards(catalog, owned, job, level).OrderBy(id => id, StringComparer.Ordinal).ToList();
            var random = new Random(seed);
            var result = new List<string>(3);
            while (result.Count < 3 && available.Count > 0)
            {
                int index = random.Next(available.Count);
                AddOffer(result, available, available[index]);
            }
            return result;
        }

        private static readonly HashSet<string> survival = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "exoskeleton", "platelet_membrane", "recovery_factor", "reflective_skin",
          "split_regeneration", "imperfect_regeneration", "blood_contract", "guardian_organ", "vital_cell", "vital_organ",
          PlayerItemIds.SerumLeechId };
        private static readonly HashSet<string> utility = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { "homing_cell", "hypertrophy_cell", "piercing_mucus", "pulse_bullet", "vascular_reflection",
          "freezing_nerve", "overclock_nerve", "muscle_spasm", "gluttonous_organ", "tentacle_colony", "elastic_fiber",
          "elongated_fiber", "active_fiber", PlayerItemIds.CiliatedSoleId, PlayerItemIds.FrictionMucusId,
          PlayerItemIds.ElasticJointId, PlayerItemIds.PressurePouchId, PlayerItemIds.TwinStepId,
          PlayerItemIds.BloodtrailReceptorId, PlayerItemIds.ColdBloomId };

        public static CampaignRewardRole Role(string id) => survival.Contains(id) || ShieldItemCatalog.TryGet(id, out _) || RecoveryItemCatalog.TryGet(id, out _) ? CampaignRewardRole.Survival
            : utility.Contains(id) || PiercingItemCatalog.TryGet(id, out _) || WallReflectionCatalog.TryGet(id, out _) || SlowItemCatalog.TryGet(id, out _) ? CampaignRewardRole.Utility : CampaignRewardRole.Attack;

        // Shops exclude every owned item, including stackable basics, without category quotas.
        public static List<string> ChooseMerchantOffers(IEnumerable<string> catalog, IEnumerable<string> owned, int seed)
        {
            var excluded = new HashSet<string>(owned ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            var available = (catalog ?? Array.Empty<string>()).Where(id => !string.IsNullOrWhiteSpace(id) && !excluded.Contains(id))
                .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(id => id, StringComparer.Ordinal).ToList();
            var random = new Random(seed);
            var result = new List<string>(3);
            while (result.Count < 3 && available.Count > 0)
            {
                int index = random.Next(available.Count);
                result.Add(available[index]); available.RemoveAt(index);
            }
            return result;
        }

        public static List<string> ChooseOffers(IEnumerable<string> catalog, IEnumerable<string> owned, string preferred,
            int seed, JobType job = JobType.None, int level = 1) => DrawOffers(AvailableRewards(catalog, owned, job, level), preferred, seed);

        private static List<string> DrawOffers(IEnumerable<string> candidates, string preferred, int seed)
        {
            var available = candidates.OrderBy(id => id, StringComparer.Ordinal).ToList();
            var random = new Random(seed);
            var result = new List<string>(3);
            foreach (CampaignRewardRole role in Enum.GetValues(typeof(CampaignRewardRole)))
            {
                var pool = available.Where(id => Role(id) == role).ToList();
                if (pool.Count == 0) continue;
                string choice = pool.Find(id => string.Equals(id, preferred, StringComparison.OrdinalIgnoreCase)) ?? pool[random.Next(pool.Count)];
                AddOffer(result, available, choice);
            }
            while (result.Count < 3 && available.Count > 0)
            {
                int index = random.Next(available.Count);
                AddOffer(result, available, available[index]);
            }
            return result;
        }

        // Keep saved choices stable; replace choices acquired from another box in the meantime.
        public static List<string> RefreshOffers(IEnumerable<string> previous, IEnumerable<string> catalog,
            IEnumerable<string> owned, string preferred, int seed, JobType job = JobType.None, int level = 1)
        {
            var available = new HashSet<string>(AvailableRewards(catalog, owned, job, level), StringComparer.OrdinalIgnoreCase);
            var saved = (previous ?? Array.Empty<string>()).Where(available.Contains)
                .Distinct(StringComparer.OrdinalIgnoreCase).Take(3).ToList();
            // Old saves could contain several stages of one family. Retain its strongest
            // valid option; an already-valid three-family draft remains unchanged.
            var savedHighest = ItemTierCatalog.FindHighestByFamily(saved);
            var result = saved.Where(id => !ItemTierCatalog.TryGet(id, out var tier)
                    || string.Equals(savedHighest[tier.FamilyId].Id, id, StringComparison.OrdinalIgnoreCase)).ToList();
            if (result.Count == 3) return result;
            var remaining = available.Where(id => !ConflictsWithOffer(result, id)).ToList();
            foreach (string id in DrawOffers(remaining, preferred, seed))
                if (!result.Contains(id, StringComparer.OrdinalIgnoreCase) && result.Count < 3) result.Add(id);
            return result;
        }

        public static bool IsRetiredReward(string id) => PlayerItemIds.IsExcludedFromRewards(id);

        // Gate reward rolls and previously stored offers only. F8 and inventory
        // restoration must still be able to resolve every registered ID.
        private static readonly HashSet<string> RequiresE = new(StringComparer.OrdinalIgnoreCase)
        {
            PlayerItemIds.ReflexGanglionId, PlayerItemIds.ResonantBoneId, PlayerItemIds.ManaReservoirId,
            PlayerItemIds.DifferentiationCellId, PlayerItemIds.FrozenFissureId, PlayerItemIds.CompoundAntigenId
        };
        private static readonly HashSet<string> RequiresR = new(StringComparer.OrdinalIgnoreCase)
        {
            PlayerItemIds.ResidualMuscleId, PlayerItemIds.MedullaValveId, PlayerItemIds.PairedNerveId
        };

        public static bool IsRewardUnlocked(string id, int level) =>
            !IsRetiredReward(id) && (level >= 5 || !RequiresE.Contains(id)) && (level >= 10 || !RequiresR.Contains(id));

        private static IEnumerable<string> AvailableRewards(IEnumerable<string> catalog, IEnumerable<string> owned, JobType job, int level)
        {
            var excluded = new HashSet<string>(owned ?? Array.Empty<string>(), StringComparer.OrdinalIgnoreCase);
            var highestByFamily = ItemTierCatalog.FindHighestByFamily(excluded);
            bool hasAntigenSetup = HasCompoundAntigenSetup(excluded, highestByFamily, job);
            return (catalog ?? Array.Empty<string>()).Where(id => !string.IsNullOrWhiteSpace(id)
                    && IsRewardUnlocked(id, level)
                    && (hasAntigenSetup || !string.Equals(id, PlayerItemIds.CompoundAntigenId, StringComparison.OrdinalIgnoreCase))
                    && PlayerStatItemCatalog.IsRewardCandidate(id)
                    && ItemTierCatalog.IsRewardCandidate(id, highestByFamily)
                    && (!excluded.Contains(id) || PlayerStatItemCatalog.IsRepeatable(id)))
                .Distinct(StringComparer.OrdinalIgnoreCase);
        }

        private static bool HasCompoundAntigenSetup(HashSet<string> owned,
            IReadOnlyDictionary<string, ITieredItemDefinition> families, JobType job)
        {
            bool poison = job == JobType.Archer || families.ContainsKey(PoisonItemCatalog.FamilyId)
                || owned.Contains(PlayerItemIds.InfectionTransferenceId);
            bool bleed = job == JobType.Warrior || families.ContainsKey(BleedItemCatalog.FamilyId);
            bool slow = families.ContainsKey(SlowItemCatalog.FamilyId) || owned.Contains(PlayerItemIds.FrictionMucusId)
                || owned.Contains(PlayerItemIds.TentacleColonyId);
            return poison ? bleed || slow : bleed && slow;
        }

        private static bool ConflictsWithOffer(IReadOnlyList<string> selected, string candidate)
        {
            ItemTierCatalog.TryGet(candidate, out var tier);
            foreach (string id in selected)
            {
                if (string.Equals(id, candidate, StringComparison.OrdinalIgnoreCase)) return true;
                if (tier != null && ItemTierCatalog.TryGet(id, out var other)
                    && string.Equals(tier.FamilyId, other.FamilyId, StringComparison.OrdinalIgnoreCase)) return true;
            }
            return false;
        }

        private static void AddOffer(List<string> selected, List<string> available, string choice)
        {
            selected.Add(choice);
            available.RemoveAll(id => ConflictsWithOffer(selected, id));
        }

        public static bool RecoveryDue(int normalKills, int alreadyCreated) => alreadyCreated < RecoveriesPerRegion
            && normalKills >= (alreadyCreated + 1) * NormalKillsPerRecovery;

        public static bool TryUseEncounter(ICollection<string> used, string key)
        {
            if (string.IsNullOrEmpty(key) || used.Contains(key)) return false;
            used.Add(key);
            return true;
        }
    }

}
