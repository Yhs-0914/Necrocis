using System;

namespace Necrocis
{
    internal sealed class OverheatItemRuntime
    {
        private int stacks;
        private double expiresAt;
        // A stored Unity float such as 1.4f must include its stated boundary.
        private const double TimeTolerance = .000001;

        internal int StacksAt(double now)
        {
            if (stacks > 0 && now > expiresAt + TimeTolerance) Clear();
            return stacks;
        }

        internal bool Add(double now, float window, int threshold)
        {
            stacks = StacksAt(now) + 1;
            if (stacks >= Math.Max(1, threshold))
            {
                Clear(); // Consume the burst before synchronous damage or save callbacks.
                return true;
            }
            expiresAt = now + Math.Max(.1f, window);
            return false;
        }

        internal void Clear()
        {
            stacks = 0;
            expiresAt = 0;
        }

        internal void Capture(SavedItemStateData state, double now)
        {
            state.overheatStacks = StacksAt(now);
            state.overheatSecondsRemaining = stacks > 0 ? (float)Math.Max(0, expiresAt - now) : 0;
        }

        internal void Restore(SavedItemStateData state, double now, float window, int threshold)
        {
            Clear();
            if (state == null || state.overheatStacks <= 0 || !float.IsFinite(state.overheatSecondsRemaining)
                || state.overheatSecondsRemaining < 0) return;
            stacks = Math.Min(state.overheatStacks, Math.Max(0, threshold - 1));
            expiresAt = now + Math.Min(state.overheatSecondsRemaining, Math.Max(.1f, window));
        }
    }
}
