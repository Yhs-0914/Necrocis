using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Necrocis
{
    // One acquisition owns all of its fields and their shared fractional-damage source.
    internal sealed class AcidItemEffects : IAcidPuddleOwner
    {
        private readonly IItemCombatHost host;
        private readonly IItemOwnershipView ownership;
        private readonly List<AcidPuddle> puddles = new List<AcidPuddle>(2);
        private readonly HashSet<EnemyLogicalLife> recipients = new HashSet<EnemyLogicalLife>();
        private AcidItemCatalog.Definition activeDefinition;
        private HealthEffectSource source;
        private int sceneHandle;
        public HealthEffectSource Source => source;

        public AcidItemEffects(IItemCombatHost host, IItemOwnershipView ownership)
        { this.host = host; this.ownership = ownership; }

        public bool IsCurrent
        {
            get
            {
                if (activeDefinition == null || host.Transform == null || !host.Transform.gameObject.activeInHierarchy
                    || !host.Enabled || !host.HasStatsOwner || host.IsDead || sceneHandle != SceneManager.GetActiveScene().handle) return false;
                var owned = ownership.AcidDefinition;
                return owned != null && owned.Id == activeDefinition.Id && source == host.GetItemHealthEffectSource(owned.Id, "puddle");
            }
        }

        public void SyncOwnership() { if (activeDefinition != null && !IsCurrent) Clear(); }

        public AcidPuddle Spawn(Vector3 position)
        {
            SyncOwnership();
            var definition = ownership.AcidDefinition;
            if (definition == null || host.Transform == null || !host.Transform.gameObject.activeInHierarchy
                || !host.Enabled || !host.HasStatsOwner || host.IsDead) return null;
            if (activeDefinition == null)
            {
                activeDefinition = definition; source = host.GetItemHealthEffectSource(definition.Id, "puddle");
                sceneHandle = SceneManager.GetActiveScene().handle;
            }
            recipients.RemoveWhere(life => life.IsRetired);
            puddles.RemoveAll(p => p == null || !p.gameObject.activeInHierarchy);
            // Preserve first-nearby selection and keep capped fields alive until their ticks can run.
            foreach (var puddle in puddles)
            {
                Vector3 delta = puddle.transform.position - position; delta.y = 0;
                if (delta.sqrMagnitude > definition.Radius * definition.Radius) continue;
                puddle.Refresh(definition.TickDamage, definition.Duration);
                return puddle;
            }
            if (puddles.Count >= definition.MaxPuddles) return null;
            var created = AcidPuddle.CreateOwned(position, definition, this);
            if (created != null) puddles.Add(created);
            return created;
        }

        public void TrackRecipient(EnemyLogicalLife life)
        {
            recipients.RemoveWhere(value => value.IsRetired);
            if (life != null && !life.IsRetired) recipients.Add(life);
        }
        public void Detach(AcidPuddle puddle) => puddles.Remove(puddle);
        public void RetireItem(string id)
        { if (activeDefinition != null && string.Equals(activeDefinition.Id, id, StringComparison.OrdinalIgnoreCase)) Clear(); }
        public void Clear()
        {
            var old = puddles.ToArray(); puddles.Clear(); activeDefinition = null;
            foreach (var puddle in old) if (puddle != null && puddle.gameObject.activeInHierarchy) RuntimePool.Release(puddle.gameObject);
            foreach (var life in recipients) life.RemoveHealthSource(source);
            recipients.Clear(); source = default;
        }
    }
}
