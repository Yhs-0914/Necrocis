using System;
using UnityEngine;

namespace Necrocis
{
    [DisallowMultipleComponent]
    internal sealed class ExplosiveBloodCellVfx : MonoBehaviour
    {
        private const float Lifetime = 0.36f;
        private const int DropCount = 7;
        private static readonly Func<GameObject> CreateEffect = Create;
        private readonly SpriteRenderer[] drops = new SpriteRenderer[DropCount];
        private readonly Vector3[] paths = new Vector3[DropCount];
        private SpriteRenderer core;
        private SpriteRenderer wave;
        private float coreScale;
        private float waveScale;
        private float radius;
        private Vector3 contactOffset;
        private float startedAt;

        internal static void Play(Vector3 center, float radius, Vector3? beamContact = null)
        {
            var root = RuntimePool.Acquire("PlayerItem.BloodCellBurst", CreateEffect);
            root.GetComponent<ExplosiveBloodCellVfx>().Begin(center, radius, beamContact);
        }

        private static GameObject Create()
        {
            var root = new GameObject("ExplosiveBloodCellFx");
            var effect = root.AddComponent<ExplosiveBloodCellVfx>();
            var tissue = TextureSpriteCache.LoadResourceSprite("ItemEffects/explosive_blood_cell_effect");
            effect.core = effect.AddSprite("Rupture", tissue != null ? tissue : CombatVfxResources.GetStarSprite(), 5101);
            effect.wave = effect.AddSprite("PressureWave", CombatVfxResources.GetRingSprite(), 5099);
            effect.wave.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            for (int i = 0; i < DropCount; i++)
                effect.drops[i] = effect.AddSprite("BloodDrop", CombatVfxResources.GetBloodDropSprite(), 5102);
            return root;
        }

        private SpriteRenderer AddSprite(string spriteName, Sprite sprite, int order)
        {
            var child = new GameObject(spriteName);
            child.transform.SetParent(transform, false);
            var renderer = child.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            return renderer;
        }

        private void Begin(Vector3 center, float blastRadius, Vector3? beamContact)
        {
            transform.position = center + Vector3.up * 0.08f;
            contactOffset = beamContact.GetValueOrDefault(transform.position) - transform.position;
            core.transform.localPosition = contactOffset;
            radius = blastRadius;
            startedAt = Time.time;
            coreScale = TextureSpriteCache.GetUniformScaleForWorldSize(core.sprite, radius * 1.15f);
            // The bright ridge in the shared ring texture is at 72% of its radius.
            waveScale = TextureSpriteCache.GetUniformScaleForWorldSize(wave.sprite, 2f * radius / 0.72f);
            float angle = Mathf.Repeat(startedAt * 59f + center.x * 31f + center.z * 17f, 360f);
            for (int i = 0; i < DropCount; i++)
            {
                float reach = 0.73f + 0.09f * (i % 4);
                paths[i] = Quaternion.Euler(0f, angle + i * 137.5f, 0f) * Vector3.forward * (radius * reach);
            }
            Pose(0f);
        }

        private void LateUpdate()
        {
            float t = (Time.time - startedAt) / Lifetime;
            if (t >= 1f)
            {
                RuntimePool.Release(gameObject);
                return;
            }
            Pose(t);
        }

        private void Pose(float t)
        {
            Camera camera = DontStarveCamera.GetActiveCamera();
            Quaternion facing = camera != null ? camera.transform.rotation : Quaternion.identity;
            float burst = Mathf.Clamp01(t / 0.55f);
            float spread = 1f - (1f - t) * (1f - t);
            core.transform.rotation = facing;
            core.transform.localScale = Vector3.one * (coreScale * Mathf.Lerp(0.18f, 1f, 1f - (1f - burst) * (1f - burst)));
            core.color = new Color(1f, 1f - 0.32f * burst, 1f - 0.27f * burst, 1f - burst * burst);

            float waveTravel = 1f - Mathf.Pow(1f - Mathf.Clamp01(t / 0.78f), 3f);
            wave.transform.localScale = Vector3.one * (waveScale * Mathf.Lerp(0.08f, 1f, waveTravel));
            wave.color = new Color(0.96f, 0.25f, 0.22f, 0.57f * (1f - Mathf.SmoothStep(0f, 1f, t)));

            Vector3 right = facing * Vector3.right;
            Vector3 up = facing * Vector3.up;
            for (int i = 0; i < DropCount; i++)
            {
                float height = radius * (0.14f + 0.055f * (i % 3));
                Vector3 arc = Vector3.up * (4f * height);
                Vector3 velocity = paths[i] * (2f * (1f - t)) + arc * (1f - 2f * t) - contactOffset * (2f * t);
                // The bulb is at the bottom of the sprite. Point it along the flight path.
                float tilt = Mathf.Atan2(Vector3.Dot(velocity, right), -Vector3.Dot(velocity, up)) * Mathf.Rad2Deg;
                var drop = drops[i];
                drop.transform.localPosition = contactOffset * (1f - t * t) + paths[i] * spread + arc * (t * (1f - t));
                drop.transform.rotation = facing * Quaternion.Euler(0f, 0f, tilt);
                float size = radius * (0.17f + 0.025f * (i % 3)) * (1f - 0.58f * t);
                drop.transform.localScale = new Vector3(size * 0.72f, size * (1.35f - 0.35f * t), 1f);
                drop.color = new Color(1f - 0.22f * t, 0.24f - 0.16f * t, 0.16f,
                    1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.52f, 1f, t)));
            }
        }
    }
}
