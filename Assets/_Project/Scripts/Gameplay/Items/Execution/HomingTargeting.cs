using System;
using System.Collections.Generic;
using UnityEngine;

namespace Necrocis
{
    // All aim queries run synchronously on the game thread, without damage callbacks.
    internal static class HomingTargeting
    {
        internal const float BeamConeCosine = .70710677f;
        private static RaycastHit[] surfaces = new RaycastHit[12];

        internal static EnemyController Nearest(Vector3 origin, Vector3 forward, float range, float minimumCosine,
            Transform owner, Transform projectile = null, HashSet<long> alreadyHit = null)
        {
            forward.y = 0;
            forward.Normalize();
            EnemyController best = null;
            float bestDistance = range * range;
            float bestCosine = -2f;
            long bestLife = long.MaxValue;
            var enemies = EnemyController.ActiveEnemyControllers;
            for (int i = 0; i < enemies.Count; i++)
            {
                var enemy = enemies[i];
                if (!ItemEnemyQueries.IsTargetable(enemy) || enemy.IsRetiringLifetime) continue;
                long life = EnemyHitLife.Identity(enemy);
                if (alreadyHit != null && alreadyHit.Contains(life)) continue;
                Vector3 delta = enemy.transform.position - origin;
                delta.y = 0;
                float squared = delta.sqrMagnitude;
                if (squared <= 0.0000001f || squared > bestDistance) continue;
                float distance = Mathf.Sqrt(squared);
                Vector3 heading = delta / distance;
                float cosine = Mathf.Clamp(Vector3.Dot(forward, heading), -1f, 1f);
                if (cosine < minimumCosine) continue;
                if (squared == bestDistance && (cosine < bestCosine || cosine == bestCosine && life >= bestLife)) continue;
                if (IsAimBlocked(origin, heading, distance, owner, projectile)) continue;
                best = enemy;
                bestDistance = squared;
                bestCosine = cosine;
                bestLife = life;
            }
            return best;
        }

        internal static bool IsAimBlocked(Vector3 origin, Vector3 heading, float distance, Transform owner, Transform projectile = null)
            => Projectile.GridBlocksAim(origin, heading, distance) || WallBetween(origin, heading, distance, owner, projectile);

        private static bool WallBetween(Vector3 start, Vector3 heading, float distance, Transform owner, Transform projectile)
        {
            // PhysX omits the entry face when a ray begins inside a solid (including immediately after a bounce).
            return CrossesWallFace(start, heading, distance, owner, projectile)
                || CrossesWallFace(start + heading * distance, -heading, distance, owner, projectile);
        }

        private static bool CrossesWallFace(Vector3 start, Vector3 heading, float distance, Transform owner, Transform projectile)
        {
            int count;
            while ((count = Physics.RaycastNonAlloc(start, heading, surfaces, distance, ~0, QueryTriggerInteraction.Ignore)) == surfaces.Length)
                Array.Resize(ref surfaces, checked(count * 2));
            for (int i = 0; i < count; i++)
            {
                var hit = surfaces[i];
                if (!Projectile.IsObstacleCollider(hit.collider, projectile, owner) || hit.collider.TryGetComponent(out ResidueRubble _)) continue;
                if (hit.collider.GetComponentInParent<Projectile>() != null) continue;
                // Horizontal floor faces do not occlude planar aim.
                if (hit.normal.x * hit.normal.x + hit.normal.z * hit.normal.z > .0001f) return true;
            }
            return false;
        }
    }
}
