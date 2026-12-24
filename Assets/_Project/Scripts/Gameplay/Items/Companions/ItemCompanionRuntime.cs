using System;
using System.Collections.Generic;
using UnityEngine;
using static Necrocis.ItemCompanionResources;
using static Necrocis.PlayerItemIds;

namespace Necrocis
{
    internal sealed class ItemCompanionRuntime
    {
        private readonly IItemCompanionOwner owner;
        private readonly IItemCombatHost host;
        private readonly IItemOwnershipView ownership;
        private readonly ItemCombatQueries queries;
        private IItemCombatSettings settings=>host.Settings;
        private readonly List<PlayerBioSummon> activeBioSummons = new List<PlayerBioSummon>();
        internal int ActiveCount => activeBioSummons.Count;
        private PlayerBloodDrone bloodDrone;
        private PlayerGuardianOrgan guardianOrgan;
        internal ItemCompanionRuntime(IItemCompanionOwner owner,IItemCombatHost host,IItemOwnershipView ownership,ItemCombatQueries queries)
        {this.owner=owner;this.host=host;this.ownership=ownership;this.queries=queries;}
        private static readonly Func<GameObject> CreateBloodDroneFunc = CreateBloodDroneObject;
        private static readonly Func<GameObject> CreateGuardianOrganFunc = CreateGuardianOrganObject;
        internal static readonly Func<GameObject> CreateBloodDroneProjectileFunc = CreateBloodDroneProjectileObject;
        private static readonly Func<GameObject> CreateBioSummonFunc = CreateBioSummonObject;
        internal void UpdateBloodDrone()
        {
            if (!owner.HasBloodDroneItem)
            {
                if (bloodDrone != null)
                {
                    ReleaseBloodDrone();
                }

                return;
            }

            if (bloodDrone != null)
            {
                return;
            }

            GameObject droneObject = RuntimePool.Acquire(BloodDronePoolName, CreateBloodDroneFunc);
            if (droneObject == null)
            {
                return;
            }

            droneObject.name = "BloodDrone";
            bloodDrone = droneObject.GetComponent<PlayerBloodDrone>();
            bloodDrone.Initialize(owner);
        }

        internal void ReleaseBloodDrone()
        {
            if (bloodDrone == null)
            {
                return;
            }

            bloodDrone.ClearOwner();
            RuntimePool.Release(bloodDrone.gameObject);
            bloodDrone = null;
        }

        internal void UpdateGuardianOrgan()
        {
            if (!owner.HasGuardianOrganItem)
            {
                if (guardianOrgan != null)
                {
                    ReleaseGuardianOrgan();
                }

                return;
            }

            if (guardianOrgan != null)
            {
                return;
            }

            GameObject guardianObject = RuntimePool.Acquire(GuardianOrganPoolName, CreateGuardianOrganFunc);
            if (guardianObject == null)
            {
                return;
            }

            guardianObject.name = "GuardianOrgan";
            guardianOrgan = guardianObject.GetComponent<PlayerGuardianOrgan>();
            guardianOrgan.Initialize(owner);
        }

        internal void ReleaseGuardianOrgan()
        {
            if (guardianOrgan == null)
            {
                return;
            }

            guardianOrgan.ClearOwner();
            RuntimePool.Release(guardianOrgan.gameObject);
            guardianOrgan = null;
        }

