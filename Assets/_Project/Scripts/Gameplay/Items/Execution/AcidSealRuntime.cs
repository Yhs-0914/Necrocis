using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Necrocis
{
    internal sealed class AcidSealRuntime : IAcidPuddleOwner
    {
        internal const float Radius = .9f;
        internal const float Duration = 2f;
        internal const float TickInterval = 1f;
        internal const float TickDamage = .4f;
        private const double Cooldown = 5d;
        private const string Id = PlayerItemIds.AcidSealId;

        private readonly IItemCombatHost host;
        private readonly HashSet<EnemyLogicalLife> recipients = new HashSet<EnemyLogicalLife>();
        private AcidPuddle field;
        private int? sceneHandle;
        private uint generation;
        private double readyAt = double.NegativeInfinity;

        public HealthEffectSource Source { get; private set; }
        public bool IsCurrent => sceneHandle == SceneManager.GetActiveScene().handle && IsOwned;
        private bool IsOwned => host.Enabled && host.HasStatsOwner && !host.IsDead
            && host.Transform != null && host.Transform.gameObject.activeInHierarchy && host.InventoryContains(Id);

        internal AcidSealRuntime(IItemCombatHost host) => this.host = host;

        internal AcidSealHit Prepare(EnemyController target)
        {
            SyncScene();
            return field == null && Time.timeAsDouble >= readyAt && IsOwned && target.StatusEffects?.IsPoisoned == true
                ? new AcidSealHit(this, generation, target.transform.position) : default;
        }

        internal void Spawn(uint expectedGeneration, Vector3 position, double now)
        {
            if (generation != expectedGeneration || field != null || now < readyAt || !IsOwned) return;
            double previousReady = readyAt;
            readyAt = now + Cooldown;
            sceneHandle = SceneManager.GetActiveScene().handle;
            Source = host.GetItemHealthEffectSource(Id, "puddle");
            position.y = PlayerWorldBindings.ResolveSurface?.Invoke()?.GetGroundHeight(position) ?? position.y;
            field = AcidPuddle.CreateSeal(position, this);
            if (field == null) readyAt = previousReady;
        }

        internal void SyncScene()
        {
            if (sceneHandle.HasValue && sceneHandle.Value != SceneManager.GetActiveScene().handle) Clear();
        }

        public void TrackRecipient(EnemyLogicalLife life)
        {
            recipients.RemoveWhere(value => value.IsRetired);
            if (life != null && !life.IsRetired) recipients.Add(life);
        }

        public void Detach(AcidPuddle puddle)
        {
            if (field == puddle) field = null;
        }

        public void Clear()
        {
            unchecked { generation++; }
            var old = field;
            field = null;
            sceneHandle = null;
            readyAt = double.NegativeInfinity;
            if (old != null && old.gameObject.activeInHierarchy) RuntimePool.Release(old.gameObject);
            foreach (var life in recipients) life.RemoveHealthSource(Source);
            recipients.Clear();
            Source = default;
        }
    }

    public readonly struct AcidSealHit
    {
        private readonly AcidSealRuntime runtime;
        private readonly uint generation;
        private readonly Vector3 position;

        internal AcidSealHit(AcidSealRuntime runtime, uint generation, Vector3 position)
        {
            this.runtime = runtime;
            this.generation = generation;
            this.position = position;
        }

        internal void Resolve(DamageResult hit)
        {
            if (hit.IsUnblockedHit) runtime?.Spawn(generation, position, Time.timeAsDouble);
        }
    }
}
