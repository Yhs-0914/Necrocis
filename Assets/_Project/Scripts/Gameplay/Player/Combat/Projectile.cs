using System.Collections.Generic;
using UnityEngine;

namespace Necrocis
{
    public partial class Projectile : MonoBehaviour
    {
        public enum SpawnKind
        {
            Normal = 0,
            SplitChild = 1,
            VoidCellChild = 2
        }

        private enum HitResult
        {
            Ignored,
            Continued,
            Terminated
        }

        private const int HitBufferSize = 8;
        private const int ObstacleHitBufferSize = 12;

        [SerializeField] private float speed = 15f;
        [SerializeField] private float lifeTime = 3f;
        [SerializeField] private LayerMask targetMask = ~0;
        [SerializeField] private float hitCheckRadius = 0.35f;
        [SerializeField] private float hitCheckHeightOffset = 0.75f;
        [SerializeField] private float hitCheckVerticalHalfHeight = 2.5f;

        private Vector3 moveDirection;
        private float flightHeight;
        private float damage;
        private HealthEffectSource damageSource;
        private float currentSpeed;
        private float deactivateTime;
        private bool hasImpacted = true;
        private uint launchGeneration;
        private Collider hitCollider;
        private float traveledDistance;
        private bool returning;
        private float homingRadius, homingTurnRate;
        private int maxHitCount = 1;
        private PiercingProjectileProfile piercingProfile = PiercingProjectileProfile.None;
        private SplitAttackProfile splitProfile;
        private ExplosionAttackProfile explosionProfile;
        private System.Func<uint, bool> flightIsCurrent;
        private bool resolvingHit;
        private uint resolvingHitGeneration;
        private int currentHitCount;
        private int remainingBounces;
        private bool splitTriggered;
        private bool pulseScaleGrowMode;
        private bool pulseScaleModeInitialized;
        private float pulseRangeBudget;
        private SpawnKind spawnKind = SpawnKind.Normal;
        private IProjectileItemEffects itemEffects;
        private bool HasItemEffects => itemEffects != null && itemEffects.IsAvailable;
        private Transform ownerTransform;
        private bool canSetResonanceTarget;
        private double? preciseDamage;
        private float launchRange;
        private float launchSize = 1f;
        private float returnDistance;
        private Vector3 activeBaseScale = Vector3.one;
        private int maxTargetsPerLeg;
        private float repeatDamageMultiplier;
        private bool IsBoomerang => maxTargetsPerLeg > 0;
        private bool SweepsTargets => IsBoomerang || reflectFlight;
        private Collider[] hitBuffer = new Collider[HitBufferSize];
        private RaycastHit[] obstacleHitBuffer = new RaycastHit[ObstacleHitBufferSize];
        private readonly HashSet<long> hitEnemyIds = new HashSet<long>();
        private readonly HashSet<long> outboundHitIds = new HashSet<long>();
        private int propAttackToken;
        private bool isDirectBasicShot;
        private CombatLinkItems.BasicAttack linkedAttack;
        private float nextLinkTrail;

        private Vector3 defaultLocalScale = Vector3.one;
        private bool defaultScaleCached;

        public void Launch(Vector3 direction, float damage)
        {
            Launch(direction, damage, targetMask, lifeTime * Mathf.Max(0.1f, speed), null, SpawnKind.Normal);
        }

        public void Launch(Vector3 direction, float damage, LayerMask mask)
        {
            Launch(direction, damage, mask, lifeTime * Mathf.Max(0.1f, speed), null, SpawnKind.Normal);
        }

        public void Launch(Vector3 direction, float damage, LayerMask mask, float range)
        {
            Launch(direction, damage, mask, range, null, SpawnKind.Normal);
        }

        public void Launch(Vector3 direction, float damage, LayerMask mask, float range, PlayerItemCombatEffects effects, SpawnKind kind = SpawnKind.Normal, HealthEffectSource? source = null)
            => LaunchWithItemContext(direction, damage, mask, range, effects, kind, source);

        public void LaunchWithItemContext(Vector3 direction, float damage, LayerMask mask, float range, IProjectileItemEffects effects, SpawnKind kind = SpawnKind.Normal, HealthEffectSource? source = null)
            => LaunchWithItemContext(direction, damage, mask, range, effects, kind, source, 1f);

