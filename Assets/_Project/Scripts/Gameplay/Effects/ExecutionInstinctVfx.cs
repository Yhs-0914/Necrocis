using UnityEngine;

namespace Necrocis
{
    internal sealed class ExecutionInstinctVfx : MonoBehaviour
    {
        private SpriteRenderer wound;
        private SpriteRenderer edge;
        private float start;
        private float span;
        private float duration;

        internal static void Play(Vector3 center, float size, bool bonus)
        {
            var root = RuntimePool.Acquire("PlayerItem.ExecutionInstinct", Create);
            var fx = root.GetComponent<ExecutionInstinctVfx>();
            root.transform.position = center;
            fx.start = Time.time;
            fx.duration = bonus ? 0.21f : 0.38f;
            fx.span = TextureSpriteCache.GetUniformScaleForWorldSize(fx.edge.sprite, size * (bonus ? 0.6f : 1f));
            fx.Pose(0f);
        }

        private static GameObject Create()
        {
            var root = new GameObject("ExecutionInstinctFx");
            var fx = root.AddComponent<ExecutionInstinctVfx>();
            fx.wound = fx.AddStroke("Incision", 5101);
            fx.edge = fx.AddStroke("Blade glint", 5102);
            return root;
        }

        private SpriteRenderer AddStroke(string label, int order)
        {
            var stroke = new GameObject(label).AddComponent<SpriteRenderer>();
            stroke.transform.SetParent(transform, false);
            stroke.sprite = CombatVfxResources.GetSlashSprite();
            stroke.sortingOrder = order;
            return stroke;
        }

        private void LateUpdate()
        {
            float t = (Time.time - start) / duration;
            if (t >= 1f) RuntimePool.Release(gameObject);
            else Pose(t);
        }

        private void Pose(float t)
        {
            var camera = DontStarveCamera.GetActiveCamera();
            transform.rotation = camera != null ? camera.transform.rotation : Quaternion.identity;
            float draw = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.34f));
            Vector3 diagonal = new Vector3(0.41f, 0.30f, 0f) * edge.sprite.bounds.size.x * span;
            wound.transform.localPosition = diagonal * (draw - 1f);
            wound.transform.localScale = Vector3.one * span * Mathf.Lerp(0.08f, 1f, draw);
            wound.color = new Color(0.96f, 0.08f, 0.19f, 1f - t * t);
            edge.transform.localPosition = diagonal * (2f * draw - 1f);
            edge.transform.localScale = Vector3.one * span * Mathf.Lerp(0.12f, 0.42f, draw);
            edge.color = new Color(1f, 0.91f, 0.79f, 1f - Mathf.SmoothStep(0f, 1f, t / 0.62f));
        }
    }
}
