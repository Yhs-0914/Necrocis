using System;
using System.Collections.Generic;
using UnityEngine;
using static Necrocis.PlayerItemIds;
namespace Necrocis
{
    internal sealed class ItemOwnershipTransitions : IItemOwnershipView
    {
        private readonly IItemCombatHost host;
        private IItemCombatSettings settings => host.Settings;
        internal ItemTimedModifiers timed;
        internal ItemAttackEffects attack;
        internal ItemOwnershipTransitions(IItemCombatHost host){this.host=host;}
        public bool IsPersistentRuntimeOwned(string id)
        {
            if(string.Equals(id,BloodContractId,StringComparison.OrdinalIgnoreCase))return hasBloodContractItem;
            if(string.Equals(id,SplitRegenerationId,StringComparison.OrdinalIgnoreCase))return hasSplitRegenerationItem;
            return false;
        }
        internal bool itemCacheInitialized;
        public bool hasAnyCachedItems { get; private set; }
        public bool hasPersistentStatItems { get; private set; }
        public bool hasDefensiveUpdateItems { get; private set; }
        public bool hasPlateletMembraneItem => timed.shieldRuntime.Stage != null;
        public bool hasRecoveryFactorItem => timed.recoveryRuntime.Stage != null;
        public bool hasBioBarrierItem { get; private set; }
        public bool hasSplitRegenerationItem { get; private set; }
        public bool hasBloodContractItem { get; private set; }
        public bool hasSeveranceReflexItem { get; private set; }
        public bool hasMovementTrackingItems { get; private set; }
        public bool hasRampageBloodFlowItem { get; private set; }
        public bool hasDecayOrganItem { get; private set; }
        public bool hasRuptureMuscleItem { get; private set; }
        public bool hasImperfectRegenItem { get; private set; }
        public bool hasOrganTentacleItem { get; private set; }
        public bool hasBioCompanionUpdateItems { get; private set; }
        public bool hasSporeColonyItem { get; private set; }
        public bool hasBloodDroneItem { get; private set; }
        public bool hasGuardianOrganItem { get; private set; }
        public bool hasTentacleColonyItem { get; private set; }
        public bool hasKillChainBuffItems { get; private set; }
        public bool hasMacrophageItem { get; private set; }
        public bool hasGluttonousOrganItem { get; private set; }
        public bool hasBossFightUpdateItems { get; private set; }
        public bool hasFocusedNerveItem { get; private set; }
        public bool hasBerserkCellItem { get; private set; }
        public bool hasMutationChaosItems { get; private set; }
        public bool hasGrotesqueGrowthItem { get; private set; }
        public bool hasMutationRampageItem { get; private set; }
        public bool hasFrenzyHormoneItem { get; private set; }
        public bool hasOverheatedOrganItem { get; private set; }
        public bool hasUnstableCoreItem { get; private set; }
        internal readonly HashSet<string> acquiredItemIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public bool HasHomingCell => HasItem(HomingCellId);
        public bool HasRefluxOrgan => HasItem(RefluxOrganId);
        public bool HasPiercingMucus => PiercingDefinition != null;
        public PiercingItemCatalog.Definition PiercingDefinition
        {
            get
            {
                for (int i = PiercingItemCatalog.Items.Count - 1; i >= 0; i--)
                {
                    var definition = PiercingItemCatalog.Items[i];
                    if (HasItem(definition.Id)) return definition;
                }
                return null;
            }
        }
        public bool HasLaryngealNerve => HasItem(LaryngealNerveId);
        public bool HasBeamOrgan => BeamDefinition != null;
        public BeamItemCatalog.Definition BeamDefinition
        {
            get
            {
                BeamItemCatalog.Definition highest = null;
                foreach (var definition in BeamItemCatalog.Items)
                    if (HasItem(definition.Id) && BeamItemCatalog.IsHigher(definition, highest)) highest = definition;
                return highest;
            }
        }
        public bool HasSplitTissue => SplitDefinition != null;
        public SplitItemCatalog.Definition SplitDefinition
        {
            get
            {
                SplitItemCatalog.Definition highest = null;
                foreach (var definition in SplitItemCatalog.Items)
                    if (HasItem(definition.Id) && SplitItemCatalog.IsHigher(definition, highest)) highest = definition;
                return highest;
            }
        }
        public bool HasExplosiveBloodCell => HasItem(ExplosiveBloodCellId);
        public bool HasAcidicRupture => AcidDefinition != null;
        public AcidItemCatalog.Definition AcidDefinition
        {
            get
            {
                AcidItemCatalog.Definition highest = null;
                foreach (var definition in AcidItemCatalog.Items)
                    if (HasItem(definition.Id) && (highest == null || definition.Tier > highest.Tier)) highest = definition;
                return highest;
            }
        }
        public bool HasPulseBullet => HasItem(PulseBulletId);
        public bool HasVascularReflection => WallReflection != null;
        public WallReflectionCatalog.Definition WallReflection { get; private set; }
        public bool HasToxicMucosa => PoisonDefinition != null;
        public PoisonItemCatalog.Definition PoisonDefinition { get; private set; }
        public bool HasFreezingNerve => SlowDefinition != null;
        public SlowItemCatalog.Definition SlowDefinition { get; private set; }
        public bool HasHemorrhageOrgan => BleedDefinition != null;
        public BleedItemCatalog.Definition BleedDefinition { get; private set; }
        public bool HasOverheatedOrgan => HasItem(OverheatedOrganId);
        public bool HasMutantEye => HasItem(MutantEyeId);
        public bool HasOrganTentacle => HasItem(OrganTentacleId);
        public bool HasRampageBloodFlow => HasItem(RampageBloodFlowId);
        public bool HasMuscleSpasm => HasItem(MuscleSpasmId);
        public bool HasUnstableCore => HasItem(UnstableCoreId);
        public bool HasBioResonance => HasItem(BioResonanceId);
        public bool HasBloodPressureBurst => HasItem(BloodPressureBurstId);
        public bool HasVoidCell => HasItem(VoidCellId);
        public bool HasForbiddenGrowth => HasItem(ForbiddenGrowthId);
        public bool HasOverclockNerve => HasItem(OverclockNerveId);
        public bool HasBloodContract => HasItem(BloodContractId);
        public bool HasHyperplasiaHeart => HasItem(HyperplasiaHeartId);
        public bool HasDecayOrgan => HasItem(DecayOrganId);
        public bool HasRuptureMuscle => HasItem(RuptureMuscleId);
        public bool HasImperfectRegeneration => HasItem(ImperfectRegenerationId);
        public bool HasSeveranceReflex => HasItem(SeveranceReflexId);
        public bool HasBioGamble => HasItem(BioGambleId);
        public bool HasExoskeleton => HasItem(ExoskeletonId);
        public bool HasPlateletMembrane => hasPlateletMembraneItem;
        public bool HasRecoveryFactor => hasRecoveryFactorItem;
        public bool HasReflectiveSkin => HasItem(ReflectiveSkinId);
        public bool HasBioBarrier => HasItem(BioBarrierId);
        public bool HasSplitRegeneration => HasItem(SplitRegenerationId);
        public bool HasInfectedHost => HasItem(InfectedHostId);
        public bool HasSporeColony => HasItem(SporeColonyId);
        public bool HasBloodDrone => HasItem(BloodDroneId);
        public bool HasGuardianOrgan => HasItem(GuardianOrganId);
        public bool HasTentacleColony => HasItem(TentacleColonyId);
        public bool HasElectricNeuralNetwork => HasItem(ElectricNeuralNetworkId);
        public bool HasInfectionTransference => HasItem(InfectionTransferenceId);
        public bool HasMacrophage => HasItem(MacrophageId);
        public bool HasGluttonousOrgan => HasItem(GluttonousOrganId);
        public bool HasHeartSniper => HasItem(HeartSniperId);
        public bool HasBloodflowAcceleration => HasItem(BloodflowAccelerationId);
        public bool HasFocusedNerve => HasItem(FocusedNerveId);
        public bool HasExecutionInstinct => HasItem(ExecutionInstinctId);
        public bool HasBerserkCell => HasItem(BerserkCellId);
        public bool HasUnstableCell => HasItem(UnstableCellId);
        public bool HasGrotesqueGrowth => HasItem(GrotesqueGrowthId);
        public bool HasMutationRampage => HasItem(MutationRampageId);
        public bool HasParasiticBomb => HasItem(ParasiticBombId);
        public bool HasFrenzyHormone => HasItem(FrenzyHormoneId);
        public bool HasItem(string itemId)
        {
            if(string.IsNullOrWhiteSpace(itemId))return false;
            if(itemCacheInitialized)return acquiredItemIds.Contains(itemId);
            return host.InventoryContains(itemId);
        }

