namespace Necrocis
{
    // A suspended monster may outlive its native controller. The snapshot keeps only this
    // small token so removal while the monster is unloaded also invalidates the saved status.
    internal sealed class StatusItemAcquisition
    {
        public readonly HealthEffectSource Source;
        public bool Retired { get; private set; }
        public readonly bool TentacleBind;
        public readonly bool InfectionCysts;
        public StatusItemAcquisition(HealthEffectSource source = default, bool tentacleBind = false, bool infectionCysts = false)
        { Source = source; TentacleBind = tentacleBind; InfectionCysts = infectionCysts; }
        public void Retire() => Retired = true;
    }
}
