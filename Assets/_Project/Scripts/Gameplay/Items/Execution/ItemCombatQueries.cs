using System;
using System.Collections.Generic;
using UnityEngine;
using static Necrocis.PlayerItemIds;
namespace Necrocis
{
    internal sealed class ItemCombatQueries
    {
        private readonly IItemCombatHost host;
        internal ItemCombatQueries(IItemCombatHost host){this.host=host;}

        public bool CanInfectEnemy(EnemyController enemy)
        {
            if (enemy == null || enemy.IsElite)
            {
                return false;
            }

            return !IsBossLikeEnemy(enemy);
        }

        public float GetCompanionBaseDamage()
        {
            return host.HasStatsOwner ? Mathf.Max(0.1f, host.AttackPower) : 1f;
        }

        public EnemyController FindClosestEnemy(Vector3 center, float radius, List<EnemyController> excluded = null, bool preferNormal = false)
        {
            var enemies = EnemyController.ActiveEnemyControllers;
            if (enemies == null || enemies.Count == 0)
            {
                return null;
            }

            float radiusSqr = Mathf.Max(0.1f, radius);
            radiusSqr *= radiusSqr;
            float bestDistanceSqr = float.PositiveInfinity;
            EnemyController bestEnemy = null;
            bool bestIsPreferred = false;

            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyController enemy = enemies[i];
                if (!IsEnemyTargetable(enemy) || (excluded != null && excluded.Contains(enemy)))
                {
                    continue;
                }

                Vector3 toEnemy = enemy.transform.position - center;
                toEnemy.y = 0f;
                float distanceSqr = toEnemy.sqrMagnitude;
                if (distanceSqr > radiusSqr) continue;
                bool preferred = preferNormal && !enemy.IsElite && !IsBossLikeEnemy(enemy);
                if ((bestIsPreferred && !preferred) || (preferred == bestIsPreferred && distanceSqr >= bestDistanceSqr))
                {
                    continue;
                }

                bestDistanceSqr = distanceSqr;
                bestEnemy = enemy;
                bestIsPreferred = preferred;
            }

            return bestEnemy;
        }

        public int CountEnemiesWithinRadius(Vector3 center, float radius, int limit = int.MaxValue)
        {
            var enemies = EnemyController.ActiveEnemyControllers;
            if (enemies == null || enemies.Count == 0)
            {
                return 0;
            }

            float radiusSqr = Mathf.Max(0.1f, radius);
            radiusSqr *= radiusSqr;
            int count = 0;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyController enemy = enemies[i];
                if (!IsEnemyTargetable(enemy))
                {
                    continue;
                }

                Vector3 toEnemy = enemy.transform.position - center;
                toEnemy.y = 0f;
                if (toEnemy.sqrMagnitude <= radiusSqr)
                {
                    count++;
                    if (count >= limit) return count;
                }
            }

