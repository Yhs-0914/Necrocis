using System.Collections.Generic;
using UnityEngine;

namespace Necrocis
{
    [DisallowMultipleComponent]
    internal sealed class CombatHitFlash : MonoBehaviour
    {
        private readonly List<SpriteRenderer> renderers = new List<SpriteRenderer>(4);
        private readonly List<Color> originalColors = new List<Color>(4);
        private readonly List<Color> appliedColors = new List<Color>(4);
        private float startedAt, lifetime;
        private Color tint;
        private bool flashing;

        public void Flash(Color flashColor, float duration)
        {
            if (!flashing) CacheOriginalColors();
            tint = flashColor;
            startedAt = Time.unscaledTime;
            lifetime = Mathf.Max(.02f, duration);
            flashing = true;
            enabled = true;
            ApplyTint(.94f);
        }

        private void ApplyTint(float amount)
        {
            for (int i = 0; i < renderers.Count; i++)
            {
                var sprite = renderers[i];
                if (sprite == null) continue;
                // Preserve a death fade or status tint written since our last frame.
                Color current = sprite.color;
                Color previous = appliedColors[i];
                previous.a = current.a;
                if (current != previous) originalColors[i] = current;
                Color color = Color.Lerp(originalColors[i], tint, amount);
                color.a = current.a;
                sprite.color = color;
                appliedColors[i] = color;
            }
        }

        private void Update()
        {
            if (!flashing) return;
            float t = (Time.unscaledTime - startedAt) / lifetime;
            if (t >= 1f) Restore();
            else ApplyTint(Mathf.SmoothStep(.94f, 0f, (t - .22f) / .78f));
        }

        private void OnDisable()
        {
            Restore();
        }

        private void CacheOriginalColors()
        {
            renderers.Clear();
            GetComponentsInChildren(true, renderers);
            originalColors.Clear();
            appliedColors.Clear();
            for (int i = 0; i < renderers.Count; i++)
            {
                originalColors.Add(renderers[i] != null ? renderers[i].color : Color.white);
                appliedColors.Add(originalColors[i]);
            }
        }

        private void Restore()
        {
            if (!flashing) return;
            int count = Mathf.Min(renderers.Count, originalColors.Count);
            for (int i = 0; i < count; i++)
            {
                var sprite = renderers[i];
                if (sprite == null) continue;
                Color previous = appliedColors[i];
                previous.a = sprite.color.a;
                if (sprite.color != previous) continue;
                Color restored = originalColors[i];
                restored.a = previous.a;
                sprite.color = restored;
            }

            flashing = false;
            enabled = false;
        }
    }
}
