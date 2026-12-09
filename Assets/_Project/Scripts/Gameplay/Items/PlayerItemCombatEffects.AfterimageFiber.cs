using UnityEngine;

namespace Necrocis
{
    public partial class PlayerItemCombatEffects
    {
        private PlayerController afterimageFiberOwner;

        void IItemCombatHost.TrackAfterimageFiber(bool owned) => TrackAfterimageFiber(owned);

        private void TrackAfterimageFiber(bool owned)
        {
            var next = owned && isActiveAndEnabled ? playerController : null;
            if (ReferenceEquals(next, afterimageFiberOwner)) return;
            if (afterimageFiberOwner != null)
            {
                afterimageFiberOwner.OrdinaryDashCompleted -= Timed.afterimageFiber.CompleteDash;
                Timed.afterimageFiber.Clear();
            }
            afterimageFiberOwner = next;
            if (next != null) next.OrdinaryDashCompleted += Timed.afterimageFiber.CompleteDash;
        }

        public void NotifyDirectBasicHit(EnemyController enemy, uint generation, DamageResult hit)
        {
            if (afterimageFiberOwner == null || afterimageFiberOwner.IsDead || playerStats == null) return;
            Timed.afterimageFiber.AcceptHit(new EnemyHitLife(enemy, generation), hit,
                playerStats.AttackPower, Time.timeAsDouble);
        }

        private void UpdateAfterimageFiber()
        {
            if (afterimageFiberOwner != null)
                Timed.afterimageFiber.Update(this, afterimageFiberOwner, Time.timeAsDouble);
        }
    }
}
