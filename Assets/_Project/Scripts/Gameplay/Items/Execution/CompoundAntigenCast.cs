using System.Collections.Generic;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace Necrocis
{
    internal sealed class CompoundAntigenRuntime
    {
        internal sealed class Cooldown
        {
            internal double ReadyAt = double.NegativeInfinity;
            internal bool Pending;
        }

        private ConditionalWeakTable<EnemyLogicalLife, Cooldown> targets;
        internal uint Generation { get; private set; }

        internal Cooldown TryReserve(EnemyLogicalLife life, double now)
        {
            targets ??= new ConditionalWeakTable<EnemyLogicalLife, Cooldown>();
            var cooldown = targets.GetValue(life, _ => new Cooldown());
            if (cooldown.Pending || now < cooldown.ReadyAt) return null;
            cooldown.Pending = true;
            return cooldown;
        }

        internal void Clear()
        {
            targets = null;
            unchecked { Generation++; }
        }
    }

    // An area skill or fan shares one budget across all of its primary hits.
    internal sealed class CompoundAntigenCast
    {
        private const double DamageMultiplier = 1.22d;
        private const double CooldownSeconds = 6d;
        private const int MaxTargets = 2;
        private readonly CompoundAntigenRuntime runtime;
        private readonly uint generation;
        private readonly HashSet<long> seen = new HashSet<long>();
        private readonly HashSet<long> pending = new HashSet<long>();
        private int reserved;
        private int activated;

        internal CompoundAntigenCast(CompoundAntigenRuntime runtime)
        {
            this.runtime = runtime;
            generation = runtime.Generation;
        }

        internal DamageResult Apply(EnemyController target, BasicAttackDamage damage, HealthEffectSource source)
        {
            var life = target.LogicalLife;
            if (life == null || generation != runtime.Generation || activated >= MaxTargets
                || !float.IsFinite(damage.Value) || damage.Value <= 0f || seen.Contains(life.Id) || !pending.Add(life.Id))
                return DirectSkillItemCast.DealDamage(target, damage, source);

            double now = Time.timeAsDouble;
            var cooldown = activated + reserved < MaxTargets && HasTwoStatuses(target.StatusEffects)
                ? runtime.TryReserve(life, now) : null;
            if (cooldown != null) reserved++;
            var impact = new Impact(this, life.Id, cooldown, now);
            BasicAttackDamage amount = cooldown != null
                ? BasicAttackDamage.FromPrecise(damage.LedgerAmount * DamageMultiplier) : damage;
            Vector3 position = target.transform.position;
            try
            {
                var hit = target.TakeItemHit(new ItemTargetHit(amount, impact), source);
                if (cooldown != null && hit.IsUnblockedHit) CombatVfx.PlayCompoundAntigen(position);
                return hit;
            }
            finally
            {
                // A rejected ledger entry leaves both the cast slot and target cooldown available.
                Release(life.Id, cooldown);
            }
        }

        private static bool HasTwoStatuses(EnemyStatusEffectController status) =>
            status != null && (status.IsPoisoned ? status.IsBleeding || status.IsSlowed : status.IsBleeding && status.IsSlowed);

        private void Release(long targetId, CompoundAntigenRuntime.Cooldown cooldown)
        {
            if (!pending.Remove(targetId) || cooldown == null) return;
            reserved--;
            cooldown.Pending = false;
        }

        internal readonly struct Impact
        {
            private readonly CompoundAntigenCast cast;
            private readonly long targetId;
            private readonly CompoundAntigenRuntime.Cooldown cooldown;
            private readonly double now;

            internal Impact(CompoundAntigenCast cast, long targetId, CompoundAntigenRuntime.Cooldown cooldown, double now)
            {
                this.cast = cast;
                this.targetId = targetId;
                this.cooldown = cooldown;
                this.now = now;
            }

            internal void Commit()
            {
                if (cast == null) return;
                cast.Release(targetId, cooldown);
                cast.seen.Add(targetId);
                if (cooldown == null || cast.generation != cast.runtime.Generation) return;
                cooldown.ReadyAt = now + CooldownSeconds;
                cast.activated++;
            }
        }
    }

    internal readonly struct DirectSkillItemCast : System.IDisposable
    {
        internal readonly FrozenFissureCast Fissure;
        internal readonly NerveWickRuntime.Cast Wick;
        private readonly CompoundAntigenCast antigen;
        internal readonly CombatLinkItems.SkillCast Links;

        internal DirectSkillItemCast(FrozenFissureCast fissure, CompoundAntigenCast antigen, NerveWickRuntime.Cast wick)
        {
            Fissure = fissure;
            this.antigen = antigen;
            Links = null;
            Wick = wick;
        }

        internal DirectSkillItemCast(DirectSkillItemCast origin, CombatLinkItems.SkillCast links)
        {
            Fissure = origin.Fissure;
            Wick = origin.Wick;
            antigen = origin.antigen;
            Links = links;
        }

        // Arrows keep the shared hit context after the caster finishes the action.
        public void Dispose() => Links?.EndBody();

        internal DamageResult ApplyDamage(EnemyController target, float damage, HealthEffectSource source)
            => Links != null ? Links.ApplyHit(target, damage, source, this) : ApplyBaseDamage(target, damage, source);

        internal DamageResult ApplyBaseDamage(EnemyController target, BasicAttackDamage damage, HealthEffectSource source)
            => antigen?.Apply(target, damage, source) ?? DealDamage(target, damage, source);

        internal static DamageResult DealDamage(EnemyController target, BasicAttackDamage damage, HealthEffectSource source)
            => damage.Precise ? target.TakeItemHit(new ItemTargetHit(damage), source)
                : target.TryTakeDamage(damage.Value, source);
    }
}
