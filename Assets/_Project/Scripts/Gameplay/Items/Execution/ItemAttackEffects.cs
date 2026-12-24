using System;
using System.Collections.Generic;
using UnityEngine;
using static Necrocis.PlayerItemIds;
namespace Necrocis
{
    internal sealed partial class ItemAttackEffects
    {
        private readonly IItemCombatHost host;
        private IItemCombatSettings settings => host.Settings;
        private readonly IItemOwnershipView ownership;
        private readonly ItemCombatQueries queries;
        private readonly ItemTimedModifiers timed;
        internal AcidItemEffects Acid { get; }
        internal PeriodicItemEffects Poison { get; }
        internal PeriodicItemEffects Infection { get; }
        internal PeriodicItemEffects Bleed { get; }
        internal SlowItemEffects Slow { get; }
        internal ItemAttackEffects(IItemCombatHost host,IItemOwnershipView ownership,ItemCombatQueries queries,ItemTimedModifiers timed)
        {
            this.host=host;this.ownership=ownership;this.queries=queries;this.timed=timed;
            Acid=new AcidItemEffects(host,ownership);
            Poison = new PeriodicItemEffects(host, ownership, PeriodicStatus.Poison);
            Infection = new PeriodicItemEffects(host, ownership, PeriodicStatus.Poison);
            Bleed = new PeriodicItemEffects(host, ownership, PeriodicStatus.Bleed);
            Slow = new SlowItemEffects(host, ownership);
        }
        private uint sessionVersion;

        internal void InvalidateSession() { unchecked { sessionVersion++; } }
        internal readonly BioResonanceRuntime resonance = new BioResonanceRuntime();
        private readonly VoidCellTargeting voidTargets = new VoidCellTargeting();

        public bool TryGetGuidedBeamDirection(Vector3 origin, Vector3 direction, float range, out Vector3 aim)
        {
            aim = direction;
            if (!ownership.HasHomingCell) return false;
            var target = HomingTargeting.Nearest(origin, direction, range, HomingTargeting.BeamConeCosine, host.Transform);
            if (target == null) return false;
            Vector3 aimed = target.transform.position - origin;
            aimed.y = 0f;
            aim = aimed.normalized;
            return true;
        }

        internal ExplosionAttackProfile CaptureExplosionProfile(bool beam)
        {
            if (!ownership.HasExplosiveBloodCell) return default;
            return new ExplosionAttackProfile(GetRangedBasicDamageMultiplier(), GetExplosionRadius(),
                GetExplosionDamageMultiplier(), host.GetItemHealthEffectSource(ExplosiveBloodCellId, beam ? "beam-explosion" : "explosion"));
        }

        public int BeamHitBufferSize => Mathf.Max(1, settings.beamHitBufferSize);
        public float BeamRadius => BeamRadiusForScale(GetScaleMultiplier());
        public float BeamRadiusForScale(float scale) => Mathf.Max(0.05f, settings.beamRadius) * scale * (ownership.HasPulseBullet ? 1.2f : 1f);
        public float BeamDamageMultiplier => CaptureBeamProfile().DamageMultiplier;
        public BeamAttackProfile CaptureBeamProfile()
        {
            var definition = ownership.BeamDefinition;
            // The no-beam getter keeps the existing 80% baseline; HasBeamOrgan controls attack conversion.
            decimal baseRatio = (decimal)(definition?.DamageMultiplier ?? .8f);
            decimal bonuses = (decimal)(ownership.PiercingDefinition?.ConversionDamageBonus ?? 0f)
                + (ownership.HasRefluxOrgan ? .2m : 0m) + (ownership.WallReflection?.BeamBonus ?? 0m);
            return new BeamAttackProfile(definition?.MaxTargets ?? int.MaxValue, baseRatio * (1m + bonuses), CaptureSplitProfile(), definition?.Tier ?? 0, GetScaleMultiplier());
        }
        public float CellProliferationDamageMultiplier => Mathf.Max(0.05f, settings.cellProliferationDamageMultiplier);

        public int GetForwardProjectileCount()
        {
            if (ownership.HasItem(TripleCoreId))
            {
                return ownership.HasItem(DoubleCoreId) ? 4 : 3;
            }

            if (ownership.HasItem(DoubleCoreId))
            {
                return 2;
            }

            return 1;
        }

