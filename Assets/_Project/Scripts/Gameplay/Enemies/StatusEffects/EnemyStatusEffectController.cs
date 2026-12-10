using System.Collections.Generic;
using UnityEngine;

namespace Necrocis
{
    [DisallowMultipleComponent]
    public partial class EnemyStatusEffectController : MonoBehaviour
    {
        [SerializeField] private bool enableDebugLogs;

        private EnemyController enemy;

        private float stunEndTime;
        private float vulnerabilityEndTime;
        private float damageTakenIncreaseRatio;

        private bool resumeWaitersReserved;
        private EnemyStatusVisualOverlay statusVisualOverlay;

        public bool IsStunned => Time.time < stunEndTime;

        public void Initialize(EnemyController owner)
        {
            enemy = owner;
        }

        public void ResetEffects()
        {
            resumeWaitersReserved = false;
            ResetSlowClock();
            ResetDot(poison);
            ResetDot(bleed);
            stunEndTime = 0f;
            vulnerabilityEndTime = 0f;
            damageTakenIncreaseRatio = 0f;

            if (enemy != null && enemy.Stats != null)
            {
                enemy.Stats.RemoveModifiersFromSource(this);
            }

            RefreshStatusVisuals();
        }

        public float GetIncomingDamageMultiplier()
        {
            if (damageTakenIncreaseRatio > 0f && Time.time >= vulnerabilityEndTime)
            {
                damageTakenIncreaseRatio = 0f;
                vulnerabilityEndTime = 0f;
            }

            return 1f + Mathf.Max(0f, damageTakenIncreaseRatio);
        }

        public void ApplyStun(float duration)
        {
            if (enemy != null && enemy.IsBossEncounter) duration *= 0.25f;
            if (duration <= 0f)
            {
                return;
            }

            float newEndTime = Time.time + duration;
            if (newEndTime > stunEndTime)
            {
                stunEndTime = newEndTime;
            }

            if (enableDebugLogs)
            {
                Debug.Log($"[EnemyStatus] Stun applied to {EnemyName} for {duration:0.##}s");
            }
        }

        public void ApplyDamageTakenIncrease(float increaseRatio, float duration)
        {
            if (increaseRatio <= 0f || duration <= 0f)
            {
                return;
            }

            damageTakenIncreaseRatio = Mathf.Max(damageTakenIncreaseRatio, increaseRatio);

            float newEndTime = Time.time + duration;
            if (newEndTime > vulnerabilityEndTime)
            {
                vulnerabilityEndTime = newEndTime;
            }

            if (enableDebugLogs)
            {
                Debug.Log($"[EnemyStatus] Damage taken increased on {EnemyName} by {increaseRatio * 100f:0.#}% for {duration:0.##}s");
            }
        }

        private void RefreshStatusVisuals()
        {
            bool poisoned = poison.HasActive(includeCysts: false);
            bool frozen = IsFrozenVisualActive;
            bool bleeding = IsBleeding;
            if (!poisoned && !frozen && !bleeding && statusVisualOverlay == null)
            {
                return;
            }

            ResolveStatusOverlay();
            statusVisualOverlay?.Refresh(poisoned, frozen, bleeding);
        }

        private void OnDisable()
        {
            ResetEffects();
        }

        private void ResolveStatusOverlay()
        {
            if (statusVisualOverlay != null || enemy == null)
            {
                return;
            }

            statusVisualOverlay = enemy.GetComponent<EnemyStatusVisualOverlay>();
            if (statusVisualOverlay == null)
            {
                statusVisualOverlay = enemy.gameObject.AddComponent<EnemyStatusVisualOverlay>();
            }

            statusVisualOverlay.Initialize(enemy);
        }

        private string EnemyName => enemy != null ? enemy.gameObject.name : gameObject.name;
    }

    [DisallowMultipleComponent]
    public class EnemyStatusVisualOverlay : MonoBehaviour
    {
        private static readonly Color PoisonColor = new Color(0.22f, 0.95f, 0.3f, 0.56f);
        private static readonly Color BleedColor = new Color(1f, 0.12f, 0.16f, 0.56f);

        private EnemyController owner;
        private SpriteRenderer sourceRenderer;
        private SpriteRenderer poisonOverlay;
        private float lastPoisonPulse = float.NegativeInfinity;

