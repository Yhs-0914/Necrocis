using System;
using System.Collections.Generic;
using UnityEngine;
using static Necrocis.PlayerItemIds;
namespace Necrocis
{
    internal sealed class ItemTimedModifiers
    {
        private readonly IItemCombatHost host;
        private IItemCombatSettings settings => host.Settings;
        private readonly IItemOwnershipView ownership;
        internal ItemTimedModifiers(IItemCombatHost host, IItemOwnershipView ownership)
        {
            this.host = host;
            this.ownership = ownership;
        }

        internal readonly OrganTentacleClock tentacleClock = new OrganTentacleClock();
        internal readonly UnstableCoreRuntime unstableCore = new UnstableCoreRuntime();
        internal readonly OverheatItemRuntime overheatRuntime = new OverheatItemRuntime();
        internal readonly RecoveryItemRuntime recoveryRuntime = new RecoveryItemRuntime();
        internal readonly PlateletMembraneRuntime shieldRuntime=new PlateletMembraneRuntime();
        internal readonly DecayOrganRuntime decayRuntime=new DecayOrganRuntime();
        internal readonly BloodContractRuntime bloodRuntime=new BloodContractRuntime();
        internal readonly SplitRegenerationRuntime splitRuntime=new SplitRegenerationRuntime();
        internal Dictionary<string,IItemEffectRuntime> persistentRuntimes;
        public ItemEffectRuntimeSettings PersistentSettings => new ItemEffectRuntimeSettings(
            settings.bloodContractKillsPerHeal,settings.bloodContractMaxHealthGainCount, settings.bloodContractHitsPerPenalty, settings.bloodContractHealthGainAmount);
        public Dictionary<string,IItemEffectRuntime> PersistentRuntimes
        {
            get
            {
                if(persistentRuntimes==null)
                {
                    persistentRuntimes=new Dictionary<string,IItemEffectRuntime>(StringComparer.OrdinalIgnoreCase);
                    foreach(var runtime in new IItemEffectRuntime[]{bloodRuntime,splitRuntime})
                        persistentRuntimes.Add(runtime.ItemId,runtime);
                }
                return persistentRuntimes;
            }
        }
        internal Vector3 previousPosition;
        internal float movementIntensity;
        internal readonly RampageBloodflowRuntime rampage = new RampageBloodflowRuntime();
        internal bool isMovingByPosition;
        internal bool forbiddenGrowthModifierApplied;
        internal bool overclockNerveModifierApplied;
        internal bool imperfectRegenModifierApplied;
        internal readonly RuptureMuscleRuntime rupture = new RuptureMuscleRuntime();
        internal readonly SeveranceReflexRuntime severance = new SeveranceReflexRuntime();
        internal readonly ImperfectRegenerationRuntime imperfectRegen = new ImperfectRegenerationRuntime();
        internal readonly CiliatedSoleRuntime ciliatedSole = new CiliatedSoleRuntime();
        internal readonly AfterimageFiberRuntime afterimageFiber = new AfterimageFiberRuntime();
        internal readonly ElasticJointRuntime elasticJoint = new ElasticJointRuntime();
        internal readonly SteadyStepRuntime steadyStep = new SteadyStepRuntime();
        internal readonly PressurePouchRuntime pressurePouch = new PressurePouchRuntime();
        internal readonly LandingPadRuntime landingPad = new LandingPadRuntime();
        internal readonly TwinStepRuntime twinStep = new TwinStepRuntime();
        private bool elasticJointModifierApplied;
        private bool steadyStepModifierApplied;
        private bool cornerNerveModifierApplied;
        private readonly object cornerNerveModifierSource = new object();
        internal bool HasCornerNerveSpeed => cornerNerveModifierApplied;
        private bool bloodtrailModifierApplied;
        private readonly object bloodtrailModifierSource = new object();
        internal bool HasBloodtrailSpeed => bloodtrailModifierApplied;
        private bool ciliatedSoleModifierApplied;
        internal float ruptureAppliedMovePenalty;
        internal bool exoskeletonModifierApplied;
        internal float bioBarrierIdleTime;
        internal readonly object forbiddenGrowthModifierSource = new object();
        internal readonly object overclockNerveModifierSource = new object();
        internal readonly object imperfectRegenModifierSource = new object();
        internal readonly object ruptureMovePenaltyModifierSource = new object();
        internal readonly object exoskeletonModifierSource = new object();
        internal double berserkCellExpireTime = double.NegativeInfinity;
        private readonly HashSet<string> previewBerserkEncounters = new HashSet<string>();
        internal bool berserkCellModifierApplied;
        private double grotesqueGrowthNextRollTime;
        private GrotesqueGrowthForm grotesqueGrowthForm;
        private Vector3 grotesqueGrowthBaseScale;
        private double mutationRampageNextRollTime;
        private double mutationRampageExpireTime;
        private MutationRampageStat mutationRampageStat;
        private bool mutationRampageIsDebuff;
        private bool mutationRampageModifierApplied;
        private const double FrenzyDeadlineTolerance = 1e-9;
        private double frenzyHormoneCooldownUntil;
        private double frenzyHormoneExpireTime;
        private CharacterStatType? frenzyHormoneStat;
        internal readonly object berserkCellModifierSource = new object();
        internal readonly object grotesqueGrowthModifierSource = new object();
        private readonly object mutationRampageModifierSource = new object();
        private readonly object frenzyHormoneModifierSource = new object();

        public void UpdateDefensiveStates()
        {
            shieldRuntime.RechargeIfDue(Time.timeAsDouble);
            bool isMovingNow = (host.HasPlayerController && host.PlayerIsMoving) || isMovingByPosition || movementIntensity > 0.02f;
            if (!ownership.hasBioBarrierItem || isMovingNow)
            {
                bioBarrierIdleTime = 0f;
            }
            else
            {
                bioBarrierIdleTime += Time.deltaTime;
            }

            if (!ownership.hasSplitRegenerationItem)
            {
                splitRuntime.OnRemove(Time.time,PersistentSettings);
            }

        }

