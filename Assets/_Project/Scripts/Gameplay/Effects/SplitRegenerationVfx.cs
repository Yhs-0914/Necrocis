using UnityEngine;

namespace Necrocis
{
    internal sealed class SplitRegenerationVfx : MonoBehaviour
    {
        private const int CellCount = 8;
        private readonly SpriteRenderer[] cells = new SpriteRenderer[CellCount];
        private SpriteRenderer pulse;
        private Transform owner;
        private PlayerItemCombatEffects items;
        private float started;

        internal static void Play(Transform owner, PlayerItemCombatEffects items)
        {
            var root = RuntimePool.Acquire("PlayerItem.SplitRegeneration", Create);
            var effect = root.GetComponent<SplitRegenerationVfx>();
            effect.owner = owner;
            effect.items = items;
            effect.started = Time.time;
            effect.Pose(0f);
        }

        private static GameObject Create()
        {
            var root = new GameObject("SplitRegenerationFx");
            var effect = root.AddComponent<SplitRegenerationVfx>();
            effect.pulse = effect.AddSprite("Membrane", CombatVfxResources.GetRingSprite(), 5100);
            for (int i = 0; i < CellCount; i++)
                effect.cells[i] = effect.AddSprite("Cell", CombatVfxResources.GetBloodDropSprite(), 5101);
            return root;
        }

        private SpriteRenderer AddSprite(string label, Sprite sprite, int order)
        {
            var renderer = new GameObject(label).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(transform, false);
            renderer.sprite = sprite;
            renderer.sortingOrder = order;
            return renderer;
        }

        private void LateUpdate()
        {
            float t = (Time.time - started) / 0.95f;
            if (t >= 1f || owner == null || !owner.gameObject.activeInHierarchy)
            {
                owner = null;
                items = null;
                RuntimePool.Release(gameObject);
                return;
            }
            Pose(t);
        }

        private void Pose(float t)
        {
            var camera = DontStarveCamera.GetActiveCamera();
            transform.SetPositionAndRotation(items != null ? items.GetPlayerVisualCenter() : owner.position + Vector3.up * 0.6f,
                camera != null ? camera.transform.rotation : Quaternion.identity);
            for (int i = 0; i < CellCount; i++)
            {
                float phase = Mathf.Clamp01((t - 0.016f * (i % 4)) / 0.7f);
                float outward = Mathf.SmoothStep(0f, 1f, phase / 0.36f);
                float inward = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.36f, 1f, phase));
                float angle = i * 2f * Mathf.PI / CellCount + 0.55f * outward + 1.2f * inward;
                Vector3 axis = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f);
                var cell = cells[i];
                float spread = outward * (1f - inward);
                cell.transform.localPosition = axis * ((0.75f + 0.22f * (i % 2)) * spread);
                cell.transform.localRotation = Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg - 90f + 180f * inward);
                cell.transform.localScale = new Vector3(0.17f, 0.29f, 1f) * (0.6f + 0.4f * spread);
                cell.color = new Color(1f, 0.23f + 0.55f * inward, 0.36f + 0.32f * inward,
                    Mathf.Clamp01(phase * 14f) * (1f - inward * inward));
            }
            float wave = Mathf.InverseLerp(0.63f, 1f, t);
            float diameter = Mathf.Lerp(0.12f, 2.25f, 1f - (1f - wave) * (1f - wave));
            pulse.transform.localScale = Vector3.one * TextureSpriteCache.GetUniformScaleForWorldSize(pulse.sprite, diameter);
            pulse.color = new Color(1f, 0.76f, 0.68f, Mathf.Clamp01(wave * 9f) * (1f - wave));
        }
    }
}
