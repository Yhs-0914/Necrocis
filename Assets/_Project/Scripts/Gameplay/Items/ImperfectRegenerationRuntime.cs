using System;

namespace Necrocis
{
    internal sealed class ImperfectRegenerationRuntime
    {
        private const double Epsilon = 1e-9;
        private double healAt = double.PositiveInfinity;
        private double cooldownUntil;

        public void Clear()
        {
            healAt = double.PositiveInfinity;
            cooldownUntil = 0;
        }

        public void OnHit(double now, double delay)
        {
            if (double.IsPositiveInfinity(healAt) && now + Epsilon >= cooldownUntil)
                healAt = now + Math.Max(.1, delay);
        }

        public bool ConsumeDueHeal(double now, double cooldown)
        {
            if (now + Epsilon < healAt) return false;
            // Commit the cooldown before healing can invoke another hit or a save callback.
            cooldownUntil = healAt + Math.Max(0, cooldown);
            healAt = double.PositiveInfinity;
            return true;
        }

        public void Capture(SavedItemStateData state, double now)
        {
            state.imperfectRegenHealPending = double.IsFinite(healAt);
            state.imperfectRegenHealRemaining = state.imperfectRegenHealPending ? Math.Max(0, healAt - now) : 0;
            state.imperfectRegenCooldownRemaining = Math.Max(0, cooldownUntil - now);
        }

        public void Restore(SavedItemStateData state, double now, double delay, double cooldown)
        {
            Clear();
            if (state.imperfectRegenHealPending && double.IsFinite(state.imperfectRegenHealRemaining))
                healAt = now + Math.Clamp(state.imperfectRegenHealRemaining, 0, Math.Max(.1, delay));
            else if (double.IsFinite(state.imperfectRegenCooldownRemaining))
                cooldownUntil = now + Math.Clamp(state.imperfectRegenCooldownRemaining, 0, Math.Max(0, cooldown));
        }
    }
}