        private float lastBleedPulse = float.NegativeInfinity;
        private LineRenderer bleedMark;
        private static readonly Vector2[] DropShape = {
            new Vector2(0, .66f), new Vector2(.36f, -.03f), new Vector2(.23f, -.34f),
            new Vector2(-.23f, -.34f), new Vector2(-.36f, -.03f)
        };
        private bool showBleedMark;
        private Transform artRoot;
        private EnemyColdWake coldWake;

        internal void PulseBleed() => lastBleedPulse = Time.time;
        internal void PulsePoison() => lastPoisonPulse = Time.time;
        private SpriteRenderer bleedOverlay;

        public void Initialize(EnemyController enemy)
        {
            owner = enemy;
            ResolveSourceRenderer();
        }

        public void Refresh(bool poisoned, bool frozen, bool bleeding)
        {
            ResolveSourceRenderer();

            if (sourceRenderer == null)
            {
                enabled = false;
                return;
            }

            if (poisoned && poisonOverlay == null)
            {
                poisonOverlay = CreateOverlayRenderer("PoisonOverlay", PoisonColor, 0.01f);
            }

            if (frozen && coldWake == null) coldWake = new EnemyColdWake(transform);
            if (!frozen) coldWake?.Clear();

            if (bleeding && bleedOverlay == null)
            {
                bleedOverlay = CreateOverlayRenderer("BleedOverlay", BleedColor, 0.03f);
                // Closed teardrop beside the sprite remains readable when body tints overlap.
                var mark = new GameObject("BleedMark");
                mark.transform.SetParent(transform, false);
                mark.layer = sourceRenderer.gameObject.layer;
                bleedMark = mark.AddComponent<LineRenderer>();
                bleedMark.useWorldSpace = true;
                bleedMark.alignment = LineAlignment.View;
                bleedMark.loop = true;
                bleedMark.positionCount = DropShape.Length;
                bleedMark.sharedMaterial = TextureSpriteCache.GetSpriteMaterial();
            }

            showBleedMark = bleeding;
            if (!poisoned) lastPoisonPulse = float.NegativeInfinity;
            if (poisonOverlay != null) poisonOverlay.enabled = poisoned;
            if (!bleeding) lastBleedPulse = float.NegativeInfinity;
            if (bleedOverlay != null)
            {
                bleedOverlay.enabled = bleeding && !poisoned;
                bleedMark.enabled = bleeding;
            }
            enabled = poisoned || frozen || bleeding;
        }

        private void LateUpdate()
        {
            ResolveSourceRenderer();
            if (sourceRenderer == null || sourceRenderer.sprite == null || !sourceRenderer.gameObject.activeInHierarchy)
            {
                if (artRoot != null) artRoot.gameObject.SetActive(false);
                if (bleedMark != null) bleedMark.enabled = false;
                coldWake?.Clear();
                return;
            }
            SyncAnchor();
            if (coldWake != null && owner.StatusEffects.IsFrozenVisualActive)
                coldWake.Update(sourceRenderer, owner.StatusEffects.ColdSlowRatio);

            if (poisonOverlay != null && poisonOverlay.enabled)
            {
                SyncOverlay(poisonOverlay);
                float pulse = Mathf.Clamp01(1f - (Time.time - lastPoisonPulse) / .16f);
                poisonOverlay.color = Color.Lerp(PoisonColor, new Color(.65f, 1f, .25f, .82f), pulse);
            }
            if (showBleedMark)
            {
                if (bleedOverlay.enabled) SyncOverlay(bleedOverlay);
                float pulse = Mathf.Clamp01(1f - (Time.time - lastBleedPulse) / .16f);
                bleedOverlay.color = Color.Lerp(BleedColor, new Color(1f, .42f, .42f, .78f), pulse);
                var sprite = sourceRenderer.sprite;
                bleedMark.enabled = sprite != null;
                if (sprite != null)
                {
                    var bounds = EnemyStatusSpriteBounds.Get(sprite);
                    var body = sourceRenderer.transform;
                    var size = Vector3.Scale(bounds.size, body.lossyScale);
                    float height = Mathf.Clamp(Mathf.Min(Mathf.Abs(size.x), Mathf.Abs(size.y)) * .18f, .10f, .72f);
                    float right = sourceRenderer.flipX ? -bounds.min.x : bounds.max.x;
                    var edge = body.TransformPoint(new Vector3(right, sourceRenderer.flipY ? -bounds.center.y : bounds.center.y, 0));
                    Vector3 center = edge + body.right * (height * .57f);
                    for (int i = 0; i < DropShape.Length; i++)
                        bleedMark.SetPosition(i, center + height * (body.right * DropShape[i].x + body.up * DropShape[i].y));
                    bleedMark.widthMultiplier = height * .14f;
                    bleedMark.startColor = bleedMark.endColor = Color.Lerp(new Color(1f, .23f, .28f), Color.white, pulse);
                    bleedMark.sortingLayerID = sourceRenderer.sortingLayerID;
                    bleedMark.sortingOrder = sourceRenderer.sortingOrder + 3;
                }
            }
        }

