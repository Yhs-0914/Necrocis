# main 구현 기준 조사 — 2026-11-15

기준 커밋: `9da7988430a83ae477a92ce78c7f4df9440e278a`. [적용 방향 문서](IMPLEMENTATION_DIRECTION_2026-11-15.md)와 [현재 122종 검토표](ITEM_REVIEW_2026-11-15.md)의 코드 근거이다. 정적 소스 확인과 이번에 실행한 검사, 과거 기록을 구분한다.

이 문서는 최초 조사 당시 main의 구현 사실을 보존한다. 후속 문서 개정에서 제외한 항목도 게임 코드에는 아직 남아 있으므로 아래 68종·소환 구현 기록을 삭제하지 않는다. 현재 적용 범위는 위 방향 문서와 122종 검토표를 따른다. 이번 개정은 문서 링크·범위 안내만 갱신했으며 코드 재검증이나 구현 변경은 수행하지 않았다.

후속 실행 결과: [W0 결과 보고서](W0/RESULTS.md). 아래의 미실행 표시는 최초 정적 조사 시점의 기록이며, W0에서 실제 수행한 검사와 수치 선택 대기는 별도 보고서를 우선한다.

## 동기화와 코드 범위

`git fetch origin main` → 별도 worktree 생성 → `git pull --ff-only origin main`을 수행해 HEAD와 origin/main의 일치를 확인했다. 기존 dirty worktree는 보존했다. main에는 의존성 분리 `9210298`, 밸런스 변경 `3d16e4b`, PR #12 병합 `9da7988`이 포함된다.

Unity 버전은 [ProjectVersion.txt](../../ProjectSettings/ProjectVersion.txt), 활성 씬 7개는 [EditorBuildSettings.asset](../../ProjectSettings/EditorBuildSettings.asset)에서 확인했다. 범위는 아이템을 받는 시작/지역/최종전과 관련된 전투·보상·저장 경로이다. 전체 게임의 모든 기능을 실행 검증한 감사는 아니다.

## 현재 아이템 구현

