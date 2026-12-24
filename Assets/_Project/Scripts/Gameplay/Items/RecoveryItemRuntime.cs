using System;

namespace Necrocis
{
    // The saved balance is combat seconds remaining. Wall-clock time and time spent in menus never accrue.
    internal sealed class RecoveryItemRuntime
    {
        private double lastSample;
        public RecoveryItemCatalog.Definition Stage { get; private set; }
        public double Remaining { get; private set; }

        public bool Owns(string id) => Stage != null && string.Equals(Stage.Id, id, StringComparison.OrdinalIgnoreCase);
        public void ResumeAt(double now) => lastSample = now;

        public void SetStage(RecoveryItemCatalog.Definition next, double now, SavedItemStateData saved)
        {
            if (Stage == next && saved == null) return;
            if (next == null) Remaining = 0;
            else if (saved != null)
            {
                float wait = saved.recoveryFactorCooldownRemaining;
                Remaining = float.IsFinite(wait) ? Math.Clamp(wait, 0, next.IntervalSeconds) : next.IntervalSeconds;
            }
            else Remaining = Stage == null ? next.IntervalSeconds : Math.Min(Remaining, next.IntervalSeconds);
            // A physics callback can report a slightly earlier timestamp than the last Update.
            lastSample = Stage == null || saved != null ? now : Math.Max(lastSample, now);
            Stage = next;
        }

        public int Advance(double now, bool inCombat)
        {
            if (now < lastSample) return 0;
            double elapsed = now - lastSample;
            lastSample = now;
            if (Stage == null || !inCombat) return 0;
            Remaining -= elapsed;
            if (Remaining > 1e-9) return 0;
            int cycles = 1 + (int)Math.Floor((1e-9 - Remaining) / Stage.IntervalSeconds);
            Remaining += cycles * Stage.IntervalSeconds;
            return cycles;
        }
    }
}
