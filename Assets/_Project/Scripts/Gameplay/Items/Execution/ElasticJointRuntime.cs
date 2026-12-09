using System;
using UnityEngine;

namespace Necrocis
{
    internal sealed class ElasticJointRuntime
    {
        internal const float MoveSpeedBonus = .55f;
        private const double RequiredWalking = .5;
        private const double Duration = .7;
        private const double Cooldown = 2.5;
        private static readonly float TurnDot = Mathf.Cos(100f * Mathf.Deg2Rad);

        private double walkingSeconds;
        private Vector3 previousDirection;
        private double buffUntil = double.NegativeInfinity;
        private double readyAt = double.NegativeInfinity;

        internal bool IsActive(double now) => now < buffUntil;

        internal bool ObserveStep(Vector3 direction, double stepSeconds, double now)
        {
            if (direction == Vector3.zero)
            {
                BreakWalk();
                return false;
            }

            bool triggered = now >= readyAt && walkingSeconds >= RequiredWalking - .000001
                && Vector3.Dot(previousDirection, direction) <= TurnDot + .00001f;
            previousDirection = direction;
            walkingSeconds = Math.Min(RequiredWalking, walkingSeconds + stepSeconds);
            if (!triggered) return false;

            buffUntil = now + Duration;
            readyAt = now + Cooldown;
            return true;
        }

        internal void BreakWalk()
        {
            walkingSeconds = 0;
            previousDirection = Vector3.zero;
        }

        internal void Clear()
        {
            BreakWalk();
            buffUntil = double.NegativeInfinity;
            readyAt = double.NegativeInfinity;
        }

        internal void Capture(SavedItemStateData state, double now)
        {
            state.elasticJointBuffRemaining = Math.Max(0, buffUntil - now);
            state.elasticJointCooldownRemaining = Math.Max(0, readyAt - now);
        }

        internal void Restore(SavedItemStateData state, double now)
        {
            BreakWalk();
            double cooldown = Bound(state.elasticJointCooldownRemaining, Cooldown);
            readyAt = now + cooldown;
            buffUntil = now + Bound(state.elasticJointBuffRemaining, Math.Min(Duration, cooldown));
        }

        private static double Bound(double remaining, double maximum)
            => double.IsFinite(remaining) ? Math.Clamp(remaining, 0, maximum) : 0;
    }
}
