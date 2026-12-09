using UnityEngine;

namespace Necrocis
{
    internal static class BloodtrailReceptor
    {
        internal const float MoveSpeedBonus = .55f;
        private const float RangeSquared = 16f;
        private static readonly float MinimumDot = Mathf.Cos(40f * Mathf.Deg2Rad);

        internal static Vector3 FindHeading(Vector3 origin)
        {
            Vector3 heading = Vector3.zero;
            float closest = float.PositiveInfinity;
            var enemies = EnemyController.ActiveEnemyControllers;
            for (int i = 0; i < enemies.Count; i++)
            {
                var enemy = enemies[i];
                if (!ItemEnemyQueries.IsTargetable(enemy) || enemy.IsRetiringLifetime) continue;
                Vector3 offset = enemy.transform.position - origin;
                offset.y = 0f;
                float distance = offset.sqrMagnitude;
                if (distance > RangeSquared || distance >= closest || enemy.StatusEffects?.IsBleeding != true) continue;
                closest = distance;
                heading = offset;
            }
            return heading.normalized;
        }

        internal static bool IsHeadingToward(Vector3 movement, Vector3 heading)
            => Vector3.Dot(movement.normalized, heading) >= MinimumDot - .000001f;
    }
}
