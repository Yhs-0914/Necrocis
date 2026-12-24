using UnityEngine;

namespace Necrocis
{
    internal sealed class SlowCoagulumRuntime
    {
        internal uint Generation { get; private set; }

        internal SlowCoagulumCast BeginCast() => new SlowCoagulumCast(this, Generation);

        internal void Clear()
        {
            unchecked { Generation++; }
        }
    }

    public readonly struct SlowCoagulumCast
    {
        private readonly SlowCoagulumRuntime runtime;
        private readonly uint generation;

        internal SlowCoagulumCast(SlowCoagulumRuntime runtime, uint generation)
        {
            this.runtime = runtime;
            this.generation = generation;
        }

        private bool IsCurrent => runtime != null && generation == runtime.Generation;

        internal Hit Prepare(EnemyController target)
        {
            if (!IsCurrent || target.StatusEffects is not { IsSlowed: true } status) return default;
            var course = status.FindBleedForBonusTick(Time.timeAsDouble);
            return course == null ? default : new Hit(this, target, course);
        }

        internal readonly struct Hit
        {
            private readonly SlowCoagulumCast cast;
            private readonly EnemyHitLife target;
            private readonly PeriodicDamageCourse course;

            internal Hit(SlowCoagulumCast cast, EnemyController target, PeriodicDamageCourse course)
            {
                this.cast = cast;
                this.target = new EnemyHitLife(target);
                this.course = course;
            }

            internal bool TryResolve(DamageResult result)
            {
                if (!result.IsUnblockedHit || !cast.IsCurrent || !target.IsActiveCandidate) return false;
                var enemy = target.Enemy;
                if (enemy.StatusEffects?.TryAddBleedTick(course, Time.timeAsDouble) != true) return false;
                CombatVfx.PlaySlowCoagulum(enemy.MovementPosition);
                return true;
            }
        }
    }
}
