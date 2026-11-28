using System;

namespace Necrocis
{
    internal sealed class OrganTentacleClock
    {
        private const double Tolerance = .000001;
        private bool owned;
        private double nextStrike;
        private double period;
        internal uint Version { get; private set; }

        internal void SetOwned(bool equipped, double now, float interval, SavedItemStateData restored)
        {
            if (owned == equipped && restored == null) return;
            unchecked { Version++; }
            owned = equipped;
            period = (double)(decimal)Math.Max(.15f, interval);
            double remaining = period;
            if (restored != null && restored.hasOrganTentacleTimer && float.IsFinite(restored.organTentacleSecondsRemaining))
                remaining = Math.Clamp(restored.organTentacleSecondsRemaining, 0d, period);
            nextStrike = now + remaining;
        }

        internal bool TakeDueStrike(double now)
        {
            if (!owned || now + Tolerance < nextStrike) return false;
            // Consume overdue periods before damage callbacks and keep the original cadence.
            double periods = Math.Floor((now + Tolerance - nextStrike) / period) + 1;
            nextStrike += periods * period;
            return true;
        }

        internal void Capture(SavedItemStateData state, double now)
        {
            state.hasOrganTentacleTimer = owned;
            state.organTentacleSecondsRemaining = owned ? (float)Math.Clamp(nextStrike - now, 0d, period) : 0f;
        }
    }
}