        public void HandleItemAcquired(PlayerItemManager _, PlayerItemManager.AcquiredPlayerItem acquiredItem)
        {
            if (acquiredItem == null || string.IsNullOrWhiteSpace(acquiredItem.ItemId))
            {
                return;
            }

            RebuildItemCache();
        }

        public void HandleItemRemoved(PlayerItemManager _, PlayerItemManager.AcquiredPlayerItem removedItem)
        {
            if (removedItem == null || string.IsNullOrWhiteSpace(removedItem.ItemId))
            {
                return;
            }

            if (string.Equals(removedItem.ItemId, ElectricNeuralNetworkId, StringComparison.OrdinalIgnoreCase))
            {
                unchecked { host.KillState.electricChainLifetimeVersion++; }
            }
            RebuildItemCache();
        }
        public void RebuildItemCache()
        {
            acquiredItemIds.Clear();itemCacheInitialized=true;
            host.CopyItemIdsTo(acquiredItemIds);
            SlowDefinition = (SlowItemCatalog.Definition)ItemTierCatalog.FindHighest(SlowItemCatalog.FamilyId, acquiredItemIds);
            BleedDefinition = (BleedItemCatalog.Definition)ItemTierCatalog.FindHighest(BleedItemCatalog.FamilyId, acquiredItemIds);
            PoisonDefinition = (PoisonItemCatalog.Definition)ItemTierCatalog.FindHighest(PoisonItemCatalog.FamilyId, acquiredItemIds);
            WallReflection = (WallReflectionCatalog.Definition)ItemTierCatalog.FindHighest(WallReflectionCatalog.FamilyId, acquiredItemIds);
            var recovery = (RecoveryItemCatalog.Definition)ItemTierCatalog.FindHighest(RecoveryItemCatalog.FamilyId, acquiredItemIds);
            var restoring = recovery == null ? null : host.TakeRestoringItemState(recovery.Id);
            if (recovery != null && timed.recoveryRuntime.Stage != null && timed.recoveryRuntime.Stage != recovery && restoring == null)
                host.SyncCombatRecovery();
            timed.recoveryRuntime.SetStage(recovery, Time.timeAsDouble, restoring);
            var shield = (ShieldItemCatalog.Definition)ItemTierCatalog.FindHighest(ShieldItemCatalog.FamilyId, acquiredItemIds);
            bool shieldChanged = timed.shieldRuntime.SetStage(shield, Time.timeAsDouble, shield == null ? null : host.TakeRestoringItemState(shield.Id));
            RefreshItemRuntimeFlags();
            if (shieldChanged) host.UpdatePlateletMembraneOutline();
        }