        internal void SpawnBioSummon(
            PlayerBioSummon.SummonKind kind,
            Vector3 position,
            Sprite sprite,
            Sprite[] attackSprites,
            Vector3 visualScale,
            Color color,
            float damage,
            float lifetime,
            float searchRadius,
            float attackRadius,
            float attackInterval,
            bool destroyOnAttack, Sprite[] moveFrames = null)
        {
            GameObject summonObject = RuntimePool.Acquire(BioSummonPoolName, CreateBioSummonFunc);
            if (summonObject == null || !summonObject.TryGetComponent(out PlayerBioSummon summon))
            {
                RuntimePool.Release(summonObject);
                return;
            }

            summonObject.name = kind == PlayerBioSummon.SummonKind.Spore ? "SporeSummon" : "InfectedHostAlly";
            summonObject.transform.position = position;
            // Consecutive one-hit spores share this acquisition's fractional damage on each target.
            HealthEffectSource? source = kind == PlayerBioSummon.SummonKind.Spore && host.HasStatsOwner
                ? host.GetItemHealthEffectSource(SporeColonyId, "impact") : (HealthEffectSource?)null;
            summon.Initialize(owner, kind, sprite, attackSprites, visualScale, color, damage, lifetime,
                searchRadius, attackRadius, attackInterval, destroyOnAttack, moveFrames, source);
            activeBioSummons.Add(summon);
        }

        internal void CleanupBioSummonList()
        {
            for (int i = activeBioSummons.Count - 1; i >= 0; i--)
            {
                if (activeBioSummons[i] == null || !activeBioSummons[i].gameObject.activeInHierarchy)
                {
                    activeBioSummons.RemoveAt(i);
                }
            }
        }

        internal int CountBioSummons(PlayerBioSummon.SummonKind kind)
        {
            CleanupBioSummonList();
            int count = 0;
            for (int i = 0; i < activeBioSummons.Count; i++)
            {
                if (activeBioSummons[i] != null && activeBioSummons[i].Kind == kind && !activeBioSummons[i].HasExpired)
                {
                    count++;
                }
            }

            return count;
        }

        internal void ClearInfectedHosts() => ClearSummons(PlayerBioSummon.SummonKind.InfectedHost);

        internal void ClearSummons(PlayerBioSummon.SummonKind kind)
        {
            for (int i = activeBioSummons.Count - 1; i >= 0; i--)
                if (activeBioSummons[i] != null && activeBioSummons[i].Kind == kind)
                    activeBioSummons[i].ReleaseToPool();
        }

        internal void ClearBioCompanions()
        {
            for (int i = activeBioSummons.Count - 1; i >= 0; i--)
            {
                if (activeBioSummons[i] != null)
                {
                    activeBioSummons[i].ReleaseToPool();
                }
            }

            activeBioSummons.Clear();
            if (bloodDrone != null)
            {
                ReleaseBloodDrone();
            }

            if (guardianOrgan != null)
            {
                ReleaseGuardianOrgan();
            }
        }

        internal void ReleaseBioSummon(PlayerBioSummon summon)
        {
            if (summon == null)
            {
                return;
            }

            activeBioSummons.Remove(summon);
            RuntimePool.Release(summon.gameObject);
        }

        private static GameObject CreateBloodDroneObject()
        {
            GameObject obj = new GameObject("BloodDrone");
            obj.AddComponent<PlayerBloodDrone>();
            return obj;
        }

        private static GameObject CreateGuardianOrganObject()
        {
            GameObject obj = new GameObject("GuardianOrgan");
            obj.AddComponent<PlayerGuardianOrgan>();
            return obj;
        }

        private static GameObject CreateBloodDroneProjectileObject()
        {
            GameObject obj = new GameObject("BloodDroneProjectile");
            obj.AddComponent<PlayerBioProjectile>();
            return obj;
        }

        private static GameObject CreateBioSummonObject()
        {
            GameObject obj = new GameObject("PlayerBioSummon");
            obj.AddComponent<SpriteRenderer>();
            obj.AddComponent<PlayerBioSummon>();
            return obj;
        }
        // Both colony clocks store scaled game time and advance before any combat callbacks.
        private sealed class ColonyClock
        {
            private double next = double.PositiveInfinity;
            internal bool Owned => !double.IsPositiveInfinity(next);
            internal void Set(bool owned, double period, SavedItemStateData row, double remaining)
            {
                if (!owned) next = double.PositiveInfinity;
                else if (!Owned || row != null)
                    next = Time.timeAsDouble + (double.IsFinite(remaining) ? Math.Clamp(remaining, 0, period) : period);
            }
            internal double Remaining(double period) => Math.Clamp(next - Time.timeAsDouble, 0, period);
            internal bool TakeDue(double period)
            {
                double overdue = Time.timeAsDouble + 1e-7 - next;
                if (overdue < 0) return false;
                next += (Math.Floor(overdue / period) + 1) * period;
                return true;
            }
        }