        public float GetSpreadAngleForCount(int projectileCount)
        {
            if (projectileCount >= 3)
            {
                return Mathf.Max(0f, settings.tripleShotSpreadAngle);
            }

            if (projectileCount == 2)
            {
                return Mathf.Max(0f, settings.doubleShotSpreadAngle);
            }

            return 0f;
        }

        public float GetForwardProjectileDamageMultiplier(int projectileCount)
        {
            if (projectileCount >= 3)
            {
                return Mathf.Clamp(settings.tripleShotDamageMultiplier, 0.05f, 1f);
            }

            if (projectileCount == 2)
            {
                return Mathf.Clamp(settings.doubleShotDamageMultiplier, 0.05f, 1f);
            }

            return 1f;
        }

        public float GetBackShotDamageMultiplier()
        {
            return Mathf.Max(0.05f, settings.backShotDamageMultiplier);
        }

        public bool RollCellProliferation()
        {
            if (!ownership.HasItem(CellProliferationId)) return false;
            float chance = settings.cellProliferationChance;
            return chance >= 1f || (chance > 0f && UnityEngine.Random.value < chance);
        }

        public float GetRangeMultiplier()
        {
            return ownership.HasItem(HypertrophyCellId) ? Mathf.Max(0.1f, settings.hypertrophyRangeMultiplier) : 1f;
        }

        public float GetScaleMultiplier()
        {
            return ownership.HasItem(HypertrophyCellId) ? Mathf.Max(0.1f, settings.hypertrophyScaleMultiplier) : 1f;
        }

        public int GetPiercingHitCount()
        {
            return ownership.PiercingDefinition?.MaxTargets ?? 1;
        }

        public float GetPiercingHitDamageMultiplier(int previousHitCount)
        {
            return CapturePiercingProfile().DamageMultiplier(previousHitCount);
        }

        public PiercingProjectileProfile CapturePiercingProfile()
        {
            var definition = ownership.PiercingDefinition;
            return definition == null ? PiercingProjectileProfile.None
                : new PiercingProjectileProfile(definition.MaxTargets, definition.SubsequentDamageRatio,
                    definition.ConversionDamageBonus);
        }

        public int GetReflectionBounceCount()
        {
            return ownership.WallReflection?.Reflections ?? 0;
        }

        public float GetBoomerangReturnDistance()
        {
            return Mathf.Max(0.5f, settings.boomerangReturnDistance);
        }

        public float GetBoomerangReturnDistance(float minimumReturnDistance)
        {
            return Mathf.Max(minimumReturnDistance, GetBoomerangReturnDistance());
        }

        public float GetBoomerangRepeatHitDamageMultiplier()
        {
            return Mathf.Clamp(settings.boomerangRepeatHitDamageMultiplier, 0.05f, 1f);
        }

        public int GetBoomerangMaxHitsPerPass()
        {
            return Mathf.Max(1, settings.boomerangMaxHitsPerPass);
        }

        public float GetHomingTurnRate()
        {
            return Mathf.Max(0f, settings.homingTurnRate);
        }

        public float GetHomingSearchRadius()
        {
            return Mathf.Max(0.5f, settings.homingSearchRadius);
        }

        public float GetPulseAmplitude()
        {
            return Mathf.Max(1.2f, settings.pulseGrowEndScale);
        }

        public float GetPulseFrequency()
        {
            return Mathf.Clamp(settings.pulseShrinkEndScale, 0.08f, 0.9f);
        }

        public float GetSplitAngle()
        {
            return SplitItemCatalog.SideAngleDegrees;
        }

        public float GetSplitDamageMultiplier()
        {
            return ownership.SplitDefinition?.ChildDamageRatio ?? .35f;
        }

        public float GetSplitRangeMultiplier()
        {
            return SplitItemCatalog.ChildRangeRatio;
        }

        public SplitAttackProfile CaptureSplitProfile()
        {
            var definition = ownership.SplitDefinition;
            return definition == null ? SplitAttackProfile.None
                : new SplitAttackProfile(definition.Id, definition.ChildDamageRatio,
                    host.GetItemHealthEffectSource(definition.Id, "projectile"), GetScaleMultiplier());
        }

