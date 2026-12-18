using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Necrocis
{
    /// <summary>
    /// Basic player attack controller.
    /// Q = melee, W = ranged.
    /// </summary>
    public partial class PlayerAttack : MonoBehaviour, IBasicAttackDisplayReadModel
    {
        private const string MeleeSlashPoolName = "PlayerAttack.MeleeSlash";
        private static readonly System.Func<GameObject> CreateMeleeSlashFunc = BasicMeleeSlashVisual.CreateObject;
        private const string BeamVisualPoolName = "PlayerAttack.BeamVisual";
        private static readonly System.Func<GameObject> CreateBeamVisualFunc = CreateBeamVisualObject;

        [Header("Melee Attack (Q)")]
        [SerializeField] private float meleeAttackDamage = 20f;
        [SerializeField] private Vector3 meleeAttackBoxSize = new Vector3(3f, 3f, 3f);
        [SerializeField] private float meleeAttackOffset = 2f;
        [SerializeField] private LayerMask meleeTargetMask = ~0;
        [SerializeField, Min(1)] private int meleeOverlapBufferSize = 24;

        [Header("Ranged Attack")]
        [SerializeField] private Transform firePoint;
        [SerializeField] private Transform projectileSpawnPoint;
        [SerializeField] private float projectileSpawnOffset = 0.65f;
        [SerializeField] private float projectileSpawnHeight = 1f;
        [SerializeField] private float projectileSpawnExtraHeight = 2f;
        [SerializeField] private float projectileRange = 8f;
        [SerializeField] private float rangedAttackDamage = 10f;
        [SerializeField] private LayerMask rangedTargetMask = ~0;

        [Header("Beam")]
        [SerializeField, Min(1)] private int beamOverlapBufferSize = 48;
        [SerializeField] private float beamVerticalHalfHeight = 2.5f;
        [SerializeField] private float beamHeightOffset = -0.3f;
        [SerializeField] private float beamVisualDuration = 0.1f;
        [SerializeField] private string beamTextureResourcePath = "ItemEffects/beam_organ_beam";

        [Header("Shared")]
        [SerializeField] private float meleeCooldown  = 0.55f;
        [SerializeField] private float attackCooldown = 0.75f;
        [SerializeField, Min(0f)] private float cellProliferationDelay = 0.5f;
        [SerializeField] private bool enableDebugLogs;

        [Header("Attack Visuals")]
        [SerializeField] private string meleeSlashSpriteResourcePath = "AttackVisuals/basic_melee_slash";
        [SerializeField] private float meleeSlashLifetime = 0.18f;
        [SerializeField] private float meleeSlashScale = 0.95f;
        [SerializeField] private float meleeSlashHeightOffset = 2f;
        [SerializeField] private int meleeSlashSortingOrder = 5050;

        private PlayerController playerController;
        private IBasicAttackItemEffects itemEffects;
        private bool HasItemEffects => itemEffects != null && itemEffects.IsAvailable;
        private double lastAttackTime = double.NegativeInfinity;
        private double lastMeleeTime = double.NegativeInfinity;
        private Collider[] meleeOverlapResults;
        private Collider[] beamOverlapResults;
        private Sprite meleeSlashSprite;
        private bool meleeSlashSpriteLoadAttempted;
        private Texture2D beamTexture;
        private Material beamMaterial;
        private bool beamTextureLoadAttempted;
        private uint volleyReservationVersion;
        private System.Func<uint, bool> volleyIsCurrent;

        internal void CancelReservedVolleys()
        {
            unchecked { volleyReservationVersion++; }
            StopSustainedBeam(requireRelease: true);
        }

        private void OnEnable() => SceneManager.activeSceneChanged += OnAttackSceneChanged;

        private void OnAttackSceneChanged(Scene previous, Scene next) => CancelReservedVolleys();

        private void OnDisable()
        {
            SceneManager.activeSceneChanged -= OnAttackSceneChanged;
            CancelReservedVolleys();
        }

        private void Awake()
        {
            playerController = GetComponent<PlayerController>();
            if (playerController == null)
            {
                playerController = GetComponentInParent<PlayerController>();
            }

            if (playerController == null)
            {
                Debug.LogError("[PlayerAttack] PlayerController not found.");
            }

            itemEffects = GetComponent<IBasicAttackItemEffects>();

            if (meleeTargetMask.value == 0)
            {
                meleeTargetMask = ~0;
                Debug.LogWarning("[PlayerAttack] meleeTargetMask was Nothing. Fallback to Everything.");
            }

            if (rangedTargetMask.value == 0)
            {
                rangedTargetMask = ~0;
                Debug.LogWarning("[PlayerAttack] rangedTargetMask was Nothing. Fallback to Everything.");
            }

            EnsureMeleeOverlapBuffer();
            EnsureBeamOverlapBuffer();
            ResolveRootFirePoint();
        }

        internal void BindRuntime(PlayerController owner, IBasicAttackItemEffects effects)
        {
            playerController = owner;
            itemEffects = effects;
        }

        private void Update()
        {
            HandleAttackInput();
        }

        private void HandleAttackInput()
        {
            if (Time.timeScale <= Mathf.Epsilon)
            {
                StopSustainedBeam(requireRelease: true);
                return;
            }

            InputManager input = InputManager.Instance;
            if (input == null || !input.Gameplay.CanReadGameplay)
            {
                StopSustainedBeam(requireRelease: true);
                return;
            }

            if (playerController == null || playerController.IsDead || playerController.IsBossDisplaced || playerController.MovementExecutions.BlocksOrdinaryInput)
            {
                StopSustainedBeam(requireRelease: true);
                return;
            }

            PlayerStats stats = playerController.Stats;
            if (stats == null || stats.IsDead)
            {
                StopSustainedBeam(requireRelease: true);
                return;
            }

            bool rangedHeld = input.RangedAttackAction.IsPressed();
            bool meleePressed = input.MeleeAttackAction.WasPressedThisFrame();
            bool rangedPressed = input.RangedAttackAction.WasPressedThisFrame();
            if (HasItemEffects && (meleePressed || rangedPressed || (rangedHeld && itemEffects.HasBeamOrgan)))
            {
                uint session = volleyReservationVersion;
                itemEffects.SettleRecoveryBeforeAttack();
                if (!IsCurrentVolley(session) || playerController.IsDead || stats.IsDead) return;
            }
            if (!rangedHeld) sustainedNeedsRelease = false;
            if (!rangedHeld || !HasItemEffects || !itemEffects.HasBeamOrgan) StopSustainedBeam();
            if (sustainedBeamActive && sustainedSceneHandle != SceneManager.GetActiveScene().handle)
                StopSustainedBeam(requireRelease: true);

            float effectiveAttackCooldown = PlayerCombatCalculator.GetBasicAttackCooldown(attackCooldown, stats);
            if (HasItemEffects)
            {
                effectiveAttackCooldown *= itemEffects.GetAttackCooldownMultiplier();
            }
            bool canAttack = Time.timeAsDouble + .000001 >= lastAttackTime + effectiveAttackCooldown;

            if (input.DebugLevelUpAction.WasPressedThisFrame())
            {
                StopSustainedBeam(requireRelease: true);
                LevelUpManager.DebugLevelUp();
                return;
            }

            if (meleePressed
                && Time.timeAsDouble + .000001 >= lastMeleeTime + GetMeleeCooldown(stats, HasItemEffects ? itemEffects : null))
            {
                StopSustainedBeam();
                lastMeleeTime = Time.timeAsDouble;
                MeleeAttack();
                return;
            }

            if (HasItemEffects && itemEffects.HasBeamOrgan && rangedHeld && !sustainedNeedsRelease)
            {
                TickSustainedBeam(Time.timeAsDouble, effectiveAttackCooldown);
                return;
            }

            if (rangedPressed && !(HasItemEffects && itemEffects.HasBeamOrgan))
            {
                if (!canAttack)
                {
                    return;
                }

                lastAttackTime = Time.timeAsDouble;
                RangedAttack();
            }
        }

        private Vector3 GetAttackDirection()
        {
            PlayerController controller = playerController != null ? playerController : PlayerController.Instance;
            if (controller == null)
            {
                return Vector3.forward;
            }

            Vector3 direction = controller.GetLogicalFacingDirection();
            direction.y = 0f;
            return direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
        }

        private float GetMeleeCooldown(PlayerStats stats, IBasicAttackItemEffects effects)
            => PlayerCombatCalculator.GetBasicAttackCooldown(meleeCooldown, stats) * (effects?.GetAttackCooldownMultiplier(true) ?? 1f);

        private (float offset, Vector3 halfExtents, float slashScale, float baseReach) GetMeleeArea(PlayerStats stats, Sprite slashSprite)
        {
            float multiplier = HasItemEffects ? itemEffects.GetMeleeRangeMultiplier() : 1f;
            float offset = PlayerCombatCalculator.GetBasicAttackRange(meleeAttackOffset, stats);
            float width = PlayerCombatCalculator.GetBasicAttackRange(meleeAttackBoxSize.x, stats);
            float depth = PlayerCombatCalculator.GetBasicAttackRange(meleeAttackBoxSize.z, stats);
            float slashSize = GetMeleeSlashTargetWorldSize(width, depth);
            if (slashSprite != null) width = depth = slashSize;
            float padding = PlayerAttackGeometry.Padding;
            var halfExtents = new Vector3((width * .5f + padding) * multiplier, 10f,
                (depth * .5f + padding) * multiplier);
            return (offset * multiplier, halfExtents, GetMeleeSlashWorldScale(slashSprite, slashSize) * multiplier, offset + depth * .5f);
        }

        private void MeleeAttack()
        {
            uint volley = volleyReservationVersion;
            HealthEffectSource source = playerController.GetHealthEffectSource("basic/melee");
            PlayerStats stats = playerController.Stats;
            playerController?.PlayAttackAnimation(true);
            AudioManager.Instance?.PlayPlayerSfx(PlayerSoundId.MeleeAttack);
            Vector3 direction = GetAttackDirection();
            Sprite slashSprite = GetMeleeSlashSprite();
            var links = GetComponent<CombatLinkItems>()?.BeginBasic(false, direction, meleeTargetMask);
            var area = GetMeleeArea(stats, slashSprite);
            if (links != null)
            {
                area.offset *= links.RangeMultiplier;
                area.halfExtents.x *= links.RangeMultiplier;
                area.halfExtents.z *= links.RangeMultiplier;
                area.slashScale *= links.RangeMultiplier;
            }
            Vector3 attackOrigin = transform.position;
            Vector3 boxCenter = attackOrigin + direction * area.offset;
            Quaternion rotation = Quaternion.LookRotation(direction);
            float damageMultiplier = HasItemEffects ? itemEffects.GetOutgoingBasicDamageMultiplier() : 1f;
            float unstableMultiplier = HasItemEffects ? itemEffects.GetUnstableCoreMultiplierAt(Time.timeAsDouble) : 1f;
            float baseDamage = PlayerCombatCalculator.GetBasicAttackDamage(stats, meleeAttackDamage);
            BasicAttackDamage damage = HasItemEffects ? itemEffects.CaptureBasicDamage(baseDamage, out _) : (BasicAttackDamage)baseDamage;
            var finalDamage = damage.Scale(damageMultiplier).Scale(unstableMultiplier);
            links?.ReleaseWave(finalDamage.Value);
            if (!IsCurrentVolley(volley) || playerController.IsDead) return;
            itemEffects?.NotifyBasicAttackPerformed(finalDamage.Value, meleeTargetMask, area.baseReach, direction);
            if (!IsCurrentVolley(volley) || playerController.IsDead) return;
            SpawnMeleeSlashVisual(boxCenter, direction, slashSprite, area.slashScale);

            EnsureMeleeOverlapBuffer();
            bool canSwitchTarget = true;
            var coagulumCast = itemEffects?.BeginSlowCoagulumCast() ?? default;
            bool extendedBleed = false;
            var meleeHitEnemies=new HashSet<EnemyController>();
            int propAttackToken = ResidueRubble.NextAttackToken();
            var hits=EnemyHitSnapshot.Box(boxCenter, area.halfExtents,
                rotation,meleeTargetMask,QueryTriggerInteraction.Collide,ref meleeOverlapResults);
            var hitData=hits;
            int hitCount=hits.Length;

            for (int i = 0; i < hitCount; i++)
            {
                if(!hitData[i].IsCurrent)continue;
                Collider hitCollider = hitData[i].Collider;
                if (hitCollider == null)
                {
                    continue;
                }

                if (hitCollider.TryGetComponent(out ResidueRubble rubble))
                { rubble.ApplyPlayerHit(finalDamage.Value, propAttackToken); continue; }
                EnemyController enemy = hitData[i].Enemy;
                if (enemy == null || enemy.IsDead || !PlayerAttackGeometry.InPaddedBox(boxCenter, area.halfExtents, rotation, enemy) || !meleeHitEnemies.Add(enemy))
                {
                    continue;
                }

                var linkedDamage = links?.ScaleHit(finalDamage) ?? finalDamage;
                var itemHit = HasItemEffects ? itemEffects.PrepareBasicTargetHit(enemy, linkedDamage, canSwitchTarget) : new ItemTargetHit(linkedDamage);
                float appliedDamage = itemHit.Damage;
                var hitLife = new EnemyHitLife(enemy);
                Vector3 hitPosition = enemy.transform.position;
                var resolution = new BasicHitResolution(itemEffects, hitLife, true, extendedBleed ? default : coagulumCast);
                var directHit = enemy.TakeItemHit(itemHit, source);
                if (directHit.IsUnblockedHit) canSwitchTarget = false;
                if (!resolution.Resolve(directHit, appliedDamage, hitPosition, ItemHitOrigin.DirectAttack,
                        volleyIsCurrent ??= IsCurrentVolley, volley, out bool extended)) return;
                extendedBleed |= extended;
                links?.OnHit(hitLife, hitPosition, directHit);
                if (!IsCurrentVolley(volley)) return;
            }
        }

        private void SpawnMeleeSlashVisual(Vector3 center, Vector3 direction, Sprite sprite, float worldScale)
        {
            if (sprite == null) return;
            GameObject pooledVisual = RuntimePool.Acquire(MeleeSlashPoolName, CreateMeleeSlashFunc);
            if (pooledVisual == null) return;
            pooledVisual.GetComponent<BasicMeleeSlashVisual>().Show(this, sprite,
                new Vector3(center.x, transform.position.y + meleeSlashHeightOffset, center.z),
                GetScreenAlignedRotation(direction), worldScale,
                meleeSlashSortingOrder, Mathf.Max(0.02f, meleeSlashLifetime));
        }

        private Sprite GetMeleeSlashSprite()
        {
            if (meleeSlashSpriteLoadAttempted)
            {
                return meleeSlashSprite;
            }

            meleeSlashSpriteLoadAttempted = true;
            if (string.IsNullOrWhiteSpace(meleeSlashSpriteResourcePath))
            {
                return null;
            }

            meleeSlashSprite = TextureSpriteCache.LoadResourceSprite(meleeSlashSpriteResourcePath);
            if (meleeSlashSprite == null)
            {
                Debug.LogWarning($"[PlayerAttack] Resources/{meleeSlashSpriteResourcePath} sprite not found.");
            }

            return meleeSlashSprite;
        }

        private float GetMeleeSlashTargetWorldSize(float effectiveWidth, float effectiveDepth)
        {
            return Mathf.Max(0.1f, Mathf.Max(effectiveWidth, effectiveDepth) * meleeSlashScale);
        }

        private float GetMeleeSlashWorldScale(Sprite sprite, float targetWorldSize)
        {
            if (sprite == null)
            {
                return Mathf.Max(0.05f, meleeSlashScale);
            }

            float spriteWorldSize = Mathf.Max(sprite.bounds.size.x, sprite.bounds.size.y);
            if (spriteWorldSize <= 0.0001f)
            {
                return Mathf.Max(0.05f, meleeSlashScale);
            }

            return Mathf.Max(0.05f, targetWorldSize / spriteWorldSize);
        }

        private static Quaternion GetScreenAlignedRotation(Vector3 worldDirection)
        {
            worldDirection.y = 0f;
            if (worldDirection.sqrMagnitude <= 0.0001f)
            {
                worldDirection = Vector3.forward;
            }

            Camera activeCamera = DontStarveCamera.GetActiveCamera();
            if (activeCamera == null)
            {
                float fallbackAngle = Mathf.Atan2(worldDirection.z, worldDirection.x) * Mathf.Rad2Deg;
                return Quaternion.Euler(90f, 0f, fallbackAngle);
            }

            Vector3 projectedDirection = Vector3.ProjectOnPlane(worldDirection.normalized, activeCamera.transform.forward);
            if (projectedDirection.sqrMagnitude <= 0.0001f)
            {
                return activeCamera.transform.rotation;
            }

            projectedDirection.Normalize();
            float x = Vector3.Dot(projectedDirection, activeCamera.transform.right);
            float y = Vector3.Dot(projectedDirection, activeCamera.transform.up);
            float rollAngle = Mathf.Atan2(y, x) * Mathf.Rad2Deg;
            return activeCamera.transform.rotation * Quaternion.AngleAxis(rollAngle, Vector3.forward);
        }


        private void EnsureMeleeOverlapBuffer()
        {
            int size = Mathf.Max(1, meleeOverlapBufferSize);
            if (meleeOverlapResults == null || meleeOverlapResults.Length < size)
            {
                meleeOverlapResults = new Collider[size];
            }
        }

        private void EnsureBeamOverlapBuffer()
        {
            int size = Mathf.Max(1, beamOverlapBufferSize);
            if (HasItemEffects)
            {
                size = Mathf.Max(size, itemEffects.BeamHitBufferSize);
            }

            if (beamOverlapResults == null || beamOverlapResults.Length < size)
            {
                beamOverlapResults = new Collider[size];
            }
        }

        private void RangedAttack()
            => PerformRangedAttack(true, Time.timeAsDouble);

        private void PerformRangedAttack(bool notifyBasicAttack, double attackTime)
        {
            uint volley = volleyReservationVersion;
            bool firesBeam = HasItemEffects && itemEffects.HasBeamOrgan;
            var repeat = RollProliferation(firesBeam);
            if (notifyBasicAttack)
            {
                lastBasicAttackEventTime = attackTime;
                if (!renderingSustainedPulse) playerController?.PlayAttackAnimation(false);
                AudioManager.Instance?.PlayPlayerSfx(PlayerSoundId.RangedAttack);
            }

            Vector3 direction = GetAttackDirection();
            PlayerStats stats = playerController.Stats;
            float flatDamageBonus = 0f;
            float baseDamage = PlayerCombatCalculator.GetBasicAttackDamage(stats, rangedAttackDamage);
            BasicAttackDamage damage = HasItemEffects ? itemEffects.CaptureBasicDamageAt(baseDamage, attackTime, out flatDamageBonus) : (BasicAttackDamage)baseDamage;
            float accuracyOffset = RollAccuracyOffset();
            var explosion = CaptureExplosion(firesBeam);
            float unstableMultiplier = 1f;
            if (HasItemEffects)
            {
                damage = damage.Scale(itemEffects.GetOutgoingBasicDamageMultiplier());
                damage = explosion.ScaleDirect(damage);
                unstableMultiplier = itemEffects.GetUnstableCoreMultiplierAt(attackTime);
                damage = damage.Scale(unstableMultiplier);
            }
            float effectiveProjectileRange = PlayerCombatCalculator.GetBasicAttackRange(projectileRange, stats);
            // Share the volley scale before per-projectile damage and beam tick coefficients.
            var powerSize = new RangedPowerSize(((stats != null ? stats.AttackPower : rangedAttackDamage) + flatDamageBonus) * unstableMultiplier);
            var beamProfile = firesBeam ? itemEffects.CaptureBeamProfile().WithPowerSize(powerSize) : default;
            if (renderingSustainedPulse) sustainedPowerWidth = powerSize.Beam;
            float beamRange = firesBeam ? effectiveProjectileRange * itemEffects.GetRangeMultiplier() : 0f;
            var links = renderingSustainedPulse ? sustainedLinks : null;
            if (notifyBasicAttack)
            {
                links = GetComponent<CombatLinkItems>()?.BeginBasic(true, direction, rangedTargetMask);
                if (renderingSustainedPulse) sustainedLinks = links;
                links?.ReleaseWave(damage.Value);
                if (!IsCurrentVolley(volley) || playerController.IsDead) return;
                itemEffects?.NotifyBasicAttackPerformedAt(damage.Value, rangedTargetMask, effectiveProjectileRange, direction, attackTime);
            }

            if (!IsCurrentVolley(volley) || playerController.IsDead) return;
            var muzzleBody = firesBeam ? null : playerController.AuthoredSpriteRenderer;
            Vector3? forwardOrigin = RangedMuzzleSockets.TryGetWorldPosition(muzzleBody, out var socket)
                ? socket : (Vector3?)null;
            if (!firesBeam) CombatVfx.PlayRangedMuzzle(forwardOrigin ?? GetConfiguredSpawnPosition(direction), direction, muzzleBody);

            if (firesBeam)
            {
                FireBeamVolleyWithProfile(
                    direction,
                    beamProfile.ScaleDamage(damage),
                    beamRange,
                    repeat, playerController.GetHealthEffectSource("basic/beam"), beamProfile, explosion, accuracyOffset, CurrentBeamMuzzle(), links: links);
                return;
            }

            Vector3? localMuzzle = repeat.Enabled && forwardOrigin.HasValue
                ? transform.InverseTransformPoint(forwardOrigin.Value) : (Vector3?)null;
            FireProjectileVolleyFromSource(direction, damage, effectiveProjectileRange,
                playerController.GetHealthEffectSource("basic/ranged"), forwardOrigin, explosion, accuracyOffset, powerSize.Projectile, links: links);
            if (repeat.Enabled && IsCurrentVolley(volley))
                StartCoroutine(FireCellProliferationVolleyDelayed(direction, repeat.Scale(damage), effectiveProjectileRange,
                    localMuzzle, explosion, repeat.Source, powerSize.Projectile));
            if (enableDebugLogs)
            {
                Debug.Log($"[PlayerAttack] Fired ranged attack toward {direction}");
            }
        }

        private void FireProjectileVolleyFromSource(Vector3 direction, BasicAttackDamage damage, float range,
            HealthEffectSource source, Vector3? forwardOrigin, ExplosionAttackProfile explosion, float accuracyOffset, float powerSize, bool auxiliary = false,
            CombatLinkItems.BasicAttack links = null)
        {
            int projectileCount = HasItemEffects ? itemEffects.GetForwardProjectileCount() : 1;
            float spread = HasItemEffects ? itemEffects.GetSpreadAngleForCount(projectileCount) : 0f;
            Vector3 firingDirection = Quaternion.Euler(0f, accuracyOffset, 0f) * direction;
            float forwardDamageMultiplier = HasItemEffects
                ? itemEffects.GetForwardProjectileDamageMultiplier(projectileCount)
                : 1f;
            var forwardDamage = damage.Scale(forwardDamageMultiplier);

            if (projectileCount <= 1)
            {
                SpawnProjectileFromSource(firingDirection, forwardDamage, range, Projectile.SpawnKind.Normal, source, forwardOrigin, explosion, powerSize, auxiliary, links);
            }
            else
            {
                float center = (projectileCount - 1) * 0.5f;
                for (int i = 0; i < projectileCount; i++)
                {
                    float offset = (i - center) * spread;
                    Vector3 shotDirection = Quaternion.Euler(0f, offset, 0f) * firingDirection;
                    SpawnProjectileFromSource(shotDirection, forwardDamage, range, Projectile.SpawnKind.Normal, source, forwardOrigin, explosion, powerSize, auxiliary, links);
                }
            }

            if (HasItemEffects && itemEffects.HasLaryngealNerve)
            {
                Vector3 rearDirection = -direction;
                Vector3 rearOrigin = GetConfiguredSpawnPosition(rearDirection);
                if (forwardOrigin.HasValue) rearOrigin.y = forwardOrigin.Value.y;
                SpawnProjectileFromSource(
                    rearDirection,
                    damage.ScaleAuthored(itemEffects.GetBackShotDamageMultiplier()),
                    range,
                    Projectile.SpawnKind.Normal, itemEffects.GetItemHealthEffectSource(PlayerItemIds.LaryngealNerveId, "projectile").WithEffect(source.EffectId), rearOrigin, explosion, powerSize, auxiliary: true);
            }
        }

        private float RollAccuracyOffset()
        {
            float limit = HasItemEffects ? itemEffects.GetAccuracyPenaltyAngle() : 0f;
            return limit > 0f ? Random.Range(-limit, limit) : 0f;
        }

        private Vector3 ResolveBeamAxis(Vector3 facing, float range, float accuracyOffset, Vector3? mouth)
        {
            if (HasItemEffects && itemEffects.TryGetGuidedBeamDirection(mouth ?? BeamOrigin(), facing, range, out var aim))
                return aim;
            return Quaternion.Euler(0f, accuracyOffset, 0f) * facing;
        }

        private ExplosionAttackProfile CaptureExplosion(bool beam) =>
            HasItemEffects ? itemEffects.CaptureExplosionProfile(beam) : default;

        private BeamAttackProfile CaptureBeamProfile()
            => HasItemEffects ? itemEffects.CaptureBeamProfile() : new BeamAttackProfile(int.MaxValue, .8m);

        private void FireBeamVolleyWithProfile(Vector3 facing, BasicAttackDamage damage, float range, ProliferationRoll repeat,
            HealthEffectSource source, BeamAttackProfile profile, ExplosionAttackProfile explosion, float accuracyOffset, Vector3? mouth, bool rollDamage = true, bool auxiliary = false,
            CombatLinkItems.BasicAttack links = null)
        {
            uint volley = volleyReservationVersion;
            Vector3? localMouth = repeat.Enabled && mouth.HasValue ? transform.InverseTransformPoint(mouth.Value) : (Vector3?)null;
            var volleyDamage = damage;
            if (HasItemEffects && rollDamage)
            {
                itemEffects.RollUnstableCellProjectileSpeedMultiplier(out float beamRollDamage);
                volleyDamage = volleyDamage.ScaleAuthored(beamRollDamage);
            }
            int beamCount = HasItemEffects ? itemEffects.GetForwardProjectileCount() : 1;
            float spread = HasItemEffects ? itemEffects.GetSpreadAngleForCount(beamCount) : 0f;
            Vector3 firingDirection = ResolveBeamAxis(facing, range, accuracyOffset, mouth);
            Vector3 rearDirection = RearBeamDirection(facing, firingDirection);
            if (renderingSustainedPulse)
                sustainedAccuracyAngle = accuracyOffset;
            float forwardDamageMultiplier = HasItemEffects
                ? itemEffects.GetForwardProjectileDamageMultiplier(beamCount)
                : 1f;
            var forwardDamage = volleyDamage.ScaleAuthored(forwardDamageMultiplier);

            if (beamCount <= 1)
            {
                FireLinkedBeam(firingDirection, forwardDamage, range, source, profile, explosion, mouth, auxiliary, links);
            }
            else
            {
                float center = (beamCount - 1) * 0.5f;
                for (int i = 0; i < beamCount; i++)
                {
                    if (!IsCurrentVolley(volley)) return;
                    float offset = (i - center) * spread;
                    Vector3 beamDirection = Quaternion.Euler(0f, offset, 0f) * firingDirection;
                    FireLinkedBeam(beamDirection, forwardDamage, range, source, profile, explosion, mouth, auxiliary, links);
                }
            }

            if (!IsCurrentVolley(volley)) return;
            if (HasItemEffects && itemEffects.HasLaryngealNerve)
            {
                FireBeamWithProfile(
                    rearDirection,
                    volleyDamage.ScaleAuthored(itemEffects.GetBackShotDamageMultiplier()),
                    range, itemEffects.GetItemHealthEffectSource(PlayerItemIds.LaryngealNerveId, "beam").WithEffect(source.EffectId), profile, explosion, auxiliary: true);
            }
            if (repeat.Enabled && IsCurrentVolley(volley))
            {
                StartCoroutine(FireReservedBeamVolley(facing, repeat.Scale(volleyDamage), range, repeat.Source,
                    profile, explosion, localMouth));
            }
        }

        private bool IsCurrentVolley(uint version) =>
            this != null && isActiveAndEnabled && version == volleyReservationVersion;

        private bool CanFireReservedVolley(uint version, int sceneHandle) =>
            IsCurrentVolley(version) && sceneHandle == SceneManager.GetActiveScene().handle
            && playerController != null && !playerController.IsDead;

        private Vector3 GetConfiguredSpawnPosition(Vector3 forward)
        {
            var origin = firePoint != null ? firePoint.position : transform.position;
            return origin + forward * projectileSpawnOffset + Vector3.up * (projectileSpawnHeight + projectileSpawnExtraHeight);
        }

        private void SpawnProjectileFromSource(Vector3 direction, BasicAttackDamage damage, float range, Projectile.SpawnKind spawnKind,
            HealthEffectSource source, Vector3? origin, ExplosionAttackProfile explosion, float powerSize, bool auxiliary,
            CombatLinkItems.BasicAttack links = null)
        {
            PlayerProjectilePool pooler = ResolveObjectPooler();
            if (pooler == null)
            {
                Debug.LogWarning("[PlayerAttack] PlayerProjectilePool.Instance is null");
                return;
            }

            GameObject projectile = pooler.GetPooledObject();
            if (projectile == null)
            {
                LogPoolUnavailableReason(pooler);
                return;
            }

            Vector3 forward = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
            projectile.transform.position = origin ?? GetConfiguredSpawnPosition(forward);
            projectile.SetActive(true);

            Projectile proj = projectile.GetComponent<Projectile>();
            if (proj == null)
            {
                Debug.LogWarning("[PlayerAttack] Pooled projectile has no Projectile component.");
                return;
            }

            proj.LaunchWithItemContext(forward, damage, rangedTargetMask, range, itemEffects, spawnKind, source, inheritedSize: 1f, reservedExplosion: explosion, powerSize: powerSize, auxiliary: auxiliary, links: links);
            ProjectileDirectionalSprite directionalSprite = projectile.GetComponent<ProjectileDirectionalSprite>();
            if (directionalSprite == null)
            {
                directionalSprite = projectile.AddComponent<ProjectileDirectionalSprite>();
            }

            directionalSprite.SetDirection(forward);
        }

        private void FireBeam(Vector3 direction, float damage, float range)
            => FireBeamFromSource(direction, damage, range, playerController.GetHealthEffectSource("basic/beam"));

        private void FireBeamFromSource(Vector3 direction, float damage, float range, HealthEffectSource source)
            => FireBeamWithProfile(direction, damage, range, source, CaptureBeamProfile(), CaptureExplosion(true));

        private void FireBeamWithProfile(Vector3 direction, BasicAttackDamage damage, float range, HealthEffectSource source, BeamAttackProfile profile, ExplosionAttackProfile explosion, Vector3? mouth = null, bool auxiliary = false)
            => FireLinkedBeam(direction, damage, range, source, profile, explosion, mouth, auxiliary, null);

        private void FireLinkedBeam(Vector3 direction, BasicAttackDamage damage, float range, HealthEffectSource source,
            BeamAttackProfile profile, ExplosionAttackProfile explosion, Vector3? mouth, bool auxiliary, CombatLinkItems.BasicAttack links)
        {
            uint volley = volleyReservationVersion;
            EnsureBeamOverlapBuffer();
            bool canSwitchTarget = !auxiliary;
            var beamHitEnemies=new HashSet<EnemyController>();
            bool splitTriggered = false;

            Vector3 forward = direction.sqrMagnitude > 0.0001f ? direction.normalized : Vector3.forward;
            GetBeamSegment(forward, range, mouth, out Vector3 origin, out Vector3 end);
            float radius = HasItemEffects ? itemEffects.BeamRadiusForScale(profile.ProjectileScale) : .8f;
            float halfHeight = Mathf.Max(0.05f, beamVerticalHalfHeight);
            SpawnBeamVisual(origin, end, radius, profile.VisualTier);
            ResidueRubble.HitAlongSegment(origin, end, radius, damage.Value, rangedTargetMask, ResidueRubble.NextAttackToken());

            var hits=EnemyHitSnapshot.Box((origin+end)*.5f,
                new Vector3(radius,halfHeight+radius,Vector3.Distance(origin,end)*.5f+radius),Quaternion.LookRotation(forward),
                rangedTargetMask,QueryTriggerInteraction.Collide,ref beamOverlapResults);
            var hitData=hits;
            int hitCount=hits.Length;

            for (int i = 0; i < hitCount && beamHitEnemies.Count < profile.MaxTargets; i++)
            {
                if (!IsCurrentVolley(volley)) return;
                int index = profile.MaxTargets < int.MaxValue
                    ? FindNearestBeamTarget(hitData, beamHitEnemies, origin, end, radius, halfHeight) : i;
                if (index < 0) break;
                if(!hitData[index].IsCurrent)continue;
                Collider collider = hitData[index].Collider;
                if (collider == null)
                {
                    continue;
                }

                EnemyController enemy = hitData[index].Enemy;

                if (enemy == null || enemy.IsDead || !EnemyReceivingShape.IntersectsBeam(enemy,collider,origin,end,radius,halfHeight) || !beamHitEnemies.Add(enemy))
                {
                    continue;
                }

                var linkedDamage = links?.ScaleHit(damage, Vector3.ProjectOnPlane(enemy.transform.position - origin,
                    Vector3.up).magnitude, beamHitEnemies.Count == 1) ?? damage;
                var itemHit = HasItemEffects ? itemEffects.PrepareBasicTargetHit(enemy, linkedDamage, canSwitchTarget) : new ItemTargetHit(linkedDamage);
                float appliedDamage = itemHit.Damage;
                var hitLife = new EnemyHitLife(enemy);
                Vector3 hitPosition = enemy.transform.position;
                var resolution = new BasicHitResolution(itemEffects, hitLife, !auxiliary);
                var directHit = enemy.TakeLinkedShot(itemHit, source, false, out float resolved);
                if (directHit.IsUnblockedHit) canSwitchTarget = false;
                if (!resolution.Resolve(directHit, appliedDamage, hitPosition, ItemHitOrigin.DirectAttack,
                        volleyIsCurrent ??= IsCurrentVolley, volley, out _)) return;
                links?.OnHit(hitLife, hitPosition, directHit, resolved);
                if (HasItemEffects)
                {
                    if (profile.SplitProfile.Enabled && !splitTriggered)
                    {
                        splitTriggered = true;
                        itemEffects.SpawnCapturedSplitProjectiles(hitPosition, forward, damage.Value, rangedTargetMask, range, profile.SplitProfile);
                    }
                    if (explosion.Enabled && directHit.HitAccepted)
                        ItemExplosion.Apply(explosion, hitPosition, enemy, damage.Value, rangedTargetMask, itemEffects,
                            volleyIsCurrent ??= IsCurrentVolley, volley);
                }
                if (!IsCurrentVolley(volley)) return;
            }
        }

        private static int FindNearestBeamTarget(EnemyHitSnapshot[] hits, HashSet<EnemyController> alreadyHit,
            Vector3 origin, Vector3 end, float radius, float halfHeight)
        {
            int selected = -1;
            float closestDistance = float.PositiveInfinity;
            long closestLife = long.MaxValue;
            for (int i = 0; i < hits.Length; i++)
            {
                var candidate = hits[i];
                var enemy = candidate.Enemy;
                if (!candidate.IsCurrent || enemy == null || enemy.IsDead || alreadyHit.Contains(enemy)
                    || !EnemyReceivingShape.IntersectsBeam(enemy, candidate.Collider, origin, end, radius, halfHeight)) continue;
                float distance = (enemy.transform.position - origin).sqrMagnitude;
                long life = enemy.LogicalLife?.Id ?? enemy.GetInstanceID();
                if (distance > closestDistance || (distance == closestDistance && life >= closestLife)) continue;
                selected = i; closestDistance = distance; closestLife = life;
            }
            return selected;
        }

        private void SpawnBeamVisual(Vector3 start, Vector3 end, float radius, int visualTier)
        {
            if (renderingSustainedPulse)
            {
                if (sustainedBeamActive) ShowSustainedBeamLine(sustainedVisualCursor++, start, end, radius, visualTier, true);
                return;
            }
            GameObject fx = RuntimePool.Acquire(BeamVisualPoolName, CreateBeamVisualFunc);
            if (fx == null || !fx.TryGetComponent(out PlayerBeamVisual visual))
            {
                RuntimePool.Release(fx);
                return;
            }

            visual.Show(
                start,
                end,
                radius,
                Mathf.Max(0.05f, beamVisualDuration),
                GetBeamMaterial(), visualTier);
        }

        private static GameObject CreateBeamVisualObject()
        {
            GameObject fx = new GameObject("BeamOrganFx");
            LineRenderer line = fx.AddComponent<LineRenderer>();
            PlayerBeamVisual visual = fx.AddComponent<PlayerBeamVisual>();
            visual.Initialize(line);
            RuntimePool.EnsureAutoReturn(fx);
            return fx;
        }

        private Material GetBeamMaterial()
        {
            if (beamMaterial != null)
            {
                return beamMaterial;
            }

            Material baseMaterial = TextureSpriteCache.GetSpriteMaterial();
            if (baseMaterial == null)
            {
                return null;
            }

            if (!beamTextureLoadAttempted)
            {
                beamTextureLoadAttempted = true;
                if (!string.IsNullOrWhiteSpace(beamTextureResourcePath))
                {
                    Sprite beamSprite = TextureSpriteCache.LoadResourceSprite(beamTextureResourcePath);
                    beamTexture = beamSprite != null
                        ? beamSprite.texture
                        : Resources.Load<Texture2D>(beamTextureResourcePath);
                }

                if (beamTexture == null)
                {
                    Debug.LogWarning($"[PlayerAttack] Resources/{beamTextureResourcePath} beam texture not found. Using the fallback line material.");
                }
            }

            if (beamTexture == null)
            {
                return baseMaterial;
            }

            beamTexture.wrapMode = TextureWrapMode.Clamp;
            beamTexture.filterMode = FilterMode.Point;
            var shader = Resources.Load<Shader>("AttackVisuals/BeamBody");
            beamMaterial = shader != null && shader.isSupported ? new Material(shader) : new Material(baseMaterial);
            beamMaterial.name = "BeamOrganMaterial";
            beamMaterial.mainTexture = beamTexture;
            if (shader != null && beamMaterial.shader == shader && beamTextureResourcePath == "ItemEffects/beam_organ_beam")
            {
                // Skip the transparent left margin of the authored strip; the first visible body pixel belongs at the socket.
                const float firstSolidU = .03f;
                beamMaterial.mainTextureOffset = new Vector2(firstSolidU, 0f);
                beamMaterial.mainTextureScale = new Vector2(1f - firstSolidU, 1f);
            }
            return beamMaterial;
        }

        private static PlayerProjectilePool ResolveObjectPooler()
        {
            PlayerProjectilePool pooler = PlayerProjectilePool.Instance;
            if (pooler != null)
            {
                return pooler;
            }

            pooler = FindFirstObjectByType<PlayerProjectilePool>();
            if (pooler != null)
            {
                PlayerProjectilePool.Instance = pooler;
            }

            return pooler;
        }

        private static void LogPoolUnavailableReason(PlayerProjectilePool pooler)
        {
            if (pooler == null)
            {
                Debug.LogWarning("[PlayerAttack] PlayerProjectilePool.Instance is null");
                return;
            }

            string status = pooler.GetDebugStatus();
            Debug.LogWarning($"[PlayerAttack] {status}");
        }

        private void ResolveRootFirePoint()
        {
            if (IsValidRootSpawnPoint(firePoint))
            {
                return;
            }

            if (IsValidRootSpawnPoint(projectileSpawnPoint))
            {
                firePoint = projectileSpawnPoint;
                return;
            }

            Transform found = transform.Find("FirePoint");
            if (IsValidRootSpawnPoint(found))
            {
                firePoint = found;
                return;
            }

            GameObject pointObject = new GameObject("FirePoint");
            firePoint = pointObject.transform;
            firePoint.SetParent(transform, false);
            firePoint.localPosition = Vector3.zero;
            firePoint.localRotation = Quaternion.identity;
        }

        private bool IsValidRootSpawnPoint(Transform point)
        {
            if (point == null || !point.IsChildOf(transform))
            {
                return false;
            }

            Transform cursor = point;
            while (cursor != null && cursor != transform)
            {
                if (cursor.GetComponent<SpriteRenderer>() != null)
                {
                    return false;
                }

                cursor = cursor.parent;
            }

            return true;
        }

        private void OnDestroy()
        {
            StopSustainedBeam();
            if (beamMaterial != null)
            {
                Destroy(beamMaterial);
                beamMaterial = null;
            }
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 direction = GetAttackDirection();
            PlayerStats stats = PlayerStats.Instance;
            var sprite = Application.isPlaying ? GetMeleeSlashSprite()
                : TextureSpriteCache.LoadResourceSprite(meleeSlashSpriteResourcePath);
            var area = GetMeleeArea(stats, sprite);

            Gizmos.color = Color.red;
            Gizmos.matrix = Matrix4x4.TRS(
                transform.position + direction * area.offset,
                Quaternion.LookRotation(direction),
                Vector3.one);
            Gizmos.DrawWireCube(Vector3.zero, area.halfExtents * 2f);
        }
    }

    [DisallowMultipleComponent]
    internal sealed class PlayerBeamVisual : MonoBehaviour
    {
        private LineRenderer line;
        private RuntimePoolAutoReturn autoReturn;
        private int appearanceTier = -1;
        private Color tierColor;
        private float pulseAt = float.NegativeInfinity;

        public void Initialize(LineRenderer targetLine)
        {
            line = targetLine;
            if (line == null)
            {
                line = GetComponent<LineRenderer>();
            }

            if (line == null)
            {
                return;
            }

            line.positionCount = 2;
            line.useWorldSpace = true;
            line.numCapVertices = 0;
            line.sharedMaterial = TextureSpriteCache.GetSpriteMaterial();
            line.sortingOrder = 5005;


        }

        public void Show(Vector3 start, Vector3 end, float radius, float duration, Material material, int visualTier = 0)
        {
            if (!SetSegment(start, end, radius, material, visualTier)) return;
            autoReturn.Schedule(duration);
        }

        public void ShowContinuous(Vector3 start, Vector3 end, float radius, Material material, int visualTier, bool pulse)
        {
            if (!SetSegment(start, end, radius, material, visualTier)) return;
            autoReturn.ResetTimer();
            if (pulse) pulseAt = Time.time;
            float pulseAmount = Mathf.Clamp01(1f - (Time.time - pulseAt) / .12f);
            float strength = Mathf.Lerp(.65f, 1f, pulseAmount);
            Color visible = new Color(tierColor.r * strength, tierColor.g * strength, tierColor.b * strength, Mathf.Lerp(.36f, .50f, pulseAmount));
            line.startColor = line.endColor = visible;
        }

        private bool SetSegment(Vector3 start, Vector3 end, float radius, Material material, int visualTier)
        {
            if (line == null) Initialize(GetComponent<LineRenderer>());
            if (line == null) { RuntimePool.Release(gameObject); return false; }
            if (material != null) line.sharedMaterial = material;
            SetTierAppearance(visualTier);
            line.SetPosition(0, start);
            line.SetPosition(1, end);
            line.startWidth = line.endWidth = Mathf.Max(.05f, radius * 2f);
            line.enabled = true;
            if (autoReturn == null) autoReturn = RuntimePool.EnsureAutoReturn(gameObject);
            return true;
        }

        private void SetTierAppearance(int tier)
        {
            if (appearanceTier == tier) return;
            appearanceTier = tier;
            tierColor = tier >= 3 ? new Color(1f, .9f, .55f) : tier == 2
                ? new Color(1f, .5f, .15f) : new Color(1f, .18f, .12f);
            line.colorGradient = new Gradient
            {
                colorKeys = new[] { new GradientColorKey(tierColor, 0), new GradientColorKey(Color.Lerp(tierColor, Color.white, .35f), .5f), new GradientColorKey(tierColor, 1) },
                alphaKeys = new[] { new GradientAlphaKey(.31f, 0), new GradientAlphaKey(.31f, 1) }
            };
        }

        private void OnDisable()
        {
            pulseAt = float.NegativeInfinity;
            appearanceTier = -1;
            if (autoReturn != null) autoReturn.ResetTimer();
            if (line != null) line.enabled = false;
        }
    }
}
