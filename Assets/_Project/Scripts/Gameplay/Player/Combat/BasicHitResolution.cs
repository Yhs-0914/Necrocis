using System;
using UnityEngine;

namespace Necrocis
{
    // Capture the old status courses before the primary HP mutation. This value belongs to
    // one target life, never to the pooled object or to the next attack.
    internal readonly struct BasicHitResolution
    {
        private readonly IProjectileItemEffects effects;
        private readonly EnemyHitLife life;
        private readonly bool primary;
        private readonly ClotDisruptorHit clot;
        private readonly SlowCoagulumCast.Hit coagulum;
        private readonly NerveWickHit wick;

        internal BasicHitResolution(IProjectileItemEffects effects, EnemyHitLife life, bool primary,
            SlowCoagulumCast melee = default)
        {
            this.effects = effects;
            this.life = life;
            this.primary = primary;
            clot = primary ? effects?.PrepareClotDisruptorHit(life.Enemy) ?? default : default;
            wick = primary ? effects?.PrepareNerveWickHit(life.Enemy) ?? default : default;
            coagulum = melee.Prepare(life.Enemy);
        }

        // HP, execution, existing bleed, new statuses, then the one-shot echo.
        // Any one of these may synchronously return a projectile to its pool.
        internal bool Resolve(DamageResult hit, float damage, Vector3 position, ItemHitOrigin origin,
            Func<uint, bool> current, uint version, out bool extended)
        {
            extended = false;
            if (!current(version)) return false;
            if (!hit.IsUnblockedHit || effects == null || !effects.IsAvailable) return true;
            var enemy = life.Enemy;
            effects.TryApplyPostDamageExecutionInstinct(enemy, damage, hit, life.Generation);
            if (!current(version)) return false;
            clot.Resolve(hit);
            if (!current(version)) return false;
            extended = coagulum.TryResolve(hit);
            if (!current(version)) return false;
            effects.ApplyCommonOnHitEffects(enemy, damage, position, life.Generation, origin, hit, wick);
            if (!current(version)) return false;
            if (primary) effects.NotifyDirectBasicHit(enemy, life.Generation, hit);
            return current(version);
        }
    }
}
