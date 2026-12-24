using System;
using UnityEngine;

namespace Necrocis
{
    [DisallowMultipleComponent]
    internal sealed class GuardianBlockVfx : MonoBehaviour
    {
        private const float Lifetime = 0.34f;
        private static readonly Func<GameObject> CreateEffect = Create;
        private readonly SpriteRenderer[] splinters = new SpriteRenderer[5];
        private SpriteRenderer membrane;
        private SpriteRenderer flash;
        private float membraneScale;
        private float fractureX;
        private Vector3 outward;
        private float blockTime;

        internal static void Play(Vector3 contact, Vector3 outward)
        {
            var root = RuntimePool.Acquire(ItemCompanionResources.GuardianBlockVisualPoolName, CreateEffect);
            var effect = root.GetComponent<GuardianBlockVfx>();
            root.transform.position = contact;
            effect.outward = outward;
            effect.blockTime = Time.time;
            effect.Pose(0f);
        }

        private static GameObject Create()
        {
            var root = new GameObject("GuardianBlockVisual");
            var effect = root.AddComponent<GuardianBlockVfx>();
            var shell = TextureSpriteCache.LoadResourceSprite("ItemEffects/guardian_membrane");
            effect.membrane = effect.AddSprite("Membrane", shell, 5359);
            effect.membraneScale = TextureSpriteCache.GetUniformScaleForWorldSize(shell, 1.55f);
            // Pin the painted fracture near the outer edge to the actual contact point.
            effect.fractureX = shell != null ? shell.bounds.size.x * 0.45f : 0f;
            effect.flash = effect.AddSprite("FractureFlash", CombatVfxResources.GetStarSprite(), 5361);
            for (int i = 0; i < effect.splinters.Length; i++)
                effect.splinters[i] = effect.AddSprite("ShellSplinter", CombatVfxResources.GetFangSprite(), 5360);
            return root;
        }

        private SpriteRenderer AddSprite(string part, Sprite sprite, int order)
        {
            var child = new GameObject(part);
            child.transform.SetParent(transform, false);
            var renderer = child.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            return renderer;
        }

        private void LateUpdate()
        {
            float age = Time.time - blockTime;
            if (age >= Lifetime) RuntimePool.Release(gameObject);
            else Pose(age);
        }

        private void Pose(float age)
        {
            Camera camera = DontStarveCamera.GetActiveCamera();
            Quaternion face = camera != null ? camera.transform.rotation : Quaternion.identity;
            Vector3 local = Quaternion.Inverse(face) * outward;
            float tilt = Mathf.Atan2(local.y, local.x) * Mathf.Rad2Deg;
            transform.rotation = face * Quaternion.Euler(0f, 0f, tilt);

            float open = Mathf.SmoothStep(0f, 1f, age / 0.065f);
            float fade = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.13f, Lifetime, age));
            float width = membraneScale * Mathf.Lerp(0.36f, 1f, open) * (1f - 0.26f * fade);
            membrane.transform.localScale = new Vector3(width, membraneScale * Mathf.Lerp(0.46f, 1f, open), 1f);
            membrane.transform.localPosition = Vector3.left * (fractureX * width);
            membrane.color = new Color(1f, 1f, 1f, 1f - fade);

            float spark = 1f - Mathf.Clamp01(age / 0.14f);
            flash.transform.localScale = new Vector3(0.46f, 0.68f, 1f) * (0.25f + 0.75f * spark);
            flash.color = new Color(0.91f, 1f, 0.89f, spark * spark);

            float t = Mathf.Clamp01((age - 0.035f) / (Lifetime - 0.035f));
            float travel = 1f - (1f - t) * (1f - t);
            for (int i = 0; i < splinters.Length; i++)
            {
                var shard = splinters[i];
                float angle = -66f + i * 31f;
                Vector3 ray = Quaternion.Euler(0f, 0f, angle) * Vector3.right;
                float distance = 0.44f + 0.13f * (i % 3);
                shard.transform.localPosition = ray * (distance * travel);
                shard.transform.localRotation = Quaternion.Euler(0f, 0f, angle + 90f + (i - 2) * 35f * t);
                float size = (0.17f + 0.045f * (i % 3)) * (1f - 0.50f * t);
                shard.transform.localScale = new Vector3(size * 0.56f, size, 1f);
                Color tint = i % 2 == 0 ? new Color(0.61f, 0.96f, 0.9f) : new Color(1f, 0.85f, 0.65f);
                tint.a = Mathf.Clamp01(t * 12f) * (1f - t * t);
                shard.color = tint;
            }
        }
    }
}
