using UnityEngine;
using static Necrocis.ItemCompanionResources;

namespace Necrocis
{
    public sealed class PlayerBioProjectile : MonoBehaviour
    {
        private EnemyController target;
        private uint targetGeneration;
        private SpriteRenderer spriteRenderer;
        private SpriteRenderer glint;
        private TrailRenderer trail;
        private readonly SpriteRenderer[] splashes = new SpriteRenderer[3];
        private Vector3 direction;
        private Color bloodColor;
        private bool bursting;
        private float hitTime;
        private const float BurstDuration = 0.16f;
        private float damage;
        private const float FlightSpeed = 11f;
        private const float HitRadius = 0.45f;
        private float flightTimeLeft;
        private HealthEffectSource damageSource;

        public static void Spawn(Vector3 position, EnemyController target, float damage, Color color, HealthEffectSource source)
        {
            if (!ItemEnemyQueries.IsTargetable(target))
            {
                return;
            }

            GameObject projectileObject = RuntimePool.Acquire(BloodDroneProjectilePoolName, ItemCompanionRuntime.CreateBloodDroneProjectileFunc);
            if (projectileObject == null)
            {
                return;
            }

            projectileObject.name = "BloodDroneProjectile";
            projectileObject.transform.position = position;
            PlayerBioProjectile projectile = projectileObject.GetComponent<PlayerBioProjectile>();
            projectile.Initialize(target, damage, color, source);
        }

        private void Initialize(EnemyController target, float damage, Color color, HealthEffectSource source)
        {
            damageSource = source;
            this.target = target;
            targetGeneration=target.SpawnGeneration;
            this.damage = Mathf.Max(0f, damage);
            Vector3 toBody = CombatHitGeometry.EnemyBodyBounds(target).center - transform.position;
            flightTimeLeft = toBody.magnitude / FlightSpeed;
            bursting = false;
            bloodColor = color;
            if (spriteRenderer == null) CreateVisuals();

            spriteRenderer.sprite = CombatVfxResources.GetBloodDropSprite();
            spriteRenderer.color = color;
            transform.localScale = new Vector3(0.33f, 0.50f, 1f);
            glint.color = Color.Lerp(color, Color.white, 0.78f);
            glint.enabled = true;
            foreach (var splash in splashes) splash.enabled = false;
            trail.startColor = color;
            trail.endColor = new Color(color.r * 0.48f, color.g, color.b, 0f);
            trail.Clear();
            trail.emitting = true;
            direction = toBody.normalized;
            FaceDirection();
        }

        private void CreateVisuals()
        {
            spriteRenderer = ItemEffectVisuals.GetOrAddSpriteRenderer(gameObject);
            spriteRenderer.sortingOrder = 5320;
            glint = AddSprite("BloodHighlight", CombatVfxResources.GetSoftCircleSprite());
            glint.transform.localPosition = new Vector3(-0.1f, -0.23f, 0f);
            glint.transform.localScale = new Vector3(0.44f, 0.32f, 1f);
            for (int i = 0; i < splashes.Length; i++)
                splashes[i] = AddSprite("BloodSpatter", CombatVfxResources.GetBloodDropSprite());

            var tail = new GameObject("BloodTrail");
            tail.transform.SetParent(transform, false);
            trail = tail.AddComponent<TrailRenderer>();
            trail.sharedMaterial = CombatVfxResources.GetLineMaterial();
            trail.sortingOrder = spriteRenderer.sortingOrder - 1;
            trail.time = 0.085f;
            trail.minVertexDistance = 0.035f;
            trail.startWidth = 0.11f;
            trail.endWidth = 0f;
            trail.numCapVertices = 2;
        }

        private SpriteRenderer AddSprite(string spriteName, Sprite sprite)
        {
            var child = new GameObject(spriteName);
            child.transform.SetParent(transform, false);
            var renderer = child.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = spriteRenderer.sortingOrder + 1;
            return renderer;
        }

        private void FaceDirection()
        {
            Camera activeCamera = DontStarveCamera.GetActiveCamera();
            Quaternion facing = activeCamera != null ? activeCamera.transform.rotation : Quaternion.identity;
            Vector3 local = Quaternion.Inverse(facing) * direction;
            // The rounded end of the blood drop points down in the source sprite.
            float tilt = Mathf.Atan2(local.x, -local.y) * Mathf.Rad2Deg;
            transform.rotation = facing * Quaternion.Euler(0f, 0f, tilt);
        }

        private void Update()
        {
            if (bursting)
            {
                float t = (Time.time - hitTime) / BurstDuration;
                if (t >= 1f) ReleaseSelf();
                else PoseBurst(t);
                return;
            }
            if (RetiredItemHealthSources.Contains(damageSource) || !ItemEnemyQueries.IsTargetable(target) || target.SpawnGeneration != targetGeneration)
            {
                ReleaseSelf();
                return;
            }

            if (Time.deltaTime <= 0f) return;
            Vector3 aimPoint = CombatHitGeometry.EnemyBodyBounds(target).center;
            Vector3 toTarget = aimPoint - transform.position;
            if (toTarget.sqrMagnitude > 0.000001f) direction = toTarget.normalized;
            FaceDirection();

            // Keep the arrival time set at launch while following the locked enemy's movement.
            float fraction = flightTimeLeft <= Time.deltaTime ? 1f : Time.deltaTime / flightTimeLeft;
            flightTimeLeft -= Time.deltaTime;
            transform.position = Vector3.Lerp(transform.position, aimPoint, fraction);
            if ((aimPoint - transform.position).sqrMagnitude <= HitRadius * HitRadius)
            {
                EnemyController hit = target;
                target = null;
                // Commit the impact before damage callbacks can retire or reuse a combatant.
                bursting = true;
                hitTime = Time.time;
                trail.emitting = false;
                transform.position = aimPoint;
                glint.enabled = false;
                spriteRenderer.sprite = CombatVfxResources.GetSplatSprite();
                foreach (var splash in splashes) splash.enabled = true;
                PoseBurst(0f);
                hit.TakeCompanionDamage(damage, damageSource);
            }
        }

        private void PoseBurst(float t)
        {
            FaceDirection();
            float spread = 1f - (1f - t) * (1f - t);
            float size = Mathf.Lerp(0.32f, 0.58f, spread);
            transform.localScale = new Vector3(size, size, 1f);
            Color tint = bloodColor;
            tint.a *= 1f - t * t;
            spriteRenderer.color = tint;
            for (int i = 0; i < splashes.Length; i++)
            {
                float angle = (i - 1) * 48f;
                Quaternion turn = Quaternion.Euler(0f, 0f, angle);
                var splash = splashes[i];
                float distance = i == 1 ? 0.77f : 0.54f;
                splash.transform.localPosition = turn * Vector3.down * (distance * spread);
                splash.transform.localRotation = turn;
                splash.transform.localScale = new Vector3(0.24f, 0.43f, 1f) * (1f - 0.5f * t);
                splash.color = tint;
            }
        }

        private void ReleaseSelf()
        {
            target = null;
            RuntimePool.Release(gameObject);
        }

        private void OnDisable()
        {
            target = null;
            if (trail != null)
            {
                trail.emitting = false;
                trail.Clear();
            }
        }
    }
}