            return count;
        }

        public bool IsBossOrEliteWithinRadius(float radius)
        {
            var enemies = EnemyController.ActiveEnemyControllers;
            if (enemies == null || enemies.Count == 0)
            {
                return false;
            }

            float radiusSqr = Mathf.Max(0.1f, radius);
            radiusSqr *= radiusSqr;
            Vector3 center = host.Transform.position;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyController enemy = enemies[i];
                if (!IsEnemyTargetable(enemy))
                {
                    continue;
                }

                Vector3 toEnemy = enemy.transform.position - center;
                toEnemy.y = 0f;
                if (toEnemy.sqrMagnitude <= radiusSqr && IsBossOrElite(enemy))
                {
                    return true;
                }
            }

            return false;
        }

        public bool IsBossOrElite(EnemyController enemy)
        {
            if (enemy.IsBossEncounter) return true;
            MonsterTier? tier = enemy.Balance?.Current.Tier ?? enemy.Config?.monsterDefinition?.tier;
            if (tier.HasValue) return tier == MonsterTier.Boss || tier == MonsterTier.Elite;
            return enemy.IsElite || IsBossLikeEnemy(enemy);
        }

        public bool IsEnemyAboveHealthRatio(EnemyController enemy, float ratio)
        {
            CharacterStats stats = enemy != null ? enemy.Stats : null;
            if (stats == null || stats.MaxHealth <= 0f)
            {
                return false;
            }

            // Round the intermediate ratio to the serialized float threshold's precision.
            return (float)(stats.CurrentHealth / stats.MaxHealth) >= ratio;
        }

        public bool IsEnemyBelowHealthRatio(EnemyController enemy, float ratio)
        {
            CharacterStats stats = enemy != null ? enemy.Stats : null;
            if (stats == null || stats.MaxHealth <= 0f)
            {
                return false;
            }

            // Execution Instinct is described as "below", excluding the exact threshold.
            return (float)(stats.CurrentHealth / stats.MaxHealth) < ratio;
        }

        public float GetEnemyCurrentHealth(EnemyController enemy)
        {
            CharacterStats stats = enemy != null ? enemy.Stats : null;
            return stats != null ? Mathf.Max(0f, stats.CurrentHealth) : 0f;
        }

        public bool IsEnemyTargetable(EnemyController enemy)
        {
            return enemy != null && enemy.gameObject.activeInHierarchy && !enemy.IsDead;
        }

        public bool IsBossLikeEnemy(EnemyController enemy)
        {
            if (enemy == null)
            {
                return false;
            }

            if (enemy.IsBossEncounter) return true;
            if (enemy.GetComponent<IntestineBossPattern>() != null)
            {
                return true;
            }

            return enemy.gameObject.name.EndsWith("_MidBoss", StringComparison.OrdinalIgnoreCase);
        }

        public Sprite FindEnemySprite(EnemyController enemy)
        {
            var idle = enemy?.Config?.idleSprites;
            if (idle != null && idle.Length > 0 && idle[0] != null) return idle[0];
            return enemy != null && enemy.StatusBody != null ? enemy.StatusBody.sprite : null;
        }

        public Sprite[] FindEnemyAttackSprites(EnemyController enemy)
        {
            EnemySpawnRuleConfig config = enemy != null ? enemy.Config : null;
            if (config == null)
            {
                return null;
            }

            if (config.attackSprites != null && config.attackSprites.Length > 0)
            {
                return config.attackSprites;
            }

            if (config.attackSpritesDown != null && config.attackSpritesDown.Length > 0)
            {
                return config.attackSpritesDown;
            }

            if (config.attackSpritesUp != null && config.attackSpritesUp.Length > 0)
            {
                return config.attackSpritesUp;
            }

            return null;
        }

        public Vector3 FindEnemyVisualScale(EnemyController enemy, Vector3 fallback)
        {
            return enemy != null && enemy.StatusBody != null ? enemy.StatusBody.transform.lossyScale : fallback;
        }

        public Vector3 ResolveGroundSpawnPosition(Vector3 desiredPosition, float heightOffset)
            => ItemGroundPlacementBindings.Resolve(desiredPosition,host.Transform.position,heightOffset);

        public PlayerProjectilePool ResolvePool()
        {
            PlayerProjectilePool pool = PlayerProjectilePool.Instance;
            if (pool != null)
            {
                return pool;
            }

            pool = UnityEngine.Object.FindFirstObjectByType<PlayerProjectilePool>();
            if (pool != null)
            {
                PlayerProjectilePool.Instance = pool;
            }

            return pool;
        }

        public EnemyStatusEffectController EnsureStatusController(EnemyController enemy)
        {
            if (enemy == null)
            {
                return null;
            }

            EnemyStatusEffectController status = enemy.StatusEffects;
            if (status == null)
            {
                status = enemy.GetComponent<EnemyStatusEffectController>();
            }

            if (status == null)
            {
                status = enemy.gameObject.AddComponent<EnemyStatusEffectController>();
            }

            status.Initialize(enemy);
            return status;
        }
    }
}
