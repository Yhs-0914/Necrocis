namespace Necrocis
{
    public partial class PlayerItemCombatEffects
    {
        public BasicAttackSummary ReadBasicAttackSummary() => new BasicAttackSummary(
            Attack.GetOutgoingBasicDamageFlatBonus(), Attack.GetOutgoingBasicDamageMultiplier(),
            Attack.GetRangedBasicDamageMultiplier(), Attack.GetAttackCooldownMultiplier(),
            Ownership.HasUnstableCore, Timed.unstableCore.Owned, Timed.unstableCore.At(UnityEngine.Time.timeAsDouble),
            Ownership.HasHeartSniper || Ownership.HasBioResonance);
    }
}
