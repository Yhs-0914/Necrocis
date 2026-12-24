using System;
using System.Collections.Generic;
using UnityEngine;

namespace Necrocis
{
    public delegate void DirectSkillHitHandler(EnemyController target, uint generation, float damage,
        Vector3 position, DamageResult result);

    [System.Serializable]
    public struct SkillProjectileDebuff
    {
        public bool applyStun;
        public float stunDuration;

        public bool applyPoison;
        public float poisonDuration;
        public float poisonTickInterval;
        public float poisonTickDamage;

        public bool applyDamageTakenIncrease;
        public float damageTakenIncreaseRatio;
        public float damageTakenIncreaseDuration;
    }

    [DisallowMultipleComponent]
    public class SkillProjectile : MonoBehaviour
    {
        private enum HitResult
        {
            Ignored,
            Continued,
            Terminated
        }

        private const int HitBufferSize = 8;

        [SerializeField] private float speed = 14f;
        [SerializeField] private float lifeTime = 3f;
        [SerializeField] private LayerMask targetMask = ~0;
        [SerializeField] private bool disableOnHit = true;
        [SerializeField] private GameObject hitEffectPrefab;
        [SerializeField] private float hitEffectLifetime = 1f;
        [SerializeField] private float hitCheckRadius = 0.35f;
        [SerializeField] private float hitCheckHeightOffset = 0.75f;
        [SerializeField] private float hitCheckVerticalHalfHeight = 2.5f;

        private Vector3 moveDirection = Vector3.forward;
        private bool keepFlightHeight;
        private float flightHeight;
        private float damage;
        private HealthEffectSource damageSource;
        private SkillProjectileDebuff debuff;
        private float despawnTime;
        private bool initialized;
        private Collider hitCollider;
        private float forwardReach;
        private RaycastHit[] sweepBuffer;
        private bool hasImpacted = true;
        private uint launchGeneration;
        private int visualSortingOrder = 5200;
        private Collider[] hitBuffer = new Collider[HitBufferSize];
        private readonly HashSet<long> hitEnemyIds = new HashSet<long>();
        private Action<EnemyController, Vector3> onEnemyHit;
        private DirectSkillHitHandler onDirectPlayerHit;
        private Func<EnemyController, float, float> resolveDirectDamage;
        private DirectSkillItemCast itemCast;
        private PlayerClassSkillController skillOwner;
        private bool needsPriorPoison;
        private int propAttackToken;

        public void Launch(
            Vector3 direction,
            float damage,
            float projectileSpeed,
            float projectileLifeTime,
            LayerMask mask,
            bool shouldDisableOnHit,
            SkillProjectileDebuff debuff,
            Action<EnemyController, Vector3> onEnemyHit = null,
            HealthEffectSource? source = null,
            DirectSkillHitHandler onDirectPlayerHit = null,
            bool needsPriorPoison = false,
            Func<EnemyController, float, float> resolveDirectDamage = null,
            float forwardReach = 0f)
        {
            unchecked { launchGeneration++; }
            moveDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
            keepFlightHeight = Mathf.Abs(moveDirection.y) <= 0.0001f;
            flightHeight = transform.position.y;
            this.damage = damage;
            damageSource = source ?? HealthEffectSource.Legacy;
            speed = Mathf.Max(0.01f, projectileSpeed);
            lifeTime = Mathf.Max(0.05f, projectileLifeTime);
            targetMask = mask;
            disableOnHit = shouldDisableOnHit;
            this.debuff = debuff;
            this.onEnemyHit = onEnemyHit;
            this.onDirectPlayerHit = onDirectPlayerHit;
            ReleaseItemCast();
            this.needsPriorPoison = needsPriorPoison;
            this.resolveDirectDamage = resolveDirectDamage;
            this.forwardReach = forwardReach;
            hitCollider = GetComponent<Collider>();
            propAttackToken = ResidueRubble.NextAttackToken();
            despawnTime = Time.time + lifeTime;
            initialized = true;
            hasImpacted = false;
            hitEnemyIds.Clear();
        }

        internal void BindDirectSkillItemCast(DirectSkillItemCast cast, PlayerClassSkillController owner)
        {
            itemCast = cast;
            skillOwner = owner;
        }

