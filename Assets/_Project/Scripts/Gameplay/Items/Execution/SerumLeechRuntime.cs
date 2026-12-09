using System;
using System.Runtime.CompilerServices;

namespace Necrocis
{
    internal sealed class SerumLeechRuntime
    {
        private const int RequiredKills = 6;
        private const float HealAmount = 1f;
        private const double PauseSeconds = 12d;
        private static readonly object Recorded = new object();
        private ConditionalWeakTable<EnemyLogicalLife, object> counted = new ConditionalWeakTable<EnemyLogicalLife, object>();
        private int progress;
        private double readyAt = double.NegativeInfinity;
        private uint generation;

        internal void RecordKill(EnemyLogicalLife life, IItemKillActions owner, double now)
        {
            var recipient = owner.Recipient;
            if (recipient == null || recipient.IsDead || counted.TryGetValue(life, out _)) return;
            counted.Add(life, Recorded);
            if (now < readyAt) return;

            progress = Math.Min(RequiredKills, progress + 1);
            if (progress < RequiredKills || recipient.CurrentHealth >= recipient.MaxHealth) return;

            // Publish the new cycle before health listeners can save or synchronously cause another kill.
            uint expectedGeneration = generation;
            progress = 0;
            readyAt = now + PauseSeconds;
            var source = owner.GetItemHealthEffectSource(PlayerItemIds.SerumLeechId, "heal");
            float restored = recipient.RestoreHealth(HealAmount, source);
            if (restored > 0f)
            {
                SaveService.RecordPlayerHealing(restored);
                CombatVfx.PlaySerumLeech(owner.OwnerVisualCenter);
            }
            else if (generation == expectedGeneration)
            {
                progress = RequiredKills;
                readyAt = double.NegativeInfinity;
            }
        }

        internal void Capture(SavedItemStateData state, double now)
        {
            state.serumLeechKillProgress = progress;
            state.serumLeechPauseRemaining = Math.Max(0d, readyAt - now);
        }

        internal void Restore(SavedItemStateData state, double now)
        {
            Clear();
            double remaining = state.serumLeechPauseRemaining;
            if (double.IsFinite(remaining) && remaining > 0d)
                readyAt = now + Math.Min(remaining, PauseSeconds);
            else
                progress = Math.Clamp(state.serumLeechKillProgress, 0, RequiredKills);
        }

        internal void Clear()
        {
            unchecked { generation++; }
            counted = new ConditionalWeakTable<EnemyLogicalLife, object>();
            progress = 0;
            readyAt = double.NegativeInfinity;
        }
    }
}
