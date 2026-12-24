using System;

namespace Necrocis
{
    public enum EnemyDamageKind { DirectCombat, Environment, Periodic }

    // Final outgoing damage, including difficulty/progression. Safe to keep in a projectile/DoT.
    public readonly struct EnemyDamageRequest
    {
        public float Amount { get; }
        public HealthEffectSource EffectSource { get; }
        public EnemyDamageKind Kind { get; }
        private readonly EnemyController source;
        private readonly uint generation;
        public EnemyController Source => source != null && source.SpawnGeneration == generation
            && source.gameObject.activeInHierarchy ? source : null;

        public EnemyDamageRequest(float amount, EnemyController source)
            : this(amount, source, source != null ? source.SpawnGeneration : 0,
                source != null ? source.GetHealthEffectSource("attack") : HealthEffectSource.Legacy, EnemyDamageKind.DirectCombat)
        {
        }

        public EnemyDamageRequest(float amount, EnemyController source, HealthEffectSource effectSource,
            EnemyDamageKind kind = EnemyDamageKind.DirectCombat)
            : this(amount, source, source != null ? source.SpawnGeneration : 0, effectSource, kind)
        {
        }

        private EnemyDamageRequest(float amount, EnemyController source, uint generation, HealthEffectSource effectSource,
            EnemyDamageKind kind)
        {
            if (!MonsterBalanceNumbers.NonNegative(amount)) throw new ArgumentOutOfRangeException(nameof(amount));
            Amount = amount;
            this.source = source;
            this.generation = generation;
            EffectSource = effectSource;
            Kind = kind;
        }

        public EnemyDamageRequest WithAmount(float amount) => new EnemyDamageRequest(amount, source, generation, EffectSource, Kind);
        public EnemyDamageRequest WithEffect(string effectId) => new EnemyDamageRequest(Amount, source, generation, EffectSource.WithEffect(effectId), Kind);
        internal EnemyDamageRequest WithKind(EnemyDamageKind kind) => new EnemyDamageRequest(Amount, source, generation, EffectSource, kind);
    }
}
