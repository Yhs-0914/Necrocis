namespace Necrocis
{
    // Capture before HP callbacks can remove an item or advance the player's lifetime.
    internal readonly struct ItemDamageReflection
    {
        private readonly float damageRatio;
        private readonly HealthEffectSource source;

        public ItemDamageReflection(float damageRatio, HealthEffectSource source)
        {
            this.damageRatio = damageRatio;
            this.source = source;
        }

        public void Apply(float actualHpLoss, EnemyController attacker)
        {
            if (actualHpLoss <= 0f || damageRatio <= 0f || attacker == null
                || attacker.IsDead || !attacker.gameObject.activeInHierarchy) return;

            attacker.TakeDamage(actualHpLoss * damageRatio, source);
        }
    }
}
