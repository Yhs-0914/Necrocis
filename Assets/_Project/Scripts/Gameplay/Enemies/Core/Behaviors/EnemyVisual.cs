using System.Collections.Generic;
using UnityEngine;

namespace Necrocis
{
    public partial class EnemyController
    {
        public void AlignPatternFeetToGround()
        {
            if (billboard != null && config.useBillboard)
                billboard.ResetBaseLocalPosition(Vector3.down * billboard.YOffset);
            else if (visualRoot != null) visualRoot.localPosition = Vector3.zero;
        }

        public void SetPatternFrame(Sprite frame)
        {
            if (spriteRenderer == null || frame == null || deathAnimPlaying || IsDead) return;
            Sprite resolved = patternDirections != null ? patternDirections.Resolve(frame, patternFacing) : frame;
            animatedSprite.Stop();
            animatedSprite.enabled = false;
            currentLoopFrames = null;
            usingMoveAnimation = true;
            patternSourceFrame = frame;
            spriteRenderer.sprite = resolved;
        }

        public void SetPatternFacing(Vector3 direction, bool authoredFacingLeft = true)
        {
            if (spriteRenderer == null || patternFacingLocked || deathAnimPlaying || IsDead) return;
            if (ApplyPatternDirection(direction)) return;
            direction.y = 0;
            Camera camera = DontStarveCamera.GetActiveCamera();
            float horizontal = camera != null ? Vector3.Dot(direction, camera.transform.right) : direction.x;
            if (Mathf.Abs(horizontal) <= .01f) return; // Keep the last side when the target is directly above/below.
            spriteRenderer.flipX = authoredFacingLeft ? horizontal > 0 : horizontal < 0;
        }

        public void UpdateFacingDirection()
        {
            if (spriteRenderer == null || playerTransform == null) return;
            UpdateFacingFromVector(playerTransform.position - GetCurrentPosition());
        }


        public void DisableCollider()
        {
            if (boxCollider != null) boxCollider.enabled = false;
        }

        private float deathElapsed, deathDuration, deathOpacity;
        private bool fadeOnly;

        internal void TickDeathFade(float deltaTime)
        {
            deathElapsed += deltaTime;
            float t = Mathf.Clamp01(deathElapsed / deathDuration);
            if (spriteRenderer != null)
            {
                Color color = spriteRenderer.color;
                float fade = Mathf.InverseLerp(fadeOnly ? .1f : .62f, 1f, t);
                color.a = deathOpacity * Mathf.SmoothStep(1f, 0f, fade);
                spriteRenderer.color = color;
            }
            if (fadeOnly && t >= 1f) deathAnimPlaying = false;
        }

        public void PlayDeathAnimation(System.Action onComplete)
        {
            Sprite[] deathFrames = ResolvePatternDeathFrames(config != null ? config.deathSprites : null);
            deathElapsed = 0f;
            deathOpacity = spriteRenderer != null ? spriteRenderer.color.a : 1f;
            fadeOnly = deathFrames == null || deathFrames.Length == 0;
            deathDuration = fadeOnly ? .18f : Mathf.Max(.01f, deathFrames.Length * config.deathAnimationSpeed);
            if (fadeOnly)
            {
                if (animatedSprite != null) animatedSprite.Stop();
                deathAnimPlaying = spriteRenderer != null && spriteRenderer.sprite != null;
                onComplete?.Invoke();
                return;
            }

            deathAnimPlaying = true;
            usingMoveAnimation = false;
            currentLoopFrames = null;
            animatedSprite.enabled = true;
            animatedSprite.PlayOneShot(deathFrames, config.deathAnimationSpeed, () =>
            {
                deathAnimPlaying = false;
                onComplete?.Invoke();
            });
        }


        public void SetIdleAnimation()
        {
            usingMoveAnimation = false;
            ApplyAnimation(GetIdleFrames());
        }


        public void SetMoveAnimation()
        {
            usingMoveAnimation = true;
            ApplyAnimation(GetMoveFrames());
        }


