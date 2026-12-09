using System;

namespace Necrocis
{
    internal sealed class EscapeVeinRuntime
    {
        internal const float MoveSpeedBonus = .85f;
        private const double Duration = 1.5;
        private const double Cooldown = 8;

        private double buffUntil = double.NegativeInfinity;
        private double readyAt = double.NegativeInfinity;

        internal bool IsActive(double now) => now < buffUntil;

        internal bool TryTrigger(double now)
        {
            if (now < readyAt) return false;
            buffUntil = now + Duration;
            readyAt = now + Cooldown;
            return true;
        }

        internal void Clear()
        {
            buffUntil = double.NegativeInfinity;
            readyAt = double.NegativeInfinity;
        }

        internal void Capture(SavedItemStateData state, double now)
        {
            state.escapeVeinBuffRemaining = Math.Max(0, buffUntil - now);
            state.escapeVeinCooldownRemaining = Math.Max(0, readyAt - now);
        }

        internal void Restore(SavedItemStateData state, double now)
        {
            double cooldown = Bound(state.escapeVeinCooldownRemaining, Cooldown);
            readyAt = now + cooldown;
            buffUntil = now + Bound(state.escapeVeinBuffRemaining, Math.Min(Duration, cooldown));
        }

        private static double Bound(double remaining, double maximum)
            => double.IsFinite(remaining) ? Math.Clamp(remaining, 0, maximum) : 0;
    }
}
