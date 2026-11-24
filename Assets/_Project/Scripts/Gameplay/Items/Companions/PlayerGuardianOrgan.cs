using System.Collections.Generic;
using UnityEngine;
using static Necrocis.ItemCompanionResources;

namespace Necrocis
{
    public sealed class PlayerGuardianOrgan : MonoBehaviour
    {
        private IItemCompanionOwner owner;
        private SpriteRenderer spriteRenderer;
        private float angle;
        private float nextBlockTime;
        private float rechargeDuration;
        private float restingScale;
        private float filamentRadius;
        private LineRenderer filament;
        private Vector3 cameraRight = Vector3.right;
        private Vector3 cameraUp = Vector3.up;

        public void Initialize(IItemCompanionOwner owner)
        {
            this.owner = owner;
            angle = 0f;
            nextBlockTime = 0f;
            rechargeDuration = 0f;

            if (spriteRenderer == null)
            {
                spriteRenderer = ItemEffectVisuals.GetOrAddSpriteRenderer(gameObject);
            }

            Sprite guardianSprite = TextureSpriteCache.LoadResourceSprite(GuardianOrganEffectPath);
            spriteRenderer.sprite = guardianSprite != null ? guardianSprite : TextureSpriteCache.GetCircleSprite();
            spriteRenderer.color = guardianSprite != null ? Color.white : new Color(0.68f, 0.82f, 1f, 0.95f);
            spriteRenderer.sortingOrder = 5350;
            spriteRenderer.enabled = true;
            restingScale = TextureSpriteCache.GetUniformScaleForWorldSize(spriteRenderer.sprite, 0.82f);
            transform.localScale = Vector3.one * restingScale;
            if (filament == null) CreateChargeFilament();
            filament.enabled = false;
            filamentRadius = 0.49f / restingScale;
            CacheCameraBasis();
            transform.position = owner.GetPlayerVisualCenter() + cameraRight * Mathf.Max(0.2f, owner.GuardianOrganOrbitRadius);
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

            angle += Time.deltaTime * 260f;
            float radians = angle * Mathf.Deg2Rad;
            Vector3 center = owner.GetPlayerVisualCenter();
            Vector3 offset = (cameraRight * Mathf.Cos(radians) + cameraUp * Mathf.Sin(radians)) * Mathf.Max(0.2f, owner.GuardianOrganOrbitRadius);
            transform.position = center + offset;
            if (Time.time >= nextBlockTime) TryBlockProjectile();
            UpdateRecharge();
        }

        private void TryBlockProjectile()
        {
            IReadOnlyList<EnemyProjectile> projectiles = EnemyProjectile.ActiveEnemyProjectiles;
            float blockRadius = Mathf.Max(0.1f, owner.GuardianOrganBlockRadius);
            float blockRadiusSqr = blockRadius * blockRadius;

            for (int i = projectiles.Count - 1; i >= 0; i--)
            {
                EnemyProjectile projectile = projectiles[i];
                if (projectile == null || !projectile.IsLaunched)
                {
                    continue;
                }

                Vector3 toProjectile = projectile.transform.position - transform.position;
                toProjectile.y = 0f;
                if (toProjectile.sqrMagnitude > blockRadiusSqr)
                {
                    continue;
                }

                Vector3 contact = projectile.transform.position;
                Vector3 outward = -projectile.FlightDirection;
                if (outward.sqrMagnitude < 0.0001f) outward = contact - transform.position;
                rechargeDuration = Mathf.Max(0.1f, owner.GuardianOrganCooldown);
                nextBlockTime = Time.time + rechargeDuration;
                projectile.Deflect();
                GuardianBlockVfx.Play(contact, outward);
                return;
            }
        }

        private void CreateChargeFilament()
        {
            var child = new GameObject("ChargeFilament");
            child.transform.SetParent(transform, false);
            filament = child.AddComponent<LineRenderer>();
            filament.useWorldSpace = false;
            filament.sharedMaterial = CombatVfxResources.GetLineMaterial();
            filament.sortingOrder = spriteRenderer.sortingOrder - 1;
            filament.startWidth = 0.022f;
            filament.endWidth = 0.04f;
            filament.numCapVertices = 2;
            filament.startColor = new Color(0.28f, 0.62f, 0.57f, 0.62f);
            filament.endColor = new Color(0.83f, 1f, 0.90f, 0.92f);
            filament.positionCount = 27;
        }

        private void UpdateRecharge()
        {
            if (rechargeDuration <= 0f) return;
            float remaining = nextBlockTime - Time.time;
            float charge = Mathf.Clamp01(1f - remaining / rechargeDuration);
            filament.enabled = remaining > 0f;
            if (filament.enabled)
            {
                for (int i = 0; i < filament.positionCount; i++)
                {
                    float u = i / (filament.positionCount - 1f);
                    float a = (90f - 360f * charge * u) * Mathf.Deg2Rad;
                    filament.SetPosition(i, new Vector3(Mathf.Cos(a), Mathf.Sin(a), 0f) * filamentRadius);
                }
            }

            float recovery = Mathf.SmoothStep(0f, 1f, charge);
            spriteRenderer.color = Color.Lerp(new Color(0.55f, 0.56f, 0.66f, 0.78f), Color.white, recovery);
            float readyPulse = Mathf.Sin(Mathf.Clamp01(-remaining / 0.28f) * Mathf.PI);
            transform.localScale = Vector3.one * (restingScale * (0.84f + 0.16f * recovery + 0.16f * readyPulse));
            if (remaining <= -0.28f) rechargeDuration = 0f;
        }

        private void CacheCameraBasis()
        {
            Camera activeCamera = DontStarveCamera.GetActiveCamera();
            if (activeCamera != null)
            {
                cameraRight = activeCamera.transform.right;
                cameraUp = activeCamera.transform.up;
                transform.rotation = activeCamera.transform.rotation;
            }
            else
            {
                cameraRight = Vector3.right;
                cameraUp = Vector3.up;
                transform.rotation = Quaternion.identity;
            }
        }

        private void OnDisable()
        {
            owner = null;
        }
    }
}
