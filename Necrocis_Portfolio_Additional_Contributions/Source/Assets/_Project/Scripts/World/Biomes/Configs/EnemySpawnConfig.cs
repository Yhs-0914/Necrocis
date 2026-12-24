using UnityEngine;
using System.Collections.Generic;

namespace Necrocis
{
    [CreateAssetMenu(menuName = "Necrocis/Biome/Enemy Spawn Config", fileName = "EnemySpawnConfig")]
    public class EnemySpawnConfig : ScriptableObject
    {
        [Header("Elite Spawn")]
        [Min(1)] public int normalKillsPerElite = 40;

        [Header("Enemy Spawn Rules")]
        [Tooltip("Optional asset with enemy rules shared by multiple biomes.")]
        [SerializeField] private EnemySpawnConfig sharedSpawnConfig;
        public List<EnemySpawnRuleConfig> enemySpawnRules = new List<EnemySpawnRuleConfig>();

        public int NormalKillsPerElite => Mathf.Max(1, normalKillsPerElite);

        public IReadOnlyList<EnemySpawnRuleConfig> GetEnemySpawnRules()
        {
            var sharedRules = sharedSpawnConfig != null && sharedSpawnConfig != this
                ? sharedSpawnConfig.enemySpawnRules
                : null;
            if (sharedRules == null || sharedRules.Count == 0)
            {
                return enemySpawnRules != null
                    ? enemySpawnRules
                    : System.Array.Empty<EnemySpawnRuleConfig>();
            }

            var rules = new List<EnemySpawnRuleConfig>(sharedRules.Count + (enemySpawnRules?.Count ?? 0));
            rules.AddRange(sharedRules);
            if (enemySpawnRules != null) rules.AddRange(enemySpawnRules);
            return rules;
        }
    }
}