        internal void LaunchWithItemContext(Vector3 direction, BasicAttackDamage initialDamage, LayerMask mask, float range,
            IProjectileItemEffects effects, SpawnKind kind, HealthEffectSource? source, float inheritedSize, ExplosionAttackProfile? reservedExplosion = null, float powerSize = 1f, bool auxiliary = false,
            CombatLinkItems.BasicAttack links = null)
        {
            unchecked { launchGeneration++; }
            propAttackToken = ResidueRubble.NextAttackToken();
            direction.y = 0f;
            moveDirection = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;

            damageSource = source ?? HealthEffectSource.Legacy;
            currentSpeed = Mathf.Max(0.01f, speed);
            targetMask = mask;
            itemEffects = effects;
            spawnKind = kind;
            isDirectBasicShot = kind == SpawnKind.Normal && !auxiliary;
            canSetResonanceTarget = isDirectBasicShot;
            linkedAttack = isDirectBasicShot ? links : null;
            nextLinkTrail = Time.time + .04f;
            flightHeight = transform.position.y;
            ownerTransform = PlayerController.Instance != null ? PlayerController.Instance.transform : null;

            traveledDistance = 0f;
            currentHitCount = 0;
            hitEnemyIds.Clear();
            outboundHitIds.Clear();
            hasImpacted = false;
            returning = false;
            splitTriggered = false;
            maxTargetsPerLeg = 0;
            repeatDamageMultiplier = 1f;
            launchRange = Mathf.Max(kind == SpawnKind.SplitChild ? 0f : 0.05f, range);
            pulseScaleModeInitialized = false;
            pulseRangeBudget = launchRange;

            maxHitCount = 1;
            homingRadius = homingTurnRate = 0f;
            piercingProfile = PiercingProjectileProfile.None;
            splitProfile = SplitAttackProfile.None;
            explosionProfile = default;
            if (spawnKind == SpawnKind.Normal && HasItemEffects)
            {
                if (itemEffects.HasHomingCell)
                {
                    homingRadius = itemEffects.GetHomingSearchRadius();
                    homingTurnRate = itemEffects.GetHomingTurnRate();
                }
                float damageMultiplier;
                currentSpeed = speed * itemEffects.RollUnstableCellProjectileSpeedMultiplier(out damageMultiplier);
                initialDamage = initialDamage.Scale(damageMultiplier);
                piercingProfile = itemEffects.CapturePiercingProfile();
                splitProfile = itemEffects.CaptureSplitProfile().WithPowerSize(powerSize);
                explosionProfile = reservedExplosion ?? itemEffects.CaptureExplosionProfile(false);
                maxHitCount = piercingProfile.MaxTargets;
                remainingBounces = itemEffects.GetReflectionBounceCount();
                if (itemEffects.HasRefluxOrgan)
                {
                    maxTargetsPerLeg = itemEffects.GetBoomerangMaxHitsPerPass();
                    repeatDamageMultiplier = itemEffects.GetBoomerangRepeatHitDamageMultiplier();
                    maxHitCount = int.MaxValue;
                }
            }
            else
            {
                remainingBounces = 0;
            }

            if (linkedAttack != null) currentSpeed *= linkedAttack.SpeedMultiplier;
            reflectFlight = remainingBounces > 0;
            previousWall = default;
            wallTies.Clear();
            CacheDefaultScale();
            bool normalWithItems = spawnKind == SpawnKind.Normal && HasItemEffects;
            launchSize = kind == SpawnKind.Normal
                ? powerSize * (normalWithItems ? itemEffects.GetScaleMultiplier() : 1f)
                : inheritedSize;
            transform.localScale = defaultLocalScale * launchSize;
            activeBaseScale = transform.localScale;

            damage = initialDamage.Value;
            preciseDamage = initialDamage.Precise ? initialDamage.LedgerAmount : (double?)null;
            float rangeMultiplier = normalWithItems ? itemEffects.GetRangeMultiplier() : 1f;
            float effectiveRange = launchRange * rangeMultiplier;
            returnDistance = IsBoomerang ? itemEffects.GetBoomerangReturnDistance(launchRange) * rangeMultiplier : effectiveRange;
            if (IsBoomerang) effectiveRange *= 2f;
            pulseRangeBudget = effectiveRange;
            if (spawnKind == SpawnKind.Normal && HasItemEffects && itemEffects.HasPulseBullet)
            {
                pulseScaleGrowMode = Random.value < 0.5f;
                pulseScaleModeInitialized = true;
            }

            deactivateTime = Time.time + effectiveRange / Mathf.Max(0.01f, currentSpeed);
        }

