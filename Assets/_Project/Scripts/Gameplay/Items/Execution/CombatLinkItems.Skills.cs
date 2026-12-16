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
            private readonly PlayerClassSkillController controller;
            private readonly uint ownerLife;
            private readonly uint[] owned;
            private readonly Dictionary<long, bool> distantAtCast = new Dictionary<long, bool>();
            private readonly HashSet<long> hits = new HashSet<long>();
            internal readonly bool IsE;
            internal readonly Vector3 Origin, Direction;
            internal readonly LayerMask Mask;
            private readonly float damageMultiplier;
            private int projectiles, resolving;
            private bool bodyEnded, finished, cancelled, pairedUsed, longUsed, medullaUsed;
            private Vector3 lastPosition;

            internal SkillCast(CombatLinkItems owner, PlayerClassSkillController controller, bool isE, Vector3 direction, LayerMask mask)
            {
                this.owner = owner; this.controller = controller; IsE = isE;
                Origin = owner.player.transform.position; Direction = direction; Mask = mask;
                ownerLife = owner.lifetime;
                owned = (uint[])owner.generations.Clone();
                damageMultiplier = 1f;
                if (isE && Has(12) && owner.counts[12] >= 6)
                {
                    owner.counts[12] = 0;
                    damageMultiplier *= 1.2f;
                }
                if (isE && Has(18) && owner.Ready(18) && owner.Now < owner.windows[18])
                {
                    owner.windows[18] = 0;
                    owner.Cooldown(18, 8);
                    damageMultiplier *= 1.18f;
                }
                if (!isE && Has(15)) owner.windows[15] = owner.Now + 3;
                if (Has(19))
                    foreach (var enemy in EnemyController.ActiveEnemyControllers)
                        if (enemy != null && !enemy.IsDead)
                            distantAtCast[EnemyHitLife.Identity(enemy)] = FlatDistance(Origin, enemy.transform.position) >= 4f;
            }

            internal bool Live => !cancelled && owner != null && owner.Alive && owner.lifetime == ownerLife;
            internal bool Finished => finished;
            internal bool Has(int index) => Live && owner.Has(index) && owned[index] == owner.generations[index];
            internal void RetainProjectile() { if (!finished) projectiles++; }
            internal void ReleaseProjectile() { projectiles = Math.Max(0, projectiles - 1); TryFinish(); }
            internal void EndBody(bool normal = true) { bodyEnded = true; cancelled |= !normal; TryFinish(); }

            internal DamageResult ApplyHit(EnemyController target, float damage, HealthEffectSource source)
            {
                if (target == null || target.IsDead) return DamageResult.Invalid;
                // A job change or inventory restore can end the item context while
                // an already-fired skill projectile is still completing its flight.
                if (!Live) return target.TryTakeDamage(damage, source);
                resolving++;
                try
                {
                    long id = EnemyHitLife.Identity(target);
                    var life = new EnemyHitLife(target);
                    Vector3 position = target.transform.position;
                    bool normalEnemy = !target.IsBossEncounter && !target.IsElite;
                    float outgoing = damage * damageMultiplier;
                    bool usePair = !IsE && !pairedUsed && Has(17) && owner.Ready(17)
                        && owner.pairedTargets.TryGetValue(id, out var mark) && mark.Target.IsCurrent && owner.Now < mark.Until;
                    bool useDistance = !longUsed && Has(19) && distantAtCast.TryGetValue(id, out bool distant) && distant;
                    if (usePair) outgoing *= 1.2f;
                    if (useDistance) outgoing *= 1.15f;
                    DamageResult result = target.TryTakeDamage(outgoing, source);
                    if (!result.IsUnblockedHit || !Live) return result;
                    hits.Add(id);
                    lastPosition = position;
                    if (Has(10)) owner.windows[10] = owner.Now + 2;
                    if (IsE && Has(17)) owner.pairedTargets[id] = new Mark(life, owner.Now + 5);
                    if (usePair)
                    {
                        pairedUsed = true;
                        owner.pairedTargets.Remove(id);
                        owner.Cooldown(17, 8);
                        owner.Pulse(position, .6f, new Color(.8f, .6f, 1f, .7f));
                    }
                    if (useDistance) longUsed = true;
                    if (IsE && !medullaUsed && Has(16) && owner.Ready(16) && result.Died && normalEnemy)
                    {
                        medullaUsed = true;
                        owner.Cooldown(16, 4);
                        controller.ReduceLinkedCooldown(false, .7f);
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
                if (hits.Count >= 3 && Has(11) && owner.Ready(11))
                {
                    owner.Cooldown(11, 5);
                    owner.Blast(11, lastPosition, 1.4f, owner.stats.AttackPower * .45f, Mask);
                }
                if (hits.Count == 0 && Has(13) && owner.Ready(13))
                {
                    float remaining = controller.LinkedCooldownRemaining(IsE);
                    float reduction = Mathf.Min(2f, remaining * .2f);
                    if (reduction <= 0f) return;
                    owner.Cooldown(13, 10);
                    controller.ReduceLinkedCooldown(IsE, reduction);
                    owner.Pulse(owner.player.transform.position, .7f, new Color(.6f, 1f, .8f, .6f));
                }
            }

            internal void EmitClassAttack(PlayerClassType job)
            {
                if (!IsE || !Has(14)) return;
                float damage = owner.stats.AttackPower * .45f;
                switch (job)
                {
                    case PlayerClassType.Warrior:
                        owner.Arc(14, Origin, Direction, 1.6f, 100f, damage, Mask);
                        break;
                    case PlayerClassType.Archer:
                        CombatLinkShot.Spawn(owner, 14, Direction, Origin + Vector3.up * .8f, damage, 3f, Mask);
                        break;
                    case PlayerClassType.Mage:
                        owner.StartCoroutine(owner.DelayedClassPulse(this, damage));
                        break;
                }
            }

            internal void Cancel() { cancelled = true; finished = true; }
        }

        internal SkillCast BeginSkill(PlayerClassSkillController controller, bool isE, Vector3 direction, LayerMask mask)
            => Alive ? new SkillCast(this, controller, isE, direction, mask) : null;

        private System.Collections.IEnumerator DelayedClassPulse(SkillCast cast, float damage)
        {
            yield return new WaitForSeconds(.45f);
            if (!cast.Has(14)) yield break;
            Blast(14, cast.Origin, 1.2f, damage, cast.Mask);
        }
    }
}