- 코드 카탈로그는 특수 60종 + 반복 스탯 8종 = 고유 ID 68종. `Assets/_Project/Scripts/Gameplay/Items/ItemDefinition.cs:23`부터 `:82`, `:91`부터 `:97`; `PlayerStatItemCatalog.cs:28`부터 `:39`. Node 정규식 추출로 개수·ID 유일성 재확인. `Editor/ItemBalanceReviewChecks.cs:68`도 68종을 기대한다.
- 특수 60종의 Category는 모두 `BasicProjectile`. enum은 BasicProjectile / AttackStyle / HighRiskHighReturn / SurvivalDefense / SummonPet / ChainClear / BossSpecialized / FunRandom 8개(`PlayerItemCategory.cs:3`). Notion 범주 매핑이 필요하다. 반복 스탯은 MaxHealth만 SurvivalDefense, 나머지 AttackStyle로 임시 매핑(`ItemDefinition.cs:95`). 카테고리는 획득 SFX/VFX에도 사용(`WorldItemRewardChoice.cs:37`).
- 반복 스탯 8개는 `dense_muscle`, `hardened_muscle`, `vital_cell`, `vital_organ`, `swift_cell`, `elastic_fiber`, `elongated_fiber`, `active_fiber`. Notion과 같은 한글 이름이어도 ID가 다를 수 있어 저장 호환 매핑 필요.
- 기본 인벤토리는 무제한: `PlayerItemManager.cs:166` MaxItemSlots=int.MaxValue, `:168` IsFull=false. `maxItemSlots=3` 직렬화 필드는 실제 제한으로 작동하지 않는다. 특수 아이템 기본 중복 불가, 스탯 8종만 반복 가능(`:578`, `:600`).
- 구현은 개별 ScriptableObject 160개 구조가 아니라 중앙 ID 카탈로그 + ItemOwnershipTransitions / ItemAttackEffects / ItemTimedModifiers / ItemKillEffects / ItemCompanionRuntime으로 분할된 코드 실행이다. `PlayerItemBase` 선택적 구현 포트도 있으나 Hub의 특수 60개 implementation은 null이다. null만으로 미구현 판정하면 안 된다.
- Hub 씬에는 기존 특수 60개 entry와 아이콘 참조 60개가 직렬화되어 있다(`Scenes/Hub.unity:5672`). 런타임 EnsureTemplateCatalogEntries가 누락된 정의를 추가해 스탯 8개를 보충한다(`PlayerItemManager.cs:281`). 임의로 160종 정의를 추가하면 효과 구현 여부와 무관하게 획득 대상에 들어간다.
- 일반 적 아이템 드롭 0%, 엘리트 15%, 보스 확정 보상(`Core/Balance/CampaignRewardRules.cs:15`); 시작 보상은 직업 선택 후 접근 가능한 플레이어 타일에 생성(`WorldItemSpawner.Rewards.cs:24`). 시작 3선택은 전체 카탈로그 무작위(`CampaignRewardRules.cs:21`), 일반 3선택은 Attack/Survival/Utility 역할별 1개를 우선 배정(`:50`). 역할 미등록 ID는 Attack으로 분류(`:47`)되어 새 범주를 단순 추가하면 보상 편향이 생긴다.
- 저장은 ID 리스트에 더해 회복 인자·혈소판 막·부패 장기·피의 계약·분열 재생의 5종 고유 상태를 저장한다(`Execution/ItemTimedModifiers.cs:14`, `:23`; `Core/Contracts/SaveModels.cs:63`). 광폭 세포의 전투별 재발동 방지 이력은 별도로 `world.berserkEncounters`에 저장된다(`SaveModels.cs:139`, `SaveService.WorldRewards.cs:42`, `ItemTimedModifiers.cs:452`). 이는 버프 잔여시간 저장과 다르며, 나머지 아이템의 일시 상태가 모두 유지된다고 가정하면 안 된다. 알 수 없는 저장 ID는 복원 실패 경고 후 건너뛴다(`PlayerItemManager.cs:727`).
- 회복 인자/부패 장기의 전투 시간은 14m 이내 생존 적이 교전 상태이거나 최근 상호작용 5초 이내인지를 확인한다(`PlayerItemCombatEffects.cs:479`). 비전투 시 두 타이머만 pause한다(`:494`). 새 시간 조건은 '전투/실시간/정지 중/씬 전환' 의미를 명시해야 한다.
- 체력 피해/회복은 HealthEffectSource별 분수 잔여량·세대 검증 구조를 사용한다(`Core/Stats/CharacterStats.cs:312`, `:348`; `PlayerDamageCoordinator.cs:78`). 새 흡혈/자해/실드/회복 효과는 원시 HP 직접 변경보다 기존 파이프라인을 따라야 한다.

## 최근 main에 들어간 동작과 문서 수치

- 이중핵+삼중핵 동시 보유 시 4발, 광선+분열/폭발/비대/맥동/유도 조합과 관통·역류·반사 대체 보너스 경로가 있다. [ItemAttackEffects.cs](../../Assets/_Project/Scripts/Gameplay/Items/Execution/ItemAttackEffects.cs), [PlayerAttack.cs](../../Assets/_Project/Scripts/Gameplay/Player/Combat/PlayerAttack.cs)를 기준으로 다음 범주를 확장한다.
- 과열 폭발은 [ItemAttackEffects.cs](../../Assets/_Project/Scripts/Gameplay/Items/Execution/ItemAttackEffects.cs) 720행 부근에서 주변 피해만 처리한다. 구 직렬화 필드 `overheatExplosionSelfDamage=1`이 남아 있다는 사실만으로 현행 자해가 있다고 판정하지 않는다.
- 반면 장기 촉수 페널티는 같은 파일 284행에서 `organTentacleBaseAttackPenaltyMultiplier`를 실제로 곱한다. 코드 기본 1과 Hub 0.8의 차이는 실제 실행 수치 차이를 만들 수 있다.
- 금단 성장, 부패 장기, 폭주 혈류, 과증식 심장, 집중 신경, 대식 세포 등의 코드 보상이 개선되었다. 생체 도박은 1배 보장+30% 2배, 돌연변이 폭주는 약화 없이 버프를 선택한다. [11월 10일 변경 문서](../Balance/ITEM_CHANGES_2026-11-10.md)는 의도·과거 검증 이력으로 읽고, 모든 씬이 동기화되었다는 증거로 취급하지 않는다.
- `rampageMaxAttackBonus`, `decayOrganMaxAttackBonus`는 각각 중첩/횟수 경로를 함께 해석해야 한다. 아래 원시 필드 3/6을 그대로 최종 공격력 +3/+6이라고 읽지 않는다. 코드 보너스는 각각 중첩당 0.75/0.5다.
- 산성 장판의 근처 갱신과 최대 개수, 독/출혈의 강한 피해 유지 경로가 있다. 새 출처별 교체 기능이 이미 완성됐다는 뜻은 아니다.