        public float GetIncomingDamageMultiplier()
        {
            if (ownership.HasExoskeleton || !ownership.HasBioBarrier) return 1f;
            int steps = Mathf.FloorToInt(bioBarrierIdleTime / Mathf.Max(0.1f, settings.bioBarrierIdleSecondsPerStep));
            float reduction = Mathf.Clamp(steps * Mathf.Max(0f, settings.bioBarrierReductionPerStep), 0f, Mathf.Clamp01(settings.bioBarrierMaxReduction));
            return Mathf.Max(0.01f, 1f - reduction);
        }

        public float ProcessIncomingDamage(float damageAmount)
        {
            float damage = Mathf.Max(0f, damageAmount);
            if (damage <= 0f)
            {
                return 0f;
            }

            if (host.Enabled && ownership.HasItem(LandingPadId) && landingPad.TryConsume(Time.timeAsDouble))
            {
                if (host.HasPlayerController) CombatVfx.PlayLandingPad(host.PlayerTransform.position);
                return 0f;
            }

            bool fixedDamage = ownership.HasExoskeleton;
            damage = fixedDamage ? 1f : damage * GetIncomingDamageMultiplier();

            if (shieldRuntime.Stage != null)
            {
                damage = shieldRuntime.Absorb(damage, Time.timeAsDouble);
                host.UpdatePlateletMembraneOutline();
            }

            if (damage > 0f && ownership.HasBloodContract &&
                bloodRuntime.RecordHit(settings.bloodContractHitsPerPenalty, settings.bloodContractMaxHealthGainCount))
            {
                // Exposed armored hits advance the contract cycle, including its fourth hit.
                if (!fixedDamage) damage += settings.bloodContractExtraDamage;
            }

            return Mathf.Max(0f, damage);
        }

        public ItemDamageReflection CaptureDamageReflection()
        {
            if (!ownership.HasReflectiveSkin) return default;
            return new ItemDamageReflection(Mathf.Max(0f, settings.reflectiveSkinDamageRatio),
                host.GetItemHealthEffectSource(ReflectiveSkinId, "reflection"));
        }

        public bool TryConsumeSplitRegeneration(float currentHealth, float maxHealth, out float reviveHealth)
        {
            reviveHealth = 0f;
            if (!ownership.HasSplitRegeneration || host.RunRevivalUsed || !splitRuntime.TryConsume())
            {
                return false;
            }

            host.RunRevivalUsed = true;
            reviveHealth = Mathf.Clamp(Mathf.Max(0f, settings.splitRegenerationReviveHealth), 0f, Mathf.Max(0f, maxHealth));
            if (reviveHealth <= 0f)
            {
                reviveHealth = Mathf.Max(1f, Mathf.Min(2f, maxHealth));
            }

            return reviveHealth > 0f;
        }

        internal void RestoreMacrophage(SavedItemStateData saved) =>
            host.KillState.Macrophage.Restore(host.Recipient, saved.macrophageStacks, saved.macrophageSecondsRemaining,
                settings.macrophageMaxStacks, settings.macrophageDuration, settings.macrophageAttackBonusPerStack);

        internal void RestoreGluttonousOrgan(SavedItemStateData saved) =>
            host.KillState.GluttonousOrgan.Restore(host.Recipient, saved.gluttonousOrganStacks, saved.gluttonousOrganSecondsRemaining,
                settings.gluttonousOrganMaxStacks, settings.gluttonousOrganDuration, settings.gluttonousOrganMoveBonusPerStack);