        public void EnsureActiveForInventoryChange()
        {
            if (!host.Enabled)
            {
                host.Enabled = true;
                return;
            }

            RebuildItemCache();
        }

        public bool HasCachedItem(string itemId)
        {
            return acquiredItemIds.Contains(itemId);
        }

        public void RefreshItemRuntimeFlags()
        {
            hasAnyCachedItems = acquiredItemIds.Count > 0;
            hasPersistentStatItems =
                HasCachedItem(ForbiddenGrowthId)
                || HasCachedItem(OverclockNerveId)
                || HasCachedItem(ImperfectRegenerationId)
                || HasCachedItem(ExoskeletonId);

            hasBioBarrierItem = HasCachedItem(BioBarrierId);
            bool hasCiliatedSole = HasCachedItem(CiliatedSoleId);
            if (!hasCiliatedSole) timed.ciliatedSole.Clear();
            else if (host.TakeRestoringItemState(CiliatedSoleId) is SavedItemStateData savedSole)
                timed.ciliatedSole.Restore(savedSole, Time.timeAsDouble);
            host.TrackCiliatedSoleMovement(hasCiliatedSole);
            host.TrackFrictionMucus(HasCachedItem(FrictionMucusId));
            bool hasAfterimageFiber = HasCachedItem(AfterimageFiberId);
            if (!hasAfterimageFiber) timed.afterimageFiber.Clear();
            else if (host.TakeRestoringItemState(AfterimageFiberId) is SavedItemStateData savedFiber)
                timed.afterimageFiber.Restore(savedFiber, Time.timeAsDouble);
            host.TrackAfterimageFiber(hasAfterimageFiber);
            bool hasElasticJoint = HasCachedItem(ElasticJointId);
            if (!hasElasticJoint) timed.elasticJoint.Clear();
            else if (host.TakeRestoringItemState(ElasticJointId) is SavedItemStateData savedJoint)
                timed.elasticJoint.Restore(savedJoint, Time.timeAsDouble);
            host.TrackElasticJointWalking(hasElasticJoint);
            timed.SyncElasticJointMovement(Time.timeAsDouble);
            bool hasEscapeVein = HasCachedItem(EscapeVeinId);
            if (!hasEscapeVein) timed.escapeVein.Clear();
            else if (host.TakeRestoringItemState(EscapeVeinId) is SavedItemStateData savedVein)
                timed.escapeVein.Restore(savedVein, Time.timeAsDouble);
            host.TrackEscapeVeinWalking(hasEscapeVein);
            timed.SyncEscapeVeinMovement(Time.timeAsDouble);
            if (HasCachedItem(InfectiousMucusId) && host.TakeRestoringItemState(InfectiousMucusId) is SavedItemStateData savedMucus)
                host.KillState.infectiousMucus.Restore(savedMucus, Time.timeAsDouble);
            if (HasCachedItem(SerumLeechId) && host.TakeRestoringItemState(SerumLeechId) is SavedItemStateData savedLeech)
                host.KillState.serumLeech.Restore(savedLeech, Time.timeAsDouble);
            if (HasCachedItem(ColdBloomId) && host.TakeRestoringItemState(ColdBloomId) is SavedItemStateData savedBloom)
                host.KillState.coldBloom.Restore(savedBloom, Time.timeAsDouble);
            bool hasPressurePouch = HasCachedItem(PressurePouchId);
            if (!hasPressurePouch) timed.pressurePouch.Clear();
            else if (host.TakeRestoringItemState(PressurePouchId) is SavedItemStateData savedPouch)
                timed.pressurePouch.Restore(savedPouch, Time.timeAsDouble);
            host.TrackPressurePouch(hasPressurePouch);
            bool hasLandingPad = HasCachedItem(LandingPadId);
            if (!hasLandingPad) timed.landingPad.Clear();
            else if (host.TakeRestoringItemState(LandingPadId) is SavedItemStateData savedLanding)
                timed.landingPad.Restore(savedLanding, Time.timeAsDouble);
            host.TrackLandingPad(hasLandingPad);
            host.TrackCornerNerveWalking(HasCachedItem(CornerNerveId));
            host.TrackBloodtrailWalking(HasCachedItem(BloodtrailReceptorId));
            bool hasTwinStep = HasCachedItem(TwinStepId);
            if (!hasTwinStep) timed.twinStep.Clear();
            else if (host.TakeRestoringItemState(TwinStepId) is SavedItemStateData savedTwinStep)
                timed.twinStep.Restore(savedTwinStep, Time.timeAsDouble);
            host.TrackTwinStep(hasTwinStep);
            timed.SyncCiliatedSoleMovement(Time.timeAsDouble);
            hasSplitRegenerationItem = HasCachedItem(SplitRegenerationId);

            hasBloodContractItem = HasCachedItem(BloodContractId);
            hasSeveranceReflexItem = HasCachedItem(SeveranceReflexId);
            if (hasSeveranceReflexItem && host.TakeRestoringItemState(SeveranceReflexId) is SavedItemStateData savedReflex)
                timed.severance.Restore(Time.timeAsDouble, savedReflex.severanceReflexSecondsRemaining, host.Settings.severanceReflexDuration);
            hasRampageBloodFlowItem = HasCachedItem(RampageBloodFlowId);
            var savedRampage = hasRampageBloodFlowItem ? host.TakeRestoringItemState(RampageBloodFlowId) : null;
            if (savedRampage != null)
                timed.rampage.Restore(savedRampage, host.Settings.rampageMoveSecondsPerBonus, host.Settings.rampageIdleSecondsPerDecay, host.Settings.rampageMaxAttackBonus);
            if (!hasRampageBloodFlowItem) timed.rampage.Clear();
            host.TrackRampageWalking(hasRampageBloodFlowItem);
            hasDecayOrganItem = HasCachedItem(DecayOrganId);
            timed.SyncDecayOwnership(hasDecayOrganItem ? host.TakeRestoringItemState(DecayOrganId) : null);
            hasRuptureMuscleItem = HasCachedItem(RuptureMuscleId);
            timed.SyncRuptureOwnership(hasRuptureMuscleItem ? host.TakeRestoringItemState(RuptureMuscleId) : null);
            hasImperfectRegenItem = HasCachedItem(ImperfectRegenerationId);
            if (!hasImperfectRegenItem) timed.imperfectRegen.Clear();
            else if (host.TakeRestoringItemState(ImperfectRegenerationId) is SavedItemStateData savedRegen)
                timed.RestoreImperfectRegen(savedRegen);
            hasOrganTentacleItem = HasCachedItem(OrganTentacleId);
            timed.tentacleClock.SetOwned(hasOrganTentacleItem, Time.timeAsDouble, host.Settings.organTentacleAutoAttackInterval,
                hasOrganTentacleItem ? host.TakeRestoringItemState(OrganTentacleId) : null);

            hasSporeColonyItem = HasCachedItem(SporeColonyId);
            hasBloodDroneItem = HasCachedItem(BloodDroneId);
            hasGuardianOrganItem = HasCachedItem(GuardianOrganId);
            hasTentacleColonyItem = HasCachedItem(TentacleColonyId);

            hasMacrophageItem = HasCachedItem(MacrophageId);
            hasGluttonousOrganItem = HasCachedItem(GluttonousOrganId);

            hasFocusedNerveItem = HasCachedItem(FocusedNerveId);
            hasBerserkCellItem = HasCachedItem(BerserkCellId);

            hasGrotesqueGrowthItem = HasCachedItem(GrotesqueGrowthId);
            hasMutationRampageItem = HasCachedItem(MutationRampageId);
            hasFrenzyHormoneItem = HasCachedItem(FrenzyHormoneId);

            hasOverheatedOrganItem = HasCachedItem(OverheatedOrganId);
            var savedHeat = hasOverheatedOrganItem ? host.TakeRestoringItemState(OverheatedOrganId) : null;
            if (savedHeat != null)
                timed.overheatRuntime.Restore(savedHeat, Time.timeAsDouble, host.Settings.overheatStackWindow, host.Settings.overheatMaxStacks);
            hasUnstableCoreItem = HasCachedItem(UnstableCoreId);
            if (hasUnstableCoreItem)
                timed.unstableCore.Acquire(Time.timeAsDouble, host.Settings.unstableCoreMinAttackRatio,
                    host.Settings.unstableCoreMaxAttackRatio, host.Settings.unstableCoreRerollInterval, host.TakeRestoringItemState(UnstableCoreId));

            RefreshDerivedUpdateFlags();
            timed.SyncPersistentStatModifiers();
            ResetInactiveItemRuntimeState();
            RefreshDerivedUpdateFlags();
            SleepIfInventoryEmpty();
        }

