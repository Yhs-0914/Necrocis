using System.Collections.Generic;
using UnityEngine;
namespace Necrocis
{
    internal sealed class ItemKillEffectState
    {
        internal readonly List<(EnemyController enemy, uint generation)> electricChainCandidates = new List<(EnemyController, uint)>();
        internal bool applyingElectricChain;
        internal uint electricChainLifetimeVersion;
        internal readonly KillStackBuff Macrophage = new KillStackBuff(CharacterStatType.AttackPower);
        internal readonly KillStackBuff GluttonousOrgan = new KillStackBuff(CharacterStatType.MoveSpeed);
        internal double electricChainNextReadyTime;
        internal void RestoreElectricCooldown(SavedItemStateData saved, float cooldown)
        {
            electricChainNextReadyTime = RestoredDeadline(saved?.electricChainCooldownRemaining ?? 0d, cooldown);
        }
        internal void RestoreInfectionCooldown(SavedItemStateData saved, float cooldown)
        {
            infectionTransferNextReadyTime = RestoredDeadline(saved?.infectionTransferCooldownRemaining ?? 0d, cooldown);
        }
        private static double RestoredDeadline(double left, float cooldown) => Time.timeAsDouble
            + (double.IsFinite(left) ? System.Math.Clamp(left, 0d, Mathf.Max(0f, cooldown)) : 0d);
        internal double infectionTransferNextReadyTime;
        internal readonly SerumLeechRuntime serumLeech = new SerumLeechRuntime();
        internal readonly ColdBloomRuntime coldBloom = new ColdBloomRuntime();
        internal Collider[] parasiticBombHitBuffer = new Collider[32];
    }
    // Each item owns its modifier and its scaled-game-time deadline independently.
    internal sealed class KillStackBuff
    {
        private readonly CharacterStatType stat;
        private int stacks;
        private double expires;

        internal KillStackBuff(CharacterStatType stat) { this.stat = stat; }
        internal bool HasStacks => stacks > 0;

        internal void RegisterKill(CharacterStats recipient, int cap, float duration, float perStack)
        {
            double now = Time.timeAsDouble;
            int active = now < expires ? stacks : 0;
            Apply(recipient, Mathf.Min(active + 1, Mathf.Max(1, cap)), now + Mathf.Max(.1f, duration), perStack);
        }

        internal void Expire(CharacterStats recipient, bool owned)
        {
            if (HasStacks && (!owned || Time.timeAsDouble >= expires)) Clear(recipient);
        }

        internal void Capture(out int active, out double remaining)
        {
            remaining = HasStacks ? System.Math.Max(0d, expires - Time.timeAsDouble) : 0d;
            active = remaining > 0d ? stacks : 0;
        }

        internal void Restore(CharacterStats recipient, int count, double remaining, int cap, float duration, float perStack)
        {
            double left = double.IsFinite(remaining) ? System.Math.Clamp(remaining, 0d, Mathf.Max(.1f, duration)) : 0d;
            int active = left > 0d ? Mathf.Clamp(count, 0, Mathf.Max(1, cap)) : 0;
            Apply(recipient, active, Time.timeAsDouble + left, perStack);
        }

        internal void Clear(CharacterStats recipient) => Apply(recipient, 0, 0d, 0f);

        private void Apply(CharacterStats recipient, int count, double until, float perStack)
        {
            stacks = count;
            expires = count > 0 ? until : 0d;
            recipient?.SetSourceModifier(stat, count * Mathf.Max(0f, perStack), CharacterStatModifierMode.Flat, this);
        }
    }

    internal readonly struct ItemKillEffectSettings
    {
        internal readonly float electricChainDamage;
        internal readonly float electricChainRadius;
        internal readonly int electricChainMaxHits;
        internal readonly float electricChainCooldown;
        internal readonly float infectionTransferRadius;
        internal readonly int infectionTransferMaxTargets;
        internal readonly float infectionTransferDuration;
        internal readonly float infectionTransferTickInterval;
        internal readonly float infectionTransferTickDamage;
        internal readonly float infectionTransferCooldown;
        internal readonly float macrophageDuration;
        internal readonly float macrophageAttackBonusPerStack;
        internal readonly int macrophageMaxStacks;
        internal readonly float gluttonousOrganDuration;
        internal readonly float gluttonousOrganMoveBonusPerStack;
        internal readonly int gluttonousOrganMaxStacks;
        internal readonly float parasiticBombChance;
        internal readonly float parasiticBombRadius;
        internal readonly float parasiticBombDamageMultiplier;
        internal ItemKillEffectSettings(float electricChainDamage,float electricChainRadius,int electricChainMaxHits,float electricChainCooldown,float infectionTransferRadius,int infectionTransferMaxTargets,float infectionTransferDuration,float infectionTransferTickInterval,float infectionTransferTickDamage,float infectionTransferCooldown,float macrophageDuration,float macrophageAttackBonusPerStack,int macrophageMaxStacks,float gluttonousOrganDuration,float gluttonousOrganMoveBonusPerStack,int gluttonousOrganMaxStacks,float parasiticBombChance,float parasiticBombRadius,float parasiticBombDamageMultiplier)
        {
            this.electricChainDamage=electricChainDamage;
            this.electricChainRadius=electricChainRadius;
            this.electricChainMaxHits=electricChainMaxHits;
            this.electricChainCooldown=electricChainCooldown;
            this.infectionTransferRadius=infectionTransferRadius;
            this.infectionTransferMaxTargets=infectionTransferMaxTargets;
            this.infectionTransferDuration=infectionTransferDuration;
            this.infectionTransferTickInterval=infectionTransferTickInterval;
            this.infectionTransferTickDamage=infectionTransferTickDamage;
            this.infectionTransferCooldown=infectionTransferCooldown;
            this.macrophageDuration=macrophageDuration;
            this.macrophageAttackBonusPerStack=macrophageAttackBonusPerStack;
            this.macrophageMaxStacks=macrophageMaxStacks;
            this.gluttonousOrganDuration=gluttonousOrganDuration;
            this.gluttonousOrganMoveBonusPerStack=gluttonousOrganMoveBonusPerStack;
            this.gluttonousOrganMaxStacks=gluttonousOrganMaxStacks;
            this.parasiticBombChance=parasiticBombChance;
            this.parasiticBombRadius=parasiticBombRadius;
            this.parasiticBombDamageMultiplier=parasiticBombDamageMultiplier;
        }
    }
}