        public void CapturePersistentItemState(SavedItemStateData target)
        {
            if(target==null || string.IsNullOrWhiteSpace(target.itemId))return;
            if (string.Equals(target.itemId, DecayOrganId, StringComparison.OrdinalIgnoreCase))
            {
                double now = Time.timeAsDouble;
                decayRuntime.Observe(now, host.Enabled ? host.CombatDeadline() : double.NegativeInfinity);
                decayRuntime.Capture(target, now);
            }
            else if (string.Equals(target.itemId, SeveranceReflexId, StringComparison.OrdinalIgnoreCase))
                target.severanceReflexSecondsRemaining = host.IsDead ? 0 : severance.Remaining(Time.timeAsDouble);
            else if (string.Equals(target.itemId, CiliatedSoleId, StringComparison.OrdinalIgnoreCase))
                ciliatedSole.Capture(target, Time.timeAsDouble);
            else if (string.Equals(target.itemId, AfterimageFiberId, StringComparison.OrdinalIgnoreCase))
                afterimageFiber.Capture(target, Time.timeAsDouble);
            else if (string.Equals(target.itemId, ElasticJointId, StringComparison.OrdinalIgnoreCase))
                elasticJoint.Capture(target, Time.timeAsDouble);
            else if (string.Equals(target.itemId, SteadyStepId, StringComparison.OrdinalIgnoreCase))
                steadyStep.Capture(target, Time.timeAsDouble);
            else if (string.Equals(target.itemId, SerumLeechId, StringComparison.OrdinalIgnoreCase))
                host.KillState.serumLeech.Capture(target, Time.timeAsDouble);
            else if (string.Equals(target.itemId, ColdBloomId, StringComparison.OrdinalIgnoreCase))
                host.KillState.coldBloom.Capture(target, Time.timeAsDouble);
            else if (string.Equals(target.itemId, PressurePouchId, StringComparison.OrdinalIgnoreCase))
                pressurePouch.Capture(target, Time.timeAsDouble);
            else if (string.Equals(target.itemId, LandingPadId, StringComparison.OrdinalIgnoreCase))
                landingPad.Capture(target, Time.timeAsDouble);
            else if (string.Equals(target.itemId, TwinStepId, StringComparison.OrdinalIgnoreCase))
                twinStep.Capture(target, Time.timeAsDouble);
            else if (string.Equals(target.itemId, ImperfectRegenerationId, StringComparison.OrdinalIgnoreCase))
                imperfectRegen.Capture(target, Time.timeAsDouble);
            else if (string.Equals(target.itemId, RuptureMuscleId, StringComparison.OrdinalIgnoreCase))
                rupture.Capture(target, Time.timeAsDouble);
            else if (string.Equals(target.itemId, OverheatedOrganId, StringComparison.OrdinalIgnoreCase))
                overheatRuntime.Capture(target, Time.timeAsDouble);
            else if (string.Equals(target.itemId, MacrophageId, StringComparison.OrdinalIgnoreCase))
                host.KillState.Macrophage.Capture(out target.macrophageStacks, out target.macrophageSecondsRemaining);
            else if (string.Equals(target.itemId, GluttonousOrganId, StringComparison.OrdinalIgnoreCase))
                host.KillState.GluttonousOrgan.Capture(out target.gluttonousOrganStacks, out target.gluttonousOrganSecondsRemaining);
            else if (string.Equals(target.itemId, FrenzyHormoneId, StringComparison.OrdinalIgnoreCase))
            {
                UpdateFrenzyHormoneState();
                double now = Time.timeAsDouble;
                target.frenzyHormoneStat = frenzyHormoneStat.GetValueOrDefault();
                target.frenzyHormoneEffectRemaining = Math.Max(0d, frenzyHormoneExpireTime - now);
                target.frenzyHormoneCooldownRemaining = Math.Max(0d, frenzyHormoneCooldownUntil - now);
            }
            else if (string.Equals(target.itemId, MutationRampageId, StringComparison.OrdinalIgnoreCase))
            {
                UpdateMutationRampageState();
                double now = Time.timeAsDouble;
                target.mutationRampageStat = mutationRampageStat;
                target.mutationRampageIsDebuff = mutationRampageIsDebuff;
                target.mutationRampageEffectRemaining = Math.Max(0d, mutationRampageExpireTime - now);
                target.mutationRampageRollRemaining = Math.Max(0d, mutationRampageNextRollTime - now);
            }
            else if (string.Equals(target.itemId, GrotesqueGrowthId, StringComparison.OrdinalIgnoreCase))
            {
                UpdateGrotesqueGrowthState();
                target.grotesqueGrowthForm = grotesqueGrowthForm;
                target.grotesqueGrowthSecondsRemaining = Math.Max(0d, grotesqueGrowthNextRollTime - Time.timeAsDouble);
            }
            else if (string.Equals(target.itemId, BerserkCellId, StringComparison.OrdinalIgnoreCase))
                target.berserkCellSecondsRemaining = Math.Max(0d, berserkCellExpireTime - Time.timeAsDouble);
            else if (string.Equals(target.itemId, ElectricNeuralNetworkId, StringComparison.OrdinalIgnoreCase))
                target.electricChainCooldownRemaining = Math.Max(0d, host.KillState.electricChainNextReadyTime - Time.timeAsDouble);
            else if (string.Equals(target.itemId, InfectionTransferenceId, StringComparison.OrdinalIgnoreCase))
                target.infectionTransferCooldownRemaining = Math.Max(0d, host.KillState.infectionTransferNextReadyTime - Time.timeAsDouble);
            else if (string.Equals(target.itemId, TentacleColonyId, StringComparison.OrdinalIgnoreCase))
                host.Companions.CaptureBindTimer(target);
            else if (string.Equals(target.itemId, SporeColonyId, StringComparison.OrdinalIgnoreCase))
                host.Companions.CaptureSporeTimer(target);
            else if (string.Equals(target.itemId, OrganTentacleId, StringComparison.OrdinalIgnoreCase))
                tentacleClock.Capture(target, Time.timeAsDouble);
            else if (string.Equals(target.itemId, RampageBloodFlowId, StringComparison.OrdinalIgnoreCase))
                rampage.Capture(target);
            else if (string.Equals(target.itemId, UnstableCoreId, StringComparison.OrdinalIgnoreCase))
                unstableCore.Capture(target, Time.timeAsDouble);
            else if (recoveryRuntime.Owns(target.itemId)) target.recoveryFactorCooldownRemaining = (float)recoveryRuntime.Remaining;
            else if (shieldRuntime.Owns(target.itemId)) shieldRuntime.Capture(target, Time.timeAsDouble);
            else if (PersistentRuntimes.TryGetValue(target.itemId, out var runtime)) runtime.Capture(target, Time.time);
        }

