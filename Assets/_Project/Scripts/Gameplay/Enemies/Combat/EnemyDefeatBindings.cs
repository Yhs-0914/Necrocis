using System;
using UnityEngine;
namespace Necrocis
{
    internal readonly struct EnemyDefeatStatus
    {
        internal readonly EnemyLogicalLife DualStatusLife;
        internal readonly Vector3? ColdBloomOrigin;
        internal readonly bool ContractOnly;

        internal EnemyDefeatStatus(EnemyLogicalLife dualStatusLife, Vector3? coldBloomOrigin, bool contractOnly = false)
        {
            DualStatusLife = dualStatusLife;
            ColdBloomOrigin = coldBloomOrigin;
            ContractOnly = contractOnly;
        }
    }

    public static class EnemyDefeatBindings
    {
        public static Action<EnemyController, bool> PlayerKillReaction;
        public static Action<int> ResolvedExperience;
        public static Action<int, float> LegacyExperience;
        internal static HealthEffectSource PlayerKillSource { get; private set; }
        public static void NotifyPlayerKill(EnemyController enemy, bool allowHostSpawn = true)
            => NotifyPlayerKill(enemy, allowHostSpawn, default);
        internal static void NotifyPlayerKill(EnemyController enemy, bool allowHostSpawn, HealthEffectSource source)
        {
            var parent = PlayerKillSource;
            PlayerKillSource = source;
            try { PlayerKillReaction?.Invoke(enemy, allowHostSpawn); }
            finally { PlayerKillSource = parent; }
        }
    }
}
