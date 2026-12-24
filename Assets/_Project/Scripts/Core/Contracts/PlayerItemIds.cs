using System;
using System.Collections.Generic;

namespace Necrocis
{
    public static class PlayerItemIds
    {
        public const string DoubleCoreId = "double_core";
        public const string TripleCoreId = "triple_core";
        public const string HomingCellId = "homing_cell";
        public const string HypertrophyCellId = "hypertrophy_cell";
        public const string RefluxOrganId = "reflux_organ";
        public const string PiercingMucusId = "piercing_mucus";
        public const string LaryngealNerveId = "laryngeal_nerve";
        public const string BeamOrganId = "beam_organ";
        public const string SplitTissueId = "split_tissue";
        public const string ExplosiveBloodCellId = "explosive_blood_cell";
        public const string AcidicRuptureId = "acidic_rupture";
        public const string CellProliferationId = "cell_proliferation";
        public const string PulseBulletId = "pulse_bullet";
        public const string VascularReflectionId = "vascular_reflection";
        public const string ToxicMucosaId = "toxic_mucosa";
        public const string FreezingNerveId = "freezing_nerve";
        public const string HemorrhageOrganId = "hemorrhage_organ";
        public const string OverheatedOrganId = "overheated_organ";
        public const string MutantEyeId = "mutant_eye";
        public const string OrganTentacleId = "organ_tentacle";
        public const string RampageBloodFlowId = "rampage_bloodflow";
        public const string MuscleSpasmId = "muscle_spasm";
        public const string UnstableCoreId = "unstable_core";
        public const string BioResonanceId = "bio_resonance";
        public const string BloodPressureBurstId = "blood_pressure_burst";
        public const string VoidCellId = "void_cell";
        public const string ForbiddenGrowthId = "forbidden_growth";
        public const string OverclockNerveId = "overclock_nerve";
        public const string BloodContractId = "blood_contract";
        public const string HyperplasiaHeartId = "hyperplasia_heart";
        public const string DecayOrganId = "decay_organ";
        public const string RuptureMuscleId = "rupture_muscle";
        public const string ImperfectRegenerationId = "imperfect_regeneration";
        public const string SeveranceReflexId = "severance_reflex";
        public const string BioGambleId = "bio_gamble";
        public const string CiliatedSoleId = "ciliated_sole";
        public const string FrictionMucusId = "friction_mucus";
        public const string AfterimageFiberId = "afterimage_fiber";
        public const string ElasticJointId = "elastic_joint";
        public const string PressurePouchId = "pressure_pouch";
        public const string TwinStepId = "twin_step";
        public const string FrozenFissureId = "frozen_fissure";
        public const string BloodtrailReceptorId = "bloodtrail_receptor";
        public const string ClotDisruptorId = "clot_disruptor";
        public const string CompoundAntigenId = "compound_antigen";
        public const string NerveWickId = "nerve_wick";
        public const string SlowCoagulumId = "slow_coagulum";
        public const string SerumLeechId = "serum_leech";
        public const string ColdBloomId = "cold_bloom";
        public const string ExoskeletonId = "exoskeleton";
        public const string PlateletMembraneId = "platelet_membrane";
        public const string RecoveryFactorId = "recovery_factor";
        public const string ReflectiveSkinId = "reflective_skin";
        public const string BioBarrierId = "bio_barrier";
        public const string SplitRegenerationId = "split_regeneration";
        public const string InfectedHostId = "infected_host";
        public const string SporeColonyId = "spore_colony";
        public const string BloodDroneId = "blood_drone";
        public const string GuardianOrganId = "guardian_organ";
        public const string TentacleColonyId = "tentacle_colony";
        public const string ElectricNeuralNetworkId = "electric_neural_network";
        public const string InfectionTransferenceId = "infection_transference";
        public const string MacrophageId = "macrophage";
        public const string GluttonousOrganId = "gluttonous_organ";
        public const string HeartSniperId = "heart_sniper";
        public const string BloodflowAccelerationId = "bloodflow_acceleration";
        public const string FocusedNerveId = "focused_nerve";
        public const string ExecutionInstinctId = "execution_instinct";
        public const string BerserkCellId = "berserk_cell";
        public const string UnstableCellId = "unstable_cell";
        public const string GrotesqueGrowthId = "grotesque_growth";
        public const string MutationRampageId = "mutation_rampage";
        public const string ParasiticBombId = "parasitic_bomb";
        public const string FrenzyHormoneId = "frenzy_hormone";

