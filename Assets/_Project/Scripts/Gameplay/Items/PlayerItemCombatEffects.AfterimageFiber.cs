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
                afterimageFiberOwner.OrdinaryDashStarted -= ArmAfterimageFiber;
                Timed.afterimageFiber.Clear();
            }
            afterimageFiberOwner = next;
            if (next != null) next.OrdinaryDashStarted += ArmAfterimageFiber;
        }

        private void ArmAfterimageFiber(Vector3 origin, double now) => Timed.afterimageFiber.StartDash(now);

        public void NotifyDirectBasicHit(EnemyController enemy, uint generation, DamageResult hit)
        {
            if (afterimageFiberOwner == null || afterimageFiberOwner.IsDead || playerStats == null) return;
            Timed.afterimageFiber.AcceptHit(this, afterimageFiberOwner, new EnemyHitLife(enemy, generation), hit,
                playerStats.AttackPower, Time.timeAsDouble);
        }
    }
}