        private readonly ColonyClock sporeClock = new ColonyClock();
        private readonly ColonyClock bindClock = new ColonyClock();
        private StatusItemAcquisition bindOwner;
        private double SporePeriod => Mathf.Max(.1f, settings.sporeSpawnInterval);
        private double BindPeriod => Mathf.Max(.1f, settings.tentacleBindInterval);

        internal void SetSporeOwned(bool owned, SavedItemStateData saved)
        {
            if (!owned && sporeClock.Owned) ClearSummons(PlayerBioSummon.SummonKind.Spore);
            sporeClock.Set(owned, SporePeriod, saved, saved?.hasSporeSpawnTimer == true ? saved.sporeSpawnSecondsRemaining : SporePeriod);
        }

        internal void CaptureSporeTimer(SavedItemStateData state)
        {
            state.hasSporeSpawnTimer = sporeClock.Owned;
            state.sporeSpawnSecondsRemaining = sporeClock.Remaining(SporePeriod);
        }

        internal void SetTentacleOwned(bool owned, SavedItemStateData saved)
        {
            if (!owned || saved != null) ClearTentacleBindings();
            bindClock.Set(owned, BindPeriod, saved, saved?.hasTentacleBindTimer == true ? saved.tentacleBindSecondsRemaining : BindPeriod);
        }

        internal void CaptureBindTimer(SavedItemStateData state)
        {
            state.hasTentacleBindTimer = bindClock.Owned;
            state.tentacleBindSecondsRemaining = bindClock.Remaining(BindPeriod);
        }

        internal void ClearTentacleBindings()
        {
            if (bindOwner == null) return;
            var retired = bindOwner;
            bindOwner = null;
            retired.Retire();
            using var targets = EnemyHitLife.CaptureOwned(EnemyController.ActiveEnemyControllers);
            for (int i = 0; i < targets.Length; i++)
                if (targets[i].IsCurrent) targets[i].Enemy.StatusEffects?.RemoveItemSlow(retired);
        }

        public void UpdateBioCompanionItems()
        {
            CleanupBioSummonList();
            UpdateSporeColony();
            UpdateBloodDrone();
            UpdateGuardianOrgan();
            UpdateTentacleColony();
        }

        public void UpdateSporeColony()
        {
            if (ownership.hasSporeColonyItem && !host.IsDead && Time.timeScale > 0 && sporeClock.TakeDue(SporePeriod))
                SpawnSporeSummon();
        }

        public void UpdateTentacleColony()
        {
            if (ownership.hasTentacleColonyItem && !host.IsDead && Time.timeScale > 0 && bindClock.TakeDue(BindPeriod))
                ApplyTentacleBind();
        }

        public void TrySpawnInfectedHost(EnemyController defeatedEnemy)
        {
            if (!ownership.HasInfectedHost || defeatedEnemy == null || !queries.CanInfectEnemy(defeatedEnemy))
            {
                return;
            }

            if (CountBioSummons(PlayerBioSummon.SummonKind.InfectedHost) >= Mathf.Max(1, settings.infectedHostMaxAllies))
            {
                return;
            }

            float chance = Mathf.Clamp01(settings.infectedHostChance);
            if (chance <= 0 || (chance < 1 && UnityEngine.Random.value >= chance))
            {
                return;
            }

            Sprite enemySprite = queries.FindEnemySprite(defeatedEnemy);
            Sprite[] attackSprites = queries.FindEnemyAttackSprites(defeatedEnemy);
            Vector3 visualScale = queries.FindEnemyVisualScale(defeatedEnemy, Vector3.one * 0.9f);
            float damage = host.HasStatsOwner ? Mathf.Max(0f, host.AttackPower) * Mathf.Max(0f, settings.infectedHostDamageMultiplier) : 0f;
            SpawnBioSummon(
                PlayerBioSummon.SummonKind.InfectedHost,
                defeatedEnemy.transform.position,
                enemySprite,
                attackSprites,
                visualScale,
                new Color(.70f, 1f, .90f, 1f),
                damage,
                Mathf.Max(0.1f, settings.infectedHostLifetime),
                Mathf.Max(0.1f, settings.infectedHostSearchRadius),
                Mathf.Max(0.1f, settings.infectedHostAttackRadius),
                Mathf.Max(0.1f, settings.infectedHostAttackInterval),
                false, defeatedEnemy.Config?.moveSprites);
        }