        private void OnEnable()
        {
            CacheDefaultScale();
            if (currentSpeed <= 0f)
            {
                currentSpeed = Mathf.Max(0.01f, speed);
            }

            if (deactivateTime <= Time.time)
            {
                deactivateTime = Time.time + lifeTime;
            }
        }

        private void Update()
        {
            uint generation = launchGeneration;
            if (hasImpacted || !IsCurrentFlight(generation)) return;

            if (linkedAttack != null && Time.time >= nextLinkTrail)
            {
                nextLinkTrail = Time.time + .04f;
                bool lens = linkedAttack.LensTrail(transform.position);
                if (lens || linkedAttack.CrossBoost) CombatLinkVisuals.FlightTrail(transform.position, moveDirection, lens);
            }
            float deltaTime = Time.deltaTime;
            Vector3 previousDirection = moveDirection;
            if (homingRadius > 0f && !returning) ApplyHoming(deltaTime);
            if (IsBoomerang)
                UpdateBoomerangState();

            float step = Mathf.Min(currentSpeed * deltaTime, GetRemainingRange());
            if (reflectFlight)
            {
                float liveTime = Mathf.Clamp(deactivateTime - (Time.time - deltaTime), 0f, deltaTime);
                step = Mathf.Min(step, currentSpeed * liveTime);
            }

            // Process the outbound endpoint with its own damage and hit history, even between frames.
            if (IsBoomerang && ownerTransform != null && !returning && traveledDistance + step >= returnDistance)
            {
                float toTurn = Mathf.Max(0, returnDistance - traveledDistance);
                AdvanceFlightStep(toTurn, previousDirection, generation);
                if (!IsCurrentFlight(generation)) return;
                previousDirection = moveDirection;
                BeginBoomerangReturn();
                if (flightSprite == null) TryGetComponent(out flightSprite);
                if (flightSprite != null) flightSprite.SetDirection(moveDirection);
                step = Mathf.Max(0, step - toTurn);
                if (step == 0f)
                {
                    TraverseSegment(transform.position, moveDirection, 0f, false, generation);
                    return;
                }
            }
            AdvanceFlightStep(step, previousDirection, generation);
        }

        private void AdvanceFlightStep(float step, Vector3 previousDirection, uint generation)
        {
            if (reflectFlight)
            {
                AdvanceReflectingFlight(step);
                if (!IsCurrentFlight(generation)) return;
            }
            else
            {
                if (moveDirection != previousDirection)
                {
                    if (flightSprite == null) TryGetComponent(out flightSprite);
                    if (flightSprite != null) flightSprite.SetDirection(moveDirection);
                }
                Vector3 nextPosition = transform.position + moveDirection * step;
                nextPosition.y = flightHeight;
                if (IsBoomerang)
                {
                    if (!TraverseSegment(transform.position, moveDirection, step, false, generation)) return;
                }
                else if (!MoveToContact(nextPosition, step, generation)) return;
            }

            if (spawnKind == SpawnKind.Normal && HasItemEffects && itemEffects.HasPulseBullet)
                ApplyPulseScale();

            if (returning && ownerTransform != null)
            {
                Vector3 toOwner = ownerTransform.position - transform.position;
                toOwner.y = 0f;
                if (toOwner.sqrMagnitude <= CatchRadiusSquared)
                {
                    EndFlight(generation);
                    return;
                }
            }

            if (!SweepsTargets) TryDetectHitByOverlap();
            if (!IsCurrentFlight(generation)) return;
            if (GetRemainingRange() <= ContactTolerance || (reflectFlight && Time.time >= deactivateTime))
                EndFlight(generation);
        }

        private bool IsCurrentFlight(uint generation) =>
            this != null && launchGeneration == generation && gameObject.activeInHierarchy;

