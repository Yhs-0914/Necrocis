using System;
using UnityEngine;

namespace Necrocis
{
    internal sealed class InfectionCystVisual : MonoBehaviour
    {
        private static readonly Vector2[] Offsets = { new(-.105f, -.038f), new(.082f, .044f), new(.011f, -.13f) };
        private static readonly float[] Sizes = { .31f, .27f, .245f };
        private static Sprite cystSprite;
        private readonly SpriteRenderer[] pods = new SpriteRenderer[3];
        private EnemyController enemy;
        private PeriodicDamageCourse course;
        private double emerged;

        internal static InfectionCystVisual Create(EnemyController enemy)
        {
            var root = new GameObject("InfectionCysts");
            root.transform.SetParent(enemy.transform, false);
            root.SetActive(false);
            var visual = root.AddComponent<InfectionCystVisual>();
            visual.enemy = enemy;
            if (cystSprite == null)
                cystSprite = Resources.Load<Sprite>("ItemEffects/infection_cyst");
            for (int i = 0; i < visual.pods.Length; i++)
            {
                var child = new GameObject("Cyst" + (i + 1));
                child.transform.SetParent(root.transform, false);
                var renderer = child.AddComponent<SpriteRenderer>();
                renderer.sprite = cystSprite;
                renderer.enabled = false;
                visual.pods[i] = renderer;
            }
            return visual;
        }

        internal static Vector3 BodyCenter(EnemyController target, out float size)
        {
            var body = target.StatusBody;
            size = 1f;
            if (body == null || body.sprite == null)
                return target.transform.position + Vector3.up * .45f;
            var bounds = EnemyStatusSpriteBounds.Get(body.sprite);
            var center = bounds.center;
            if (body.flipX)
                center.x = -center.x;
            if (body.flipY)
                center.y = -center.y;
            float width = body.transform.TransformVector(Vector3.right * bounds.size.x).magnitude;
            float height = body.transform.TransformVector(Vector3.up * bounds.size.y).magnitude;
            size = Mathf.Clamp(Mathf.Min(width, height), .94f, 1.10f);
            return body.transform.TransformPoint(center);
        }

        internal void Show(PeriodicDamageCourse current, Vector3? origin)
        {
            course = current;
            emerged = origin.HasValue ? Time.timeAsDouble : double.NegativeInfinity;
            gameObject.SetActive(true);
            if (origin.HasValue)
                InfectionPowder.Spread(origin.Value + Vector3.up * .4f, enemy, course.Owner);
            Draw();
        }

        internal void Hide(PeriodicDamageCourse removed = null)
        {
            if (removed != null && removed != course)
                return;
            course = null;
            gameObject.SetActive(false);
        }

        // Count scheduled doses, including a tick exactly on the expiry boundary.
        private int Remaining => Mathf.Clamp(
            1 + (int)Math.Floor((course.End - course.Next + PeriodicDamageCourse.DeadlineTolerance) / course.Interval),
            0, pods.Length);

        internal void Rupture(PeriodicDamageCourse due)
        {
            if (course != due || Remaining == 0)
                return;
            Draw();
            int index = pods.Length - Remaining;
            var pod = pods[index];
            InfectionPowder.Burst(pod.transform.position, course.Owner, pod.sortingLayerID, pod.sortingOrder + 1);
            pod.enabled = false;
        }

        private void LateUpdate()
        {
            if (course == null || !course.Valid || enemy == null || enemy.IsDead)
                Hide();
            else
                Draw();
        }

        private void Draw()
        {
            var camera = DontStarveCamera.GetActiveCamera();
            if (camera == null || cystSprite == null)
                return;
            var body = enemy.StatusBody;
            var center = BodyCenter(enemy, out var size);
            double now = Time.timeAsDouble;
            float age = (float)(now - emerged);
            int first = pods.Length - Remaining;
            for (int i = 0; i < pods.Length; i++)
            {
                var pod = pods[i];
                float grown = Mathf.SmoothStep(0f, 1f, (age - .41f - .05f * i) / .20f);
                pod.enabled = i >= first && grown > 0;
                Vector2 offset = Offsets[i] * size;
                pod.transform.SetPositionAndRotation(center + camera.transform.right * offset.x +
                                                         camera.transform.up * offset.y,
                                                     camera.transform.rotation * Quaternion.Euler(0, 0,
                                                                                                  i == 1   ? -9f
                                                                                                  : i == 0 ? 8f
                                                                                                           : 0f));
                float swell = i == first ? .23f * Mathf.SmoothStep(0f, 1f, 1f - (float)(course.Next - now) / .19f) : 0;
                float worldHeight = Sizes[i] * size * grown * (1f + swell + .025f * Mathf.Sin((float)now * 10f + i));
                Vector3 parentScale = transform.lossyScale;
                float units = worldHeight / cystSprite.bounds.size.y;
                pod.transform.localScale = new Vector3(units / Mathf.Max(.001f, Mathf.Abs(parentScale.x)),
                                                       units / Mathf.Max(.001f, Mathf.Abs(parentScale.y)), 1f);
                pod.sortingLayerID = body != null ? body.sortingLayerID : 0;
                pod.sortingOrder = (body != null ? body.sortingOrder : 5000) + 6 + i;
            }
        }
    }
}
