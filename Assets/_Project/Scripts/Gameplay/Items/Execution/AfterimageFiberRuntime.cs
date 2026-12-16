using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Necrocis
{
    internal sealed class AfterimageFiberRuntime
    {
        internal const double Window = 1.3;
        internal const float AttackRatio = .50f;

        private double windowUntil = double.NegativeInfinity;
        private int sceneHandle;

        internal void StartDash(double now)
        {
            sceneHandle = SceneManager.GetActiveScene().handle;
            windowUntil = now + Window;
        }

        internal void AcceptHit(PlayerItemCombatEffects owner, PlayerController player, EnemyHitLife life,
            DamageResult hit, float attackPower, double now)
        {
            if (!hit.IsUnblockedHit || now > windowUntil
                || sceneHandle != SceneManager.GetActiveScene().handle || !float.IsFinite(attackPower) || attackPower <= 0f)
                return;

            Clear();
            if (!life.IsActiveCandidate || life.Enemy.IsDead) return;

            Vector3 position = life.Enemy.transform.position;
            Vector3 direction = position - player.transform.position;
            var source = owner.GetItemHealthEffectSource(PlayerItemIds.AfterimageFiberId, "echo");
            if (life.Enemy.TryTakeDamage(attackPower * AttackRatio, source).IsUnblockedHit)
                CombatVfx.PlayAfterimageFiber(position + Vector3.up * .55f, direction);
        }

        internal void Capture(SavedItemStateData state, double now)
        {
            state.afterimageFiberWindowRemaining = sceneHandle == SceneManager.GetActiveScene().handle
                ? Math.Max(0, windowUntil - now) : 0;
            state.afterimageFiberCooldownRemaining = 0;
        }

        internal void Restore(SavedItemStateData state, double now)
        {
            sceneHandle = SceneManager.GetActiveScene().handle;
            double remaining = state.afterimageFiberWindowRemaining;
            windowUntil = double.IsFinite(remaining) && remaining > 0
                ? now + Math.Min(remaining, Window) : double.NegativeInfinity;
        }

        internal void Clear() => windowUntil = double.NegativeInfinity;
    }
}