        public const string CompressedAlveolusId = "compressed_alveolus";
        public const string SutureStingerId = "suture_stinger";
        public const string OrbitVesicleId = "orbit_vesicle";
        public const string DistanceLensId = "distance_lens";
        public const string CrossValveId = "burst_valve";
        public const string ReflexGanglionId = "reflex_ganglion";
        public const string ResonantBoneId = "resonant_bone";
        public const string ManaReservoirId = "mana_reservoir";
        public const string DifferentiationCellId = "differentiation_cell";
        public const string ResidualMuscleId = "residual_muscle";
        public const string MedullaValveId = "medulla_valve";
        public const string PairedNerveId = "paired_nerve";

        private static readonly HashSet<string> CombatLinks = new(StringComparer.OrdinalIgnoreCase)
        {
            CompressedAlveolusId, SutureStingerId, OrbitVesicleId, DistanceLensId,
            CrossValveId, ReflexGanglionId, ResonantBoneId, ManaReservoirId,
            DifferentiationCellId, ResidualMuscleId, MedullaValveId, PairedNerveId,
        };

        public static bool IsCombatLink(string id) => CombatLinks.Contains(id);

        // Legacy IDs are used to discard old catalog and save entries.
        public const string LandingPadId = "landing_pad";
        public const string CornerNerveId = "corner_nerve";
        public const string SteadyStepId = "steady_step";
        public const string EscapeVeinId = "escape_vein";
        public const string InfectiousMucusId = "infectious_mucus";
        public const string AcidSealId = "acid_seal";

        private const string OpeningCartilageId = "opening_cartilage";
        private const string LongSynapseId = "long_synapse";

        private static readonly HashSet<string> Removed = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "parasitic_spore", "neural_overload", "coagulation_cell",
            LandingPadId, CornerNerveId, SteadyStepId, EscapeVeinId, InfectiousMucusId, AcidSealId,
            "spiral_fiber", "spinal_hook", "impact_marrow", "clasping_tendon", "rehearsal_tissue", "retaliation_cortex",
            OpeningCartilageId, LongSynapseId
        };

        public static bool IsRemoved(string itemId) => Removed.Contains(itemId);

        // Preserve existing ownership on load. These IDs are unavailable in rewards and F8.
        private static readonly HashSet<string> LegacyOnly = new(StringComparer.OrdinalIgnoreCase)
        {
            BloodDroneId, GuardianOrganId, RefluxOrganId, PulseBulletId, BioBarrierId
        };

        public static bool IsExcludedFromRewards(string id) =>
            string.IsNullOrWhiteSpace(id) || IsRemoved(id) || LegacyOnly.Contains(id);

        // Only save import recognizes the former IDs. They must never be offered or acquired again.
        public static string MergedSaveId(string id)
        {
            if (string.Equals(id, LongSynapseId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, DistanceLensId, StringComparison.OrdinalIgnoreCase)) return DistanceLensId;
            if (string.Equals(id, OpeningCartilageId, StringComparison.OrdinalIgnoreCase)
                || string.Equals(id, CrossValveId, StringComparison.OrdinalIgnoreCase)) return CrossValveId;
            return null;
        }

        public static List<SavedItemStateData> NormalizeSavedItems(IReadOnlyList<SavedItemStateData> items)
        {
            var result = new List<SavedItemStateData>(items?.Count ?? 0);
            if (items == null) return result;
            var merged = new Dictionary<string, SavedItemStateData>(StringComparer.OrdinalIgnoreCase);
            foreach (var state in items)
            {
                if (state == null) continue;
                string id = MergedSaveId(state.itemId);
                if (id == null)
                {
                    if (!IsRemoved(state.itemId)) result.Add(state);
                    continue;
                }

                // Preserve the first position and prefer the surviving item's state,
                // even when the old ID preceded it. Other repeatable items stay separate.
                if (!merged.TryGetValue(id, out var survivor))
                {
                    survivor = new SavedItemStateData { itemId = id };
                    merged.Add(id, survivor);
                    result.Add(survivor);
                }
                if (id == CrossValveId && string.Equals(id, state.itemId, StringComparison.OrdinalIgnoreCase)
                    && (state.linkItemLastAttack == LinkAttackKind.Melee || state.linkItemLastAttack == LinkAttackKind.Ranged))
                {
                    survivor.linkItemLastAttack = state.linkItemLastAttack;
                    survivor.linkItemWindowRemaining = state.linkItemWindowRemaining;
                }
            }
            return result;
        }
    }
}
