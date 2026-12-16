using System;
using System.Collections.Generic;
using UnityEngine;

namespace Necrocis
{
    public sealed partial class CombatLinkItems
    {
        private sealed class OrbitShot
        {
            internal BasicAttack Attack;
            internal GameObject Visual;
            internal float VisualScale;
            internal double Started;
            internal float Damage;
        }

        private void AddOrbit(BasicAttack attack, float damage)
        {
            var visual = new GameObject("094 회전 혈소낭");
            var sprite = visual.AddComponent<SpriteRenderer>();
            CombatLinkVisuals.Configure(sprite, 3, .44f);
            sprite.sortingOrder = 5310;
            visual.transform.position = player.transform.position + attack.Direction + Vector3.up * .9f;
            orbits.Add(new OrbitShot { Attack = attack, Visual = visual, VisualScale = visual.transform.localScale.x, Started = Now, Damage = damage });
        }

        private void TickOrbits()
        {
            for (int i = orbits.Count - 1; i >= 0; i--)
            {
                var orbit = orbits[i];
                if (!orbit.Attack.Has(3))
                {
                    if (orbit.Visual != null) Destroy(orbit.Visual);
                    orbits.RemoveAt(i);
                    continue;
                }
                float progress = Mathf.Clamp01((float)((Now - orbit.Started) / .25));
                Vector3 offset = Quaternion.AngleAxis(progress * 180f, Vector3.up) * orbit.Attack.Direction;
                orbit.Visual.transform.position = player.transform.position + offset + Vector3.up * .9f;
                var tangent = Vector3.Cross(Vector3.up, offset);
                orbit.Visual.transform.rotation = CombatLinkVisuals.Facing(tangent, -90f);
                float squash = Mathf.Sin(progress * Mathf.PI) * .12f;
                orbit.Visual.transform.localScale = new Vector3(1f + squash, 1f - squash, 1f) * orbit.VisualScale;
                if (progress < 1f) continue;
                Vector3 origin = orbit.Visual.transform.position;
                Destroy(orbit.Visual);
                orbits.RemoveAt(i);
                CombatLinkShot.Spawn(this, 3, orbit.Attack.Direction, origin, orbit.Damage, 8f, orbit.Attack.Mask);
            }
        }

        private void ClearOrbits()
        {
            foreach (var orbit in orbits) if (orbit.Visual != null) Destroy(orbit.Visual);
            orbits.Clear();
        }

        internal bool IsSourceLive(int item, uint sourceLifetime, uint itemGeneration)
            => Alive && lifetime == sourceLifetime && Has(item) && generations[item] == itemGeneration;

        internal uint Lifetime => lifetime;
        internal uint ItemGeneration(int index) => generations[index];
        internal Transform PlayerTransform => player.transform;
        internal void Hit(int index, EnemyHitLife target, float damage, Vector3? contact = null)
        {
            if (!Alive || !Has(index) || !target.IsActiveCandidate || target.Enemy.IsDead || damage <= 0f) return;
            var body = target.Enemy.GetComponentInChildren<SpriteRenderer>();
            Vector3 position = contact ?? (body != null && body.enabled && body.sprite != null
                ? body.bounds.center : target.Enemy.transform.position + Vector3.up * .8f);
            var hit = target.Enemy.TryTakeDamage(damage, Source(index));
            if (hit.IsUnblockedHit) CombatLinkVisuals.Impact(position);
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
                if (distance > radius + .4f || HomingTargeting.IsAimBlocked(center, delta.normalized, distance, player.transform)) continue;
                result.Add(new EnemyHitLife(enemy));
            }
            result.Sort((a, b) =>
            {
                int distance = FlatDistance(origin, a.Enemy.transform.position).CompareTo(FlatDistance(origin, b.Enemy.transform.position));
                return distance != 0 ? distance : EnemyHitLife.Identity(a.Enemy).CompareTo(EnemyHitLife.Identity(b.Enemy));
            });
            return result;
        }

        private void Blast(int item, Vector3 position, float radius, float damage, LayerMask mask)
        {
            var hits = InRadius(position, radius, mask);
            CombatLinkVisuals.GroundWave(position, radius, item);
            foreach (var hit in hits) Hit(item, hit, damage);
        }

        private void Arc(int item, Vector3 position, Vector3 direction, float radius, float angle, float damage, LayerMask mask)
        {
            var hits = InRadius(position, radius, mask);
            float cosine = Mathf.Cos(angle * .5f * Mathf.Deg2Rad);
            CombatLinkVisuals.Arc(position, direction, radius, item);
            foreach (var hit in hits)
            {
                if (!hit.IsActiveCandidate) continue;
                Vector3 delta = hit.Enemy.transform.position - position;
                delta.y = 0f;
                if (Vector3.Dot(delta.normalized, direction) >= cosine) Hit(item, hit, damage);
            }
        }

