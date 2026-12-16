using UnityEngine;

namespace Necrocis
{
    internal sealed class CornerNerveWall
    {
        internal const float MoveSpeedBonus = 2f;
        private const float Range = 2f;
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
                if (!Projectile.IsObstacleCollider(wall, null, player.transform)
                    || wall.GetComponentInParent<PlayerController>() != null
                    || wall.GetComponentInParent<Projectile>() != null)
                    continue;
                Vector3 center = wall.bounds.center;
                Vector3 edge = new Vector3(Mathf.Clamp(center.x, probe.x - half.x, probe.x + half.x),
                    probe.y, Mathf.Clamp(center.z, probe.z - half.y, probe.z + half.y));
                if (wall is TerrainCollider || wall is MeshCollider { convex: false })
                {
                    if (HasNearbySurface(wall, probe, edge, half)) return true;
                    continue;
                }
                if (wall is not (BoxCollider or SphereCollider or CapsuleCollider or MeshCollider)) continue;
                Vector3 delta = wall.ClosestPoint(edge) - edge;
                if (Mathf.Abs(delta.y) <= ProbeHalfHeight && delta.x * delta.x + delta.z * delta.z <= Range * Range + .00001f)
                    return true;
            }
            return false;
        }

        private static bool HasNearbySurface(Collider wall, Vector3 probe, Vector3 edge, Vector2 half)
        {
            Vector3 towardCenter = wall.bounds.center - edge;
            towardCenter.y = 0f;
            if (wall.Raycast(new Ray(edge, towardCenter.normalized), out _, Range)) return true;

            // A large mesh can have a nearby face even when its bounds center lies on the player's side.
            const int directions = 16;
            for (int i = 0; i < directions; i++)
            {
                float angle = i * (2f * Mathf.PI / directions);
                var direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                float fromX = half.x / Mathf.Max(.0001f, Mathf.Abs(direction.x));
                float fromZ = half.y / Mathf.Max(.0001f, Mathf.Abs(direction.z));
                Vector3 start = probe + direction * Mathf.Min(fromX, fromZ);
                if (wall.Raycast(new Ray(start, direction), out _, Range)) return true;
            }
            return false;
        }
    }
}
