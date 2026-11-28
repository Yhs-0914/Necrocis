namespace Necrocis
{
    public partial class PlayerAttack
    {
        public BasicAttackDisplaySnapshot ReadBasicAttackDisplay()
        {
            var stats=playerController!=null?playerController.Stats:GetComponent<PlayerStats>();
            var effects=HasItemEffects?itemEffects:GetComponent<IBasicAttackItemEffects>();
            var items=effects!=null && effects.IsAvailable?effects.ReadBasicAttackSummary():BasicAttackSummary.Neutral;
            float random=items.HasRandomMultiplier && items.RandomMultiplierInitialized?items.CurrentRandomMultiplier:1f;
            float rangedDamage=(PlayerCombatCalculator.GetBasicAttackDamage(stats,rangedAttackDamage)+items.FlatDamageBonus)*items.DamageMultiplier*items.RangedDamageMultiplier*random;
            float rangedInterval=PlayerCombatCalculator.GetBasicAttackCooldown(attackCooldown,stats)*items.CooldownMultiplier;
            if(effects!=null && effects.IsAvailable && effects.HasBeamOrgan)
            {
                rangedDamage=effects.CaptureBeamProfile().ScaleDamage(rangedDamage);
                rangedInterval/=BeamItemCatalog.DamagePeriodsPerBasicAttack;
            }
            return new BasicAttackDisplaySnapshot(
                (PlayerCombatCalculator.GetBasicAttackDamage(stats,meleeAttackDamage)+items.FlatDamageBonus)*items.DamageMultiplier*random,
                rangedDamage,
                GetMeleeCooldown(stats, effects != null && effects.IsAvailable ? effects : null),
                rangedInterval,items);
        }
    }
}
