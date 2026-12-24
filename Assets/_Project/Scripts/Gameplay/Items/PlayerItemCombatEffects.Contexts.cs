using UnityEngine;
namespace Necrocis
{
    public partial class PlayerItemCombatEffects
    {
        public bool IsAvailable => this != null;
        string IItemEffectLifecycle.DescribeItem(string id) => DescribeItem(id);
        void IItemEffectLifecycle.RetireItemHealthSources(string id) => RetireItemHealthSources(id);
        private ItemCompanionRuntime companionRuntime;
        private ItemCompanionRuntime Companions => companionRuntime ?? (companionRuntime=new ItemCompanionRuntime(this,this,Ownership,Queries));
        private ItemKillEffects killEffects;
        private ItemKillEffects KillEffects => killEffects ?? (killEffects=new ItemKillEffects(this,Timed.bloodRuntime,killState));
        Transform IItemCompanionOwner.OwnerTransform => transform;
        bool IItemCompanionOwner.HasBloodDroneItem => Ownership.hasBloodDroneItem;
        bool IItemCompanionOwner.HasGuardianOrganItem => Ownership.hasGuardianOrganItem;
        float IItemCompanionOwner.BloodDroneOrbitRadius => bloodDroneOrbitRadius;
        float IItemCompanionOwner.BloodDroneTargetRadius => bloodDroneTargetRadius;
        float IItemCompanionOwner.BloodDroneFireInterval => ((IItemCombatSettings)this).bloodDroneFireInterval;
        float IItemCompanionOwner.BloodDroneDamageMultiplier => ((IItemCombatSettings)this).bloodDroneDamageMultiplier;
        float IItemCompanionOwner.GuardianOrganOrbitRadius => guardianOrganOrbitRadius;
        float IItemCompanionOwner.GuardianOrganBlockRadius => guardianOrganBlockRadius;
        float IItemCompanionOwner.GuardianOrganCooldown => ((IItemCombatSettings)this).guardianOrganCooldown;
        EnemyController IItemCompanionOwner.FindClosestEnemy(Vector3 center, float radius, bool preferNormal)
            => Queries.FindClosestEnemy(center, radius, preferNormal: preferNormal);
        float IItemCompanionOwner.GetCompanionBaseDamage() => Queries.GetCompanionBaseDamage();
        Vector3 IItemCompanionOwner.GetPlayerVisualCenter() => GetPlayerVisualCenter();
        void IItemCompanionOwner.ReleaseBioSummon(PlayerBioSummon summon) => ReleaseBioSummon(summon);
        ItemKillEffectSettings IItemKillActions.Settings => new ItemKillEffectSettings(electricChainDamage,electricChainRadius,electricChainMaxHits,electricChainCooldown,infectionTransferRadius,infectionTransferMaxTargets,infectionTransferDuration,infectionTransferTickInterval,infectionTransferTickDamage,infectionTransferCooldown,macrophageDuration,macrophageAttackBonusPerStack,macrophageMaxStacks,gluttonousOrganDuration,gluttonousOrganMoveBonusPerStack,gluttonousOrganMaxStacks,parasiticBombChance,parasiticBombRadius,parasiticBombDamageMultiplier);
        PeriodicItemEffects IItemKillActions.InfectionDots => Attack.Infection;
        bool IItemKillActions.IsActiveAndEnabled => this != null && isActiveAndEnabled;
        bool IItemKillActions.HasCachedMacrophage => Ownership.hasMacrophageItem;
        bool IItemKillActions.HasCachedGluttonous => Ownership.hasGluttonousOrganItem;
        Vector3 IItemKillActions.OwnerVisualCenter => GetPlayerVisualCenter();
        System.Collections.Generic.List<EnemyController> IItemKillActions.SharedTargets => tempEnemyTargets;
        EnemyController IItemKillActions.FindClosestEnemy(Vector3 center,float radius,System.Collections.Generic.List<EnemyController> excluded) => Queries.FindClosestEnemy(center,radius,excluded);
        void IItemKillActions.SpawnElectricChainVisual(ElectricChainFlash.Contact from, ElectricChainFlash.Contact to, int hop)
            => ElectricChainFlash.Play(from, to, hop, killState);
        void IItemKillActions.SpawnParasiticBombVisual(Vector3 center,float radius) => ParasiticBombRupture.Play(center, radius);
        void IItemKillActions.SpawnInfectedHost(EnemyController enemy) => Companions.TrySpawnInfectedHost(enemy);
        bool IItemKillActions.CanGrowBloodContract => Ownership.HasBloodContract && playerStats != null && !playerStats.IsDead;
        int IItemKillActions.BloodContractPeriod => bloodContractKillsPerHeal;
        int IItemKillActions.BloodContractMaximum => bloodContractMaxHealthGainCount;
        float IItemKillActions.BloodContractGain => bloodContractHealthGainAmount;
        bool IItemKillActions.HasStatsOwner => playerStats != null;
        // Keep the original cached recipient readable across synchronous removal callbacks.
        CharacterStats IItemKillActions.Recipient => playerStats?.RuntimeStats;
        internal float TrimContractCapacity(float excess)
        {
            float removed = Mathf.Min(Timed.bloodRuntime.GrantedCapacity, excess);
            if (removed > 0f)
            {
                Timed.bloodRuntime.SetGrantedCapacity(Timed.bloodRuntime.GrantedCapacity - removed);
                playerStats.RuntimeStats.SetSourceModifier(CharacterStatType.MaxHealth, Timed.bloodRuntime.GrantedCapacity,
                    CharacterStatModifierMode.FlatAfterMinimum, this);
            }
            return excess - removed;
        }

        void IItemKillActions.GrantBloodContractHealth(float gain)
        {
            gain = PlayerHealthRules.CapacityGrant(playerStats.MaxHealth, gain);
            Timed.bloodRuntime.SetGrantedCapacity(Timed.bloodRuntime.GrantedCapacity + gain);
            float healed = playerStats.RuntimeStats.GrantMaxHealthAndHeal(gain, this, GetItemHealthEffectSource(BloodContractId, "heal"));
            SaveService.RecordPlayerHealing(healed);
        }
    }
}
