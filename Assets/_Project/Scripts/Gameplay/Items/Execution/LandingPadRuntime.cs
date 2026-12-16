using System;

namespace Necrocis
{
    internal sealed class LandingPadRuntime
    {
        private const double Cooldown = 15;
        private double readyAt = double.NegativeInfinity;

        internal bool TryConsume(double now)
        {
            if (now < readyAt) return false;
            readyAt = now + Cooldown;
            return true;
        }

        internal void Clear() => readyAt = double.NegativeInfinity;

        internal void Capture(SavedItemStateData state, double now)
        {
            state.landingPadGuardRemaining = 0;
            state.landingPadCooldownRemaining = Math.Max(0, readyAt - now);
        }

        internal void Restore(SavedItemStateData state, double now)
        {
            double remaining = state.landingPadCooldownRemaining;
            readyAt = now + (double.IsFinite(remaining) ? Math.Clamp(remaining, 0, Cooldown) : 0);
        }
    }
}
