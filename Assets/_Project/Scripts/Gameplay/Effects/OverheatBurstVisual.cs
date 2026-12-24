using System;
using UnityEngine;

namespace Necrocis
{
    internal sealed class OverheatBurstVisual : MonoBehaviour
    {
        private const float Duration = .26f;
        private const int Segments = 48;
        private static readonly Func<GameObject> Factory = Create;
        private LineRenderer rim;
        private PlayerItemCombatEffects owner;
        private float radius, elapsed;

        internal static void Play(PlayerItemCombatEffects owner, Vector3 center, float radius)
        {
            var obj = RuntimePool.Acquire("PlayerItem.OverheatWave", Factory);
            if (obj == null) return;
            var wave = obj.GetComponent<OverheatBurstVisual>();
            obj.transform.position = center;
            wave.owner = owner;
            wave.radius = radius;
            wave.elapsed = 0;
            wave.Draw(0);
        }

        internal static void ClearFor(PlayerItemCombatEffects owner)
        {
            foreach (var wave in FindObjectsByType<OverheatBurstVisual>(FindObjectsSortMode.None))
                if (wave.owner == owner) RuntimePool.Release(wave.gameObject);
        }

        private void OnDisable() => owner = null;

        private static GameObject Create()
        {
            var obj = new GameObject("OverheatExplosionFx");
            obj.SetActive(false);
            var wave = obj.AddComponent<OverheatBurstVisual>();
            var line = wave.rim = obj.AddComponent<LineRenderer>();
            line.sharedMaterial = CombatVfxResources.GetLineMaterial();
            line.sortingOrder = 5100;
            line.useWorldSpace = false;
            line.loop = true;
            line.positionCount = Segments;
            for (int i = 0; i < Segments; i++)
            {
                float angle = i * Mathf.PI * 2 / Segments;
                line.SetPosition(i, new Vector3(Mathf.Cos(angle), 0, Mathf.Sin(angle)));
            }
            return obj;
        }

        private void Draw(float t)
        {
            float front = Mathf.Lerp(.12f, 1f, 1f - (1f-t)*(1f-t));
            transform.localScale = Vector3.one * (radius * front);
            rim.startWidth = rim.endWidth = Mathf.Lerp(.13f,.035f,t);
            rim.startColor = rim.endColor = new Color(1f, Mathf.Lerp(.70f,.26f,t), .17f, .9f*(1-t));
        }

        private void Update()
        {
            elapsed += Time.deltaTime;
            if (elapsed >= Duration) { RuntimePool.Release(gameObject); return; }
            Draw(elapsed / Duration);
        }
    }
}