        private void ApplyAnimation(Sprite[] frames)
        {
            if (spriteRenderer == null) return;

            if (frames == null || frames.Length == 0)
            {
                animatedSprite.Stop();
                animatedSprite.enabled = false;
                currentLoopFrames = null;
                return;
            }

            if (currentLoopFrames == frames && animatedSprite.enabled && animatedSprite.IsPlaying)
            {
                return;
            }

            currentLoopFrames = frames;

            if (frames.Length == 1)
            {
                animatedSprite.Stop();
                animatedSprite.enabled = false;
                spriteRenderer.sprite = frames[0];
                return;
            }

            animatedSprite.enabled = true;
            animatedSprite.SetFrames(frames, config.animationSpeed);
            animatedSprite.Play();
        }


        private Sprite[] GetIdleFrames()
        {
            Sprite[] frames = GetDirectionalFrames(config.idleSprites, config.idleSpritesUp, config.idleSpritesDown);
            if (HasFrames(frames))
            {
                return frames;
            }

            return GetDirectionalFrames(config.moveSprites, config.moveSpritesUp, config.moveSpritesDown);
        }


        private Sprite[] GetMoveFrames()
        {
            Sprite[] frames = GetDirectionalFrames(config.moveSprites, config.moveSpritesUp, config.moveSpritesDown);
            if (HasFrames(frames))
            {
                return frames;
            }

            return GetDirectionalFrames(config.idleSprites, config.idleSpritesUp, config.idleSpritesDown);
        }


        private Sprite[] GetDirectionalFrames(Sprite[] sideFrames, Sprite[] upFrames, Sprite[] downFrames)
        {
            switch (facingDirection)
            {
                case 0:
                    return HasFrames(upFrames) ? upFrames : sideFrames;
                case 3:
                    return HasFrames(downFrames) ? downFrames : sideFrames;
                default:
                    return sideFrames;
            }
        }


        private static bool HasFrames(Sprite[] frames)
        {
            return frames != null && frames.Length > 0;
        }

        internal Vector3 LogicalFacingDirection => facingDirection switch
        {
            0 => Vector3.forward,
            1 => Vector3.right,
            2 => Vector3.left,
            _ => Vector3.back
        };


        private void UpdateFacingFromVector(Vector3 direction)
        {
            direction.y = 0f;
            if (direction.sqrMagnitude <= 0.000001f)
            {
                return;
            }

            int nextDirection = GetPlanarDirection(direction);
            bool changed = nextDirection != facingDirection;
            facingDirection = nextDirection;
            ApplyFacingFlip();

            if (changed && !attackAnimPlaying && !deathAnimPlaying)
            {
                if (usingMoveAnimation)
                {
                    ApplyAnimation(GetMoveFrames());
                }
                else
                {
                    ApplyAnimation(GetIdleFrames());
                }
            }
        }


        private int GetPlanarDirection(Vector3 direction)
        {
            if (Mathf.Abs(direction.x) >= Mathf.Abs(direction.z))
            {
                return direction.x >= 0f ? 1 : 2;
            }

            return direction.z >= 0f ? 0 : 3;
        }


        private void ApplyFacingFlip()
        {
            if (spriteRenderer == null)
            {
                return;
            }

            if (facingDirection == 1)
            {
                spriteRenderer.flipX = false;
                return;
            }

            if (facingDirection == 2)
            {
                spriteRenderer.flipX = true;
                return;
            }

            if (HasDirectionalFramesForFacing())
            {
                spriteRenderer.flipX = false;
            }
        }


        private bool HasDirectionalFramesForFacing()
        {
            if (config == null)
            {
                return false;
            }

            if (facingDirection == 0)
            {
                return HasFrames(config.idleSpritesUp) || HasFrames(config.moveSpritesUp);
            }

            if (facingDirection == 3)
            {
                return HasFrames(config.idleSpritesDown) || HasFrames(config.moveSpritesDown);
            }

            return false;
        }


        private void SyncHeight()
        {
            if (config == null) return;
            IEnemyWorldQueries world = WorldQueries;
            if (world == null || !world.HasTerrain) return;

            Vector3 position = GetCurrentPosition();
            Vector2Int grid = world.WorldToCell(position);
            if (!hasCachedGroundHeight || grid != cachedGroundGrid)
            {
                cachedGroundGrid = grid;
                cachedGroundHeight = world.GetGroundHeight(grid) + config.heightOffset;
                hasCachedGroundHeight = true;
            }

            if (Mathf.Abs(position.y - cachedGroundHeight) > 0.0001f)
            {
                position.y = cachedGroundHeight;
                SetPosition(position);
            }
        }


