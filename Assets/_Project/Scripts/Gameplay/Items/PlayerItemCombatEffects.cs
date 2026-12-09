using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Necrocis
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(PlayerItemManager))]
    public partial class PlayerItemCombatEffects : MonoBehaviour, IBasicAttackReadModel, IBasicAttackItemEffects, IItemEffectLifecycle, IItemCompanionOwner, IItemKillActions
    {
        public const string DoubleCoreId = PlayerItemIds.DoubleCoreId;
        public const string TripleCoreId = PlayerItemIds.TripleCoreId;
        public const string HomingCellId = PlayerItemIds.HomingCellId;
        public const string HypertrophyCellId = PlayerItemIds.HypertrophyCellId;
        public const string RefluxOrganId = PlayerItemIds.RefluxOrganId;
        public const string PiercingMucusId = PlayerItemIds.PiercingMucusId;
        public const string LaryngealNerveId = PlayerItemIds.LaryngealNerveId;
        public const string BeamOrganId = PlayerItemIds.BeamOrganId;
        public const string SplitTissueId = PlayerItemIds.SplitTissueId;
        public const string ExplosiveBloodCellId = PlayerItemIds.ExplosiveBloodCellId;
        public const string AcidicRuptureId = PlayerItemIds.AcidicRuptureId;
        public const string CellProliferationId = PlayerItemIds.CellProliferationId;
        public const string PulseBulletId = PlayerItemIds.PulseBulletId;
        public const string VascularReflectionId = PlayerItemIds.VascularReflectionId;
        public const string ToxicMucosaId = PlayerItemIds.ToxicMucosaId;
        public const string FreezingNerveId = PlayerItemIds.FreezingNerveId;
        public const string HemorrhageOrganId = PlayerItemIds.HemorrhageOrganId;
        public const string OverheatedOrganId = PlayerItemIds.OverheatedOrganId;
        public const string MutantEyeId = PlayerItemIds.MutantEyeId;
        public const string OrganTentacleId = PlayerItemIds.OrganTentacleId;
        public const string RampageBloodFlowId = PlayerItemIds.RampageBloodFlowId;
        public const string MuscleSpasmId = PlayerItemIds.MuscleSpasmId;
        public const string UnstableCoreId = PlayerItemIds.UnstableCoreId;
        public const string BioResonanceId = PlayerItemIds.BioResonanceId;
        public const string BloodPressureBurstId = PlayerItemIds.BloodPressureBurstId;
        public const string VoidCellId = PlayerItemIds.VoidCellId;
        public const string ForbiddenGrowthId = PlayerItemIds.ForbiddenGrowthId;
        public const string OverclockNerveId = PlayerItemIds.OverclockNerveId;
        public const string BloodContractId = PlayerItemIds.BloodContractId;
        public const string HyperplasiaHeartId = PlayerItemIds.HyperplasiaHeartId;
        public const string DecayOrganId = PlayerItemIds.DecayOrganId;
        public const string RuptureMuscleId = PlayerItemIds.RuptureMuscleId;
        public const string ImperfectRegenerationId = PlayerItemIds.ImperfectRegenerationId;
        public const string SeveranceReflexId = PlayerItemIds.SeveranceReflexId;
        public const string BioGambleId = PlayerItemIds.BioGambleId;
        public const string ExoskeletonId = PlayerItemIds.ExoskeletonId;
        public const string PlateletMembraneId = PlayerItemIds.PlateletMembraneId;
        public const string RecoveryFactorId = PlayerItemIds.RecoveryFactorId;
        public const string ReflectiveSkinId = PlayerItemIds.ReflectiveSkinId;
        public const string BioBarrierId = PlayerItemIds.BioBarrierId;
        public const string SplitRegenerationId = PlayerItemIds.SplitRegenerationId;
        public const string InfectedHostId = PlayerItemIds.InfectedHostId;
        public const string SporeColonyId = PlayerItemIds.SporeColonyId;
        public const string BloodDroneId = PlayerItemIds.BloodDroneId;
        public const string GuardianOrganId = PlayerItemIds.GuardianOrganId;
        public const string TentacleColonyId = PlayerItemIds.TentacleColonyId;
        public const string ElectricNeuralNetworkId = PlayerItemIds.ElectricNeuralNetworkId;
        public const string InfectionTransferenceId = PlayerItemIds.InfectionTransferenceId;
        public const string MacrophageId = PlayerItemIds.MacrophageId;
        public const string GluttonousOrganId = PlayerItemIds.GluttonousOrganId;
        public const string HeartSniperId = PlayerItemIds.HeartSniperId;
        public const string BloodflowAccelerationId = PlayerItemIds.BloodflowAccelerationId;
        public const string FocusedNerveId = PlayerItemIds.FocusedNerveId;
        public const string ExecutionInstinctId = PlayerItemIds.ExecutionInstinctId;
        public const string BerserkCellId = PlayerItemIds.BerserkCellId;
        public const string UnstableCellId = PlayerItemIds.UnstableCellId;
        public const string GrotesqueGrowthId = PlayerItemIds.GrotesqueGrowthId;
        public const string MutationRampageId = PlayerItemIds.MutationRampageId;
        public const string ParasiticBombId = PlayerItemIds.ParasiticBombId;
        public const string FrenzyHormoneId = PlayerItemIds.FrenzyHormoneId;

        private const string ParasiticBombVisualPoolName = "PlayerItem.ParasiticBombVisual";
        private const string SporeBurstVisualPoolName = "PlayerItem.SporeBurstVisual";
        private const string GuardianBlockVisualPoolName = "PlayerItem.GuardianBlockVisual";
        private const string TentacleBindVisualPoolName = "PlayerItem.TentacleBindVisual";
        private const string LineVisualPoolName = "PlayerItem.LineVisual";
        private const string BloodDronePoolName = "PlayerItem.BloodDrone";
        private const string GuardianOrganPoolName = "PlayerItem.GuardianOrgan";
        private const string BloodDroneProjectilePoolName = "PlayerItem.BloodDroneProjectile";
        private const string BioSummonPoolName = "PlayerItem.BioSummon";
        private const string InfectedHostEffectPath = "ItemEffects/infected_host_effect";
        private const string SporeColonyEffectPath = "ItemEffects/spore_colony_effect";
        private const string BloodDroneEffectPath = "ItemEffects/blood_drone_effect";
        private const string GuardianOrganEffectPath = "ItemEffects/guardian_organ_effect";
        private const string TentacleColonyEffectPath = "ItemEffects/tentacle_colony_effect";
        private const string TentacleColonyConnectionEffectPath = "ItemEffects/tentacle_colony_connection_effect";
        private const string ElectricNeuralNetworkEffectPath = "ItemEffects/electric_neural_network_effect";
        private const string InfectionTransferenceEffectPath = "ItemEffects/infection_transference_effect";
        private const string ParasiticBombEffectPath = "ItemEffects/parasitic_bomb_effect";

        [Header("Multi Shot")]
        [SerializeField] private float doubleShotSpreadAngle = 7f;
        [SerializeField] private float tripleShotSpreadAngle = 11f;
        [SerializeField] private float doubleShotDamageMultiplier = 0.7f;
        [SerializeField] private float tripleShotDamageMultiplier = 0.5f;
        [SerializeField] private float backShotDamageMultiplier = 0.75f;

        [Header("Projectile Movement")]
        [SerializeField] private float homingTurnRate = 7f;
        [SerializeField] private float homingSearchRadius = 8f;
        [SerializeField] private float boomerangReturnDistance = 8f;
        [SerializeField] private float boomerangRepeatHitDamageMultiplier = 0.6f;
        [SerializeField, Min(1)] private int boomerangMaxHitsPerPass = 3;
        [Tooltip("Legacy serialized value. Piercing tiers now read MaxTargets from PiercingItemCatalog.")]
        [SerializeField, Min(1)] private int piercingHitCount = 3;
        [Tooltip("Legacy serialized value. Piercing tiers now read SubsequentDamageRatio from PiercingItemCatalog.")]
        [SerializeField] private float piercingSubsequentHitDamageMultiplier = 0.75f;
        [Tooltip("Legacy serialized value. WallReflectionCatalog controls wall reflection counts.")]
        [SerializeField, Min(1)] private int reflectionBounceCount = 3;

        [Header("Projectile Scale")]
        [SerializeField] private float hypertrophyScaleMultiplier = 1.45f;
        [SerializeField] private float hypertrophyRangeMultiplier = 1.25f;
        [SerializeField] private float pulseGrowEndScale = 2.6f;
        [SerializeField] private float pulseShrinkEndScale = 0.2f;

        [Header("On-Hit")]
        [Tooltip("Legacy serialized value. Split tiers now read ChildDamageRatio from SplitItemCatalog.")]
        [SerializeField] private float splitDamageMultiplier = 0.35f;
        [Tooltip("Legacy serialized value. Split child range uses SplitItemCatalog.ChildRangeRatio.")]
        [SerializeField] private float splitRangeMultiplier = 0.65f;
        [Tooltip("Legacy serialized value. Split side angle uses SplitItemCatalog.SideAngleDegrees.")]
        [SerializeField] private float splitAngle = 90f;
        [SerializeField] private float explosionRadius = 2f;
        [SerializeField] private float explosionDamageMultiplier = 1f;
        [SerializeField] private float explosiveBloodCellRangedDamageMultiplier = 0.7f;
        [Tooltip("Legacy serialized value. Acid stages read Duration from AcidItemCatalog.")]
        [SerializeField] private float acidDuration = 4f;
        [Tooltip("Legacy serialized value. Acid stages read TickInterval from AcidItemCatalog.")]
        [SerializeField] private float acidTickInterval = 1f;
        [Tooltip("Legacy serialized value. Acid stages read TickDamage from AcidItemCatalog.")]
        [SerializeField] private float acidTickDamage = 0.5f;
        [Tooltip("Legacy serialized value. The poison tiers use PoisonItemCatalog.")]
        [SerializeField] private float poisonDuration = 4f;
        [Tooltip("Legacy serialized value. The poison tiers use PoisonItemCatalog.")]
        [SerializeField] private float poisonTickInterval = 1f;
        [Tooltip("Legacy serialized value. The poison tiers use PoisonItemCatalog.")]
        [SerializeField] private float poisonTickDamageRatio = 0.15f;
        [Tooltip("Legacy serialized value. SlowItemCatalog defines enemy slows.")]
        [SerializeField] private float freezeSlowRatio = 0.3f;
        [Tooltip("Legacy serialized value. SlowItemCatalog defines enemy slows.")]
        [SerializeField] private float freezeDuration = 2f;
#pragma warning disable CS0414 // Unity and the baseline inspector read these legacy fields through serialization.
        [Tooltip("Legacy serialized value. BleedItemCatalog defines active tiers.")]
        [SerializeField] private float bleedDuration = 3.2f;
        [Tooltip("Legacy serialized value. BleedItemCatalog defines active tiers.")]
        [SerializeField] private float bleedTickInterval = 0.8f;
        [Tooltip("Legacy serialized value. BleedItemCatalog defines active tiers.")]
        [SerializeField] private float bleedTickDamageRatio = 0.15f;
#pragma warning restore CS0414

        [Header("Trigger Effects")]
        [SerializeField, Range(0f, 1f)] private float cellProliferationChance = 0.25f;
        [SerializeField] private float cellProliferationDamageMultiplier = 0.7f;

        [Header("Beam")]
        [SerializeField] private float beamRadius = 0.8f;
        [Tooltip("Legacy serialized value. Beam tiers now read DamageMultiplier from BeamItemCatalog.")]
        [SerializeField] private float beamDamageMultiplier = 0.8f;
        [SerializeField, Min(1)] private int beamHitBufferSize = 48;

        [Header("Special Items")]
        [SerializeField] private int overheatMaxStacks = 10;
        [SerializeField] private float overheatStackWindow = 1.4f;
        [SerializeField] private float overheatPerStackAttackSpeedBonus = 0.06f;
        [SerializeField] private float overheatExplosionRadius = 2.5f;
        [SerializeField] private float overheatExplosionDamageMultiplier = 1.5f;
        [SerializeField] private float overheatExplosionSelfDamage = 1f;
        [SerializeField] private float mutantEyeAccuracyPenaltyAngle = 20f;
        [SerializeField] private float mutantEyeFlatDamageBonus = 2.5f;
        [SerializeField] private float organTentacleAutoAttackInterval = 1.2f;
        [SerializeField] private float organTentacleAutoAttackRadius = 4.5f;
        [SerializeField] private float organTentacleAutoAttackDamageMultiplier = 0.3f;
        [SerializeField] private int organTentacleMaxTargets = 2;
        [SerializeField] private float organTentacleBaseAttackPenaltyMultiplier = 1f;
        [SerializeField] private float rampageMoveSecondsPerBonus = 8f;
        [SerializeField] private int rampageMaxAttackBonus = 3;
        [SerializeField] private float rampageIdleSecondsPerDecay = 4f;
        [SerializeField] private float muscleSpasmMeleeRangeMultiplier = 1.7f;
        [SerializeField] private float muscleSpasmAttackSpeedMultiplier = 0.8f;
        [SerializeField] private float unstableCoreMinAttackRatio = 0.7f;
        [SerializeField] private float unstableCoreMaxAttackRatio = 1.5f;
        [SerializeField] private float unstableCoreRerollInterval = 5f;
        [SerializeField] private float bioResonanceStackDamageBonus = 0.1f;
        [SerializeField] private int bioResonanceMaxStacks = 3;
        [SerializeField] private float bioResonanceStackWindow = 3f;
        [SerializeField, Range(0, 100)] private int bloodPressureLowHealthPercent = 50;
        [SerializeField, Min(0f)] private float bloodPressureLowSpeedBonus = .2f;
        [SerializeField, Range(0, 100)] private int bloodPressureCriticalHealthPercent = 25;
        [SerializeField, Min(0f)] private float bloodPressureCriticalSpeedBonus = .4f;
        [SerializeField] private float voidCellChance = 0.2f;
        [SerializeField] private float voidCellDamageMultiplier = 0.7f;
        [SerializeField] private float voidCellSpawnRadius = 2.2f;
        [SerializeField] private float forbiddenGrowthMaxHealthPenalty = 2f;
        [SerializeField] private float forbiddenGrowthFlatAttackBonus = 3f;
        [SerializeField] private float overclockNerveMaxHealthPenalty = 2f;
        [SerializeField] private float overclockNerveFlatMoveSpeedBonus = 2f;
        [SerializeField, Min(1)] private int bloodContractHitsPerPenalty = 4;
        [SerializeField, Min(1)] private int bloodContractExtraDamage = 1;
        [SerializeField, Min(1)] private int bloodContractKillsPerHeal = 20;
        [SerializeField] private float bloodContractHealthGainAmount = 1f;
        [SerializeField, Min(1)] private int bloodContractMaxHealthGainCount = 4;
        [SerializeField] private float hyperplasiaMissingHealthAttackBonusMax = 3f;
        [SerializeField] private float decayOrganSecondsPerAttackBonus = 90f;
        [SerializeField] private int decayOrganMaxAttackBonus = 6;
        [SerializeField] private float ruptureMuscleAttackBonusPerStack = 1f;
        [SerializeField] private float ruptureMuscleMovePenaltyPerStack = 0.15f;
        [SerializeField] private int ruptureMuscleMaxStacks = 3;
        [SerializeField] private float ruptureMuscleDecayDelay = 3f;
        [SerializeField] private float imperfectRegenMaxHealthPenalty = 2f;
        [SerializeField] private float imperfectRegenDelay = 2f;
        [SerializeField] private float imperfectRegenHealPerTrigger = 1f;
        [SerializeField] private float imperfectRegenCooldownDuration = 15f;
        [SerializeField] private float severanceReflexDuration = 3f;
        [SerializeField] private float severanceReflexFlatAttackBonus = 3f;
        [SerializeField] private float exoskeletonDamageReductionRatio = 0.25f;
        [SerializeField] private float exoskeletonMoveSpeedPenalty = 1.5f;
#pragma warning disable CS0414 // Retain legacy scene fields for baseline inspectors.
        [Tooltip("Legacy serialized value. See ShieldItemCatalog.")]
        [SerializeField] private float plateletMembraneInterval = 20f;
        [Tooltip("Legacy serialized value. See ShieldItemCatalog.")]
        [SerializeField] private float plateletMembraneShieldAmount = 1f;
        [Tooltip("Legacy serialized value. See RecoveryItemCatalog.")]
        [SerializeField] private float recoveryFactorInterval = 45f;
        [Tooltip("Legacy serialized value. See RecoveryItemCatalog.")]
        [SerializeField] private float recoveryFactorHealAmount = 1f;
#pragma warning restore CS0414
        [SerializeField] private float reflectiveSkinDamageRatio = 0.75f;
        [SerializeField] private float bioBarrierIdleSecondsPerStep = 0.5f;
        [SerializeField] private float bioBarrierReductionPerStep = 0.1f;
        [SerializeField] private float bioBarrierMaxReduction = 0.3f;
        [SerializeField] private float splitRegenerationReviveHealth = 4f;

        [Header("Bio Companions")]
        [SerializeField, Range(0f, 1f)] private float infectedHostChance = 0.15f;
        [SerializeField] private float infectedHostLifetime = 6f;
        [SerializeField] private float infectedHostDamageMultiplier = 0.3f;
        [SerializeField] private float infectedHostAttackInterval = 1f;
        [SerializeField] private float infectedHostAttackRadius = 1.25f;
        [SerializeField] private float infectedHostSearchRadius = 7f;
        [SerializeField, Min(1)] private int infectedHostMaxAllies = 2;
        [SerializeField] private float sporeSpawnInterval = 8f;
        [SerializeField] private float sporeLifetime = 6f;
        [SerializeField] private float sporeDamageMultiplier = 1f;
        [SerializeField] private float sporeSearchRadius = 8f;
        [SerializeField] private float sporeBurstRadius = 1.1f;
        [SerializeField] private float bloodDroneOrbitRadius = 1.4f;
        [SerializeField] private float bloodDroneFireInterval = 1f;
        [SerializeField] private float bloodDroneDamageMultiplier = 0.25f;
        [SerializeField] private float bloodDroneTargetRadius = 9f;
        [SerializeField] private float guardianOrganOrbitRadius = 1.2f;
        [SerializeField] private float guardianOrganBlockRadius = 0.9f;
        [SerializeField] private float guardianOrganCooldown = 4f;
        [SerializeField] private float tentacleBindInterval = 3f;
        [SerializeField] private float tentacleBindRadius = 5.5f;
        [SerializeField] private float tentacleBindDuration = 1.2f;
        [SerializeField] private float tentacleSlowRatio = 0.5f;
        [SerializeField] private float tentacleDamageMultiplier = 0.1f;
        [SerializeField, Min(1)] private int tentacleMaxTargets = 2;

        [Header("Kill Chain Items")]
        [SerializeField] private float electricChainDamage = 1f;
        [SerializeField] private float electricChainRadius = 6f;
        [SerializeField, Min(1)] private int electricChainMaxHits = 3;
        [SerializeField] private float electricChainCooldown = 5f;
        [SerializeField] private float infectionTransferRadius = 4.5f;
        [SerializeField, Min(1)] private int infectionTransferMaxTargets = 3;
        [SerializeField] private float infectionTransferDuration = 3f;
        [SerializeField] private float infectionTransferTickInterval = 1f;
        [SerializeField] private float infectionTransferTickDamage = 0.5f;
        [SerializeField] private float infectionTransferCooldown = 5f;
        [SerializeField] private float macrophageDuration = 5f;
        [SerializeField] private float macrophageAttackBonusPerStack = 0.75f;
        [SerializeField, Min(1)] private int macrophageMaxStacks = 3;
        [SerializeField] private float gluttonousOrganDuration = 3f;
        [SerializeField] private float gluttonousOrganMoveBonusPerStack = 0.5f;
        [SerializeField, Min(1)] private int gluttonousOrganMaxStacks = 4;

        [Header("Boss Fight Items")]
        [SerializeField] private float heartSniperHealthThreshold = 0.6f;
        [SerializeField] private float heartSniperDamageBonusRatio = 0.25f;
        [SerializeField] private float bloodflowAccelerationRadius = 9f;
        [SerializeField] private float bloodflowAccelerationAttackSpeedBonus = 0.25f;
        [SerializeField] private float focusedNerveRadius = 6f;
        [SerializeField] private float focusedNerveHighAttackBonus = 2.5f;
        [SerializeField] private float focusedNerveLowAttackBonus = 1.25f;
        [SerializeField] private float executionInstinctHealthThreshold = 0.3f;
        [SerializeField, Range(0f, 1f)] private float executionInstinctChance = 0.35f;
        [SerializeField] private float executionInstinctBossDamageMultiplier = 2f;
        [SerializeField] private float berserkCellDuration = 15f;
        [SerializeField] private float berserkCellAttackBonus = 0.5f;
        [SerializeField] private float berserkCellMoveBonus = 0.5f;
        [SerializeField] private float berserkCellAttackSpeedBonus = 0.25f;
        [SerializeField] private float berserkCellBossDetectionRadius = 18f;

        [Header("Mutation Chaos Items")]
        [SerializeField] private float unstableCellMinProjectileSpeedMultiplier = 0.5f;
        [SerializeField] private float unstableCellMaxProjectileSpeedMultiplier = 1.5f;
        [SerializeField] private float unstableCellSlowThreshold = 0.8f;
        [SerializeField] private float unstableCellSlowDamageMultiplier = 1.3f;
        [SerializeField] private float grotesqueGrowthInterval = 10f;
        [SerializeField] private float grotesqueGrowthSmallScale = 0.75f;
        [SerializeField] private float grotesqueGrowthLargeScale = 1.35f;
        [SerializeField] private float grotesqueGrowthSmallMoveBonus = 1f;
        [SerializeField] private float grotesqueGrowthLargeAttackBonus = 2f;
        [SerializeField] private float grotesqueGrowthLargeMovePenalty = 0.25f;
        [SerializeField] private float mutationRampageInterval = 15f;
        [SerializeField] private float mutationRampageDuration = 10f;
        [SerializeField, Range(0f, 1f)] private float mutationRampageBuffChance = 0.6f;
        [SerializeField] private float mutationRampageAttackBuff = 2f;
        [SerializeField] private float mutationRampageMoveBuff = 1.5f;
        [SerializeField] private float mutationRampageAttackSpeedBuff = 0.3f;
        [SerializeField] private float mutationRampageAttackDebuff = 0.5f;
        [SerializeField] private float mutationRampageMoveDebuff = 0.75f;
        [SerializeField] private float mutationRampageAttackSpeedDebuff = 0.25f;
        [SerializeField, Range(0f, 1f)] private float parasiticBombChance = 0.2f;
        [SerializeField] private float parasiticBombRadius = 4f;
        [SerializeField] private float parasiticBombDamageMultiplier = 1f;
        [SerializeField] private float frenzyHormoneDuration = 5f;
        [SerializeField] private float frenzyHormoneCooldown = 8f;
        [SerializeField] private float frenzyHormoneMinBonus = 0.5f;
        [SerializeField] private float frenzyHormoneMaxBonus = 1f;


        private readonly ItemKillEffectState killState = new ItemKillEffectState();
        private readonly FrozenFissureRuntime frozenFissure = new FrozenFissureRuntime();
        private readonly ClotDisruptorRuntime clotDisruptor = new ClotDisruptorRuntime();
        private readonly CompoundAntigenRuntime compoundAntigen = new CompoundAntigenRuntime();
        private AcidSealRuntime acidSeal;
        private NerveWickRuntime nerveWick;
        private readonly SlowCoagulumRuntime slowCoagulum = new SlowCoagulumRuntime();
        private PlayerItemManager itemManager;
        private PlayerController playerController;
        private PlayerStats playerStats;
        private SpriteRenderer unstableCoreOverlay;
        private PlayerShieldVisual shieldVisual;
        private SpriteRenderer playerVisualSpriteRenderer;
        private readonly List<SpriteRenderer> playerSpriteRendererBuffer = new List<SpriteRenderer>();
        private bool subscribedHealthEvents;
        private readonly List<EnemyController> tempEnemyTargets = new List<EnemyController>();
        private bool disablingForEmptyInventory;
        private static Material runtimeLineMaterial;
        private static readonly Func<GameObject> CreateLineVisualFunc = CreateLineVisualObject;
        public bool HasHomingCell => Ownership.HasHomingCell;
        public bool HasRefluxOrgan => Ownership.HasRefluxOrgan;
        public bool HasPiercingMucus => Ownership.HasPiercingMucus;
        public bool HasLaryngealNerve => Ownership.HasLaryngealNerve;
        public bool HasBeamOrgan => Ownership.HasBeamOrgan;
        public bool HasSplitTissue => Ownership.HasSplitTissue;
        public bool HasExplosiveBloodCell => Ownership.HasExplosiveBloodCell;
        public bool HasAcidicRupture => Ownership.HasAcidicRupture;
        public bool HasPulseBullet => Ownership.HasPulseBullet;
        public bool HasVascularReflection => Ownership.HasVascularReflection;
        public bool HasToxicMucosa => Ownership.HasToxicMucosa;
        public bool HasFreezingNerve => Ownership.HasFreezingNerve;
        public bool HasHemorrhageOrgan => Ownership.HasHemorrhageOrgan;
        public bool HasOverheatedOrgan => Ownership.HasOverheatedOrgan;
        public bool HasMutantEye => Ownership.HasMutantEye;
        public bool HasOrganTentacle => Ownership.HasOrganTentacle;
        public bool HasRampageBloodFlow => Ownership.HasRampageBloodFlow;
        public bool HasMuscleSpasm => Ownership.HasMuscleSpasm;
        public bool HasUnstableCore => Ownership.HasUnstableCore;
        public bool HasBioResonance => Ownership.HasBioResonance;
        public bool HasBloodPressureBurst => Ownership.HasBloodPressureBurst;
        public bool HasVoidCell => Ownership.HasVoidCell;
        public bool HasForbiddenGrowth => Ownership.HasForbiddenGrowth;
        public bool HasOverclockNerve => Ownership.HasOverclockNerve;
        public bool HasBloodContract => Ownership.HasBloodContract;
        public bool HasHyperplasiaHeart => Ownership.HasHyperplasiaHeart;
        public bool HasDecayOrgan => Ownership.HasDecayOrgan;
        public bool HasRuptureMuscle => Ownership.HasRuptureMuscle;
        public bool HasImperfectRegeneration => Ownership.HasImperfectRegeneration;
        public bool HasSeveranceReflex => Ownership.HasSeveranceReflex;
        public bool HasBioGamble => Ownership.HasBioGamble;
        public bool HasExoskeleton => Ownership.HasExoskeleton;
        public bool HasPlateletMembrane => Ownership.HasPlateletMembrane;
        public bool HasRecoveryFactor => Ownership.HasRecoveryFactor;
        public bool HasReflectiveSkin => Ownership.HasReflectiveSkin;
        public bool HasBioBarrier => Ownership.HasBioBarrier;
        public bool HasSplitRegeneration => Ownership.HasSplitRegeneration;
        public bool HasInfectedHost => Ownership.HasInfectedHost;
        public bool HasSporeColony => Ownership.HasSporeColony;
        public bool HasBloodDrone => Ownership.HasBloodDrone;
        public bool HasGuardianOrgan => Ownership.HasGuardianOrgan;
        public bool HasTentacleColony => Ownership.HasTentacleColony;
        public bool HasElectricNeuralNetwork => Ownership.HasElectricNeuralNetwork;
        public bool HasInfectionTransference => Ownership.HasInfectionTransference;
        public bool HasMacrophage => Ownership.HasMacrophage;
        public bool HasGluttonousOrgan => Ownership.HasGluttonousOrgan;
        public bool HasHeartSniper => Ownership.HasHeartSniper;
        public bool HasBloodflowAcceleration => Ownership.HasBloodflowAcceleration;
        public bool HasFocusedNerve => Ownership.HasFocusedNerve;
        public bool HasExecutionInstinct => Ownership.HasExecutionInstinct;
        public bool HasBerserkCell => Ownership.HasBerserkCell;
        public bool HasUnstableCell => Ownership.HasUnstableCell;
        public bool HasGrotesqueGrowth => Ownership.HasGrotesqueGrowth;
        public bool HasMutationRampage => Ownership.HasMutationRampage;
        public bool HasParasiticBomb => Ownership.HasParasiticBomb;
        public bool HasFrenzyHormone => Ownership.HasFrenzyHormone;
        public int BeamHitBufferSize => Attack.BeamHitBufferSize;
        public float BeamRadius => Attack.BeamRadius;
        public float BeamRadiusForScale(float scale) => Attack.BeamRadiusForScale(scale);
        public float BeamDamageMultiplier => Attack.BeamDamageMultiplier;
        public BeamAttackProfile CaptureBeamProfile() => Attack.CaptureBeamProfile();
        public float CellProliferationDamageMultiplier => Attack.CellProliferationDamageMultiplier;

        [SerializeField] private float rampageAttackBonusPerStack = 0.25f;

        [SerializeField] private float decayOrganAttackBonusPerStack = 0.5f;

        [SerializeField] private float frenzyHormoneAttackBonus = 2f;

        [SerializeField] private float frenzyHormoneMoveBonus = 1.5f;

        [SerializeField] private float frenzyHormoneAttackSpeedBonus = 0.3f;

        private void Awake()
        {
            itemManager = GetComponent<PlayerItemManager>();
            playerController = GetComponent<PlayerController>();
            playerStats = GetComponent<PlayerStats>();
            Timed.previousPosition = Timed.GetMovementAnchorPosition();
            Ownership.RebuildItemCache();
        }

        private void OnEnable()
        {
            Timed.recoveryRuntime.ResumeAt(Time.timeAsDouble);
            if (!runtimeBound) return;
            if (itemManager == null)
            {
                itemManager = GetComponent<PlayerItemManager>();
            }

            if (playerController == null)
            {
                playerController = GetComponent<PlayerController>();
            }

            if (playerStats == null)
            {
                playerStats = GetComponent<PlayerStats>();
            }

            TrySubscribeHealthEvents();

            if (itemManager == null)
            {
                return;
            }

            itemManager.ItemAcquired += Ownership.HandleItemAcquired;
            itemManager.ItemRemoved += Ownership.HandleItemRemoved;
            Ownership.RebuildItemCache();
            if (Timed.decayRuntime.Owned) Timed.decayRuntime.Observe(Time.timeAsDouble, CombatDeadline());
        }

        private void OnDisable()
        {
            frozenFissure.Clear();
            clotDisruptor.Clear();
            compoundAntigen.Clear();
            acidSeal?.Clear();
            nerveWick?.Clear();
            slowCoagulum.Clear();
            timed?.decayRuntime.Observe(Time.timeAsDouble, double.NegativeInfinity);
            TrackRampageWalking(false);
            TrackRuptureMovement(false);
            TrackCiliatedSoleMovement(false);
            TrackFrictionMucus(false);
            TrackAfterimageFiber(false);
            TrackElasticJointWalking(false);
            TrackEscapeVeinWalking(false);
            TrackPressurePouch(false);
            TrackLandingPad(false);
            TrackCornerNerveWalking(false);
            TrackBloodtrailWalking(false);
            TrackTwinStep(false);
            timed?.SyncElasticJointMovement(Time.timeAsDouble);
            timed?.RemoveEscapeVeinModifier();
            if (unstableCoreOverlay != null) unstableCoreOverlay.enabled = false;
            attack?.Acid.Clear();
            attack?.InvalidateSession();
            OverheatBurstVisual.ClearFor(this);
            ClearTentacleStrikes();
            attack?.Poison.Clear();
            attack?.Bleed.Clear();
            attack?.Slow.Clear();
            unchecked { killState.electricChainLifetimeVersion++; }
            if (itemManager != null)
            {
                itemManager.ItemAcquired -= Ownership.HandleItemAcquired;
                itemManager.ItemRemoved -= Ownership.HandleItemRemoved;
            }

            TryUnsubscribeHealthEvents();
            ClearPlateletMembraneOutline();
            Ownership.ClearPersistentStatModifiers();
            Attack.resonance.Clear();
            if (!disablingForEmptyInventory)
            {
                ClearBioCompanions();
            }

            disablingForEmptyInventory = false;
        }

        private bool runtimeBound;

        internal void BindRuntime(PlayerController owner, PlayerStats stats, PlayerItemManager manager)
        {
            TryUnsubscribeHealthEvents();
            if (itemManager != null)
            {
                itemManager.ItemAcquired -= Ownership.HandleItemAcquired;
                itemManager.ItemRemoved -= Ownership.HandleItemRemoved;
            }
            playerController = owner;
            playerStats = stats;
            itemManager = manager;
            runtimeBound = true;
            if (isActiveAndEnabled)
            {
                TrySubscribeHealthEvents();
                if (itemManager != null)
                {
                    itemManager.ItemAcquired += Ownership.HandleItemAcquired;
                    itemManager.ItemRemoved += Ownership.HandleItemRemoved;
                }
            }
            Timed.previousPosition = Timed.GetMovementAnchorPosition();
            Ownership.RebuildItemCache();
        }

        private double lastCombatInteractionTime = double.NegativeInfinity;

        public void NotifyCombatInteraction()
        {
            double now = Time.timeAsDouble;
            lastCombatInteractionTime = System.Math.Max(now, lastCombatInteractionTime);
            if (isActiveAndEnabled && timed?.decayRuntime.Owned == true)
                timed.decayRuntime.Observe(now, CombatDeadline());
        }

        private double CombatDeadline()
        {
            if (!isActiveAndEnabled || playerStats == null || playerStats.IsDead) return double.NegativeInfinity;
            bool nearby = false;
            foreach (var enemy in EnemyController.ActiveEnemyControllers)
            {
                if (enemy == null || enemy.IsDead) continue;
                Vector3 delta = enemy.transform.position - transform.position;
                delta.y = 0f;
                if (delta.sqrMagnitude > 196f) continue;
                if (enemy.IsEngagedWithPlayer) return double.PositiveInfinity;
                nearby = true;
            }
            return nearby ? lastCombatInteractionTime + 5d : double.NegativeInfinity;
        }

        private bool IsInCombat() => Time.timeScale > 0f && Time.timeAsDouble <= CombatDeadline();

        void IBasicAttackItemEffects.SettleRecoveryBeforeAttack()
        {
            if (Ownership.HasBloodPressureBurst || Ownership.hasImperfectRegenItem) SyncCombatRecovery();
        }

        internal void SyncCombatRecovery()
        {
            if (!isActiveAndEnabled || timed == null) return;
            if (timed.recoveryRuntime.Stage != null) AdvanceRecovery(IsInCombat());
            if (Ownership.hasImperfectRegenItem) timed.UpdateImperfectRegenState();
        }

        private void AdvanceRecovery(bool inCombat)
        {
            var recovery = Timed.recoveryRuntime;
            var stage = recovery.Stage;
            int cycles = recovery.Advance(Time.timeAsDouble, inCombat);
            for (int i = 0; i < cycles; i++)
            {
                if (recovery.Stage != stage || playerStats.IsDead || playerStats.CurrentHealth >= playerStats.MaxHealth) break;
                playerStats.Heal(stage.HealAmount, GetItemHealthEffectSource(stage.Id, "heal"));
            }
        }

        private void Update()
        {
            acidSeal?.SyncScene();
            double now = Time.timeAsDouble;
            double deadline = CombatDeadline();
            Timed.decayRuntime.Observe(now, deadline);
            AdvanceRecovery(Time.timeScale > 0f && now <= deadline);
            if (!Ownership.hasAnyCachedItems)
            {
                return;
            }

            if (Ownership.hasPersistentStatItems)
            {
                Timed.SyncPersistentStatModifiers();
            }

            if (Ownership.hasDefensiveUpdateItems)
            {
                Timed.UpdateDefensiveStates();
            }

            if (Ownership.hasMovementTrackingItems)
            {
                Timed.UpdateMovementIntensity();
            }

            if (Ownership.hasRuptureMuscleItem)
            {
                Timed.SyncRuptureMovement(Time.timeAsDouble);
            }

            if (ciliatedSoleMovementOwner != null)
                Timed.SyncCiliatedSoleMovement(now);
            if (elasticJointWalkingOwner != null)
                Timed.SyncElasticJointMovement(now);
            if (escapeVeinWalkingOwner != null)
                Timed.SyncEscapeVeinMovement(now);

            if (Ownership.hasImperfectRegenItem)
            {
                Timed.UpdateImperfectRegenState();
            }

            if (Ownership.hasOrganTentacleItem)
            {
                Attack.UpdateTentacleAutoAttack();
            }

            if (Ownership.hasBioCompanionUpdateItems)
            {
                Companions.UpdateBioCompanionItems();
            }

            if (Ownership.hasKillChainBuffItems)
            {
                UpdateKillChainBuffs();
            }

            if (Ownership.hasBossFightUpdateItems)
            {
                Timed.UpdateBossFightItemStates();
            }

            if (Ownership.hasMutationChaosItems)
            {
                Timed.UpdateMutationChaosItems();
            }

            if (Ownership.hasPlateletMembraneItem)
            {
                UpdatePlateletMembraneOutline();
            }
        }
        private void UpdateDefensiveStates()
            => Timed.UpdateDefensiveStates();
        public Vector3 ResolveBeamDirection(Vector3 direction, float range) => ResolveBeamDirection(transform.position, direction, range);
        public Vector3 ResolveBeamDirection(Vector3 origin, Vector3 direction, float range)
            => TryGetGuidedBeamDirection(origin, direction, range, out var aim) ? aim : direction;
        public bool TryGetGuidedBeamDirection(Vector3 origin, Vector3 direction, float range, out Vector3 aim)
            => Attack.TryGetGuidedBeamDirection(origin, direction, range, out aim);
        public ExplosionAttackProfile CaptureExplosionProfile(bool beam) => Attack.CaptureExplosionProfile(beam);
        public void ApplyBeamExplosion(Vector3 center, EnemyController primary, float sourceDamage) =>
            ItemExplosion.Apply(CaptureExplosionProfile(true), center, primary, sourceDamage, ~0, this);

        public int GetForwardProjectileCount()
            => Attack.GetForwardProjectileCount();
        public float GetSpreadAngleForCount(int projectileCount)
            => Attack.GetSpreadAngleForCount(projectileCount);
        public float GetForwardProjectileDamageMultiplier(int projectileCount)
            => Attack.GetForwardProjectileDamageMultiplier(projectileCount);
        public float GetBackShotDamageMultiplier()
            => Attack.GetBackShotDamageMultiplier();
        public bool RollCellProliferation()
            => Attack.RollCellProliferation();
        public float GetRangeMultiplier()
            => Attack.GetRangeMultiplier();
        public float GetScaleMultiplier()
            => Attack.GetScaleMultiplier();
        public int GetPiercingHitCount()
            => Attack.GetPiercingHitCount();
        public float GetPiercingHitDamageMultiplier(int previousHitCount)
            => Attack.GetPiercingHitDamageMultiplier(previousHitCount);
        public PiercingProjectileProfile CapturePiercingProfile()
            => Attack.CapturePiercingProfile();
        public SplitAttackProfile CaptureSplitProfile() => Attack.CaptureSplitProfile();
        public int GetReflectionBounceCount()
            => Attack.GetReflectionBounceCount();
        public float GetBoomerangReturnDistance()
            => Attack.GetBoomerangReturnDistance();
        public float GetBoomerangReturnDistance(float minimumReturnDistance)
            => Attack.GetBoomerangReturnDistance(minimumReturnDistance);
        public float GetBoomerangRepeatHitDamageMultiplier()
            => Attack.GetBoomerangRepeatHitDamageMultiplier();
        public int GetBoomerangMaxHitsPerPass()
            => Attack.GetBoomerangMaxHitsPerPass();
        public float GetHomingTurnRate()
            => Attack.GetHomingTurnRate();
        public float GetHomingSearchRadius()
            => Attack.GetHomingSearchRadius();
        public float GetPulseAmplitude()
            => Attack.GetPulseAmplitude();
        public float GetPulseFrequency()
            => Attack.GetPulseFrequency();
        public float GetSplitAngle()
            => Attack.GetSplitAngle();
        public float GetSplitDamageMultiplier()
            => Attack.GetSplitDamageMultiplier();
        public float GetSplitRangeMultiplier()
            => Attack.GetSplitRangeMultiplier();
        public float GetExplosionRadius()
            => Attack.GetExplosionRadius();
        public float GetExplosionDamageMultiplier()
            => Attack.GetExplosionDamageMultiplier();
        public float GetRangedBasicDamageMultiplier()
            => Attack.GetRangedBasicDamageMultiplier();
        public float GetAttackCooldownMultiplier(bool meleeAttack = false)
            => Attack.GetAttackCooldownMultiplier(meleeAttack);
        public float GetOutgoingBasicDamageMultiplier()
            => Attack.GetOutgoingBasicDamageMultiplier();
        public float GetOutgoingBasicDamageFlatBonus()
            => Attack.GetOutgoingBasicDamageFlatBonus();
        public BasicAttackDamage CaptureBasicDamage(float baseDamage, out float flatBonus)
            => CaptureBasicDamageAt(baseDamage, Time.timeAsDouble, out flatBonus);

        public BasicAttackDamage CaptureBasicDamageAt(float baseDamage, double attackTime, out float flatBonus)
        {
            SettleImperfectRegeneration();
            if (Timed.rupture.Owned) Timed.SyncRuptureMovement(Time.timeAsDouble);
            if (Timed.decayRuntime.Owned) Timed.decayRuntime.Observe(Time.timeAsDouble, CombatDeadline());
            return Attack.CaptureBasicDamage(baseDamage, attackTime, out flatBonus);
        }
        public float GetMeleeRangeMultiplier()
            => Attack.GetMeleeRangeMultiplier();
        public float GetAccuracyPenaltyAngle()
            => Attack.GetAccuracyPenaltyAngle();
        public float RollUnstableCoreDamageMultiplier()
            => GetUnstableCoreMultiplierAt(Time.timeAsDouble);
        public float GetUnstableCoreMultiplierAt(double attackTime) => Timed.unstableCore.At(attackTime);
        public float RollUnstableCellProjectileSpeedMultiplier(out float damageMultiplier)
            => Attack.RollUnstableCellProjectileSpeedMultiplier(out damageMultiplier);
        public void NotifyBasicAttackPerformed(float attackDamage, LayerMask mask, float range, Vector3 forwardDirection)
            => Attack.NotifyBasicAttackPerformed(attackDamage, mask, range, forwardDirection, Time.timeAsDouble);
        public void NotifyBasicAttackPerformedAt(float damage, LayerMask mask, float range, Vector3 direction, double attackTime)
            => Attack.NotifyBasicAttackPerformed(damage, mask, range, direction, attackTime);
        public float GetIncomingDamageMultiplier()
            => Timed.GetIncomingDamageMultiplier();
        public float ProcessIncomingDamage(float damageAmount)
            => Timed.ProcessIncomingDamage(damageAmount);
        internal float ProcessIncomingDamage(EnemyDamageRequest damage)
            => Timed.ProcessIncomingDamage(damage.Amount, damage.Kind == EnemyDamageKind.DirectCombat);
        internal ItemDamageReflection CaptureDamageReflection()
            => Timed.CaptureDamageReflection();
        public bool TryConsumeSplitRegeneration(float currentHealth, float maxHealth, out float reviveHealth)
            => Timed.TryConsumeSplitRegeneration(currentHealth, maxHealth, out reviveHealth);

        public void NotifyEnemyDefeatedByPlayer(EnemyController enemy, bool allowHostSpawn = true)
            => KillEffects.NotifyDefeated(enemy, allowHostSpawn);
        internal void NotifyResolvedEnemyDefeat(EnemyController enemy, bool allowHostSpawn, EnemyLogicalLife dualStatusLife)
            => KillEffects.NotifyDefeated(enemy, allowHostSpawn, dualStatusLife);
        public float ApplyPerTargetDamageModifiers(EnemyController enemy, float damage)
            => Attack.PrepareTargetHit(enemy, damage, true).Damage;
        public ItemTargetHit PrepareTargetHit(EnemyController enemy, float damage, bool canSwitch)
            => Attack.PrepareTargetHit(enemy, damage, canSwitch);
        public ItemTargetHit PrepareBasicTargetHit(EnemyController enemy, BasicAttackDamage damage, bool canSwitch)
            => Attack.PrepareTargetHit(enemy, damage, canSwitch);
        public void TryApplyPostDamageExecutionInstinct(EnemyController enemy, float appliedDamage, uint? expectedGeneration = null)
            => Attack.TryApplyPostDamageExecutionInstinct(enemy, appliedDamage, expectedGeneration);
        public bool HasItem(string itemId)
            => Ownership.HasItem(itemId);
        internal bool HasSteadyStep => isActiveAndEnabled && Ownership.HasCachedItem(PlayerItemIds.SteadyStepId);
        internal void NotifyEscapeVeinDamage()
        {
            if (!isActiveAndEnabled || playerStats == null || playerStats.IsDead
                || !Ownership.HasCachedItem(PlayerItemIds.EscapeVeinId)) return;
            double now = Time.timeAsDouble;
            if (!Timed.escapeVein.TryTrigger(now)) return;
            Timed.SyncEscapeVeinMovement(now);
            CombatVfx.PlayEscapeVein(transform.position);
        }
        public void ApplyCommonOnHitEffects(
            EnemyController enemy,
            float hitDamage,
            Vector3 hitPosition, uint? expectedGeneration = null, ItemHitOrigin origin = ItemHitOrigin.DirectAttack,
            DamageResult directHit = default, NerveWickHit wick = default)
            => Attack.ApplyCommonOnHitEffects(enemy, hitDamage, hitPosition, expectedGeneration, origin, directHit, wick);

        public AcidPuddle ApplyAcidOnDirectSkillHit(Vector3 hitPosition) => Attack.Acid.Spawn(hitPosition);
        AcidSealHit IBasicAttackItemEffects.PrepareAcidSealHit(EnemyController target)
        {
            if (!isActiveAndEnabled || playerStats == null || playerStats.IsDead
                || !Ownership.HasCachedItem(PlayerItemIds.AcidSealId)) return default;
            return (acidSeal ??= new AcidSealRuntime(this)).Prepare(target);
        }

        SlowCoagulumCast IBasicAttackItemEffects.BeginSlowCoagulumCast()
            => isActiveAndEnabled && playerStats != null && !playerStats.IsDead && Ownership.HasCachedItem(PlayerItemIds.SlowCoagulumId)
                ? slowCoagulum.BeginCast() : default;

        ClotDisruptorHit IProjectileItemEffects.PrepareClotDisruptorHit(EnemyController target, Vector3 towardSource)
        {
            if (!isActiveAndEnabled || playerStats == null || playerStats.IsDead
                || !Ownership.HasCachedItem(PlayerItemIds.ClotDisruptorId)) return default;
            return clotDisruptor.Prepare(target, towardSource, Time.timeAsDouble);
        }

        NerveWickHit IProjectileItemEffects.PrepareNerveWickHit(EnemyController target) => CaptureNerveWick().Prepare(target);

        private NerveWickRuntime.Cast CaptureNerveWick()
        {
            if (!isActiveAndEnabled || playerStats == null || playerStats.IsDead
                || !Ownership.HasCachedItem(PlayerItemIds.NerveWickId)) return default;
            return (nerveWick ??= new NerveWickRuntime(this)).Capture();
        }

        internal DirectSkillItemCast BeginDirectSkillItemCast()
        {
            if (!isActiveAndEnabled || playerStats == null || playerStats.IsDead) return default;
            return new DirectSkillItemCast(BeginFrozenFissureCast(),
                Ownership.HasCachedItem(PlayerItemIds.CompoundAntigenId) ? new CompoundAntigenCast(compoundAntigen) : null,
                CaptureNerveWick());
        }

        private FrozenFissureCast BeginFrozenFissureCast()
        {
            if (!Ownership.HasCachedItem(PlayerItemIds.FrozenFissureId)) return null;
            float attackPower = playerStats.AttackPower;
            return attackPower > 0f && float.IsFinite(attackPower)
                ? new FrozenFissureCast(frozenFissure, attackPower, GetItemHealthEffectSource(PlayerItemIds.FrozenFissureId, "fissure"))
                : null;
        }

        internal void ApplyDirectSkillItemEffects(EnemyController target, uint generation, float damage, Vector3 position,
            DamageResult hit, NerveWickHit wick)
        {
            Attack.Acid.Spawn(position);
            bool startedPoison = Attack.Poison.Apply(target, generation, damage, hit);
            Attack.Slow.Apply(target, generation, hit);
            Attack.Bleed.Apply(target, generation, damage, hit);
            wick.Resolve(hit, startedPoison);
        }
        internal void ClearItemStatusesForRestore()
        {
            frozenFissure.Clear();
            clotDisruptor.Clear();
            compoundAntigen.Clear();
            acidSeal?.Clear();
            nerveWick?.Clear();
            slowCoagulum.Clear();
            SettleCornerNerveWalking(false);
            SettleBloodtrailWalking(false);
            timed?.twinStep.ClearWindow();
            frictionMucus?.Clear();
            timed?.afterimageFiber.Clear();
            timed?.unstableCore.Clear();
            attack?.resonance.Clear();
            attack?.InvalidateSession();
            OverheatBurstVisual.ClearFor(this);
            ClearTentacleStrikes();
            attack?.Poison.Clear();
            attack?.Bleed.Clear();
            attack?.Slow.Clear();
        }
        internal void ClearAcidPuddles() => attack?.Acid.Clear();
        public void SpawnSplitProjectiles(Vector3 origin, Vector3 forwardDirection, float damage, LayerMask mask, float range)
            => Attack.SpawnSplitProjectiles(origin, forwardDirection, damage, mask, range);
        public void SpawnCapturedSplitProjectiles(Vector3 origin, Vector3 forwardDirection, float damage, LayerMask mask,
            float range, SplitAttackProfile profile)
            => Attack.SpawnCapturedSplitProjectiles(origin, forwardDirection, damage, mask, range, profile);

        public void TrySpawnMutantEyeSplitProjectiles(Vector3 origin, Vector3 forwardDirection, float damage, LayerMask mask, float range)
        {
            // Mutant Eye behavior changed: no split projectile spawning.
        }

        public void NotifyMutantEyeFireVisual(Vector3 origin, Vector3 direction, float penaltyAngle)
        {
            // Visual intentionally disabled.
        }

        public void NotifyMeleeAttackVisual(Vector3 center, Vector3 direction, float width, float depth)
        {
            // Visual intentionally disabled.
        }

        public void NotifyUnstableCoreRollVisual(float multiplier, Vector3 origin)
        {
            // Visual intentionally disabled. Unstable Core now uses player overlay tint.
        }
        private void SpawnChildProjectile(Vector3 origin, Vector3 direction, float damage, LayerMask mask, float range, Projectile.SpawnKind spawnKind, HealthEffectSource source)
            => Attack.SpawnChildProjectile(origin, direction, damage, mask, range, spawnKind, source);
        private void HandleItemAcquired(PlayerItemManager _, PlayerItemManager.AcquiredPlayerItem acquiredItem)
            => Ownership.HandleItemAcquired(_, acquiredItem);
        private void HandleItemRemoved(PlayerItemManager _, PlayerItemManager.AcquiredPlayerItem removedItem)
            => Ownership.HandleItemRemoved(_, removedItem);
        private void RebuildItemCache()
            => Ownership.RebuildItemCache();
        public void EnsureActiveForInventoryChange()
            => Ownership.EnsureActiveForInventoryChange();
        public void CapturePersistentItemState(SavedItemStateData target)
            => Timed.CapturePersistentItemState(target);
        public void RestorePersistentItemStates(IReadOnlyList<SavedItemStateData> savedItems)
            => Timed.RestorePersistentItemStates(savedItems, itemManager != null && itemManager.IsRestoringSavedItems);
        private bool HasCachedItem(string itemId)
            => Ownership.HasCachedItem(itemId);
        private void RefreshItemRuntimeFlags()
            => Ownership.RefreshItemRuntimeFlags();
        private void RefreshDerivedUpdateFlags()
            => Ownership.RefreshDerivedUpdateFlags();
        private void ResetInactiveItemRuntimeState()
            => Ownership.ResetInactiveItemRuntimeState();
        private void SleepIfInventoryEmpty()
            => Ownership.SleepIfInventoryEmpty();
        private void UpdateBioCompanionItems()
            => Companions.UpdateBioCompanionItems();

        private void TriggerElectricNeuralNetwork(EnemyController defeatedEnemy)
            => KillEffects.TriggerElectricNeuralNetwork(defeatedEnemy);



        private void TriggerInfectionTransference(EnemyController defeatedEnemy)
            => KillEffects.TriggerInfectionTransference(defeatedEnemy);

        private void TriggerMacrophageBuff()
            => KillEffects.TriggerMacrophageBuff();

        private void TriggerGluttonousOrganBuff()
            => KillEffects.TriggerGluttonousOrganBuff();

        private void TriggerParasiticBomb(EnemyController enemy)
            => KillEffects.TriggerParasiticBomb(enemy);

        private void UpdateKillChainBuffs()
            => KillEffects.UpdateKillChainBuffs();
        private void UpdateBossFightItemStates()
            => Timed.UpdateBossFightItemStates();
        private void UpdateMutationChaosItems()
            => Timed.UpdateMutationChaosItems();
        private void UpdateGrotesqueGrowthState()
            => Timed.UpdateGrotesqueGrowthState();
        private void ClearGrotesqueGrowthState()
            => Timed.ClearGrotesqueGrowthState();
        private void UpdateMutationRampageState()
            => Timed.UpdateMutationRampageState();
        private void ApplyRandomMutationRampageModifier()
            => Timed.ApplyRandomMutationRampageModifier();
        private void ClearMutationRampageState()
            => Timed.ClearMutationRampageState();
        private void UpdateFrenzyHormoneState()
            => Timed.UpdateFrenzyHormoneState();
        private void ApplyFrenzyHormoneBuff()
            => Timed.ApplyFrenzyHormoneBuff();
        private void ClearFrenzyHormoneState()
            => Timed.ClearFrenzyHormoneState();
        private void UpdateFocusedNerveScan()
            => Timed.UpdateFocusedNerveScan();
        private void UpdateBerserkCellState()
            => Timed.UpdateBerserkCellState();
        private float GetFocusedNerveAttackBonus()
            => Timed.GetFocusedNerveAttackBonus();
        private void ActivateBerserkCellBuff()
            => Timed.ActivateBerserkCellBuff();
        private void ClearBerserkCellBuff()
            => Timed.ClearBerserkCellBuff();
        private bool IsBerserkCellActive()
            => Timed.IsBerserkCellActive();

        private void ApplyKillChainStatBuff(object source, CharacterStatType statType, ref float appliedValue, float value)
            => KillEffects.ApplyKillChainStatBuff(source, statType, ref appliedValue, value);

        private void ClearKillChainStatBuff(object source, ref float appliedValue)
            => KillEffects.ClearKillChainStatBuff(source, ref appliedValue);

        private void SpawnElectricChainVisual(Vector3 start, Vector3 end)
        {
            SpawnLineVisual(
                "ElectricChainVisual",
                start + Vector3.up * 0.45f,
                end + Vector3.up * 0.45f,
                Color.white,
                Color.white,
                0.24f,
                0.18f,
                0.18f,
                ElectricNeuralNetworkEffectPath);
        }

        private void SpawnInfectionTransferVisual(Vector3 start, Vector3 end)
        {
            SpawnLineVisual(
                "InfectionTransferVisual",
                start + Vector3.up * 0.35f,
                end + Vector3.up * 0.35f,
                Color.white,
                Color.white,
                0.2f,
                0.14f,
                0.25f,
                InfectionTransferenceEffectPath);
        }

        private void SpawnParasiticBombVisual(Vector3 center, float radius)
        {
            SpawnPooledCircleVisual(
                ParasiticBombVisualPoolName,
                "ParasiticBombVisual",
                new Vector3(center.x, center.y + 1.35f, center.z),
                Mathf.Max(0.2f, radius * 2f),
                Color.white,
                1100,
                0.22f,
                TextureSpriteCache.LoadResourceSprite(ParasiticBombEffectPath));
        }

        private readonly List<OrganTentacleStrikeVisual> tentacleStrikes = new List<OrganTentacleStrikeVisual>(2);

        private void ClearTentacleStrikes()
        {
            for (int i = tentacleStrikes.Count - 1; i >= 0; i--)
                RuntimePool.Release(tentacleStrikes[i].gameObject);
        }

        private void SpawnLineVisual(
            string objectName,
            Vector3 start,
            Vector3 end,
            Color startColor,
            Color endColor,
            float startWidth,
            float endWidth,
            float duration,
            string textureResourcePath = null,
            int sortingOrder = 5230)
        {
            GameObject lineObject = RuntimePool.Acquire(LineVisualPoolName, CreateLineVisualFunc);
            if (lineObject == null)
            {
                return;
            }

            lineObject.name = objectName;
            LineRenderer line = GetOrAddLineRenderer(lineObject);
            if (line == null)
            {
                RuntimePool.Release(lineObject);
                return;
            }

            line.useWorldSpace = true;
            line.positionCount = 2;
            line.enabled = true;
            line.SetPosition(0, start);
            line.SetPosition(1, end);
            line.startWidth = Mathf.Max(0.01f, startWidth);
            line.endWidth = Mathf.Max(0.01f, endWidth);
            line.sharedMaterial = string.IsNullOrWhiteSpace(textureResourcePath)
                ? GetRuntimeLineMaterial()
                : TextureSpriteCache.GetResourceSpriteMaterial(textureResourcePath);
            line.textureMode = LineTextureMode.Stretch;
            line.alignment = LineAlignment.View;
            line.numCapVertices = 0;
            line.startColor = startColor;
            line.endColor = endColor;
            line.sortingOrder = sortingOrder;

            RuntimePool.EnsureAutoReturn(lineObject)?.Schedule(Mathf.Max(0.02f, duration));
        }
        private void UpdateSporeColony()
            => Companions.UpdateSporeColony();

        private void UpdateBloodDrone()
            => Companions.UpdateBloodDrone();

        private void ReleaseBloodDrone()
            => Companions.ReleaseBloodDrone();

        private void UpdateGuardianOrgan()
            => Companions.UpdateGuardianOrgan();

        private void ReleaseGuardianOrgan()
            => Companions.ReleaseGuardianOrgan();
        private void UpdateTentacleColony()
            => Companions.UpdateTentacleColony();
        private void TrySpawnInfectedHost(EnemyController defeatedEnemy)
            => Companions.TrySpawnInfectedHost(defeatedEnemy);
        private void SpawnSporeSummon()
            => Companions.SpawnSporeSummon();

        private void SpawnBioSummon(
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
            bool destroyOnAttack)
            => Companions.SpawnBioSummon(kind, position, sprite, attackSprites, visualScale, color, damage, lifetime, searchRadius, attackRadius, attackInterval, destroyOnAttack);
        private void ApplyTentacleBind()
            => Companions.ApplyTentacleBind();

        private void SpawnTentacleBindVisual(Vector3 targetPosition, float duration)
        {
            Vector3 anchorPosition = GetPlayerVisualCenter() + Vector3.up * 0.15f;

            SpawnPooledCircleVisual(
                TentacleBindVisualPoolName,
                "TentacleColonyBind",
                targetPosition + Vector3.up * 0.4f,
                1.45f,
                Color.white,
                5225,
                duration,
                TextureSpriteCache.LoadResourceSprite(TentacleColonyEffectPath));

            SpawnLineVisual(
                "TentacleColonyLine",
                anchorPosition,
                targetPosition + Vector3.up * 0.35f,
                Color.white,
                Color.white,
                0.32f,
                0.2f,
                duration,
                TentacleColonyConnectionEffectPath,
                4900);

        }

        private void CleanupBioSummonList()
            => Companions.CleanupBioSummonList();

        private int CountBioSummons(PlayerBioSummon.SummonKind kind)
            => Companions.CountBioSummons(kind);

        private void ClearBioCompanions()
            => Companions.ClearBioCompanions();
        private bool CanInfectEnemy(EnemyController enemy)
            => Queries.CanInfectEnemy(enemy);
        private float GetCompanionBaseDamage()
            => Queries.GetCompanionBaseDamage();
        private EnemyController FindClosestEnemy(Vector3 center, float radius, List<EnemyController> excluded = null)
            => Queries.FindClosestEnemy(center, radius, excluded);
        private int CountEnemiesWithinRadius(Vector3 center, float radius)
            => Queries.CountEnemiesWithinRadius(center, radius);
        private bool IsBossOrEliteWithinRadius(float radius)
            => Queries.IsBossOrEliteWithinRadius(radius);
        private EnemyController FindNearestBossLikeEnemy(float radius)
            => Queries.FindNearestBossLikeEnemy(radius);
        private bool IsEnemyAboveHealthRatio(EnemyController enemy, float ratio)
            => Queries.IsEnemyAboveHealthRatio(enemy, ratio);
        private bool IsEnemyBelowHealthRatio(EnemyController enemy, float ratio)
            => Queries.IsEnemyBelowHealthRatio(enemy, ratio);
        private float GetEnemyCurrentHealth(EnemyController enemy)
            => Queries.GetEnemyCurrentHealth(enemy);
        private bool IsEnemyTargetable(EnemyController enemy)
            => Queries.IsEnemyTargetable(enemy);
        private bool IsBossLikeEnemy(EnemyController enemy)
            => Queries.IsBossLikeEnemy(enemy);
        private Sprite FindEnemySprite(EnemyController enemy)
            => Queries.FindEnemySprite(enemy);
        private Sprite[] FindEnemyAttackSprites(EnemyController enemy)
            => Queries.FindEnemyAttackSprites(enemy);

        private static Material GetRuntimeLineMaterial()
        {
            if (runtimeLineMaterial != null)
            {
                return runtimeLineMaterial;
            }

            Shader shader = Shader.Find("Sprites/Default");
            runtimeLineMaterial = new Material(shader != null ? shader : Shader.Find("Universal Render Pipeline/Unlit"))
            {
                name = "Runtime_TentacleColonyLine"
            };
            return runtimeLineMaterial;
        }

        internal static void SpawnPooledCircleVisual(
            string poolName,
            string objectName,
            Vector3 position,
            float scale,
            Color color,
            int sortingOrder,
            float duration,
            Sprite effectSprite = null)
            => ItemEffectVisuals.SpawnPooledCircleVisual(poolName, objectName, position, scale, color, sortingOrder, duration, effectSprite);



        private static GameObject CreateLineVisualObject()
        {
            GameObject obj = new GameObject("PlayerItemLineVisual");
            LineRenderer line = obj.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.positionCount = 2;
            line.sharedMaterial = GetRuntimeLineMaterial();
            return obj;
        }









        private void ReleaseBioSummon(PlayerBioSummon summon)
            => Companions.ReleaseBioSummon(summon);

        private static SpriteRenderer GetOrAddSpriteRenderer(GameObject obj)
            => ItemEffectVisuals.GetOrAddSpriteRenderer(obj);

        private static LineRenderer GetOrAddLineRenderer(GameObject obj)
        {
            if (obj == null)
            {
                return null;
            }

            LineRenderer line = obj.GetComponent<LineRenderer>();
            if (line == null)
            {
                line = obj.AddComponent<LineRenderer>();
            }

            return line;
        }
        private Vector3 FindEnemyVisualScale(EnemyController enemy, Vector3 fallback)
            => Queries.FindEnemyVisualScale(enemy, fallback);
        private Vector3 ResolveGroundSpawnPosition(Vector3 desiredPosition, float heightOffset)
            => Queries.ResolveGroundSpawnPosition(desiredPosition, heightOffset);
        private PlayerProjectilePool ResolvePool()
            => Queries.ResolvePool();
        private EnemyStatusEffectController EnsureStatusController(EnemyController enemy)
            => Queries.EnsureStatusController(enemy);
        private Vector3 GetMovementAnchorPosition()
            => Timed.GetMovementAnchorPosition();
        private void UpdateMovementIntensity()
            => Timed.UpdateMovementIntensity();
        private Coroutine walkingSteps;
        private bool trackRampageWalking;
        private PlayerController elasticJointWalkingOwner;
        private PlayerController escapeVeinWalkingOwner;
        private PlayerController cornerNerveWalkingOwner;
        private CornerNerveWall cornerNerveWall;
        private bool cornerNervePresented;
        private static readonly WaitForFixedUpdate AfterMovement = new WaitForFixedUpdate();

        private PlayerController ruptureMovementOwner;
        private PlayerController ciliatedSoleMovementOwner;
        private PlayerController frictionMucusOwner;
        private FrictionMucusField frictionMucus;
        private PlayerController pressurePouchOwner;
        private PlayerController landingPadOwner;

        void IItemCombatHost.TrackLandingPad(bool owned) => TrackLandingPad(owned);

        private void TrackLandingPad(bool owned)
        {
            var next = owned && isActiveAndEnabled ? playerController : null;
            if (ReferenceEquals(next, landingPadOwner)) return;
            if (landingPadOwner != null) landingPadOwner.TerrainTraversalCompleted -= ArmLandingPad;
            landingPadOwner = next;
            if (next != null) next.TerrainTraversalCompleted += ArmLandingPad;
        }

        private void ArmLandingPad(double now)
        {
            if (landingPadOwner != null && !landingPadOwner.IsDead && Timed.landingPad.CompleteTraversal(now))
                CombatVfx.PlayLandingPad(landingPadOwner.MotorPosition, false);
        }

        void IItemCombatHost.TrackPressurePouch(bool owned) => TrackPressurePouch(owned);

        private void TrackPressurePouch(bool owned)
        {
            var next = owned && isActiveAndEnabled ? playerController : null;
            if (ReferenceEquals(next, pressurePouchOwner)) return;
            if (pressurePouchOwner != null) pressurePouchOwner.OrdinaryDashCompleted -= ReleasePressurePouch;
            pressurePouchOwner = next;
            if (next != null) next.OrdinaryDashCompleted += ReleasePressurePouch;
        }

        private void ReleasePressurePouch(double now) => Timed.pressurePouch.CompleteDash(pressurePouchOwner, now);

        void IItemCombatHost.TrackFrictionMucus(bool owned) => TrackFrictionMucus(owned);

        private void TrackFrictionMucus(bool owned)
        {
            var next = owned && isActiveAndEnabled ? playerController : null;
            if (ReferenceEquals(next, frictionMucusOwner)) return;
            if (frictionMucusOwner != null)
                frictionMucusOwner.OrdinaryDashStarted -= PlaceFrictionMucus;
            frictionMucusOwner = next;
            if (next != null)
                next.OrdinaryDashStarted += PlaceFrictionMucus;
            frictionMucus?.Clear();
        }

        private void PlaceFrictionMucus(Vector3 origin, double now)
        {
            frictionMucus?.Clear();
            if (frictionMucusOwner == null || frictionMucusOwner.IsDead) return;
            frictionMucus ??= new FrictionMucusField();
            frictionMucus.Place(origin, now);
        }

        void IItemCombatHost.TrackCiliatedSoleMovement(bool owned) => TrackCiliatedSoleMovement(owned);

        private void TrackCiliatedSoleMovement(bool owned)
        {
            var next = owned && isActiveAndEnabled ? playerController : null;
            if (ReferenceEquals(next, ciliatedSoleMovementOwner)) return;
            if (ciliatedSoleMovementOwner != null)
            {
                ciliatedSoleMovementOwner.OrdinaryDashCompleted -= Timed.OnOrdinaryDashCompleted;
                ciliatedSoleMovementOwner.BeforeWalkingStep -= Timed.SyncCiliatedSoleMovement;
            }
            ciliatedSoleMovementOwner = next;
            if (next == null) return;
            next.OrdinaryDashCompleted += Timed.OnOrdinaryDashCompleted;
            next.BeforeWalkingStep += Timed.SyncCiliatedSoleMovement;
        }
        void IItemCombatHost.TrackRuptureMovement(bool owned) => TrackRuptureMovement(owned);
        private void TrackRuptureMovement(bool owned)
        {
            var next = owned && isActiveAndEnabled ? playerController : null;
            if (ReferenceEquals(next, ruptureMovementOwner)) return;
            if (ruptureMovementOwner != null) ruptureMovementOwner.BeforeWalkingStep -= Timed.SyncRuptureMovement;
            ruptureMovementOwner = next;
            if (next != null) next.BeforeWalkingStep += Timed.SyncRuptureMovement;
        }

        void IItemCombatHost.TrackRampageWalking(bool owned) => TrackRampageWalking(owned);
        private void TrackRampageWalking(bool owned)
        {
            trackRampageWalking = owned && isActiveAndEnabled;
            TrackWalkingSteps();
        }

        void IItemCombatHost.TrackElasticJointWalking(bool owned) => TrackElasticJointWalking(owned);
        private void TrackElasticJointWalking(bool owned)
        {
            var next = owned && isActiveAndEnabled ? playerController : null;
            if (ReferenceEquals(next, elasticJointWalkingOwner)) return;
            if (elasticJointWalkingOwner != null)
            {
                elasticJointWalkingOwner.BeforeWalkingStep -= Timed.SyncElasticJointMovement;
                Timed.elasticJoint.BreakWalk();
            }
            elasticJointWalkingOwner = next;
            if (next != null) next.BeforeWalkingStep += Timed.SyncElasticJointMovement;
            TrackWalkingSteps();
        }

        void IItemCombatHost.TrackEscapeVeinWalking(bool owned) => TrackEscapeVeinWalking(owned);
        private void TrackEscapeVeinWalking(bool owned)
        {
            var next = owned && isActiveAndEnabled ? playerController : null;
            if (ReferenceEquals(next, escapeVeinWalkingOwner)) return;
            if (escapeVeinWalkingOwner != null) escapeVeinWalkingOwner.BeforeWalkingStep -= Timed.SyncEscapeVeinMovement;
            escapeVeinWalkingOwner = next;
            if (next != null) next.BeforeWalkingStep += Timed.SyncEscapeVeinMovement;
        }

        private void TrackWalkingSteps()
        {
            if (trackRampageWalking || elasticJointWalkingOwner != null || cornerNerveWalkingOwner != null
                || bloodtrailWalkingOwner != null || twinStepOwner != null)
            {
                if (walkingSteps == null) walkingSteps = StartCoroutine(ObserveWalkingSteps());
            }
            else if (walkingSteps != null)
            {
                StopCoroutine(walkingSteps);
                walkingSteps = null;
            }
        }

        private System.Collections.IEnumerator ObserveWalkingSteps()
        {
            double lastStep = Time.fixedTimeAsDouble;
            int previousScene = SceneManager.GetActiveScene().handle;
            int previousContinuity = playerController != null ? playerController.WalkingContinuityVersion : 0;
            while (true)
            {
                yield return AfterMovement;
                double now = Time.fixedTimeAsDouble;
                if (now <= lastStep) continue;
                lastStep = now;
                if (playerController == null || playerController.IsDead || Time.timeScale <= 0) continue;
                // FixedUpdate movement and the collision solver have finished; Update attacks read this step.
                bool walked = playerController.WalkedThisPhysicsStep;
                if (trackRampageWalking)
                    Timed.rampage.Advance(walked, Time.fixedDeltaTime,
                        rampageMoveSecondsPerBonus, rampageIdleSecondsPerDecay, rampageMaxAttackBonus);
                if (cornerNerveWalkingOwner != null) SettleCornerNerveWalking(walked);
                if (bloodtrailWalkingOwner != null) SettleBloodtrailWalking(walked);
                if (walked && twinStepOwner != null) ObserveTwinStep(now);
                if (elasticJointWalkingOwner == null) continue;
                int scene = SceneManager.GetActiveScene().handle;
                int continuity = playerController.WalkingContinuityVersion;
                if (scene != previousScene || continuity != previousContinuity)
                    Timed.elasticJoint.BreakWalk();
                previousScene = scene;
                previousContinuity = continuity;
                if (Timed.elasticJoint.ObserveStep(walked ? playerController.AcceptedWalkDirection : Vector3.zero,
                    Time.fixedDeltaTime, now))
                {
                    Timed.SyncElasticJointMovement(now);
                    CombatVfx.PlayElasticJoint(playerController.transform.position, playerController.AcceptedWalkDirection);
                }
            }
        }
        private void UpdateTentacleAutoAttack()
            => Attack.UpdateTentacleAutoAttack();
        internal void SettleImperfectRegeneration()
        {
            if (isActiveAndEnabled && timed != null && Ownership.hasImperfectRegenItem)
                timed.UpdateImperfectRegenState();
        }
        private void SyncPersistentStatModifiers()
            => Timed.SyncPersistentStatModifiers();
        private void SetSimpleModifierState(
            bool shouldApply,
            ref bool appliedFlag,
            object source,
            CharacterStatModifier modifier)
            => Timed.SetSimpleModifierState(shouldApply, ref appliedFlag, source, modifier);
        private void ClearPersistentStatModifiers()
            => Ownership.ClearPersistentStatModifiers();

        private void TrySubscribeHealthEvents()
        {
            if (subscribedHealthEvents || playerStats == null || playerStats.RuntimeStats == null)
            {
                return;
            }

            playerStats.RuntimeStats.NonlethalDamageTaken += Timed.OnNonlethalDamageTaken;
            playerStats.HealthChanged += HandlePlayerHealthChanged;
            subscribedHealthEvents = true;
        }

        private void TryUnsubscribeHealthEvents()
        {
            if (!subscribedHealthEvents || playerStats == null)
            {
                return;
            }

            playerStats.RuntimeStats.NonlethalDamageTaken -= Timed.OnNonlethalDamageTaken;
            playerStats.HealthChanged -= HandlePlayerHealthChanged;
            subscribedHealthEvents = false;
        }
        private void HandlePlayerHealthChanged(CharacterStats stats, CharacterHealthChangedEventArgs args)
        {
            if (stats.IsDead)
            {
                frozenFissure.Clear();
                clotDisruptor.Clear();
                compoundAntigen.Clear();
                acidSeal?.Clear();
                nerveWick?.Clear();
                slowCoagulum.Clear();
            }
            Timed.HandlePlayerHealthChanged(stats, args);
        }
        private void TriggerOverheatExplosion(float attackDamage)
            => Attack.TriggerOverheatExplosion(attackDamage);

        private void LateUpdate()
        {
            if (playerController != null && playerController.IsDead) frictionMucus?.Clear();
            else frictionMucus?.Update(Time.timeAsDouble);
            UpdateAfterimageFiber();
            if (Ownership.hasUnstableCoreItem) UpdateUnstableCoreOverlay();
        }

        private void UpdateUnstableCoreOverlay()
        {
            EnsureUnstableCoreOverlay();
            if (unstableCoreOverlay == null)
            {
                return;
            }

            unstableCoreOverlay.enabled = true;
            if (playerVisualSpriteRenderer == null)
            {
                playerVisualSpriteRenderer = FindPlayerSpriteRenderer();
            }

            if (playerVisualSpriteRenderer != null)
            {
                unstableCoreOverlay.sprite = playerVisualSpriteRenderer.sprite;
                unstableCoreOverlay.flipX = playerVisualSpriteRenderer.flipX;
                unstableCoreOverlay.flipY = playerVisualSpriteRenderer.flipY;
                unstableCoreOverlay.sortingLayerID = playerVisualSpriteRenderer.sortingLayerID;
                unstableCoreOverlay.sortingOrder = playerVisualSpriteRenderer.sortingOrder + 2;
            }

            float multiplier = GetUnstableCoreMultiplierAt(Time.timeAsDouble);
            float minMultiplier = Mathf.Max(0f, unstableCoreMinAttackRatio);
            float maxMultiplier = Mathf.Max(minMultiplier, unstableCoreMaxAttackRatio);
            float lowToHigh = Mathf.InverseLerp(
                minMultiplier,
                maxMultiplier,
                multiplier);
            Color lowColor = new Color(0.38f, 0.78f, 1f, 0.88f);
            Color highColor = new Color(1f, 0.22f, 0.2f, 0.88f);
            unstableCoreOverlay.color = Color.Lerp(lowColor, highColor, lowToHigh);
            unstableCoreOverlay.transform.localScale = Vector3.one * 1.12f;
        }

        private void UpdatePlateletMembraneOutline()
        {
            var shield = Timed.shieldRuntime;
            if (!isActiveAndEnabled || shield.Shield <= 0f)
            {
                ClearPlateletMembraneOutline();
                return;
            }
            var body = FindPlayerSpriteRenderer();
            if (body == null || body.sprite == null) { ClearPlateletMembraneOutline(); return; }
            if (shieldVisual == null) shieldVisual = PlayerShieldVisual.Create(body);
            shieldVisual.Show(body, shield.Shield / shield.Stage.Capacity, Time.time);
        }

        private void ClearPlateletMembraneOutline()
        {
            if (shieldVisual != null) shieldVisual.Hide();
        }

        private void EnsureUnstableCoreOverlay()
        {
            if (unstableCoreOverlay != null)
            {
                return;
            }

            SpriteRenderer sourceRenderer = FindPlayerSpriteRenderer();
            if (sourceRenderer == null)
            {
                return;
            }
            playerVisualSpriteRenderer = sourceRenderer;

            Transform existing = sourceRenderer.transform.Find("UnstableCoreOverlay");
            if (existing != null)
            {
                unstableCoreOverlay = existing.GetComponent<SpriteRenderer>();
            }

            if (unstableCoreOverlay == null)
            {
                GameObject overlayObject = new GameObject("UnstableCoreOverlay");
                overlayObject.transform.SetParent(sourceRenderer.transform, false);
                overlayObject.transform.localPosition = Vector3.zero;
                overlayObject.transform.localRotation = Quaternion.identity;
                overlayObject.transform.localScale = Vector3.one;
                unstableCoreOverlay = overlayObject.AddComponent<SpriteRenderer>();
            }

            unstableCoreOverlay.sprite = sourceRenderer.sprite;
            unstableCoreOverlay.sortingLayerID = sourceRenderer.sortingLayerID;
            unstableCoreOverlay.sortingOrder = sourceRenderer.sortingOrder + 2;
            unstableCoreOverlay.enabled = false;
        }

        private SpriteRenderer FindPlayerSpriteRenderer()
        {
            if (playerVisualSpriteRenderer != null)
            {
                return playerVisualSpriteRenderer;
            }

            playerSpriteRendererBuffer.Clear();
            GetComponentsInChildren(true, playerSpriteRendererBuffer);
            for (int i = 0; i < playerSpriteRendererBuffer.Count; i++)
            {
                SpriteRenderer renderer = playerSpriteRendererBuffer[i];
                if (renderer == null)
                {
                    continue;
                }

                string objectName = renderer.gameObject.name;
                if (objectName.Contains("Overlay") || objectName.Contains("Outline"))
                {
                    continue;
                }

                playerVisualSpriteRenderer = renderer;
                return playerVisualSpriteRenderer;
            }

            return null;
        }

        private void SpawnOverheatExplosionVisual()
        {
            var center = transform.position;
            var biome = BiomeManager.Active;
            center.y = (biome != null ? biome.GetGroundHeight(center) : GetPlayerVisualCenter().y) + .08f;
            OverheatBurstVisual.Play(this, center, Mathf.Max(.1f, overheatExplosionRadius));
        }

        private Vector3 GetPlayerVisualCenter()
        {
            SpriteRenderer renderer = FindPlayerSpriteRenderer();
            if (renderer != null && renderer.sprite != null)
            {
                return renderer.bounds.center;
            }

            return transform.position + Vector3.up * 0.6f;
        }








    }
}
