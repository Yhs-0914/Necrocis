using System.Collections.Generic;
using UnityEngine;

namespace Necrocis
{
    public sealed partial class CombatLinkItems
    {
        private sealed class ItemMotion
        {
            internal EnemyHitLife Target;
            internal Rigidbody RigidBody;
            internal Collider Body;
            internal Vector3 Direction;
            internal float Distance, Elapsed, Applied;
            internal int Item;
            internal uint OwnerLife, ItemGeneration;
            internal Vector3 Position => RigidBody != null ? RigidBody.position : Target.Enemy.transform.position;
        }
        private readonly List<ItemMotion> motions = new List<ItemMotion>();
        private RaycastHit[] motionObstacles = new RaycastHit[8];
        private const float MotionDuration = .14f;
        private const float ContactSkin = .003f;

        private void ScheduleMotion(EnemyController enemy, Vector3 direction, float distance, bool pulling)
        {
            direction.y = 0;
            if (enemy == null || enemy.IsDead || enemy.IsBossEncounter || enemy.IsElite || enemy.IsPatternPositionLocked
                || direction.sqrMagnitude < .00001f || distance <= 0) return;
            var body = enemy.GetComponent<Collider>();
            if (body == null) return;
            int item = pulling ? 7 : 6;
            var target = new EnemyHitLife(enemy);
            for (int i = motions.Count - 1; i >= 0; i--)
                if (motions[i].Target.Enemy == enemy) FinishMotion(i);
            enemy.ItemDisplacementActive = true;
            motions.Add(new ItemMotion {
                Target = target, RigidBody = enemy.GetComponent<Rigidbody>(), Body = body,
                Direction = direction.normalized, Distance = distance, Item = item,
                OwnerLife = lifetime, ItemGeneration = generations[item]
            });
        }

        private void FinishMotion(int index)
        {
            var target = motions[index].Target;
            if (target.IsCurrent) target.Enemy.ItemDisplacementActive = false;
            motions.RemoveAt(index);
        }

        private void CancelItemMotion(int item = -1)
        {
            for (int i = motions.Count - 1; i >= 0; i--)
                if (item < 0 || motions[i].Item == item) FinishMotion(i);
        }

        private void FixedUpdate()
        {
            for (int i = motions.Count - 1; i >= 0; i--)
            {
                var motion = motions[i];
                if (!IsSourceLive(motion.Item, motion.OwnerLife, motion.ItemGeneration) || !motion.Target.IsActiveCandidate
                    || motion.Target.Enemy.IsDead || motion.Target.Enemy.IsPatternPositionLocked || motion.Body == null)
                { FinishMotion(i); continue; }
                motion.Elapsed = Mathf.Min(MotionDuration, motion.Elapsed + Time.fixedDeltaTime);
                float t = motion.Elapsed / MotionDuration;
                float wanted = motion.Distance * (1f - (1f - t) * (1f - t));
                bool blocked = false;
                while (wanted - motion.Applied > .00001f)
                {
                    float step = Mathf.Min(.04f, wanted - motion.Applied);
                    float moved = MoveItemStep(motion, step);
                    motion.Applied += moved;
                    if (moved + .0001f < step) { blocked = true; break; }
                }
                if (blocked || motion.Elapsed >= MotionDuration) FinishMotion(i);
            }
        }
        private float MoveItemStep(ItemMotion motion, float plannedStep)
        {
            var enemy = motion.Target.Enemy;
            Vector3 start = motion.Position;
            var movingBounds = PhysicalBounds(motion.Body);
            Vector3 center = movingBounds.center;
            Vector3 half = movingBounds.extents;
            float step = plannedStep;

            // Sweep the body at full planar width. Trim a shallow strip from the feet
            // so floor seams don't act like walls during horizontal displacement.
            float bottomTrim = Mathf.Min(.03f, half.y * .25f);
            Vector3 sweepHalf = half - Vector3.up * bottomTrim;
            int walls = CompletePhysicsQueries.FillBoxCast(center + Vector3.up * bottomTrim, sweepHalf,
                motion.Direction, step + ContactSkin, QueryTriggerInteraction.Ignore, ref motionObstacles);
            for (int i = 0; i < walls; i++)
            {
                var hit = motionObstacles[i];
                if (!Projectile.IsObstacleCollider(hit.collider, enemy.transform, player.transform)
                    || hit.collider.bounds.max.y <= center.y - half.y + 2f * bottomTrim) continue;
                if (hit.distance <= .00001f && !BlocksActor(center, half,
                    center + motion.Direction * step, hit.collider.bounds, 0f)) continue;
                step = Mathf.Min(step, Mathf.Max(0, hit.distance - ContactSkin));
            }

            var world = enemy.WorldQueries;
            var playerBody = player.GetComponent<Collider>();
            bool CanStep(float amount)
            {
                Vector3 delta = motion.Direction * amount;
                Vector3 candidate = center + delta;
                if (world != null && !TerrainAllowsBody(world, start, center, half, delta)) return false;
                if (playerBody != null && BlocksActor(center, half, candidate, PhysicalBounds(playerBody), .03f))
                    return false;
                foreach (var other in EnemyController.ActiveEnemyControllers)
                {
                    if (other == enemy || other == null || other.IsDead) continue;
                    var obstacle = other.GetComponent<Collider>();
                    if (obstacle != null && BlocksActor(center, half, candidate, PhysicalBounds(obstacle), .03f))
                        return false;
                }
                return true;
            }
            if (step > .0001f && !CanStep(step))
            {
                float clear = 0f, blocked = step;
                for (int i = 0; i < 6; i++)
                {
                    float mid = (clear + blocked) * .5f;
                    if (CanStep(mid)) clear = mid;
                    else blocked = mid;
                }
                step = clear;
            }
            if (step <= .0001f) return 0f;
            enemy.ApplyKnockback(motion.Direction, step);
            return Mathf.Clamp(Vector3.Dot(motion.Position - start, motion.Direction), 0f, plannedStep);
        }

