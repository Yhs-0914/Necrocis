using System;
using System.Globalization;
using UnityEngine;

namespace Necrocis
{
    // Resolves display text only. It cannot apply an item, roll RNG or mutate its definition.
    public static class ItemDescriptionReadModel
    {
        public static string Resolve(string id, string raw, ItemDescriptionMode mode,
            Func<string, string> effectDescription, bool gambleEnabled, int gambleMin, int gambleMax)
        {
            if (!ItemDefinitions.TryGet(id, out var definition)) return raw ?? string.Empty;
            if (mode == ItemDescriptionMode.Custom || mode == ItemDescriptionMode.Legacy
                && !string.Equals(raw, definition.LegacyDescription, StringComparison.Ordinal)) return raw ?? string.Empty;
            if (string.Equals(id, PlayerItemIds.BioGambleId, StringComparison.OrdinalIgnoreCase))
                return gambleEnabled ? definition.LegacyDescription
                    : "현재 생체 도박 효과 비활성";
            return effectDescription?.Invoke(id) ?? definition.LegacyDescription;
        }
        internal static string ForCard(string id, string description)
        {
            if (ItemDefinitions.TryGet(id, out var item) && description == item.LegacyDescription)
                return item.CardDescription;
            return description ?? string.Empty;
        }

        internal static string DescribeEffect(string id, ItemDescriptionValues values)
        {
            if (PiercingItemCatalog.TryGet(id, out var piercing)) return piercing.Description;
            if (BeamItemCatalog.TryGet(id, out var beam)) return beam.Description;
            if (SplitItemCatalog.TryGet(id, out var split)) return split.Description;
            if (BleedItemCatalog.TryGet(id, out var bleed)) return bleed.Description;
            if (ShieldItemCatalog.TryGet(id, out var shield)) return shield.Description;
            if (RecoveryItemCatalog.TryGet(id, out var recovery)) return recovery.Description;
            if (SlowItemCatalog.TryGet(id, out var slow)) return slow.Description;
            if (PoisonItemCatalog.TryGet(id, out var poison)) return poison.Description;
            if (WallReflectionCatalog.TryGet(id, out var wall)) return wall.Description;
            if (AcidItemCatalog.TryGet(id, out var acid)) return acid.Description;
            string approved = ItemDefinitions.TryGet(id, out var definition) ? definition.LegacyDescription : null;
            switch(id?.ToLowerInvariant())
            {
                case PlayerItemIds.DoubleCoreId: return approved;
                case PlayerItemIds.TripleCoreId: return approved;
                case PlayerItemIds.HomingCellId: return approved;
                case PlayerItemIds.HypertrophyCellId: return approved;
                case PlayerItemIds.RefluxOrganId: return approved;
                case PlayerItemIds.LaryngealNerveId: return $"W 공격 시 시선 반대로 1발을 추가 발사한다. 후방 피해는 다중탄 분산 전 기본탄 또는 광선 한 줄 피해의 {P(Mathf.Max(.05f,values.backShotDamageMultiplier))}%. 유도 광선에서는 정면 광선 중앙축의 반대로 발사한다.";
                case PlayerItemIds.ExplosiveBloodCellId: return $"W 직격 피해가 {P(Mathf.Clamp(values.explosiveBloodCellRangedDamageMultiplier,.05f,1f))}%가 된다. 직격한 적마다 반경 {F(Mathf.Max(.2f,values.explosionRadius))}m에서 주변 적에게 같은 기준 피해를 준다. 직접 맞은 적은 자기 폭발 피해를 받지 않는다.";
                case PlayerItemIds.AcidicRuptureId: return approved;
                case PlayerItemIds.CellProliferationId: return $"일반 W는 발사 묶음마다, 유지형 광선은 피해 주기마다 시작할 때 {P(Mathf.Clamp01(values.cellProliferationChance))}% 확률로 한 번 추첨한다. 성공하면 0.5초 뒤 원래 기준 피해의 {P(Mathf.Max(.05f,values.cellProliferationDamageMultiplier))}%로 한 번 더 공격한다. 추가 공격은 다시 증식하지 않는다.";
                case PlayerItemIds.PulseBulletId: return approved;
                case PlayerItemIds.VascularReflectionId: return approved;
                case PlayerItemIds.OverheatedOrganId: return approved;
                case PlayerItemIds.MutantEyeId: return $"Q·W 기본 공격 피해 +{F(Mathf.Max(0f,values.mutantEyeFlatDamageBonus))}. W 정면 발사축이 묶음마다 좌우 최대 {F(Mathf.Max(0f,values.mutantEyeAccuracyPenaltyAngle))}도 흔들린 뒤 다중탄이 퍼진다. 유지형 광선은 피해 주기마다 판정하며 유도 표적이 있으면 정확히 조준한다.";
                case PlayerItemIds.OrganTentacleId: return DescribeOrganTentacle(values);
                case PlayerItemIds.RampageBloodFlowId: return $"실제로 걸은 시간 {F(values.rampageMoveSecondsPerBonus)}초마다 Q·W 기본 피해 +{F(values.rampageAttackBonusPerStack)}(최대 {values.rampageMaxAttackBonus}중첩, +{F(values.rampageAttackBonusPerStack * values.rampageMaxAttackBonus)}). 걷지 않는 시간이 {F(values.rampageIdleSecondsPerDecay)}초 이어질 때마다 1중첩 감소한다. 걷던 시간은 보존하며 대시·강제 이동은 정지로 센다.";
                case PlayerItemIds.MuscleSpasmId: return $"Q 기본 공격의 검격과 수평 적중 범위가 {F(Mathf.Max(1f, values.muscleSpasmMeleeRangeMultiplier))}배가 되고 Q 공격속도가 {P(1f - Mathf.Clamp(values.muscleSpasmAttackSpeedMultiplier, .25f, 1f))}% 감소한다. W와 직업 스킬은 그대로다.";
                case PlayerItemIds.UnstableCoreId: return $"획득 즉시 Q·W 기본 공격 피해 배율을 {P(values.unstableCoreMinAttackRatio)}~{P(values.unstableCoreMaxAttackRatio)}%에서 균등 추첨한다. 게임 시간 {F(values.unstableCoreRerollInterval)}초마다 새 배율을 쓰며, 이미 발사·예약된 공격은 원래 피해를 유지한다.";
                case PlayerItemIds.BioResonanceId: return $"같은 적을 {F(values.bioResonanceStackWindow)}초 안에 다시 맞힐 때마다 피해 +{P(values.bioResonanceStackDamageBonus)}%(최대 +{P(values.bioResonanceStackDamageBonus * values.bioResonanceMaxStacks)}%). 공격의 첫 유효 적중이 대상을 정한다. 부가 타격은 현재 대상에서만 공명을 쌓는다.";
                case PlayerItemIds.BloodPressureBurstId: return $"현재 HP가 최대 HP의 {values.bloodPressureLowHealthPercent}% 이하이면 기본 공격속도 +{P(values.bloodPressureLowSpeedBonus)}%, {values.bloodPressureCriticalHealthPercent}% 이하이면 총 +{P(values.bloodPressureCriticalSpeedBonus)}%. Q·W와 유지형 광선의 다음 공격 가능 시각에 반영한다.";
                case PlayerItemIds.VoidCellId: return $"Q·W 기본 공격마다 {P(values.voidCellChance)}% 확률로 보이는 적 주변에 추가 탄환 1발을 생성한다. 피해는 다중탄·광선 분산 전 기본 공격 피해의 {P(values.voidCellDamageMultiplier)}%다. 유지형 광선은 일반 W 간격마다 추첨한다.";
                case PlayerItemIds.ForbiddenGrowthId: return $"최대 HP -{F(Mathf.Max(0f,values.forbiddenGrowthMaxHealthPenalty))}(최소 1), 공격력 +{F(Mathf.Max(0f,values.forbiddenGrowthFlatAttackBonus))}. 현재 HP가 새 최대치를 넘으면 그만큼만 줄어든다.";
                case PlayerItemIds.OverclockNerveId: return $"최대 HP -{F(Mathf.Max(0f,values.overclockNerveMaxHealthPenalty))}(최소 1), 이동속도 +{F(Mathf.Max(0f,values.overclockNerveFlatMoveSpeedBonus))}. 이동속도 보너스는 일반 걷기에 적용된다.";
                case PlayerItemIds.BloodContractId: return $"적 {values.bloodContractKillsPerHeal}명 처치마다 최대 HP +{F(values.bloodContractHealthGainAmount)}(상한 20), 실제 증가분만큼 현재 HP 회복(최대 {values.bloodContractMaxHealthGainCount}회). 계약 중 방어 후 피해가 남은 피격 {values.bloodContractHitsPerPenalty}회마다 그 타격에 피해 {values.bloodContractExtraDamage} 추가. {values.bloodContractKillsPerHeal * values.bloodContractMaxHealthGainCount}킬 달성 즉시 해제.";
                case PlayerItemIds.HyperplasiaHeartId: return $"잃은 HP 비율 × {F(Mathf.Max(0f,values.hyperplasiaMissingHealthAttackBonusMax))}만큼 Q·W 기본 피해가 증가한다. 공격을 시작할 때의 현재·최대 HP로 계산한다.";
                case PlayerItemIds.DecayOrganId: return $"누적 전투 시간 {F(values.decayOrganSecondsPerAttackBonus)}초마다 Q·W 기본 피해 +{F(values.decayOrganAttackBonusPerStack)}(최대 +{F(values.decayOrganMaxAttackBonus * values.decayOrganAttackBonusPerStack)}). 전투를 벗어나면 남은 시간이 보존된다.";
                case PlayerItemIds.RuptureMuscleId: return $"Q·W 기본 공격 2회마다 다음 기본 공격 피해 +{F(values.ruptureMuscleAttackBonusPerStack)}, 이동속도 -{F(values.ruptureMuscleMovePenaltyPerStack)}(최대 {values.ruptureMuscleMaxStacks}중첩). 마지막 기본 공격 후 {F(values.ruptureMuscleDecayDelay)}초마다 1중첩 감소한다. 다중탄은 한 묶음, 유지형 광선은 일반 W 주기마다 1회로 센다.";
                case PlayerItemIds.ImperfectRegenerationId: return $"최대 HP -{F(values.imperfectRegenMaxHealthPenalty)}(최소 1). 피격으로 HP가 줄면 {F(values.imperfectRegenDelay)}초 뒤 HP {F(values.imperfectRegenHealPerTrigger)} 회복. 연속 피격은 예약을 갱신하지 않으며, 회복 예정 시각부터 {F(values.imperfectRegenCooldownDuration)}초 동안 다시 발동하지 않는다.";
                case PlayerItemIds.SeveranceReflexId: return $"피격으로 HP가 줄면 {F(values.severanceReflexDuration)}초간 Q·W 기본 피해 +{F(values.severanceReflexFlatAttackBonus)}. 다시 맞으면 지속시간만 갱신된다.";
                case PlayerItemIds.ExoskeletonId: return $"피격 피해를 하트 반 칸(1 HP)으로 고정한다. 이동속도 {P(Mathf.Clamp01(values.exoskeletonMoveSpeedPenaltyRatio))}% 감소.";
                case PlayerItemIds.ReflectiveSkinId: return $"피격으로 실제 잃은 체력의 {P(Mathf.Max(0f,values.reflectiveSkinDamageRatio))}%를 공격자에게 반사한다.";
                case PlayerItemIds.BioBarrierId: return $"정지 {F(Mathf.Max(.1f,values.bioBarrierIdleSecondsPerStep))}초마다 받는 피해 {P(Mathf.Max(0f,values.bioBarrierReductionPerStep))}% 감소 (최대 {P(Mathf.Clamp01(values.bioBarrierMaxReduction))}%)";
                case PlayerItemIds.SplitRegenerationId: return approved;
                case PlayerItemIds.InfectedHostId: return $"일반 적 처치 시 {P(Mathf.Clamp01(values.infectedHostChance))}% 확률로 {F(values.infectedHostLifetime)}초간 숙주를 소환한다(최대 {F(values.infectedHostMaxAllies)}명). 숙주는 소환 시 공격력의 {P(values.infectedHostDamageMultiplier)}%로 근접 공격한다.";
                case PlayerItemIds.SporeColonyId: return $"{F(values.sporeSpawnInterval)}초마다 포자 한 마리를 소환한다. 포자는 최대 {F(values.sporeLifetime)}초 동안 적을 쫓고, 적 하나에 닿으면 소환 시 공격력의 {P(values.sporeDamageMultiplier)}% 피해를 한 번 주고 사라진다.";
                case PlayerItemIds.BloodDroneId: return $"{F(Mathf.Max(.1f,values.bloodDroneFireInterval))}초마다 가까운 적에게 공격력의 {P(Mathf.Max(.05f,values.bloodDroneDamageMultiplier))}% 피해";
                case PlayerItemIds.GuardianOrganId: return $"플레이어 주변을 맴돌며 {F(Mathf.Max(.1f,values.guardianOrganCooldown))}초마다 적 투사체 하나 방어";
                case PlayerItemIds.TentacleColonyId: return $"{F(values.tentacleBindInterval)}초마다 {F(values.tentacleBindRadius)}m 안의 가까운 적 최대 {F(values.tentacleMaxTargets)}명에게 {F(values.tentacleBindDuration)}초간 {P(Mathf.Clamp01(values.tentacleSlowRatio))}% 둔화를 걸고, 발동 시 공격력의 {P(values.tentacleDamageMultiplier)}% 피해를 한 번씩 준다.";
                case PlayerItemIds.ElectricNeuralNetworkId: return $"적 처치 시 {F(values.electricChainRadius)}m 안의 가까운 적에게 전류가 옮겨 가며 최대 {F(values.electricChainMaxHits)}명에게 각각 고정 피해 {F(values.electricChainDamage)}을 준다. 대기시간 {F(values.electricChainCooldown)}초.";
                case PlayerItemIds.InfectionTransferenceId: return $"적 처치 시 {F(values.infectionTransferRadius)}m 안의 가까운 적 최대 {F(values.infectionTransferMaxTargets)}명을 감염시킨다. {F(values.infectionTransferDuration)}초간 {F(values.infectionTransferTickInterval)}초마다 고정 피해 {F(values.infectionTransferTickDamage)}. 대기시간 {F(values.infectionTransferCooldown)}초.";
                case PlayerItemIds.MacrophageId: return $"유효 처치마다 공격력 +{F(Mathf.Max(0f,values.macrophageAttackBonusPerStack))}, 최대 {F(Mathf.Max(1,values.macrophageMaxStacks))}중첩. 처치할 때마다 전체 중첩의 남은 시간이 {F(Mathf.Max(.1f,values.macrophageDuration))}초로 갱신된다.";
                case PlayerItemIds.GluttonousOrganId: return $"유효 처치마다 이동속도 +{F(Mathf.Max(0f,values.gluttonousOrganMoveBonusPerStack))}, 최대 {F(Mathf.Max(1,values.gluttonousOrganMaxStacks))}중첩. 처치할 때마다 전체 이속 중첩의 남은 시간이 {F(Mathf.Max(.1f,values.gluttonousOrganDuration))}초로 갱신된다.";
                case PlayerItemIds.HeartSniperId: return $"적중 직전 적 체력이 {P(Mathf.Clamp01(values.heartSniperHealthThreshold))}% 이상이면 Q·W와 직업 E·R 직접 피해가 {P(Mathf.Max(0f,values.heartSniperDamageBonusRatio))}% 증가한다. 분열탄도 맞힌 적의 체력으로 판정한다.";
                case PlayerItemIds.BloodflowAccelerationId: return $"수평 거리 {F(Mathf.Max(.1f,values.bloodflowAccelerationRadius))}m 이내에 살아 있는 보스 또는 엘리트가 있으면 Q·W 기본 공격속도가 {P(Mathf.Max(0f,values.bloodflowAccelerationAttackSpeedBonus))}% 증가한다. 여러 마리가 있어도 한 번만 적용된다.";
                case PlayerItemIds.FocusedNerveId: return $"Q 사용 또는 W 발사 시 수평 {F(Mathf.Max(.1f,values.focusedNerveRadius))}m 이내의 살아 있는 적이 0~1명이면 기본 공격 피해 +{F(Mathf.Max(0f,values.focusedNerveHighAttackBonus))}, 2~3명이면 +{F(Mathf.Max(0f,values.focusedNerveLowAttackBonus))}. 4명 이상이면 추가 피해가 없다.";
                case PlayerItemIds.ExecutionInstinctId: return $"기본 공격 또는 그 파생 타격이 막히지 않고 적의 남은 체력이 {P(Mathf.Clamp01(values.executionInstinctHealthThreshold))}% 미만이면 {P(Mathf.Clamp01(values.executionInstinctChance))}% 확률로 처형한다. 보스·엘리트에게는 발동한 타격 피해의 {P(Mathf.Max(0f,values.executionInstinctBossDamageMultiplier-1f))}%를 추가한다.";
                case PlayerItemIds.BerserkCellId: return $"보스 전투 시작 시 보유하고 있으면 전투당 한 번, {F(Mathf.Max(.1f,values.berserkCellDuration))}초간 공격력 +{F(Mathf.Max(0f,values.berserkCellAttackBonus))}, 이동속도 +{F(Mathf.Max(0f,values.berserkCellMoveBonus))}, 기본 공격속도 +{P(Mathf.Max(0f,values.berserkCellAttackSpeedBonus))}%.";
                case PlayerItemIds.UnstableCellId:
                    float minSpeed = Mathf.Max(.05f, values.unstableCellMinProjectileSpeedMultiplier);
                    float maxSpeed = Mathf.Max(minSpeed, values.unstableCellMaxProjectileSpeedMultiplier);
                    return $"W 일반탄은 탄마다 기본 탄속의 {P(minSpeed)}~{P(maxSpeed)}%로 발사된다. " +
                        $"탄속 {P(Mathf.Max(.01f, values.unstableCellSlowThreshold))}% 이하면 그 탄의 피해가 {P(Mathf.Max(1f, values.unstableCellSlowDamageMultiplier))}%가 된다. " +
                        "광선은 피해 주기마다 한 번 추첨해 모든 줄이 결과를 공유하고, 증식 광선은 원래 결과를 유지한다.";
                case PlayerItemIds.GrotesqueGrowthId:
                    return $"획득 즉시, 이후 {F(Mathf.Max(.1f,values.grotesqueGrowthInterval))}초마다 소형 또는 대형을 각각 50% 확률로 뽑는다. " +
                        $"소형은 몸 크기 {P(Mathf.Max(.1f,values.grotesqueGrowthSmallScale))}%·이동속도 +{F(Mathf.Max(0f,values.grotesqueGrowthSmallMoveBonus))}, " +
                        $"대형은 몸 크기 {P(Mathf.Max(.1f,values.grotesqueGrowthLargeScale))}%·공격력 +{F(Mathf.Max(0f,values.grotesqueGrowthLargeAttackBonus))}·이동속도 -{F(Mathf.Max(0f,values.grotesqueGrowthLargeMovePenalty))}.";
                case PlayerItemIds.MutationRampageId:
                    float cycle = Mathf.Max(.1f, values.mutationRampageInterval);
                    float duration = Mathf.Clamp(values.mutationRampageDuration, .1f, cycle);
                    float chance = Mathf.Clamp01(values.mutationRampageBuffChance);
                    return $"획득 즉시, 이후 {F(cycle)}초마다 공격력·이동속도·공격속도 중 하나가 {F(duration)}초간 변한다. " +
                        $"강화 {P(chance)}%(+{F(values.mutationRampageAttackBuff)}·+{F(values.mutationRampageMoveBuff)}·+{P(values.mutationRampageAttackSpeedBuff)}%), " +
                        $"약화 {P(1f-chance)}%(-{F(values.mutationRampageAttackDebuff)}·-{F(values.mutationRampageMoveDebuff)}·-{P(values.mutationRampageAttackSpeedDebuff)}%).";
                case PlayerItemIds.ParasiticBombId:
                    return $"적 처치 시 {P(Mathf.Clamp01(values.parasiticBombChance))}% 확률로 처치 위치에서 폭발해 " +
                        $"반경 {F(Mathf.Max(.1f,values.parasiticBombRadius))}m 안의 적에게 현재 공격력의 {P(Mathf.Max(0f,values.parasiticBombDamageMultiplier))}% 피해를 준다. " +
                        "폭발로 처치한 적은 피의 계약에만 집계한다.";
                case PlayerItemIds.FrenzyHormoneId:
                    return $"HP를 잃고 생존하면 공격력 +{F(values.frenzyHormoneAttackBonus)}·이동속도 +{F(values.frenzyHormoneMoveBonus)}·공격속도 +{P(values.frenzyHormoneAttackSpeedBonus)}% 중 하나가 같은 확률로 {F(values.frenzyHormoneDuration)}초간 적용된다. 발동한 피격부터 대기시간 {F(values.frenzyHormoneCooldown)}초.";
                default: return null;
            }
        }
        private static string DescribeOrganTentacle(ItemDescriptionValues values)
        {
            string attack = $"{F(values.organTentacleAutoAttackInterval)}초마다 반경 {F(values.organTentacleAutoAttackRadius)}m 안에서 벽에 가리지 않은 가까운 적 최대 {values.organTentacleMaxTargets}명에게 공격력의 {P(values.organTentacleAutoAttackDamageMultiplier)}% 피해를 준다(최소 0.1). 같은 거리에서는 먼저 생성된 적을 우선한다.";
            float penalty = 1f - Mathf.Clamp(values.organTentacleBaseAttackPenaltyMultiplier, .2f, 1f);
            return penalty > 0f ? attack + $" 기본 공격 피해 {P(penalty)}% 감소." : attack;
        }

        private static string F(float value) => value.ToString("0.##", CultureInfo.InvariantCulture);
        private static string P(float ratio) => F(ratio * 100f);
        private static string Signed(int value) => value > 0 ? "+" + value.ToString(CultureInfo.InvariantCulture) : value.ToString(CultureInfo.InvariantCulture);
    }
}
