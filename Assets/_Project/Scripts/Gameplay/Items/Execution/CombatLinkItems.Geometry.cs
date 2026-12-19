using System;
using System.Collections.Generic;
using UnityEngine;

namespace Necrocis
{
    public sealed partial class CombatLinkItems
    {
        private const float OrbitRadius = 1.2f;
        private const float OrbitSeconds = .35f;
        private RaycastHit[] orbitSweeps = new RaycastHit[8];

        // The root is below the rendered player on biome maps. Only move the art.
        internal Vector3 BodyOffset
        {
            get
            {
                var body = player.AuthoredSpriteRenderer;
                return body != null && body.sprite != null ? body.bounds.center - player.transform.position : Vector3.up * .8f;
            }
        }

        private sealed class OrbitShot
        {
            internal BasicAttack Attack;
            internal GameObject Visual;
            internal float VisualScale;
            internal double Started;
            internal float Power, Progress;
            internal Vector3 Center;
            internal long? FirstHit;
            internal bool Full;
        }

        private void AddOrbit(BasicAttack attack, float power)
        {
            var visual = new GameObject("094 회전 혈소낭");
            var sprite = visual.AddComponent<SpriteRenderer>();
            CombatLinkVisuals.Configure(sprite, PlayerItemIds.OrbitVesicleId, .64f);
            sprite.sortingOrder = 5310;
            visual.transform.position = attack.Origin + attack.Direction * OrbitRadius + BodyOffset;
            orbits.Add(new OrbitShot { Attack = attack, Visual = visual, VisualScale = visual.transform.localScale.x, Started = Now, Power = power, Center = attack.Origin });
        }

        private static Vector3 OrbitOffset(OrbitShot orbit, float progress)
            => Quaternion.AngleAxis(progress * 180f, Vector3.up) * orbit.Attack.Direction * OrbitRadius + Vector3.up * .9f;

        private void TickOrbits()
        {
            for (int i = orbits.Count - 1; i >= 0; i--)
            {
                if (i >= orbits.Count) continue;
                var orbit = orbits[i];
                if (!orbit.Attack.Has(PlayerItemIds.OrbitVesicleId))
                {
                    if (orbit.Visual != null) Destroy(orbit.Visual);
                    orbits.RemoveAt(i);
                    continue;
                }
                float progress = Mathf.Clamp01((float)(Now - orbit.Started) / OrbitSeconds);
                Vector3 center = player.transform.position;
                if (!orbit.Full && progress > orbit.Progress)
                    SweepOrbit(orbit, center, progress);
                // A hit can synchronously clear the inventory or recycle the player.
                if (!orbit.Attack.Has(PlayerItemIds.OrbitVesicleId)) continue;
                orbit.Progress = progress;
                orbit.Center = center;
                var offset = OrbitOffset(orbit, progress);
                orbit.Visual.transform.position = center + offset + BodyOffset - Vector3.up * .9f;
                orbit.Visual.transform.rotation = CombatLinkVisuals.Facing(Vector3.Cross(Vector3.up, offset), -90f);
                float squash = Mathf.Sin(progress * Mathf.PI) * .12f;
                orbit.Visual.transform.localScale = new Vector3(1f + squash, 1f - squash, 1f) * orbit.VisualScale;
                if (progress < 1f) continue;
                Destroy(orbit.Visual);
                orbits.RemoveAt(i);
                // Flight has its own target budget, so it may hit an orbit victim again.
                CombatLinkShot.Spawn(this, PlayerItemIds.OrbitVesicleId, orbit.Attack.Direction, center + offset,
                    orbit.Power * .60f, 8f, orbit.Attack.Mask);
            }
        }

