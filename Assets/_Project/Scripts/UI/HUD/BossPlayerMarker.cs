using UnityEngine;

namespace Necrocis
{
    // A small crest above the player leaves the ground and the phase-three danger cue clear.
    [DefaultExecutionOrder(500)]
    internal sealed class BossPlayerMarker : MonoBehaviour
    {
        private SpriteRenderer[] bosses;
        private SpriteRenderer crest, shadow;

        internal static BossPlayerMarker Create(Transform owner, params SpriteRenderer[] bosses)
        {
            var node = new GameObject("BossPlayerMarker");
            node.transform.SetParent(owner, false);
            var marker = node.AddComponent<BossPlayerMarker>();
            marker.bosses = bosses;
            marker.shadow = marker.MakeLayer("Shadow", 5270, new Color(.08f, .015f, .035f));
            marker.crest = marker.MakeLayer("Crest", 5271, new Color(1f, .93f, .56f));
            return marker;
        }

        private SpriteRenderer MakeLayer(string label, int order, Color color)
        {
            var layer = new GameObject(label).AddComponent<SpriteRenderer>();
            layer.transform.SetParent(transform, false);
            layer.sprite = CombatVfxResources.GetChevronSprite();
            layer.flipY = true;
            layer.sortingOrder = order;
            layer.color = color;
            layer.enabled = false;
            return layer;
        }

        private void OnDisable()
        {
            if (crest != null) crest.enabled = false;
            if (shadow != null) shadow.enabled = false;
        }

        private void LateUpdate()
        {
            var player = PlayerController.Instance;
            var cam = DontStarveCamera.GetActiveCamera();
            var art = player != null ? player.AuthoredSpriteRenderer : null;
            bool visible = art != null && art.sprite != null && player.gameObject.activeInHierarchy &&
                           !player.IsDead && cam != null && Time.timeScale > 0f && OverlapsBoss(cam, art.bounds);
            crest.enabled = shadow.enabled = visible;
            if (!visible) return;

            Vector3 up = cam.transform.up;
            Bounds bounds = art.bounds;
            float height = ProjectedRadius(bounds.extents, up);
            float unit = cam.orthographic ? cam.orthographicSize / 7f : 1f;
            transform.SetPositionAndRotation(bounds.center + up * (height + .24f * unit), cam.transform.rotation);
            float size = .48f * unit / crest.sprite.bounds.size.x;
            crest.transform.localScale = Vector3.one * size;
            shadow.transform.localScale = Vector3.one * (size * 1.23f);
            shadow.transform.localPosition = Vector3.down * (.025f * unit);
        }

        private bool OverlapsBoss(Camera cam, Bounds player)
        {
            Vector3 right = cam.transform.right, up = cam.transform.up;
            foreach (var boss in bosses)
            {
                if (boss == null || !boss.enabled || !boss.gameObject.activeInHierarchy ||
                    boss.sprite == null || boss.color.a < .1f) continue;
                Bounds bounds = boss.bounds;
                Vector3 delta = player.center - bounds.center;
                Vector3 extent = player.extents + bounds.extents;
                if (Mathf.Abs(Vector3.Dot(delta, right)) < ProjectedRadius(extent, right) &&
                    Mathf.Abs(Vector3.Dot(delta, up)) < ProjectedRadius(extent, up)) return true;
            }
            return false;
        }

        private static float ProjectedRadius(Vector3 e, Vector3 axis) =>
            e.x * Mathf.Abs(axis.x) + e.y * Mathf.Abs(axis.y) + e.z * Mathf.Abs(axis.z);
    }
}