        public void RestorePersistentItemStates(IReadOnlyList<SavedItemStateData> savedItems, bool restoredDuringAcquisition)
        {
            if (!restoredDuringAcquisition)
            {
                ResetFrenzyHormone();
                ClearMutationRampageState();
                ClearGrotesqueGrowthState();
                ClearBerserkCellBuff();
                host.KillState.Macrophage.Clear(host.Recipient);
                host.KillState.GluttonousOrgan.Clear(host.Recipient);
                host.KillState.electricChainNextReadyTime = 0d;
                host.KillState.infectionTransferNextReadyTime = 0d;
                host.Companions.SetTentacleOwned(false, null);
                host.Companions.SetTentacleOwned(ownership.hasTentacleColonyItem, null);
                host.Companions.SetSporeOwned(false, null);
                host.Companions.SetSporeOwned(ownership.hasSporeColonyItem, null);
                overheatRuntime.Clear();
                severance.Clear();
                imperfectRegen.Clear();
                rampage.Clear();
                ciliatedSole.Clear();
                afterimageFiber.Clear();
                pressurePouch.Clear();
                landingPad.Clear();
                twinStep.Clear();
                steadyStep.Clear();
                host.KillState.serumLeech.Clear();
                host.KillState.coldBloom.Clear();
            }
            elasticJoint.BreakWalk();
            if (!restoredDuringAcquisition) elasticJoint.Clear();
            bloodRuntime.OnRemove(Time.time,PersistentSettings);
            splitRuntime.OnRemove(Time.time,PersistentSettings);
            if (!restoredDuringAcquisition)
            {
                decayRuntime.Clear();
                SyncDecayOwnership(null);
                rupture.SetOwned(false, Time.timeAsDouble, settings.ruptureMuscleMaxStacks, settings.ruptureMuscleDecayDelay, null);
                SyncRuptureOwnership(null);
            }
            if (host.HasManagedStatsOwner)
                host.Recipient.RemoveModifiersFromSource(host.ModifierSource);

            if (savedItems != null)
            {
                for (int i = 0; i < savedItems.Count; i++)
                {
                    SavedItemStateData state = savedItems[i];
                    if (state == null || string.IsNullOrWhiteSpace(state.itemId))
                    {
                        continue;
                    }

                    if (!restoredDuringAcquisition && ownership.HasRampageBloodFlow
                        && string.Equals(state.itemId, RampageBloodFlowId, StringComparison.OrdinalIgnoreCase))
                        rampage.Restore(state, settings.rampageMoveSecondsPerBonus, settings.rampageIdleSecondsPerDecay, settings.rampageMaxAttackBonus);
                    if (!restoredDuringAcquisition && ownership.HasUnstableCore
                        && string.Equals(state.itemId, UnstableCoreId, StringComparison.OrdinalIgnoreCase))
                        unstableCore.Acquire(Time.timeAsDouble, settings.unstableCoreMinAttackRatio, settings.unstableCoreMaxAttackRatio, settings.unstableCoreRerollInterval, state);
                    if (!restoredDuringAcquisition && ownership.HasOverheatedOrgan
                        && string.Equals(state.itemId, OverheatedOrganId, StringComparison.OrdinalIgnoreCase))
                        overheatRuntime.Restore(state, Time.timeAsDouble, settings.overheatStackWindow, settings.overheatMaxStacks);
                    if (!restoredDuringAcquisition && ownership.hasFrenzyHormoneItem && string.Equals(state.itemId, FrenzyHormoneId, StringComparison.OrdinalIgnoreCase))
                        RestoreFrenzyHormone(state);
                    if (!restoredDuringAcquisition && ownership.hasMutationRampageItem && string.Equals(state.itemId, MutationRampageId, StringComparison.OrdinalIgnoreCase))
                        SyncMutationRampage(state);
                    if (!restoredDuringAcquisition && ownership.hasGrotesqueGrowthItem && string.Equals(state.itemId, GrotesqueGrowthId, StringComparison.OrdinalIgnoreCase))
                        SyncGrotesqueGrowth(state);
                    if (!restoredDuringAcquisition && ownership.hasBerserkCellItem && string.Equals(state.itemId, BerserkCellId, StringComparison.OrdinalIgnoreCase))
                        RestoreBerserkCell(state.berserkCellSecondsRemaining);
                    if (!restoredDuringAcquisition && ownership.hasMacrophageItem && string.Equals(state.itemId, MacrophageId, StringComparison.OrdinalIgnoreCase))
                        RestoreMacrophage(state);
                    if (!restoredDuringAcquisition && ownership.hasGluttonousOrganItem && string.Equals(state.itemId, GluttonousOrganId, StringComparison.OrdinalIgnoreCase))
                        RestoreGluttonousOrgan(state);
                    if (!restoredDuringAcquisition && ownership.HasElectricNeuralNetwork && string.Equals(state.itemId, ElectricNeuralNetworkId, StringComparison.OrdinalIgnoreCase))
                        host.KillState.RestoreElectricCooldown(state, settings.electricChainCooldown);
                    if (!restoredDuringAcquisition && ownership.HasInfectionTransference && string.Equals(state.itemId, InfectionTransferenceId, StringComparison.OrdinalIgnoreCase))
                        host.KillState.RestoreInfectionCooldown(state, settings.infectionTransferCooldown);
                    if (!restoredDuringAcquisition && ownership.hasTentacleColonyItem && string.Equals(state.itemId, TentacleColonyId, StringComparison.OrdinalIgnoreCase))
                        host.Companions.SetTentacleOwned(true, state);
                    if (!restoredDuringAcquisition && ownership.hasSporeColonyItem && string.Equals(state.itemId, SporeColonyId, StringComparison.OrdinalIgnoreCase))
                        host.Companions.SetSporeOwned(true, state);
                    if (!restoredDuringAcquisition && ownership.HasItem(CiliatedSoleId)
                        && string.Equals(state.itemId, CiliatedSoleId, StringComparison.OrdinalIgnoreCase))
                        ciliatedSole.Restore(state, Time.timeAsDouble);
                    if (!restoredDuringAcquisition && ownership.HasItem(AfterimageFiberId)
                        && string.Equals(state.itemId, AfterimageFiberId, StringComparison.OrdinalIgnoreCase))
                        afterimageFiber.Restore(state, Time.timeAsDouble);
                    if (!restoredDuringAcquisition && ownership.HasItem(ElasticJointId)
                        && string.Equals(state.itemId, ElasticJointId, StringComparison.OrdinalIgnoreCase))
                        elasticJoint.Restore(state, Time.timeAsDouble);
                    if (!restoredDuringAcquisition && ownership.HasItem(SteadyStepId)
                        && string.Equals(state.itemId, SteadyStepId, StringComparison.OrdinalIgnoreCase))
                        steadyStep.Restore(state, Time.timeAsDouble);
                    if (!restoredDuringAcquisition && ownership.HasItem(SerumLeechId)
                        && string.Equals(state.itemId, SerumLeechId, StringComparison.OrdinalIgnoreCase))
                        host.KillState.serumLeech.Restore(state, Time.timeAsDouble);
                    if (!restoredDuringAcquisition && ownership.HasItem(ColdBloomId)
                        && string.Equals(state.itemId, ColdBloomId, StringComparison.OrdinalIgnoreCase))
                        host.KillState.coldBloom.Restore(state, Time.timeAsDouble);
                    if (!restoredDuringAcquisition && ownership.HasItem(PressurePouchId)
                        && string.Equals(state.itemId, PressurePouchId, StringComparison.OrdinalIgnoreCase))
                        pressurePouch.Restore(state, Time.timeAsDouble);
                    if (!restoredDuringAcquisition && ownership.HasItem(LandingPadId)
                        && string.Equals(state.itemId, LandingPadId, StringComparison.OrdinalIgnoreCase))
                        landingPad.Restore(state, Time.timeAsDouble);
                    if (!restoredDuringAcquisition && ownership.HasItem(TwinStepId)
                        && string.Equals(state.itemId, TwinStepId, StringComparison.OrdinalIgnoreCase))
                        twinStep.Restore(state, Time.timeAsDouble);
                    if (!restoredDuringAcquisition && ownership.HasOrganTentacle
                        && string.Equals(state.itemId, OrganTentacleId, StringComparison.OrdinalIgnoreCase))
                        tentacleClock.SetOwned(true, Time.timeAsDouble, settings.organTentacleAutoAttackInterval, state);
                    if (!restoredDuringAcquisition && recoveryRuntime.Owns(state.itemId))
                        recoveryRuntime.SetStage(recoveryRuntime.Stage, Time.timeAsDouble, state);
                    if (!restoredDuringAcquisition && shieldRuntime.Owns(state.itemId))
                        shieldRuntime.Restore(state, Time.timeAsDouble);
                    if (!restoredDuringAcquisition && ownership.hasSeveranceReflexItem && string.Equals(state.itemId, SeveranceReflexId, StringComparison.OrdinalIgnoreCase))
                        severance.Restore(Time.timeAsDouble, state.severanceReflexSecondsRemaining, settings.severanceReflexDuration);
                    if (!restoredDuringAcquisition && ownership.hasImperfectRegenItem && string.Equals(state.itemId, ImperfectRegenerationId, StringComparison.OrdinalIgnoreCase))
                        RestoreImperfectRegen(state);
                    if (!restoredDuringAcquisition && string.Equals(state.itemId, RuptureMuscleId, StringComparison.OrdinalIgnoreCase))
                        SyncRuptureOwnership(state);
                    if (!restoredDuringAcquisition && string.Equals(state.itemId, DecayOrganId, StringComparison.OrdinalIgnoreCase))
                        SyncDecayOwnership(state);
                    if(ownership.IsPersistentRuntimeOwned(state.itemId) && PersistentRuntimes.TryGetValue(state.itemId,out var runtime))
                        runtime.Restore(state,Time.time,PersistentSettings);
                    if (state.splitRegenerationUsed) host.RunRevivalUsed = true;
                }
            }

            float restoredBloodContractHealth = bloodRuntime.GrantedCapacity;
            if (ownership.hasBloodContractItem && restoredBloodContractHealth > 0f && host.HasStatsOwner)
            {
                host.Recipient.AddModifier(
                    CharacterStatType.MaxHealth,
                    restoredBloodContractHealth,
                    CharacterStatModifierMode.FlatAfterMinimum,
                    host.ModifierSource);
            }

            SyncCiliatedSoleMovement(Time.timeAsDouble);
            SyncElasticJointMovement(Time.timeAsDouble);
            SyncSteadyStepMovement(Time.timeAsDouble);
            host.UpdatePlateletMembraneOutline();
        }

