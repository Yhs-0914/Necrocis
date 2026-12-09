using UnityEngine;

namespace Necrocis
{
    public partial class PlayerItemCombatEffects
    {
        private PlayerController twinStepOwner;

        void IItemCombatHost.TrackTwinStep(bool owned) => TrackTwinStep(owned);

        private void TrackTwinStep(bool owned)
        {
            var next = owned && isActiveAndEnabled ? playerController : null;
            if (ReferenceEquals(next, twinStepOwner)) return;
            if (twinStepOwner != null)
            {
                twinStepOwner.OrdinaryDashStarted -= ClearTwinStepWindow;
                twinStepOwner.OrdinaryDashCompleted -= Timed.twinStep.CompleteDash;
                Timed.twinStep.ClearWindow();
            }
            twinStepOwner = next;
            if (next != null)
            {
                next.OrdinaryDashStarted += ClearTwinStepWindow;
                next.OrdinaryDashCompleted += Timed.twinStep.CompleteDash;
            }
            TrackWalkingSteps();
        }

        private void ClearTwinStepWindow(Vector3 _, double now) => Timed.twinStep.ClearWindow();

        private void ObserveTwinStep(double now)
        {
            Vector3 step = twinStepOwner.AcceptedWalkDisplacement;
            if (Timed.twinStep.ObserveWalk(twinStepOwner, step.magnitude, now))
                CombatVfx.PlayTwinStep(twinStepOwner.MotorPosition, step.normalized);
        }
    }
}