        public void RefreshDerivedUpdateFlags()
        {
            hasDefensiveUpdateItems =
                hasPlateletMembraneItem
                || hasRecoveryFactorItem
                || hasBioBarrierItem
                || hasSplitRegenerationItem;
            hasMovementTrackingItems = hasBioBarrierItem;
            hasBioCompanionUpdateItems =
                hasSporeColonyItem
                || hasBloodDroneItem
                || hasGuardianOrganItem
                || hasTentacleColonyItem
                || (host.ExistingCompanionCount > 0);
            hasKillChainBuffItems =
                hasMacrophageItem
                || hasGluttonousOrganItem
                || host.KillState.macrophageStacks > 0
                || host.KillState.gluttonousOrganStacks > 0;
            hasBossFightUpdateItems = hasFocusedNerveItem || hasBerserkCellItem || timed.berserkCellModifierApplied;
            hasMutationChaosItems =
                hasGrotesqueGrowthItem
                || hasMutationRampageItem
                || hasFrenzyHormoneItem
                || timed.grotesqueGrowthModifierApplied
                || timed.mutationRampageModifierApplied
                || timed.frenzyHormoneModifierApplied;
        }

        public void ResetInactiveItemRuntimeState()
        {
            attack.Acid.SyncOwnership();
            float now = Time.time;
            foreach(var runtime in timed.PersistentRuntimes.Values)
                if(IsPersistentRuntimeOwned(runtime.ItemId))runtime.OnAcquire(now,timed.PersistentSettings);

            if (!hasPlateletMembraneItem)
            {
                host.ClearPlateletMembraneOutline();
            }

            if (!hasBioBarrierItem)
            {
                timed.bioBarrierIdleTime = 0f;
            }

            if (!hasSplitRegenerationItem)
            {
                timed.splitRuntime.OnRemove(Time.time,timed.PersistentSettings);
            }

            if (!hasBloodContractItem)
            {
                timed.bloodRuntime.OnRemove(now,timed.PersistentSettings);
                if (host.HasManagedStatsOwner)
                    host.Recipient.RemoveModifiersFromSource(host.ModifierSource);
            }


            if (!hasMovementTrackingItems)
            {
                timed.previousPosition = timed.GetMovementAnchorPosition();
                timed.isMovingByPosition = false;
                timed.movementIntensity = 0f;
            }


            if (!hasSporeColonyItem)
            {
                host.Companions.nextSporeSpawnTime = now + Mathf.Max(0.1f, settings.sporeSpawnInterval);
            }

            if (!hasBloodDroneItem)
            {
                host.Companions.ReleaseBloodDrone();
            }

            if (!hasGuardianOrganItem)
            {
                host.Companions.ReleaseGuardianOrgan();
            }

            if (!hasTentacleColonyItem)
            {
                host.Companions.tentacleNextBindTime = now + Mathf.Max(0.1f, settings.tentacleBindInterval);
            }

            if (!hasMacrophageItem && host.KillState.macrophageStacks > 0)
            {
                host.KillState.macrophageStacks = 0;
                host.KillState.macrophageExpireTime = float.NegativeInfinity;
                host.ClearKillChainStatBuff(host.KillState.macrophageModifierSource, ref host.KillState.macrophageAppliedAttackBonus);
            }

            if (!hasGluttonousOrganItem && host.KillState.gluttonousOrganStacks > 0)
            {
                host.KillState.gluttonousOrganStacks = 0;
                host.KillState.gluttonousOrganExpireTime = float.NegativeInfinity;
                host.ClearKillChainStatBuff(host.KillState.gluttonousOrganModifierSource, ref host.KillState.gluttonousOrganAppliedMoveBonus);
            }

            if (!hasFocusedNerveItem)
            {
                timed.focusedNerveEnemyCount = int.MaxValue;
                timed.focusedNerveNextScanTime = 0f;
            }

            if (!hasBerserkCellItem)
            {
                timed.ClearBerserkCellBuff();
                timed.berserkCellLastTriggeredBossId = 0;
            }

            if (!hasGrotesqueGrowthItem)
            {
                timed.ClearGrotesqueGrowthState();
                timed.grotesqueGrowthNextRollTime = 0f;
            }

            if (!hasMutationRampageItem)
            {
                timed.ClearMutationRampageState();
                timed.mutationRampageNextRollTime = 0f;
            }

            if (!hasFrenzyHormoneItem)
            {
                timed.ClearFrenzyHormoneState();
                timed.frenzyHormoneCooldownUntil = float.NegativeInfinity;
            }

            if (!hasOverheatedOrganItem) timed.overheatRuntime.Clear();

            if (!hasUnstableCoreItem && host.UnstableCoreOverlay != null)
                host.UnstableCoreOverlay.enabled = false;
        }