        public void SpawnSporeSummon()
        {
            Vector2 offset2D = UnityEngine.Random.insideUnitCircle;
            if (offset2D.sqrMagnitude <= 0.0001f)
            {
                offset2D = Vector2.right;
            }

            Vector3 desiredPosition = host.Transform.position + new Vector3(offset2D.x, 0f, offset2D.y).normalized * 1.2f;
            Vector3 spawnPosition = queries.ResolveGroundSpawnPosition(desiredPosition, 0.15f);
            float damage = host.HasStatsOwner ? Mathf.Max(0, host.AttackPower) * Mathf.Max(0, settings.sporeDamageMultiplier) : 0;
            Sprite sporeSprite = TextureSpriteCache.LoadResourceSprite(SporeJumperPath);
            if (sporeSprite == null)
            {
                sporeSprite = TextureSpriteCache.GetCircleSprite();
            }

            SpawnBioSummon(
                PlayerBioSummon.SummonKind.Spore,
                spawnPosition,
                sporeSprite,
                null,
                Vector3.one * TextureSpriteCache.GetUniformScaleForWorldSize(sporeSprite, .85f),
                Color.white,
                damage,
                Mathf.Max(0.1f, settings.sporeLifetime),
                Mathf.Max(0.1f, settings.sporeSearchRadius),
                Mathf.Max(0.1f, settings.sporeBurstRadius),
                0.1f,
                true);
        }

        public void ApplyTentacleBind()
        {
            if (!ownership.hasTentacleColonyItem || !host.HasStatsOwner || host.IsDead || Time.timeScale <= 0) return;
            var selected = host.SharedTargets;
            selected.Clear();
            for (int i = 0; i < Mathf.Max(1, settings.tentacleMaxTargets); i++)
            {
                var enemy = queries.FindClosestEnemy(host.Transform.position, Mathf.Max(.1f, settings.tentacleBindRadius), selected);
                if (enemy == null) break;
                selected.Add(enemy);
            }
            if (selected.Count == 0) return;

            // Kills and stat callbacks can change the shared list, recycle a target, or remove this item.
            using var targets = EnemyHitLife.CaptureOwned(selected);
            var source = host.GetItemHealthEffectSource(TentacleColonyId, "bind");
            var acquisition = bindOwner ??= new StatusItemAcquisition(tentacleBind: true);
            float damage = Mathf.Max(0, host.AttackPower) * Mathf.Max(0, settings.tentacleDamageMultiplier);
            for (int i = 0; i < targets.Length && !acquisition.Retired; i++)
            {
                var life = targets[i];
                if (!life.IsActiveCandidate || !queries.IsEnemyTargetable(life.Enemy)) continue;
                queries.EnsureStatusController(life.Enemy)?.ApplyItemSlow(Mathf.Clamp01(settings.tentacleSlowRatio),
                    Mathf.Max(.1f, settings.tentacleBindDuration), acquisition);
                if (damage > 0 && !acquisition.Retired && life.IsActiveCandidate)
                    life.Enemy.TakeCompanionDamage(damage, source);
            }
        }
    }
}
