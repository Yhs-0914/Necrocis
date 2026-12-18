using System;
using System.Collections.Generic;
using UnityEngine;
using Links = Necrocis.CombatLinkItemCatalog;

namespace Necrocis
{
    public sealed partial class CombatLinkItems
    {
        internal sealed class SkillCast
        {
            private readonly CombatLinkItems owner;
            private readonly PlayerClassSkillController controller;
            private readonly uint ownerLife, skillLife;
            private readonly uint[] owned;
            private readonly HashSet<long> distantAtCast;
            private readonly HashSet<long> hits;
            internal readonly bool IsE;
            internal readonly Vector3 Origin, Direction;
            internal readonly LayerMask Mask;
            private readonly float damageMultiplier;
            private int projectiles, resolving;
            private bool bodyEnded, finished, pairedUsed, longUsed, medullaUsed;
            private Vector3 lastPosition;

            internal SkillCast(CombatLinkItems owner, PlayerClassSkillController controller, bool isE, Vector3 direction, LayerMask mask)
            {
                this.owner = owner; this.controller = controller; IsE = isE;
                Origin = owner.player.transform.position; Direction = direction; Mask = mask;
                ownerLife = owner.lifetime;
                skillLife = owner.skillLifetime;
                owned = (uint[])owner.generations.Clone();
                damageMultiplier = 1f;
                if (isE && Has(Links.ManaReservoir) && owner.counts[Links.ManaReservoir] >= 6)
                {
                    owner.counts[Links.ManaReservoir] = 0;
                    damageMultiplier *= 1.2f;
                }
                if (!isE && Has(Links.ResidualMuscle)) owner.windows[Links.ResidualMuscle] = owner.Now + 3;
                if (Has(Links.ResonantBone)) hits = new HashSet<long>();
                if (Has(Links.LongSynapse))
                {
                    distantAtCast = new HashSet<long>();
                    foreach (var enemy in EnemyController.ActiveEnemyControllers)
                        if (enemy != null && !enemy.IsDead && FlatDistance(Origin, enemy.transform.position) >= 4f)
                            distantAtCast.Add(EnemyHitLife.Identity(enemy));
                }
            }

            internal bool Live => owner != null && owner.Alive && owner.lifetime == ownerLife && owner.skillLifetime == skillLife;
            internal bool Has(int index) => Live && owner.Has(index) && owned[index] == owner.generations[index];
            internal void RetainProjectile() { if (!finished) projectiles++; }
            internal void ReleaseProjectile() { projectiles = Math.Max(0, projectiles - 1); TryFinish(); }
            internal void EndBody() { bodyEnded = true; TryFinish(); }

            internal DamageResult ApplyHit(EnemyController target, float damage, HealthEffectSource source, DirectSkillItemCast cast)
            {
                if (target == null || target.IsDead) return DamageResult.Invalid;
                // A job change or inventory restore can end the item context while
                // an already-fired skill projectile is still completing its flight.
                if (!Live) return cast.ApplyBaseDamage(target, damage, source);
                resolving++;
                try
                {
                    long id = EnemyHitLife.Identity(target);
                    var life = new EnemyHitLife(target);
                    Vector3 position = target.transform.position;
                    bool normalEnemy = !target.IsBossEncounter && !target.IsElite;
                    float outgoing = damage * damageMultiplier;
                    bool usePair = !IsE && !pairedUsed && Has(Links.PairedNerve) && owner.Ready(Links.PairedNerve)
                        && owner.pairedTargets.TryGetValue(id, out var mark) && mark.Target.IsCurrent && owner.Now < mark.Until;
                    bool useDistance = !longUsed && Has(Links.LongSynapse) && distantAtCast.Contains(id);
                    if (usePair) outgoing *= 1.2f;
                    if (useDistance) outgoing *= 1.15f;
                    DamageResult result = cast.ApplyBaseDamage(target, outgoing, source);
                    if (!result.IsUnblockedHit || !Live) return result;
                    hits?.Add(id);
                    lastPosition = position;
                    if (Has(Links.ReflexGanglion)) owner.windows[Links.ReflexGanglion] = owner.Now + 2;
                    if (IsE && Has(Links.PairedNerve)) owner.pairedTargets[id] = new Mark(life, owner.Now + 5);
                    if (usePair)
                    {
                        pairedUsed = true;
                        owner.pairedTargets.Remove(id);
                        owner.Cooldown(Links.PairedNerve, 8);
                    }
                    if (useDistance) longUsed = true;
                    if (IsE && !medullaUsed && Has(Links.MedullaValve) && owner.Ready(Links.MedullaValve) && result.Died && normalEnemy)
                    {
                        medullaUsed = true;
                        owner.Cooldown(Links.MedullaValve, 4);
                        controller.ReduceLinkedUltimateCooldown(.7f);
                    }
                    return result;
                }
                finally { resolving--; TryFinish(); }
            }

            private void TryFinish()
            {
                if (finished || !bodyEnded || projectiles != 0 || resolving != 0) return;
                finished = true;
                if (!Live) return;
                if (hits != null && hits.Count >= 3 && Has(Links.ResonantBone) && owner.Ready(Links.ResonantBone))
                {
                    owner.Cooldown(Links.ResonantBone, 5);
                    owner.Blast(Links.ResonantBone, lastPosition, 1.4f, owner.stats.AttackPower * .45f, Mask);
                }
            }

            internal void EmitClassAttack(PlayerClassType job)
            {
                if (!IsE || !Has(Links.DifferentiationCell)) return;
                float damage = owner.stats.AttackPower * .45f;
                switch (job)
                {
                    case PlayerClassType.Warrior:
                        owner.Arc(Links.DifferentiationCell, Origin, Direction, 1.6f, 100f, damage, Mask);
                        break;
                    case PlayerClassType.Archer:
                        CombatLinkShot.Spawn(owner, Links.DifferentiationCell, Direction, Origin + Vector3.up * .8f, damage, 3f, Mask);
                        break;
                    case PlayerClassType.Mage:
                        owner.StartCoroutine(owner.DelayedClassPulse(this, damage));
                        break;
                }
            }
        }

        internal SkillCast BeginSkill(PlayerClassSkillController controller, bool isE, Vector3 direction, LayerMask mask)
            => activeItems > 0 && Alive ? new SkillCast(this, controller, isE, direction, mask) : null;

        private System.Collections.IEnumerator DelayedClassPulse(SkillCast cast, float damage)
        {
            yield return new WaitForSeconds(.45f);
            if (!cast.Has(Links.DifferentiationCell)) yield break;
            Blast(Links.DifferentiationCell, cast.Origin, 1.2f, damage, cast.Mask);
        }
    }
}
