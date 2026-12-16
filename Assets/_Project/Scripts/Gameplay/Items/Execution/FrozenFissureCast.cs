using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Necrocis
{
    internal sealed class FrozenFissureRuntime
    {
        private sealed class Cooldown
        {
            internal double ReadyAt = double.NegativeInfinity;
        }

        private ConditionalWeakTable<EnemyLogicalLife, Cooldown> targets;
        internal uint Generation { get; private set; }

        internal bool TryConsume(EnemyController target, EnemyStatusEffectController.SlowCourse slow, double now)
        {
            targets ??= new ConditionalWeakTable<EnemyLogicalLife, Cooldown>();
            var cooldown = targets.GetValue(target.LogicalLife, _ => new Cooldown());
            double previous = cooldown.ReadyAt;
            if (now < previous) return false;
            cooldown.ReadyAt = now + 6d;
            if (target.StatusEffects?.TryConsumeSlow(slow, now, .75d) == true) return true;
            cooldown.ReadyAt = previous;
            return false;
        }

        internal void Clear()
        {
            targets = null;
            unchecked { Generation++; }
        }
    }

    // One instance is shared by an entire cast, including every projectile in a fan.
    internal sealed class FrozenFissureCast
    {
        private const int MaxTargets = 2;
        private readonly FrozenFissureRuntime runtime;
        private readonly uint generation;
        private readonly float damage;
        private readonly HealthEffectSource source;
        private readonly HashSet<long> seen = new HashSet<long>();
        private int activated;

        internal FrozenFissureCast(FrozenFissureRuntime runtime, float attackPower, HealthEffectSource source)
        {
            this.runtime = runtime;
            generation = runtime.Generation;
            damage = attackPower * .55f;
            this.source = source;
        }

        internal Impact Prepare(EnemyController target)
        {
            if (generation != runtime.Generation || activated >= MaxTargets || target.LogicalLife == null
                || seen.Contains(EnemyHitLife.Identity(target))) return default;
            return new Impact(this, target, target.StatusEffects?.CaptureStrongestSlow(Time.timeAsDouble));
        }

        private void Confirm(EnemyController target, EnemyStatusEffectController.SlowCourse? slow)
        {
            if (generation != runtime.Generation || activated >= MaxTargets || !seen.Add(EnemyHitLife.Identity(target))
                || !slow.HasValue || target.IsDead || target.IsRetiringLifetime) return;

            // Reserve the cast slot before speed-stat callbacks can enter another hit.
            activated++;
            var life = new EnemyHitLife(target);
            if (!runtime.TryConsume(target, slow.Value, Time.timeAsDouble))
            {
                activated--;
                return;
            }

            if (generation != runtime.Generation || !life.IsActiveCandidate || target.IsDead) return;
            Vector3 position = target.transform.position;
            if (target.TryTakeDamage(damage, source).IsUnblockedHit)
                CombatVfx.PlayFrozenFissure(position);
        }

        internal readonly struct Impact
        {
            private readonly FrozenFissureCast cast;
            private readonly EnemyHitLife target;
            private readonly EnemyStatusEffectController.SlowCourse? slow;

            internal Impact(FrozenFissureCast cast, EnemyController target, EnemyStatusEffectController.SlowCourse? slow)
            {
                this.cast = cast;
                this.target = new EnemyHitLife(target);
                this.slow = slow;
            }

            internal void Resolve(DamageResult hit)
            {
                if (cast != null && hit.IsUnblockedHit && target.IsActiveCandidate)
                    cast.Confirm(target.Enemy, slow);
            }
        }
    }
}
