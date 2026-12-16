using System;
using System.Collections.Generic;

namespace Necrocis
{
    internal sealed class PeriodicItemEffects
    {
        private readonly IItemCombatHost host;
        private readonly IItemOwnershipView ownership;
        private readonly HashSet<EnemyLogicalLife> recipients = new HashSet<EnemyLogicalLife>();
        private readonly PeriodicStatus kind;
        private string currentId;
        private StatusItemAcquisition acquisition;

        internal PeriodicItemEffects(IItemCombatHost host, IItemOwnershipView ownership, PeriodicStatus kind)
        {
            this.host = host;
            this.ownership = ownership;
            this.kind = kind;
        }

        internal bool Apply(EnemyController enemy, uint generation, float damage, DamageResult hit)
        {
            IPeriodicDamageItem definition = kind == PeriodicStatus.Poison ? ownership.PoisonDefinition : ownership.BleedDefinition;
            if (definition == null || !hit.HitAccepted || hit.HpBlock != DamageBlockReason.None || damage <= 0f
                || enemy == null || enemy.IsDead || enemy.SpawnGeneration != generation || !host.Enabled || !host.HasStatsOwner) return false;
            var token = AcquisitionFor(definition.Id);
            return ApplyOwned(enemy, token, definition.DurationSeconds, definition.IntervalSeconds, definition.TickDamage(damage));
        }

        internal bool Owns(HealthEffectSource source) => acquisition != null && acquisition.Source == source;

        internal StatusItemAcquisition AcquisitionFor(string itemId)
        {
            var source = host.GetItemHealthEffectSource(itemId, kind == PeriodicStatus.Poison ? "poison" : "bleed");
            if (acquisition == null || source != acquisition.Source)
            {
                Clear();
                acquisition = new StatusItemAcquisition(source, infectionCysts: itemId == PlayerItemIds.InfectionTransferenceId);
                currentId = itemId;
            }
            return acquisition;
        }

        internal bool ApplyOwned(EnemyController enemy, StatusItemAcquisition token, double duration, double interval, float damage, UnityEngine.Vector3? origin = null)
        {
            if (token.Retired) return false;
            var status = ItemEnemyQueries.EnsureStatusController(enemy);
            if (status == null) return false;
            if (enemy.LogicalLife != null && recipients.Add(enemy.LogicalLife) && recipients.Count % 64 == 0)
                recipients.RemoveWhere(life => life.IsRetired);
            return status.ApplyItemDot(kind, duration, interval, damage, token, origin);
        }

        internal void RetireItem(string id)
        {
            if (currentId != null && string.Equals(currentId, id, StringComparison.OrdinalIgnoreCase)) Clear();
        }

        internal void Clear()
        {
            if (acquisition == null) return;
            var source = acquisition.Source;
            acquisition.Retire();
            acquisition = null;
            currentId = null;
            foreach (var life in recipients) life.RemoveHealthSource(source);
            recipients.Clear();
            using var targets = EnemyHitLife.CaptureOwned(EnemyController.ActiveEnemyControllers);
            for (int i = 0; i < targets.Length; i++)
                if (targets[i].IsCurrent) targets[i].Enemy.StatusEffects?.RemoveDot(kind, source);
        }
    }
}