        internal static void ClearTransientFlightsForRestore(PlayerItemCombatEffects owner)
        {
            if (owner == null) return;
            // The save contains inventory, not live W volleys or their split children.
            foreach (var shot in FindObjectsByType<Projectile>(FindObjectsSortMode.None))
                if (ReferenceEquals(shot.itemEffects, owner))
                    shot.EndFlight(shot.launchGeneration);
        }

        private void EndFlight(uint generation)
        {
            if (!IsCurrentFlight(generation)) return;
            hasImpacted = true;
            gameObject.SetActive(false);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!SweepsTargets) HandleHit(other);
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (collision == null)
            {
                return;
            }

            if (!SweepsTargets) HandleHit(collision.collider);
        }

        private HitResult HandleHit(Collider other)
        {
            uint generation = launchGeneration;
            if (resolvingHit && resolvingHitGeneration == generation) return HitResult.Ignored;
            bool previousResolving = resolvingHit;
            uint previousGeneration = resolvingHitGeneration;
            resolvingHit = true;
            resolvingHitGeneration = generation;
            try { return HandleHitCore(other, generation); }
            finally
            {
                resolvingHit = previousResolving;
                resolvingHitGeneration = previousGeneration;
            }
        }

        private HitResult HandleHitCore(Collider other, uint generation)
        {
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
            } // Prop hits do not consume or redirect the projectile.
            if (!TryGetEnemyController(other, out EnemyController enemy) || enemy.IsDead)
            {
                return HitResult.Ignored;
            }

            Vector3 receivingCenter=transform.position+Vector3.up*hitCheckHeightOffset;
            if(!EnemyReceivingShape.Allows(enemy,other) || !EnemyReceivingShape.IntersectsCapsule(enemy,receivingCenter+Vector3.up*hitCheckVerticalHalfHeight,receivingCenter-Vector3.up*hitCheckVerticalHalfHeight,GetScaledHitCheckRadius()))return HitResult.Ignored;
            IProjectileItemEffects effects = HasItemEffects ? itemEffects : null;
            if (IsBoomerang && hitEnemyIds.Count >= maxTargetsPerLeg) return HitResult.Ignored;
            long enemyId = EnemyHitLife.Identity(enemy);
            if (!hitEnemyIds.Add(enemyId)) return HitResult.Ignored;

            BasicAttackDamage launch = preciseDamage.HasValue ? BasicAttackDamage.FromHealthRatio(preciseDamage.Value) : (BasicAttackDamage)damage;
            var hitDamage = IsBoomerang
                ? launch.ScaleAuthored(1f + piercingProfile.ConversionDamageBonus)
                : piercingProfile.ScaleDamage(launch, currentHitCount);
            if (returning && outboundHitIds.Contains(enemyId)) hitDamage = hitDamage.ScaleAuthored(repeatDamageMultiplier);

            // Split children and explosions use the pre-link amount, just like beams.
            float sourceDamage = hitDamage.Value;
            var links = linkedAttack;
            if (links != null) hitDamage = links.ScaleHit(hitDamage, enemy);
            var itemHit = effects != null && effects.IsAvailable
                ? effects.PrepareBasicTargetHit(enemy, hitDamage, canSetResonanceTarget)
                : new ItemTargetHit(hitDamage);
            float appliedDamage = itemHit.Damage;