## 실제 Hub와 C# 기본값 차이 60개

범위는 `PlayerItemCombatEffects`의 숫자 필드다. 아래는 **60개 아이템이 아니라 60개 필드 차이**이며, 모두를 실행 중 측정한 값으로 표현하지 않는다. [Hub.unity](../../Assets/_Project/Scenes/Hub.unity)의 해당 컴포넌트, [PlayerItemCombatEffects.cs](../../Assets/_Project/Scripts/Gameplay/Items/PlayerItemCombatEffects.cs), [FinalBossPlayerFallback.prefab](../../Assets/_Project/Art/Generated/FinalBoss/FinalBossPlayerFallback.prefab)을 대조했다. 이 60개 필드에서 fallback 값은 코드 기본값과 모두 일치했다. 따라서 fallback만 검사하면 Hub 차이를 놓칠 수 있다.

| 필드 | C# 기본 | Hub 저장값 | 최종전 fallback | Hub 줄 |
| --- | ---: | ---: | ---: | ---: |
| `doubleShotDamageMultiplier` | 0.7 | 0.75 | 0.7 | 6166 |
| `tripleShotDamageMultiplier` | 0.5 | 0.55 | 0.5 | 6167 |
| `backShotDamageMultiplier` | 0.75 | 0.9 | 0.75 | 6168 |
| `boomerangRepeatHitDamageMultiplier` | 0.6 | 0.75 | 0.6 | 6172 |
| `splitDamageMultiplier` | 0.35 | 0.5 | 0.35 | 6181 |
| `explosiveBloodCellRangedDamageMultiplier` | 0.7 | 0.5 | 0.7 | 6186 |
| `poisonTickDamageRatio` | 0.15 | 0.2 | 0.15 | 6192 |
| `bleedDuration` | 3.2 | 3.5 | 3.2 | 6195 |
| `bleedTickDamageRatio` | 0.15 | 0.18 | 0.15 | 6197 |
| `cellProliferationDamageMultiplier` | 0.7 | 0.9 | 0.7 | 6199 |
| `overheatPerStackAttackSpeedBonus` | 0.06 | 0.1 | 0.06 | 6205 |
| `overheatExplosionRadius` | 4 | 2.5 | 4 | 6207 |
| `mutantEyeAccuracyPenaltyAngle` | 20 | 40 | 20 | 6210 |
| `mutantEyeFlatDamageBonus` | 2.5 | 2 | 2.5 | 6211 |
| `organTentacleBaseAttackPenaltyMultiplier` | 1 | 0.8 | 1 | 6216 |
| `rampageMoveSecondsPerBonus` | 6 | 8 | 6 | 6217 |
| `rampageMaxAttackBonus` | 3 | 2 | 3 | 6218 |
| `unstableCoreMinAttackRatio` | 0.9 | 0.6 | 0.9 | 6222 |
| `unstableCoreMaxAttackRatio` | 1.5 | 1.6 | 1.5 | 6223 |
| `bioResonanceStackDamageBonus` | 0.1 | 0.15 | 0.1 | 6225 |
| `voidCellDamageMultiplier` | 0.7 | 0.85 | 0.7 | 6231 |
| `forbiddenGrowthMaxHealthPenalty` | 2 | 3 | 2 | 6233 |
| `forbiddenGrowthFlatAttackBonus` | 3 | 2 | 3 | 6234 |
| `bloodContractIncomingDamageMultiplier` | 1.25 | 1.3 | 1.25 | 6237 |
| `bloodContractMaxHealthGainCount` | 4 | 5 | 4 | 6240 |
| `hyperplasiaMissingHealthAttackBonusMax` | 3 | 2 | 3 | 6241 |
| `decayOrganSecondsPerAttackBonus` | 90 | 180 | 90 | 6242 |
| `decayOrganMaxAttackBonus` | 6 | 2 | 6 | 6243 |
| `ruptureMuscleAttackBonusPerStack` | 1 | 0.5 | 1 | 6244 |
| `ruptureMuscleMovePenaltyPerStack` | 0.15 | 0.25 | 0.15 | 6245 |
| `imperfectRegenCooldownDuration` | 15 | 10 | 15 | 6251 |
| `severanceReflexDuration` | 5 | 2 | 5 | 6252 |
| `severanceReflexFlatAttackBonus` | 3 | 2 | 3 | 6253 |
| `recoveryFactorInterval` | 45 | 30 | 45 | 6258 |
| `bioBarrierIdleSecondsPerStep` | 0.5 | 1.5 | 0.5 | 6261 |
| `bioBarrierMaxReduction` | 0.3 | 0.4 | 0.3 | 6263 |
| `splitRegenerationReviveHealth` | 4 | 2 | 4 | 6264 |
| `infectedHostDamageMultiplier` | 0.3 | 0.35 | 0.3 | 6267 |
| `bloodDroneDamageMultiplier` | 0.25 | 0.3 | 0.25 | 6279 |
| `guardianOrganCooldown` | 4 | 3.5 | 4 | 6283 |
| `tentacleSlowRatio` | 0.5 | 0.6 | 0.5 | 6287 |
| `macrophageAttackBonusPerStack` | 0.75 | 0.5 | 0.75 | 6301 |
| `heartSniperDamageBonusRatio` | 0.25 | 0.35 | 0.25 | 6307 |
| `bloodflowAccelerationAttackSpeedBonus` | 0.25 | 0.35 | 0.25 | 6309 |
| `focusedNerveHighAttackBonus` | 2.5 | 0.75 | 2.5 | 6311 |
| `focusedNerveLowAttackBonus` | 1.25 | 0.5 | 1.25 | 6312 |
| `executionInstinctHealthThreshold` | 0.3 | 0.2 | 0.3 | 6313 |
| `executionInstinctChance` | 0.35 | 0.2 | 0.35 | 6314 |
| `executionInstinctBossDamageMultiplier` | 2 | 1.5 | 2 | 6315 |
| `berserkCellAttackBonus` | 0.5 | 0.75 | 0.5 | 6317 |
| `berserkCellAttackSpeedBonus` | 0.25 | 0.3 | 0.25 | 6319 |
| `unstableCellSlowDamageMultiplier` | 1.3 | 1.5 | 1.3 | 6324 |
| `grotesqueGrowthLargeAttackBonus` | 2 | 1 | 2 | 6329 |
| `grotesqueGrowthLargeMovePenalty` | 0.25 | 0.5 | 0.25 | 6330 |
| `mutationRampageDuration` | 10 | 7 | 10 | 6332 |
| `mutationRampageAttackBuff` | 2 | 1 | 2 | 6334 |
| `mutationRampageMoveBuff` | 1.5 | 1 | 1.5 | 6335 |
| `mutationRampageAttackSpeedBuff` | 0.3 | 0.5 | 0.3 | 6336 |
| `parasiticBombDamageMultiplier` | 1 | 1.5 | 1 | 6342 |
| `frenzyHormoneDuration` | 5 | 3 | 5 | 6343 |

