using System;
using UnityEngine.SceneManagement;

namespace Necrocis
{
    internal sealed class TwinStepRuntime
    {
        private const double Window = 1.5;
        private const float RequiredDistance = 1.5f;
        private const float DashReduction = .25f;
        private const double Cooldown = 4;
        private double walkUntil = double.NegativeInfinity;
        private double readyAt = double.NegativeInfinity;
        private float walkedDistance;
        private int sceneHandle;

        internal void CompleteDash(double now)
        {
            if (now < readyAt) return;
            sceneHandle = SceneManager.GetActiveScene().handle;
            walkUntil = now + Window;
            walkedDistance = 0;
        }

        internal bool ObserveWalk(PlayerController owner, float distance, double now)
        {
            if (now > walkUntil) return false;
            if (SceneManager.GetActiveScene().handle != sceneHandle)
            {
                ClearWindow();
                return false;
            }
            walkedDistance += distance;
            if (walkedDistance < RequiredDistance - .00001f) return false;
            ClearWindow();
            if (!owner.TryShortenOrdinaryDashCooldown(DashReduction)) return false;
            readyAt = now + Cooldown;
            return true;
        }

        internal void ClearWindow()
        {
            walkUntil = double.NegativeInfinity;
            walkedDistance = 0;
        }

        internal void Clear()
        {
            ClearWindow();
            readyAt = double.NegativeInfinity;
        }

        internal void Capture(SavedItemStateData state, double now)
            => state.twinStepCooldownRemaining = Math.Max(0, readyAt - now);

        internal void Restore(SavedItemStateData state, double now)
        {
            ClearWindow();
            double remaining = state.twinStepCooldownRemaining;
            readyAt = now + (double.IsFinite(remaining) ? Math.Clamp(remaining, 0, Cooldown) : 0);
        }
    }
}