        private void OnDisable()
        {
            if (poisonOverlay != null) poisonOverlay.enabled = false;
            coldWake?.Clear();
            if (bleedOverlay != null) bleedOverlay.enabled = false;
            if (bleedMark != null) bleedMark.enabled = false;
        }

        private void ResolveSourceRenderer()
        {
            if (owner == null) owner = GetComponent<EnemyController>();
            sourceRenderer = owner != null ? owner.StatusBody : null;
            if (sourceRenderer == null) return;
            if (artRoot == null)
            {
                artRoot = new GameObject("StatusArtwork").transform;
                artRoot.SetParent(transform, false);
            }
        }

        // The receiving collider may be on a pooled proxy and the animated body on another
        // GameObject. Keep FX owned by the recipient while following the actual displayed pose.
        private void SyncAnchor()
        {
            if (!artRoot.gameObject.activeSelf) artRoot.gameObject.SetActive(true);
            Transform body = sourceRenderer.transform;
            artRoot.SetPositionAndRotation(body.position, body.rotation);
            Vector3 parentScale = transform.lossyScale, scale = body.lossyScale;
            artRoot.localScale = new Vector3(scale.x / Mathf.Max(.0001f, Mathf.Abs(parentScale.x)),
                scale.y / Mathf.Max(.0001f, Mathf.Abs(parentScale.y)), scale.z / Mathf.Max(.0001f, Mathf.Abs(parentScale.z)));
        }

        private SpriteRenderer CreateOverlayRenderer(string name, Color color, float scaleOffset)
        {
            GameObject overlayObject = new GameObject(name);
            overlayObject.layer = sourceRenderer.gameObject.layer;
            overlayObject.transform.SetParent(artRoot, false);
            overlayObject.transform.localPosition = Vector3.zero;
            overlayObject.transform.localRotation = Quaternion.identity;
            overlayObject.transform.localScale = Vector3.one;

            SpriteRenderer renderer = overlayObject.AddComponent<SpriteRenderer>();
            renderer.enabled = false;
            renderer.color = color;
            renderer.sortingLayerID = sourceRenderer.sortingLayerID;
            renderer.sortingOrder = sourceRenderer.sortingOrder + 1;
            overlayObject.transform.localScale = Vector3.one * (1f + scaleOffset);
            return renderer;
        }

        private void SyncOverlay(SpriteRenderer overlay)
        {
            if (overlay == null || sourceRenderer == null)
            {
                return;
            }

            overlay.sprite = sourceRenderer.enabled ? sourceRenderer.sprite : null;
            overlay.flipY = sourceRenderer.flipY;
            overlay.flipX = sourceRenderer.flipX;
            overlay.sortingLayerID = sourceRenderer.sortingLayerID;
            overlay.sortingOrder = sourceRenderer.sortingOrder + 1;
        }
    }

    // Imported sprites can have generous transparent margins. Cache the drawn outline once
    // per animation frame so status marks sit next to the artwork rather than its cell.
    internal static class EnemyStatusSpriteBounds
    {
        private static readonly Dictionary<Sprite, Bounds> Cache = new Dictionary<Sprite, Bounds>();
        private static readonly List<Vector2> Outline = new List<Vector2>();

        internal static Bounds Get(Sprite sprite)
        {
            if (Cache.TryGetValue(sprite, out var bounds)) return bounds;
            Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
            Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
            for (int i = 0; i < sprite.GetPhysicsShapeCount(); i++)
            {
                sprite.GetPhysicsShape(i, Outline);
                foreach (var point in Outline) { min = Vector2.Min(min, point); max = Vector2.Max(max, point); }
                Outline.Clear();
            }
            if (min.x > max.x)
                foreach (var point in sprite.vertices) { min = Vector2.Min(min, point); max = Vector2.Max(max, point); }
            bounds = sprite.bounds;
            if (max.x > min.x && max.y > min.y) bounds.SetMinMax(min, max);
            Cache.Add(sprite, bounds);
            return bounds;
        }
    }

}
