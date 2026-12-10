using System;
using UnityEngine.Pool;
using UnityEngine;

namespace Necrocis
{
    public readonly struct ExplosionAttackProfile
    {
        public readonly float Radius;
        public readonly float SplashRatio;
        public readonly HealthEffectSource Source;
        private readonly float directRatio;

        public bool Enabled => Radius > 0f;

        internal ExplosionAttackProfile(float directRatio, float radius, float splashRatio, HealthEffectSource source)
        {
            this.directRatio = directRatio;
            Radius = radius;
            SplashRatio = splashRatio;
            Source = source;
        }

        internal BasicAttackDamage ScaleDirect(BasicAttackDamage damage) => Enabled ? damage.ScaleAuthored(directRatio) : damage;
        public float ScaleDirect(float damage) => Enabled ? BeamAttackProfile.Scale(damage, directRatio) : damage;
    }

    internal static class ItemExplosion
    {
        private static Collider[] buffer = new Collider[24];

        internal static void Apply(ExplosionAttackProfile profile, Vector3 center, EnemyController primary, float hitDamage,
            LayerMask mask, IProjectileItemEffects effects, Func<uint, bool> isEmitterCurrent = null, uint generation = 0, int? rubbleToken = null)
        {
            if (!profile.Enabled || !IsCurrent()) return;
            // Snapshot recipient lives before effects or damage callbacks can recycle a target or start another blast.
            using var hits = EnemyHitSnapshot.SphereOwned(center, profile.Radius, mask, ref buffer);
            float damage = BeamAttackProfile.Scale(hitDamage, profile.SplashRatio);
            if (rubbleToken.HasValue)
                ResidueRubble.HitArea(center, profile.Radius, Vector3.forward, 180, damage, mask, rubbleToken.Value);
            if (!IsCurrent()) return;
            BloodCellBurstVfx.Play(center, primary, profile.Radius);

            using var recipients = HashSetPool<EnemyController>.Get(out var seen);
            var candidates = hits.Buffer;
            for (int i = 0; i < hits.Length; i++)
            {
                var hit = candidates[i];
                var enemy = hit.Enemy;
                if (!IsCurrent()) return;
                if (!hit.IsCurrent || !hit.Collider.enabled || !hit.Collider.gameObject.activeInHierarchy
                    || enemy == null || enemy == primary || enemy.IsDead
                    || !EnemyReceivingShape.IntersectsSphere(enemy, center, profile.Radius) || !seen.Add(enemy)) continue;
                var life = new EnemyHitLife(enemy);
                var hitEffect = effects.PrepareTargetHit(enemy, damage, false);
                float adjusted = hitEffect.Damage;
                var directHit = enemy.TakeItemHit(hitEffect, profile.Source);
                if (!IsCurrent()) return;
                effects.TryApplyPostDamageExecutionInstinct(enemy, adjusted, directHit, life.Generation);
                if (!IsCurrent()) return;
                effects.ApplyCommonOnHitEffects(enemy, adjusted, center, life.Generation, ItemHitOrigin.IndirectItem);
            }

            bool IsCurrent() => effects != null && effects.IsAvailable
                && (isEmitterCurrent == null || isEmitterCurrent(generation));
        }

    }
}
