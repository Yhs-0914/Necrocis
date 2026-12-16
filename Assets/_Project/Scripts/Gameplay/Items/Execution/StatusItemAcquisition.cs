using System.Runtime.CompilerServices;

namespace Necrocis
{
    // A suspended monster may outlive its native controller. The snapshot keeps only this
    // small token so removal while the monster is unloaded also invalidates the saved status.
    internal sealed class StatusItemAcquisition
    {
        public readonly HealthEffectSource Source;
        internal readonly bool IsPropagatedSlow;
        private readonly ConditionalWeakTable<EnemyLogicalLife, ConsumedSlow> fixedSlowDebits;
        private sealed class ConsumedSlow { internal double Seconds; }
        public bool Retired { get; private set; }
        public readonly bool TentacleBind;
        public readonly bool InfectionCysts;
        public StatusItemAcquisition(HealthEffectSource source = default, bool tentacleBind = false, bool infectionCysts = false,
            bool fixedSlowDeadline = false, bool isPropagatedSlow = false)
        {
            Source = source;
            TentacleBind = tentacleBind;
            InfectionCysts = infectionCysts;
            IsPropagatedSlow = isPropagatedSlow;
            if (fixedSlowDeadline) fixedSlowDebits = new ConditionalWeakTable<EnemyLogicalLife, ConsumedSlow>();
        }

        internal void ConsumeFixedSlow(EnemyLogicalLife life, double seconds)
        {
            if (fixedSlowDebits != null && life != null)
                fixedSlowDebits.GetValue(life, _ => new ConsumedSlow()).Seconds += seconds;
        }

        internal double FixedSlowDebit(EnemyLogicalLife life)
            => life != null && fixedSlowDebits != null && fixedSlowDebits.TryGetValue(life, out var debit) ? debit.Seconds : 0;

        public void Retire() => Retired = true;
    }
}
