using System;

namespace Necrocis
{
    internal sealed class CiliatedSoleRuntime
    {
        internal const float MoveSpeedBonus = 3f;
        private const double Duration = 1.0;
        private const double Cooldown = 2.0;

        private double buffUntil = double.NegativeInfinity;
        private double readyAt = double.NegativeInfinity;

        internal bool IsActive(double now) => now < buffUntil;

        internal void CompleteDash(double now)
        {
            if (now < readyAt) return;
            buffUntil = now + Duration;
            readyAt = now + Cooldown;
        }

        internal void Clear()
        {
            buffUntil = double.NegativeInfinity;
            readyAt = double.NegativeInfinity;
        }

        internal void Capture(SavedItemStateData state, double now)
        {
            state.ciliatedSoleBuffRemaining = Math.Max(0, buffUntil - now);
            state.ciliatedSoleCooldownRemaining = Math.Max(0, readyAt - now);
        }

        internal void Restore(SavedItemStateData state, double now)
        {
            double cooldown = BoundRemaining(state.ciliatedSoleCooldownRemaining, Cooldown);
            readyAt = now + cooldown;
            buffUntil = now + BoundRemaining(state.ciliatedSoleBuffRemaining, Math.Min(Duration, cooldown));
        }

        private static double BoundRemaining(double value, double maximum)
            => double.IsNaN(value) ? 0 : Math.Max(0, Math.Min(value, maximum));
    }
}
