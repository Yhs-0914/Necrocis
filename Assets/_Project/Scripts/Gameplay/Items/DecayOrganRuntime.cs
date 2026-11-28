using System;

namespace Necrocis
{
    internal sealed class DecayOrganRuntime
    {
        private const double Tolerance = 1e-9;
        private double lastSample, combatUntil, elapsed, period;
        // A late beam can query a previous pulse without rewinding the clock.
        private double[] earnedAt = Array.Empty<double>();
        private int earned;
        public bool Owned { get; private set; }

        public void Start(double now, double deadline, double interval, int maximum, SavedItemStateData saved)
        {
            Owned = true;
            period = Math.Max(.1, interval);
            maximum = Math.Max(0, maximum);
            if (earnedAt.Length != maximum) earnedAt = new double[maximum];
            double stored = saved?.decayOrganElapsedSeconds ?? 0;
            elapsed = double.IsFinite(stored) ? Math.Clamp(stored, 0, period * maximum) : 0;
            earned = Math.Min(maximum, (int)Math.Floor((elapsed + Tolerance) / period));
            for (int i = 0; i < earned; i++) earnedAt[i] = now;
            lastSample = now;
            combatUntil = deadline;
        }

        public void Clear()
        {
            Owned = false;
            elapsed = 0;
            earned = 0;
            combatUntil = double.NegativeInfinity;
        }

        private double ElapsedAt(double now)
            => Math.Min(period * earnedAt.Length, elapsed + Math.Max(0, Math.Min(now, combatUntil) - lastSample));

        public void Observe(double now, double deadline)
        {
            if (!Owned) return;
            if (now < lastSample)
            {
                // Physics can report an earlier time than the last Update; retain the new
                // combat state for future samples without crediting that interval twice.
                combatUntil = deadline;
                return;
            }
            double total = ElapsedAt(now);
            while (earned < earnedAt.Length && (earned + 1) * period <= total + Tolerance)
            {
                earnedAt[earned] = lastSample + ((earned + 1) * period - elapsed);
                earned++;
            }
            elapsed = total;
            lastSample = now;
            combatUntil = deadline;
        }

        public int StacksAt(double time)
        {
            if (!Owned) return 0;
            if (time >= lastSample)
                return Math.Min(earnedAt.Length, (int)Math.Floor((ElapsedAt(time) + Tolerance) / period));
            int count = earned;
            while (count > 0 && earnedAt[count - 1] > time + Tolerance) count--;
            return count;
        }

        public void Capture(SavedItemStateData target, double now) => target.decayOrganElapsedSeconds = ElapsedAt(now);
    }
}