        public void UpdateMutationChaosItems()
        {
            UpdateGrotesqueGrowthState();
            UpdateMutationRampageState();
            UpdateFrenzyHormoneState();
        }

        internal void SyncGrotesqueGrowth(SavedItemStateData saved)
        {
            if (!ownership.hasGrotesqueGrowthItem)
            {
                ClearGrotesqueGrowthState();
                return;
            }

            if (saved == null)
            {
                UpdateGrotesqueGrowthState();
                return;
            }

            double remaining = saved.grotesqueGrowthSecondsRemaining;
            if ((saved.grotesqueGrowthForm == GrotesqueGrowthForm.Small || saved.grotesqueGrowthForm == GrotesqueGrowthForm.Large)
                && remaining > 0 && !double.IsInfinity(remaining))
            {
                grotesqueGrowthNextRollTime = Time.timeAsDouble + Math.Min(remaining, GrotesqueGrowthInterval);
                ApplyGrotesqueGrowth(saved.grotesqueGrowthForm);
                return;
            }

            // An item-only legacy slot or an already due roll starts a fresh window.
            grotesqueGrowthNextRollTime = Time.timeAsDouble;
            UpdateGrotesqueGrowthState();
        }

        private double GrotesqueGrowthInterval => Mathf.Max(.1f, settings.grotesqueGrowthInterval);

        public void UpdateGrotesqueGrowthState()
        {
            if (!ownership.hasGrotesqueGrowthItem) return;
            double now = Time.timeAsDouble;
            if (grotesqueGrowthForm == GrotesqueGrowthForm.None) grotesqueGrowthNextRollTime = now;
            if (now < grotesqueGrowthNextRollTime) return;

            GrotesqueGrowthForm next;
            do
            {
                next = UnityEngine.Random.value < .5f ? GrotesqueGrowthForm.Small : GrotesqueGrowthForm.Large;
                grotesqueGrowthNextRollTime += GrotesqueGrowthInterval;
            } while (now >= grotesqueGrowthNextRollTime);
            ApplyGrotesqueGrowth(next);
        }

        private void ApplyGrotesqueGrowth(GrotesqueGrowthForm next)
        {
            if (next == grotesqueGrowthForm) return;
            if (grotesqueGrowthForm == GrotesqueGrowthForm.None)
                grotesqueGrowthBaseScale = host.Transform.localScale;

            grotesqueGrowthForm = next;
            bool small = next == GrotesqueGrowthForm.Small;
            host.Transform.localScale = grotesqueGrowthBaseScale * Mathf.Max(.1f,
                small ? settings.grotesqueGrowthSmallScale : settings.grotesqueGrowthLargeScale);
            host.Recipient?.RemoveModifiersFromSource(grotesqueGrowthModifierSource);
            if (!small)
                host.Recipient?.AddModifier(CharacterStatType.AttackPower, Mathf.Max(0f, settings.grotesqueGrowthLargeAttackBonus),
                    CharacterStatModifierMode.Flat, grotesqueGrowthModifierSource);
            float move = small ? Mathf.Max(0f, settings.grotesqueGrowthSmallMoveBonus)
                               : -Mathf.Max(0f, settings.grotesqueGrowthLargeMovePenalty);
            host.Recipient?.AddModifier(CharacterStatType.MoveSpeed, move, CharacterStatModifierMode.Flat, grotesqueGrowthModifierSource);
        }

        public void ClearGrotesqueGrowthState()
        {
            if (grotesqueGrowthForm == GrotesqueGrowthForm.None) return;
            host.Transform.localScale = grotesqueGrowthBaseScale;
            grotesqueGrowthForm = GrotesqueGrowthForm.None;
            grotesqueGrowthNextRollTime = 0;
            host.Recipient?.RemoveModifiersFromSource(grotesqueGrowthModifierSource);
        }

        private double MutationRampageInterval => Mathf.Max(.1f, settings.mutationRampageInterval);
        private double MutationRampageDuration => Math.Min(MutationRampageInterval, Mathf.Max(.1f, settings.mutationRampageDuration));

