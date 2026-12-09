using System;

namespace Necrocis
{
    internal sealed class LandingPadRuntime
    {
        internal const float DamageMultiplier = .8f;
        private const double Duration = 2;
        private const double Cooldown = 10;
        private double guardUntil = double.NegativeInfinity;
        private double readyAt = double.NegativeInfinity;

        internal bool CompleteTraversal(double now)
        {
            if (now < readyAt) return false;
            guardUntil = now + Duration;
            readyAt = now + Cooldown;
            return true;
        }

        internal bool TryConsume(double now)
        {
            if (now >= guardUntil) return false;
            guardUntil = double.NegativeInfinity;
            return true;
        }

        internal void Clear()
        {
            guardUntil = double.NegativeInfinity;
            readyAt = double.NegativeInfinity;
        }

        internal void Capture(SavedItemStateData state, double now)
        {
            state.landingPadGuardRemaining = Math.Max(0, guardUntil - now);
            state.landingPadCooldownRemaining = Math.Max(0, readyAt - now);
        }

        internal void Restore(SavedItemStateData state, double now)
        {
            double cooldown = Bound(state.landingPadCooldownRemaining, Cooldown);
            readyAt = now + cooldown;
            guardUntil = now + Bound(state.landingPadGuardRemaining, Math.Min(Duration, cooldown));
        }

        private static double Bound(double remaining, double maximum)
            => double.IsFinite(remaining) ? Math.Clamp(remaining, 0, maximum) : 0;
    }
}