        public float GetExplosionRadius()
        {
            return Mathf.Max(0.2f, settings.explosionRadius);
        }

        public float GetExplosionDamageMultiplier()
        {
            return Mathf.Max(0.05f, settings.explosionDamageMultiplier);
        }

        public float GetRangedBasicDamageMultiplier()
        {
            return ownership.HasExplosiveBloodCell
                ? Mathf.Clamp(settings.explosiveBloodCellRangedDamageMultiplier, 0.05f, 1f)
                : 1f;
        }

        public float GetAttackCooldownMultiplier(bool meleeAttack = false)
        {
            float speedMultiplier = 1f;

            if (ownership.HasOverheatedOrgan)
                speedMultiplier *= 1f + Mathf.Max(0f, settings.overheatPerStackAttackSpeedBonus) * timed.overheatRuntime.StacksAt(Time.timeAsDouble);

            if (ownership.HasBloodPressureBurst && host.HasStatsOwner && host.MaxHealth > 0f)
            {
                // Whole HP units: compare before division so the inclusive thresholds work for odd maximum HP as well.
                double hpTimes100 = (double)host.CurrentHealth * 100;
                double max = host.MaxHealth;
                if (hpTimes100 <= max * settings.bloodPressureCriticalHealthPercent)
                    speedMultiplier *= 1f + settings.bloodPressureCriticalSpeedBonus;
                else if (hpTimes100 <= max * settings.bloodPressureLowHealthPercent)
                    speedMultiplier *= 1f + settings.bloodPressureLowSpeedBonus;
            }

            if (ownership.HasMuscleSpasm && meleeAttack)
            {
                speedMultiplier *= Mathf.Clamp(settings.muscleSpasmAttackSpeedMultiplier, 0.25f, 1f);
            }

            if (ownership.HasBloodflowAcceleration && queries.IsBossOrEliteWithinRadius(Mathf.Max(0.1f, settings.bloodflowAccelerationRadius)))
            {
                speedMultiplier *= 1f + Mathf.Max(0f, settings.bloodflowAccelerationAttackSpeedBonus);
            }

            if (timed.IsBerserkCellActive())
            {
                speedMultiplier *= 1f + Mathf.Max(0f, settings.berserkCellAttackSpeedBonus);
            }

            return 1f / Mathf.Max(0.05f, speedMultiplier);
        }

        public float GetOutgoingBasicDamageMultiplier()
        {
            float multiplier = 1f;

            if (ownership.HasOrganTentacle)
            {
                multiplier *= Mathf.Clamp(settings.organTentacleBaseAttackPenaltyMultiplier, 0.2f, 1f);
            }

            return Mathf.Max(0.05f, multiplier);
        }

        public float GetOutgoingBasicDamageFlatBonus()
        {
            CaptureBasicDamage(0f, Time.timeAsDouble, out float flatBonus);
            return flatBonus;
        }

        public BasicAttackDamage CaptureBasicDamage(float baseDamage, double attackTime, out float flatBonus)
        {
            flatBonus = OtherBasicDamageBonus(attackTime);
            if (!ownership.HasHyperplasiaHeart || !host.HasStatsOwner || host.MaxHealth <= 0f) return baseDamage + flatBonus;
            double maximum = host.MaxHealth;
            double missing = maximum - Mathf.Clamp(host.CurrentHealth, 0f, host.MaxHealth);
            double bonus = flatBonus + missing * Mathf.Max(0f, settings.hyperplasiaMissingHealthAttackBonusMax) / maximum;
            flatBonus = (float)bonus;
            return BasicAttackDamage.FromHealthRatio(baseDamage + bonus);
        }