`Awake`/`BindRuntime`에 이 값을 자동으로 새 기본값으로 덮어쓰는 마이그레이션은 없다. [PlayerItemManager.cs](../../Assets/_Project/Scripts/Gameplay/Items/PlayerItemManager.cs) 270행의 `SetDescription`은 새 정의 문구를 Custom 모드로 지정한다. [ItemDescriptionReadModel.cs](../../Assets/_Project/Scripts/Gameplay/Items/ItemDescriptionReadModel.cs) 14행은 Custom 문구를 그대로 표시한다. 실제 효과·설명·씬 기본값을 함께 바로잡아야 한다.

## 신규 아이템이 따라야 할 현재 시스템 계약

| 시스템 | 확인한 계약 | 코드 근거 |
| --- | --- | --- |
| 공격 이벤트 | `DamageAccepted`는 gate 차단에도 발행, `DamageTaken`은 실제 적용 피해 양수 때 발행 | [EnemyCombat.cs](../../Assets/_Project/Scripts/Gameplay/Enemies/Core/Behaviors/EnemyCombat.cs) 257, 293행 |
| 피해 출처 | 피해·회복은 대상별 정수 HP+출처별 소수 잔여 누적. 풀 대상은 세대 확인 | [HealthDeltaAccumulator.cs](../../Assets/_Project/Scripts/Core/Stats/HealthDeltaAccumulator.cs) 42행, [HealthEffectSource.cs](../../Assets/_Project/Scripts/Core/Stats/HealthEffectSource.cs), EnemyCombat 251행 |
| 플레이어 피격 | 무적/대시 무적→아이템 감산·흡수→HP 적용→부활 또는 사망. bypass는 별도 경로 | [PlayerDamageCoordinator.cs](../../Assets/_Project/Scripts/Gameplay/Player/Runtime/PlayerDamageCoordinator.cs) 57, 78행 |
| 반사 | 현재 반사량은 감산·보호막 이후, HP 정수 누적 적용 전에 계산됨. ‘실제 HP 감소’ 계약과 같다고 가정하면 안 됨 | [ItemTimedModifiers.cs](../../Assets/_Project/Scripts/Gameplay/Items/Execution/ItemTimedModifiers.cs) 128–152행 |
| 처치 | 동기 재진입 차단 및 예약 후 피해 처리, 소환물은 경험치/보상 귀속하되 숙주 재소환 제한 | [ItemKillEffects.cs](../../Assets/_Project/Scripts/Gameplay/Items/ItemKillEffects.cs) 34,122행, EnemyCombat 242,308행 |
| 경험치 | 잡몹 경험치는 처치에서 직접 성장 시스템으로 지급. 수집 오브가 기본 경로에 없음 | EnemyCombat 321행, [WorldProgressAdapters.cs](../../Assets/_Project/Scripts/Core/Bootstrap/WorldProgressAdapters.cs) 121행 |
| 성장 | E/전직 Lv5, R Lv10; 성장 후보 수치와 직업 조건을 신규 보상 아이템과 대조 필요 | [LevelProgressionConfig.cs](../../Assets/_Project/Scripts/Gameplay/Player/Progression/LevelProgressionConfig.cs), [설정 자산](../../Assets/_Project/Resources/Balance/LevelProgressionConfig.asset) |
| 저장 | schema 2, 아이템 ID·5종 런타임 상태·런 부활 사용·출처별 잔여량. 광폭 세포의 전투 사용 이력도 world에 별도 저장. 새 아이템 상태 자동 저장 아님 | [SaveModels.cs](../../Assets/_Project/Scripts/Core/Contracts/SaveModels.cs), [SaveSchema.cs](../../Assets/_Project/Scripts/Core/Contracts/SaveSchema.cs) |
| 복원 | 생명주기→기본 스탯→성장→아이템→현재 HP→잔여량 순서 | [SessionSaveAdapter.cs](../../Assets/_Project/Scripts/Core/Save/SessionSaveAdapter.cs) 90행 |
| 사망/종료 | 노말은 런 유지와 허브 복귀, 하드는 현재 런 종료·아이템 제거 후 종료 스냅샷 유지. 새 게임에서 새 런 생성. 최종전 저장 후 복귀는 허브 | [SaveService.cs](../../Assets/_Project/Scripts/Core/Session/SaveService.cs) 256,276행, SessionSaveAdapter 67행, [GameplaySessionLifecycle.cs](../../Assets/_Project/Scripts/Core/Save/GameplaySessionLifecycle.cs) |

