using UnityEngine;

namespace Necrocis
{
    public partial class Projectile
    {
        private CombatLinkItems.BasicAttack linkedAttack;
        private Vector3 linkedLaunchPosition;
        private Vector3 linkedVisualDirection;
        private float spiralPhase, spiralOffset, wallSlideRemaining;
        private float spiralLateralSign;
        private bool wallHookUsed;
        private bool HasLinkedGeometry => linkedAttack != null && linkedAttack.Live && (linkedAttack.Has(0) || linkedAttack.Has(4));

        internal void BindCombatLinks(CombatLinkItems.BasicAttack attack)
        {
            linkedAttack = attack;
            linkedLaunchPosition = transform.position;
            linkedVisualDirection = moveDirection;
            spiralPhase = spiralOffset = wallSlideRemaining = 0f;
            spiralLateralSign = 1f;
            wallHookUsed = false;
        }

        private void AdvanceLinkedGeometry(float budget, uint generation)
        {
            // Every pass consumes forward range, a bounce, or the one final hook. Do not
            // discard a long frame's remaining range after an arbitrary substep count.
            while (budget > .000001f && IsCurrentFlight(generation))
            {
                float step = Mathf.Min(.08f, budget);
                if (wallSlideRemaining > 0f) step = Mathf.Min(step, wallSlideRemaining);
                Vector3 axis = moveDirection;
                float offset = 0f;
                float phaseDelta = 0f;
                bool spiraling = wallSlideRemaining <= 0f && linkedAttack.Has(0);
                if (spiraling)
                {
                    phaseDelta = step / Mathf.Max(.01f, currentSpeed) * (Mathf.PI * 2f / .45f);
                    float nextOffset = Mathf.Sin(spiralPhase + phaseDelta) * .45f;
                    offset = nextOffset - spiralOffset;
                }
                Vector3 displacement = axis * step + Vector3.Cross(Vector3.up, axis) * (offset * spiralLateralSign);
                float length = displacement.magnitude;
                Vector3 heading = length > .000001f ? displacement / length : axis;
                linkedVisualDirection = heading;
                var wall = FindWall(transform.position, heading, length);
                float traveled = wall.Found ? wall.Distance : length;
                float before = traveledDistance;
                if (!TraverseSegment(transform.position, heading, traveled, wall.Found, generation)) return;
                float consumed = length > .000001f ? step * Mathf.Clamp01(traveled / length) : step;
                if (spiraling)
                {
                    float fraction = consumed / step;
                    spiralPhase += phaseDelta * fraction;
                    spiralOffset += offset * fraction;
                }
                // Lateral oscillation does not consume the authored forward range.
                traveledDistance = before + consumed;
                budget -= consumed;
                if (wallSlideRemaining > 0f)
                {
                    wallSlideRemaining -= consumed;
                    if (wallSlideRemaining <= .00001f) { EndFlight(generation); return; }
                }
                if (!wall.Found)
                {
                    budget -= Mathf.Max(0f, step - consumed);
                    continue;
                }
                wall.FlightPosition = transform.position;
                previousWall = wall;
                if (remainingBounces > 0)
                {
                    remainingBounces--;
                    moveDirection = wall.Corner ? -axis : Vector3.Reflect(axis, wall.Normal).normalized;
                    // A single-wall reflection reverses the lateral basis as well as
                    // the forward axis, including when only the sine arc hits a side wall.
                    if (!wall.Corner) spiralLateralSign = -spiralLateralSign;
                }
                else if (linkedAttack.Has(4) && !wallHookUsed)
                {
                    wallHookUsed = true;
                    Vector3 tangent = Vector3.ProjectOnPlane(axis, wall.Normal);
                    if (tangent.sqrMagnitude < .0001f) tangent = Vector3.Cross(Vector3.up, wall.Normal);
                    moveDirection = tangent.normalized;
                    wallSlideRemaining = 1.4f;
                    pulseRangeBudget = traveledDistance + 1.4f;
                    deactivateTime = Time.time + 1.4f / Mathf.Max(.01f, currentSpeed);
                    damage *= .4f;
                    maxHitCount = currentHitCount + 1;
                    // A wall hook is a final short slide, not a new boomerang leg.
                    returning = false;
                    remainingBounces = 0;
                }
                else { EndFlight(generation); return; }
                transform.position += wall.Normal * .015f;
                budget = Mathf.Max(0f, budget - .00001f);
            }
            if (!IsCurrentFlight(generation)) return;
            if (flightSprite == null) TryGetComponent(out flightSprite);
            if (flightSprite != null) flightSprite.SetDirection(linkedVisualDirection);
            if (traveledDistance >= pulseRangeBudget - .00001f) EndFlight(generation);
        }
    }
}
