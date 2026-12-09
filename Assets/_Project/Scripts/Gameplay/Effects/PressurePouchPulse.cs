using UnityEngine;

namespace Necrocis
{
    internal sealed class PressurePouchPulse : MonoBehaviour
    {
        private const string PoolName = "PlayerItem.PressurePouch";
        private const float Duration = .28f;
        private static readonly System.Func<GameObject> Create = CreatePulse;
        private SpriteRenderer ring;
        private float elapsed;
        private float size;

        internal static void Play(Vector3 origin)
        {
            var obj = RuntimePool.Acquire(PoolName, Create);
            var pulse = obj.GetComponent<PressurePouchPulse>();
            float ground = PlayerWorldBindings.ResolveSurface?.Invoke()?.GetGroundHeight(origin) ?? origin.y;
            pulse.transform.SetPositionAndRotation(new Vector3(origin.x, ground + .065f, origin.z),
                Quaternion.Euler(90f, 0f, 0f));
            pulse.elapsed = 0f;
            pulse.size = 2f * PressurePouchRuntime.Radius /
                (pulse.ring.sprite.bounds.size.x * CombatVfxResources.RingRadiusFraction);
            pulse.Render(0f);
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            if (elapsed >= Duration)
            {
                RuntimePool.Release(gameObject);
                return;
            }
            Render(elapsed / Duration);
        }

        private void Render(float progress)
        {
            float expansion = 1f - Mathf.Pow(1f - progress, 3f);
            transform.localScale = Vector3.one * size * Mathf.Lerp(.25f, 1f, expansion);
            ring.color = new Color(1f, .83f, .43f, Mathf.Lerp(.95f, 0f, progress * progress));
        }

        private static GameObject CreatePulse()
        {
            var obj = new GameObject("PressurePouchPulse");
            var pulse = obj.AddComponent<PressurePouchPulse>();
            pulse.ring = obj.AddComponent<SpriteRenderer>();
            pulse.ring.sprite = CombatVfxResources.GetRingSprite();
            pulse.ring.sortingOrder = 1201;
            return obj;
        }
    }
}