            currentHitCount++;
            bool terminates = currentHitCount >= maxHitCount;
            if (terminates) hasImpacted = true; // Claim the final hit before damage callbacks can reenter.
            bool emitSplit = spawnKind == SpawnKind.Normal && splitProfile.Enabled && !splitTriggered;
            if (emitSplit) splitTriggered = true;
            Vector3 splitOrigin = transform.position;
            Vector3 splitDirection = moveDirection;
            float splitRange = GetRemainingRange();
            SplitAttackProfile hitSplitProfile = splitProfile;
            var hitLife = new EnemyHitLife(enemy);
            Vector3 explosionCenter = enemy.transform.position;
            Vector3 itemImpactPosition = new Vector3(transform.position.x, enemy.transform.position.y, transform.position.z);
            var resolution = new BasicHitResolution(effects, hitLife, isDirectBasicShot);
            try
            {
                bool basicShot = spawnKind == SpawnKind.Normal;
                var directHit = enemy.TakeLinkedShot(itemHit, damageSource, basicShot, out float resolved);
                if (!IsCurrentFlight(generation)) return HitResult.Terminated;
                if (directHit.IsUnblockedHit) canSetResonanceTarget = false;
                if (!basicShot) CombatVfx.PlayProjectileImpact(transform.position, moveDirection);
                if (!IsCurrentFlight(generation)) return HitResult.Terminated;

                if (effects != null && effects.IsAvailable)
                {
                    ItemHitOrigin origin = spawnKind == SpawnKind.SplitChild ? ItemHitOrigin.SplitProjectile
                        : spawnKind == SpawnKind.VoidCellChild ? ItemHitOrigin.VoidProjectile : ItemHitOrigin.DirectAttack;
                    if (!resolution.Resolve(directHit, appliedDamage, itemImpactPosition, origin,
                            flightIsCurrent ??= IsCurrentFlight, generation, out _)) return HitResult.Terminated;

                    links?.OnHit(hitLife, itemImpactPosition, directHit, resolved);
                    if (emitSplit)
                    {
                        effects.SpawnCapturedSplitProjectiles(splitOrigin, splitDirection, sourceDamage, targetMask, splitRange, hitSplitProfile);
                        if (!IsCurrentFlight(generation)) return HitResult.Terminated;
                    }

                    if (explosionProfile.Enabled && directHit.HitAccepted)
                    {
                        ItemExplosion.Apply(explosionProfile, explosionCenter, enemy, sourceDamage, targetMask, effects,
                            flightIsCurrent ??= IsCurrentFlight, generation, propAttackToken);
                        if (!IsCurrentFlight(generation)) return HitResult.Terminated;
                    }
                }

                return terminates ? HitResult.Terminated : HitResult.Continued;
            }
            finally
            {
                if (terminates) EndFlight(generation);
            }
        }

        private void TryDetectHitByOverlap()
        {
            uint generation = launchGeneration;
            if (hasImpacted || !IsCurrentFlight(generation))
            {
                return;
            }

            float radius = GetScaledHitCheckRadius();
            Vector3 hitCenter = transform.position;
            hitCenter.y += hitCheckHeightOffset;
            float halfHeight = Mathf.Max(0.05f, hitCheckVerticalHalfHeight);
            Vector3 capsuleTop = hitCenter + Vector3.up * halfHeight;
            Vector3 capsuleBottom = hitCenter - Vector3.up * halfHeight;

            var hits=EnemyHitSnapshot.Capsule(capsuleTop,capsuleBottom,
                radius,targetMask,QueryTriggerInteraction.Collide,ref hitBuffer);
            var hitData=hits;
            int count=hits.Length;

            for (int i = 0; i < count; i++)
            {
                if(!hitData[i].IsCurrent)continue;
                Collider collider = hitData[i].Collider;
                if (collider == null)
                {
                    continue;
                }

                HitResult result = HandleHit(collider);
                if (result == HitResult.Terminated || hasImpacted || !IsCurrentFlight(generation))
                {
                    break;
                }
            }
        }

        private void ApplyHoming(float deltaTime)
        {
            var enemy = HomingTargeting.Nearest(transform.position, moveDirection, homingRadius, -1f,
                ownerTransform, transform, hitEnemyIds);
            if (enemy == null) return;
            Vector3 desired = enemy.transform.position - transform.position;
            // Rotate in the flight plane even when the enemy is immediately behind the projectile.
            float turn = Mathf.DeltaAngle(Mathf.Atan2(moveDirection.x, moveDirection.z) * Mathf.Rad2Deg,
                Mathf.Atan2(desired.x, desired.z) * Mathf.Rad2Deg);
            moveDirection = Quaternion.AngleAxis(turn * Mathf.Clamp01(homingTurnRate * deltaTime), Vector3.up) * moveDirection;
            moveDirection.Normalize();
        }

        private void UpdateBoomerangState()
        {
            if (!IsBoomerang || ownerTransform == null)
            {
                return;
            }

            if (returning || traveledDistance >= returnDistance) BeginBoomerangReturn();
        }

        private void BeginBoomerangReturn()
        {
            if (!returning)
            {
                outboundHitIds.UnionWith(hitEnemyIds);
                hitEnemyIds.Clear();
                returning = true;
            }
            Vector3 toOwner = ownerTransform.position - transform.position;
            toOwner.y = 0f;
            if (toOwner.sqrMagnitude > 0.0001f)
            {
                moveDirection = toOwner.normalized;
            }
        }

        internal static bool IsObstacleCollider(Collider obstacle, Transform projectile, Transform owner)
        {
            if (obstacle == null || !obstacle.enabled || obstacle.isTrigger)
            {
                return false;
            }

            Transform obstacleTransform = obstacle.transform;
            if (projectile != null && (obstacleTransform == projectile || obstacleTransform.IsChildOf(projectile)))
            {
                return false;
            }

            if (owner != null && (obstacleTransform == owner || obstacleTransform.IsChildOf(owner)))
            {
                return false;
            }

            if (TryGetEnemyController(obstacle, out _))
            {
                return false;
            }

            return true;
        }

        private void ApplyPulseScale()
        {
            if (!pulseScaleModeInitialized)
            {
                pulseScaleGrowMode = Random.value < 0.5f;
                pulseScaleModeInitialized = true;
            }

            float progress = Mathf.Clamp01(traveledDistance / Mathf.Max(0.05f, pulseRangeBudget));
            // Faster early growth/shrink so the effect is more visible right after firing.
            float acceleratedProgress = 1f - Mathf.Pow(1f - progress, 2.2f);
            float startScale = 1f;
            float endScale = pulseScaleGrowMode
                ? itemEffects.GetPulseAmplitude()
                : itemEffects.GetPulseFrequency();

            float scaleRatio = Mathf.Lerp(startScale, endScale, acceleratedProgress);
            transform.localScale = activeBaseScale * scaleRatio;
        }

        private float GetScaledHitCheckRadius()
        {
            float defaultSize = Mathf.Max(
                0.0001f,
                Mathf.Max(
                    Mathf.Abs(defaultLocalScale.x),
                    Mathf.Max(Mathf.Abs(defaultLocalScale.y), Mathf.Abs(defaultLocalScale.z))));
            float currentSize = Mathf.Max(
                Mathf.Abs(transform.localScale.x),
                Mathf.Max(Mathf.Abs(transform.localScale.y), Mathf.Abs(transform.localScale.z)));
            float scaleRatio = Mathf.Max(0.05f, currentSize / defaultSize);
            float bodyRadius = Mathf.Max(hitCheckRadius * scaleRatio, PlayerAttackGeometry.ColliderRadius(hitCollider));
            return Mathf.Max(.05f * launchSize, bodyRadius) + PlayerAttackGeometry.Padding * launchSize;
        }

        private float GetRemainingRange() => Mathf.Max(0f, pulseRangeBudget - traveledDistance);

        private static bool TryGetEnemyController(Component source, out EnemyController enemy)
        {
            if (source != null)
            {
                Transform current = source.transform;
                while (current != null)
                {
                    if (current.TryGetComponent(out enemy))
                    {
                        return true;
                    }

                    current = current.parent;
                }
            }

            enemy = null;
            return false;
        }

        private void CacheDefaultScale()
        {
            if (hitCollider == null) hitCollider = GetComponent<Collider>();
            if (defaultScaleCached)
            {
                return;
            }

            defaultLocalScale = transform.localScale;
            defaultScaleCached = true;
        }

        private void OnDisable()
        {
            linkedAttack = null;
            unchecked { launchGeneration++; }
            hasImpacted = true;
            if (defaultScaleCached)
            {
                transform.localScale = defaultLocalScale;
            }

            hitEnemyIds.Clear();
            itemEffects = null;
            piercingProfile = PiercingProjectileProfile.None;
            splitProfile = SplitAttackProfile.None;
            outboundHitIds.Clear();
            returning = false;
            splitTriggered = false;
            maxTargetsPerLeg = 0;
            repeatDamageMultiplier = 1f;
            pulseScaleModeInitialized = false;
            pulseRangeBudget = 0f;
            currentHitCount = 0;
            remainingBounces = 0;
            reflectFlight = false;
            homingRadius = homingTurnRate = 0f;
            previousWall = default;
            wallTies.Clear();
            launchRange = 0f;
            activeBaseScale = defaultLocalScale;
            currentSpeed = Mathf.Max(0.01f, speed);
        }
    }

}
