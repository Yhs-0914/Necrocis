using System.Collections.Generic;
using UnityEngine;

namespace Necrocis
{
    public sealed class PlayerBioSummon : MonoBehaviour
    {
        public enum SummonKind
        {
            InfectedHost,
            Spore
        }

        private IItemCompanionOwner owner;
        private SpriteRenderer spriteRenderer;
        private EnemyController target;
        private uint targetGeneration;
        private float damage;
        private double expireTime;
        private bool sharedDamageSource;
        private SpriteRenderer sporeBody;
        private double bornAt;
        private float searchRadius;
        private float attackRadius;
        private float attackInterval;
        private float nextAttackTime;
        private float moveSpeed;
        private bool destroyOnAttack;
        private Sprite idleSprite;
        private Sprite[] attackSprites;
        private InfectedHostVisual hostVisual;
        private float groundOffset;
        internal bool HasExpired => Time.timeAsDouble >= expireTime;
        private float attackVisualEndTime;
        private float attackVisualFrameTime;
        private uint healthGeneration;
        private HealthEffectSource damageSource;
        private readonly HashSet<EnemyLogicalLife> healthRecipients = new HashSet<EnemyLogicalLife>();

        public SummonKind Kind { get; private set; }

        public void Initialize(
            IItemCompanionOwner owner,
            SummonKind kind,
            Sprite sprite,
            Sprite[] attackSprites,
            Vector3 visualScale,
            Color color,
            float damage,
            float lifetime,
            float searchRadius,
            float attackRadius,
            float attackInterval,
            bool destroyOnAttack, Sprite[] moveFrames = null, HealthEffectSource? source = null)
        {
            RetireHealthSource();
            unchecked { healthGeneration++; }
            sharedDamageSource = source.HasValue;
            damageSource = source ?? HealthEffectSource.ForOwner(this, "bio-summon/attack", healthGeneration);
            this.owner = owner;
            Kind = kind;
            this.damage = Mathf.Max(0f, damage);
            this.searchRadius = Mathf.Max(0.1f, searchRadius);
            this.attackRadius = Mathf.Max(0.1f, attackRadius);
            this.attackInterval = Mathf.Max(0.05f, attackInterval);
            this.destroyOnAttack = destroyOnAttack;
            this.attackSprites = attackSprites;
            target = null;
            nextAttackTime = 0f;
            attackVisualEndTime = 0f;
            attackVisualFrameTime = 0f;
            moveSpeed = kind == SummonKind.Spore ? 5.2f : 3.2f;
            bornAt = Time.timeAsDouble;
            expireTime = bornAt + Mathf.Max(0.1f, lifetime);

            if (spriteRenderer == null)
            {
                spriteRenderer = ItemEffectVisuals.GetOrAddSpriteRenderer(gameObject);
            }
            idleSprite = sprite != null ? sprite : TextureSpriteCache.GetCircleSprite();
            spriteRenderer.sprite = idleSprite;
            spriteRenderer.color = color;
            spriteRenderer.sortingOrder = kind == SummonKind.Spore ? 5100 : 5050;
            spriteRenderer.enabled = false;
            transform.localScale = visualScale;
            SyncBillboard();

            if (kind == SummonKind.InfectedHost)
            {
                if (sporeBody != null) sporeBody.gameObject.SetActive(false);
                if (hostVisual == null)
                {
                    var child = new GameObject("InfectedBody");
                    child.transform.SetParent(transform, false);
                    hostVisual = child.AddComponent<InfectedHostVisual>();
                }
                hostVisual.Show(idleSprite, moveFrames, attackSprites, color, spriteRenderer.sortingOrder);
            }
            else
            {
                if (hostVisual != null) hostVisual.gameObject.SetActive(false);
                if (sporeBody == null)
                {
                    var child = new GameObject("SporeJumper");
                    child.transform.SetParent(transform, false);
                    sporeBody = child.AddComponent<SpriteRenderer>();
                }
                sporeBody.gameObject.SetActive(true);
                sporeBody.sprite = idleSprite;
                sporeBody.sortingOrder = spriteRenderer.sortingOrder;
                sporeBody.color = color;
                sporeBody.flipX = false;
                AnimateSpore(Vector3.zero);
            }
            var biome = BiomeManager.Active;
            groundOffset = biome != null ? transform.position.y - biome.GetGroundHeight(transform.position) : 0f;
        }

