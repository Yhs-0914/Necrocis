using System;
using UnityEngine;

namespace Necrocis
{
    internal sealed class InfectiousMucusRuntime
    {
        private const float Radius = 2f;
        private const double Cooldown = 3;
        private double readyAt = double.NegativeInfinity;
        private StatusItemAcquisition acquisition;

        internal bool TryTransfer(EnemyController defeated, out EnemyController recipient)
        {
            recipient = null;
            double now = Time.timeAsDouble;
            var donorStatus = defeated != null ? defeated.StatusEffects : null;
            if (now < readyAt || donorStatus == null || !defeated.IsDead
                || !donorStatus.TryGetTransferablePoison(out var poison)) return false;

            float nearest = float.PositiveInfinity;
            Vector3 center = defeated.transform.position;
            foreach (var enemy in EnemyController.ActiveEnemyControllers)
            {
                if (!ItemEnemyQueries.IsTargetable(enemy) || enemy.IsRetiringLifetime
                    || enemy.StatusEffects == null || !enemy.StatusEffects.CanReceiveTransferredPoison) continue;

                Vector3 offset = enemy.transform.position - center;
                offset.y = 0f;
                float distance = offset.sqrMagnitude;
                if (distance > Radius * Radius || distance >= nearest) continue;
                nearest = distance;
                recipient = enemy;
            }

            if (recipient == null) return false;
            acquisition ??= new StatusItemAcquisition();
            if (!recipient.StatusEffects.TryReceiveTransferredPoison(poison, acquisition)) return false;
            readyAt = now + Cooldown;
            return true;
        }

        internal void Clear()
        {
            acquisition?.Retire();
            acquisition = null;
            readyAt = double.NegativeInfinity;
        }

        internal void Capture(SavedItemStateData state, double now)
            => state.infectiousMucusCooldownRemaining = Math.Max(0, readyAt - now);

        internal void Restore(SavedItemStateData state, double now)
        {
            Clear();
            double remaining = state.infectiousMucusCooldownRemaining;
            readyAt = now + (double.IsFinite(remaining) ? Math.Clamp(remaining, 0, Cooldown) : 0);
        }
    }
}
