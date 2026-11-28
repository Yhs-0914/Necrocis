using System;

namespace Necrocis
{
    internal sealed class RuptureMuscleRuntime
    {
        private const double Tolerance = 1e-9;
        private int attacks, capacity;
        private double lastAttack, nextDecay, period;
        public bool Owned { get; private set; }
        public uint Generation { get; private set; }

        public void SetOwned(bool owned, double now, int maxStacks, double decayPeriod, SavedItemStateData saved)
        {
            if (Owned == owned && saved == null) return;
            unchecked { Generation++; }
            Owned = owned;
            capacity = 2 * Math.Clamp(maxStacks, 1, int.MaxValue / 2);
            period = Math.Max(.25, decayPeriod);
            attacks = owned ? Math.Clamp(saved?.ruptureMuscleAttacks ?? 0, 0, capacity) : 0;
            double remaining = saved?.ruptureMuscleDecayRemaining ?? 0;
            lastAttack = now;
            nextDecay = now + (double.IsFinite(remaining) ? Math.Clamp(remaining, 0d, period) : 0d);
        }

        // Project from the last counted attack. An Update or HUD read at a later time must
        // not erase the state needed by a beam still delivering its scheduled pulses.
        private int LostStacks(double time)
        {
            if (attacks == 0 || time + Tolerance < nextDecay) return 0;
            double due = 1 + Math.Floor((time + Tolerance - nextDecay) / period);
            return (int)Math.Min((attacks + 1) / 2, due);
        }

        internal int AttacksAt(double time) => Math.Max(0, attacks - 2 * LostStacks(time));
        internal int StacksAt(double time) => AttacksAt(time) / 2;

        public void Record(double time, uint generation)
        {
            if (!Owned || generation != Generation || time + Tolerance < lastAttack) return;
            attacks = Math.Min(capacity, AttacksAt(time) + 1);
            lastAttack = time;
            nextDecay = time + period;
        }

        public void Capture(SavedItemStateData saved, double now)
        {
            int losses = LostStacks(now);
            saved.ruptureMuscleAttacks = Math.Max(0, attacks - 2 * losses);
            saved.ruptureMuscleDecayRemaining = saved.ruptureMuscleAttacks == 0 ? 0 :
                Math.Clamp(nextDecay + losses * period - now, 0, period);
        }
    }
}
