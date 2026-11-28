namespace Necrocis
{
    // Keep the HP-derived fraction through the entire direct attack. Legacy attacks
    // retain their original single-precision rounding between multipliers.
    public readonly struct BasicAttackDamage
    {
        public double LedgerAmount { get; }
        public float Value => (float)LedgerAmount;
        public bool Precise { get; }

        private BasicAttackDamage(double value, bool precise)
        {
            LedgerAmount = value;
            Precise = precise;
        }

        public static BasicAttackDamage FromHealthRatio(double value) => new BasicAttackDamage(value, true);
        public static implicit operator BasicAttackDamage(float value) => new BasicAttackDamage(value, false);

        public BasicAttackDamage Scale(float ratio) => Precise ? ScaleAuthored(ratio) : (BasicAttackDamage)(Value * ratio);
        public BasicAttackDamage ScaleAuthored(float ratio) => Scale((double)(decimal)ratio);
        public BasicAttackDamage Scale(double ratio)
        {
            double result = LedgerAmount * ratio;
            return Precise ? FromHealthRatio(result) : (BasicAttackDamage)(float)result;
        }
    }
}
