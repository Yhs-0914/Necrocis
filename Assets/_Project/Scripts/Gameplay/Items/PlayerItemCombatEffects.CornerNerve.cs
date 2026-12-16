using UnityEngine;

namespace Necrocis
{
    public partial class PlayerItemCombatEffects
    {
        void IItemCombatHost.TrackCornerNerveWalking(bool owned) => TrackCornerNerveWalking(owned);

        private void TrackCornerNerveWalking(bool owned)
        {
            var next = owned && isActiveAndEnabled ? playerController : null;
            if (ReferenceEquals(next, cornerNerveWalkingOwner)) return;
            if (cornerNerveWalkingOwner != null)
            {
                cornerNerveWalkingOwner.BeforeWalkingStep -= UpdateCornerNerveSpeed;
                cornerNerveWalkingOwner.OrdinaryDashStarted -= ClearCornerNerveForDash;
                SettleCornerNerveWalking(false);
            }
            cornerNerveWalkingOwner = next;
            if (next != null)
            {
                cornerNerveWall ??= new CornerNerveWall();
                next.BeforeWalkingStep += UpdateCornerNerveSpeed;
                next.OrdinaryDashStarted += ClearCornerNerveForDash;
            }
            TrackWalkingSteps();
        }

        private void UpdateCornerNerveSpeed(double now)
            => Timed.SetCornerNerveSpeed(cornerNerveWall.IsNear(cornerNerveWalkingOwner));

        private void ClearCornerNerveForDash(Vector3 _, double now) => SettleCornerNerveWalking(false);

        private void SettleCornerNerveWalking(bool walked)
        {
            if (timed == null) return;
            if (!walked) timed.SetCornerNerveSpeed(false);
            bool active = timed.HasCornerNerveSpeed && walked;
            if (active && !cornerNervePresented)
                CombatVfx.PlayCornerNerve(playerController.MotorPosition, playerController.AcceptedWalkDirection);
            cornerNervePresented = active;
        }
    }
}
