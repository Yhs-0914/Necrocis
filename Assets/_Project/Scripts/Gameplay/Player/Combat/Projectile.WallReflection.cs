using System;
using System.Collections.Generic;
using UnityEngine;

namespace Necrocis
{
    public partial class Projectile
    {
        private const float ContactTolerance = .00001f;
        private const float CatchRadiusSquared = .49f;
        private bool reflectFlight;
        private WallContact previousWall;
        private readonly HashSet<int> wallTies = new HashSet<int>();
        private RaycastHit[] enemySweep = new RaycastHit[HitBufferSize];
        private ProjectileDirectionalSprite flightSprite;

        private struct WallContact
        {
            public bool Found;
            public float Distance;
            public Vector3 Point, Normal;
            public Vector3 FlightPosition;
            public bool Corner;
            public Collider Surface, SecondSurface;

            public void Include(float distance, Vector3 point, Vector3 normal, Collider surface)
            {
                if (!Found || distance < Distance - ContactTolerance)
                {
                    this = new WallContact { Found = true, Distance = distance, Point = point, Normal = normal, Surface = surface };
                }
                else if (Mathf.Abs(distance - Distance) <= ContactTolerance && Mathf.Abs(Vector3.Dot(Normal, normal)) < .999f)
                {
                    Corner = true;
                    SecondSurface = surface;
                }
            }
        }

        private void AdvanceReflectingFlight(float frameDistance)
        {
            uint generation = launchGeneration;
            float remaining = Mathf.Min(frameDistance, Mathf.Max(0, pulseRangeBudget - traveledDistance));
            if (flightSprite == null) TryGetComponent(out flightSprite);
            while (remaining > 0 && IsCurrentFlight(generation))
            {
                Vector3 start = transform.position;
                Vector3 heading = moveDirection;
                var wall = FindWall(start, heading, remaining);
                float length = wall.Found ? wall.Distance : remaining;
                if (!TraverseSegment(start, heading, length, wall.Found, generation)) return;
                if (!wall.Found) break;
                if (remainingBounces == 0)
                {
                    EndFlight(generation);
                    return;
                }
                remainingBounces--;
                moveDirection = wall.Corner ? -heading : Vector3.Reflect(heading, wall.Normal).normalized;
                wall.FlightPosition = transform.position;
                previousWall = wall;
                CombatVfx.PlayWallReflection(wall.Point, moveDirection);
                if (!IsCurrentFlight(generation)) return;
                remaining = Mathf.Max(0, remaining - length);
            }
            if (!IsCurrentFlight(generation)) return;
            if (flightSprite != null) flightSprite.SetDirection(moveDirection);
            if (traveledDistance >= pulseRangeBudget - ContactTolerance) EndFlight(generation);
        }

        private WallContact FindWall(Vector3 start, Vector3 heading, float distance)
        {
            WallContact wall = default;
            float radius = Mathf.Max(.05f, GetScaledHitCheckRadius() * .65f);
            int count = CompletePhysicsQueries.FillSphereCast(start, radius, heading, distance, ~0,
                QueryTriggerInteraction.Ignore, ref obstacleHitBuffer);
            for (int i = 0; i < count; i++)
            {
                var hit = obstacleHitBuffer[i];
                if (!IsObstacleCollider(hit.collider, transform, ownerTransform) || hit.collider.TryGetComponent(out ResidueRubble _)) continue;
                if (hit.distance <= ContactTolerance && previousWall.Found && Vector3.Dot(heading, previousWall.Normal) >= 0 &&
                    (previousWall.Surface == hit.collider || previousWall.SecondSurface == hit.collider)) continue;
                Vector3 normal = hit.normal;
                normal.y = 0;
                if (normal.sqrMagnitude < .0001f || Vector3.Dot(normal, heading) >= 0) continue;
                wall.Include(hit.distance, hit.point, normal.normalized, hit.collider);
            }
            // A steering effect can turn back into a wall exactly at the beginning of
            // the next frame. Physics casts may omit a surface already touching the sphere.
            if (previousWall.Found && (start - previousWall.FlightPosition).sqrMagnitude <= ContactTolerance * ContactTolerance
                && previousWall.Surface != null && previousWall.Surface.enabled && previousWall.Surface.gameObject.activeInHierarchy
                && Vector3.Dot(heading, previousWall.Normal) < 0
                && Vector3.Distance(start, previousWall.Surface.ClosestPoint(start)) <= radius + ContactTolerance)
                wall.Include(0, previousWall.Point, previousWall.Normal, previousWall.Surface);
            FindGridWall(BiomeManager.Active, start, heading, distance, ref wall);
            return wall;
        }

