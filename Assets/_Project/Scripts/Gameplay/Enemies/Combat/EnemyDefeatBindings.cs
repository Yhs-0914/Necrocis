using System;
namespace Necrocis
{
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
