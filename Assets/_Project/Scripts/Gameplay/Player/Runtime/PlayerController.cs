using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Necrocis
{
    public partial class PlayerController : MonoBehaviour
    {
        public static event System.Action OnPlayerDied;
        public event System.Action DeathPresentationRequested;
        internal event System.Action<double> BeforeWalkingStep;
        internal event System.Func<Vector3, bool> BeforeWalkingCandidate;
        internal event System.Action<Vector3, double> OrdinaryDashStarted;
        internal event System.Action<double> OrdinaryDashCompleted;
        internal event System.Action<double> TerrainTraversalCompleted;
        internal static PlayerController ExistingInstance => instance;
        internal SpriteRenderer AuthoredSpriteRenderer => spriteRenderer;

        internal void NotifyTerrainTraversalCompleted() => TerrainTraversalCompleted?.Invoke(Time.timeAsDouble);

        private static PlayerController instance;

        public static PlayerController Instance
        {
            get
            {
                if (instance == null)
                {
                    instance = FindFirstObjectByType<PlayerController>();
                }

                return instance;
            }
            private set => instance = value;
        }

        private static readonly Quaternion FixedPlayerRotation = Quaternion.identity;

        [Header("Sprite Renderer")]
        [SerializeField] private SpriteRenderer spriteRenderer;

        [Header("Idle Sprites")]
        [SerializeField] private Sprite[] idleSprites;

        [Header("Walk Sprites By Direction")]
        [SerializeField] private Sprite[] walkDownSprites;
        [SerializeField] private Sprite[] walkUpSprites;
        [SerializeField] private Sprite[] walkLeftSprites;
        [SerializeField] private Sprite[] walkRightSprites;

        [Header("Warrior Sprites")]
        [SerializeField] private Sprite[] warriorIdleSprites;
        [SerializeField] private Sprite[] warriorWalkDownSprites;
        [SerializeField] private Sprite[] warriorWalkUpSprites;
        [SerializeField] private Sprite[] warriorWalkLeftSprites;
        [SerializeField] private Sprite[] warriorWalkRightSprites;

        [Header("Mage Sprites")]
        [SerializeField] private Sprite[] mageIdleSprites;
        [SerializeField] private Sprite[] mageWalkDownSprites;
        [SerializeField] private Sprite[] mageWalkUpSprites;
        [SerializeField] private Sprite[] mageWalkLeftSprites;
        [SerializeField] private Sprite[] mageWalkRightSprites;

        [Header("Archer Sprites")]
        [SerializeField] private Sprite[] archerIdleSprites;
        [SerializeField] private Sprite[] archerWalkDownSprites;
        [SerializeField] private Sprite[] archerWalkUpSprites;
        [SerializeField] private Sprite[] archerWalkLeftSprites;
        [SerializeField] private Sprite[] archerWalkRightSprites;

        [Header("근접공격 스프라이트 (8방향)")]
        [SerializeField] private Sprite[] meleeDown;
        [SerializeField] private Sprite[] meleeUp;
        [SerializeField] private Sprite[] meleeLeft;
        [SerializeField] private Sprite[] meleeRight;
        [SerializeField] private Sprite[] meleeDownLeft;
        [SerializeField] private Sprite[] meleeDownRight;
        [SerializeField] private Sprite[] meleeUpLeft;
        [SerializeField] private Sprite[] meleeUpRight;

        [Header("원거리공격 스프라이트 (8방향)")]
        [SerializeField] private Sprite[] rangedDown;
        [SerializeField] private Sprite[] rangedUp;
        [SerializeField] private Sprite[] rangedLeft;
        [SerializeField] private Sprite[] rangedRight;
        [SerializeField] private Sprite[] rangedDownLeft;
        [SerializeField] private Sprite[] rangedDownRight;
        [SerializeField] private Sprite[] rangedUpLeft;
        [SerializeField] private Sprite[] rangedUpRight;

        [Header("Dash")]
        [SerializeField] private float dashSpeed = 20f;
        [SerializeField] private float dashDuration = 0.15f;
        [SerializeField] private float dashCooldown = 0.8f;
        [SerializeField] private bool invincibleDuringDash = true;

        [Header("Animation Settings")]
        [SerializeField] private float idleFrameRate = 4f;
        [SerializeField] private float walkFrameRate = 8f;
        [SerializeField] private float attackAnimDuration = 0.3f;
        [SerializeField] private float attackFrameRate = 12f;
        [SerializeField] private Sprite[] deathSprites;
        [SerializeField] private float deathFrameRate = 8f;

        [Header("Position Lock")]
        [SerializeField] private bool lockYPosition = false;
        [SerializeField] private float lockedY = -2f;
        [SerializeField] private float groundOffsetY = -2f;
        [SerializeField] private bool useDynamicGroundHeight = true;

        // 4諛⑺뼢 ?닿굅??(?ㅽ봽?쇱씠???좊땲硫붿씠??諛?怨듦꺽 諛⑺뼢??
        public enum Direction { Down, Up, Left, Right }
        private Direction currentDirection = Direction.Up;      // ?꾩옱 諛붾씪蹂대뒗 諛⑺뼢
        private Vector3 lastMoveDirection = Vector3.forward;
        private bool isMoving = false;

        // 대시 상태
        private bool isDashing = false;
        private float lastDashTime = float.NegativeInfinity;
        private Vector3 dashVelocity;
        private Coroutine ordinaryDash;
        private bool dashInterrupted;
        private bool dashStepPending;
        private Vector3 dashStepOrigin;

        [Header("Debug")]
        [SerializeField] private bool enableDebugLogs;

        // 공격 애니메이션 상태
        private bool isPlayingAttackAnim = false;
        private float attackAnimEndTime = 0f;                       // ?대룞 以??щ?

        // ?ㅽ봽?쇱씠???좊땲硫붿씠???곹깭
        private Sprite[] currentAnimation;   // ?꾩옱 ?ъ깮 以묒씤 ?ㅽ봽?쇱씠??諛곗뿴
        private int currentFrame = 0;        // ?꾩옱 ?꾨젅???몃뜳??
        private float frameTimer = 0f;       // ?꾨젅???꾪솚 ??대㉧
        private float currentFrameRate;      // ?꾩옱 ?꾨젅???띾룄

        // ?대룞 諛?臾쇰━
        private Vector3 movement;                  // ?대룞 踰≫꽣
        private float movementControlsReversedUntil = float.NegativeInfinity;
        private Rigidbody rb;                      // 臾쇰━ 而댄룷?뚰듃 (?덉쑝硫??ъ슜)
        private CharacterController characterController; // CharacterController (?덉쑝硫??곗꽑 ?ъ슜)
        private ProceduralTerrainMotor proceduralTerrainMotor;
        private Collider cachedHitCollider;
        private Health cachedHealth;
        private PlayerStats playerStats;           // ?ㅽ꺈 而댄룷?뚰듃 李몄“
        private bool playerStatsConfigured;        // 湲곕낯 ?ㅽ꺈 ?ㅼ젙 ?꾨즺 ?щ?
        private bool playerStatsEventsBound;       // HP 蹂寃??대깽??援щ룆 ?щ?
        private bool deathHandled;                 // ?щ쭩 泥섎━ ?꾨즺 ?щ? (以묐났 諛⑹?)
        private bool isPlayingDeathAnimation;
        private Coroutine deathRoutine;

        // ?몃? ?묎렐???꾨줈?쇳떚 (PlayerStats媛 ?놁쑝硫??덉쟾??湲곕낯媛?諛섑솚)
        public PlayerStats Stats => playerStats;
        public HealthEffectSource GetHealthEffectSource(string effectId)
            => playerStats != null ? playerStats.GetHealthEffectSource(effectId) : HealthEffectSource.ForOwner(this, effectId);
        public CharacterStats RuntimeStats => playerStats != null ? playerStats.RuntimeStats : null;
        public float MoveSpeed => playerStats != null ? playerStats.MoveSpeed : 0f;
        public float CurrentHealth => playerStats != null ? playerStats.CurrentHealth : 0f;
        public float MaxHealth => playerStats != null ? playerStats.MaxHealth : 0f;
        public float AttackPower => playerStats != null ? playerStats.AttackPower : 0f;
        public float AttackSpeed => playerStats != null ? playerStats.AttackSpeed : 0f;
        public float AttackRange => playerStats != null ? playerStats.AttackRange : 0f;
        public float Magic => playerStats != null ? playerStats.Magic : 0f;
        public float SkillCooldownReduction => playerStats != null ? playerStats.SkillCooldownReduction : 0f;
        public bool IsDead => playerStats != null && playerStats.IsDead;
        public bool IsMoving => isMoving;
        public bool IsDashInvincible => isDashing && invincibleDuringDash;
        public bool AreMovementControlsReversed => Time.time < movementControlsReversedUntil;
        public Sprite CurrentVisualSprite => spriteRenderer != null ? spriteRenderer.sprite : null;
        public Collider HitCollider
        {
            get
            {
                if (cachedHitCollider == null)
                {
                    cachedHitCollider = GetComponent<Collider>();
                    if (cachedHitCollider == null)
                    {
                        cachedHitCollider = GetComponentInChildren<Collider>();
                    }
                }

                return cachedHitCollider;
            }
        }

        /// <summary>
        /// Returns the currently selected class's right-facing run cycle for portal loading UI.
        /// The loading screen only reads these asset references and never modifies the player animation.
        /// </summary>
        public Sprite[] GetLoadingRunAnimationFrames()
        {
            if (HasUsableSprites(walkRightSprites))
            {
                return walkRightSprites;
            }

            return HasUsableSprites(idleSprites) ? idleSprites : System.Array.Empty<Sprite>();
        }

        private static bool HasUsableSprites(Sprite[] sprites)
        {
            if (sprites == null)
            {
                return false;
            }

            for (int i = 0; i < sprites.Length; i++)
            {
                if (sprites[i] != null)
                {
                    return true;
                }
            }

            return false;
        }

        public Health HealthComponent
        {
            get
            {
                if (cachedHealth == null)
                {
                    cachedHealth = GetComponent<Health>();
                }

                return cachedHealth;
            }
        }
        // ?좊땲???앸챸二쇨린: 李몄“瑜?罹먯떆?섍퀬 湲곕낯 ?곹깭瑜?珥덇린?뷀빀?덈떎.

        private void Awake()
        {
            // ?깃????⑦꽩
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            DontDestroyOnLoad(gameObject);

            PlayerGameplayInstaller.Ensure(gameObject);
            lastMoveDirection = DirectionToVector(currentDirection);
            ApplyLockedRotation();
            UnityEngine.SceneManagement.SceneManager.sceneLoaded += HandleSceneLoaded;
        }

        private void OnDestroy()
        {
            MovementExecutions.CancelAll();
            UnityEngine.SceneManagement.SceneManager.sceneLoaded -= HandleSceneLoaded;
            if (playerStatsEventsBound && playerStats != null) playerStats.HealthChanged -= HandlePlayerHealthChanged;
            playerStatsEventsBound = false;
            if (instance == this)
            {
                instance = null;
            }
        }
        // ?좊땲???앸챸二쇨린: Awake ?댄썑 珥덇린 ?고????ㅼ젙???섑뻾?⑸땲??

        private void Start()
        {
            // ?쒓렇 ?ㅼ젙
            gameObject.tag = "Player";

            // Y ?꾩튂 媛뺤젣 (諛붾떏 ??
            Vector3 pos = transform.position;
            pos.y = 0f;
            transform.position = pos;
            InitializeCombatHitbox();
            ApplyJobVisual(LevelUpManager.GetCurrentJob());

            // 珥덇린 ?좊땲硫붿씠??(?湲?
            SetAnimation(idleSprites, idleFrameRate);
            ApplyLockedRotation();

            if (enableDebugLogs)
            {
                Debug.Log($"[Player] 시작 위치: {transform.position}");
            }
        }
        // ?좊땲???앸챸二쇨린: 留??꾨젅??寃뚯엫?뚮젅??濡쒖쭅???ㅽ뻾?⑸땲??

        public MovementExecutionGate MovementExecutions { get; } = new MovementExecutionGate();

        private void Update()
        {
            SyncDeathState();
            HandleInput();
            UpdateAnimation();
            ApplyLockedRotation();
        }
        // ?좊땲???앸챸二쇨린: 臾쇰━ ?ㅽ뀦 湲곕컲 濡쒖쭅???ㅽ뻾?⑸땲??

        private void FixedUpdate()
        {
            RefreshCombatHitbox();
            SyncDeathState();
            Move();
            ApplyLockedY();
            ApplyLockedRotation();
        }

        /// <summary>
        /// ?낅젰 泥섎━
        /// </summary>
        private void HandleInput()
        {
            // ?ъ빱???녾굅??寃뚯엫 ?쒖옉 吏곹썑硫??낅젰 臾댁떆
            if (!InputManager.Instance.Gameplay.CanReadGameplay || Time.timeSinceLevelLoad < 0.5f)
            {
                movement = Vector3.zero;
                isMoving = false;
                return;
            }

            if (MovementExecutions.BlocksOrdinaryInput)
            {
                movement = Vector3.zero;
                isMoving = false;
                return;
            }

            if (IsControlBlocked())
            {
                StopMotion();
                return;
            }

            // InputManager 湲곕컲 ?낅젰
            var input = InputManager.Instance;

            Vector2 moveInput = input.Gameplay.Move;
            if (AreMovementControlsReversed)
            {
                moveInput = -moveInput;
            }
            movement = new Vector3(moveInput.x, 0, moveInput.y).normalized;
            isMoving = movement.sqrMagnitude > 0.01f;
            if (isMoving)
            {
                lastMoveDirection = movement;
            }

            // 諛⑺뼢 寃곗젙 (留덉?留??낅젰 諛⑺뼢 ?좎?)
            // 대시 입력 (Space)
            if (input.DashAction.WasPressedThisFrame() && !isDashing && Time.time >= lastDashTime + dashCooldown)
            {
                Vector3 origin = MotorPosition;
                WalkingContinuityVersion++;
                ordinaryDash = StartCoroutine(DashCoroutine());
                OrdinaryDashStarted?.Invoke(origin, Time.timeAsDouble);
            }

            if (isMoving)
            {
                UpdateDirection(moveInput.x, moveInput.y);
            }

            // ?좊땲硫붿씠??蹂寃?
            UpdateAnimationState();
        }

        /// <summary>
        /// 諛⑺뼢 ?낅뜲?댄듃
        /// </summary>
        private void UpdateDirection(float h, float v)
        {
            // ?섏쭅 ?곗꽑
            if (Mathf.Abs(v) >= Mathf.Abs(h))
            {
                currentDirection = v > 0 ? Direction.Up : Direction.Down;
            }
            else
            {
                currentDirection = h > 0 ? Direction.Right : Direction.Left;
            }
        }

        /// <summary>
        /// ?좊땲硫붿씠???곹깭 ?낅뜲?댄듃
        /// </summary>
        private void UpdateAnimationState()
        {
            if (channelPose || isPlayingAttackAnim) return;
            Sprite[] newAnimation;
            float newFrameRate;

            if (!isMoving)
            {
                // ?湲??좊땲硫붿씠??(?섎굹留??ъ슜)
                newFrameRate = idleFrameRate;
                newAnimation = idleSprites;
            }
            else
            {
                // ?대룞 ?좊땲硫붿씠??
                newFrameRate = walkFrameRate;
                switch (currentDirection)
                {
                    case Direction.Down:
                        newAnimation = walkDownSprites;
                        break;
                    case Direction.Up:
                        newAnimation = walkUpSprites;
                        break;
                    case Direction.Left:
                        newAnimation = walkLeftSprites;
                        break;
                    case Direction.Right:
                        newAnimation = walkRightSprites;
                        break;
                    default:
                        newAnimation = walkDownSprites;
                        break;
                }
            }

            // ?좊땲硫붿씠??蹂寃???由ъ뀑
            if (newAnimation != currentAnimation)
            {
                SetAnimation(newAnimation, newFrameRate);
            }
        }

        /// <summary>
        /// ?좊땲硫붿씠???ㅼ젙
        /// </summary>
        private void SetAnimation(Sprite[] sprites, float frameRate)
        {
            currentAnimation = sprites;
            currentFrameRate = frameRate;
            currentFrame = 0;
            frameTimer = 0f;

            // 泥??꾨젅??利됱떆 ?곸슜
            if (currentAnimation != null && currentAnimation.Length > 0)
            {
                spriteRenderer.sprite = currentAnimation[0];
            }
        }

        /// <summary>
        /// ?좊땲硫붿씠???꾨젅???낅뜲?댄듃
        /// </summary>
        private void UpdateAnimation()
        {
            if (channelPose && !isPlayingDeathAnimation) return;
            if (isPlayingAttackAnim && Time.time >= attackAnimEndTime)
            {
                isPlayingAttackAnim = false;
                UpdateAnimationState();
                return;
            }

            if (isPlayingDeathAnimation)
            {
                return;
            }

            if (currentAnimation == null || currentAnimation.Length == 0) return;

            frameTimer += Time.deltaTime;
            float frameDuration = 1f / currentFrameRate;

            if (frameTimer >= frameDuration)
            {
                int framesElapsed = isPlayingAttackAnim ? Mathf.FloorToInt(frameTimer / frameDuration) : 1;
                frameTimer -= framesElapsed * frameDuration;
                currentFrame = isPlayingAttackAnim
                    ? Mathf.Min(currentFrame + framesElapsed, currentAnimation.Length - 1)
                    : (currentFrame + framesElapsed) % currentAnimation.Length;

                if (spriteRenderer != null && currentFrame < currentAnimation.Length)
                {
                    spriteRenderer.sprite = currentAnimation[currentFrame];
                }
            }
        }

        /// <summary>
        /// ?대룞 泥섎━
        /// </summary>
        // Sample the accepted ordinary step after PhysX has resolved contacts. Skill movement,
        // dash and teleports never issue a walk observation.
        private double walkStepTime = double.NegativeInfinity;
        private double forcedStepTime = double.NegativeInfinity;
        private Vector3 walkStepOrigin, walkStepDirection;
        internal Vector3 MotorPosition => characterController == null && rb != null ? rb.position : transform.position;
        internal ProceduralTerrainMotor TerrainMotor => proceduralTerrainMotor;
        internal bool WalkedThisPhysicsStep => walkStepTime == Time.fixedTimeAsDouble && forcedStepTime != walkStepTime
            && Vector3.Dot(MotorPosition - walkStepOrigin, walkStepDirection) > .00001f;
        internal bool IsWalkingForContactKnockback => isMoving && !isDashing && !IsControlBlocked()
            && !MovementExecutions.BlocksOrdinaryInput && WalkedThisPhysicsStep;
        internal int WalkingContinuityVersion { get; private set; }
        internal Vector3 AcceptedWalkDirection => AcceptedWalkDisplacement.normalized;
        internal Vector3 AcceptedWalkDisplacement
        {
            get
            {
                Vector3 displacement = MotorPosition - walkStepOrigin;
                displacement.y = 0f;
                return displacement;
            }
        }

        internal bool TryShortenOrdinaryDashCooldown(float seconds)
        {
            float remaining = lastDashTime + dashCooldown - Time.time;
            if (remaining <= 0f) return false;
            lastDashTime -= Mathf.Min(remaining, seconds);
            return true;
        }

        private void Move()
        {
            walkStepTime = double.NegativeInfinity;
            if (MovementExecutions.BlocksOrdinaryInput)
            {
                if (isDashing) dashInterrupted = true;
                movement = Vector3.zero;
                isMoving = false;
                return;
            }

            if (IsControlBlocked())
            {
                if (isDashing) dashInterrupted = true;
                StopMotion();
                return;
            }

            if (isDashing)
            {
                ObserveDashStep();
                dashStepOrigin = MotorPosition;
                dashStepPending = TryMoveWithHeight(dashVelocity * Time.fixedDeltaTime);
                if (!dashStepPending) dashInterrupted = true;
                return;
            }

            if (!isMoving)
            {
                if (rb != null)
                {
                    // ?대룞 ???????띾룄 ?쒓굅 (?쒕━?꾪듃 諛⑹?)
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
                return;
            }

            BeforeWalkingStep?.Invoke(Time.fixedTimeAsDouble);
            bool adjustWalkingCandidate = BeforeWalkingCandidate != null;
            Vector3 moveVector = adjustWalkingCandidate ? movement : movement * MoveSpeed * Time.fixedDeltaTime;
            walkStepOrigin = MotorPosition;
            bool moved = TryMoveWithHeight(moveVector, adjustWalkingCandidate);
            if (moved)
            {
                walkStepTime = Time.fixedTimeAsDouble;
                walkStepDirection = movement;
            }

            if (!moved && rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }
        // TryMoveWithHeight: ?묒뾽???쒕룄?섍퀬 ?깃났 ?щ?瑜?諛섑솚?⑸땲??

        // ?믪씠 湲곕컲 ?대룞 ?쒖빟 泥섎━
        // BiomeManager媛 ?덉쑝硫?CanMove()濡??대룞 媛???щ? ?뺤씤
        // ?媛곸꽑 ?대룞??遺덇??섎㈃ X/Z 異?媛쒕퀎濡??쒕룄 (踰??щ씪?대뵫 ?④낵)
        private bool TryMoveWithHeight(Vector3 moveVector, bool adjustWalkingCandidate = false)
        {
            // MovePosition may advance the rigidbody before the Transform catches up.
            Vector3 origin = MotorPosition;
            var terrain = proceduralTerrainMotor != null && proceduralTerrainMotor.HasActiveMap ? proceduralTerrainMotor : null;
            var surface = terrain == null ? PlayerWorldBindings.ResolveSurface() : null;
            if (TryHeightMoveCandidate(origin, moveVector, terrain, surface, adjustWalkingCandidate)) return true;

            Vector3 moveX = new Vector3(moveVector.x, 0f, 0f);
            Vector3 moveZ = new Vector3(0f, 0f, moveVector.z);
            bool xFirst = Mathf.Abs(moveVector.x) >= Mathf.Abs(moveVector.z);
            Vector3 first = xFirst ? moveX : moveZ;
            Vector3 second = xFirst ? moveZ : moveX;
            return (first.sqrMagnitude > 0f && TryHeightMoveCandidate(origin, first, terrain, surface, adjustWalkingCandidate))
                || (second.sqrMagnitude > 0f && TryHeightMoveCandidate(origin, second, terrain, surface, adjustWalkingCandidate));
        }

        private bool TryHeightMoveCandidate(Vector3 origin, Vector3 candidate,
            ProceduralTerrainMotor terrain, IPlayerWorldSurface surface, bool adjustWalkingCandidate)
        {
            bool boosted = adjustWalkingCandidate && BeforeWalkingCandidate?.Invoke(candidate) == true;
            Vector3 displacement = adjustWalkingCandidate ? candidate * (MoveSpeed * Time.fixedDeltaTime) : candidate;
            if (!CanTakeHeightStep(origin, origin + displacement, terrain, surface))
            {
                if (!boosted) return false;
                // If the bonus would cross a boundary, let the same ordinary step try its normal distance.
                BeforeWalkingCandidate?.Invoke(Vector3.zero);
                displacement = candidate * (MoveSpeed * Time.fixedDeltaTime);
                if (!CanTakeHeightStep(origin, origin + displacement, terrain, surface)) return false;
            }

            ApplyMove(displacement);
            return true;
        }

        private bool CanTakeHeightStep(Vector3 origin, Vector3 target, ProceduralTerrainMotor terrain, IPlayerWorldSurface surface)
            => terrain != null ? terrain.CanMove(origin, target)
                : surface == null || CanMoveInBiome(surface, origin, target);

        private bool CanMoveInBiome(IPlayerWorldSurface biome, Vector3 currentPosition, Vector3 targetPosition)
        {
            bool clearsBossArenaBoundary = proceduralTerrainMotor == null
                || proceduralTerrainMotor.CanMove(currentPosition, targetPosition);
            return clearsBossArenaBoundary && biome.CanMove(currentPosition, targetPosition);
        }

        public bool TryMoveByWorld(Vector3 displacement)
        {
            if (IsBossDisplaced) return false;
            displacement.y = 0f;
            float distance = displacement.magnitude;
            if (distance <= 0.000001f)
            {
                return true;
            }

            IPlayerWorldSurface biome = PlayerWorldBindings.ResolveSurface();
            float maxStep = biome != null
                ? Mathf.Max(0.05f, biome.TileSize * 0.45f)
                : distance;
            int stepCount = Mathf.Max(1, Mathf.CeilToInt(distance / maxStep));
            Vector3 step = displacement / stepCount;
            bool movedAny = false;

            for (int i = 0; i < stepCount; i++)
            {
                if (!TryMoveWithHeight(step))
                {
                    break;
                }

                movedAny = true;
            }

            if (movedAny)
            {
                forcedStepTime = Time.fixedTimeAsDouble;
                WalkingContinuityVersion++;
                if (isDashing) dashInterrupted = true;
            }
            return movedAny;
        }
        // ApplyMove: 蹂寃??ы빆???고???媛앹껜??諛섏쁺?⑸땲??

        // ?ㅼ젣 ?대룞 ?곸슜: CharacterController > Rigidbody > Transform ?곗꽑?쒖쐞
        private void ApplyMove(Vector3 moveVector)
        {
            if (characterController != null)
            {
                characterController.Move(moveVector);
            }
            else if (rb != null)
            {
                rb.MovePosition(rb.position + moveVector);
            }
            else
            {
                transform.position += moveVector;
            }
        }

        public bool IsBossDisplaced { get; private set; }

        public bool BeginBossDisplacement()
        {
            if (IsDead || IsBossDisplaced
                || (proceduralTerrainMotor != null && proceduralTerrainMotor.IsTraversing)) return false;
            IsBossDisplaced = true;
            WalkingContinuityVersion++;
            CancelOrdinaryDash();
            StopMotion();
            return true;
        }

        public void SetBossDisplacementPosition(Vector3 position)
        {
            if (!IsBossDisplaced) return;
            forcedStepTime = Time.fixedTimeAsDouble;
            transform.position = position;
            if (rb != null) rb.position = position;
        }

        public void EndBossDisplacement()
        {
            IsBossDisplaced = false;
            StopMotion();
            ApplyLockedY();
        }

        private bool IsControlBlocked()
        {
            return IsBossDisplaced || deathHandled
                || IsDead
                || Time.timeScale <= Mathf.Epsilon
                || !InputManager.Instance.Gameplay.CanReadGameplay;
        }

        private void SyncDeathState()
        {
            if (!deathHandled && IsDead)
            {
                GetComponent<PlayerDamageCoordinator>()?.ResolveRawDeath();
            }
        }

        private void StopMotion()
        {
            movement = Vector3.zero;
            isMoving = false;
            if (rb != null)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }

        /// <summary>
        /// ?ㅽ룿 ?꾩튂濡??대룞
        /// </summary>
        public void SpawnAt(Vector3 position)
        {
            CancelOrdinaryDash();
            forcedStepTime = Time.fixedTimeAsDouble;
            WalkingContinuityVersion++;
            transform.position = position;

            if (rb != null)
            {
                rb.position = position;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }

            if (characterController != null)
            {
                characterController.enabled = false;
                transform.position = position;
                characterController.enabled = true;
            }

            ApplyLockedY();
            ApplyLockedRotation();
        }

        /// <summary>
        /// Temporarily reverses directional movement input. Reapplying the effect extends it
        /// without shortening a longer reversal that is already active.
        /// </summary>
        public void ApplyMovementControlReversal(float duration)
        {
            if (duration <= 0f) return;
            movementControlsReversedUntil = Mathf.Max(
                movementControlsReversedUntil,
                Time.time + duration);
        }

        public void ReviveForRespawn()
        {
            ResetRuntimeAfterDeath();

            Health health = GetComponent<Health>();
            if (health != null)
                health.ResetHealth();
            else
                playerStats.RuntimeStats.ResetHealthToMax();

            RestoreRuntimeControls();
        }

        public void ReviveRuntimeStateAfterLoad()
        {
            GetComponent<PlayerDamageCoordinator>()?.BeginLifetime(false);
            ResetRuntimeAfterDeath();
            RestoreRuntimeControls();
        }

        private void ResetRuntimeAfterDeath()
        {
            CancelOrdinaryDash();
            EndBeamChannelPose(interrupted: true);
            MovementExecutions.CancelAll();
            IsBossDisplaced = false;
            deathHandled = false;
            movement = Vector3.zero;
            isMoving = false;
            isPlayingAttackAnim = false;
            isPlayingDeathAnimation = false;
            if (deathRoutine != null)
            {
                StopCoroutine(deathRoutine);
                deathRoutine = null;
            }

            EnsurePlayerStats();
        }

        private void RestoreRuntimeControls()
        {
            movementControlsReversedUntil = float.NegativeInfinity;
            PlayerAttack attack = GetComponent<PlayerAttack>();
            if (attack != null)
                attack.enabled = true;

            PlayerClassSkillController classSkillController = GetComponent<PlayerClassSkillController>();
            if (classSkillController != null)
                classSkillController.enabled = true;

            enabled = true;
            ApplyJobVisual(LevelUpManager.GetCurrentJob());
            SetAnimation(idleSprites, idleFrameRate);
            ApplyLockedRotation();
        }
        // LockY: ??而댄룷?뚰듃???듭떖 濡쒖쭅???ㅽ뻾?⑸땲??

        public void LockY(float y)
        {
            lockYPosition = true;
            lockedY = y;
            groundOffsetY = y;
            ApplyLockedY();
        }
        // UnlockY: ??而댄룷?뚰듃???듭떖 濡쒖쭅???ㅽ뻾?⑸땲??

        public void UnlockY()
        {
            lockYPosition = false;
        }
        // ApplyLockedY: 蹂寃??ы빆???고???媛앹껜??諛섏쁺?⑸땲??

        private void ApplyLockedY()
        {
            if (!lockYPosition || IsBossDisplaced) return;

            float desiredY = lockedY;
            IPlayerWorldSurface biome = PlayerWorldBindings.ResolveSurface();
            if (useDynamicGroundHeight && biome != null)
            {
                desiredY = biome.GetGroundHeight(transform.position) + groundOffsetY;
            }

            if (characterController != null)
            {
                Vector3 pos = transform.position;
                pos.y = desiredY;
                transform.position = pos;
                return;
            }

            if (rb != null)
            {
                Vector3 pos = rb.position;
                pos.y = desiredY;
                rb.position = pos;

                Vector3 vel = rb.linearVelocity;
                vel.y = 0f;
                rb.linearVelocity = vel;
                return;
            }

            Vector3 fallback = transform.position;
            fallback.y = desiredY;
            transform.position = fallback;
        }
        // ApplyLockedRotation: 蹂寃??ы빆???고???媛앹껜??諛섏쁺?⑸땲??

        private void ApplyLockedRotation()
        {
            if (rb != null)
            {
                rb.rotation = FixedPlayerRotation;
                rb.angularVelocity = Vector3.zero;
            }

            transform.rotation = FixedPlayerRotation;
        }

        /// <summary>
        /// ?꾩옱 諛⑺뼢 媛?몄삤湲?
        /// </summary>
        public Direction GetCurrentDirection()
        {
            return currentDirection;
        }

        public Vector3 GetLogicalFacingDirection()
        {
            if (movement.sqrMagnitude > 0.0001f)
            {
                return movement.normalized;
            }

            if (lastMoveDirection.sqrMagnitude > 0.0001f)
            {
                return lastMoveDirection.normalized;
            }

            return DirectionToVector(currentDirection);
        }

        public static Vector3 DirectionToVector(Direction direction)
        {
            return direction switch
            {
                Direction.Up => Vector3.forward,
                Direction.Down => Vector3.back,
                Direction.Left => Vector3.left,
                Direction.Right => Vector3.right,
                _ => Vector3.forward
            };
        }
        // RefreshBaseStats: 蹂寃??ы빆???고???媛앹껜??諛섏쁺?⑸땲??

        public void RefreshBaseStats(bool resetCurrentHealth = false)
        {
            EnsurePlayerStats();
            playerStats.ResetBaseStats(resetCurrentHealth);
            playerStatsConfigured = true;
        }
        // TakeDamage: ??而댄룷?뚰듃???듭떖 濡쒖쭅???ㅽ뻾?⑸땲??

        public void TakeDamage(EnemyDamageRequest damage) => TryTakeDamage(damage);

        public DamageResult TryTakeDamage(EnemyDamageRequest damage)
        {
            if (deathHandled || IsDead) return DamageResult.Invalid;
            return HealthComponent != null ? HealthComponent.TryTakeDamage(damage) : DamageResult.Invalid;
        }

        public void TakeDamage(float damage)
        {
            Health health = HealthComponent;
            if (!deathHandled && health != null) health.TakeDamage(damage);
        }
        // Heal: ??而댄룷?뚰듃???듭떖 濡쒖쭅???ㅽ뻾?⑸땲??

        public void Heal(float amount)
        {
            EnsurePlayerStats();
            playerStats.Heal(amount);
        }
        // AddStatModifier: ?곹깭 ?먮뒗 而щ젆?섏쓣 媛깆떊?⑸땲??

        public void AddStatModifier(CharacterStatModifier modifier)
        {
            EnsurePlayerStats();
            playerStats.ApplyModifier(modifier);
        }
        // AddStatModifiers: ?곹깭 ?먮뒗 而щ젆?섏쓣 媛깆떊?⑸땲??

        public void AddStatModifiers(IEnumerable<CharacterStatModifierData> modifiers, object source)
        {
            EnsurePlayerStats();
            playerStats.ApplyModifiers(modifiers, source);
        }
        // ApplyOrReplaceStatModifiers: 蹂寃??ы빆???고???媛앹껜??諛섏쁺?⑸땲??

        public void ApplyOrReplaceStatModifiers(IEnumerable<CharacterStatModifierData> modifiers, object source)
        {
            EnsurePlayerStats();
            playerStats.ApplyOrReplaceSourceModifiers(modifiers, source);
        }
        // RemoveStatModifiersFromSource: ?곹깭 ?먮뒗 而щ젆?섏쓣 媛깆떊?⑸땲??

        public int RemoveStatModifiersFromSource(object source)
        {
            EnsurePlayerStats();
            return playerStats.RemoveModifiersFromSource(source);
        }
        // FaceDirection: ??而댄룷?뚰듃???듭떖 濡쒖쭅???ㅽ뻾?⑸땲??

        public void PlayAttackAnimation(bool isMelee)
        {
            Sprite[] sprites = isMelee ? GetMeleeSprites() : GetRangedSprites();
            if (sprites == null || sprites.Length == 0)
            {
                if (enableDebugLogs)
                {
                    Debug.LogWarning($"[PlayerController] 공격 스프라이트 미할당 - isMelee:{isMelee} dir:{lastMoveDirection}");
                }
                return;
            }

            float duration = Mathf.Max(0.05f, attackAnimDuration);
            // Fit the complete pose sequence into the existing attack window. At 12 fps,
            // a 0.2-second attack previously stopped after only two of its 7-8 frames.
            float frameRate = Mathf.Max(attackFrameRate > 0f ? attackFrameRate : 12f, sprites.Length / duration);
            SetAnimation(sprites, frameRate);
            isPlayingAttackAnim = true;
            attackAnimEndTime = Time.time + duration;
            if (enableDebugLogs)
            {
                Debug.Log($"[PlayerController] 공격 애니 시작: sprites={sprites.Length} s[0]={sprites[0]?.name ?? "NULL"} duration={duration} frameRate={frameRate}");
            }
        }

        private Sprite[] GetMeleeSprites()
        {
            float x = lastMoveDirection.x;
            float z = lastMoveDirection.z;
            float absX = Mathf.Abs(x);
            float absZ = Mathf.Abs(z);
            bool diagX = absX > 0.3f;
            bool diagZ = absZ > 0.3f;

            if (diagX && diagZ)
            {
                if (x < 0 && z > 0) return meleeUpLeft;
                if (x > 0 && z > 0) return meleeUpRight;
                if (x < 0 && z < 0) return meleeDownLeft;
                return meleeDownRight;
            }
            if (absZ >= absX)
                return z > 0 ? meleeUp : meleeDown;
            return x > 0 ? meleeRight : meleeLeft;
        }

        private Sprite[] GetRangedSprites()
        {
            float x = lastMoveDirection.x;
            float z = lastMoveDirection.z;
            float absX = Mathf.Abs(x);
            float absZ = Mathf.Abs(z);
            bool diagX = absX > 0.3f;
            bool diagZ = absZ > 0.3f;

            if (diagX && diagZ)
            {
                if (x < 0 && z > 0) return rangedUpLeft;
                if (x > 0 && z > 0) return rangedUpRight;
                if (x < 0 && z < 0) return rangedDownLeft;
                return rangedDownRight;
            }
            if (absZ >= absX)
                return z > 0 ? rangedUp : rangedDown;
            return x > 0 ? rangedRight : rangedLeft;
        }

        private IEnumerator DashCoroutine()
        {
            isDashing = true;
            dashInterrupted = false;
            dashStepPending = false;
            lastDashTime = Time.time;
            AudioManager.Instance?.PlaySFX("PlayerDash"); // [Sound] 대시

            Vector3 dir = lastMoveDirection.sqrMagnitude > 0.001f
                ? lastMoveDirection.normalized
                : DirectionToVector(currentDirection);
            dir.y = 0f;
            dashVelocity = dir * dashSpeed;
            CombatVfx.PlayDash(transform, spriteRenderer, dir, dashDuration);

            yield return new WaitForSeconds(dashDuration);

            bool attemptedStep = dashStepPending;
            ObserveDashStep();
            bool completed = attemptedStep && !dashInterrupted && !IsControlBlocked()
                && !MovementExecutions.BlocksOrdinaryInput;
            ordinaryDash = null;
            isDashing = false;
            dashVelocity = Vector3.zero;
            if (completed) OrdinaryDashCompleted?.Invoke(Time.timeAsDouble);
        }

        private void ObserveDashStep()
        {
            if (!dashStepPending) return;
            // Rigidbody.MovePosition is resolved by physics after FixedUpdate.
            if (Vector3.Dot(MotorPosition - dashStepOrigin, dashVelocity.normalized) <= .00001f)
                dashInterrupted = true;
            dashStepPending = false;
        }

        private void CancelOrdinaryDash()
        {
            if (ordinaryDash != null) StopCoroutine(ordinaryDash);
            ordinaryDash = null;
            isDashing = false;
            dashStepPending = false;
            dashVelocity = Vector3.zero;
        }

        public void FaceDirection(Direction direction)
        {
            currentDirection = direction;
            lastMoveDirection = DirectionToVector(direction);
            UpdateAnimationState();
        }
        // EnsurePlayerStats: ??而댄룷?뚰듃???듭떖 濡쒖쭅???ㅽ뻾?⑸땲??

        // PlayerStats 而댄룷?뚰듃 蹂댁옣: ?놁쑝硫??앹꽦, 誘몄꽕?뺤씠硫?湲곕낯媛믪쑝濡?珥덇린?? ?대깽??援щ룆
        internal void BindRuntime(PlayerStats stats, ProceduralTerrainMotor terrain, SpriteRenderer renderer)
        {
            if (playerStatsEventsBound && playerStats != null) playerStats.HealthChanged -= HandlePlayerHealthChanged;
            playerStats = stats;
            proceduralTerrainMotor = terrain;
            spriteRenderer = renderer;
            rb = GetComponent<Rigidbody>();
            characterController = GetComponent<CharacterController>();
            cachedHealth = GetComponent<Health>();
            playerStatsConfigured = stats != null;
            playerStatsEventsBound = stats != null && isActiveAndEnabled;
            if (playerStatsEventsBound) stats.HealthChanged += HandlePlayerHealthChanged;
        }

        private void EnsurePlayerStats()
        {
            if (playerStats == null) playerStats = GetComponent<PlayerStats>();
            if (!playerStatsConfigured && playerStats != null)
            {
                playerStats.EnsureInitialized();
                playerStatsConfigured = true;
            }
        }

        private void OnEnable()
        {
            if (!playerStatsEventsBound && playerStats != null)
            {
                playerStats.HealthChanged += HandlePlayerHealthChanged;
                playerStatsEventsBound = true;
            }
            LevelUpManager.OnJobChanged += HandleJobChanged;
            LevelUpManager.OnLevelUp += HandleLevelUpVfx;
        }

        private void OnDisable()
        {
            CancelOrdinaryDash();
            EndBeamChannelPose(interrupted: true);
            MovementExecutions.CancelAll();
            if (playerStatsEventsBound && playerStats != null) playerStats.HealthChanged -= HandlePlayerHealthChanged;
            playerStatsEventsBound = false;
            if (IsBossDisplaced) EndBossDisplacement();
            LevelUpManager.OnJobChanged -= HandleJobChanged;
            LevelUpManager.OnLevelUp -= HandleLevelUpVfx;
        }

        private void HandleSceneLoaded(UnityEngine.SceneManagement.Scene scene, UnityEngine.SceneManagement.LoadSceneMode mode)
        {
            CancelOrdinaryDash();
            MovementExecutions.CancelAll();
            if (IsBossDisplaced) EndBossDisplacement();
            movementControlsReversedUntil = float.NegativeInfinity;
            if (!deathHandled) return;

            deathHandled = false;
            movement = Vector3.zero;
            isMoving = false;

            if (rb != null)
            {
                rb.isKinematic = false;
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }

            if (characterController != null)
                characterController.enabled = true;

            enabled = true;

            PlayerAttack attack = GetComponent<PlayerAttack>();
            if (attack != null) attack.enabled = true;

            PlayerClassSkillController classSkill = GetComponent<PlayerClassSkillController>();
            if (classSkill != null) classSkill.enabled = true;

            Health health = GetComponent<Health>();
            if (health != null) health.ResetHealth();
            else if (playerStats != null) playerStats.RuntimeStats?.ResetHealthToMax();
        }

        private void HandleJobChanged(JobType job)
        {
            ApplyJobVisual(job);
            CombatVfx.PlayJobChange(transform, job);
        }

        private void HandleLevelUpVfx()
        {
            CombatVfx.PlayLevelUp(transform);
        }

        private void ApplyJobVisual(JobType job)
        {
            switch (job)
            {
                case JobType.Warrior:
                    idleSprites      = warriorIdleSprites;
                    walkDownSprites  = warriorWalkDownSprites;
                    walkUpSprites    = warriorWalkUpSprites;
                    walkLeftSprites  = warriorWalkLeftSprites;
                    walkRightSprites = warriorWalkRightSprites;
                    break;
                case JobType.Mage:
                    idleSprites      = mageIdleSprites;
                    walkDownSprites  = mageWalkDownSprites;
                    walkUpSprites    = mageWalkUpSprites;
                    walkLeftSprites  = mageWalkLeftSprites;
                    walkRightSprites = mageWalkRightSprites;
                    break;
                case JobType.Archer:
                    idleSprites      = archerIdleSprites;
                    walkDownSprites  = archerWalkDownSprites;
                    walkUpSprites    = archerWalkUpSprites;
                    walkLeftSprites  = archerWalkLeftSprites;
                    walkRightSprites = archerWalkRightSprites;
                    break;
                default:
                    return;
            }

            SetAnimation(idleSprites, idleFrameRate);
        }

        // HP 蹂寃?肄쒕갚: ?곕?吏/?뚮났 濡쒓렇 異쒕젰 + HP 0?대㈃ ?щ쭩 泥섎━
        private void HandlePlayerHealthChanged(CharacterStats _, CharacterHealthChangedEventArgs args)
        {
            if (enableDebugLogs && args.CurrentValue < args.PreviousValue)
            {
                float damageTaken = args.PreviousValue - args.CurrentValue;
                Debug.Log($"[Player] 피해 {damageTaken} 받음 | HP {args.CurrentValue}/{args.MaxValue}");
            }
            else if (enableDebugLogs && args.CurrentValue > args.PreviousValue)
            {
                float healed = args.CurrentValue - args.PreviousValue;
                Debug.Log($"[Player] 회복 {healed} | HP {args.CurrentValue}/{args.MaxValue}");
            }

        }

        public void HandleDeath()
        {
            if (deathHandled)
            {
                return;
            }

            Die();
        }

        // ?щ쭩 泥섎━: ?대룞/怨듦꺽 鍮꾪솢?깊솕, ?湲??좊땲硫붿씠???꾪솚
        private void Die()
        {
            MovementExecutions.CancelAll();
            deathHandled = true;
            StopMotion();
            CancelOrdinaryDash();
            AudioManager.Instance?.PlayPlayerSfx(PlayerSoundId.Death);
            AudioManager.Instance?.StopBgm();

            PlayerAttack attack = GetComponent<PlayerAttack>();
            if (attack != null)
                attack.enabled = false;

            PlayerClassSkillController classSkillController = GetComponent<PlayerClassSkillController>();
            if (classSkillController != null)
                classSkillController.enabled = false;

            if (deathRoutine != null)
                StopCoroutine(deathRoutine);
            deathRoutine = StartCoroutine(PlayDeathThenShowGameOver());

            if (enableDebugLogs)
            {
                Debug.Log("[Player] HP媛 0???섏뼱 ?щ쭩?덉뒿?덈떎.");
            }
        }

        private IEnumerator PlayDeathThenShowGameOver()
        {
            Sprite[] deathFrames = ResolveDeathAnimationFrames();
            if (deathFrames.Length > 0)
            {
                isPlayingDeathAnimation = true;
                float frameDuration = 1f / Mathf.Max(1f, deathFrameRate);
                for (int i = 0; i < deathFrames.Length; i++)
                {
                    if (spriteRenderer != null && deathFrames[i] != null)
                    {
                        spriteRenderer.sprite = deathFrames[i];
                    }

                    yield return new WaitForSeconds(frameDuration);
                }
            }
            else
            {
                SetAnimation(idleSprites, idleFrameRate);
            }

            isPlayingDeathAnimation = false;
            DeathPresentationRequested?.Invoke();
            OnPlayerDied?.Invoke();
            deathRoutine = null;
        }

        private Sprite[] ResolveDeathAnimationFrames()
        {
            if (deathSprites == null || deathSprites.Length == 0)
            {
                return System.Array.Empty<Sprite>();
            }

            Sprite selectedSheet = SelectDirectionalDeathSheet();
            if (TryCreateFramesFromDeathSheet(selectedSheet, out Sprite[] sheetFrames))
            {
                return sheetFrames;
            }

            List<Sprite> frames = new List<Sprite>(deathSprites.Length);
            for (int i = 0; i < deathSprites.Length; i++)
            {
                if (deathSprites[i] != null)
                {
                    frames.Add(deathSprites[i]);
                }
            }

            return frames.ToArray();
        }

        private Sprite SelectDirectionalDeathSheet()
        {
            if (deathSprites.Length >= 2
                && IsHorizontalDeathSheet(deathSprites[0])
                && IsHorizontalDeathSheet(deathSprites[1]))
            {
                Vector3 facing = GetLogicalFacingDirection();
                return facing.z > 0.1f ? deathSprites[1] : deathSprites[0];
            }

            return deathSprites[0];
        }

        private static bool TryCreateFramesFromDeathSheet(Sprite sheetSprite, out Sprite[] frames)
        {
            frames = System.Array.Empty<Sprite>();
            if (!IsHorizontalDeathSheet(sheetSprite) || sheetSprite.texture == null)
            {
                return false;
            }

            Rect sheetRect = sheetSprite.rect;
            int frameSize = Mathf.RoundToInt(sheetRect.height);
            int frameCount = Mathf.RoundToInt(sheetRect.width) / frameSize;
            if (frameCount <= 1)
            {
                return false;
            }

            frames = new Sprite[frameCount];
            for (int i = 0; i < frameCount; i++)
            {
                Rect frameRect = new Rect(
                    sheetRect.x + frameSize * i,
                    sheetRect.y,
                    frameSize,
                    frameSize);

                frames[i] = Sprite.Create(
                    sheetSprite.texture,
                    frameRect,
                    new Vector2(0.5f, 0.5f),
                    sheetSprite.pixelsPerUnit,
                    0,
                    SpriteMeshType.FullRect);
                frames[i].name = $"{sheetSprite.name}_{i}";
            }

            return true;
        }

        private static bool IsHorizontalDeathSheet(Sprite sprite)
        {
            if (sprite == null)
            {
                return false;
            }

            int width = Mathf.RoundToInt(sprite.rect.width);
            int height = Mathf.RoundToInt(sprite.rect.height);
            return height > 0 && width >= height * 2 && width % height == 0;
        }
    }
}