        private float OtherBasicDamageBonus(double attackTime)
        {
            float bonus = 0f;
            if (ownership.HasMutantEye)
            {
                bonus += Mathf.Max(0f, settings.mutantEyeFlatDamageBonus);
            }

            if (ownership.HasRampageBloodFlow)
            {
                bonus += timed.rampage.Stacks * settings.rampageAttackBonusPerStack;
            }

            if (ownership.HasDecayOrgan)
            {
                bonus += timed.decayRuntime.StacksAt(attackTime) * settings.decayOrganAttackBonusPerStack;
            }

            if (ownership.HasRuptureMuscle)
                bonus += timed.rupture.StacksAt(attackTime) * Mathf.Max(0f, settings.ruptureMuscleAttackBonusPerStack);

            if (timed.severance.ActiveAt(attackTime))
            {
                bonus += Mathf.Max(0f, settings.severanceReflexFlatAttackBonus);
            }

            if (ownership.HasFocusedNerve)
            {
                int count = queries.CountEnemiesWithinRadius(host.Transform.position, settings.focusedNerveRadius, limit: 4);
                if (count <= 1)
                    bonus += Mathf.Max(0f, settings.focusedNerveHighAttackBonus);
                else if (count <= 3)
                    bonus += Mathf.Max(0f, settings.focusedNerveLowAttackBonus);
            }

            return bonus;
        }

        public float GetMeleeRangeMultiplier()
        {
            return ownership.HasMuscleSpasm ? Mathf.Max(1f, settings.muscleSpasmMeleeRangeMultiplier) : 1f;
        }

        public float GetAccuracyPenaltyAngle()
        {
            return ownership.HasMutantEye ? Mathf.Max(0f, settings.mutantEyeAccuracyPenaltyAngle) : 0f;
        }

        public float RollUnstableCellProjectileSpeedMultiplier(out float damageMultiplier)
        {
            damageMultiplier = 1f;
            if (!ownership.HasUnstableCell)
            {
                return 1f;
            }

            float minSpeed = Mathf.Max(0.05f, settings.unstableCellMinProjectileSpeedMultiplier);
            float maxSpeed = Mathf.Max(minSpeed, settings.unstableCellMaxProjectileSpeedMultiplier);
            float speedMultiplier = UnityEngine.Random.Range(minSpeed, maxSpeed);
            if (speedMultiplier <= Mathf.Max(0.01f, settings.unstableCellSlowThreshold))
            {
                damageMultiplier = Mathf.Max(1f, settings.unstableCellSlowDamageMultiplier);
            }

            return speedMultiplier;
        }

        public void NotifyBasicAttackPerformed(float attackDamage, LayerMask mask, float range, Vector3 forwardDirection, double attackTime)
        {
            bool hadRupture = timed.rupture.Owned;
            uint ruptureGeneration = timed.rupture.Generation;
            HealthEffectSource? voidSource = null;
            float chance = settings.voidCellChance;
            if (ownership.HasVoidCell && chance > 0f && (chance >= 1f || UnityEngine.Random.value < chance))
                voidSource = host.GetItemHealthEffectSource(VoidCellId, "projectile");

            if (ownership.HasOverheatedOrgan && timed.overheatRuntime.Add(Time.timeAsDouble, settings.overheatStackWindow, settings.overheatMaxStacks))
            {
                uint version = sessionVersion;
                TriggerOverheatExplosion(attackDamage);
                if (version != sessionVersion || host.IsDead) return;
            }

            if (voidSource.HasValue)
            {
                SpawnVoidCellProjectile(attackDamage, mask, range, voidSource.Value);
            }

            if (hadRupture)
            {
                timed.rupture.Record(attackTime, ruptureGeneration);
                timed.SyncRuptureMovement(Time.timeAsDouble);
            }
        }

        public ItemTargetHit PrepareTargetHit(EnemyController enemy, BasicAttackDamage damage, bool canSwitch)
        {
            BasicAttackDamage adjusted = ApplyHeartSniper(enemy, damage.Value < 0f ? (BasicAttackDamage)0f : damage);
            if (enemy == null) return new ItemTargetHit(adjusted);
            return ownership.HasBioResonance
                ? resonance.Prepare(enemy.LogicalLife, adjusted, canSwitch, Time.timeAsDouble,
                    settings.bioResonanceStackWindow, settings.bioResonanceMaxStacks, settings.bioResonanceStackDamageBonus)
                : new ItemTargetHit(adjusted);
        }

        internal BasicAttackDamage ApplyHeartSniper(EnemyController enemy, BasicAttackDamage damage)
        {
            if (ownership.HasHeartSniper && queries.IsEnemyAboveHealthRatio(enemy, Mathf.Clamp01(settings.heartSniperHealthThreshold)))
                return damage.Scale(1f + Mathf.Max(0f, settings.heartSniperDamageBonusRatio));
            return damage;
        }

