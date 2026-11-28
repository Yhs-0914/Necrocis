using UnityEngine;

namespace Necrocis
{
    public readonly struct ItemEffectRuntimeSettings
    {
        public readonly int ContractPeriod, ContractMax, ContractHitPeriod;
        public readonly float ContractGain;
        public ItemEffectRuntimeSettings(int contractPeriod, int contractMax, int contractHitPeriod, float contractGain = 1f)
        {
            ContractPeriod=contractPeriod;ContractMax=contractMax;ContractHitPeriod=contractHitPeriod;ContractGain=contractGain;
        }
    }

    public interface IItemEffectRuntime
    {
        string ItemId { get; }
        void OnAcquire(float now, ItemEffectRuntimeSettings settings);
        void OnRemove(float now, ItemEffectRuntimeSettings settings);
        void Capture(SavedItemStateData target, float now);
        void Restore(SavedItemStateData source, float now, ItemEffectRuntimeSettings settings);
    }

    public abstract class ItemEffectRuntime : IItemEffectRuntime
    {
        public abstract string ItemId { get; }
        // Legacy acquisition preserves the removal-time schedule, including after an empty-inventory sleep.
        public virtual void OnAcquire(float now, ItemEffectRuntimeSettings settings) { }
        public abstract void OnRemove(float now, ItemEffectRuntimeSettings settings);
        public abstract void Capture(SavedItemStateData target, float now);
        public abstract void Restore(SavedItemStateData source, float now, ItemEffectRuntimeSettings settings);
    }

    public sealed class BloodContractRuntime : ItemEffectRuntime
    {
        public override string ItemId => PlayerItemIds.BloodContractId;
        public float GrantedCapacity { get; private set; }
        public void SetGrantedCapacity(float value) => GrantedCapacity = Mathf.Max(0f, value);
        public int KillProgress { get; private set; }
        public int HealthGainCount { get; private set; }
        public int HitProgress { get; private set; }

        public bool RecordKill(int period, int maximum)
        {
            maximum = Mathf.Max(1, maximum);
            if (HealthGainCount >= maximum) return false;
            KillProgress++;
            if (KillProgress < Mathf.Max(1, period)) return false;
            KillProgress = 0;
            HealthGainCount++;
            if (HealthGainCount >= maximum) HitProgress = 0;
            return true;
        }

        public bool RecordHit(int period, int maximum)
        {
            if (HealthGainCount >= Mathf.Max(1, maximum)) return false;
            HitProgress++;
            if (HitProgress < Mathf.Max(1, period)) return false;
            HitProgress = 0;
            return true;
        }

        public override void OnRemove(float now, ItemEffectRuntimeSettings settings)
        {
            GrantedCapacity = 0;
            KillProgress = HealthGainCount = HitProgress = 0;
        }

        public override void Capture(SavedItemStateData target, float now)
        {
            target.hasRecordedCapacity = true;
            target.recordedCapacity = GrantedCapacity;
            target.bloodContractKillProgress = KillProgress;
            target.bloodContractHealthGainCount = HealthGainCount;
            target.bloodContractHitProgress = HitProgress;
        }

        public override void Restore(SavedItemStateData source, float now, ItemEffectRuntimeSettings settings)
        {
            int maximum = Mathf.Max(1, settings.ContractMax);
            HealthGainCount = Mathf.Clamp(source.bloodContractHealthGainCount, 0, maximum);
            float total = HealthGainCount * Mathf.Max(0f, settings.ContractGain);
            GrantedCapacity = source.hasRecordedCapacity ? (float.IsFinite(source.recordedCapacity) ? Mathf.Clamp(source.recordedCapacity, 0f, total) : 0f) : total;
            KillProgress = HealthGainCount == maximum ? 0 : Mathf.Clamp(source.bloodContractKillProgress, 0, Mathf.Max(1, settings.ContractPeriod) - 1);
            HitProgress = HealthGainCount == maximum ? 0 : Mathf.Clamp(source.bloodContractHitProgress, 0, Mathf.Max(1, settings.ContractHitPeriod) - 1);
        }
    }

    public sealed class SplitRegenerationRuntime : ItemEffectRuntime
    {
        public override string ItemId => PlayerItemIds.SplitRegenerationId;
        public bool Used { get; private set; }
        public bool TryConsume(){if(Used)return false;Used=true;return true;}
        public override void OnRemove(float now,ItemEffectRuntimeSettings settings) => Used=false;
        public override void Capture(SavedItemStateData target,float now) => target.splitRegenerationUsed=Used;
        public override void Restore(SavedItemStateData source,float now,ItemEffectRuntimeSettings settings) => Used=source.splitRegenerationUsed;
    }
}
