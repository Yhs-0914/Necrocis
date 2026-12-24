using System;
using UnityEngine;

namespace Necrocis
{
    internal sealed class ParasiticBombRupture : MonoBehaviour
    {
        private const float FramesPerSecond = 60f;
        private const float AuthoredRadius = 4f;
        // The approved poses project a ground circle with this height-to-width ratio.
        internal const float GroundAspect = .555f;
        private static readonly Func<GameObject> Factory = Create;
        private static Sprite[] frames;

        private SpriteRenderer surface;
        private double started;
        private float radius;
        internal float Age => (float)(Time.timeAsDouble - started);
        internal float Radius => radius;
        internal Bounds Bounds => surface.bounds;
        internal Sprite Pose => surface.sprite;

        internal static void Play(Vector3 center, float radius)
        {
            if (frames == null)
            {
                frames = Resources.LoadAll<Sprite>("ItemEffects/parasitic_bomb_rupture");
                Array.Sort(frames, (a, b) => string.CompareOrdinal(a.name, b.name));
            }
            if (frames.Length == 0) return;

            var burst = RuntimePool.Acquire("PlayerItem.ParasiticBombRupture", Factory).GetComponent<ParasiticBombRupture>();
            burst.started = Time.timeAsDouble;
            burst.radius = radius;
            burst.transform.position = center + Vector3.up * .035f;
            float scale = radius / AuthoredRadius;
            burst.transform.localScale = new Vector3(scale, scale / GroundAspect, scale);
            burst.FaceCamera();
            burst.surface.sprite = frames[0];
            ParasiticBombRipple.Begin(burst);
        }

        private static GameObject Create()
        {
            var obj = new GameObject("ParasiticBombVisual");
            var burst = obj.AddComponent<ParasiticBombRupture>();
            burst.surface = obj.AddComponent<SpriteRenderer>();
            burst.surface.sortingOrder = 5100;
            return obj;
        }

        private void FaceCamera()
        {
            var camera = DontStarveCamera.GetActiveCamera();
            Vector3 right = camera != null ? camera.transform.right : Vector3.right;
            transform.rotation = Quaternion.LookRotation(Vector3.down, Vector3.Cross(right, Vector3.up));
        }

        private void LateUpdate()
        {
            float age = Age;
            if (age >= ParasiticBombRipple.Duration) ParasiticBombRipple.End(this);
            int frame = (int)(age * FramesPerSecond);
            if (frame >= frames.Length)
            {
                RuntimePool.Release(gameObject);
                return;
            }
            FaceCamera();
            surface.sprite = frames[frame];
        }

        private void OnDisable() => ParasiticBombRipple.End(this);
    }
}