        public void SyncMutationRampage(SavedItemStateData saved)
        {
            if (!ownership.hasMutationRampageItem)
            {
                ClearMutationRampageState();
                return;
            }

            if (saved != null)
            {
                ClearMutationRampageState();
                double next = saved.mutationRampageRollRemaining;
                double active = saved.mutationRampageEffectRemaining;
                if (saved.mutationRampageStat >= MutationRampageStat.AttackPower && saved.mutationRampageStat <= MutationRampageStat.AttackSpeed
                    && next > 0 && !double.IsInfinity(next) && active >= 0 && !double.IsInfinity(active))
                {
                    double now = Time.timeAsDouble;
                    next = Math.Min(next, MutationRampageInterval);
                    mutationRampageStat = saved.mutationRampageStat;
                    mutationRampageIsDebuff = saved.mutationRampageIsDebuff;
                    mutationRampageNextRollTime = now + next;
                    // A previous ten-second buff may overlap the new eight-second rest.
                    double activeBudget = Math.Max(0d, next - (MutationRampageInterval - MutationRampageDuration));
                    mutationRampageExpireTime = now + Math.Min(active, activeBudget);
                }
            }
            UpdateMutationRampageState();
        }

        public void UpdateMutationRampageState()
        {
            if (!ownership.hasMutationRampageItem) return;
            double now = Time.timeAsDouble;
            if (mutationRampageStat == MutationRampageStat.None) mutationRampageNextRollTime = now;
            // Align restored fractional deadlines with the same scaled game-time tick.
            double boundary = now + 1e-9;
            if (boundary >= mutationRampageNextRollTime)
            {
                RemoveMutationRampageModifier();
                do
                {
                    float roll = UnityEngine.Random.value;
                    float buffChance = Mathf.Clamp01(settings.mutationRampageBuffChance);
                    mutationRampageIsDebuff = buffChance < 1f && roll >= buffChance;
                    mutationRampageStat = (MutationRampageStat)UnityEngine.Random.Range(1, 4);
                    mutationRampageExpireTime = mutationRampageNextRollTime + MutationRampageDuration;
                    mutationRampageNextRollTime += MutationRampageInterval;
                } while (boundary >= mutationRampageNextRollTime);
            }

            if (boundary >= mutationRampageExpireTime)
            {
                mutationRampageExpireTime = 0d;
                RemoveMutationRampageModifier();
                return;
            }
            if (mutationRampageModifierApplied || host.Recipient == null) return;
            switch (mutationRampageStat)
            {
                case MutationRampageStat.AttackPower:
                    host.Recipient.AddModifier(CharacterStatType.AttackPower, RampageChange(settings.mutationRampageAttackBuff, settings.mutationRampageAttackDebuff),
                        CharacterStatModifierMode.Flat, mutationRampageModifierSource);
                    break;
                case MutationRampageStat.MoveSpeed:
                    host.Recipient.AddModifier(CharacterStatType.MoveSpeed, RampageChange(settings.mutationRampageMoveBuff, settings.mutationRampageMoveDebuff),
                        CharacterStatModifierMode.Flat, mutationRampageModifierSource);
                    break;
                case MutationRampageStat.AttackSpeed:
                    host.Recipient.AddModifier(CharacterStatType.AttackSpeed, RampageChange(settings.mutationRampageAttackSpeedBuff, settings.mutationRampageAttackSpeedDebuff),
                        CharacterStatModifierMode.PercentAdd, mutationRampageModifierSource);
                    break;
            }
            mutationRampageModifierApplied = true;
        }

        private float RampageChange(float buff, float debuff) => mutationRampageIsDebuff ? -Mathf.Max(0f, debuff) : Mathf.Max(0f, buff);

        public void RemoveMutationRampageModifier()
        {
            if (!mutationRampageModifierApplied) return;
            mutationRampageModifierApplied = false;
            host.Recipient?.RemoveModifiersFromSource(mutationRampageModifierSource);
        }

        private void ClearMutationRampageState()
        {
            RemoveMutationRampageModifier();
            mutationRampageStat = MutationRampageStat.None;
            mutationRampageIsDebuff = false;
            mutationRampageNextRollTime = mutationRampageExpireTime = 0d;
        }

        private void UpdateFrenzyHormoneState()
        {
            double boundary = Time.timeAsDouble + FrenzyDeadlineTolerance;
            if (frenzyHormoneExpireTime > 0d && boundary >= frenzyHormoneExpireTime)
                RemoveFrenzyHormoneModifier();
            if (boundary >= frenzyHormoneCooldownUntil)
            {
                frenzyHormoneCooldownUntil = 0d;
                frenzyHormoneStat = null;
            }
        }

        private void ApplyFrenzyHormoneBuff()
        {
            double now = Time.timeAsDouble;
            if (now + FrenzyDeadlineTolerance < frenzyHormoneCooldownUntil) return;

            int roll = UnityEngine.Random.Range(0, 3);
            var stat = roll == 0 ? CharacterStatType.AttackPower :
                roll == 1 ? CharacterStatType.MoveSpeed : CharacterStatType.AttackSpeed;
            RemoveFrenzyHormoneModifier();
            frenzyHormoneCooldownUntil = now + settings.frenzyHormoneCooldown;
            SetFrenzyHormoneBuff(stat, settings.frenzyHormoneDuration);
        }

        private void SetFrenzyHormoneBuff(CharacterStatType stat, double duration)
        {
            float bonus;
            switch (stat)
            {
                case CharacterStatType.AttackPower: bonus = settings.frenzyHormoneAttackBonus; break;
                case CharacterStatType.MoveSpeed: bonus = settings.frenzyHormoneMoveBonus; break;
                case CharacterStatType.AttackSpeed: bonus = settings.frenzyHormoneAttackSpeedBonus; break;
                default: return;
            }
            frenzyHormoneStat = stat;
            if (duration <= 0d) return;
            frenzyHormoneExpireTime = Time.timeAsDouble + duration;
            var mode = stat == CharacterStatType.AttackSpeed ? CharacterStatModifierMode.PercentAdd : CharacterStatModifierMode.Flat;
            host.Recipient.SetSourceModifier(stat, bonus, mode, frenzyHormoneModifierSource);
        }