‘독/출혈을 더 강한 값으로 갱신’과 ‘아이템 교체 시 그 출처만 제거’는 다른 요구다. 새 교체 구현에서 다른 스킬의 상태까지 지우지 않는 검사와 기존 상태 갱신 회귀를 모두 수행한다.

## 이번 실행 결과와 검증 한계

- Node 정적 검증: 특수60+반복8=68 고유 ID, 노션160 고유 ID, 기존66 대응+미등록94, main 전용2, Hub 숫자 차이60을 확인했다.
- 도감과 이름이 같은 3개 ID의 매핑을 별도로 확인했다. 94개는 카탈로그 미등록이라는 뜻이며 모든 보조 코드가 0줄이라는 뜻은 아니다.
- 아래 계산 검사 프로젝트 빌드는 실제 실행했고 `CS2001` 2개로 실패했다. 실행 출력은 /tmp에만 생성했다.

```sh
dotnet build Tools/BalanceChecks/BalanceChecks.csproj --nologo \
  -p:BaseIntermediateOutputPath=/tmp/necrocis-baseline-audit/obj/ \
  -p:MSBuildProjectExtensionsPath=/tmp/necrocis-baseline-audit/obj/ \
  -p:OutputPath=/tmp/necrocis-baseline-audit/bin/
```

