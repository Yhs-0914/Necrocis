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
        private readonly ItemCombatQueries queries;
        internal ItemTimedModifiers(IItemCombatHost host,IItemOwnershipView ownership,ItemCombatQueries queries){this.host=host;this.ownership=ownership;this.queries=queries;}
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
        internal readonly EscapeVeinRuntime escapeVein = new EscapeVeinRuntime();
        internal readonly PressurePouchRuntime pressurePouch = new PressurePouchRuntime();
        internal readonly LandingPadRuntime landingPad = new LandingPadRuntime();
        internal readonly TwinStepRuntime twinStep = new TwinStepRuntime();
        private bool elasticJointModifierApplied;
        private bool escapeVeinModifierApplied;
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
        internal int focusedNerveEnemyCount = int.MaxValue;
        internal float focusedNerveNextScanTime;
        internal float berserkCellExpireTime = float.NegativeInfinity;
        internal int berserkCellActiveBossId;
        internal int berserkCellLastTriggeredBossId;
        private readonly HashSet<string> berserkEncounterKeys = new HashSet<string>();
        internal bool berserkCellModifierApplied;
        internal float grotesqueGrowthNextRollTime;
        internal bool grotesqueGrowthModifierApplied;
        internal bool grotesqueGrowthScaleCached;
        internal Vector3 grotesqueGrowthBaseScale = Vector3.one;
        internal float mutationRampageNextRollTime;
        internal float mutationRampageExpireTime = float.NegativeInfinity;
        internal bool mutationRampageModifierApplied;
        internal float frenzyHormoneCooldownUntil = float.NegativeInfinity;
        internal float frenzyHormoneExpireTime = float.NegativeInfinity;
        internal bool frenzyHormoneModifierApplied;
        internal readonly object berserkCellModifierSource = new object();
        internal readonly object grotesqueGrowthModifierSource = new object();
        internal readonly object mutationRampageModifierSource = new object();
        internal readonly object frenzyHormoneModifierSource = new object();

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
            float multiplier = 1f;
            if (ownership.HasExoskeleton)
            {
                float reduction = Mathf.Clamp01(settings.exoskeletonDamageReductionRatio);
                multiplier *= 1f - reduction;
            }

            if (ownership.HasBioBarrier)
            {
                int steps = Mathf.FloorToInt(bioBarrierIdleTime / Mathf.Max(0.1f, settings.bioBarrierIdleSecondsPerStep));
                float reduction = Mathf.Clamp(steps * Mathf.Max(0f, settings.bioBarrierReductionPerStep), 0f, Mathf.Clamp01(settings.bioBarrierMaxReduction));
                multiplier *= 1f - reduction;
            }

            return Mathf.Max(0.01f, multiplier);
        }

        public float ProcessIncomingDamage(float damageAmount, bool directCombat = false)
        {
            float damage = Mathf.Max(0f, damageAmount);
            if (damage <= 0f)
            {
                return 0f;
            }

            damage *= GetIncomingDamageMultiplier();
            damage = Mathf.Max(0f, damage);
            if (directCombat && damage > 0f && host.Enabled && landingPad.TryConsume(Time.timeAsDouble))
            {
                damage *= LandingPadRuntime.DamageMultiplier;
                if (host.HasPlayerController) CombatVfx.PlayLandingPad(host.PlayerTransform.position, true);
            }

            if (shieldRuntime.Stage != null)
            {
                damage = shieldRuntime.Absorb(damage, Time.timeAsDouble);
                host.UpdatePlateletMembraneOutline();
            }

            if (damage > 0f && ownership.HasBloodContract &&
                bloodRuntime.RecordHit(settings.bloodContractHitsPerPenalty, settings.bloodContractMaxHealthGainCount))
                damage += settings.bloodContractExtraDamage;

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
            else if (string.Equals(target.itemId, EscapeVeinId, StringComparison.OrdinalIgnoreCase))
                escapeVein.Capture(target, Time.timeAsDouble);
            else if (string.Equals(target.itemId, InfectiousMucusId, StringComparison.OrdinalIgnoreCase))
                host.KillState.infectiousMucus.Capture(target, Time.timeAsDouble);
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
                overheatRuntime.Clear();
                severance.Clear();
                imperfectRegen.Clear();
                rampage.Clear();
                ciliatedSole.Clear();
                afterimageFiber.Clear();
                pressurePouch.Clear();
                landingPad.Clear();
                twinStep.Clear();
                escapeVein.Clear();
                host.KillState.infectiousMucus.Clear();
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
                    if (!restoredDuringAcquisition && ownership.HasItem(CiliatedSoleId)
                        && string.Equals(state.itemId, CiliatedSoleId, StringComparison.OrdinalIgnoreCase))
                        ciliatedSole.Restore(state, Time.timeAsDouble);
                    if (!restoredDuringAcquisition && ownership.HasItem(AfterimageFiberId)
                        && string.Equals(state.itemId, AfterimageFiberId, StringComparison.OrdinalIgnoreCase))
                        afterimageFiber.Restore(state, Time.timeAsDouble);
                    if (!restoredDuringAcquisition && ownership.HasItem(ElasticJointId)
                        && string.Equals(state.itemId, ElasticJointId, StringComparison.OrdinalIgnoreCase))
                        elasticJoint.Restore(state, Time.timeAsDouble);
                    if (!restoredDuringAcquisition && ownership.HasItem(EscapeVeinId)
                        && string.Equals(state.itemId, EscapeVeinId, StringComparison.OrdinalIgnoreCase))
                        escapeVein.Restore(state, Time.timeAsDouble);
                    if (!restoredDuringAcquisition && ownership.HasItem(InfectiousMucusId)
                        && string.Equals(state.itemId, InfectiousMucusId, StringComparison.OrdinalIgnoreCase))
                        host.KillState.infectiousMucus.Restore(state, Time.timeAsDouble);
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
            SyncEscapeVeinMovement(Time.timeAsDouble);
            host.UpdatePlateletMembraneOutline();
        }

        public void UpdateBossFightItemStates()
        {
            UpdateFocusedNerveScan();
            UpdateBerserkCellState();
        }

        public void UpdateMutationChaosItems()
        {
            UpdateGrotesqueGrowthState();
            UpdateMutationRampageState();
            UpdateFrenzyHormoneState();
        }

        public void UpdateGrotesqueGrowthState()
        {
            if (!grotesqueGrowthScaleCached)
            {
                grotesqueGrowthBaseScale = host.Transform.localScale;
                grotesqueGrowthScaleCached = true;
            }

            if (!ownership.hasGrotesqueGrowthItem)
            {
                ClearGrotesqueGrowthState();
                grotesqueGrowthNextRollTime = 0f;
                return;
            }

            if (Time.time < grotesqueGrowthNextRollTime)
            {
                return;
            }

            grotesqueGrowthNextRollTime = Time.time + Mathf.Max(0.1f, settings.grotesqueGrowthInterval);
            bool rollSmall = UnityEngine.Random.value < 0.5f;
            host.Recipient?.RemoveModifiersFromSource(grotesqueGrowthModifierSource);
            grotesqueGrowthModifierApplied = true;

            if (rollSmall)
            {
                host.Transform.localScale = grotesqueGrowthBaseScale * Mathf.Max(0.1f, settings.grotesqueGrowthSmallScale);
                host.Recipient?.AddModifier(
                    CharacterStatType.MoveSpeed,
                    Mathf.Max(0f, settings.grotesqueGrowthSmallMoveBonus),
                    CharacterStatModifierMode.Flat,
                    grotesqueGrowthModifierSource);
                return;
            }

            host.Transform.localScale = grotesqueGrowthBaseScale * Mathf.Max(0.1f, settings.grotesqueGrowthLargeScale);
            host.Recipient?.AddModifier(
                CharacterStatType.AttackPower,
                Mathf.Max(0f, settings.grotesqueGrowthLargeAttackBonus),
                CharacterStatModifierMode.Flat,
                grotesqueGrowthModifierSource);
            host.Recipient?.AddModifier(
                CharacterStatType.MoveSpeed,
                -Mathf.Max(0f, settings.grotesqueGrowthLargeMovePenalty),
                CharacterStatModifierMode.Flat,
                grotesqueGrowthModifierSource);
        }

        public void ClearGrotesqueGrowthState()
        {
            if (grotesqueGrowthModifierApplied && host.HasStatsOwner && host.Recipient != null)
            {
                host.Recipient.RemoveModifiersFromSource(grotesqueGrowthModifierSource);
            }

            if (grotesqueGrowthScaleCached)
            {
                host.Transform.localScale = grotesqueGrowthBaseScale;
            }

            grotesqueGrowthModifierApplied = false;
        }

        public void UpdateMutationRampageState()
        {
            if (!ownership.hasMutationRampageItem)
            {
                ClearMutationRampageState();
                mutationRampageNextRollTime = 0f;
                return;
            }

            if (mutationRampageModifierApplied && Time.time >= mutationRampageExpireTime)
            {
                ClearMutationRampageState();
            }

            if (Time.time < mutationRampageNextRollTime)
            {
                return;
            }

            mutationRampageNextRollTime = Time.time + Mathf.Max(0.1f, settings.mutationRampageInterval);
            mutationRampageExpireTime = Time.time + Mathf.Max(0.1f, settings.mutationRampageDuration);
            ApplyRandomMutationRampageModifier();
        }

        public void ApplyRandomMutationRampageModifier()
        {
            if (!host.HasStatsOwner || host.Recipient == null)
            {
                return;
            }

            host.Recipient.RemoveModifiersFromSource(mutationRampageModifierSource);
            int statRoll = UnityEngine.Random.Range(0, 3);
            CharacterStatType statType;
            float value;

            if (statRoll == 0)
            {
                statType = CharacterStatType.AttackPower;
                value = Mathf.Max(0f, settings.mutationRampageAttackBuff);
            }
            else if (statRoll == 1)
            {
                statType = CharacterStatType.MoveSpeed;
                value = Mathf.Max(0f, settings.mutationRampageMoveBuff);
            }
            else
            {
                statType = CharacterStatType.AttackSpeed;
                value = Mathf.Max(0f, settings.mutationRampageAttackSpeedBuff);
            }

            host.Recipient.AddModifier(statType, value, statType == CharacterStatType.AttackSpeed ? CharacterStatModifierMode.PercentAdd : CharacterStatModifierMode.Flat, mutationRampageModifierSource);
            mutationRampageModifierApplied = true;
        }

        public void ClearMutationRampageState()
        {
            if (mutationRampageModifierApplied && host.HasStatsOwner && host.Recipient != null)
            {
                host.Recipient.RemoveModifiersFromSource(mutationRampageModifierSource);
            }

            mutationRampageModifierApplied = false;
            mutationRampageExpireTime = float.NegativeInfinity;
        }

        public void UpdateFrenzyHormoneState()
        {
            if (!ownership.hasFrenzyHormoneItem)
            {
                ClearFrenzyHormoneState();
                frenzyHormoneCooldownUntil = float.NegativeInfinity;
                return;
            }

            if (frenzyHormoneModifierApplied && Time.time >= frenzyHormoneExpireTime)
            {
                ClearFrenzyHormoneState();
            }
        }

        public void ApplyFrenzyHormoneBuff()
        {
            if (!ownership.HasFrenzyHormone || !host.HasStatsOwner || host.Recipient == null)
            {
                return;
            }

            if (Time.time < frenzyHormoneCooldownUntil)
            {
                return;
            }

            host.Recipient.RemoveModifiersFromSource(frenzyHormoneModifierSource);
            int statRoll = UnityEngine.Random.Range(0, 3);
            CharacterStatType statType = statRoll == 0
                ? CharacterStatType.AttackPower
                : statRoll == 1 ? CharacterStatType.MoveSpeed : CharacterStatType.AttackSpeed;
            float bonus = statRoll == 0 ? settings.frenzyHormoneAttackBonus : statRoll == 1 ? settings.frenzyHormoneMoveBonus : settings.frenzyHormoneAttackSpeedBonus;
            host.Recipient.AddModifier(statType, bonus, statRoll == 2 ? CharacterStatModifierMode.PercentAdd : CharacterStatModifierMode.Flat, frenzyHormoneModifierSource);
            frenzyHormoneModifierApplied = true;
            frenzyHormoneExpireTime = Time.time + Mathf.Max(0.1f, settings.frenzyHormoneDuration);
            frenzyHormoneCooldownUntil = Time.time + Mathf.Max(0f, settings.frenzyHormoneCooldown);
        }

        public void ClearFrenzyHormoneState()
        {
            if (frenzyHormoneModifierApplied && host.HasStatsOwner && host.Recipient != null)
            {
                host.Recipient.RemoveModifiersFromSource(frenzyHormoneModifierSource);
            }

            frenzyHormoneModifierApplied = false;
            frenzyHormoneExpireTime = float.NegativeInfinity;
        }

        public void UpdateFocusedNerveScan()
        {
            if (!ownership.hasFocusedNerveItem)
            {
                focusedNerveEnemyCount = int.MaxValue;
                focusedNerveNextScanTime = 0f;
                return;
            }

            if (Time.time < focusedNerveNextScanTime)
            {
                return;
            }

            focusedNerveNextScanTime = Time.time + 0.2f;
            focusedNerveEnemyCount = queries.CountEnemiesWithinRadius(host.Transform.position, Mathf.Max(0.1f, settings.focusedNerveRadius));
        }

        public void UpdateBerserkCellState()
        {
            if (!ownership.hasBerserkCellItem)
            {
                ClearBerserkCellBuff();
                berserkCellLastTriggeredBossId = 0;
                return;
            }

            EnemyController boss = queries.FindNearestBossLikeEnemy(Mathf.Max(0.1f, settings.berserkCellBossDetectionRadius));
            if (boss != null)
            {
                int bossId = boss.GetInstanceID();
                berserkCellActiveBossId = bossId;
                if (berserkCellLastTriggeredBossId != bossId)
                {
                    berserkCellLastTriggeredBossId = bossId;
                    var biome = BiomeManager.Active;
                    string encounter = FinalBossArena.Instance != null ? "final." + SaveService.ActiveRunId
                        : biome != null ? "region." + biome.BiomeType + "." + biome.MonsterVisit.VisitId
                        : "actor." + bossId + "." + boss.SpawnGeneration;
                    if (CampaignRewardRules.TryUseEncounter(berserkEncounterKeys, encounter)
                        && SaveService.TryUseBerserkEncounter(encounter)) ActivateBerserkCellBuff();
                }
            }
            else
            {
                berserkCellActiveBossId = 0;
            }

            if (berserkCellModifierApplied && Time.time >= berserkCellExpireTime)
            {
                ClearBerserkCellBuff();
            }
        }

        public float GetFocusedNerveAttackBonus()
        {
            if (focusedNerveEnemyCount <= 1)
            {
                return Mathf.Max(0f, settings.focusedNerveHighAttackBonus);
            }

            if (focusedNerveEnemyCount <= 3)
            {
                return Mathf.Max(0f, settings.focusedNerveLowAttackBonus);
            }

            return 0f;
        }

        public void ActivateBerserkCellBuff()
        {
            if (!host.HasStatsOwner || host.Recipient == null)
            {
                return;
            }

            host.Recipient.RemoveModifiersFromSource(berserkCellModifierSource);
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
            berserkCellExpireTime = Time.time + Mathf.Max(0.1f, settings.berserkCellDuration);
            berserkCellModifierApplied = true;
        }

        public void ClearBerserkCellBuff()
        {
            if (host.HasStatsOwner && host.Recipient != null)
            {
                host.Recipient.RemoveModifiersFromSource(berserkCellModifierSource);
            }

            berserkCellExpireTime = float.NegativeInfinity;
            berserkCellModifierApplied = false;
        }

        public bool IsBerserkCellActive()
        {
            return berserkCellModifierApplied && Time.time < berserkCellExpireTime;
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

        internal void SyncEscapeVeinMovement(double now)
        {
            SetSimpleModifierState(host.Enabled && escapeVein.IsActive(now),
                ref escapeVeinModifierApplied, escapeVein,
                new CharacterStatModifier(CharacterStatType.MoveSpeed, EscapeVeinRuntime.MoveSpeedBonus,
                    CharacterStatModifierMode.Flat, escapeVein));
        }

        internal void RemoveEscapeVeinModifier()
        {
            SetSimpleModifierState(false, ref escapeVeinModifierApplied, escapeVein, default);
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
                new CharacterStatModifier(CharacterStatType.MoveSpeed, -Mathf.Max(0f, settings.exoskeletonMoveSpeedPenalty), CharacterStatModifierMode.Flat, exoskeletonModifierSource));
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
                ciliatedSole.Clear();
                RemoveCiliatedSoleModifier();
                elasticJoint.Clear();
                SyncElasticJointMovement(Time.timeAsDouble);
                escapeVein.Clear();
                SyncEscapeVeinMovement(Time.timeAsDouble);
                host.KillState.infectiousMucus.Clear();
                host.KillState.serumLeech.Clear();
                host.KillState.coldBloom.Clear();
                pressurePouch.Clear();
                landingPad.Clear();
                SetCornerNerveSpeed(false);
                SetBloodtrailSpeed(false);
                twinStep.Clear();
            }
            if (args.IsHealthCost || args.CurrentValue >= args.PreviousValue)
            {
                return;
            }

            if (!Mathf.Approximately(args.MaxValue, args.PreviousMaxValue))
            {
                return;
            }

            float damageTaken = Mathf.Max(0f, args.PreviousValue - args.CurrentValue);
            if (damageTaken <= 0f)
            {
                return;
            }

            ApplyFrenzyHormoneBuff();
        }
    }
}
