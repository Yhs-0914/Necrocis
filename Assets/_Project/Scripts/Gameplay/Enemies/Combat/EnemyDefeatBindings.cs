using System;
using UnityEngine;
namespace Necrocis
{
    internal readonly struct EnemyDefeatStatus
    {
        internal readonly EnemyLogicalLife DualStatusLife;
        internal readonly Vector3? ColdBloomOrigin;

        internal EnemyDefeatStatus(EnemyLogicalLife dualStatusLife, Vector3? coldBloomOrigin)
        {
            DualStatusLife = dualStatusLife;
            ColdBloomOrigin = coldBloomOrigin;
        }
    }

    public static class EnemyDefeatBindings
    {
        public static Action<EnemyController, bool> PlayerKillReaction;
        public static Action<int> ResolvedExperience;
        public static Action<int, float> LegacyExperience;
        public static void NotifyPlayerKill(EnemyController enemy, bool allowHostSpawn = true) => PlayerKillReaction?.Invoke(enemy, allowHostSpawn);
    }
}