        private void EnsureComponents()
        {
            if (visualRoot == null)
            {
                Transform child = transform.Find("Visual");
                if (child == null)
                {
                    GameObject visualObject = new GameObject("Visual");
                    child = visualObject.transform;
                    child.SetParent(transform, false);
                }
                visualRoot = child;
            }

            spriteRenderer = GetOrAddComponent<SpriteRenderer>(visualRoot.gameObject);
            animatedSprite = GetOrAddComponent<SpriteFrameAnimator>(visualRoot.gameObject);
            billboard = GetOrAddComponent<Billboard>(visualRoot.gameObject);
            ySort = GetOrAddComponent<SpriteYSort>(visualRoot.gameObject);
            body = GetOrAddComponent<Rigidbody>(gameObject);
            boxCollider = GetOrAddComponent<BoxCollider>(gameObject);
            stats = GetOrAddComponent<CharacterStats>(gameObject);
            statusEffectController = GetOrAddComponent<EnemyStatusEffectController>(gameObject);
            enemySkillBridge = GetOrAddComponent<EnemySkillBridge>(gameObject);
            contactDamage = GetOrAddComponent<EnemyContactDamage>(gameObject);
        }

        private void ConfigureStats()
        {
            if (stats == null || config == null)
            {
                return;
            }

            EnemyDifficultyBalance balance = DifficultyBalanceService.GetEnemyBalance(IsBossEncounter);
            statConfigurationBuffer.Clear();
            statConfigurationBuffer.Add(new CharacterStatValue(
                CharacterStatType.MoveSpeed,
                Balance != null ? Balance.Current.MoveSpeed : config.moveSpeed * Mathf.Max(0.01f, balance.moveSpeed)));
            statConfigurationBuffer.Add(new CharacterStatValue(
                CharacterStatType.MaxHealth,
                Balance != null ? Mathf.Max(1f, Balance.Current.MaxHealth) : config.maxHealth * Mathf.Max(0.01f, balance.maxHealth)));
            statConfigurationBuffer.Add(new CharacterStatValue(CharacterStatType.AttackPower, Balance != null ? Balance.Current.AttackPower : config.attackDamage));

            List<CharacterStatValue> additionalStats = config.additionalBaseStats;
            if (additionalStats != null)
            {
                for (int i = 0; i < additionalStats.Count; i++)
                {
                    CharacterStatType type = additionalStats[i].statType;
                    if (Balance != null && (type == CharacterStatType.MaxHealth || type == CharacterStatType.AttackPower || type == CharacterStatType.MoveSpeed)) continue;
                    statConfigurationBuffer.Add(additionalStats[i]);
                }
            }

            stats.ClearModifiers();
            stats.ConfigureBaseStats(statConfigurationBuffer, true);
            InitializePlayerLevelHealthScaling();
        }


        private void ApplyVisualSetup()
        {
            visualRoot.localPosition = Vector3.zero;
            visualRoot.localRotation = Quaternion.identity;
            visualRoot.localScale = config.scale;
            spriteRenderer.sortingOrder = config.sortingOrder;
            spriteRenderer.flipX = false;

            // 엘리트 틴트 색상 적용
            spriteRenderer.color = (config.isElite && config.tintColor != Color.white)
                ? config.tintColor
                : Color.white;

            billboard.enabled = config.useBillboard;
            if (config.useBillboard)
            {
                billboard.ResetBaseLocalPosition(Vector3.zero);
                billboard.SetUpdateMode(Billboard.UpdateMode.Once);
            }

            ySort.enabled = config.useYSort;
            if (config.useYSort)
            {
                ySort.Configure(SpriteYSort.WorldDynamicBaseSortingOrder, true, SpriteYSort.WorldDynamicMinSortingOrder);
                ySort.SetUpdateMode(SpriteYSort.UpdateMode.Continuous);
            }
        }


        private void ApplyPhysicsSetup()
        {
            body.useGravity = false;
            body.isKinematic = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            body.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            body.constraints = RigidbodyConstraints.FreezeRotation;

            boxCollider.enabled = config.addCollider;
            boxCollider.isTrigger = config.isTrigger;
            boxCollider.size = config.colliderSize;
            boxCollider.center = config.colliderCenter;
        }

    }
}
