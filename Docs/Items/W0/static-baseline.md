# W0 코드·직렬화·설명 정적 대조

기준 커밋: `9da7988430a83ae477a92ce78c7f4df9440e278a`. 상태: **DIFFERENCES_FOUND**. Unity 실행·게임 값 수정 없이 실제 소스와 GUID로 연결된 직렬화 컴포넌트를 대조했다.

카탈로그 68종(특수60+반복8), 숫자 기본값 188개, 직접 직렬화 컴포넌트 2개, 숫자 차이 60개.

## Assets/_Project/Art/Generated/FinalBoss/FinalBossPlayerFallback.prefab

컴포넌트 fileID=3149188188051561100, 줄 1250. 차이 0개, 직접 저장값 없음 7개.

| 필드 | 코드 | 직렬화 | 코드 줄 | 자산 줄 | 소비 근거 |
| --- | ---: | ---: | ---: | ---: | --- |
## Assets/_Project/Scenes/Hub.unity

컴포넌트 fileID=1905923584, 줄 6152. 차이 60개, 직접 저장값 없음 5개.

| 필드 | 코드 | 직렬화 | 코드 줄 | 자산 줄 | 소비 근거 |
| --- | ---: | ---: | ---: | ---: | --- |
| `doubleShotDamageMultiplier` | 0.7 | 0.75 | 98 | 6166 | runtime-reference-found |
| `tripleShotDamageMultiplier` | 0.5 | 0.55 | 99 | 6167 | runtime-reference-found |
| `backShotDamageMultiplier` | 0.75 | 0.9 | 100 | 6168 | runtime-reference-found |
| `boomerangRepeatHitDamageMultiplier` | 0.6 | 0.75 | 106 | 6172 | runtime-reference-found |
| `splitDamageMultiplier` | 0.35 | 0.5 | 119 | 6181 | runtime-reference-found |
| `explosiveBloodCellRangedDamageMultiplier` | 0.7 | 0.5 | 124 | 6186 | runtime-reference-found |
| `poisonTickDamageRatio` | 0.15 | 0.2 | 130 | 6192 | runtime-reference-found |
| `bleedDuration` | 3.2 | 3.5 | 133 | 6195 | runtime-reference-found |
| `bleedTickDamageRatio` | 0.15 | 0.18 | 135 | 6197 | runtime-reference-found |
| `cellProliferationDamageMultiplier` | 0.7 | 0.9 | 139 | 6199 | runtime-reference-found |
| `overheatPerStackAttackSpeedBonus` | 0.06 | 0.1 | 149 | 6205 | runtime-reference-found |
| `overheatExplosionRadius` | 4 | 2.5 | 151 | 6207 | runtime-reference-found |
| `mutantEyeAccuracyPenaltyAngle` | 20 | 40 | 154 | 6210 | runtime-reference-found |
| `mutantEyeFlatDamageBonus` | 2.5 | 2 | 155 | 6211 | runtime-reference-found |
| `organTentacleBaseAttackPenaltyMultiplier` | 1 | 0.8 | 160 | 6216 | runtime-reference-found |
| `rampageMoveSecondsPerBonus` | 6 | 8 | 161 | 6217 | runtime-reference-found |
| `rampageMaxAttackBonus` | 3 | 2 | 162 | 6218 | runtime-reference-found |
| `unstableCoreMinAttackRatio` | 0.9 | 0.6 | 166 | 6222 | runtime-reference-found |
| `unstableCoreMaxAttackRatio` | 1.5 | 1.6 | 167 | 6223 | runtime-reference-found |
| `bioResonanceStackDamageBonus` | 0.1 | 0.15 | 169 | 6225 | runtime-reference-found |
| `voidCellDamageMultiplier` | 0.7 | 0.85 | 175 | 6231 | runtime-reference-found |
| `forbiddenGrowthMaxHealthPenalty` | 2 | 3 | 177 | 6233 | runtime-reference-found |
| `forbiddenGrowthFlatAttackBonus` | 3 | 2 | 178 | 6234 | runtime-reference-found |
| `bloodContractIncomingDamageMultiplier` | 1.25 | 1.3 | 181 | 6237 | runtime-reference-found |
| `bloodContractMaxHealthGainCount` | 4 | 5 | 184 | 6240 | runtime-reference-found |
| `hyperplasiaMissingHealthAttackBonusMax` | 3 | 2 | 185 | 6241 | runtime-reference-found |
| `decayOrganSecondsPerAttackBonus` | 90 | 180 | 186 | 6242 | runtime-reference-found |
| `decayOrganMaxAttackBonus` | 6 | 2 | 187 | 6243 | runtime-reference-found |
| `ruptureMuscleAttackBonusPerStack` | 1 | 0.5 | 188 | 6244 | runtime-reference-found |
| `ruptureMuscleMovePenaltyPerStack` | 0.15 | 0.25 | 189 | 6245 | runtime-reference-found |
| `imperfectRegenCooldownDuration` | 15 | 10 | 195 | 6251 | runtime-reference-found |
| `severanceReflexDuration` | 5 | 2 | 196 | 6252 | runtime-reference-found |
| `severanceReflexFlatAttackBonus` | 3 | 2 | 197 | 6253 | runtime-reference-found |
| `recoveryFactorInterval` | 45 | 30 | 202 | 6258 | runtime-reference-found |
| `bioBarrierIdleSecondsPerStep` | 0.5 | 1.5 | 205 | 6261 | runtime-reference-found |
| `bioBarrierMaxReduction` | 0.3 | 0.4 | 207 | 6263 | runtime-reference-found |
| `splitRegenerationReviveHealth` | 4 | 2 | 208 | 6264 | runtime-reference-found |
| `infectedHostDamageMultiplier` | 0.3 | 0.35 | 213 | 6267 | runtime-reference-found |
| `bloodDroneDamageMultiplier` | 0.25 | 0.3 | 225 | 6279 | runtime-reference-found |
| `guardianOrganCooldown` | 4 | 3.5 | 229 | 6283 | runtime-reference-found |
| `tentacleSlowRatio` | 0.5 | 0.6 | 233 | 6287 | runtime-reference-found |
| `macrophageAttackBonusPerStack` | 0.75 | 0.5 | 249 | 6301 | runtime-reference-found |
| `heartSniperDamageBonusRatio` | 0.25 | 0.35 | 257 | 6307 | runtime-reference-found |
| `bloodflowAccelerationAttackSpeedBonus` | 0.25 | 0.35 | 259 | 6309 | runtime-reference-found |
| `focusedNerveHighAttackBonus` | 2.5 | 0.75 | 261 | 6311 | runtime-reference-found |
| `focusedNerveLowAttackBonus` | 1.25 | 0.5 | 262 | 6312 | runtime-reference-found |
| `executionInstinctHealthThreshold` | 0.3 | 0.2 | 263 | 6313 | runtime-reference-found |
| `executionInstinctChance` | 0.35 | 0.2 | 264 | 6314 | runtime-reference-found |
| `executionInstinctBossDamageMultiplier` | 2 | 1.5 | 265 | 6315 | runtime-reference-found |
| `berserkCellAttackBonus` | 0.5 | 0.75 | 267 | 6317 | runtime-reference-found |
| `berserkCellAttackSpeedBonus` | 0.25 | 0.3 | 269 | 6319 | runtime-reference-found |
| `unstableCellSlowDamageMultiplier` | 1.3 | 1.5 | 276 | 6324 | runtime-reference-found |
| `grotesqueGrowthLargeAttackBonus` | 2 | 1 | 281 | 6329 | runtime-reference-found |
| `grotesqueGrowthLargeMovePenalty` | 0.25 | 0.5 | 282 | 6330 | runtime-reference-found |
| `mutationRampageDuration` | 10 | 7 | 284 | 6332 | runtime-reference-found |
| `mutationRampageAttackBuff` | 2 | 1 | 286 | 6334 | runtime-reference-found |
| `mutationRampageMoveBuff` | 1.5 | 1 | 287 | 6335 | runtime-reference-found |
| `mutationRampageAttackSpeedBuff` | 0.3 | 0.5 | 288 | 6336 | runtime-reference-found |
| `parasiticBombDamageMultiplier` | 1 | 1.5 | 294 | 6342 | runtime-reference-found |
| `frenzyHormoneDuration` | 5 | 3 | 295 | 6343 | runtime-reference-found |