        private void Jet(int item, Vector3 position, Vector3 direction, float length, float damage, LayerMask mask)
        {
            float visualLength = VisibleJetLength(position + Vector3.up * .8f, direction, length);
            CombatLinkVisuals.Jet(position, direction, visualLength);
            foreach (var hit in InRadius(position, length, mask))
            {
                if (!hit.IsActiveCandidate) continue;
                Vector3 delta = hit.Enemy.transform.position - position;
                delta.y = 0f;
                float along = Vector3.Dot(delta, direction);
                if (along < 0f || along > length || (delta - direction * along).sqrMagnitude > .25f) continue;
                Hit(item, hit, damage);
                break;
            }
        }

        private float VisibleJetLength(Vector3 start, Vector3 direction, float length)
        {
            if (!HomingTargeting.IsAimBlocked(start, direction, length, player.transform)) return length;
            float near = 0;
            float far = length;
            for (int i = 0; i < 8; i++)
            {
                float middle = (near + far) * .5f;
                if (HomingTargeting.IsAimBlocked(start, direction, middle, player.transform)) far = middle;
                else near = middle;
            }
            return near;
        }

        private void Displace(EnemyController enemy, Vector3 direction, float distance, bool pulling)
            => ScheduleMotion(enemy, direction, distance, pulling);

        private void Pulse(Vector3 position, float radius, Color color, float duration = .3f)
        {
            CombatLinkVisuals.Pulse(position + Vector3.up * .8f, radius, color, duration);
        }
    }

    internal sealed class CombatLinkShot : MonoBehaviour
    {
        private const float Radius = .15f;
        private const float HalfHeight = 1.6f;
        private const float ContactEpsilon = .0001f;
        private static readonly Func<GameObject> Factory = Create;
        private CombatLinkItems owner;
        private int item;
        private uint lifetime, itemGeneration;
        private Vector3 direction;
        private float damage, remaining;
        private LayerMask mask;
        private Collider[] buffer = new Collider[8];
        private RaycastHit[] hits = new RaycastHit[8];
        private RaycastHit[] walls = new RaycastHit[8];
        private SpriteRenderer visual;
        private float nextTrail;

        internal static void Spawn(CombatLinkItems owner, int item, Vector3 direction, Vector3 position, float damage, float range, LayerMask mask)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude <= .000001f || range <= 0f) return;
            var root = RuntimePool.Acquire("ItemLinks.Shot", Factory);
            var shot = root.GetComponent<CombatLinkShot>();
            shot.owner = owner; shot.item = item; shot.lifetime = owner.Lifetime;
            shot.itemGeneration = owner.ItemGeneration(item);
            shot.direction = direction.normalized; shot.damage = damage; shot.remaining = range; shot.mask = mask;
            root.transform.position = position;
            root.transform.localScale = Vector3.one;
            CombatLinkVisuals.Configure(shot.visual, item, item == 3 ? .38f : .65f);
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
            if (owner == null || !owner.IsSourceLive(item, lifetime, itemGeneration)) { RuntimePool.Release(gameObject); return; }
            visual.transform.rotation = CombatLinkVisuals.Facing(direction, -90f);
            if (Time.time >= nextTrail)
            {
                nextTrail = Time.time + .05f;
                CombatLinkVisuals.Trail(transform.position, item, direction);
            }
            float distance = Mathf.Min(12f * Time.deltaTime, remaining);
            if (distance <= 0f) return;
            Vector3 start = transform.position;
            float wallDistance = FindWallDistance(start, distance);
            float sweepLength = Mathf.Min(distance, wallDistance);
            if (TryFindFirstTarget(start, sweepLength, wallDistance, out var target, out float contact))
            {
                Vector3 impact = start + direction * contact;
                transform.position = impact;
                var source = owner;
                int sourceItem = item;
                float sourceDamage = damage;
                RuntimePool.Release(gameObject);
                source.Hit(sourceItem, target, sourceDamage, impact);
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

        private bool TryFindFirstTarget(Vector3 start, float length, float wallDistance, out EnemyHitLife target, out float contact)
        {
            Vector3 axis = Vector3.up * HalfHeight;
            EnemyHitLife first = default;
            float best = float.PositiveInfinity;
            long tieBreaker = long.MaxValue;
            int overlaps = CompletePhysicsQueries.FillCapsule(start + axis, start - axis, Radius, mask,
                QueryTriggerInteraction.Collide, ref buffer);
            for (int i = 0; i < overlaps; i++) Visit(buffer[i], 0f);
            if (length > 0f)
            {
                int count;
                while ((count = Physics.CapsuleCastNonAlloc(start + axis, start - axis, Radius, direction,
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
                if (!EnemyReceivingShape.TryGetSweptContact(enemy, start, HalfHeight, direction, length, Radius, mask, ref entry)
                    || entry > length || entry >= wallDistance - ContactEpsilon) return;
                long id = EnemyHitLife.Identity(enemy);
                if (entry > best || entry == best && id >= tieBreaker) return;
                best = entry;
                tieBreaker = id;
                first = new EnemyHitLife(enemy);
            }
        }
    }
}
