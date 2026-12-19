using System;
using UnityEngine;

namespace Necrocis
{
    // A separate pooled silhouette leaves hit flash, death and body sorting untouched.
    [DefaultExecutionOrder(11000)]
    internal sealed class MageImpactForeground : MonoBehaviour
    {
        private static readonly Func<GameObject> Factory = Create;
        private static readonly Vector3[] Rim = { Vector3.up, Vector3.right, Vector3.down, Vector3.left };
        private readonly SpriteRenderer[] layers = new SpriteRenderer[5];
        private EnemyHitLife life;
        private GameObject explosion;
        private float until;

        internal static void Show(EnemyHitLife target, GameObject effect, float duration, int order)
        {
            if (effect == null || !target.IsActiveCandidate || target.Enemy.IsDead || target.Enemy.StatusBody == null) return;
            var root = RuntimePool.Acquire("Mage.R.Survivor", Factory);
            var overlay = root.GetComponent<MageImpactForeground>();
            overlay.life = target;
            overlay.explosion = effect;
            overlay.until = Time.time + duration;
            foreach (var renderer in effect.GetComponentsInChildren<SpriteRenderer>(true))
                order = Mathf.Max(order, renderer.sortingOrder);
            for (int i = 0; i < overlay.layers.Length; i++)
                overlay.layers[i].sortingOrder = order + (i == Rim.Length ? 2 : 1);
            overlay.LateUpdate();
        }

        private static GameObject Create()
        {
            var root = new GameObject("Mage R survivor");
            var overlay = root.AddComponent<MageImpactForeground>();
            for (int i = 0; i < overlay.layers.Length; i++)
            {
                var copy = new GameObject(i == Rim.Length ? "Body" : "Rim").AddComponent<SpriteRenderer>();
                copy.transform.SetParent(root.transform, false);
                overlay.layers[i] = copy;
            }
            return root;
        }

        private void LateUpdate()
        {
            if (explosion == null || !explosion.activeInHierarchy || Time.time >= until ||
                !life.IsActiveCandidate || life.Enemy.IsDead || life.Enemy.StatusBody == null)
            {
                explosion = null;
                life = default;
                RuntimePool.Release(gameObject);
                return;
            }
            var body = life.Enemy.StatusBody;
            var source = body.transform;
            transform.SetPositionAndRotation(source.position, source.rotation);
            float thickness = Mathf.Clamp(body.bounds.size.x * .045f, .028f, .065f);
            bool visible = body.enabled && body.gameObject.activeInHierarchy && body.sprite != null;
            for (int i = 0; i < layers.Length; i++)
            {
                var copy = layers[i];
                copy.enabled = visible;
                if (!visible) continue;
                copy.sprite = body.sprite;
                copy.flipX = body.flipX;
                copy.flipY = body.flipY;
                copy.transform.localScale = source.lossyScale;
                copy.color = i == Rim.Length ? body.color : new Color(.14f, .07f, .19f, body.color.a);
                copy.transform.localPosition = i == Rim.Length ? Vector3.zero : Rim[i] * thickness;
            }
        }
    }
}
