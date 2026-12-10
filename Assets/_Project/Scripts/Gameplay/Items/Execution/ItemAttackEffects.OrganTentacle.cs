using System;
using System.Collections.Generic;
using UnityEngine;
using static Necrocis.PlayerItemIds;

namespace Necrocis
{
    internal sealed partial class ItemAttackEffects
    {
        private readonly struct TentacleTarget : IComparable<TentacleTarget>
        {
            internal readonly EnemyHitLife Life;
            private readonly float distanceSquared;
            private readonly long spawnOrder;

            internal TentacleTarget(EnemyController enemy, float distanceSquared)
            {
                Life = new EnemyHitLife(enemy);
                this.distanceSquared = distanceSquared;
                spawnOrder = EnemyHitLife.Identity(enemy);
            }

            public int CompareTo(TentacleTarget other)
            {
                int byDistance = distanceSquared.CompareTo(other.distanceSquared);
                return byDistance != 0 ? byDistance : spawnOrder.CompareTo(other.spawnOrder);
            }
        }

        public void UpdateTentacleAutoAttack()
        {
            if (Time.timeScale <= 0f || !host.HasStatsOwner || host.IsDead || !timed.tentacleClock.TakeDueStrike(Time.timeAsDouble))
                return;

            Vector3 center = host.Transform.position;
            using var lease = ListLease<TentacleTarget>.Rent();
            var targets = lease.Items;
            CollectTentacleTargets(targets, center, host.GetPlayerVisualCenter().y);
            if (targets.Count == 0) return;

            var source = host.GetItemHealthEffectSource(OrganTentacleId, "strike");
            float damage = Mathf.Max(.1f, BeamAttackProfile.Scale(host.AttackPower, settings.organTentacleAutoAttackDamageMultiplier));
            int remaining = Mathf.Max(1, settings.organTentacleMaxTargets);
            uint equippedVersion = timed.tentacleClock.Version;
            uint session = sessionVersion;
            bool canSwitchTarget = true;
            foreach (var target in targets)
            {
                var life = target.Life;
                var enemy = life.Enemy;
                if (!life.IsActiveCandidate || enemy.IsDead || enemy.IsRetiringLifetime) continue;

                var hit = PrepareTargetHit(enemy, damage, canSwitchTarget);
                float adjusted = hit.Damage;
                Vector3 hitPosition = enemy.transform.position;
                host.PlayOrganTentacleStrike(enemy);
                var directHit = enemy.TakeItemHit(hit, source);
                if (directHit.IsUnblockedHit) canSwitchTarget = false;
                if (session != sessionVersion || equippedVersion != timed.tentacleClock.Version || host.IsDead) return;
                TryApplyPostDamageExecutionInstinct(enemy, adjusted, directHit, life.Generation);
                if (session != sessionVersion || equippedVersion != timed.tentacleClock.Version || host.IsDead) return;
                ApplyCommonOnHitEffects(enemy, adjusted, hitPosition, life.Generation, ItemHitOrigin.IndirectItem);
                if (--remaining == 0) break;
            }
        }

        private void CollectTentacleTargets(List<TentacleTarget> targets, Vector3 center, float sightHeight)
        {
            float radius = Mathf.Max(.5f, settings.organTentacleAutoAttackRadius);
            Vector3 origin = new Vector3(center.x, sightHeight, center.z);
            foreach (var enemy in EnemyController.ActiveEnemyControllers)
            {
                if (!ItemEnemyQueries.IsTargetable(enemy) || enemy.IsRetiringLifetime) continue;
                Vector3 delta = enemy.transform.position - center;
                delta.y = 0f;
                float squared = delta.sqrMagnitude;
                if (squared > radius * radius) continue;
                float distance = Mathf.Sqrt(squared);
                if (distance > 0f && HomingTargeting.IsAimBlocked(origin, delta / distance, distance, host.Transform)) continue;
                targets.Add(new TentacleTarget(enemy, squared));
            }
            targets.Sort();
        }
    }
}
