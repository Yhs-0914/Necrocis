using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Necrocis
{
    internal sealed class NerveWickRuntime
    {
        private const double CooldownSeconds = 5d;
        private const double DamageRatio = .25d;
        private sealed class Cooldown
        {
            internal double ReadyAt = double.NegativeInfinity;
        }

        private readonly IItemCombatHost host;
        private readonly HashSet<EnemyLogicalLife> recipients = new HashSet<EnemyLogicalLife>();
        private ConditionalWeakTable<EnemyLogicalLife, Cooldown> targets;
        private HealthEffectSource source;
        private uint generation;

        internal NerveWickRuntime(IItemCombatHost host) => this.host = host;

        internal Cast Capture() => new Cast(this, generation);

        private NerveWickHit Prepare(uint expectedGeneration, EnemyController target)
        {
            if (expectedGeneration != generation || target == null || target.LogicalLife == null
                || target.StatusEffects is not { IsBleeding: true, IsPoisoned: false }) return default;
            if (targets != null && targets.TryGetValue(target.LogicalLife, out var cooldown)
                && Time.timeAsDouble < cooldown.ReadyAt) return default;
            float power = host.AttackPower;
            return power > 0f && float.IsFinite(power)
                ? new NerveWickHit(this, generation, target, BasicAttackDamage.FromHealthRatio(power * DamageRatio))
                : default;
        }

        internal void Activate(uint preparedGeneration, EnemyHitLife life, BasicAttackDamage damage)
        {
            if (preparedGeneration != generation || !host.Enabled || !host.HasStatsOwner || host.IsDead
                || !life.IsActiveCandidate) return;
            var enemy = life.Enemy;
            var logical = enemy.LogicalLife;
            if (enemy.IsDead || enemy.IsRetiringLifetime || logical == null || enemy.StatusEffects?.IsPoisoned != true) return;
            double now = Time.timeAsDouble;
            targets ??= new ConditionalWeakTable<EnemyLogicalLife, Cooldown>();
            var cooldown = targets.GetValue(logical, _ => new Cooldown());
            double previous = cooldown.ReadyAt;
            if (now < previous) return;

            cooldown.ReadyAt = now + CooldownSeconds;
            source = host.GetItemHealthEffectSource(PlayerItemIds.NerveWickId, "ignition");
            if (recipients.Add(logical) && recipients.Count % 64 == 0)
                recipients.RemoveWhere(value => value.IsRetired);
            Vector3 position = enemy.MovementPosition;
            if (enemy.TakeItemHit(new ItemTargetHit(damage), source).IsUnblockedHit)
                CombatVfx.PlayNerveWick(position);
            else
                cooldown.ReadyAt = previous;
        }

        internal void Clear()
        {
            unchecked { generation++; }
            targets = null;
            foreach (var life in recipients) life.RemoveHealthSource(source);
            recipients.Clear();
            source = default;
        }

        internal readonly struct Cast
        {
            private readonly NerveWickRuntime runtime;
            private readonly uint generation;

            internal Cast(NerveWickRuntime runtime, uint generation)
            {
                this.runtime = runtime;
                this.generation = generation;
            }

            internal NerveWickHit Prepare(EnemyController target) => runtime?.Prepare(generation, target) ?? default;
        }
    }

    public readonly struct NerveWickHit
    {
        private readonly NerveWickRuntime runtime;
        private readonly uint generation;
        private readonly EnemyHitLife target;
        private readonly BasicAttackDamage damage;

        internal NerveWickHit(NerveWickRuntime runtime, uint generation, EnemyController target, BasicAttackDamage damage)
        {
            this.runtime = runtime;
            this.generation = generation;
            this.target = new EnemyHitLife(target);
            this.damage = damage;
        }

        internal void Resolve(DamageResult hit, bool startedPoison)
        {
            if (startedPoison && hit.IsUnblockedHit) runtime?.Activate(generation, target, damage);
        }
    }
}