        internal static bool GridBlocksAim(Vector3 start, Vector3 heading, float distance)
        {
            WallContact wall = default;
            FindGridWall(BiomeManager.Active, start, heading, distance, ref wall);
            return wall.Found;
        }

        // Walk grid boundaries exactly. At a diagonal corner consider both neighboring cells.
        private static void FindGridWall(BiomeManager biome, Vector3 start, Vector3 heading, float length, ref WallContact wall)
        {
            if (biome == null || biome.TileSize <= 0) return;
            float size = biome.TileSize;
            var cell = biome.WorldToGrid(start);
            int sx = Math.Sign(heading.x), sz = Math.Sign(heading.z);
            bool onX = sx != 0 && Mathf.Abs(start.x - cell.x * size) < ContactTolerance;
            bool onZ = sz != 0 && Mathf.Abs(start.z - cell.y * size) < ContactTolerance;
            if (sx < 0 && onX) cell.x--;
            if (sz < 0 && onZ) cell.y--;
            if ((onX || onZ) && !Open(biome, cell.x, cell.y))
            {
                // Steering can point back into the tile that was hit at the end of the
                // previous frame. Include that boundary at distance zero.
                var behind = cell - new Vector2Int(onX ? sx : 0, onZ ? sz : 0);
                if (Open(biome, behind.x, behind.y)) cell = behind;
            }
            float dx = sx == 0 ? float.PositiveInfinity : size / Mathf.Abs(heading.x);
            float dz = sz == 0 ? float.PositiveInfinity : size / Mathf.Abs(heading.z);
            float x = sx == 0 ? float.PositiveInfinity : ((cell.x + (sx > 0 ? 1 : 0)) * size - start.x) / heading.x;
            float z = sz == 0 ? float.PositiveInfinity : ((cell.y + (sz > 0 ? 1 : 0)) * size - start.z) / heading.z;
            float limit = wall.Found ? Mathf.Min(length, wall.Distance + ContactTolerance) : length;
            while (Mathf.Min(x, z) <= limit)
            {
                float t = Mathf.Max(0, Mathf.Min(x, z));
                bool crossX = x <= z + ContactTolerance, crossZ = z <= x + ContactTolerance;
                bool blockX = crossX && !Open(biome, cell.x + sx, cell.y);
                bool blockZ = crossZ && !Open(biome, cell.x, cell.y + sz);
                if (crossX && crossZ && !blockX && !blockZ && !Open(biome, cell.x + sx, cell.y + sz))
                    blockX = blockZ = true;
                if (blockX || blockZ)
                {
                    Vector3 point = start + heading * t;
                    if (blockX) wall.Include(t, point, Vector3.left * sx, null);
                    if (blockZ) wall.Include(t, point, Vector3.back * sz, null);
                    return;
                }
                if (crossX) { cell.x += sx; x += dx; }
                if (crossZ) { cell.y += sz; z += dz; }
            }
        }

        private static bool Open(BiomeManager biome, int x, int z) => biome.IsValidPosition(x, z) && biome.IsWalkable(x, z);

        internal readonly struct TargetContact : IComparable<TargetContact>
        {
            public readonly Collider Collider;
            public readonly EnemyHitLife Life;
            public readonly float Distance;
            private readonly long tieOrder;
            public TargetContact(Collider collider, EnemyController enemy, float distance, long tieOrder)
            { Collider = collider; Life = new EnemyHitLife(enemy); Distance = distance; this.tieOrder = tieOrder; }
            public int CompareTo(TargetContact other)
            {
                int order = Distance.CompareTo(other.Distance);
                return order != 0 ? order : tieOrder.CompareTo(other.tieOrder);
            }
        }

