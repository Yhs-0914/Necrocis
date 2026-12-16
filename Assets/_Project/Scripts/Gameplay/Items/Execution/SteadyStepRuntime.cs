using System;

namespace Necrocis
{
    internal sealed class SteadyStepRuntime
    {
        internal const float MoveSpeedBonus = 1f;
        private const double Duration = .8;
        private const double Cooldown = 6;

        private double buffUntil = double.NegativeInfinity;
        private double readyAt = double.NegativeInfinity;
        private EnemyHitLife guardedContact;

        internal bool IsActive(double now) => now < buffUntil;

        internal bool TryGuard(EnemyHitLife contact, double now)
        {
            if (now < readyAt) return false;
            guardedContact = contact;
            buffUntil = now + Duration;
            readyAt = now + Cooldown;
            return true;
        }

        internal bool GuardsRepeatedContact(EnemyController enemy, double now)
            => IsActive(now) && guardedContact.Enemy == enemy && guardedContact.IsCurrent;

        internal void Clear()
        {
            buffUntil = double.NegativeInfinity;
            readyAt = double.NegativeInfinity;
            guardedContact = default;
        }

        internal void Capture(SavedItemStateData state, double now)
        {
            state.steadyStepBuffRemaining = Math.Max(0, buffUntil - now);
            state.steadyStepCooldownRemaining = Math.Max(0, readyAt - now);
        }

        internal void Restore(SavedItemStateData state, double now)
        {
            double cooldown = Bound(state.steadyStepCooldownRemaining, Cooldown);
            readyAt = now + cooldown;
            buffUntil = now + Bound(state.steadyStepBuffRemaining, Math.Min(Duration, cooldown));
            guardedContact = default;
        }

        private static double Bound(double remaining, double maximum)
            => double.IsFinite(remaining) ? Math.Clamp(remaining, 0, maximum) : 0;
    }
}
