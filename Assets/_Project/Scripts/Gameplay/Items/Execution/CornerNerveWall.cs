using UnityEngine;

namespace Necrocis
{
    internal sealed class CornerNerveWall
    {
        internal const float MoveSpeedBonus = .35f;
        private const float Range = .6f;
        private const float ProbeHalfHeight = .12f;
        private Collider[] nearby = new Collider[12];

        internal bool IsNear(PlayerController player)
        {
            Vector3 position = player.MotorPosition;
            var motor = player.TerrainMotor;
            var bounds = player.HitCollider != null ? player.HitCollider.bounds
                : new Bounds(position, new Vector3(.8f, 1.1f, .8f));
            var half = motor != null && motor.HasActiveMap ? motor.TerrainHalfExtents
                : new Vector2(bounds.extents.x, bounds.extents.z);
            if (motor != null && motor.IsNearSolidWall(position, half, Range)) return true;

            Vector3 probe = new Vector3(position.x, bounds.min.y + .35f, position.z);
            int count = CompletePhysicsQueries.FillBox(probe,
                new Vector3(half.x + Range + .001f, ProbeHalfHeight, half.y + Range + .001f), Quaternion.identity,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore, ref nearby);
            for (int i = 0; i < count; i++)
            {
                Collider wall = nearby[i];
                if (wall.attachedRigidbody != null || wall.bounds.size.y < .35f
                    || !Projectile.IsObstacleCollider(wall, null, player.transform)
                    || wall.GetComponentInParent<ResidueRubble>() != null)
                    continue;
                Vector3 center = wall.bounds.center;
                Vector3 edge = new Vector3(Mathf.Clamp(center.x, probe.x - half.x, probe.x + half.x),
                    probe.y, Mathf.Clamp(center.z, probe.z - half.y, probe.z + half.y));
                if (wall is MeshCollider mesh && !mesh.convex)
                {
                    Vector3 direction = center - edge;
                    direction.y = 0f;
                    if (wall.Raycast(new Ray(edge, direction.normalized), out _, Range)) return true;
                    continue;
                }
                if (wall is not (BoxCollider or SphereCollider or CapsuleCollider or MeshCollider)) continue;
                Vector3 delta = wall.ClosestPoint(edge) - edge;
                if (Mathf.Abs(delta.y) <= ProbeHalfHeight && delta.x * delta.x + delta.z * delta.z <= Range * Range + .00001f)
                    return true;
            }
            return false;
        }
    }
}
