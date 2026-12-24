using UnityEngine;

namespace Necrocis
{
    public partial class PlayerController
    {
        private Collider[] returnBlockers;

        // A return follows a straight corridor. Ordinary walking may slide along
        // a wall or accept just part of a step, neither of which is safe here.
        internal bool CanRetraceTo(Vector3 target)
        {
            if (IsDead || IsBossDisplaced || isDashing || !isActiveAndEnabled) return false;
            Vector3 origin = MotorPosition;
            target.y = origin.y;
            Vector3 delta = target - origin;
            float length = delta.magnitude;
            if (length <= .00001f) return false;
            var terrain = proceduralTerrainMotor != null && proceduralTerrainMotor.HasActiveMap ? proceduralTerrainMotor : null;
            var surface = terrain == null ? PlayerWorldBindings.ResolveSurface() : null;
            int steps = Mathf.CeilToInt(length / .1f);
            Vector3 last = origin;
            for (int i = 1; i <= steps; i++)
            {
                Vector3 next = Vector3.Lerp(origin, target, i / (float)steps);
                if (!CanTakeHeightStep(last, next, terrain, surface)) return false;
                last = next;
            }

            // Include both endpoints. Solid props can obstruct an otherwise open tile.
            if (HitCollider == null) return false;
            var bounds = HitCollider.bounds;
            float radius = Mathf.Max(.01f, Mathf.Max(bounds.extents.x, bounds.extents.z) - .01f);
            Vector3 half = new Vector3(radius, Mathf.Max(.01f, bounds.extents.y - .035f), radius + length * .5f);
            var center = bounds.center + delta * .5f;
            returnBlockers ??= new Collider[16];
            int count;
            while ((count = Physics.OverlapBoxNonAlloc(center, half, returnBlockers, Quaternion.LookRotation(delta),
                    ~0, QueryTriggerInteraction.Ignore)) == returnBlockers.Length)
                System.Array.Resize(ref returnBlockers, returnBlockers.Length * 2);
            for (int i = 0; i < count; i++)
            {
                var other = returnBlockers[i];
                if (Projectile.IsObstacleCollider(other, null, transform)
                    && !Physics.GetIgnoreLayerCollision(HitCollider.gameObject.layer, other.gameObject.layer)
                    && !Physics.GetIgnoreCollision(HitCollider, other)) return false;
            }
            return true;
        }

        internal bool TryRetraceStep(Vector3 next)
        {
            if (!CanRetraceTo(next)) return false;
            next.y = MotorPosition.y;
            forcedStepTime = Time.fixedTimeAsDouble;
            WalkingContinuityVersion++;
            StopMotion();
            ApplyMove(next - MotorPosition);
            return true;
        }
    }
}