        private void SweepOrbit(OrbitShot orbit, Vector3 center, float progress)
        {
            // Bound arc chord error even when a frame covers most of the half-turn.
            int steps = Mathf.CeilToInt((progress - orbit.Progress) * 18f);
            Vector3 start = orbit.Center + OrbitOffset(orbit, orbit.Progress);
            for (int step = 1; step <= steps && !orbit.Full; step++)
            {
                float t = step / (float)steps;
                var pivot = Vector3.Lerp(orbit.Center, center, t);
                var end = pivot + OrbitOffset(orbit, Mathf.Lerp(orbit.Progress, progress, t));
                var delta = end - start;
                while (!orbit.Full && CombatLinkShot.TryFindFirstTarget(start, delta.normalized, delta.magnitude,
                    float.PositiveInfinity, .22f, orbit.Attack.Mask, orbit.FirstHit, ref targets, ref orbitSweeps,
                    out var target, out _, pivot + Vector3.up * .9f, player.transform))
                {
                    if (orbit.FirstHit.HasValue) orbit.Full = true;
                    else orbit.FirstHit = EnemyHitLife.Identity(target.Enemy);
                    Hit(PlayerItemIds.OrbitVesicleId, target, orbit.Power * .25f);
                    if (!orbit.Attack.Has(PlayerItemIds.OrbitVesicleId)) return;
                }
                start = end;
            }
        }

        private void ClearOrbits()
        {
            foreach (var orbit in orbits) if (orbit.Visual != null) Destroy(orbit.Visual);
            orbits.Clear();
        }

        internal bool IsSourceLive(string item, uint sourceLifetime, ulong acquiredBy)
            => Alive && lifetime == sourceLifetime && Has(item, acquiredBy);

        internal uint Lifetime => lifetime;
        internal ulong AcquisitionSerial => acquisitionSerial;
        internal Transform PlayerTransform => player.transform;
        internal void Hit(string id, EnemyHitLife target, float damage)
        {
            if (!Alive || !Has(id) || !target.IsActiveCandidate || target.Enemy.IsDead || damage <= 0f) return;
            target.Enemy.TakeBasicProjectileDamage(damage, Source(id));
        }

        private List<EnemyHitLife> InRadius(Vector3 origin, float radius, LayerMask mask)
        {
            var result = new List<EnemyHitLife>();
            var seen = new HashSet<long>();
            Vector3 center = origin + Vector3.up * .8f;
            foreach (var hit in EnemyHitSnapshot.Capsule(center + Vector3.up * 2f, center - Vector3.up * 2f,
                radius, mask, QueryTriggerInteraction.Collide, ref targets))
            {
                var enemy = hit.Enemy;
                if (!hit.IsCurrent || enemy == null || enemy.IsDead || !seen.Add(EnemyHitLife.Identity(enemy))) continue;
                if (!EnemyReceivingShape.IntersectsCapsule(enemy, center + Vector3.up * 2f, center - Vector3.up * 2f, radius)) continue;
                Vector3 delta = enemy.transform.position - origin;
                delta.y = 0f;
                float distance = delta.magnitude;
                if (distance > radius + .0001f || HomingTargeting.IsAimBlocked(center, delta.normalized, distance, player.transform)) continue;
                result.Add(new EnemyHitLife(enemy));
            }
            result.Sort((a, b) =>
            {
                int distance = FlatDistance(origin, a.Enemy.transform.position).CompareTo(FlatDistance(origin, b.Enemy.transform.position));
                return distance != 0 ? distance : EnemyHitLife.Identity(a.Enemy).CompareTo(EnemyHitLife.Identity(b.Enemy));
            });
            return result;
        }

        private void Blast(string item, Vector3 position, float radius, float damage, LayerMask mask, int limit)
        {
            var hits = InRadius(position, radius, mask);
            CombatLinkVisuals.GroundWave(item == PlayerItemIds.ResonantBoneId ? position : position + BodyOffset, radius, item);
            var serial = acquisitionSerial;
            foreach (var hit in hits)
            {
                if (!Has(item, serial) || limit == 0) break;
                if (!hit.IsActiveCandidate || hit.Enemy.IsDead) continue;
                limit--;
                Hit(item, hit, damage);
            }
        }

        private void Arc(string item, Vector3 position, Vector3 direction, float radius, float angle, float damage, LayerMask mask, int limit)
        {
            var hits = InRadius(position, radius, mask);
            float cosine = Mathf.Cos(angle * .5f * Mathf.Deg2Rad);
            CombatLinkVisuals.Arc(position + BodyOffset, direction, radius, item);
            var serial = acquisitionSerial;
            foreach (var hit in hits)
            {
                if (!Has(item, serial) || limit == 0) break;
                if (!hit.IsActiveCandidate || hit.Enemy.IsDead) continue;
                Vector3 delta = hit.Enemy.transform.position - position;
                delta.y = 0f;
                if (Vector3.Dot(delta.normalized, direction) + .00001f < cosine) continue;
                limit--;
                Hit(item, hit, damage);
            }
        }
    }