        public void TryApplyPostDamageExecutionInstinct(EnemyController enemy, float appliedDamage, DamageResult hit, uint expectedGeneration)
        {
            if (!ownership.HasExecutionInstinct || !hit.IsUnblockedHit || appliedDamage <= 0f ||
                !queries.IsEnemyTargetable(enemy) || enemy.SpawnGeneration != expectedGeneration)
            {
                return;
            }

            if (!queries.IsEnemyBelowHealthRatio(enemy, Mathf.Clamp01(settings.executionInstinctHealthThreshold)))
            {
                return;
            }

            float chance = Mathf.Clamp01(settings.executionInstinctChance);
            if (chance <= 0f || (chance < 1f && UnityEngine.Random.value >= chance))
            {
                return;
            }

            if (queries.IsBossOrElite(enemy))
            {
                float bonusMultiplier = Mathf.Max(1f, settings.executionInstinctBossDamageMultiplier) - 1f;
                float bonusDamage = Mathf.Max(0f, appliedDamage) * bonusMultiplier;
                if (bonusDamage > 0f)
                {
                    enemy.TakeDamage(bonusDamage, host.GetItemHealthEffectSource(ExecutionInstinctId, "bonus"));
                }
                return;
            }

            float remainingHealth = queries.GetEnemyCurrentHealth(enemy);
            if (remainingHealth > 0f)
            {
                enemy.TakeDamage(remainingHealth, host.GetItemHealthEffectSource(ExecutionInstinctId, "execution"));
            }
        }

        public void ApplyCommonOnHitEffects(
            EnemyController enemy,
            float hitDamage,
            Vector3 hitPosition, uint? expectedGeneration = null, ItemHitOrigin origin = ItemHitOrigin.DirectAttack,
            DamageResult directHit = default, NerveWickHit wick = default)
        {
            if (enemy == null)
            {
                return;
            }

            // Spawn acid puddle immediately at hit position even when the enemy dies on impact.
            if (origin == ItemHitOrigin.DirectAttack || origin == ItemHitOrigin.SplitProjectile)
            {
                Acid.Spawn(hitPosition);
            }

            uint generation = expectedGeneration ?? enemy.SpawnGeneration;
            if (enemy.IsDead || enemy.SpawnGeneration != generation)
            {
                return;
            }

            if (origin == ItemHitOrigin.DirectAttack || origin == ItemHitOrigin.SplitProjectile)
            {
                bool startedPoison = Poison.Apply(enemy, generation, hitDamage, directHit);
                Slow.Apply(enemy, generation, directHit);
                Bleed.Apply(enemy, generation, hitDamage, directHit);
                wick.Resolve(directHit, startedPoison);
            }
        }

        public void SpawnSplitProjectiles(Vector3 origin, Vector3 forwardDirection, float damage, LayerMask mask, float range)
            => SpawnCapturedSplitProjectiles(origin, forwardDirection, damage, mask, range, CaptureSplitProfile());

        public void SpawnCapturedSplitProjectiles(Vector3 origin, Vector3 forwardDirection, float damage, LayerMask mask,
            float range, SplitAttackProfile profile)
        {
            if (!profile.Enabled) return;
            var pool = queries.ResolvePool();
            if (pool == null || !pool.TryRentPair(out var left, out var right)) return;
            using var first = left;
            using var second = right;
            Vector3 forward = forwardDirection.sqrMagnitude > 0.0001f
                ? forwardDirection.normalized
                : Vector3.forward;
            float angle = GetSplitAngle();
            float sideDamage = profile.ScaleDamage(damage);
            float sideRange = BeamAttackProfile.Scale(range, GetSplitRangeMultiplier());

            LaunchChild(first.Object, origin, Quaternion.Euler(0f, angle, 0f) * forward, sideDamage, mask, sideRange, Projectile.SpawnKind.SplitChild, profile.Source, profile.ChildSize);
            LaunchChild(second.Object, origin, Quaternion.Euler(0f, -angle, 0f) * forward, sideDamage, mask, sideRange, Projectile.SpawnKind.SplitChild, profile.Source, profile.ChildSize);
        }

