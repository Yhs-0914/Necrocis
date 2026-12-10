using System;
using UnityEngine;

namespace Necrocis
{
    internal interface IAcidPuddleOwner
    {
        HealthEffectSource Source { get; }
        bool IsCurrent { get; }
        void TrackRecipient(EnemyLogicalLife life);
        void Detach(AcidPuddle puddle);
        void Clear();
    }

    public sealed class AcidPuddle : MonoBehaviour
    {
        private const string PoolName = "PlayerItem.AcidPuddle";
        private static readonly Func<GameObject> CreateFunc = CreatePuddleObject;
        private IAcidPuddleOwner owner;
        private float tickDamage, radius, tickInterval, nextTickTime, startTime, lifeDuration, expiresAt;
        private SpriteRenderer visualRenderer;
        private uint healthGeneration;
        private HealthEffectSource damageSource;
        private bool applyingTick;

        internal static AcidPuddle CreateOwned(Vector3 position, AcidItemCatalog.Definition definition, AcidItemEffects owner)
        {
            GameObject obj = RuntimePool.Acquire(PoolName, CreateFunc);
            if (obj == null || !obj.TryGetComponent(out AcidPuddle puddle)) { RuntimePool.Release(obj); return null; }
            obj.transform.SetPositionAndRotation(position + Vector3.up * .05f, Quaternion.identity);
            obj.transform.localScale = Vector3.one;
            puddle.Initialize(owner, definition.Radius, definition.Duration, definition.TickInterval, definition.TickDamage);
            return puddle;
        }

        private void Initialize(IAcidPuddleOwner newOwner, float radius, float duration, float interval, float damage)
        {
            owner?.Detach(this);
            unchecked { healthGeneration++; }
            owner = newOwner; damageSource = owner.Source;
            tickDamage = damage; this.radius = radius; tickInterval = interval;
            lifeDuration = duration; startTime = Time.time; expiresAt = startTime + lifeDuration;
            nextTickTime = startTime + tickInterval; applyingTick = false;
            EnsureVisual();
            visualRenderer.sprite = GroundStatusArt.AcidPool;
            visualRenderer.sortingOrder = 1200;
            visualRenderer.enabled = true;
            visualRenderer.transform.localScale = Vector3.one * (2f * radius / visualRenderer.sprite.bounds.size.x);
            UpdateVisual();
        }

        internal void Refresh(float damage, float duration)
        {
            tickDamage = Mathf.Max(tickDamage, damage);
            lifeDuration = duration; startTime = Time.time; expiresAt = startTime + duration;
            // A new hit renews the full lifetime, never the pending damage deadline.
            UpdateVisual();
        }

        private void OnDisable()
        {
            var previous = owner; owner = null; previous?.Detach(this);
            unchecked { healthGeneration++; }
            if (visualRenderer != null) visualRenderer.enabled = false;
        }

        private bool IsCurrent(uint generation) => healthGeneration == generation && isActiveAndEnabled && owner != null;

        private void Update()
        {
            if (owner == null) { RuntimePool.Release(gameObject); return; }
            if (!owner.IsCurrent) { owner.Clear(); return; }
            if (applyingTick || Time.timeScale <= Mathf.Epsilon) return;
            uint generation = healthGeneration;
            float cutoff = Mathf.Min(Time.time, expiresAt);
            while (nextTickTime <= cutoff + .000001f && Time.timeScale > Mathf.Epsilon)
            {
                nextTickTime += tickInterval;
                ApplyTickDamage();
                if (!IsCurrent(generation)) return;
                if (!owner.IsCurrent) { owner.Clear(); return; }
            }
            if (Time.timeScale <= Mathf.Epsilon) return;
            if (Time.time >= expiresAt) { RuntimePool.Release(gameObject); return; }
            UpdateVisual();
        }

        private void ApplyTickDamage()
        {
            if (applyingTick || owner == null || !owner.IsCurrent) return;
            uint generation = healthGeneration;
            Vector3 origin = transform.position;
            float radiusSquared = radius * radius;
            applyingTick = true;
            try
            {
                // A death callback may remove or pool an enemy while the same tick hits others.
                using var targets = EnemyHitLife.CaptureOwned(EnemyController.ActiveEnemyControllers);
                for (int i = 0; i < targets.Length; i++)
                {
                    var life = targets[i]; var enemy = life.Enemy;
                    if (!life.IsCurrent || enemy == null || enemy.IsDead) continue;
                    Vector3 delta = enemy.transform.position - origin; delta.y = 0;
                    if (delta.sqrMagnitude > radiusSquared) continue;
                    owner.TrackRecipient(enemy.LogicalLife);
                    enemy.TakeDamage(tickDamage, damageSource);
                    if (!IsCurrent(generation)) return;
                    if (!owner.IsCurrent) { owner.Clear(); return; }
                }
            }
            finally { applyingTick = false; }
        }

        private void EnsureVisual()
        {
            if (visualRenderer != null) return;
            var art = new GameObject("AcidSurface"); art.transform.SetParent(transform, false);
            art.transform.localRotation = Quaternion.Euler(90, 0, 0);
            visualRenderer = art.AddComponent<SpriteRenderer>();
        }

        private void UpdateVisual()
        {
            if (visualRenderer == null) return;
            float fade = Mathf.Clamp01((expiresAt - Time.time) / .6f);
            visualRenderer.color = new Color(1f, 1f, 1f, .52f * fade);
        }

        private static GameObject CreatePuddleObject()
        {
            var obj = new GameObject("AcidPuddle"); obj.AddComponent<AcidPuddle>(); return obj;
        }
    }
}
