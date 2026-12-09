using System;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Necrocis
{
    internal sealed class AfterimageFiberRuntime
    {
        internal const double Window = 1.3;
        internal const double Delay = .12;
        internal const double Cooldown = 3;
        internal const float AttackRatio = .60f;

        private double windowUntil = double.NegativeInfinity;
        private double readyAt;
        private double hitAt;
        private EnemyHitLife target;
        private float damage;
        private int sceneHandle;

        internal void CompleteDash(double now)
        {
            if (now < readyAt) return;
            sceneHandle = SceneManager.GetActiveScene().handle;
            windowUntil = now + Window;
        }

        internal void AcceptHit(EnemyHitLife life, DamageResult hit, float attackPower, double now)
        {
            if (!hit.IsUnblockedHit || now > windowUntil || now < readyAt
                || sceneHandle != SceneManager.GetActiveScene().handle || !float.IsFinite(attackPower) || attackPower <= 0f)
                return;

            windowUntil = double.NegativeInfinity;
            readyAt = now + Cooldown;
            hitAt = now + Delay;
            target = life;
            damage = attackPower * AttackRatio;
        }

        internal void Update(PlayerItemCombatEffects owner, PlayerController player, double now)
        {
            if (player.IsDead)
            {
                Clear();
                return;
            }
            if (sceneHandle != SceneManager.GetActiveScene().handle)
            {
                windowUntil = double.NegativeInfinity;
                ClearPendingHit();
                return;
            }
            if (damage <= 0f || now < hitAt) return;

            EnemyHitLife life = target;
            float pendingDamage = damage;
            ClearPendingHit();
            if (!life.IsActiveCandidate || life.Enemy.IsDead) return;

            Vector3 position = life.Enemy.transform.position;
            Vector3 direction = position - player.transform.position;
            var source = owner.GetItemHealthEffectSource(PlayerItemIds.AfterimageFiberId, "echo");
            if (life.Enemy.TryTakeDamage(pendingDamage, source).IsUnblockedHit)
                CombatVfx.PlayAfterimageFiber(position + Vector3.up * .55f, direction);
        }

        internal void Capture(SavedItemStateData state, double now)
        {
            state.afterimageFiberWindowRemaining = sceneHandle == SceneManager.GetActiveScene().handle
                ? Math.Max(0, windowUntil - now) : 0;
            state.afterimageFiberCooldownRemaining = Math.Max(0, readyAt - now);
        }

        internal void Restore(SavedItemStateData state, double now)
        {
            Clear();
            sceneHandle = SceneManager.GetActiveScene().handle;
            double cooldown = Bound(state.afterimageFiberCooldownRemaining, Cooldown);
            double window = Bound(state.afterimageFiberWindowRemaining, Window);
            readyAt = now + cooldown;
            if (cooldown == 0 && window > 0) windowUntil = now + window;
        }

        internal void Clear()
        {
            windowUntil = double.NegativeInfinity;
            readyAt = 0;
            ClearPendingHit();
        }

        private void ClearPendingHit()
        {
            target = default;
            damage = 0f;
        }

        private static double Bound(double remaining, double limit)
            => double.IsFinite(remaining) ? Math.Clamp(remaining, 0, limit) : 0;
    }
}