        private void ReleaseItemCast()
        {
            itemCast = default;
            skillOwner = null;
        }

        public void ConfigureHitDetection(float radius, float heightOffset, float verticalHalfHeight)
        {
            hitCheckRadius = Mathf.Max(0.05f, radius);
            hitCheckHeightOffset = heightOffset;
            hitCheckVerticalHalfHeight = Mathf.Max(0.05f, verticalHalfHeight);
        }

        public void ConfigureVisualSorting(int sortingOrder)
        {
            visualSortingOrder = sortingOrder;
            ApplyVisualSorting(gameObject, visualSortingOrder);
        }

        private void OnEnable()
        {
            if (!initialized)
            {
                despawnTime = Time.time + lifeTime;
            }
        }

        private void Update()
        {
            uint generation = launchGeneration;
            if (hasImpacted || !IsCurrentFlight(generation)) return;

            Vector3 start = transform.position;
            float travel = speed * Time.deltaTime;
            Vector3 nextPosition = start + moveDirection * travel;
            if (keepFlightHeight)
            {
                nextPosition.y = flightHeight;
            }

            // The end cap already extends one radius beyond its center.
            float extension = Mathf.Max(0f, forwardReach - hitCheckRadius);
            ResidueRubble.HitAlongSegment(start, nextPosition + moveDirection * extension, hitCheckRadius, damage, targetMask, propAttackToken);
            if (!IsCurrentFlight(generation)) return;
            transform.position = nextPosition;
            if (forwardReach > 0f) SweepForward(start, travel + extension, generation);
            else TryDetectHitByOverlap();
            if (hasImpacted || !IsCurrentFlight(generation)) return;

            if (Time.time >= despawnTime)
            {
                ReleaseSelf();
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            if (hasImpacted || forwardReach > 0f) return;
            TryApplyHit(other);
        }

        private void SweepForward(Vector3 start, float length, uint generation)
        {
            sweepBuffer ??= new RaycastHit[HitBufferSize];
            using var contacts = ListLease<Projectile.TargetContact>.Rent();
            Projectile.CollectTargetContacts(start + Vector3.up * hitCheckHeightOffset, hitCheckVerticalHalfHeight,
                moveDirection, length, hitCheckRadius + PlayerAttackGeometry.Padding, targetMask, true,
                ref hitBuffer, ref sweepBuffer, contacts.Items);
            foreach (var contact in contacts.Items)
            {
                Collider other = contact.Collider;
                if (!contact.Life.IsCurrent || other == null || !other.enabled || !other.gameObject.activeInHierarchy) continue;
                if (TryApplyHit(other) == HitResult.Terminated || !IsCurrentFlight(generation)) return;
            }
        }

        private void TryDetectHitByOverlap()
        {
            uint generation = launchGeneration;
            if (hasImpacted || !IsCurrentFlight(generation))
            {
                return;
            }

            float radius = Mathf.Max(.05f, Mathf.Max(hitCheckRadius, PlayerAttackGeometry.ColliderRadius(hitCollider))) + PlayerAttackGeometry.Padding;
            Vector3 hitCenter = transform.position;
            hitCenter.y += hitCheckHeightOffset;
            float halfHeight = Mathf.Max(0.05f, hitCheckVerticalHalfHeight);
            Vector3 capsuleTop = hitCenter + Vector3.up * halfHeight;
            Vector3 capsuleBottom = hitCenter - Vector3.up * halfHeight;

            var hits=EnemyHitSnapshot.Capsule(capsuleTop,capsuleBottom,
                radius,targetMask,QueryTriggerInteraction.Collide,ref hitBuffer);
            var hitData=hits;
            int hitCount=hits.Length;

            for (int i = 0; i < hitCount; i++)
            {
                if(!hitData[i].IsCurrent)continue;
                Collider collider = hitData[i].Collider;
                if (collider == null)
                {
                    continue;
                }

                HitResult result = TryApplyHit(collider);
                if (result == HitResult.Terminated || hasImpacted || !IsCurrentFlight(generation))
                {
                    break;
                }
            }
        }

        private HitResult TryApplyHit(Collider other)
        {
            uint generation = launchGeneration;
            if (other == null || hasImpacted || !IsCurrentFlight(generation))
            {
                return HitResult.Ignored;
            }

            if ((targetMask.value & (1 << other.gameObject.layer)) == 0)
            {
                return HitResult.Ignored;
            }

            if (other.TryGetComponent(out ResidueRubble rubble))
            {
                bool applied = rubble.ApplyPlayerHit(damage, propAttackToken);
                if (!IsCurrentFlight(generation)) return HitResult.Terminated;
                return applied ? HitResult.Continued : HitResult.Ignored;
            } // Remains in flight after breaking the prop.
            EnemyController enemy = other.GetComponent<EnemyController>();
            if (enemy == null)
            {
                enemy = other.GetComponentInParent<EnemyController>();
            }

            if (enemy == null || enemy.IsDead)
            {
                return HitResult.Ignored;
            }

            if (!EnemyReceivingShape.Allows(enemy, other)) return HitResult.Ignored;
            // The sweep already verified contact against the actual receiving regions
            // along its length. The point overlap check only applies to round shots.
            if (forwardReach <= 0f)
            {
                Vector3 center = transform.position + Vector3.up * hitCheckHeightOffset;
                Vector3 axis = Vector3.up * hitCheckVerticalHalfHeight;
                float radius = Mathf.Max(.05f, Mathf.Max(hitCheckRadius, PlayerAttackGeometry.ColliderRadius(hitCollider)));
                if (!EnemyReceivingShape.IntersectsCapsule(enemy, center + axis, center - axis, radius + PlayerAttackGeometry.Padding))
                    return HitResult.Ignored;
            }
            long enemyId = enemy.LogicalLife?.Id ?? (long.MinValue+unchecked((uint)enemy.GetInstanceID()));
            if (!hitEnemyIds.Add(enemyId))
            {
                return HitResult.Ignored;
            }

            bool terminates = disableOnHit || IsBossTarget(enemy);
            if (terminates) hasImpacted = true; // Reserve this hit before invoking damage and skill callbacks.
            var hitLife = new EnemyHitLife(enemy);
            Vector3 directHitPosition = new Vector3(transform.position.x, enemy.transform.position.y, transform.position.z);
            try
            {
                bool allowCallback = !needsPriorPoison || (enemy.StatusEffects != null && enemy.StatusEffects.IsPoisoned);
                float impactDamage = resolveDirectDamage != null ? resolveDirectDamage(enemy, damage) : damage;
                var impact = itemCast.Fissure?.Prepare(enemy) ?? default;
                var wick = itemCast.Wick.Prepare(enemy);
                var links = itemCast.Links;
                var directHit = itemCast.ApplyDamage(enemy, impactDamage, damageSource);
                if (!IsCurrentFlight(generation)) return HitResult.Terminated;
                skillOwner?.ApplyDirectSkillItemEffects(enemy, hitLife.Generation, impactDamage, directHitPosition, directHit, impact, wick);
                links?.ResolveResonance();
                if (!IsCurrentFlight(generation)) return HitResult.Terminated;
                onDirectPlayerHit?.Invoke(enemy, hitLife.Generation, impactDamage, directHitPosition, directHit);
                if (!IsCurrentFlight(generation)) return HitResult.Terminated;
                bool canDebuff = directHit.HitAccepted && hitLife.IsCurrent && !enemy.IsDead;
                EnemyStatusEffectController status = canDebuff ? EnsureStatusController(enemy) : null;
                if (!IsCurrentFlight(generation)) return HitResult.Terminated;
                if (canDebuff && hitLife.IsCurrent && !enemy.IsDead && debuff.applyStun)
                {
                    status?.ApplyStun(debuff.stunDuration);
                    if (!IsCurrentFlight(generation)) return HitResult.Terminated;
                }

                if (canDebuff && hitLife.IsCurrent && !enemy.IsDead && debuff.applyPoison)
                {
                    bool startedPoison = status?.ApplyPoisonCourse(debuff.poisonDuration, debuff.poisonTickInterval,
                        debuff.poisonTickDamage, damageSource.WithEffect("poison")) == true;
                    wick.Resolve(directHit, startedPoison);
                    if (!IsCurrentFlight(generation)) return HitResult.Terminated;
                }

                if (canDebuff && hitLife.IsCurrent && !enemy.IsDead && debuff.applyDamageTakenIncrease)
                {
                    status?.ApplyDamageTakenIncrease(debuff.damageTakenIncreaseRatio, debuff.damageTakenIncreaseDuration);
                    if (!IsCurrentFlight(generation)) return HitResult.Terminated;
                }

                if (directHit.HitAccepted && allowCallback && hitLife.HasNotRespawned) onEnemyHit?.Invoke(enemy, transform.position);
                if (!IsCurrentFlight(generation)) return HitResult.Terminated;
                SpawnHitEffect(transform.position);
                if (!IsCurrentFlight(generation)) return HitResult.Terminated;
                return terminates ? HitResult.Terminated : HitResult.Continued;
            }
            finally
            {
                if (terminates && IsCurrentFlight(generation)) ReleaseSelf();
            }
        }

        private bool IsCurrentFlight(uint generation) =>
            this != null && launchGeneration == generation && gameObject.activeInHierarchy;

        private static bool IsBossTarget(EnemyController enemy)
        {
            return enemy != null
                && (enemy.GetComponent<IntestineBossPattern>() != null
                    || enemy.GetComponent<LiverBossPattern>() != null
                    || enemy.GetComponent<StomachBossPattern>() != null
                    || enemy.GetComponent<LungBossPattern>() != null
                    || enemy.GetComponentInParent<MidBossArenaController>() != null);
        }

        private static EnemyStatusEffectController EnsureStatusController(EnemyController enemy)
        {
            if (enemy == null)
            {
                return null;
            }

            EnemyStatusEffectController status = enemy.StatusEffects;
            if (status == null)
            {
                status = enemy.GetComponent<EnemyStatusEffectController>();
            }

            if (status == null)
            {
                status = enemy.gameObject.AddComponent<EnemyStatusEffectController>();
            }

            status.Initialize(enemy);
            return status;
        }

        private void SpawnHitEffect(Vector3 position)
        {
            if (hitEffectPrefab == null)
            {
                return;
            }

            GameObject effect = RuntimePool.Acquire(hitEffectPrefab);
            if (effect == null)
            {
                return;
            }

            effect.transform.position = position;
            effect.transform.rotation = Quaternion.identity;
            ApplyVisualSorting(effect, visualSortingOrder);
            RuntimePool.EnsureAutoReturn(effect)?.Schedule(Mathf.Max(0.1f, hitEffectLifetime));
        }

        private static void ApplyVisualSorting(GameObject target, int baseSortingOrder)
        {
            if (target == null)
            {
                return;
            }

            SpriteRenderer[] renderers = target.GetComponentsInChildren<SpriteRenderer>(true);
            if (renderers.Length == 0)
            {
                return;
            }

            int minimumOrder = int.MaxValue;
            for (int i = 0; i < renderers.Length; i++)
            {
                if (renderers[i] != null)
                {
                    minimumOrder = Mathf.Min(minimumOrder, renderers[i].sortingOrder);
                }
            }

            if (minimumOrder == int.MaxValue)
            {
                return;
            }

            for (int i = 0; i < renderers.Length; i++)
            {
                SpriteRenderer renderer = renderers[i];
                if (renderer == null)
                {
                    continue;
                }

                int relativeOrder = Mathf.Max(0, renderer.sortingOrder - minimumOrder);
                renderer.sortingOrder = baseSortingOrder + relativeOrder;
            }
        }

        private void ReleaseSelf()
        {
            hasImpacted = true;
            if (TryGetComponent(out PooledRuntimeObject _))
            {
                RuntimePool.Release(gameObject);
                return;
            }

            Destroy(gameObject);
        }

        private void OnDisable()
        {
            unchecked { launchGeneration++; }
            hasImpacted = true;
            initialized = false;
            onEnemyHit = null;
            onDirectPlayerHit = null;
            resolveDirectDamage = null;
            ReleaseItemCast();
            hitEnemyIds.Clear();
        }
    }
}
