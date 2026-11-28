using System;

namespace Necrocis
{
    internal sealed class RampageBloodflowRuntime
    {
        // A serialized 20 ms Unity step may be a few nanoseconds short.
        private const double BoundaryTolerance = .00001;
        private int stacks;
        private double walking, resting;
        internal int Stacks => stacks;

        internal void Advance(bool walked, double seconds, float walkInterval, float restInterval, int capacity)
        {
            if (seconds <= 0 || capacity <= 0) return;
            if (walked)
            {
                resting = 0;
                if (stacks >= capacity) return;
                double period = Math.Max(.1d, walkInterval);
                walking += seconds;
                int gained = (int)Math.Min(capacity - stacks, Math.Floor((walking + BoundaryTolerance) / period));
                stacks += gained;
                walking = stacks == capacity ? 0 : Math.Max(0, walking - gained * period);
            }
            else if (stacks > 0)
            {
                double period = Math.Max(.1d, restInterval);
                resting += seconds;
                int lost = (int)Math.Min(stacks, Math.Floor((resting + BoundaryTolerance) / period));
                stacks -= lost;
                resting = stacks == 0 ? 0 : Math.Max(0, resting - lost * period);
            }
        }

        internal void Clear() { stacks = 0; walking = 0; resting = 0; }

        internal void Capture(SavedItemStateData state)
        {
            state.rampageStacks = stacks;
            state.rampageWalkSeconds = (float)walking;
            state.rampageRestSeconds = (float)resting;
        }

        internal void Restore(SavedItemStateData state, float walkInterval, float restInterval, int capacity)
        {
            stacks = Math.Clamp(state.rampageStacks, 0, Math.Max(0, capacity));
            walking = stacks < capacity ? Partial(state.rampageWalkSeconds, walkInterval) : 0;
            resting = stacks > 0 ? Partial(state.rampageRestSeconds, restInterval) : 0;
        }

        private static double Partial(float seconds, float period)
            => float.IsFinite(seconds) && seconds >= 0 && seconds < period ? seconds : 0;
    }
}