        public void SpawnChildProjectile(Vector3 origin, Vector3 direction, float damage, LayerMask mask, float range, Projectile.SpawnKind spawnKind, HealthEffectSource source, float inheritedSize = 1f)
        {
            PlayerProjectilePool pool = queries.ResolvePool();
            if (pool == null)
            {
                return;
            }

            if (!pool.TryRent(out var slot)) return;
            using var rental = slot;
            LaunchChild(rental.Object, origin, direction, damage, mask, range, spawnKind, source, inheritedSize);
        }

        private void LaunchChild(GameObject projectileObject, Vector3 origin, Vector3 direction, float damage,
            LayerMask mask, float range, Projectile.SpawnKind spawnKind, HealthEffectSource source, float inheritedSize)
        {
            if (projectileObject == null || !projectileObject.TryGetComponent(out Projectile projectile)) return;
            projectileObject.transform.position = origin;
            projectileObject.SetActive(true);
            projectile.LaunchWithItemContext(direction, damage, mask, range, host.ProjectileEffects, spawnKind, source, inheritedSize);
            ProjectileDirectionalSprite directionalSprite = projectileObject.GetComponent<ProjectileDirectionalSprite>();
            if (directionalSprite == null)
            {
                directionalSprite = projectileObject.AddComponent<ProjectileDirectionalSprite>();
            }

            directionalSprite.SetDirection(direction);
        }

        public void TriggerOverheatExplosion(float attackDamage)
        {
            uint version = sessionVersion;
            Vector3 center = host.Transform.position;
            var explosionSource = host.GetItemHealthEffectSource(OverheatedOrganId, "explosion");
            var selfSource = host.GetItemHealthEffectSource(OverheatedOrganId, "self");
            float cost = Mathf.Max(0, settings.overheatExplosionSelfDamage);
            float radius = Mathf.Max(.1f, settings.overheatExplosionRadius);
            float damage = BeamAttackProfile.Scale(attackDamage, Mathf.Max(.05f, settings.overheatExplosionDamageMultiplier));
            using var enemies = EnemyHitLife.CaptureOwned(EnemyController.ActiveEnemyControllers);
            bool canSwitchTarget = true;
            host.SpawnOverheatExplosionVisual();
            for (int i = 0; i < enemies.Length; i++)
            {
                if (version != sessionVersion) return;
                var life = enemies.Buffer[i];
                var enemy = life.Enemy;
                if (!life.IsActiveCandidate || enemy.IsDead) continue;
                Vector3 hitPosition = enemy.transform.position;
                Vector3 delta = hitPosition - center;
                delta.y = 0f;
                if (delta.sqrMagnitude > radius * radius) continue;

                var hit = PrepareTargetHit(enemy, damage, canSwitchTarget);
                float adjusted = hit.Damage;
                var directHit = enemy.TakeItemHit(hit, explosionSource);
                if (directHit.IsUnblockedHit) canSwitchTarget = false;
                if (version != sessionVersion) return;
                TryApplyPostDamageExecutionInstinct(enemy, adjusted, directHit, life.Generation);
                if (version != sessionVersion) return;
                ApplyCommonOnHitEffects(enemy, adjusted, hitPosition, life.Generation, ItemHitOrigin.IndirectItem);
            }
            if (version == sessionVersion && !host.IsDead) host.PayHealthCost(cost, selfSource);
        }

        private void SpawnVoidCellProjectile(float attackDamage, LayerMask mask, float range, HealthEffectSource source)
        {
            var pool = queries.ResolvePool();
            if (pool == null || !pool.IsPrefabAssigned) return;
            float rangeBudget = Mathf.Max(.25f, range * .6f);
            float bodyRadius = PlayerAttackGeometry.ColliderRadius(pool.PooledPrefab.GetComponent<Collider>());
            if (!voidTargets.TryFind(host.Transform, mask, rangeBudget, settings.voidCellSpawnRadius, bodyRadius,
                    out var position, out var direction)) return;

            float damage = BeamAttackProfile.Scale(attackDamage, settings.voidCellDamageMultiplier);
            SpawnChildProjectile(position, direction, damage, mask, rangeBudget, Projectile.SpawnKind.VoidCellChild, source);
        }
    }
}
