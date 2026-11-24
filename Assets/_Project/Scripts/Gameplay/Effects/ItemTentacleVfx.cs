using System;
using UnityEngine;
using static Necrocis.ItemCompanionResources;

namespace Necrocis
{
    [DisallowMultipleComponent]
    internal sealed class ItemTentacleVfx : MonoBehaviour
    {
        private const int PointCount = 17;
        private const float StrikeDuration = 0.32f;
        private static readonly Func<GameObject> CreateEffect = Create;
        private readonly Vector3[] points = new Vector3[PointCount];
        private LineRenderer strand;
        private SpriteRenderer snare;
        private float snareScale;
        private PlayerItemCombatEffects owner;
        private EnemyHitLife boundTarget;
        private Vector3 impactPoint;
        private bool binding;
        private float startedAt;
        private float duration;

        internal static void PlayStrike(PlayerItemCombatEffects owner, Vector3 hitPosition)
        {
            var effect = Acquire();
            effect.impactPoint = hitPosition + Vector3.up * 0.4f;
            effect.Begin(owner, false, StrikeDuration);
        }

        internal static void PlayBind(PlayerItemCombatEffects owner, EnemyHitLife target, float duration)
        {
            // Damage callbacks can retire or reuse the enemy before the visual starts.
            if (!target.IsActiveCandidate || target.Enemy.IsDead) return;
            var effect = Acquire();
            effect.boundTarget = target;
            effect.Begin(owner, true, duration);
        }

        private static ItemTentacleVfx Acquire()
            => RuntimePool.Acquire("PlayerItem.AnimatedTentacle", CreateEffect).GetComponent<ItemTentacleVfx>();

        private static GameObject Create()
        {
            var root = new GameObject("ItemTentacle");
            var effect = root.AddComponent<ItemTentacleVfx>();
            effect.strand = root.AddComponent<LineRenderer>();
            effect.strand.useWorldSpace = true;
            effect.strand.alignment = LineAlignment.View;
            effect.strand.textureMode = LineTextureMode.Stretch;
            effect.strand.positionCount = PointCount;

            var wrap = new GameObject("TentacleWrap");
            wrap.transform.SetParent(root.transform, false);
            effect.snare = wrap.AddComponent<SpriteRenderer>();
            effect.snare.sprite = TextureSpriteCache.LoadResourceSprite(TentacleColonyEffectPath);
            effect.snare.sortingOrder = 5225;
            effect.snareScale = TextureSpriteCache.GetUniformScaleForWorldSize(effect.snare.sprite, 1.05f);
            return root;
        }

        private void Begin(PlayerItemCombatEffects source, bool isBind, float lifetime)
        {
            owner = source;
            binding = isBind;
            startedAt = Time.time;
            duration = Mathf.Max(0.01f, lifetime);
            strand.sharedMaterial = TextureSpriteCache.GetResourceSpriteMaterial(
                binding ? TentacleColonyConnectionEffectPath : OrganTentacleEffectPath);
            strand.sortingOrder = binding ? 4900 : 5230;
            strand.startWidth = binding ? 0.31f : 0.64f;
            strand.endWidth = binding ? 0.25f : 0.38f;
            snare.enabled = binding;
            Pose(0f);
        }

        private void LateUpdate()
        {
            float age = Time.time - startedAt;
            if (age >= duration || owner == null || !owner.isActiveAndEnabled
                || !owner.HasItem(binding ? PlayerItemIds.TentacleColonyId : PlayerItemIds.OrganTentacleId)
                || (binding && (!boundTarget.IsActiveCandidate || boundTarget.Enemy.IsDead)))
            {
                RuntimePool.Release(gameObject);
                return;
            }
            Pose(age);
        }

        private void Pose(float age)
        {
            Vector3 root = owner.GetPlayerVisualCenter();
            Camera view = DontStarveCamera.GetActiveCamera();
            Vector3 end;
            float bend;
            float alpha;
            if (binding)
            {
                root += Vector3.up * 0.15f;
                end = boundTarget.Enemy.transform.position + Vector3.up * 0.4f;
                float tighten = Mathf.SmoothStep(0f, 1f, age / 0.12f);
                float pulse = Mathf.Sin(age * 12f);
                bend = Mathf.Lerp(0.22f, 0.085f, tighten) + 0.02f * pulse;
                alpha = Mathf.Clamp01((duration - age) / 0.12f);
                snare.transform.position = end;
                if (view != null) snare.transform.rotation = view.transform.rotation;
                snare.transform.localScale = Vector3.one * (snareScale * Mathf.Lerp(0.35f, 1f, tighten) * (1f + 0.05f * pulse));
                snare.color = new Color(1f, 1f, 1f, 0.78f * alpha);
            }
            else
            {
                // A quick thrust reaches the recorded hit, then the loose tendon curls back.
                float extend = Mathf.SmoothStep(0.14f, 1f, age / 0.065f);
                float recoil = Mathf.InverseLerp(0.11f, StrikeDuration, age);
                float reach = extend * (1f - Mathf.SmoothStep(0f, 1f, recoil));
                end = Vector3.Lerp(root, impactPoint, reach);
                bend = 0.04f + 0.25f * (1f - reach);
                alpha = 1f - recoil * recoil;
            }

            Vector3 delta = end - root;
            Vector3 side = Vector3.Cross(view != null ? view.transform.forward : Vector3.forward, delta).normalized;
            float amplitude = Mathf.Min(delta.magnitude, 4f) * bend;
            for (int i = 1; i < PointCount - 1; i++)
            {
                float u = i / (PointCount - 1f);
                float wave = Mathf.Sin(u * Mathf.PI) * Mathf.Sin(u * 5f - age * 14f);
                points[i] = root + delta * u + side * (amplitude * wave);
            }
            points[0] = root;
            points[PointCount - 1] = end;
            strand.SetPositions(points);
            strand.startColor = strand.endColor = new Color(1f, 1f, 1f, alpha);
        }

        private void OnDisable()
        {
            owner = null;
            boundTarget = default;
        }
    }
}
