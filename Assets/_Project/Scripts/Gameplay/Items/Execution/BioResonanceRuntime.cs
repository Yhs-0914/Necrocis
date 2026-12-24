using System;

namespace Necrocis
{
    // Preview is side-effect free. Only an accepted HP ledger entry can advance the chain.
    public readonly struct ItemTargetHit : IAcceptedDamageEffect
    {
        public float Damage => Amount.Value;
        internal BasicAttackDamage Amount { get; }
        private readonly CompoundAntigenCast.Impact antigen;
        private readonly BioResonanceRuntime resonance;
        private readonly EnemyLogicalLife life;
        private readonly uint itemGeneration;
        private readonly uint targetPhase;
        private readonly int maxStacks;
        private readonly bool canSwitch;
        private readonly double time;
        private readonly double window;

        public ItemTargetHit(float damage) : this(damage, null, null, 0, false, 0, 0, 0) { }

        internal ItemTargetHit(BasicAttackDamage damage) : this(damage, null, null, 0, false, 0, 0, 0) { }

        internal ItemTargetHit(BasicAttackDamage damage, CompoundAntigenCast.Impact antigen) : this(damage)
        {
            this.antigen = antigen;
        }

        internal ItemTargetHit(BasicAttackDamage damage, BioResonanceRuntime resonance, EnemyLogicalLife life, uint itemGeneration,
            bool canSwitch, double time, double window, int maxStacks)
        {
            Amount = damage;
            antigen = default;
            this.resonance = resonance;
            this.life = life;
            this.itemGeneration = itemGeneration;
            targetPhase = life?.CombatPhase ?? 0;
            this.canSwitch = canSwitch;
            this.time = time;
            this.window = window;
            this.maxStacks = maxStacks;
        }

        void IAcceptedDamageEffect.OnDamageCommitted()
        {
            antigen.Commit();
            resonance?.Confirm(life, itemGeneration, targetPhase, canSwitch, time, window, maxStacks);
        }
    }

    internal sealed class BioResonanceRuntime
    {
        private EnemyLogicalLife target;
        private uint itemGeneration;
        private uint targetPhase;
        private int stacks;
        private double lastHit;

        private int StacksOn(EnemyLogicalLife life, double now, double window) =>
            ReferenceEquals(target, life) && targetPhase == life.CombatPhase && life.ActiveTime(now) - lastHit <= window + 1e-9
                ? stacks : 0;

        internal ItemTargetHit Prepare(EnemyLogicalLife life, BasicAttackDamage damage, bool canSwitch, double now,
            float window, int maxStacks, float bonus)
        {
            if (life == null || life.IsSuspended || life.IsRetired || damage.Value <= 0f) return new ItemTargetHit(damage);
            double duration = Math.Max(.1d, window);
            int count = StacksOn(life, now, duration);
            if (count == 0 && !canSwitch) return new ItemTargetHit(damage);
            int limit = Math.Max(1, maxStacks);
            // Preserve authored decimal ratios (e.g. 90 × 1.30 must reach 117 whole HP).
            double multiplier = 1d + Math.Min(count, limit) * (double)(decimal)Math.Max(0f, bonus);
            return new ItemTargetHit(damage.Scale(multiplier), this, life, itemGeneration, canSwitch, now, duration, limit);
        }

        internal void Confirm(EnemyLogicalLife life, uint generation, uint phase, bool canSwitch, double now,
            double window, int maxStacks)
        {
            if (generation != itemGeneration || life.IsRetired || life.CombatPhase != phase) return;
            int count = StacksOn(life, now, window);
            if (count == 0 && !canSwitch) return;
            target = life;
            targetPhase = phase;
            lastHit = life.ActiveTime(now);
            stacks = Math.Min(count + 1, maxStacks);
        }

        internal void Clear()
        {
            unchecked { itemGeneration++; }
            target = null;
            stacks = 0;
            lastHit = 0;
        }
    }
}
