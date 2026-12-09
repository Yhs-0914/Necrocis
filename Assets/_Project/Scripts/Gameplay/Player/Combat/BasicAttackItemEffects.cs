using System;
using UnityEngine;

namespace Necrocis
{
    internal readonly struct RangedPowerSize
    {
        private readonly float growth;
        internal RangedPowerSize(float power)
        {
            growth = Mathf.Min(.30f, .02f * (Mathf.Max(0f, power) - 1f));
        }
        internal float Projectile => 1f + growth;
        internal float Beam => 1f + growth * .5f;
    }

    public enum ItemHitOrigin { DirectAttack, SplitProjectile, VoidProjectile, IndirectItem }

    // Piercing settings belong to a launched projectile, even after inventory changes.
    public readonly struct PiercingProjectileProfile
    {
        public static PiercingProjectileProfile None => new PiercingProjectileProfile(1, 1f, 0f);
        public int MaxTargets { get; }
        public float SubsequentDamageRatio { get; }
        public float ConversionDamageBonus { get; }
        private readonly double calculationRatio;

        public PiercingProjectileProfile(int maxTargets, float subsequentDamageRatio, float conversionDamageBonus)
        {
            if (maxTargets < 1) throw new ArgumentOutOfRangeException(nameof(maxTargets));
            if (float.IsNaN(subsequentDamageRatio) || float.IsInfinity(subsequentDamageRatio)
                || subsequentDamageRatio <= 0f || subsequentDamageRatio > 1f)
                throw new ArgumentOutOfRangeException(nameof(subsequentDamageRatio));
            if (float.IsNaN(conversionDamageBonus) || float.IsInfinity(conversionDamageBonus) || conversionDamageBonus < 0f)
                throw new ArgumentOutOfRangeException(nameof(conversionDamageBonus));
            MaxTargets = maxTargets;
            SubsequentDamageRatio = subsequentDamageRatio;
            ConversionDamageBonus = conversionDamageBonus;
            // Match the catalog's decimal description: .9 squared must not turn 81 HP into 80 + a remainder.
            calculationRatio = (double)(decimal)subsequentDamageRatio;
        }

        private double RatioAt(int previousHitCount) => Math.Pow(calculationRatio, Math.Max(0, previousHitCount));
        public float DamageMultiplier(int previousHitCount) => (float)RatioAt(previousHitCount);

        internal BasicAttackDamage ScaleDamage(BasicAttackDamage damage, int previousHitCount)
            => damage.Precise ? damage.Scale(RatioAt(previousHitCount)) : damage.Scale(DamageMultiplier(previousHitCount));
    }

    public readonly struct SplitAttackProfile
    {
        public static SplitAttackProfile None => default;
        public string ItemId { get; }
        public float ChildDamageRatio { get; }
        public float ChildSize { get; }
        public HealthEffectSource Source { get; }
        public bool Enabled => !string.IsNullOrEmpty(ItemId);
        private readonly double calculationRatio;

        public SplitAttackProfile(string itemId, float childDamageRatio, HealthEffectSource source)
            : this(itemId, childDamageRatio, source, 1f) { }

        public SplitAttackProfile(string itemId, float childDamageRatio, HealthEffectSource source, float childSize)
        {
            if (string.IsNullOrWhiteSpace(itemId)) throw new ArgumentException("A split item ID is required.", nameof(itemId));
            if (float.IsNaN(childDamageRatio) || float.IsInfinity(childDamageRatio) || childDamageRatio <= 0f)
                throw new ArgumentOutOfRangeException(nameof(childDamageRatio));
            if (!float.IsFinite(childSize) || childSize <= 0f) throw new ArgumentOutOfRangeException(nameof(childSize));
            ItemId = itemId;
            ChildDamageRatio = childDamageRatio;
            Source = source;
            ChildSize = childSize;
            calculationRatio = (double)(decimal)childDamageRatio;
        }

        internal SplitAttackProfile WithPowerSize(float scale)
            => Enabled ? new SplitAttackProfile(ItemId, ChildDamageRatio, Source, ChildSize * scale) : None;

        public float ScaleDamage(float nominalDamage) => (float)((double)nominalDamage * calculationRatio);
    }

    public readonly struct BeamAttackProfile
    {
        private readonly decimal damageMultiplier;
        public int MaxTargets { get; }
        public float DamageMultiplier => (float)damageMultiplier;
        public SplitAttackProfile SplitProfile { get; }
        public int VisualTier { get; }
        public float ProjectileScale { get; }

        public BeamAttackProfile(int maxTargets, decimal damageMultiplier, SplitAttackProfile splitProfile = default, int visualTier = 0)
            : this(maxTargets, damageMultiplier, splitProfile, visualTier, 1f) { }

        public BeamAttackProfile(int maxTargets, decimal damageMultiplier, SplitAttackProfile splitProfile, int visualTier, float projectileScale)
        {
            if (maxTargets < 1) throw new ArgumentOutOfRangeException(nameof(maxTargets));
            if (damageMultiplier <= 0m) throw new ArgumentOutOfRangeException(nameof(damageMultiplier));
            if (!float.IsFinite(projectileScale) || projectileScale <= 0f) throw new ArgumentOutOfRangeException(nameof(projectileScale));
            MaxTargets = maxTargets;
            this.damageMultiplier = damageMultiplier;
            SplitProfile = splitProfile;
            VisualTier = visualTier;
            ProjectileScale = projectileScale;
        }

        internal BeamAttackProfile WithPowerSize(RangedPowerSize size)
            => new BeamAttackProfile(MaxTargets, damageMultiplier, SplitProfile.WithPowerSize(size.Projectile),
                VisualTier, ProjectileScale * size.Beam);

        public float ScaleDamage(float damage) => (float)((double)damage * (double)damageMultiplier);
        internal BasicAttackDamage ScaleDamage(BasicAttackDamage damage) => damage.Scale((double)damageMultiplier);
        public static float Scale(float damage, float ratio) => (float)((double)damage * (double)(decimal)ratio);
    }