## 직접 실행 참조가 발견되지 않은 필드

 - overheatExplosionSelfDamage
 - mutationRampageBuffChance
 - mutationRampageAttackDebuff
 - mutationRampageMoveDebuff
 - mutationRampageAttackSpeedDebuff
 - frenzyHormoneMinBonus
 - frenzyHormoneMaxBonus

위 목록은 선언/설명/설정 전달 외 정적 참조를 찾지 못했다는 뜻이다. 동적·리플렉션 사용 불가능이나 실제 실행 여부를 증명하지 않는다.

## 현재 코드 카탈로그

| ID | 이름 | 종류 | 코드 설명 |
| --- | --- | --- | --- |
| `double_core` | 이중핵 | special | 발사체 2개 발사 (각 70% 피해, 삼중핵과 함께 보유 시 4발·각 50%) |
| `triple_core` | 삼중핵 | special | 발사체 3개 발사 (각 50% 피해, 이중핵과 함께 보유 시 4발) |
| `homing_cell` | 유도 세포 | special | 적을 추적하는 유도 투사체 (광선은 전방 45도 안의 가까운 적을 조준) |
| `hypertrophy_cell` | 비대 세포 | special | 투사체 크기·충돌 범위 45%, 사거리 25% 증가 (광선 폭·사거리에도 적용) |
| `reflux_organ` | 역류 장기 | special | 왕복 경로마다 최대 3명 타격, 복귀 피해 60% (광선 사용 시 피해 +20%) |
| `piercing_mucus` | 관통 점액 | special | 최대 3명 관통, 관통마다 피해 25% 감소 (광선 사용 시 피해 +20%) |
| `laryngeal_nerve` | 후두 신경 | special | 뒤쪽으로 75% 피해의 추가 투사체 발사 |
| `beam_organ` | 광선 기관 | special | 80% 피해의 관통 광선 공격 (다중핵·후방·증식·분열·폭발 적용, 궤도 효과는 광선 보너스로 전환) |
| `split_tissue` | 분열 조직 | special | 적 명중 시 양옆으로 각각 35% 피해의 추가 투사체 생성 (추가 분열 없음) |
| `explosive_blood_cell` | 폭발 혈구 | special | 원거리 직접 피해 70%, 주변 적에게 같은 피해의 폭발 공격 |
| `acidic_rupture` | 산성 파열 | special | 적중 위치에 4초간 초당 0.5 피해의 산성 장판 생성 (최대 2개, 근처 장판은 지속 갱신) |
| `cell_proliferation` | 세포 증식 | special | 공격마다 25% 확률로 0.5초 후 70% 피해의 추가 공격 |
| `pulse_bullet` | 맥동 탄환 | special | 투사체가 이동하며 크기와 충돌 범위가 변화 (광선 사용 시 폭 +20%) |
| `vascular_reflection` | 혈관 반사 | special | 벽에 튕기는 반사 투사체 (광선 사용 시 피해 +15%) |
| `toxic_mucosa` | 독성 점막 | special | 적중 시 4초간 1초마다 적중 피해의 15% 중독 피해 (지속 갱신, 강한 중독 유지) |
| `freezing_nerve` | 빙결 신경 | special | 공격 적중 시 2초간 적 이동속도 30% 감소 |
| `hemorrhage_organ` | 출혈 기관 | special | 적중 시 3.2초간 0.8초마다 적중 피해의 15% 출혈 피해 (지속 갱신, 강한 출혈 유지) |
| `overheated_organ` | 과열 기관 | special | 연속 공격마다 공격속도 +6% (10중첩 시 주변 150% 피해 후 중첩 초기화, 자해 없음) |
| `mutant_eye` | 돌연변이 안구 | special | 발사 방향이 좌우 20도 내에서 무작위 변화, 기본 공격 피해 +2.5 |
| `organ_tentacle` | 장기 촉수 | special | 주변 적 최대 2명을 1.2초마다 공격력의 30% 피해로 자동 공격 |
| `rampage_bloodflow` | 폭주 혈류 | special | 이동 6초마다 기본 공격 피해 +0.75 (최대 +2.25), 정지 시 4초마다 감소 |
| `muscle_spasm` | 근육 경련 | special | 근접 공격 범위 1.7배, 근접 공격속도 20% 감소 (원거리 공속 유지) |
| `unstable_core` | 불안정 핵 | special | 5초마다 기본 공격 피해가 90~150% 사이에서 변경 |
| `bio_resonance` | 생체 공명 | special | 3초 내 같은 적 연속 공격 시 피해 +10% (최대 +30%) |
| `blood_pressure_burst` | 혈압 폭발 | special | 잃은 체력 10%당 공격속도 +6% (최대 +54%) |
| `void_cell` | 공허 세포 | special | 공격 시 20% 확률로 적 주변에서 70% 피해의 추가 탄환 생성 |
| `forbidden_growth` | 금단 성장 | special | 최대 체력 -2, 공격력 +3 |
| `overclock_nerve` | 과속 신경 | special | 최대 체력 -2, 이동속도 +2 증가 |
| `blood_contract` | 피의 계약 | special | 적 20명 처치마다 최대 체력 +1 및 회복 (최대 +4), 완료 전 받는 피해 1.25배·80킬 완료 시 페널티 해제 |
| `hyperplasia_heart` | 과증식 심장 | special | 잃은 체력에 비례해 기본 공격 피해 증가 (최대 +3) |
| `decay_organ` | 부패 장기 | special | 전투 시간 90초마다 기본 공격 피해 +0.5 (최대 +3) |
| `rupture_muscle` | 파열 근육 | special | 공격 2회마다 기본 공격 피해 +1·이동속도 -0.15 (최대 3중첩) |
| `imperfect_regeneration` | 불완전 재생 | special | 최대 체력 -2, 피격 2초 후 체력 +1 회복 (15초 쿨타임) |
| `severance_reflex` | 절단 반사 | special | 피격 후 5초간 기본 공격 피해 +3 |
| `bio_gamble` | 생체 도박 | special | 기본 성장량 보장, 30% 확률로 성장량 2배 |
| `exoskeleton` | 외골격 | special | 받는 피해 25% 감소, 대신 이동속도 -1.5 |
| `platelet_membrane` | 혈소판 막 | special | 피해 1을 흡수하는 보호막 (소진 후 20초에 재생성) |
| `recovery_factor` | 회복 인자 | special | 전투 시간 45초마다 체력 +1 회복 |
| `reflective_skin` | 반사 피부 | special | 피격 시 실제 받은 피해의 75% 반사 |
| `bio_barrier` | 생체 장막 | special | 정지 0.5초마다 받는 피해 10% 감소 (최대 30%) |
| `split_regeneration` | 분열 재생 | special | 한 런에 한 번, 체력이 0이 되기 직전 체력 4로 부활하고 1.5초 무적 |
| `infected_host` | 감염 숙주 | special | 잡몹 처치 시 15% 확률로 6초간 30% 피해의 아군 생성 (최대 2명) |
| `spore_colony` | 포자 군집 | special | 일정 시간마다 적에게 달려드는 작은 포자 생명체 소환 |
| `blood_drone` | 혈액 드론 | special | 1초마다 가까운 적에게 공격력의 25% 피해 |
| `guardian_organ` | 수호 장기 | special | 플레이어 주변을 맴돌며 4초마다 적 투사체 하나 방어 |
| `tentacle_colony` | 촉수 군체 | special | 3초마다 적 2명에게 1.2초간 50% 둔화와 10% 피해 |
| `electric_neural_network` | 전기 신경망 | special | 적 처치 시 최대 3명에게 공격력 40%의 연쇄 전류 (최소 피해 1, 5초 쿨타임) |
| `infection_transference` | 감염 전이 | special | 적 처치 시 주변 3명에게 3초간 초당 공격력 15% 감염 피해 (최소 0.5, 5초 쿨타임) |
| `macrophage` | 대식 세포 | special | 적 처치 시 5초간 공격력 +0.75 (최대 3중첩) |
| `gluttonous_organ` | 폭식 장기 | special | 적 처치 시 3초 동안 이동속도 증가 (최대 4스택) |
| `heart_sniper` | 심장 저격 | special | 체력 60% 이상인 적에게 직접 공격 피해 25% 증가 |
| `bloodflow_acceleration` | 혈류 가속 | special | 보스·엘리트 근처에서 공격속도 25% 증가 |
| `focused_nerve` | 집중 신경 | special | 주변 적 1명 이하일 때 기본 공격 피해 +2.5, 2~3명일 때 +1.25 |
| `execution_instinct` | 처형 본능 | special | 체력 30% 미만 적을 35% 확률로 처형 (보스·엘리트는 추가 피해 100%) |
| `berserk_cell` | 광폭 세포 | special | 보스전 진입 시 15초간 공격력 +0.5, 이동속도 +0.5, 공격속도 +25% |
| `unstable_cell` | 불안정 세포 | special | 투사체 속도 50~150%, 느린 탄 30%는 피해 130% (광선도 30% 확률로 피해 130%) |
| `grotesque_growth` | 기괴 성장 | special | 10초마다 소형화·이동속도 +1 또는 대형화·공격력 +2·이동속도 -0.25 |
| `mutation_rampage` | 돌연변이 폭주 | special | 15초마다 10초간 공격력 +2·이동속도 +1.5·공격속도 +30% 중 하나 (약화 없음) |
| `parasitic_bomb` | 기생 폭탄 | special | 적 처치 시 20% 확률로 처치한 적 위치에 반경 4·공격력 100% 폭발 |
| `frenzy_hormone` | 광란 호르몬 | special | 피격 시 공격력 +2·이동속도 +1.5·공격속도 +30% 중 하나 (5초 지속, 8초 쿨타임) |
| `dense_muscle` | 응축 근육 | repeatable | 공격력 +1 (중복 획득 시 누적) |
| `hardened_muscle` | 경화 근육 | repeatable | 공격력 +2 (중복 획득 시 누적) |
| `vital_cell` | 생명 세포 | repeatable | 최대 체력 +1 (반 칸), 획득 시 체력 +1 회복 (중복 누적) |
| `vital_organ` | 생명 장기 | repeatable | 최대 체력 +2 (한 칸), 획득 시 체력 +2 회복 (중복 누적) |
| `swift_cell` | 신속 세포 | repeatable | 공격속도 +15% (중복 획득 시 합산) |
| `elastic_fiber` | 탄성 섬유 | repeatable | 이동속도 +0.5 (중복 획득 시 누적) |
| `elongated_fiber` | 신장 섬유 | repeatable | 공격 범위 +10% (중복 획득 시 합산) |
| `active_fiber` | 활성 섬유 | repeatable | 이동속도 +1 (중복 획득 시 누적) |