        internal void RestoreFrenzyHormone(SavedItemStateData saved)
        {
            ResetFrenzyHormone();
            double now = Time.timeAsDouble;
            double cooldown = saved.frenzyHormoneCooldownRemaining;
            if (double.IsNaN(cooldown) || double.IsInfinity(cooldown) || cooldown <= 0d) return;
            cooldown = Math.Min(cooldown, settings.frenzyHormoneCooldown);
            frenzyHormoneCooldownUntil = now + cooldown;

            double active = saved.frenzyHormoneEffectRemaining;
            // Both clocks start at the hit. The effect cannot occupy the last five seconds of the cooldown.
            double activeBudget = cooldown - (settings.frenzyHormoneCooldown - settings.frenzyHormoneDuration);
            if (double.IsNaN(active) || double.IsInfinity(active)) active = 0d;
            SetFrenzyHormoneBuff(saved.frenzyHormoneStat, Math.Max(0d, Math.Min(active, activeBudget)));
        }

        private void RemoveFrenzyHormoneModifier()
        {
            if (frenzyHormoneExpireTime > 0d)
                host.Recipient?.RemoveModifiersFromSource(frenzyHormoneModifierSource);
            frenzyHormoneExpireTime = 0d;
        }

        internal void ResetFrenzyHormone()
        {
            RemoveFrenzyHormoneModifier();
            frenzyHormoneStat = null;
            frenzyHormoneCooldownUntil = 0d;
        }

        public void OnBossCombatStarted(BiomeType? region)
        {
            string key = region.HasValue ? "region." + region.Value : "final." + SaveService.ActiveRunId;
            if (SaveService.HasActiveSession)
                SaveService.TryUseBerserkEncounter(key, ApplyAtStart);
            else if (previewBerserkEncounters.Add(key))
                ApplyAtStart();

            void ApplyAtStart()
            {
                if (ownership.HasBerserkCell)
                    RestoreBerserkCell(settings.berserkCellDuration);
            }
        }

        public void UpdateBerserkCellState()
        {
            if (berserkCellModifierApplied && Time.timeAsDouble >= berserkCellExpireTime)
                ClearBerserkCellBuff();
        }

        public void RestoreBerserkCell(double remaining)
        {
            ClearBerserkCellBuff();
            if (!(remaining > 0d) || double.IsInfinity(remaining)) return;
            if (!host.HasStatsOwner || host.Recipient == null)
            {
                return;
            }

            host.Recipient.AddModifier(
                CharacterStatType.AttackPower,
                Mathf.Max(0f, settings.berserkCellAttackBonus),
                CharacterStatModifierMode.Flat,
                berserkCellModifierSource);
            host.Recipient.AddModifier(
                CharacterStatType.MoveSpeed,
                Mathf.Max(0f, settings.berserkCellMoveBonus),
                CharacterStatModifierMode.Flat,
                berserkCellModifierSource);
            berserkCellExpireTime = Time.timeAsDouble + Math.Min(remaining, Mathf.Max(0.1f, settings.berserkCellDuration));
            berserkCellModifierApplied = true;
        }

        public void ClearBerserkCellBuff()
        {
            if (host.HasStatsOwner && host.Recipient != null)
            {
                host.Recipient.RemoveModifiersFromSource(berserkCellModifierSource);
            }

            berserkCellExpireTime = double.NegativeInfinity;
            berserkCellModifierApplied = false;
        }

        public bool IsBerserkCellActive()
        {
            return berserkCellModifierApplied && Time.timeAsDouble < berserkCellExpireTime;
        }

        public Vector3 GetMovementAnchorPosition()
        {
            Transform anchor = host.HasPlayerController ? host.PlayerTransform : host.Transform;
            return anchor.position;
        }

        public void UpdateMovementIntensity()
        {
            Vector3 currentPosition = GetMovementAnchorPosition();
            Vector3 delta = currentPosition - previousPosition;
            previousPosition = currentPosition;

            delta.y = 0f;
            float planarSpeed = Time.deltaTime > 0.0001f ? delta.magnitude / Time.deltaTime : 0f;
            isMovingByPosition = planarSpeed > 0.05f;
            float target = Mathf.Clamp01(planarSpeed / 2f);
            movementIntensity = Mathf.MoveTowards(movementIntensity, target, Time.deltaTime * 5f);
        }

        internal void SyncDecayOwnership(SavedItemStateData saved)
        {
            if (!ownership.hasDecayOrganItem) decayRuntime.Clear();
            else if (!decayRuntime.Owned || saved != null)
                decayRuntime.Start(Time.timeAsDouble, host.CombatDeadline(), settings.decayOrganSecondsPerAttackBonus,
                    settings.decayOrganMaxAttackBonus, saved);
        }

        internal void SyncRuptureOwnership(SavedItemStateData saved)
        {
            double now = Time.timeAsDouble;
            bool owned = ownership.hasRuptureMuscleItem;
            rupture.SetOwned(owned, now, settings.ruptureMuscleMaxStacks, settings.ruptureMuscleDecayDelay, saved);
            host.TrackRuptureMovement(owned);
            SyncRuptureMovement(now);
        }

        internal void OnOrdinaryDashCompleted(double now)
        {
            ciliatedSole.CompleteDash(now);
            SyncCiliatedSoleMovement(now);
        }

        internal void SyncCiliatedSoleMovement(double now)
        {
            SetSimpleModifierState(ciliatedSole.IsActive(now),
                ref ciliatedSoleModifierApplied, ciliatedSole,
                new CharacterStatModifier(CharacterStatType.MoveSpeed, CiliatedSoleRuntime.MoveSpeedBonus,
                    CharacterStatModifierMode.Flat, ciliatedSole));
        }

        internal void RemoveCiliatedSoleModifier()
        {
            SetSimpleModifierState(false, ref ciliatedSoleModifierApplied, ciliatedSole, default);
        }

        internal void SyncElasticJointMovement(double now)
        {
            SetSimpleModifierState(host.Enabled && elasticJoint.IsActive(now),
                ref elasticJointModifierApplied, elasticJoint,
                new CharacterStatModifier(CharacterStatType.MoveSpeed, ElasticJointRuntime.MoveSpeedBonus,
                    CharacterStatModifierMode.Flat, elasticJoint));
        }

        internal void SyncSteadyStepMovement(double now)
        {
            SetSimpleModifierState(host.Enabled && steadyStep.IsActive(now),
                ref steadyStepModifierApplied, steadyStep,
                new CharacterStatModifier(CharacterStatType.MoveSpeed, SteadyStepRuntime.MoveSpeedBonus,
                    CharacterStatModifierMode.Flat, steadyStep));
        }

