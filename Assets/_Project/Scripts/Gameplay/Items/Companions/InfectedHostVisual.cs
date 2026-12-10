using UnityEngine;

namespace Necrocis
{
    internal sealed class InfectedHostVisual : MonoBehaviour
    {
        private const float StrikeSeconds = .35f;
        private SpriteRenderer body, core, allyMark;
        private Sprite rest;
        private Sprite[] walking, striking;
        private Vector3 strikeDirection;
        private float strikeAt;

        public void Show(Sprite idle, Sprite[] moveFrames, Sprite[] attackFrames, Color tint, int order)
        {
            if (body == null)
            {
                body = gameObject.AddComponent<SpriteRenderer>();
                core = MakeMarker("InfectionCore", ItemCompanionResources.InfectedHostEffectPath);
                allyMark = MakeMarker("AllyChevron", "ItemEffects/infected_host_ally_marker");
            }
            rest = idle;
            walking = moveFrames;
            striking = attackFrames;
            strikeAt = float.NegativeInfinity;
            transform.localPosition = Vector3.zero;
            body.sprite = rest;
            body.color = tint;
            body.flipX = false;
            body.sortingOrder = order;
            var bounds = rest.bounds;
            float scale = Mathf.Max(.001f, Mathf.Abs(transform.lossyScale.y));
            PositionMarker(core, bounds.center, .30f, scale, order + 1);
            PositionMarker(allyMark, new Vector3(bounds.center.x, bounds.max.y + .24f / scale, 0), .55f, scale, order + 2);
            gameObject.SetActive(true);
        }

        private SpriteRenderer MakeMarker(string markerName, string path)
        {
            var go = new GameObject(markerName);
            go.transform.SetParent(transform, false);
            var renderer = go.AddComponent<SpriteRenderer>();
            renderer.sprite = TextureSpriteCache.LoadResourceSprite(path);
            return renderer;
        }

        private static void PositionMarker(SpriteRenderer marker, Vector3 localPosition, float size, float scale, int order)
        {
            marker.transform.localPosition = localPosition;
            marker.transform.localScale = Vector3.one * (TextureSpriteCache.GetUniformScaleForWorldSize(marker.sprite, size) / scale);
            marker.sortingOrder = order;
        }

        public void Strike(Vector3 direction)
        {
            strikeDirection = direction.normalized;
            strikeAt = Time.time;
            Face(direction);
        }

        public void Animate(Vector3 movement)
        {
            float phase = (Time.time - strikeAt) / StrikeSeconds;
            if (phase < 1)
            {
                body.sprite = Frame(striking, phase, rest);
                transform.position = transform.parent.position + strikeDirection * (.32f * Mathf.Sin(Mathf.PI * phase));
                return;
            }
            transform.localPosition = Vector3.zero;
            bool moving = movement.sqrMagnitude > .0001f;
            if (moving) Face(movement);
            body.sprite = moving ? Frame(walking, Mathf.Repeat(Time.time * 2, 1), rest) : rest;
        }

        private void Face(Vector3 direction)
        {
            float side = Vector3.Dot(direction, transform.right);
            if (Mathf.Abs(side) > .01f) body.flipX = side < 0;
        }

        private static Sprite Frame(Sprite[] frames, float phase, Sprite fallback)
        {
            if (frames == null || frames.Length == 0) return fallback;
            return frames[Mathf.Min((int)(phase * frames.Length), frames.Length - 1)] ?? fallback;
        }
    }
}