[BalanceChecks.csproj](../../Tools/BalanceChecks/BalanceChecks.csproj) 13/17행이 삭제된 `Core/Balance/CampaignBalanceMetrics.cs`, `Core/Types/BiomeType.cs`를 참조한다. 실제 위치는 `Core/Contracts`다. [Program.cs](../../Tools/BalanceChecks/Program.cs) 55/59/61행도 제거된 HP API를 참조하므로 경로 변경만으로 검사 복구가 끝난다고 보지 않는다.

- /usr/bin/python3는 Xcode 라이선스 미동의 메시지로 실행되지 않아 기존 Python 자산 검사도 이번에는 실행하지 않았다. 시스템 라이선스를 대신 동의하지 않았다.
- Unity 컴파일·Play Mode·물리·실전 밸런스는 실행하지 않았다. 계산 도구 실패를 Unity 게임 전체의 컴파일 실패로 표현하지 않는다.
- 과거 문서의 자산206/계산6,205/Unity114 통과는 당시 기록이다. 이번 커밋에 대한 재실행 통과가 아니다.
- 현 검사 진입점: [CampaignBalanceChecks](../../Assets/_Project/Editor/CampaignBalanceChecks.cs), [MeetingBalanceChecks](../../Assets/_Project/Editor/MeetingBalanceChecks.cs), [ItemBalanceReviewChecks](../../Assets/_Project/Editor/ItemBalanceReviewChecks.cs). 마지막 검사는 빈 씬의 새 컴포넌트로 수치/조합/저장 등을 검사하므로 실제 Hub 시작 검사를 추가해야 한다. 격리된 프로젝트와 저장 경로에서 실행한다.

## 다음 기준선 검증 순서

1. Hub/최종전 fallback/실행 설정/카드 설명에서 기준값을 확정하고 일치 검사.
2. 계산 도구의 이동 경로·출처별 HP API를 현행 구조에 맞게 복구.
3. Unity C# 컴파일 후 기존 아이템 검사와 실제 MainMenu→Hub 시작 검사.
4. 기본 누적·광선 조합·약한 DOT·장판·소환 처치·부활·보상 3택·저장 복원 회귀.
5. 일치한 기준선만 고정한 뒤 [범주별 순서](IMPLEMENTATION_DIRECTION_2026-11-15.md)에 따라 확장.
