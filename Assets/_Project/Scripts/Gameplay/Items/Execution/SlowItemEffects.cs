using System;

namespace Necrocis
{
    internal sealed class SlowItemEffects
    {
        private readonly IItemCombatHost host;
        private readonly IItemOwnershipView ownership;
        private SlowItemCatalog.Definition stage;
        private StatusItemAcquisition acquisition;
        private bool retiring;

        internal SlowItemEffects(IItemCombatHost host, IItemOwnershipView ownership)
        {
            this.host = host;
            this.ownership = ownership;
        }

        internal void Apply(EnemyController target, uint generation, DamageResult hit)
        {
            var definition = ownership.SlowDefinition;
            if (retiring || !host.Enabled || definition == null || !hit.HitAccepted || hit.HpBlock != DamageBlockReason.None ||
                target == null || target.IsDead || target.SpawnGeneration != generation || !target.gameObject.activeInHierarchy) return;
            if (stage != definition)
            {
                Clear();
                // Removing a speed modifier may synchronously change inventory or recycle the target.
                if (ownership.SlowDefinition != definition || target.SpawnGeneration != generation || target.IsDead) return;
                stage = definition;
                acquisition = new StatusItemAcquisition();
            }
            ItemEnemyQueries.EnsureStatusController(target)?.ApplyItemSlow(definition.Ratio, definition.Duration, acquisition);
        }

        internal void RetireItem(string id)
        {
            if (stage != null && string.Equals(stage.Id, id, StringComparison.OrdinalIgnoreCase)) Clear();
        }

        internal void Clear()
        {
            if (acquisition == null) return;
            var retired = acquisition;
            retired.Retire();
            stage = null;
            acquisition = null;
            retiring = true;
            try
            {
                using var targets = EnemyHitLife.CaptureOwned(EnemyController.ActiveEnemyControllers);
                for (int i = 0; i < targets.Length; i++)
                {
                    var life = targets[i];
                    if (life.IsCurrent) life.Enemy.StatusEffects?.RemoveItemSlow(retired);
                }
            }
            finally { retiring = false; }
        }
    }
}
