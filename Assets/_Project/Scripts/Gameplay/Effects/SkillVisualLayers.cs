using UnityEngine;

namespace Necrocis
{
    // Large attacks stay in front of floor decals but behind the player and enemy bodies.
    internal static class SkillVisualLayers
    {
        internal const int BelowActors = SpriteYSort.WorldDynamicMinSortingOrder - 1;

        private enum Style { Cleave, Spear, Virus }
        private static readonly Material[] Materials = new Material[3];

        internal static void Cleave(SpriteRenderer[] renderers) => Apply(renderers, Style.Cleave);

        internal static void Spear(GameObject shot)
        {
            if (shot != null) Apply(shot.GetComponentsInChildren<SpriteRenderer>(true), Style.Spear);
        }

        internal static void Virus(GameObject explosion)
        {
            if (explosion != null) Apply(explosion.GetComponentsInChildren<SpriteRenderer>(true), Style.Virus);
        }

        private static void Apply(SpriteRenderer[] renderers, Style style)
        {
            if (renderers.Length == 0) return;
            var material = Materials[(int)style];
            if (material == null)
            {
                var shader = Resources.Load<Shader>("VFX/SkillVisibility");
                if (shader != null && shader.isSupported)
                {
                    material = new Material(shader) { name = "Skill." + style, hideFlags = HideFlags.HideAndDontSave };
                    material.SetFloat("_Style", (int)style);
                    Materials[(int)style] = material;
                }
            }
            foreach (var renderer in renderers)
            {
                if (renderer == null) continue;
                renderer.sortingOrder = BelowActors;
                if (material != null) renderer.sharedMaterial = material;
            }
        }
    }
}
