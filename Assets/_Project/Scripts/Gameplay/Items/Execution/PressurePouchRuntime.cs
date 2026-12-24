using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Necrocis
{
    internal sealed class PressurePouchRuntime
    {
        internal const float Radius = 3f;
        private const float EdgeClearance = .2f;
        private const double Cooldown = 3;
        private double readyAt = double.NegativeInfinity;

        internal void CompleteDash(PlayerController owner, double now)
        {
            if (owner == null || owner.IsDead || now < readyAt) return;
            readyAt = now + Cooldown;
            Vector3 origin = owner.MotorPosition;
            Vector3 forward = owner.GetLogicalFacingDirection();
            var activeScene = SceneManager.GetActiveScene();
            var ownerScene = owner.gameObject.scene;
            PressurePouchPulse.Play(origin);
            using var targets = EnemyHitLife.CaptureOwned(EnemyController.ActiveEnemyControllers);
            for (int i = 0; i < targets.Length; i++)
            {
                var life = targets[i];
                if (!life.IsActiveCandidate) continue;
                var enemy = life.Enemy;
                if (enemy.IsDead || enemy.IsElite || enemy.IsBossEncounter || enemy.Balance?.Current.Tier == MonsterTier.Boss
                    || (enemy.gameObject.scene != ownerScene && enemy.gameObject.scene != activeScene))
                    continue;
                Vector3 offset = enemy.MovementPosition - origin;
                offset.y = 0f;
                if (offset.sqrMagnitude > Radius * Radius + .00001f) continue;
                Vector3 direction = offset.sqrMagnitude > .000001f ? offset.normalized : forward;
                enemy.ApplyBoundedKnockback(origin, direction, Radius + EdgeClearance - offset.magnitude, owner.transform);
            }
        }

        internal void Clear() => readyAt = double.NegativeInfinity;

        internal void Capture(SavedItemStateData state, double now)
            => state.pressurePouchCooldownRemaining = Math.Max(0, readyAt - now);

        internal void Restore(SavedItemStateData state, double now)
        {
            double remaining = state.pressurePouchCooldownRemaining;
            readyAt = now + (double.IsFinite(remaining) ? Math.Clamp(remaining, 0, Cooldown) : 0);
        }
    }
}
