using UnityEngine;

namespace Necrocis
{
    // Visual only. All damage is delivered to the selected enemy by the spore itself.
    internal sealed class SporeDustBurst : MonoBehaviour
    {
        private const float Duration = .30f;
        private readonly SpriteRenderer[] grains = new SpriteRenderer[8];
        private double started;

        internal static void Play(Vector3 point)
        {
            var obj = RuntimePool.Acquire(ItemCompanionResources.SporeBurstVisualPoolName, Create);
            if (obj == null) return;
            obj.transform.position = point;
            var camera = DontStarveCamera.GetActiveCamera();
            if (camera != null) obj.transform.rotation = camera.transform.rotation;
            var burst = obj.GetComponent<SporeDustBurst>();
            burst.started = Time.timeAsDouble;
            burst.Draw(0);
        }

        private static GameObject Create()
        {
            var obj = new GameObject("SporeDustBurst");
            var burst = obj.AddComponent<SporeDustBurst>();
            for (int i = 0; i < burst.grains.Length; i++)
            {
                var grain = new GameObject("SporeDust");
                grain.transform.SetParent(obj.transform, false);
                var sprite = grain.AddComponent<SpriteRenderer>();
                sprite.sprite = TextureSpriteCache.GetCircleSprite();
                sprite.sortingOrder = 5150;
                burst.grains[i] = sprite;
            }
            return obj;
        }

        private void Update()
        {
            float phase = (float)((Time.timeAsDouble - started) / Duration);
            if (phase >= 1) RuntimePool.Release(gameObject);
            else Draw(phase);
        }

        private void Draw(float phase)
        {
            for (int i = 0; i < grains.Length; i++)
            {
                float angle = i * 2 * Mathf.PI / grains.Length + .17f;
                float radius = .10f + (.62f + (i % 3) * .10f) * phase;
                var grain = grains[i];
                grain.transform.localPosition = new Vector3(Mathf.Cos(angle) * radius, Mathf.Sin(angle) * radius + .16f * phase, 0);
                grain.transform.localScale = Vector3.one * (.15f - .075f * phase);
                Color color = i % 3 == 0 ? new Color(.90f,.62f,1f) : new Color(1f,.79f,.31f);
                color.a = 1 - phase;
                grain.color = color;
            }
        }
    }
}