    internal sealed class CombatLinkShot : MonoBehaviour
    {
        private const float Radius = .15f;
        private const float HalfHeight = 1.6f;
        private const float ContactEpsilon = .0001f;
        private static readonly Func<GameObject> Factory = Create;
        private CombatLinkItems owner;
        private string item;
        private uint lifetime;
        private ulong acquiredBy;
        private Vector3 direction;
        private float damage, remaining;
        private LayerMask mask;
        private Collider[] buffer = new Collider[8];
        private RaycastHit[] hits = new RaycastHit[8];
        private RaycastHit[] walls = new RaycastHit[8];
        private SpriteRenderer visual;
        private float nextTrail;
        private long? pierced;

        internal static void Spawn(CombatLinkItems owner, string item, Vector3 direction, Vector3 position, float damage, float range, LayerMask mask)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude <= .000001f || range <= 0f) return;
            var root = RuntimePool.Acquire("ItemLinks.Shot", Factory);
            var shot = root.GetComponent<CombatLinkShot>();
            shot.pierced = null;
            shot.owner = owner; shot.item = item; shot.lifetime = owner.Lifetime;
            shot.acquiredBy = owner.AcquisitionSerial;
            shot.direction = direction.normalized; shot.damage = damage; shot.remaining = range; shot.mask = mask;
            root.transform.position = position;
            root.transform.localScale = Vector3.one;
            bool vesicle = item == PlayerItemIds.OrbitVesicleId;
            CombatLinkVisuals.Configure(shot.visual, item, vesicle ? .54f : .72f);
            shot.visual.transform.localPosition = owner.BodyOffset - Vector3.up * (vesicle ? .9f : .8f);
            shot.visual.transform.rotation = CombatLinkVisuals.Facing(direction, -90f);
            shot.nextTrail = Time.time + .05f;
        }

        private static GameObject Create()
        {
            var root = new GameObject("연계 아이템 투사체");
            var shot = root.AddComponent<CombatLinkShot>();
            var art = new GameObject("도트 투사체 표시"); art.transform.SetParent(root.transform, false);
            shot.visual = art.AddComponent<SpriteRenderer>();
            shot.visual.sortingOrder = 5320;
            return root;
        }

        private void Update()
        {
            if (owner == null || !owner.IsSourceLive(item, lifetime, acquiredBy)) { RuntimePool.Release(gameObject); return; }
            visual.transform.rotation = CombatLinkVisuals.Facing(direction, -90f);
            if (Time.time >= nextTrail)
            {
                nextTrail = Time.time + .05f;
                CombatLinkVisuals.Trail(visual.transform.position, item, direction);
            }
            float distance = Mathf.Min(12f * Time.deltaTime, remaining);
            if (distance <= 0f) return;
            Vector3 start = transform.position;
            float wallDistance = FindWallDistance(start, distance);
            float sweepLength = Mathf.Min(distance, wallDistance);
            while (TryFindFirstTarget(start, direction, sweepLength, wallDistance, Radius, mask, pierced,
                ref buffer, ref hits, out var target, out float contact))
            {
                transform.position = start + direction * contact;
                if (item == PlayerItemIds.DifferentiationCellId && !pierced.HasValue)
                {
                    pierced = EnemyHitLife.Identity(target.Enemy);
                    owner.Hit(item, target, damage);
                    if (owner == null || !owner.IsSourceLive(item, lifetime, acquiredBy))
                    {
                        RuntimePool.Release(gameObject);
                        return;
                    }
                    continue;
                }
                var source = owner;
                string sourceItem = item;
                float sourceDamage = damage;
                RuntimePool.Release(gameObject);
                source.Hit(sourceItem, target, sourceDamage);
                return;
            }
            transform.position = start + direction * sweepLength;
            remaining -= sweepLength;
            if (!float.IsPositiveInfinity(wallDistance) || remaining <= ContactEpsilon) RuntimePool.Release(gameObject);
        }

        private float FindWallDistance(Vector3 start, float length)
        {
            int overlaps = CompletePhysicsQueries.FillSphere(start, Radius, ~0,
                QueryTriggerInteraction.Ignore, ref buffer);
            for (int i = 0; i < overlaps; i++)
            {
                var obstacle = buffer[i];
                if (!IsWall(obstacle)) continue;
                Vector3 outward = start - obstacle.ClosestPoint(start);
                // Sphere casts omit initial intersections. A touching shot that is
                // moving away may leave the surface, but not advance into it.
                if (outward.sqrMagnitude <= .000001f || Vector3.Dot(outward, direction) < -ContactEpsilon)
                    return 0f;
            }

            float nearest = float.PositiveInfinity;
            int count = CompletePhysicsQueries.FillSphereCast(start, Radius, direction, length, ~0,
                QueryTriggerInteraction.Ignore, ref walls);
            for (int i = 0; i < count; i++)
            {
                var hit = walls[i];
                if (!IsWall(hit.collider) || hit.normal.x * hit.normal.x + hit.normal.z * hit.normal.z < ContactEpsilon) continue;
                nearest = Mathf.Min(nearest, hit.distance);
            }
            // Retain the grid and inside-wall fallback used by the main attack.
            float limit = Mathf.Min(length, nearest);
            if (!HomingTargeting.IsAimBlocked(start, direction, limit, owner.PlayerTransform, transform)) return nearest;
            float near = 0f;
            float far = limit;
            for (int i = 0; i < 12; i++)
            {
                float middle = (near + far) * .5f;
                if (HomingTargeting.IsAimBlocked(start, direction, middle, owner.PlayerTransform, transform)) far = middle;
                else near = middle;
            }
            return far;
        }

        private bool IsWall(Collider collider)
            => Projectile.IsObstacleCollider(collider, transform, owner.PlayerTransform)
                && collider.GetComponentInParent<Projectile>() == null
                && !collider.TryGetComponent(out ResidueRubble _);

        internal static bool TryFindFirstTarget(Vector3 start, Vector3 direction, float length, float wallDistance,
            float radius, LayerMask mask, long? ignored, ref Collider[] buffer, ref RaycastHit[] hits,
            out EnemyHitLife target, out float contact, Vector3? pivot = null, Transform source = null)
        {
            Vector3 axis = Vector3.up * HalfHeight;
            EnemyHitLife first = default;
            float best = float.PositiveInfinity;
            long tieBreaker = long.MaxValue;
            int overlaps = CompletePhysicsQueries.FillCapsule(start + axis, start - axis, radius, mask,
                QueryTriggerInteraction.Collide, ref buffer);
            for (int i = 0; i < overlaps; i++) Visit(buffer[i], 0f);
            if (length > 0f)
            {
                int count;
                while ((count = Physics.CapsuleCastNonAlloc(start + axis, start - axis, radius, direction,
                    hits, length, mask, QueryTriggerInteraction.Collide)) == hits.Length)
                    Array.Resize(ref hits, checked(hits.Length * 2));
                for (int i = 0; i < count; i++) Visit(hits[i].collider, hits[i].distance);
            }
            target = first;
            contact = best;
            return first.IsActiveCandidate;

            void Visit(Collider collider, float entry)
            {
                var enemy = collider != null ? collider.GetComponentInParent<EnemyController>() : null;
                if (!ItemEnemyQueries.IsTargetable(enemy) || !EnemyReceivingShape.Allows(enemy, collider)) return;
                if (!EnemyReceivingShape.TryGetSweptContact(enemy, start, HalfHeight, direction, length, radius, mask, ref entry)
                    || entry > length || entry >= wallDistance - ContactEpsilon) return;
                long id = EnemyHitLife.Identity(enemy);
                if (ignored == id) return;
                if (pivot.HasValue)
                {
                    var fromOwner = enemy.transform.position - pivot.Value;
                    fromOwner.y = 0;
                    if (HomingTargeting.IsAimBlocked(pivot.Value, fromOwner.normalized, fromOwner.magnitude, source)) return;
                }
                if (entry > best || entry == best && id >= tieBreaker) return;
                best = entry;
                tieBreaker = id;
                first = new EnemyHitLife(enemy);
            }
        }
    }
}