        internal void SetCornerNerveSpeed(bool active)
        {
            SetSimpleModifierState(active, ref cornerNerveModifierApplied, cornerNerveModifierSource,
                new CharacterStatModifier(CharacterStatType.MoveSpeed, CornerNerveWall.MoveSpeedBonus,
                    CharacterStatModifierMode.Flat, cornerNerveModifierSource));
        }

        internal void SetBloodtrailSpeed(bool active)
        {
            SetSimpleModifierState(active, ref bloodtrailModifierApplied, bloodtrailModifierSource,
                new CharacterStatModifier(CharacterStatType.MoveSpeed, BloodtrailReceptor.MoveSpeedBonus,
                    CharacterStatModifierMode.Flat, bloodtrailModifierSource));
        }

        internal void SyncRuptureMovement(double time)
        {
            float penalty = rupture.StacksAt(time) * Mathf.Max(0f, settings.ruptureMuscleMovePenaltyPerStack);
            if (penalty == ruptureAppliedMovePenalty || host.Recipient == null) return;
            ruptureAppliedMovePenalty = penalty;
            host.Recipient.SetSourceModifier(CharacterStatType.MoveSpeed, -penalty,
                CharacterStatModifierMode.Flat, ruptureMovePenaltyModifierSource);
        }

        internal void RestoreImperfectRegen(SavedItemStateData state)
        {
            imperfectRegen.Restore(state, Time.timeAsDouble, settings.imperfectRegenDelay, settings.imperfectRegenCooldownDuration);
        }

        internal void OnNonlethalDamageTaken()
        {
            if (ownership.hasFrenzyHormoneItem) ApplyFrenzyHormoneBuff();
            if (ownership.hasSeveranceReflexItem)
                severance.OnHit(Time.timeAsDouble, settings.severanceReflexDuration, host.LastActiveChannelPulse);
            if (ownership.hasImperfectRegenItem)
                imperfectRegen.OnHit(Time.timeAsDouble, settings.imperfectRegenDelay);
        }

        public void UpdateImperfectRegenState()
        {
            if (!ownership.hasImperfectRegenItem || host.IsDead) return;
            if (imperfectRegen.ConsumeDueHeal(Time.timeAsDouble, settings.imperfectRegenCooldownDuration))
                host.Heal(settings.imperfectRegenHealPerTrigger, host.GetItemHealthEffectSource(ImperfectRegenerationId, "heal"));
        }

        public void SyncPersistentStatModifiers()
        {
            if (!host.HasStatsOwner)
            {
                return;
            }

            SyncHealthPenalty(ownership.HasForbiddenGrowth, ref forbiddenGrowthModifierApplied, forbiddenGrowthModifierSource,
                settings.forbiddenGrowthMaxHealthPenalty, CharacterStatType.AttackPower, settings.forbiddenGrowthFlatAttackBonus);
            SyncHealthPenalty(ownership.HasOverclockNerve, ref overclockNerveModifierApplied, overclockNerveModifierSource,
                settings.overclockNerveMaxHealthPenalty, CharacterStatType.MoveSpeed, settings.overclockNerveFlatMoveSpeedBonus);

            SetSimpleModifierState(
                ownership.HasImperfectRegeneration,
                ref imperfectRegenModifierApplied,
                imperfectRegenModifierSource,
                new CharacterStatModifier(CharacterStatType.MaxHealth, -Mathf.Max(0f, settings.imperfectRegenMaxHealthPenalty), CharacterStatModifierMode.Flat, imperfectRegenModifierSource, minimumFinalValue: 1f));

            SetSimpleModifierState(
                ownership.HasExoskeleton,
                ref exoskeletonModifierApplied,
                exoskeletonModifierSource,
                new CharacterStatModifier(CharacterStatType.MoveSpeed, -Mathf.Clamp01(settings.exoskeletonMoveSpeedPenaltyRatio), CharacterStatModifierMode.PercentMultiply, exoskeletonModifierSource));
        }

        private void SyncHealthPenalty(bool equipped, ref bool applied, object source,
            float maxHealthPenalty, CharacterStatType bonusStat, float bonus)
        {
            if (equipped == applied) return;
            var stats = host.Recipient;
            if (stats == null) return;
            // Both linked stats and the clamped HP must be visible during synchronous callbacks.
            applied = equipped;
            if (equipped)
            {
                stats.AddModifierPair(
                    new CharacterStatModifier(CharacterStatType.MaxHealth, -Mathf.Max(0f, maxHealthPenalty),
                        CharacterStatModifierMode.Flat, source, minimumFinalValue: 1f),
                    new CharacterStatModifier(bonusStat, Mathf.Max(0f, bonus), CharacterStatModifierMode.Flat, source));
            }
            else stats.RemoveModifiersFromSource(source);
        }

        public void SetSimpleModifierState(
            bool shouldApply,
            ref bool appliedFlag,
            object source,
            CharacterStatModifier modifier)
        {
            if (!host.HasStatsOwner || host.Recipient == null)
            {
                return;
            }

            if (shouldApply && !appliedFlag)
            {
                host.Recipient.AddModifier(modifier);
                appliedFlag = true;
                return;
            }

            if (!shouldApply && appliedFlag)
            {
                host.Recipient.RemoveModifiersFromSource(source);
                appliedFlag = false;
            }
        }

        public void HandlePlayerHealthChanged(CharacterStats _, CharacterHealthChangedEventArgs args)
        {
            if (args.CurrentValue <= 0 && host.IsDead)
            {
                imperfectRegen.Clear();
                severance.Clear();
                ResetFrenzyHormone();
                ciliatedSole.Clear();
                RemoveCiliatedSoleModifier();
                elasticJoint.Clear();
                SyncElasticJointMovement(Time.timeAsDouble);
                steadyStep.Clear();
                SyncSteadyStepMovement(Time.timeAsDouble);
                host.KillState.serumLeech.Clear();
                host.KillState.coldBloom.Clear();
                pressurePouch.Clear();
                landingPad.Clear();
                SetCornerNerveSpeed(false);
                SetBloodtrailSpeed(false);
                twinStep.Clear();
            }
        }
    }
}
