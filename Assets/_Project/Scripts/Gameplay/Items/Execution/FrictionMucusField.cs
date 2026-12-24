using UnityEngine;
using UnityEngine.SceneManagement;

namespace Necrocis
{
    internal sealed class FrictionMucusField
    {
        private const string PoolName = "PlayerItem.FrictionMucus";
        private const float Radius = 3f;
        private const float SlowRatio = .25f;
        private const double Duration = 1.8;
        private static readonly System.Func<GameObject> CreateVisual = CreateTraceVisual;

        private sealed class Trace
        {
            internal readonly StatusItemAcquisition Source = new StatusItemAcquisition(fixedSlowDeadline: true);
            internal readonly Vector3 Origin;
            internal readonly double Expires;
            internal readonly int SceneHandle;
            internal readonly SpriteRenderer Visual;

            internal Trace(Vector3 origin, double expires, SpriteRenderer visual)
            {
                Origin = origin;
                Expires = expires;
                SceneHandle = SceneManager.GetActiveScene().handle;
                Visual = visual;
            }
        }

        private Trace active;

        internal void Place(Vector3 origin, double now)
        {
            var visual = RuntimePool.Acquire(PoolName, CreateVisual)?.GetComponent<SpriteRenderer>();
            float ground = PlayerWorldBindings.ResolveSurface?.Invoke()?.GetGroundHeight(origin) ?? origin.y;
            if (visual != null)
            {
                visual.transform.SetPositionAndRotation(new Vector3(origin.x, ground + .06f, origin.z),
                    Quaternion.Euler(90f, 0f, 0f));
                visual.transform.localScale = Vector3.one * (2f * Radius);
                visual.color = Color.white;
            }
            active = new Trace(origin, now + Duration, visual);
            Update(now);
        }

        internal void Update(double now)
        {
            var trace = active;
            if (trace == null) return;
            if (now >= trace.Expires || trace.SceneHandle != SceneManager.GetActiveScene().handle)
            {
                Clear();
                return;
            }
            if (Time.timeScale <= 0f) return;

            using var targets = EnemyHitLife.CaptureOwned(EnemyController.ActiveEnemyControllers);
            for (int i = 0; i < targets.Length && ReferenceEquals(active, trace); i++)
            {
                var life = targets[i];
                if (!life.IsActiveCandidate || life.Enemy.IsDead) continue;
                var enemy = life.Enemy;
                Vector3 offset = enemy.transform.position - trace.Origin;
                if (offset.x * offset.x + offset.z * offset.z <= Radius * Radius)
                    (enemy.StatusEffects ?? ItemEnemyQueries.EnsureStatusController(enemy))
                        ?.ApplyItemSlowUntil(SlowRatio, trace.Expires - trace.Source.FixedSlowDebit(enemy.LogicalLife), trace.Source);
                else
                    enemy.StatusEffects?.RemoveItemSlow(trace.Source);
            }
            if (ReferenceEquals(active, trace) && trace.Visual != null)
                trace.Visual.color = new Color(1f, 1f, 1f, Mathf.Clamp01((float)(trace.Expires - now) / .25f));
        }

        internal void Clear()
        {
            var trace = active;
            if (trace == null) return;
            active = null;
            trace.Source.Retire();
            if (trace.Visual != null) RuntimePool.Release(trace.Visual.gameObject);
            using var targets = EnemyHitLife.CaptureOwned(EnemyController.ActiveEnemyControllers);
            for (int i = 0; i < targets.Length; i++)
                if (targets[i].IsCurrent) targets[i].Enemy.StatusEffects?.RemoveItemSlow(trace.Source);
        }

        private static GameObject CreateTraceVisual()
        {
            var obj = new GameObject("FrictionMucusTrace");
            var visual = obj.AddComponent<SpriteRenderer>();
            visual.sprite = GroundStatusArt.FrictionMucusTrace;
            visual.sortingOrder = 1200;
            return obj;
        }
    }
}