    // Other projectile effects retain their existing live lookups; piercing is captured at launch.
    public interface IProjectileItemEffects
    {
        bool IsAvailable { get; }
        ExplosionAttackProfile CaptureExplosionProfile(bool beam);
        void ApplyCommonOnHitEffects( EnemyController enemy, float hitDamage, Vector3 hitPosition, uint? expectedGeneration = null,
            ItemHitOrigin origin = ItemHitOrigin.DirectAttack, DamageResult directHit = default, NerveWickHit wick = default);
        float ApplyPerTargetDamageModifiers(EnemyController enemy, float damage);
        void NotifyDirectBasicHit(EnemyController enemy, uint generation, DamageResult hit) { }
        ClotDisruptorHit PrepareClotDisruptorHit(EnemyController enemy, Vector3 towardSource) => default;
        NerveWickHit PrepareNerveWickHit(EnemyController enemy) => default;
        ItemTargetHit PrepareTargetHit(EnemyController enemy, float damage, bool canSwitch)
            => new ItemTargetHit(ApplyPerTargetDamageModifiers(enemy, damage));
        ItemTargetHit PrepareBasicTargetHit(EnemyController enemy, BasicAttackDamage damage, bool canSwitch)
            => PrepareTargetHit(enemy, damage.Value, canSwitch);
        int GetBoomerangMaxHitsPerPass();
        float GetBoomerangRepeatHitDamageMultiplier();
        float GetBoomerangReturnDistance();
        float GetBoomerangReturnDistance(float minimumReturnDistance);
        float GetExplosionDamageMultiplier();
        float GetExplosionRadius();
        float GetHomingSearchRadius();
        float GetHomingTurnRate();
        HealthEffectSource GetItemHealthEffectSource(string itemId, string effectId);
        int GetPiercingHitCount();
        float GetPiercingHitDamageMultiplier(int previousHitCount);
        PiercingProjectileProfile CapturePiercingProfile();
        SplitAttackProfile CaptureSplitProfile();
        float GetPulseAmplitude();
        float GetPulseFrequency();
        float GetRangeMultiplier();
        int GetReflectionBounceCount();
        float GetScaleMultiplier();
        bool HasExplosiveBloodCell { get; }
        bool HasHomingCell { get; }
        bool HasPiercingMucus { get; }
        bool HasPulseBullet { get; }
        bool HasRefluxOrgan { get; }
        bool HasSplitTissue { get; }
        float RollUnstableCellProjectileSpeedMultiplier(out float damageMultiplier);
        void SpawnSplitProjectiles(Vector3 origin, Vector3 forwardDirection, float damage, LayerMask mask, float range);
        void SpawnCapturedSplitProjectiles(Vector3 origin, Vector3 forwardDirection, float damage, LayerMask mask, float range, SplitAttackProfile profile);
        void TryApplyPostDamageExecutionInstinct(EnemyController enemy, float appliedDamage, uint? expectedGeneration = null);
    }

    public interface IBasicAttackItemEffects : IProjectileItemEffects, IBasicAttackReadModel
    {
        AcidSealHit PrepareAcidSealHit(EnemyController enemy) => default;
        SlowCoagulumCast BeginSlowCoagulumCast() => default;
        BeamAttackProfile CaptureBeamProfile();
        float BeamDamageMultiplier { get; }
        int BeamHitBufferSize { get; }
        float BeamRadius { get; }
        float BeamRadiusForScale(float scale) => BeamRadius / GetScaleMultiplier() * scale;
        float CellProliferationDamageMultiplier { get; }
        float GetAccuracyPenaltyAngle();
        void SettleRecoveryBeforeAttack() { }
        float GetAttackCooldownMultiplier(bool meleeAttack = false);
        bool TryGetGuidedBeamDirection(Vector3 origin, Vector3 direction, float range, out Vector3 aim);
        void ApplyBeamExplosion(Vector3 center, EnemyController primary, float sourceDamage);
        float GetBackShotDamageMultiplier();
        int GetForwardProjectileCount();
        float GetForwardProjectileDamageMultiplier(int projectileCount);
        float GetMeleeRangeMultiplier();
        float GetOutgoingBasicDamageFlatBonus();
        BasicAttackDamage CaptureBasicDamage(float baseDamage, out float flatBonus)
        {
            flatBonus = GetOutgoingBasicDamageFlatBonus();
            return baseDamage + flatBonus;
        }
        BasicAttackDamage CaptureBasicDamageAt(float baseDamage, double attackTime, out float flatBonus)
            => CaptureBasicDamage(baseDamage, out flatBonus);
        float GetOutgoingBasicDamageMultiplier();
        float GetRangedBasicDamageMultiplier();
        float GetSpreadAngleForCount(int projectileCount);
        bool HasBeamOrgan { get; }
        bool HasLaryngealNerve { get; }
        void NotifyBasicAttackPerformed(float attackDamage, LayerMask mask, float range, Vector3 forwardDirection);
        void NotifyBasicAttackPerformedAt(float damage, LayerMask mask, float range, Vector3 direction, double attackTime)
            => NotifyBasicAttackPerformed(damage, mask, range, direction);
        bool RollCellProliferation();
        float RollUnstableCoreDamageMultiplier();
        float GetUnstableCoreMultiplierAt(double attackTime) => RollUnstableCoreDamageMultiplier();
    }
}