        public void SleepIfInventoryEmpty()
        {
            if (hasAnyCachedItems || !host.Enabled)
            {
                return;
            }

            host.SleepEmptyInventory();
        }

        public void ClearPersistentStatModifiers()
        {
            if (!host.HasStatsOwner || host.Recipient == null)
            {
                return;
            }

            host.Recipient.RemoveModifiersFromSource(timed.forbiddenGrowthModifierSource);
            host.Recipient.RemoveModifiersFromSource(timed.overclockNerveModifierSource);
            host.Recipient.RemoveModifiersFromSource(timed.imperfectRegenModifierSource);
            host.Recipient.RemoveModifiersFromSource(timed.ruptureMovePenaltyModifierSource);
            host.Recipient.RemoveModifiersFromSource(timed.exoskeletonModifierSource);
            timed.RemoveCiliatedSoleModifier();
            host.Recipient.RemoveModifiersFromSource(host.KillState.macrophageModifierSource);
            host.Recipient.RemoveModifiersFromSource(host.KillState.gluttonousOrganModifierSource);
            host.Recipient.RemoveModifiersFromSource(timed.berserkCellModifierSource);
            host.Recipient.RemoveModifiersFromSource(timed.grotesqueGrowthModifierSource);
            host.Recipient.RemoveModifiersFromSource(timed.mutationRampageModifierSource);
            host.Recipient.RemoveModifiersFromSource(timed.frenzyHormoneModifierSource);
            timed.forbiddenGrowthModifierApplied = false;
            timed.overclockNerveModifierApplied = false;
            timed.imperfectRegenModifierApplied = false;
            timed.exoskeletonModifierApplied = false;
            timed.ClearGrotesqueGrowthState();
            timed.ClearMutationRampageState();
            timed.ClearFrenzyHormoneState();
            timed.ruptureAppliedMovePenalty = 0f;
            host.KillState.macrophageStacks = 0;
            host.KillState.macrophageAppliedAttackBonus = 0f;
            host.KillState.macrophageExpireTime = float.NegativeInfinity;
            host.KillState.gluttonousOrganStacks = 0;
            host.KillState.gluttonousOrganAppliedMoveBonus = 0f;
            host.KillState.gluttonousOrganExpireTime = float.NegativeInfinity;
            timed.berserkCellModifierApplied = false;
            timed.berserkCellExpireTime = float.NegativeInfinity;
            timed.berserkCellActiveBossId = 0;
        }
    }
}