        private static bool TerrainAllowsBody(IEnemyWorldQueries world, Vector3 start, Vector3 bodyCenter,
            Vector3 half, Vector3 delta)
        {
            if (!world.CanEnemyMove(start, start + delta, new Vector2(half.x, half.z))) return false;
            if (!world.HasTerrain) return true;
            for (int x = -1; x <= 1; x += 2)
            for (int z = -1; z <= 1; z += 2)
            {
                var corner = new Vector3(bodyCenter.x + x * half.x, start.y, bodyCenter.z + z * half.z);
                var before = world.WorldToCell(corner);
                var after = world.WorldToCell(corner + delta);
                // A body already straddling an edge is free to move away from it.
                if (before != after && world.IsWalkableCell(before)
                    && !world.CanEnemyMove(corner, corner + delta, Vector2.zero)) return false;
            }
            return true;
        }

        // Allow separation from an existing overlap, but never deepen it or cross a body.
        private static bool BlocksActor(Vector3 start, Vector3 half, Vector3 end, Bounds body, float margin)
        {
            if (Mathf.Abs(end.y - body.center.y) >= half.y + body.extents.y) return false;
            Vector2 limits = new Vector2(half.x + body.extents.x + margin, half.z + body.extents.z + margin);
            Vector2 before = new Vector2(start.x - body.center.x, start.z - body.center.z);
            Vector2 after = new Vector2(end.x - body.center.x, end.z - body.center.z);
            float Area(Vector2 p) => Mathf.Max(0f, limits.x - Mathf.Abs(p.x)) * Mathf.Max(0f, limits.y - Mathf.Abs(p.y));
            float endArea = Area(after);
            if (endArea <= 0f) return false;
            bool crossedCenter = Vector2.Dot(before, after) < 0f;
            return crossedCenter || endArea >= Area(before) - .000001f;
        }
        private static Bounds PhysicalBounds(Collider body)
        {
            var bounds = body.bounds;
            if (body is BoxCollider box) bounds.center = box.transform.TransformPoint(box.center);
            else if (body is CapsuleCollider capsule) bounds.center = capsule.transform.TransformPoint(capsule.center);
            else if (body is CharacterController controller) bounds.center = controller.transform.TransformPoint(controller.center);
            var rigidBody = body.attachedRigidbody;
            if (rigidBody != null) bounds.center += rigidBody.position - rigidBody.transform.position;
            return bounds;
        }
    }
}