## 설명 경로

RebuildCatalog가 정의의 설명을 SetDescription으로 넣어 Custom 모드가 되고, ReadModel은 Custom 원문을 반환한다. 따라서 자산에 저장된 이전 설명과 실제 런타임 카드의 문구를 같은 값으로 간주하지 않는다. 이는 정적 호출 경로이며 실제 UI 관측은 아니다.

### Assets/_Project/Art/Generated/FinalBoss/FinalBossPlayerFallback.prefab (60 entries)

| ID | 저장 설명 | 정규화 이후 카탈로그 설명 | 문자열 일치 |
| --- | --- | --- | --- |
| `double_core` | 발사체 2개 발사 (각 75% 피해) | 발사체 2개 발사 (각 70% 피해, 삼중핵과 함께 보유 시 4발·각 50%) | false |
| `triple_core` | 발사체 3개 발사 (각 55% 피해) | 발사체 3개 발사 (각 50% 피해, 이중핵과 함께 보유 시 4발) | false |
| `homing_cell` | 적을 추적하는 유도 투사체 | 적을 추적하는 유도 투사체 (광선은 전방 45도 안의 가까운 적을 조준) | false |
| `hypertrophy_cell` | 투사체 크기·충돌 범위 45%, 사거리 25% 증가 | 투사체 크기·충돌 범위 45%, 사거리 25% 증가 (광선 폭·사거리에도 적용) | false |
| `reflux_organ` | 왕복 경로마다 최대 3명 타격, 복귀 중 같은 적 재적중 시 75% 피해 | 왕복 경로마다 최대 3명 타격, 복귀 피해 60% (광선 사용 시 피해 +20%) | false |
| `piercing_mucus` | 최대 3명 관통, 관통할 때마다 피해 25% 감소 | 최대 3명 관통, 관통마다 피해 25% 감소 (광선 사용 시 피해 +20%) | false |
| `laryngeal_nerve` | 뒤쪽으로 추가 투사체 발사 | 뒤쪽으로 75% 피해의 추가 투사체 발사 | false |
| `beam_organ` | 80% 피해의 관통 광선 공격 (다중핵·후방 발사·세포 증식 적용) | 80% 피해의 관통 광선 공격 (다중핵·후방·증식·분열·폭발 적용, 궤도 효과는 광선 보너스로 전환) | false |
| `split_tissue` | 적 명중 시 양옆으로 각각 50% 피해의 추가 투사체 생성 | 적 명중 시 양옆으로 각각 35% 피해의 추가 투사체 생성 (추가 분열 없음) | false |
| `explosive_blood_cell` | 원거리 피해가 50% 감소하고 범위 폭발 공격으로 변경 | 원거리 직접 피해 70%, 주변 적에게 같은 피해의 폭발 공격 | false |
| `acidic_rupture` | 적중 위치에 4초간 1초마다 0.5 피해를 주는 산성 장판 생성 (동시에 최대 2개) | 적중 위치에 4초간 초당 0.5 피해의 산성 장판 생성 (최대 2개, 근처 장판은 지속 갱신) | false |
| `cell_proliferation` | 일정 확률로 공격이 한 번 더 발동 | 공격마다 25% 확률로 0.5초 후 70% 피해의 추가 공격 | false |
| `pulse_bullet` | 투사체가 이동하며 크기와 실제 충돌 범위가 증가하거나 감소 | 투사체가 이동하며 크기와 충돌 범위가 변화 (광선 사용 시 폭 +20%) | false |
| `vascular_reflection` | 벽에 튕기는 반사 투사체 | 벽에 튕기는 반사 투사체 (광선 사용 시 피해 +15%) | false |
| `toxic_mucosa` | 적중 시 4초간 1초마다 적중 피해의 20% 중독 피해 | 적중 시 4초간 1초마다 적중 피해의 15% 중독 피해 (지속 갱신, 강한 중독 유지) | false |
| `freezing_nerve` | 공격 적중 시 2초간 적 이동속도 30% 감소 | 공격 적중 시 2초간 적 이동속도 30% 감소 | true |
| `hemorrhage_organ` | 적중 시 3.5초간 0.8초마다 적중 피해의 18% 출혈 피해 | 적중 시 3.2초간 0.8초마다 적중 피해의 15% 출혈 피해 (지속 갱신, 강한 출혈 유지) | false |
| `overheated_organ` | 연속 공격마다 공격속도 +10% (10중첩 시 주변 150% 피해, 자신 1 피해) | 연속 공격마다 공격속도 +6% (10중첩 시 주변 150% 피해 후 중첩 초기화, 자해 없음) | false |
| `mutant_eye` | 발사 방향이 좌우 40도 내에서 무작위 변화, 공격력 +2 | 발사 방향이 좌우 20도 내에서 무작위 변화, 기본 공격 피해 +2.5 | false |
| `organ_tentacle` | 주변 적 최대 2명을 1.2초마다 30% 피해로 공격, 기본 공격 피해 20% 감소 | 주변 적 최대 2명을 1.2초마다 공격력의 30% 피해로 자동 공격 | false |
| `rampage_bloodflow` | 이동 8초마다 공격력 +1 (최대 +2), 정지 시 4초마다 감소 | 이동 6초마다 기본 공격 피해 +0.75 (최대 +2.25), 정지 시 4초마다 감소 | false |
| `muscle_spasm` | 근접 공격 범위 1.7배, 공격속도 20% 감소 | 근접 공격 범위 1.7배, 근접 공격속도 20% 감소 (원거리 공속 유지) | false |
| `unstable_core` | 5초마다 기본 공격 피해가 60~160% 사이에서 변경 | 5초마다 기본 공격 피해가 90~150% 사이에서 변경 | false |
| `bio_resonance` | 3초 내 같은 적 연속 공격 시 피해 +15% (최대 +45%) | 3초 내 같은 적 연속 공격 시 피해 +10% (최대 +30%) | false |
| `blood_pressure_burst` | 잃은 체력 10%당 공격속도 +6% (최대 +60%) | 잃은 체력 10%당 공격속도 +6% (최대 +54%) | false |
| `void_cell` | 공격 시 20% 확률로 적 주변에서 85% 피해의 추가 탄환 생성 | 공격 시 20% 확률로 적 주변에서 70% 피해의 추가 탄환 생성 | false |
| `forbidden_growth` | 체력 -3, 공격력 +2 증가 | 최대 체력 -2, 공격력 +3 | false |
| `overclock_nerve` | 체력 -2, 이동속도 +2 증가 | 최대 체력 -2, 이동속도 +2 증가 | false |
| `blood_contract` | 적 20명 처치 시 체력 +1 (최대 +5), 받는 피해 1.3배 | 적 20명 처치마다 최대 체력 +1 및 회복 (최대 +4), 완료 전 받는 피해 1.25배·80킬 완료 시 페널티 해제 | false |
| `hyperplasia_heart` | 잃은 체력에 비례해 공격력 증가 (최대 +2) | 잃은 체력에 비례해 기본 공격 피해 증가 (최대 +3) | false |
| `decay_organ` | 3분마다 공격력 +1 (최대 +2) | 전투 시간 90초마다 기본 공격 피해 +0.5 (최대 +3) | false |
| `rupture_muscle` | 공격 2회마다 공격력 +0.5·이동속도 -0.25 (최대 3중첩) | 공격 2회마다 기본 공격 피해 +1·이동속도 -0.15 (최대 3중첩) | false |
| `imperfect_regeneration` | 체력 -2, 피격 2초 후 체력 +1 회복 (10초 쿨타임) | 최대 체력 -2, 피격 2초 후 체력 +1 회복 (15초 쿨타임) | false |
| `severance_reflex` | 피격 후 2초간 공격력 +2 | 피격 후 5초간 기본 공격 피해 +3 | false |
| `bio_gamble` | 레벨업 선택 시 성장량이 0~+2 범위에서 무작위 결정 | 기본 성장량 보장, 30% 확률로 성장량 2배 | false |
| `exoskeleton` | 받는 피해 25% 감소, 대신 이동속도 -1.5 | 받는 피해 25% 감소, 대신 이동속도 -1.5 | true |
| `platelet_membrane` | 20초마다 피해 1을 막는 보호막 생성 | 피해 1을 흡수하는 보호막 (소진 후 20초에 재생성) | false |
| `recovery_factor` | 30초마다 체력 +1 회복 | 전투 시간 45초마다 체력 +1 회복 | false |
| `reflective_skin` | 피격 시 실제 받은 피해의 75% 반사 | 피격 시 실제 받은 피해의 75% 반사 | true |
| `bio_barrier` | 정지 1.5초마다 받는 피해 10% 감소 (최대 40%) | 정지 0.5초마다 받는 피해 10% 감소 (최대 30%) | false |
| `split_regeneration` | 체력 0이 될 때 작은 체력으로 부활 | 한 런에 한 번, 체력이 0이 되기 직전 체력 4로 부활하고 1.5초 무적 | false |
| `infected_host` | 잡몹 처치 시 15% 확률로 6초간 35% 피해의 아군 생성 (최대 2명) | 잡몹 처치 시 15% 확률로 6초간 30% 피해의 아군 생성 (최대 2명) | false |
| `spore_colony` | 일정 시간마다 적에게 달려드는 작은 포자 생명체 소환 | 일정 시간마다 적에게 달려드는 작은 포자 생명체 소환 | true |
| `blood_drone` | 1초마다 가까운 적에게 공격력의 30% 피해 | 1초마다 가까운 적에게 공격력의 25% 피해 | false |
| `guardian_organ` | 플레이어 주변을 맴돌며 3.5초마다 적 투사체 하나 방어 | 플레이어 주변을 맴돌며 4초마다 적 투사체 하나 방어 | false |
| `tentacle_colony` | 3초마다 적 2명에게 1.2초간 60% 둔화와 10% 피해 | 3초마다 적 2명에게 1.2초간 50% 둔화와 10% 피해 | false |
| `electric_neural_network` | 적 처치 시 최대 3명에게 피해 1의 연쇄 전류 (5초 쿨타임) | 적 처치 시 최대 3명에게 공격력 40%의 연쇄 전류 (최소 피해 1, 5초 쿨타임) | false |
| `infection_transference` | 적 처치 시 주변 3명에게 3초간 초당 0.5 감염 피해 (5초 쿨타임) | 적 처치 시 주변 3명에게 3초간 초당 공격력 15% 감염 피해 (최소 0.5, 5초 쿨타임) | false |
| `macrophage` | 적 처치 시 5초간 공격력 +0.5 (최대 3중첩) | 적 처치 시 5초간 공격력 +0.75 (최대 3중첩) | false |
| `gluttonous_organ` | 적 처치 시 3초 동안 이동속도 증가 (최대 4스택) | 적 처치 시 3초 동안 이동속도 증가 (최대 4스택) | true |
| `heart_sniper` | 체력 60% 이상인 적에게 직접 공격 피해 35% 증가 | 체력 60% 이상인 적에게 직접 공격 피해 25% 증가 | false |
| `bloodflow_acceleration` | 보스·엘리트 근처에서 공격속도 35% 증가 | 보스·엘리트 근처에서 공격속도 25% 증가 | false |
| `focused_nerve` | 주변 적 1명 이하일 때 공격력 +0.75, 2~3명일 때 +0.5 | 주변 적 1명 이하일 때 기본 공격 피해 +2.5, 2~3명일 때 +1.25 | false |
| `execution_instinct` | 체력 20% 미만 적을 20% 확률로 처형 (보스·엘리트는 추가 피해 50%) | 체력 30% 미만 적을 35% 확률로 처형 (보스·엘리트는 추가 피해 100%) | false |
| `berserk_cell` | 보스전 진입 시 15초간 공격력 +0.75, 이동속도 +0.5, 공격속도 +30% | 보스전 진입 시 15초간 공격력 +0.5, 이동속도 +0.5, 공격속도 +25% | false |
| `unstable_cell` | 투사체 속도 50~150%, 80% 이하의 느린 탄은 피해 150% | 투사체 속도 50~150%, 느린 탄 30%는 피해 130% (광선도 30% 확률로 피해 130%) | false |
| `grotesque_growth` | 10초마다 소형화·이동속도 +1 또는 대형화·공격력 +1·이동속도 -0.5 | 10초마다 소형화·이동속도 +1 또는 대형화·공격력 +2·이동속도 -0.25 | false |
| `mutation_rampage` | 15초마다 7초간 무작위 스탯 버프 또는 디버프 | 15초마다 10초간 공격력 +2·이동속도 +1.5·공격속도 +30% 중 하나 (약화 없음) | false |
| `parasitic_bomb` | 적 처치 시 20% 확률로 반경 4에 공격력 150% 폭발 | 적 처치 시 20% 확률로 처치한 적 위치에 반경 4·공격력 100% 폭발 | false |
| `frenzy_hormone` | 피격 시 무작위 능력 +0.5~1 (3초 지속, 8초 쿨타임) | 피격 시 공격력 +2·이동속도 +1.5·공격속도 +30% 중 하나 (5초 지속, 8초 쿨타임) | false |
### Assets/_Project/Scenes/Hub.unity (60 entries)

