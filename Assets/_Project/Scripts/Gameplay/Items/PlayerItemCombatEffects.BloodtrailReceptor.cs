using UnityEngine;

namespace Necrocis
{
    public partial class PlayerItemCombatEffects
    {
        private PlayerController bloodtrailWalkingOwner;
        private Vector3 bloodtrailHeading;
        private bool bloodtrailPresented;

        void IItemCombatHost.TrackBloodtrailWalking(bool owned) => TrackBloodtrailWalking(owned);

        private void TrackBloodtrailWalking(bool owned)
        {
            var next = owned && isActiveAndEnabled ? playerController : null;
            if (ReferenceEquals(next, bloodtrailWalkingOwner)) return;
            if (bloodtrailWalkingOwner != null)
            {
                bloodtrailWalkingOwner.BeforeWalkingStep -= SampleBloodtrailHeading;
                bloodtrailWalkingOwner.BeforeWalkingCandidate -= UpdateBloodtrailCandidate;
                bloodtrailWalkingOwner.OrdinaryDashStarted -= ClearBloodtrailForDash;
                SettleBloodtrailWalking(false);
            }
            bloodtrailWalkingOwner = next;
            if (next != null)
            {
                next.BeforeWalkingStep += SampleBloodtrailHeading;
                next.BeforeWalkingCandidate += UpdateBloodtrailCandidate;
                next.OrdinaryDashStarted += ClearBloodtrailForDash;
            }
            TrackWalkingSteps();
        }

        private void SampleBloodtrailHeading(double _) => bloodtrailHeading = BloodtrailReceptor.FindHeading(playerController.MotorPosition);

        private bool UpdateBloodtrailCandidate(Vector3 direction)
        {
            bool active = BloodtrailReceptor.IsHeadingToward(direction, bloodtrailHeading);
            Timed.SetBloodtrailSpeed(active);
            return active;
        }

        private void ClearBloodtrailForDash(Vector3 _, double now) => SettleBloodtrailWalking(false);

        private void SettleBloodtrailWalking(bool walked)
        {
            if (timed == null) return;
            if (!walked || !BloodtrailReceptor.IsHeadingToward(playerController.AcceptedWalkDirection, bloodtrailHeading))
                timed.SetBloodtrailSpeed(false);
            bool active = timed.HasBloodtrailSpeed;
            if (active && !bloodtrailPresented)
                CombatVfx.PlayBloodtrailReceptor(playerController.MotorPosition, playerController.AcceptedWalkDirection);
            bloodtrailPresented = active;
        }
    }
}
