using UnityEngine;
using static Necrocis.ItemCompanionResources;

namespace Necrocis
{
    public sealed class PlayerBloodDrone : MonoBehaviour
    {
        private IItemCompanionOwner owner;
        private SpriteRenderer spriteRenderer;
        private float angle;
        private float nextFireTime;
        private float lastShotTime;
        private Vector3 shotDirection;
        private float restingScale;
        private SpriteRenderer chamber;
        private uint healthGeneration;
        private HealthEffectSource damageSource;

        public void Initialize(IItemCompanionOwner owner)
        {
            this.owner = owner;
            unchecked { healthGeneration++; }
            damageSource = owner is PlayerItemCombatEffects items ? items.GetItemHealthEffectSource("blood_drone", "projectile") : HealthEffectSource.ForOwner(this, "blood-drone/projectile", healthGeneration);
            angle = 0f;
            nextFireTime = 0f;
            lastShotTime = float.NegativeInfinity;
            shotDirection = Vector3.zero;

            if (spriteRenderer == null)
            {
                spriteRenderer = ItemEffectVisuals.GetOrAddSpriteRenderer(gameObject);
            }

            Sprite droneSprite = TextureSpriteCache.LoadResourceSprite(BloodDroneEffectPath);
            spriteRenderer.sprite = droneSprite != null ? droneSprite : TextureSpriteCache.GetCircleSprite();
            spriteRenderer.color = droneSprite != null ? Color.white : new Color(0.95f, 0.08f, 0.18f, 0.92f);
            spriteRenderer.sortingOrder = 5300;
            spriteRenderer.enabled = true;
            restingScale = TextureSpriteCache.GetUniformScaleForWorldSize(spriteRenderer.sprite, 0.68f);
            if (chamber == null)
            {
                var glow = new GameObject("FiringChamber");
                glow.transform.SetParent(transform, false);
                chamber = glow.AddComponent<SpriteRenderer>();
                chamber.sprite = CombatVfxResources.GetSoftCircleSprite();
                chamber.sortingOrder = spriteRenderer.sortingOrder + 1;
                glow.transform.localScale = Vector3.one * (0.34f / restingScale);
            }
            Pose(owner.OwnerTransform.position + Vector3.right * Mathf.Max(0.2f, owner.BloodDroneOrbitRadius) + Vector3.up * 0.45f);
        }

        public void ClearOwner()
        {
            owner = null;
        }

        private void Update()
        {
            if ((owner == null || !owner.IsAvailable))
            {
                RuntimePool.Release(gameObject);
                return;
            }

            angle += Time.deltaTime * 170f;
            float radians = angle * Mathf.Deg2Rad;
            Vector3 offset = new Vector3(Mathf.Cos(radians), 0f, Mathf.Sin(radians)) * Mathf.Max(0.2f, owner.BloodDroneOrbitRadius);
            Vector3 orbitPosition = owner.OwnerTransform.position + offset + Vector3.up * 0.45f;
            if (Time.time >= nextFireTime) TryFire(orbitPosition);
            Pose(orbitPosition);
        }

        private void TryFire(Vector3 orbitPosition)
        {
            EnemyController target = owner.FindClosestEnemy(orbitPosition, Mathf.Max(0.1f, owner.BloodDroneTargetRadius), preferNormal: true);
            if (target == null)
            {
                return;
            }

            nextFireTime = Time.time + Mathf.Max(0.1f, owner.BloodDroneFireInterval);
            float damage = owner.GetCompanionBaseDamage() * Mathf.Max(0.05f, owner.BloodDroneDamageMultiplier);
            shotDirection = Vector3.ProjectOnPlane(target.transform.position - orbitPosition, Vector3.up).normalized;
            lastShotTime = Time.time;
            PlayerBioProjectile.Spawn(orbitPosition, target, damage, new Color(1f, 0.05f, 0.16f, 0.95f), damageSource);
        }

        private void Pose(Vector3 orbitPosition)
        {
            float recovery = Mathf.Clamp01((Time.time - lastShotTime) / 0.18f);
            float kick = (1f - recovery) * (1f - recovery);
            transform.position = orbitPosition - shotDirection * (0.14f * kick);
            Camera activeCamera = DontStarveCamera.GetActiveCamera();
            if (activeCamera != null)
            {
                float tilt = Vector3.Dot(shotDirection, activeCamera.transform.right) * kick * 12f;
                transform.rotation = activeCamera.transform.rotation * Quaternion.Euler(0f, 0f, tilt);
            }
            float breath = 0.035f * Mathf.Sin(angle * Mathf.Deg2Rad * 2f);
            transform.localScale = restingScale * new Vector3(1f + breath + 0.20f * kick, 1f - breath - 0.18f * kick, 1f);
            chamber.enabled = kick > 0.01f;
            chamber.color = new Color(1f, 0.66f, 0.48f, kick);
        }

        private void OnDisable()
        {
            owner = null;
        }
    }
}