| ID | 저장 설명 | 정규화 이후 카탈로그 설명 | 문자열 일치 |
| --- | --- | --- | --- |
| `double_core` | 발사체 2개 발사 (각 75% 피해) | 발사체 2개 발사 (각 70% 피해, 삼중핵과 함께 보유 시 4발·각 50%) | false |
| `triple_core` | 발사체 3개 발사 (각 55% 피해) | 발사체 3개 발사 (각 50% 피해, 이중핵과 함께 보유 시 4발) | false |
| `homing_cell` | 적을 추적하는 유도 투사체 | 적을 추적하는 유도 투사체 (광선은 전방 45도 안의 가까운 적을 조준) | false |
| `hypertrophy_cell` | 투사체 크기·충돌 범위 45%, 사거리 25% 증가 | 투사체 크기·충돌 범위 45%, 사거리 25% 증가 (광선 폭·사거리에도 적용) | false |
| `reflux_organ` | 왕복 경로마다 최대 3명 타격, 복귀 중 같은 적 재적중 시 75% 피해 | 왕복 경로마다 최대 3명 타격, 복귀 피해 60% (광선 사용 시 피해 +20%) | false |
| `piercing_mucus` | 최대 3명 관통, 관통할 때마다 피해 25% 감소 | 최대 3명 관통, 관통마다 피해 25% 감소 (광선 사용 시 피해 +20%) | false |
| `laryngeal_nerve` | 뒤쪽으로 추가 투사체 발사 | 뒤쪽으로 75% 피해의 추가 투사체 발사 | false |
| `beam_organ` | 80% 피해의 관통 광선 공격 (다중핵·후방 발사·세포 증식 적용) | 80% 피해의 관통 광선 공격 (다중핵·후방·증식·분열·폭발 적용, 궤도 효과는 광선 보너스로 전환) | false |
| `split_tissue` | 적 명중 시 양옆으로 각각 50% 피해의 추가 투사체 생성 | 적 명중 시 양옆으로 각각 35% 피해의 추가 투사체 생성 (추가 분열 없음) | false |
| `explosive_blood_cell` | 원거리 피해가 50% 감소하고 범위 폭발 공격으로 변경 | 원거리 직접 피해 70%, 주변 적에게 같은 피해의 폭발 공격 | false |
| `acidic_rupture` | 적중 위치에 4초간 1초마다 0.5 피해를 주는 산성 장판 생성 (동시에 최대 2개) | 적중 위치에 4초간 초당 0.5 피해의 산성 장판 생성 (최대 2개, 근처 장판은 지속 갱신) | false |
| `cell_proliferation` | 일정 확률로 공격이 한 번 더 발동 | 공격마다 25% 확률로 0.5초 후 70% 피해의 추가 공격 | false |
| `pulse_bullet` | 투사체가 이동하며 크기와 실제 충돌 범위가 증가하거나 감소 | 투사체가 이동하며 크기와 충돌 범위가 변화 (광선 사용 시 폭 +20%) | false |
| `vascular_reflection` | 벽에 튕기는 반사 투사체 | 벽에 튕기는 반사 투사체 (광선 사용 시 피해 +15%) | false |
| `toxic_mucosa` | 적중 시 4초간 1초마다 적중 피해의 20% 중독 피해 | 적중 시 4초간 1초마다 적중 피해의 15% 중독 피해 (지속 갱신, 강한 중독 유지) | false |
| `freezing_nerve` | 공격 적중 시 2초간 적 이동속도 30% 감소 | 공격 적중 시 2초간 적 이동속도 30% 감소 | true |
| `hemorrhage_organ` | 적중 시 3.5초간 0.8초마다 적중 피해의 18% 출혈 피해 | 적중 시 3.2초간 0.8초마다 적중 피해의 15% 출혈 피해 (지속 갱신, 강한 출혈 유지) | false |
| `overheated_organ` | 연속 공격마다 공격속도 +10% (10중첩 시 주변 150% 피해, 자신 1 피해) | 연속 공격마다 공격속도 +6% (10중첩 시 주변 150% 피해 후 중첩 초기화, 자해 없음) | false |
| `mutant_eye` | 발사 방향이 좌우 40도 내에서 무작위 변화, 공격력 +2 | 발사 방향이 좌우 20도 내에서 무작위 변화, 기본 공격 피해 +2.5 | false |
| `organ_tentacle` | 주변 적 최대 2명을 1.2초마다 30% 피해로 공격, 기본 공격 피해 20% 감소 | 주변 적 최대 2명을 1.2초마다 공격력의 30% 피해로 자동 공격 | false |
| `rampage_bloodflow` | 이동 8초마다 공격력 +1 (최대 +2), 정지 시 4초마다 감소 | 이동 6초마다 기본 공격 피해 +0.75 (최대 +2.25), 정지 시 4초마다 감소 | false |
| `muscle_spasm` | 근접 공격 범위 1.7배, 공격속도 20% 감소 | 근접 공격 범위 1.7배, 근접 공격속도 20% 감소 (원거리 공속 유지) | false |
| `unstable_core` | 5초마다 기본 공격 피해가 60~160% 사이에서 변경 | 5초마다 기본 공격 피해가 90~150% 사이에서 변경 | false |
| `bio_resonance` | 3초 내 같은 적 연속 공격 시 피해 +15% (최대 +45%) | 3초 내 같은 적 연속 공격 시 피해 +10% (최대 +30%) | false |
| `blood_pressure_burst` | 잃은 체력 10%당 공격속도 +6% (최대 +60%) | 잃은 체력 10%당 공격속도 +6% (최대 +54%) | false |
| `void_cell` | 공격 시 20% 확률로 적 주변에서 85% 피해의 추가 탄환 생성 | 공격 시 20% 확률로 적 주변에서 70% 피해의 추가 탄환 생성 | false |
| `forbidden_growth` | 체력 -3, 공격력 +2 증가 | 최대 체력 -2, 공격력 +3 | false |
| `overclock_nerve` | 체력 -2, 이동속도 +2 증가 | 최대 체력 -2, 이동속도 +2 증가 | false |
| `blood_contract` | 적 20명 처치 시 체력 +1 (최대 +5), 받는 피해 1.3배 | 적 20명 처치마다 최대 체력 +1 및 회복 (최대 +4), 완료 전 받는 피해 1.25배·80킬 완료 시 페널티 해제 | false |
| `hyperplasia_heart` | 잃은 체력에 비례해 공격력 증가 (최대 +2) | 잃은 체력에 비례해 기본 공격 피해 증가 (최대 +3) | false |
| `decay_organ` | 3분마다 공격력 +1 (최대 +2) | 전투 시간 90초마다 기본 공격 피해 +0.5 (최대 +3) | false |
| `rupture_muscle` | 공격 2회마다 공격력 +0.5·이동속도 -0.25 (최대 3중첩) | 공격 2회마다 기본 공격 피해 +1·이동속도 -0.15 (최대 3중첩) | false |
| `imperfect_regeneration` | 체력 -2, 피격 2초 후 체력 +1 회복 (10초 쿨타임) | 최대 체력 -2, 피격 2초 후 체력 +1 회복 (15초 쿨타임) | false |
| `severance_reflex` | 피격 후 2초간 공격력 +2 | 피격 후 5초간 기본 공격 피해 +3 | false |
| `bio_gamble` | 레벨업 선택 시 성장량이 0~+2 범위에서 무작위 결정 | 기본 성장량 보장, 30% 확률로 성장량 2배 | false |
| `exoskeleton` | 받는 피해 25% 감소, 대신 이동속도 -1.5 | 받는 피해 25% 감소, 대신 이동속도 -1.5 | true |
| `platelet_membrane` | 20초마다 피해 1을 막는 보호막 생성 | 피해 1을 흡수하는 보호막 (소진 후 20초에 재생성) | false |
| `recovery_factor` | 30초마다 체력 +1 회복 | 전투 시간 45초마다 체력 +1 회복 | false |
| `reflective_skin` | 피격 시 실제 받은 피해의 75% 반사 | 피격 시 실제 받은 피해의 75% 반사 | true |
| `bio_barrier` | 정지 1.5초마다 받는 피해 10% 감소 (최대 40%) | 정지 0.5초마다 받는 피해 10% 감소 (최대 30%) | false |
| `split_regeneration` | 체력 0이 될 때 작은 체력으로 부활 | 한 런에 한 번, 체력이 0이 되기 직전 체력 4로 부활하고 1.5초 무적 | false |
| `infected_host` | 잡몹 처치 시 15% 확률로 6초간 35% 피해의 아군 생성 (최대 2명) | 잡몹 처치 시 15% 확률로 6초간 30% 피해의 아군 생성 (최대 2명) | false |
| `spore_colony` | 일정 시간마다 적에게 달려드는 작은 포자 생명체 소환 | 일정 시간마다 적에게 달려드는 작은 포자 생명체 소환 | true |
| `blood_drone` | 1초마다 가까운 적에게 공격력의 30% 피해 | 1초마다 가까운 적에게 공격력의 25% 피해 | false |
| `guardian_organ` | 플레이어 주변을 맴돌며 3.5초마다 적 투사체 하나 방어 | 플레이어 주변을 맴돌며 4초마다 적 투사체 하나 방어 | false |
| `tentacle_colony` | 3초마다 적 2명에게 1.2초간 60% 둔화와 10% 피해 | 3초마다 적 2명에게 1.2초간 50% 둔화와 10% 피해 | false |
| `electric_neural_network` | 적 처치 시 최대 3명에게 피해 1의 연쇄 전류 (5초 쿨타임) | 적 처치 시 최대 3명에게 공격력 40%의 연쇄 전류 (최소 피해 1, 5초 쿨타임) | false |
| `infection_transference` | 적 처치 시 주변 3명에게 3초간 초당 0.5 감염 피해 (5초 쿨타임) | 적 처치 시 주변 3명에게 3초간 초당 공격력 15% 감염 피해 (최소 0.5, 5초 쿨타임) | false |
| `macrophage` | 적 처치 시 5초간 공격력 +0.5 (최대 3중첩) | 적 처치 시 5초간 공격력 +0.75 (최대 3중첩) | false |
| `gluttonous_organ` | 적 처치 시 3초 동안 이동속도 증가 (최대 4스택) | 적 처치 시 3초 동안 이동속도 증가 (최대 4스택) | true |
| `heart_sniper` | 체력 60% 이상인 적에게 직접 공격 피해 35% 증가 | 체력 60% 이상인 적에게 직접 공격 피해 25% 증가 | false |
| `bloodflow_acceleration` | 보스·엘리트 근처에서 공격속도 35% 증가 | 보스·엘리트 근처에서 공격속도 25% 증가 | false |
| `focused_nerve` | 주변 적 1명 이하일 때 공격력 +0.75, 2~3명일 때 +0.5 | 주변 적 1명 이하일 때 기본 공격 피해 +2.5, 2~3명일 때 +1.25 | false |
| `execution_instinct` | 체력 20% 미만 적을 20% 확률로 처형 (보스·엘리트는 추가 피해 50%) | 체력 30% 미만 적을 35% 확률로 처형 (보스·엘리트는 추가 피해 100%) | false |
| `berserk_cell` | 보스전 진입 시 15초간 공격력 +0.75, 이동속도 +0.5, 공격속도 +30% | 보스전 진입 시 15초간 공격력 +0.5, 이동속도 +0.5, 공격속도 +25% | false |
| `unstable_cell` | 투사체 속도 50~150%, 80% 이하의 느린 탄은 피해 150% | 투사체 속도 50~150%, 느린 탄 30%는 피해 130% (광선도 30% 확률로 피해 130%) | false |
| `grotesque_growth` | 10초마다 소형화·이동속도 +1 또는 대형화·공격력 +1·이동속도 -0.5 | 10초마다 소형화·이동속도 +1 또는 대형화·공격력 +2·이동속도 -0.25 | false |
| `mutation_rampage` | 15초마다 7초간 무작위 스탯 버프 또는 디버프 | 15초마다 10초간 공격력 +2·이동속도 +1.5·공격속도 +30% 중 하나 (약화 없음) | false |
| `parasitic_bomb` | 적 처치 시 20% 확률로 반경 4에 공격력 150% 폭발 | 적 처치 시 20% 확률로 처치한 적 위치에 반경 4·공격력 100% 폭발 | false |
| `frenzy_hormone` | 피격 시 무작위 능력 +0.5~1 (3초 지속, 8초 쿨타임) | 피격 시 공격력 +2·이동속도 +1.5·공격속도 +30% 중 하나 (5초 지속, 8초 쿨타임) | false |

## 판단이 필요한 부분

- V01 Numeric source of truth: Choose intended values; do not auto-copy either side.
- V02 Custom description normalization: Choose/verify runtime values and displayed text together. Serialized old text is not the resulting card text.
- V03 Numeric fields versus runtime outcomes: A raw difference does not prove an active gameplay difference; follow execution and run Unity.
- V04 Notion source versus current catalog: Different wording is not automatically a numerical contradiction. Resolve known specific rules individually.

## 검증 한계

- No Unity compile/play/load or UI execution.
- Static source parser supports literal serialized float/int/double defaults and emitted Unity YAML; unsupported numeric initializers are fatal.
- Missing direct serialized values are C# default candidates, not a guarantee of loaded runtime state.
- Prefab instance overrides are detected but not resolved; binary serialized assets mark coverage incomplete.
- Runtime-reference-found is lexical, not proof a branch executes. No-runtime-reference-found does not prove reflection/dynamic use is impossible.
- Different source/catalog descriptions are preserved but not automatically classified as semantic discrepancies.
- Dynamically created components are not serialized components and are outside the asset scan.
