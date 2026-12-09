using System.Runtime.CompilerServices;
using UnityEngine;

namespace Necrocis
{
    internal sealed class ClotDisruptorRuntime
    {
        private sealed class Cooldown
        {
            internal double ReadyAt = double.NegativeInfinity;
        }

        private ConditionalWeakTable<EnemyLogicalLife, Cooldown> targets;
        private uint generation;

        internal ClotDisruptorHit Prepare(EnemyController target, Vector3 towardSource, double now)
        {
            if (target == null || target.LogicalLife == null || target.IsDead || target.IsRetiringLifetime
                || !IsRear(target.LogicalFacingDirection, towardSource)) return default;
            if (targets != null && targets.TryGetValue(target.LogicalLife, out var cooldown)
                && now < cooldown.ReadyAt) return default;
            var course = target.StatusEffects?.FindFutureBleedTick(now);
            return course == null ? default : new ClotDisruptorHit(this, generation, target, course);
        }

        internal static bool IsRear(Vector3 facing, Vector3 towardSource)
        {
            towardSource.y = 0f;
            return Vector3.Dot(facing, towardSource.normalized) <= -.5f + .000001f;
        }

        internal void Activate(uint preparedGeneration, EnemyHitLife life, PeriodicDamageCourse course, double due)
        {
            if (preparedGeneration != generation || !life.IsActiveCandidate || life.Enemy.IsDead) return;
            var target = life.Enemy;
            if (target.LogicalLife == null || target.IsRetiringLifetime || target.StatusEffects == null) return;
            double now = Time.timeAsDouble;
            targets ??= new ConditionalWeakTable<EnemyLogicalLife, Cooldown>();
            var cooldown = targets.GetValue(target.LogicalLife, _ => new Cooldown());
            double previous = cooldown.ReadyAt;
            if (now < previous) return;

            // Reserve before the tick can synchronously raise a second hit or kill event.
            cooldown.ReadyAt = now + 4d;
            Vector3 position = target.MovementPosition;
            if (!target.StatusEffects.TryAdvanceBleedTick(course, due, now, out var hit))
            {
                cooldown.ReadyAt = previous;
                return;
            }
            if (hit.IsUnblockedHit) CombatVfx.PlayClotDisruptor(position);
        }

        internal void Clear()
        {
            targets = null;
            unchecked { generation++; }
        }
    }

    public readonly struct ClotDisruptorHit
    {
        private readonly ClotDisruptorRuntime runtime;
        private readonly uint generation;
        private readonly EnemyHitLife target;
        private readonly PeriodicDamageCourse course;
        private readonly double due;

        internal ClotDisruptorHit(ClotDisruptorRuntime runtime, uint generation, EnemyController target, PeriodicDamageCourse course)
        {
            this.runtime = runtime;
            this.generation = generation;
            this.target = new EnemyHitLife(target);
            this.course = course;
            due = course.Next;
        }

        internal void Resolve(DamageResult hit)
        {
            if (hit.IsUnblockedHit) runtime?.Activate(generation, target, course, due);
        }
    }
}
