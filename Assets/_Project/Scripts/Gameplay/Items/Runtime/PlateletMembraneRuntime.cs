using System;
using UnityEngine;

namespace Necrocis
{
    public interface IShieldStage
    {
        string Id { get; }
        int Capacity { get; }
        int RechargeSeconds { get; }
    }

    public sealed class PlateletMembraneRuntime
    {
        // Absolute timestamps and elapsed durations can round to adjacent doubles on the same game frame.
        private const double ClockTolerance = 1e-9;
        private double remaining;
        private double readyAt;
        public IShieldStage Stage { get; private set; }
        public float Shield => (float)remaining;

        public bool Owns(string id) => Stage != null && string.Equals(Stage.Id, id, StringComparison.OrdinalIgnoreCase);

        public bool SetStage(IShieldStage next, double now, SavedItemStateData restoring)
        {
            // Apply the incoming save row once, before acquisition observers can query or spend it.
            if (restoring != null && next != null && string.Equals(restoring.itemId, next.Id, StringComparison.OrdinalIgnoreCase))
            {
                Stage = next;
                Restore(restoring, now);
                return true;
            }
            if (Stage == next) return false;
            var previous = Stage;
            RechargeIfDue(now); // A charge earned at this instant still belongs to the outgoing stage.
            Stage = next;
            if (next == null)
            {
                remaining = 0;
                readyAt = 0;
            }
            else if (previous == null)
            {
                remaining = next.Capacity;
                readyAt = 0;
            }
            else if (remaining == 0)
            {
                readyAt = Math.Min(readyAt, now + next.RechargeSeconds);
            }
            return true;
        }

        public void RechargeIfDue(double now)
        {
            if (Stage == null || remaining > 0 || readyAt - now > ClockTolerance) return;
            remaining = Stage.Capacity;
            readyAt = 0;
        }

        public float Absorb(float damage, double now)
        {
            RechargeIfDue(now);
            if (remaining <= 0 || damage <= 0) return damage;
            double balance = remaining - damage;
            // Normalize rounding at depletion (e.g. ten 0.1 hits), retaining HP-scale fractions.
            if (Math.Abs(balance) <= 1e-7 * Stage.Capacity) balance = 0;
            remaining = Math.Max(0, balance);
            if (remaining == 0) readyAt = now + Stage.RechargeSeconds;
            return (float)Math.Max(0, -balance);
        }

        public void Capture(SavedItemStateData state, double now)
        {
            RechargeIfDue(now);
            state.plateletMembraneShield = Shield;
            state.plateletMembraneCooldownRemaining = remaining > 0 ? 0f : (float)Math.Max(0, readyAt - now);
        }

        public void Restore(SavedItemStateData state, double now)
        {
            remaining = float.IsFinite(state.plateletMembraneShield) ? Mathf.Clamp(state.plateletMembraneShield, 0, Stage.Capacity) : 0;
            float wait = float.IsFinite(state.plateletMembraneCooldownRemaining)
                ? Mathf.Clamp(state.plateletMembraneCooldownRemaining, 0, Stage.RechargeSeconds) : 0;
            readyAt = remaining > 0 ? 0 : now + wait;
            RechargeIfDue(now);
        }
    }
}
