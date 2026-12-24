using System;
using System.Collections.Generic;
using UnityEngine;

namespace Necrocis
{
    public sealed partial class CombatLinkItems
    {
        internal sealed class SkillCast
        {
            private readonly CombatLinkItems owner;
            private readonly uint ownerLife, skillLife;
            private readonly ulong acquiredBy;
            private readonly HashSet<long> hits;
            internal readonly bool IsE;
            internal readonly Vector3 Origin, Direction;
            internal readonly LayerMask Mask;
            private readonly float damageMultiplier;
            private readonly float power;
            private readonly PlayerClassType job;
            private bool bodyEnded, pairedUsed, reflexTriggered;
            private Vector3? pendingResonance;

            internal SkillCast(CombatLinkItems owner, PlayerClassType job, bool isE, Vector3 direction, LayerMask mask)
            {
                this.owner = owner; IsE = isE;
                this.job = job;
                power = owner.stats.AttackPower;
                Origin = owner.player.transform.position; Direction = direction; Mask = mask;
                ownerLife = owner.lifetime;
                skillLife = owner.skillLifetime;
                acquiredBy = owner.acquisitionSerial;
                damageMultiplier = 1f;
                if (isE && Has(PlayerItemIds.ManaReservoirId) && owner.states[PlayerItemIds.ManaReservoirId].Count >= 6)
                {
                    owner.states[PlayerItemIds.ManaReservoirId].Count = 0;
                    damageMultiplier = 1.3f;
                }
                if (!isE && Has(PlayerItemIds.ResidualMuscleId)) owner.MarkReturn(this);
                if (Has(PlayerItemIds.ResonantBoneId)) hits = new HashSet<long>();
            }

            internal bool Live => owner != null && owner.Alive && owner.lifetime == ownerLife && owner.skillLifetime == skillLife;
            internal bool Has(string id) => Live && owner.Has(id, acquiredBy);
            internal void EndBody()
            {
                if (bodyEnded) return;
                bodyEnded = true;
                if (!Live) return;
                if (!IsE) owner.FinishReturnCast(this);
                else if (Has(PlayerItemIds.DifferentiationCellId)) EmitClassAttack();
            }

            internal DamageResult ApplyHit(EnemyController target, float damage, HealthEffectSource source, DirectSkillItemCast cast)
            {
                if (target == null || target.IsDead) return DamageResult.Invalid;
                // A job change or inventory restore can end the item context while
                // an already-fired skill projectile is still completing its flight.
                if (!Live) return cast.ApplyBaseDamage(target, damage, source);
                long id = EnemyHitLife.Identity(target);
                var life = new EnemyHitLife(target);
                Vector3 position = target.transform.position;
                BasicAttackDamage outgoing = damage * damageMultiplier;
                bool usePair = !IsE && !pairedUsed && Has(PlayerItemIds.PairedNerveId) && owner.Ready(PlayerItemIds.PairedNerveId)
                    && owner.pairedTargets.TryGetValue(id, out var mark) && mark.Target.IsCurrent && owner.Now < mark.Until;
                // Preserve the 30% bonus through settlement so five marked hits at base 16 apply 104 HP.
                if (usePair) outgoing = BasicAttackDamage.FromPrecise(outgoing.LedgerAmount * 1.30d);
                if (Has(PlayerItemIds.DistanceLensId)) outgoing = outgoing.Scale(DistanceBonus(Origin, position));
                DamageResult result = cast.ApplyBaseDamage(target, outgoing, source);
                if (!result.IsUnblockedHit || !Live) return result;

                if (!reflexTriggered && Has(PlayerItemIds.ReflexGanglionId))
                {
                    reflexTriggered = true;
                    owner.ArmReflex();
                }
                if (IsE && Has(PlayerItemIds.PairedNerveId) && life.IsActiveCandidate && !target.IsDead)
                    owner.MarkPair(id, life);
                if (usePair && Has(PlayerItemIds.PairedNerveId))
                {
                    pairedUsed = true;
                    owner.RemoveMark(id);
                    owner.Cooldown(PlayerItemIds.PairedNerveId, PairCooldown);
                }
                if (hits != null && hits.Count < 3 && hits.Add(id) && hits.Count == 3
                    && Has(PlayerItemIds.ResonantBoneId) && owner.Ready(PlayerItemIds.ResonantBoneId))
                {
                    owner.Cooldown(PlayerItemIds.ResonantBoneId, ResonanceCooldown);
                    pendingResonance = position;
                }
                return result;
            }

            // Finish the primary target's item effects before resolving the third-hit explosion.
            internal void ResolveResonance()
            {
                if (!pendingResonance.HasValue) return;
                var position = pendingResonance.Value;
                pendingResonance = null;
                if (Has(PlayerItemIds.ResonantBoneId))
                    owner.Blast(PlayerItemIds.ResonantBoneId, position, 1.8f, Mathf.Max(1f, power * .6f), Mask, 5);
            }

            private void EmitClassAttack()
            {
                switch (job)
                {
                    case PlayerClassType.Warrior:
                        owner.Arc(PlayerItemIds.DifferentiationCellId, Origin, Direction, 2f, 100f, power * .50f, Mask, 3);
                        break;
                    case PlayerClassType.Archer:
                        CombatLinkShot.Spawn(owner, PlayerItemIds.DifferentiationCellId, Direction, Origin + Vector3.up * .8f, power * .75f, 6f, Mask);
                        break;
                    case PlayerClassType.Mage:
                        owner.StartCoroutine(owner.DelayedClassPulse(this, power * .40f));
                        break;
                }
            }
        }

        internal SkillCast BeginSkill(PlayerClassType job, bool isE, Vector3 direction, LayerMask mask)
            => states.Count > 0 && Alive ? new SkillCast(this, job, isE, direction, mask) : null;

        private System.Collections.IEnumerator DelayedClassPulse(SkillCast cast, float damage)
        {
            yield return new WaitForSeconds(.45f);
            if (!cast.Has(PlayerItemIds.DifferentiationCellId)) yield break;
            Blast(PlayerItemIds.DifferentiationCellId, cast.Origin, 2.5f, damage, cast.Mask, 4);
        }
    }
}