        private void Update()
        {
            if ((owner == null || !owner.IsAvailable) || HasExpired)
            {
                ReleaseToPool();
                return;
            }

            if (Time.timeScale <= 0) return;
            if (Kind != SummonKind.InfectedHost) UpdateAttackVisual();
            if (!ItemEnemyQueries.IsTargetable(target)||target.SpawnGeneration!=targetGeneration)
            {
                target = owner.FindClosestEnemy(transform.position, searchRadius);
                targetGeneration=target!=null?target.SpawnGeneration:0;
            }

            if (!ItemEnemyQueries.IsTargetable(target))
            {
                DriftAroundOwner();
                return;
            }

            Vector3 toTarget = target.transform.position - transform.position;
            toTarget.y = 0f;
            bool pouncing = Kind == SummonKind.Spore && toTarget.sqrMagnitude <= attackRadius * attackRadius;
            float attackDistance = pouncing ? Mathf.Min(.25f, attackRadius) : attackRadius;
            if (toTarget.sqrMagnitude > attackDistance * attackDistance)
            {
                float speed = pouncing ? 2f * moveSpeed : moveSpeed;
                Move(Vector3.ClampMagnitude(toTarget, speed * Time.deltaTime));
                return;
            }

            if (Kind == SummonKind.InfectedHost) hostVisual.Animate(Vector3.zero);
            if (Time.time < nextAttackTime)
            {
                return;
            }

            nextAttackTime = Time.time + attackInterval;
            if (Kind == SummonKind.InfectedHost)
            {
                hostVisual.Strike(toTarget);
                hostVisual.Animate(Vector3.zero);
            }
            else StartAttackVisual();
            uint generation = healthGeneration;
            if (!sharedDamageSource && target.LogicalLife != null) healthRecipients.Add(target.LogicalLife);
            Vector3 impact = Kind == SummonKind.Spore ? target.transform.position + Vector3.up * .24f : transform.position;
            target.TakeCompanionDamage(damage, damageSource);
            if (generation != healthGeneration || !isActiveAndEnabled) return;
            if (destroyOnAttack)
            {
                SporeDustBurst.Play(impact);
                ReleaseToPool();
            }
        }

        public void ReleaseToPool()
        {
            IItemCompanionOwner currentOwner = owner;
            owner = null;
            target = null;
            if (currentOwner != null && currentOwner.IsAvailable)
            {
                currentOwner.ReleaseBioSummon(this);
                return;
            }

            RuntimePool.Release(gameObject);
        }

        private void StartAttackVisual()
        {
            if (attackSprites == null || attackSprites.Length == 0)
            {
                return;
            }

            attackVisualEndTime = Time.time + 0.35f;
            attackVisualFrameTime = Time.time;
            sporeBody.sprite = attackSprites[0] != null ? attackSprites[0] : idleSprite;
        }

        private void UpdateAttackVisual()
        {
            if (attackSprites == null || attackSprites.Length == 0 || Time.time >= attackVisualEndTime)
            {
                if (sporeBody != null && sporeBody.sprite != idleSprite)
                {
                    sporeBody.sprite = idleSprite;
                }

                return;
            }

            float frameDuration = 0.35f / Mathf.Max(1, attackSprites.Length);
            if (Time.time < attackVisualFrameTime + frameDuration)
            {
                return;
            }

            int frameIndex = Mathf.Clamp(
                Mathf.FloorToInt((0.35f - Mathf.Max(0f, attackVisualEndTime - Time.time)) / frameDuration),
                0,
                attackSprites.Length - 1);
            attackVisualFrameTime = Time.time;
            if (attackSprites[frameIndex] != null)
            {
                sporeBody.sprite = attackSprites[frameIndex];
            }
        }

        private void DriftAroundOwner()
        {
            if ((owner == null || !owner.IsAvailable))
            {
                return;
            }

            Vector3 home = owner.OwnerTransform.position;
            Vector3 toHome = home - transform.position;
            toHome.y = 0f;
            if (toHome.sqrMagnitude <= 1.8f * 1.8f)
            {
                if (Kind == SummonKind.InfectedHost) hostVisual.Animate(Vector3.zero);
                else AnimateSpore(Vector3.zero);
                return;
            }

            Move(toHome.normalized * moveSpeed * 0.5f * Time.deltaTime);
        }

        private void Move(Vector3 step)
        {
            Vector3 next = transform.position + step;
            var biome = BiomeManager.Active;
            if (biome != null)
            {
                var tile = biome.WorldToGrid(next);
                if (!biome.IsWalkable(tile.x, tile.y)) next = transform.position;
                next.y = biome.GetGroundHeight(next) + groundOffset;
            }
            Vector3 travel = next - transform.position;
            if (Kind == SummonKind.InfectedHost) hostVisual.Animate(travel);
            else AnimateSpore(travel);
            transform.position = next;
        }

        private void AnimateSpore(Vector3 travel)
        {
            bool hopping = travel.sqrMagnitude > .00001f;
            float phase = Mathf.Repeat((float)(Time.timeAsDouble - bornAt) * (hopping ? 3.8f : 1.7f), 1);
            float lift = Mathf.Sin(Mathf.PI * phase);
            float height = .20f + lift * (hopping ? .30f : .08f);
            sporeBody.transform.position = transform.position + Vector3.up * height;
            sporeBody.transform.localScale = new Vector3(1.10f - .16f * lift, .83f + .23f * lift, 1);
            float side = Vector3.Dot(travel, transform.right);
            if (Mathf.Abs(side) > .001f) sporeBody.flipX = side < 0;
        }

        private void SyncBillboard()
        {
            Camera activeCamera = DontStarveCamera.GetActiveCamera();
            if (activeCamera != null)
            {
                transform.rotation = activeCamera.transform.rotation;
            }
        }

        private void RetireHealthSource()
        {
            foreach (var recipient in healthRecipients)recipient.RemoveHealthSource(damageSource);
            healthRecipients.Clear();
        }

        private void OnDisable()
        {
            RetireHealthSource();
            unchecked { healthGeneration++; }
            owner = null;
            target = null;
            attackSprites = null;
        }
    }
}
