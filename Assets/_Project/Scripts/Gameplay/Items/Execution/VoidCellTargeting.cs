using System;
using System.Collections.Generic;
using UnityEngine;

namespace Necrocis
{
    internal sealed class VoidCellTargeting
    {
        private const float SearchRange = 12f;
        private const int DirectionsPerRing = 16;
        private readonly List<EnemyController> candidates = new List<EnemyController>();
        private Collider[] obstacles = new Collider[16];

        internal bool TryFind(Transform owner, LayerMask mask, float range, float ringRadius, float bodyRadius,
            out Vector3 position, out Vector3 direction)
        {
            candidates.Clear();
            foreach (var enemy in EnemyController.ActiveEnemyControllers)
            {
                if (!ItemEnemyQueries.IsTargetable(enemy) || enemy.IsRetiringLifetime || !PlayerAttackGeometry.Eligible(enemy, mask)) continue;
                Vector3 target = enemy.transform.position;
                Vector3 eye = owner.position;
                eye.y = target.y + bodyRadius + .2f;
                Vector3 offset = target - eye;
                offset.y = 0;
                float distance = offset.magnitude;
                if (distance > SearchRange || !MapAllows(eye, eye + offset, 0f)) continue;
                if (distance > 0 && HomingTargeting.IsAimBlocked(eye, offset / distance, distance, owner)) continue;
                candidates.Add(enemy);
            }

            // A random permutation gives each eligible enemy equal priority. An enclosed enemy cannot consume another enemy's valid proc.
            for (int remaining = candidates.Count; remaining > 0; remaining--)
            {
                int index = UnityEngine.Random.Range(0, remaining);
                var target = candidates[index];
                candidates[index] = candidates[remaining - 1];
                float distance = Mathf.Min(range, Mathf.Max(.3f, ringRadius));
                if (TryPlace(target.transform.position, owner, distance, bodyRadius, out position, out direction))
                {
                    candidates.Clear();
                    return true;
                }
            }
            candidates.Clear();
            position = direction = default;
            return false;
        }

        private bool TryPlace(Vector3 target, Transform owner, float distance, float bodyRadius,
            out Vector3 position, out Vector3 direction)
        {
            // Place the physical projectile at the target's terrain height, with room for its body above the floor.
            target.y += bodyRadius + .2f;
            float start = UnityEngine.Random.value * Mathf.PI * 2f;
            for (int ring = 0; ring < 2; ring++)
            {
                for (int i = 0; i < DirectionsPerRing; i++)
                {
                    float angle = start + i * (2f * Mathf.PI / DirectionsPerRing);
                    direction = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle));
                    position = target - direction * distance;
                    if (MapAllows(position, target, bodyRadius) && HasRoom(position, target, bodyRadius, owner))
                        return true;
                }
                distance *= .5f;
            }
            position = direction = default;
            return false;
        }

        private static bool MapAllows(Vector3 from, Vector3 to, float radius)
            => PlayerWorldBindings.HasProjectilePath?.Invoke(from, to, radius) ?? true;

        private bool HasRoom(Vector3 from, Vector3 to, float radius, Transform owner)
        {
            int count;
            while ((count = Physics.OverlapCapsuleNonAlloc(from, to, Mathf.Max(.01f, radius), obstacles, ~0,
                         QueryTriggerInteraction.Ignore)) == obstacles.Length)
                Array.Resize(ref obstacles, checked(obstacles.Length * 2));
            for (int i = 0; i < count; i++)
            {
                var collider = obstacles[i];
                if (Projectile.IsObstacleCollider(collider, null, owner) && !collider.GetComponentInParent<Projectile>())
                    return false;
            }
            return true;
        }
    }
}