        private bool TraverseSegment(Vector3 start, Vector3 heading, float length, bool endsAtWall, uint generation)
        {
            float catchDistance = DistanceToOwnerContact(start, heading);
            bool reachesOwner = catchDistance <= length && (!endsAtWall || catchDistance < length - ContactTolerance);
            if (reachesOwner)
            {
                length = catchDistance;
                endsAtWall = false;
            }
            using var contacts = ListLease<TargetContact>.Rent();
            var ordered = contacts.Items;
            CollectTargetContacts(start + Vector3.up * hitCheckHeightOffset, Mathf.Max(.05f, hitCheckVerticalHalfHeight),
                heading, length, GetScaledHitCheckRadius(), targetMask, IsBoomerang, ref hitBuffer, ref enemySweep, ordered);
            float offset = 0;
            foreach (var contact in ordered)
            {
                if (!contact.Life.IsCurrent || contact.Collider == null || !contact.Collider.enabled || !contact.Collider.gameObject.activeInHierarchy) continue;
                // At the pickup point keep the previous ordering: a reflecting segment
                // resolves contact there; a plain return is already collected.
                if (reachesOwner && (contact.Distance > length || (!reflectFlight && contact.Distance == length))) continue;
                if (endsAtWall && contact.Distance >= length - ContactTolerance)
                {
                    wallTies.Add(contact.Collider.GetInstanceID());
                    continue;
                }
                if (contact.Distance <= ContactTolerance && wallTies.Contains(contact.Collider.GetInstanceID())) continue;
                float next = Mathf.Min(length, contact.Distance);
                if (!MoveToContact(start + heading * next, next - offset, generation)) return false;
                offset = next;
                if (HandleHit(contact.Collider) == HitResult.Terminated || !IsCurrentFlight(generation)) return false;
            }
            if (!endsAtWall && length > ContactTolerance) wallTies.Clear();
            if (!MoveToContact(start + heading * length, length - offset, generation)) return false;
            if (!reachesOwner) return true;
            EndFlight(generation);
            return false;
        }

        // Sweep the vertical hit volume in travel order. Casts omit targets already
        // inside the starting volume, so capture both sets before damage callbacks.
        internal static void CollectTargetContacts(Vector3 center, float halfHeight, Vector3 heading, float length,
            float radius, LayerMask targetMask, bool tieByIdentity, ref Collider[] hitBuffer, ref RaycastHit[] enemySweep,
            List<TargetContact> ordered)
        {
            Vector3 axis = Vector3.up * halfHeight;
            int overlaps = CompletePhysicsQueries.FillCapsule(center + axis, center - axis, radius, targetMask,
                QueryTriggerInteraction.Collide, ref hitBuffer);
            for (int i = 0; i < overlaps; i++) AddContact(hitBuffer[i], 0);
            if (length > 0)
            {
                int count;
                while ((count = Physics.CapsuleCastNonAlloc(center + axis, center - axis, radius, heading,
                    enemySweep, length + ContactTolerance, targetMask, QueryTriggerInteraction.Collide)) == enemySweep.Length)
                    Array.Resize(ref enemySweep, checked(enemySweep.Length * 2));
                for (int i = 0; i < count; i++) AddContact(enemySweep[i].collider, enemySweep[i].distance);
            }
            ordered.Sort();

            void AddContact(Collider collider, float distance)
            {
                if (!TryGetEnemyController(collider, out var enemy) || enemy.IsDead || !EnemyReceivingShape.Allows(enemy, collider)) return;
                if (!EnemyReceivingShape.TryGetSweptContact(enemy, center, axis.y, heading, length, radius, targetMask, ref distance)) return;
                if (distance <= length + ContactTolerance) ordered.Add(new TargetContact(collider, enemy, distance, tieByIdentity ? EnemyHitLife.Identity(enemy) : ordered.Count));
            }
        }

        private float DistanceToOwnerContact(Vector3 start, Vector3 heading)
        {
            if (!returning || ownerTransform == null) return float.PositiveInfinity;
            Vector3 delta = ownerTransform.position - start;
            delta.y = 0f;
            float outside = delta.sqrMagnitude - CatchRadiusSquared;
            if (outside <= 0f) return 0f;
            float along = Vector3.Dot(delta, heading);
            float discriminant = along * along - outside;
            if (along <= 0f || discriminant < 0f) return float.PositiveInfinity;
            return along - Mathf.Sqrt(discriminant);
        }

        private bool MoveToContact(Vector3 end, float distance, uint generation)
        {
            if (distance > 0)
            {
                ResidueRubble.HitAlongSegment(transform.position, end, GetScaledHitCheckRadius(), damage, targetMask, propAttackToken);
                if (!IsCurrentFlight(generation)) return false;
            }
            transform.position = end;
            traveledDistance += distance;
            return true;
        }
    }
}
