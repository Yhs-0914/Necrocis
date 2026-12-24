using System;
using UnityEngine;

namespace Necrocis
{
    internal sealed class ColdBloomRuntime
    {
        private const float Radius = 1.5f;
        private const float SlowRatio = .15f;
        private const double Duration = 1.2d;
        private const double Cooldown = 4d;
        private StatusItemAcquisition acquisition;
        private double readyAt = double.NegativeInfinity;
        private bool retiring;

        internal void TrySpread(Vector3 origin, double now)
        {
            if (retiring || now < readyAt) return;
            FindNearest(origin, out var first, out var second);
            if (!first.IsActiveCandidate) return;

            var source = acquisition ??= new StatusItemAcquisition(isPropagatedSlow: true);
            double previous = readyAt;
            readyAt = now + Cooldown;
            // Applying a speed modifier can synchronously defeat or recycle another actor.
            bool applied = Apply(first, source, now + Duration);
            applied |= Apply(second, source, now + Duration);
            if (applied && !source.Retired) CombatVfx.PlayColdBloom(origin);
            else if (ReferenceEquals(acquisition, source)) readyAt = previous;
        }

        private static void FindNearest(Vector3 origin, out EnemyHitLife first, out EnemyHitLife second)
        {
            first = second = default;
            float firstDistance = float.PositiveInfinity, secondDistance = float.PositiveInfinity;
            long firstId = long.MaxValue, secondId = long.MaxValue;
            foreach (var enemy in EnemyController.ActiveEnemyControllers)
            {
                if (!CanReceive(enemy)) continue;
                Vector3 offset = enemy.MovementPosition - origin;
                float distance = offset.x * offset.x + offset.z * offset.z;
                if (distance > Radius * Radius) continue;
                long id = EnemyHitLife.Identity(enemy);
                if (distance < firstDistance || (distance == firstDistance && id < firstId))
                {
                    second = first;
                    secondDistance = firstDistance;
                    secondId = firstId;
                    first = new EnemyHitLife(enemy);
                    firstDistance = distance;
                    firstId = id;
                }
                else if (distance < secondDistance || (distance == secondDistance && id < secondId))
                {
                    second = new EnemyHitLife(enemy);
                    secondDistance = distance;
                    secondId = id;
                }
            }
        }

        private static bool CanReceive(EnemyController enemy) => ItemEnemyQueries.IsTargetable(enemy)
            && enemy.isActiveAndEnabled && enemy.Stats != null && !enemy.IsRetiringLifetime && enemy.IsOrdinaryFieldEnemy;

        private static bool Apply(EnemyHitLife life, StatusItemAcquisition source, double deadline)
        {
            if (source.Retired || !life.IsActiveCandidate || !CanReceive(life.Enemy)) return false;
            var enemy = life.Enemy;
            var status = enemy.StatusEffects ?? ItemEnemyQueries.EnsureStatusController(enemy);
            if (status == null || source.Retired || !life.IsActiveCandidate || enemy.IsDead) return false;
            status.ApplyItemSlowUntil(SlowRatio, deadline, source);
            return true;
        }

        internal void Clear()
        {
            var retired = acquisition;
            acquisition = null;
            readyAt = double.NegativeInfinity;
            if (retired == null) return;
            retired.Retire();
            retiring = true;
            try
            {
                using var enemies = EnemyHitLife.CaptureOwned(EnemyController.ActiveEnemyControllers);
                for (int i = 0; i < enemies.Length; i++)
                    if (enemies[i].IsCurrent) enemies[i].Enemy.StatusEffects?.RemoveItemSlow(retired);
            }
            finally { retiring = false; }
        }

        internal void Capture(SavedItemStateData state, double now)
            => state.coldBloomCooldownRemaining = Math.Max(0d, readyAt - now);

        internal void Restore(SavedItemStateData state, double now)
        {
            Clear();
            double remaining = state.coldBloomCooldownRemaining;
            if (double.IsFinite(remaining) && remaining > 0d) readyAt = now + Math.Min(remaining, Cooldown);
        }
    }
}
