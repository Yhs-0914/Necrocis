# Necrocis · 아이템 시스템

**Unity 6000.3.9f1** · **획득 가능 109종** · **진화 10계열** · **64×64 다크 바이오 도트**

[보상과 보유](#보상과-보유) · [진화 10계열](#진화-10계열) · [전투 연계 12종](#전투-연계-12종) · [전투 연산](#아이템-조합과-적용-순서) · [검증 재현](#아이템-검증-재현) · [구현 기록](#구현-기록)

| 보상 선택 | 인벤토리 | F8 개발자 패널 |
| :---: | :---: | :---: |
| [![세 장을 가운데 정렬한 보상 선택창](Docs/Items/icon-ui/reward.png)](Docs/Items/icon-ui/reward.png) | [![신장 섬유와 활성 섬유를 보유한 인벤토리](Docs/Items/icon-ui/inventory.png)](Docs/Items/icon-ui/inventory.png) | [![섬유를 검색한 전체 목록과 보유 목록](Docs/Items/icon-ui/f8.png)](Docs/Items/icon-ui/f8.png) |
| 카드에서 **선택** | `I`로 열고 휠·드래그로 이동 | 이름·ID로 검색하고 추가·삭제 |

Unity 플레이 모드에서 촬영한 화면이다. 이미지를 누르면 원본 크기로 볼 수 있다.

## 보상과 보유

일반 보상은 **109종**에서 레벨·보유 상태·계열·조합 조건을 적용해 최대 3장을 제시한다. 에디터와 개발 빌드의 `F8`에서는 레벨에 관계없이 109종을 모두 검색할 수 있다.

| 구분 | 수량 | 획득 규칙 |
| --- | ---: | --- |
| 기본 능력치 | 8 | 001–006과 신장 섬유·활성 섬유는 중복 획득하면 효과가 누적된다. |
| 진화 | 30 | 10계열 × 3단계. 같은 계열에서 더 높은 단계를 얻으면 기존 단계를 교체한다. |
| 독립 효과 | 45 | 다중탄, 공격 조건, 생존, 소환과 처치 효과를 포함한다. |
| 전투 연계 | 12 | Q·W의 순서, 거리, E·R 적중과 재사용 대기 상태에 따라 발동한다. |
| 이동과 대시 | 6 | 111–115, 118. 대시 시점이나 실제 보행을 확인한다. |
| 상태이상 조합 | 8 | 122–125, 127–130. 독·출혈·둔화의 보유 및 적용 상태를 확인한다. |

**도감 번호가 없는 기본 능력치 2종**도 위 109종에 포함된다. `F8`에서 `섬유`를 검색하면 아이콘과 내부 ID를 함께 확인할 수 있다.

| 아이콘 | 이름 | ID | 획득 효과 |
| :---: | --- | --- | --- |
| ![신장 섬유](Assets/Resources/ItemIcons/elongated_fiber.png) | 신장 섬유 | `elongated_fiber` | 공격 범위 +10% |
| ![활성 섬유](Assets/Resources/ItemIcons/active_fiber.png) | 활성 섬유 | `active_fiber` | 이동속도 +1 |

<details>
<summary>내부 카탈로그가 114종인 이유와 저장 호환 규칙</summary>

기존 세이브에 남은 **038 혈액 드론, 041 수호 장기, 047 역류 장기, 051 맥동 탄환, 072 생체 장막**은 보유 상태만 복원한다. 신규 보상, 미개봉 상자 재추첨, F8 전체·보유 목록에서 제외한다. F8 전체 삭제로도 이 5종은 지워지지 않는다.

- 통합한 ID는 불러올 때 110 → 096, 100 → 099로 변환한다. 두 원본을 모두 보유했다면 먼저 등장한 위치에 하나만 남긴다.
- 완전히 삭제한 091·095·097·098·104·109·116·117·119·120·121·126은 복원하지 않는다.

[ID와 제외 목록](Assets/_Project/Scripts/Core/Contracts/PlayerItemIds.cs) · [보상 규칙](Assets/_Project/Scripts/Core/Balance/CampaignRewardRules.cs) · [삭제 항목 검사](Tools/ItemBaselineUnity/RemovedItemsChecks.cs) · [통합 ID 검사](Tools/ItemBaselineUnity/CombatLinkMergeChecks.cs)

</details>

## 진화 10계열

같은 계열은 한 보상 화면에서 한 칸만 차지한다. 예를 들어 **008 관통 점액**을 보유하면 관통 계열에서는 **009 결속 점액**만 후보로 남는다. 둘 다 최대 3명을 맞히지만, 한 명을 관통할 때마다 줄어드는 피해가 25%에서 10%로 바뀐다.

| 계열 | 1단계 | 2단계 | 3단계 |
| --- | :---: | :---: | :---: |
| 관통 | ![묽은 점액](Assets/Resources/ItemIcons/dilute_mucus.png)<br>**007 묽은 점액**<br>최대 2명 · 피해 −25% | ![관통 점액](Assets/_Project/Art/Images/Item/Icon/piercing_mucus.png)<br>**008 관통 점액**<br>최대 3명 · 피해 −25% | ![결속 점액](Assets/Resources/ItemIcons/binding_mucus.png)<br>**009 결속 점액**<br>최대 3명 · 피해 −10% |
| 광선 | ![발광 조직](Assets/Resources/ItemIcons/luminous_tissue.png)<br>**010 발광 조직**<br>타격당 20% | ![광선 기관](Assets/_Project/Art/Images/Item/Icon/beam_organ.png)<br>**011 광선 기관**<br>타격당 25% | ![집광 기관](Assets/Resources/ItemIcons/focusing_organ.png)<br>**012 집광 기관**<br>타격당 30% |
| 분열 | ![갈라진 조직](Assets/Resources/ItemIcons/split_fragment.png)<br>**013 갈라진 조직**<br>추가 탄 20% | ![분열 조직](Assets/_Project/Art/Images/Item/Icon/split_tissue.png)<br>**014 분열 조직**<br>추가 탄 35% | ![방사 조직](Assets/Resources/ItemIcons/radial_tissue.png)<br>**015 방사 조직**<br>추가 탄 45% |
| 산성 | ![산성 누출](Assets/Resources/ItemIcons/acid_leak.png)<br>**016 산성 누출**<br>반경 1.5m · 1개 | ![산성 파열](Assets/_Project/Art/Images/Item/Icon/acidic_rupture.png)<br>**017 산성 파열**<br>반경 2m · 2개 | ![위산 낭종](Assets/Resources/ItemIcons/acid_cyst.png)<br>**018 위산 낭종**<br>반경 2.5m · 2개 |
| 벽 반사 | ![탄성 혈관](Assets/Resources/ItemIcons/elastic_vessel.png)<br>**019 탄성 혈관**<br>최대 1회 | ![혈관 반사](Assets/_Project/Art/Images/Item/Icon/vascular_reflection.png)<br>**020 혈관 반사**<br>최대 3회 | ![겹벽 혈관](Assets/Resources/ItemIcons/layered_vessel.png)<br>**021 겹벽 혈관**<br>최대 4회 |
| 중독 | ![희석 점막](Assets/Resources/ItemIcons/dilute_mucosa.png)<br>**022 희석 점막**<br>2초 · 초당 15% | ![독성 점막](Assets/_Project/Art/Images/Item/Icon/toxic_mucosa.png)<br>**023 독성 점막**<br>4초 · 초당 15% | ![농축 점막](Assets/Resources/ItemIcons/concentrated_mucosa.png)<br>**024 농축 점막**<br>4초 · 초당 22% |
| 둔화 | ![냉각 신경](Assets/Resources/ItemIcons/cooling_nerve.png)<br>**025 냉각 신경**<br>2초 · 15% 감소 | ![빙결 신경](Assets/_Project/Art/Images/Item/Icon/freezing_nerve.png)<br>**026 빙결 신경**<br>2초 · 30% 감소 | ![서리 신경절](Assets/Resources/ItemIcons/frost_ganglion.png)<br>**027 서리 신경절**<br>3초 · 30% 감소 |
| 출혈 | ![파열 모세혈관](Assets/Resources/ItemIcons/ruptured_capillary.png)<br>**028 파열 모세혈관**<br>1.6초 지속 | ![출혈 기관](Assets/_Project/Art/Images/Item/Icon/hemorrhage_organ.png)<br>**029 출혈 기관**<br>3.2초 지속 | ![분출 혈관](Assets/Resources/ItemIcons/spurting_vessel.png)<br>**030 분출 혈관**<br>4초 지속 |
| 보호막 | ![응고막](Assets/Resources/ItemIcons/clot_membrane.png)<br>**031 응고막**<br>피해 1 흡수 · 28초 | ![혈소판 막](Assets/_Project/Art/Images/Item/Icon/platelet_membrane.png)<br>**032 혈소판 막**<br>피해 1 흡수 · 20초 | ![응집 혈소판](Assets/Resources/ItemIcons/aggregated_platelets.png)<br>**033 응집 혈소판**<br>피해 2 흡수 · 20초 |
| 회복 | ![재생 조각](Assets/Resources/ItemIcons/regeneration_fragment.png)<br>**034 재생 조각**<br>60초마다 HP 1 | ![회복 인자](Assets/_Project/Art/Images/Item/Icon/recovery_factor.png)<br>**035 회복 인자**<br>45초마다 HP 1 | ![재생 골수](Assets/Resources/ItemIcons/regenerative_marrow.png)<br>**036 재생 골수**<br>32초마다 HP 1 |

[단계 판정 코드](Assets/_Project/Scripts/Gameplay/Items/ItemTierCatalog.cs) · [관통 검증](Docs/Items/W2/RESULTS.md) · [계열별 검증](Docs/Items/W3)

## 전투 연계 12종

표의 레벨은 일반 보상에 등장하기 시작하는 시점이다. 상태이상 조합 아이템 중 **122 동결 균열과 125 복합 항원**도 레벨 5부터 등장한다. 125는 직업과 보유 아이템을 합쳐 독·출혈·둔화 중 두 가지 이상을 적용할 수 있어야 한다.

| 레벨 | 아이템 | 발동 조건과 효과 |
| ---: | --- | --- |
| 1 | 092 압축 폐포 | Q·W를 2초간 쉬면 다음 Q·W가 공격력 60%의 압력파로 최대 5명을 맞힌다. |
| 1 | 093 봉합 침 | W의 첫 적중 대상에게 0.4초 뒤 해당 피해의 35%를 추가한다. 발동 간격은 1.2초다. |
| 1 | 094 회전 혈소낭 | W 4회마다 반경 1.2m를 한 바퀴 돈다. 닿은 적 최대 2명에게 각각 한 번씩 공격력 25%의 피해를 준다. |
| 1 | 096 원거리 수정체 | W·E·R 직접 피해가 3m 이상에서 10%, 5m 이상에서 20% 증가한다. 공격 시작 위치와 적중 순간의 적 위치로 계산한다. |
| 1 | 099 교차 판막 | 1.5초 내 Q → W는 피해 +25%·탄속 +30%, W → Q는 피해 +15%·범위 +35%를 적용한다. |
| 5 | 101 반사 신경절 | E·R 직접 적중 후 3초 안에 쓰는 다음 Q 또는 W 한 번의 피해가 40% 증가한다. 빗나가도 소모한다. |
| 5 | 102 공명 골편 | E·R 한 번으로 서로 다른 적 3명을 맞히면 세 번째 적 위치에서 공격력 60%의 골편이 폭발한다. |
| 5 | 103 마력 저류낭 | Q·W 직접 적중 6회로 충전해 다음 E의 직접 피해를 30% 높인다. |
| 5 | 105 분화 줄기세포 | E 사용 시 전사는 검격 50%, 궁수는 관통 화살 75%, 마법사는 지연 파동 40%를 추가한다. |
| 10 | 106 잔류 근섬유 | R 사용 후 3초 안에 R을 다시 누르면 최대 8m까지 한 번 복귀한다. 벽을 통과하지 않는다. |
| 10 | 107 연수 판막 | E·R이 동시에 대기 중일 때 두 스킬의 재사용 대기시간 회복 속도가 25% 증가한다. |
| 10 | 108 쌍신경 매듭 | E로 표식을 남긴 적에게 5초 안에 R을 직접 맞히면 첫 피해가 30% 증가하고 표식을 소모한다. |

[연계 효과 구현](Assets/_Project/Scripts/Gameplay/Items/Execution/CombatLinkItems.cs) · [수치 검증](Tools/ItemBaselineUnity/CombatLinkBalanceChecks.cs) · [연계 반응 검증](Tools/ItemBaselineUnity/CombatLinkReactionChecks.cs)

## 아이템 조합과 적용 순서

[전투 연산 순서와 재현 예시](Docs/Items/ITEM_INTERACTION_DESIGN_2026-11-15.md) · [획득 순서 검사](Tools/ItemBaselineUnity/CombatOrderChecks.cs)

- **처형과 출혈** · 084 처형 본능은 직접 타격 직후의 HP를 기준으로 판정한다. 그다음 124 응고 방해소가 출혈을 앞당긴다.
- **둔화 갱신** · 122 동결 균열은 기존 둔화만 소모한다. 같은 스킬이 거는 둔화는 이후 새로 적용한다.
- **연쇄 처치** · 077 전기 신경망과 089 기생 폭탄의 연쇄 처치는 063 피의 계약에만 집계한다. 환경 피해로 죽은 적은 아이템 처치 효과를 발동하지 않는다.

<details>
<summary>저장, 공격 주기, 상태이상, 피격 및 레벨업의 세부 판정</summary>

| 구분 | 현재 동작과 검증할 경계 |
| --- | --- |
| 획득과 저장 | 일반 인벤토리에는 개수 제한과 수동 버리기·교체 메뉴가 없다. 획득·자동 단계 교체는 콘솔에 한 번만 기록한다. F8은 에디터·개발 빌드의 테스트 경로다. 단계 교체와 이어하기에서 기존 아이템 ID, 중첩, 남은 게임 시간을 확인한다. |
| W와 추가 공격 | 010–012는 유지형 관통 광선이다. W 간격의 1/3마다 한 줄당 20/25/30% 피해를 준다. 관통 007–009는 광선 피해에 +10/20/30%, 벽 반사 019–021은 +5/15/20%를 가산한다. 분열은 원탄 한 발 또는 광선 한 줄·한 피해 주기당 한 번이며, 분열탄은 재분열하지 않는다. |
| 추첨 빈도와 시점 | 050은 W 묶음 또는 광선 **피해 주기**마다 한 번, 060은 Q·W **기본 공격 주기**마다 한 번 추첨한다. 다중탄·후방탄·분열탄 수만큼 추첨하지 않는다. 050의 예약 광선은 단계·기본 피해·분열·046 폭과 사거리를 보관하고, 발수·후방·유도는 실행 시점 값을 쓴다. 밀린 광선의 057·065·068은 예정 시각, 058의 연속 적중은 실제 적중 처리 시각을 쓴다. |
| 상태 효과 | 독·출혈은 차단되지 않은 Q/W/E/R 직접 적중과 분열탄에서 걸린다. 같은 출처로 연속 적중해도 첫 틱을 미루지 않는다. 독은 1초, 아이템 출혈은 0.8초 주기다. 둔화는 출처별로 만료시키고 현재 가장 강한 하나만 이동속도에 곱한다. |
| 피격·자해 | 외골격은 피격 피해를 1로 고정하고 보호막은 그 피해를 흡수한다. 외골격 보유 중에는 생체 장막 감산과 063의 추가 피해를 적용하지 않는다. 외골격이 없고 063 완료 전에는 방어 후 남은 유효 피격 4회마다 피해 1을 더한다. 071 반사 피부는 실제로 줄어든 HP의 75%를 반사한다. 052의 열 번째 공격은 주변 폭발 → HP 1 고정 비용 → 생존 또는 즉시 부활 시 원공격 순이다. 이 비용은 보호막·피격 반사·피격 발동 효과를 건너뛴다. 같은 시각에 예정된 회복을 먼저 처리한다. |
| 최대 HP와 회복 | 1 HP는 하트 반 칸, 최대 20 HP는 10칸이다. 061·062·067은 최대 HP를 최소 1로 유지한다. 063의 최대 HP 보상은 이 하한을 적용한 후 더한다. 19에서 +2를 받아도 20이고, 이어서 −2를 받으면 18이다. 003·004·063의 동반 회복량은 **실제로 증가한 최대 HP**만큼이다. |
| 레벨업과 069 | 7종 중 5장을 제시한다. ‘최대 HP 증가’는 최대치만 +2, ‘HP 회복’은 현재 HP만 +2다. 상한·풀피에서도 해당 카드를 고를 수 있고 기회를 1회 쓴다. 069는 선택한 카드에 0·1·2배를 20·60·20%로 한 번 적용한다. 경험치 획득량은 그대로다. 슬롯에는 열려 있던 선택지와 남은 선택 횟수도 보관한다. [069 검증](Docs/Items/W4/bio-gamble-069/verification.json) |

</details>

## 아이템 카드와 전투 연출

- **공통 아이콘** · 활성 109종은 64×64 투명 PNG를 사용한다. 필터는 Point, 텍스처 압축과 밉맵은 끈다. [Resources 아이콘](Assets/Resources/ItemIcons) 54종과 [직접 연결 아이콘](Assets/_Project/Art/Images/Item/Icon) 55종으로 나뉜다.
- **교체 시 주의점** · 기존 PNG 경로와 `.meta`의 GUID를 유지한다. 필드 상자에서는 스프라이트 크기를 그대로 쓰므로 해상도를 바꿀 때 긴 변의 픽셀 수를 PPU로 나눈 값도 확인한다.
- **선택창과 인벤토리** · 카드가 1–3장이면 제목 아래 중앙에 정렬한다. 4장 이상 보유하면 왼쪽 첫 카드부터 가로로 탐색한다. 보상 카드에서만 선택 버튼이 보인다.
- **F8** · 전체 목록과 보유 목록에 같은 스프라이트를 표시한다. 검색어를 지우면 전체 목록으로 돌아간다. 보유 아이템을 개별 삭제할 때는 오른쪽 목록에서 대상을 선택한다.

<details>
<summary>기본 레벨업 카드와 공격 연출 기록</summary>

기본 레벨업의 두 체력 카드는 아이콘과 이름만, 069 보유 시에는 각각 이름 아래에 `?` 하나만 표시한다. 나머지 카드의 수치는 가운데에 맞춘다. 체력 HUD는 한 줄의 하트만 표시한다. [기본·069 화면 비교](outputs/levelup-069-both-health-2026-11-28/comparison.png) · [해상도별 UI 실측](outputs/levelup-069-both-health-2026-11-28/verification.json)

전방 광선은 전용 8방향 자세의 입에서 렌더와 적중 판정을 함께 시작한다. 048 후방 광선은 뒤쪽 발사점을 쓴다. 유효 공격력이 1 오를 때 W 탄 크기와 수평 판정은 2%씩(최대 +30%), 광선은 1%씩(최대 +15%) 커진 뒤 046 배율을 적용한다. 적이 보이는 투명도를 유지한다. 산성은 단순한 장판, 둔화는 이동 자리에 이어지는 옅은 냉기, 출혈은 몸 옆 핏방울로 구분한다. 촉수는 표적 주변 땅에서 올라온다. 일반 적중·반사 피해는 몬스터의 기본 피격 반응을 사용한다. [공격 연출 기록](Docs/Items/ATTACK_VISUAL_PLAN_2026-11-16.md) · [W 크기·광선 시작점 실측](Docs/Items/W4/ranged-power/RESULTS.md)

</details>

## 아이템 작업과 검증

| 변경할 부분 | 먼저 확인할 코드 |
| --- | --- |
| 등록·획득·보유 | [PlayerItemManager](Assets/_Project/Scripts/Gameplay/Items/PlayerItemManager.cs) · [반복 스탯](Assets/_Project/Scripts/Gameplay/Items/PlayerStatItemCatalog.cs) |
| 보상 추첨·저장 호환 | [CampaignRewardRules](Assets/_Project/Scripts/Core/Balance/CampaignRewardRules.cs) · [PlayerItemIds](Assets/_Project/Scripts/Core/Contracts/PlayerItemIds.cs) |
| 카드·개발자 패널 | [PlayerItemInventoryUI](Assets/_Project/Scripts/Gameplay/Items/PlayerItemInventoryUI.cs) · [PlayerItemTestPanel](Assets/_Project/Scripts/Gameplay/Items/PlayerItemTestPanel.cs) |
| 효과와 판정 | [PlayerItemCombatEffects](Assets/_Project/Scripts/Gameplay/Items/PlayerItemCombatEffects.cs) · [전투 연산 검사](Tools/ItemBaselineUnity/CombatOrderChecks.cs) |
| 저장·이어하기 | [저장 모델](Assets/_Project/Scripts/Core/Contracts/SaveModels.cs) · [SessionSaveAdapter](Assets/_Project/Scripts/Core/Save/SessionSaveAdapter.cs) |

### 아이콘 교체 및 정렬 검증 결과

| 확인 대상 | Unity 플레이 모드 결과 |
| --- | --- |
| 보상·인벤토리 | 보상 109종과 인벤토리 114종에서 아이콘 누락 0건. 기존 저장 복원용 5종은 기존 그림을 유지했다. |
| F8 | 전체 목록 109종과 보유 목록 109종을 나누어 확인했다. 섬유 검색과 개별 추가·삭제도 통과했다. |
| 정렬·스크롤 | 1920×1080과 1366×768에서 카드 1·2·3장의 중심과 제목 중심이 일치했다. 6장 보유 시 양 끝까지 스크롤할 수 있었다. |

### 변경 후 확인할 항목

1. 단독 획득과 두 가지 획득 순서로 조합을 비교한다. F8에서 개별 제거한 뒤 저장·종료·이어하기까지 확인한다.
2. 최대 HP와 현재 HP를 구분하고, 소수 피해는 정수 경계를 넘을 때까지 반복한다. [070 외골격](Docs/Items/W4/exoskeleton-070/RESULTS.md)의 경우 피해 4가 1로, 걷기 속도 10이 6으로 바뀐다. 보호막이 1 남아 있으면 피해를 모두 흡수하고 반사 피해도 발생하지 않는다.
3. 1920×1080과 1366×768에서 카드 중심, 아이콘, 설명과 버튼을 확인한다. 카드 행의 중앙 정렬은 [CardDescriptionChecks](Tools/ItemBaselineUnity/CardDescriptionChecks.cs)에서도 검사한다.
4. 기존 효과나 연산 순서와 충돌하면 재현 조건과 선택지를 먼저 공유한다. 신규 효과의 수치와 실제 화면은 개별 문서와 [검증 색인](Docs/Items/VERIFICATION_2026-11-15.json)에 기록한다.

## 아이템 검증 재현

저장소 루트에서 Node.js로 실행한다. 첫 명령은 검사 도구를 테스트하고 두 번째 명령은 코드, 씬, 프리팹의 수치를 대조한다. 동적으로 생성하는 설명과 실제 UI는 Unity 플레이 모드에서 확인한다.

```sh
check_dir=$(mktemp -d)
node --test Tools/ItemBaselineChecks/audit.test.mjs
node Tools/ItemBaselineChecks/audit.mjs --out "$check_dir/items"
```

실제 획득·장착·이어하기는 Unity `6000.3.9f1`의 Play Mode에서 확인한다. `UNITY_EDITOR`를 설치한 에디터의 실행 파일 경로로 지정하고, 아래 명령으로 별도 프로젝트와 저장 슬롯에서 기준선·반복 스탯 검사를 실행한다. 개별 아이템은 해당 결과 문서의 조합과 재현 절차를 따른다. 카드 화면과 전투 GIF는 그래픽을 켠 에디터에서 촬영한다. [Unity 검사 실행 안내](Tools/ItemBaselineUnity/README.md)

```sh
node Tools/ItemBaselineUnity/run.mjs --editor "$UNITY_EDITOR" \
  --work-dir "$check_dir/project" --output "$check_dir/reports" \
  --description-map Docs/Items/W4/description-map-090.json --repeatable-stats
```

추가로 [BalanceChecks 실행 안내](Tools/BalanceChecks/README.md)에 따라 직렬화 자산과 C# 계산을 검사할 수 있다.

## 구현 기록

[아이템별 검토](Docs/Items/ITEM_REVIEW_2026-11-15.md) · [작업 방향서](Docs/Items/IMPLEMENTATION_DIRECTION_2026-11-15.md) · [코드 구성](Docs/Items/ITEM_CODE_STRUCTURE_AND_ROLLOUT_2026-11-15.md) · [원본 도감 160종](Docs/Items/NOTION_160_SNAPSHOT_2026-11-15.json)

<details>
<summary>단계별 구현과 이동·상태이상 아이템 검증 자료</summary>

| 단계 | 작업 범위 | 이어받을 때 알아둘 결과 |
| --- | --- | --- |
| W0 | 설명·코드·씬 기준값 | 코드 기본값, 씬의 플레이어와 대체 플레이어 프리팹에 저장된 아이템 수치를 카드 설명과 대조한다. [W0 기준값](Docs/Items/W0/RESULTS.md) |
| W1 | 001–006, 신장 섬유·활성 섬유 | 반복 스탯 8종은 중복 획득·개별 제거·복원을 검증했다. 001–004는 고유 보상을 다 본 뒤에도 추첨에 변화가 생기도록 각각의 누적 아이템으로 유지한다. [W1 결과](Docs/Items/W1/RESULTS.md) |
| W2–W3 | 007–036 | 관통 → 유지형 광선 → 분열 → 산성 장판 → 벽 반사 → 독 → 둔화 → 출혈 → 보호막 → 전투 중 회복 10계열을 구현했다. 같은 교체 계열은 한 보상 화면에서 한 칸만 쓰며 상위를 얻으면 하위를 교체한다. [관통 검사](Docs/Items/W2/RESULTS.md) · [광선 이후 계열별 결과](Docs/Items/W3) |
| W4 | 043–046, 048–050 | 다중탄·유도·탄 크기와 사거리·후방 발사·폭발·증식을 검증했다. 043+044는 획득 순서에 관계없이 정면 4발이 각각 50%다. 046은 탄과 수평 판정 크기 ×1.45, 기본 중심 이동 거리 8→10m다. 038·041·047·051은 기존 보유분만 복원한다. |
| W4 | 052–060 | 과열과 HP 비용, 돌연변이 안구, 지면 촉수, 이동 누적, Q 범위와 공속, 5초마다 바뀌는 피해, 같은 적 연타, 저체력 공속, 공허 추가탄을 각각 검증했다. 056으로 Q가 대기 중이면 W를 쓸 수 있으며, Q를 실제로 쓸 수 있을 때만 Q를 우선한다. |
| W4 | 061–069 | 최대 HP·공격력·이속 교환, 20킬 단위 성장, 잃은 HP 비례 피해, 전투 시간·공격 횟수 누적, 피격 후 회복·피해 증가, 레벨업 능력치 추첨을 검증했다. 각 항목의 획득 순서·저장·화면 결과는 [W4 개별 기록](Docs/Items/W4)에 있다. |
| W4 | 070–090 | 외골격, 반사, 부활, 감염, 처치 효과와 변이를 다룬다. 072는 저장 복원 전용이다. [089 기생 폭탄](Docs/Items/W4/parasitic-bomb-089/RESULTS.md) · [090 광란 호르몬](Docs/Items/W4/frenzy-hormone-090/RESULTS.md) |
| 이동·대시 | 111 | 정상 대시 완료 후 걷기 이동속도 +3, 1초 지속, 재발동 대기 2초. [111 현재 수치와 검증](Docs/Items/W6/ciliated-sole-111/burst-2026-12-03/RESULTS.md) · [최초 구현 기록](Docs/Items/W6/ciliated-sole-111/RESULTS.md) |
| 이동·대시 | 112 | 일반 대시 출발점에 반경 3m, 1.8초 동안 적을 25% 둔화하는 흔적을 남긴다. 새 흔적은 이전 흔적을 교체한다. [112 확정 수치와 장판](Docs/Items/W6/friction-mucus-112/buff-2026-12-03/RESULTS.md) · [최초 구현 기록](Docs/Items/W6/friction-mucus-112/RESULTS.md) |
| 이동·대시 | 113 | 일반 대시 시작마다 1.3초 안에 첫 직접 Q·W 적중에 즉시 공격력 50% 추가 피해. [최초 구현과 검증](Docs/Items/W6/afterimage-fiber-113/RESULTS.md) · [12월 3일 조정 기록](Docs/Items/W6/afterimage-fiber-113/buff-2026-12-03/RESULTS.md) |
| 이동·대시 | 114 | 걷다가 100° 이상 방향 전환 시 1초간 걷기 이동속도 +2. 발동 간격 2.5초. [구현과 검증](Docs/Items/W6/elastic-joint-114/RESULTS.md) |
| 이동·대시 | 115 | 일반 대시 도착점 반경 3m의 일반 적을 반경 밖으로 밀어낸다. 장애물과 지형은 통과하지 않는다. 발동 간격 3초. [최초 구현과 검증](Docs/Items/W6/pressure-pouch-115/RESULTS.md) |
| 이동·대시 | 118 | 일반 대시 완료 후 1.5초 안에 1.5m를 걸으면 그 대시의 남은 대기시간을 최대 0.25초 줄인다. 대시당 한 번, 발동 간격 4초. [118 설계와 검증](Docs/Items/W6/twin-step-118/RESULTS.md) |
| 상태이상 조합 | 122 | 둔화 적에게 E·R 첫 직접 적중 시 둔화 최대 0.75초를 소모해 공격력 55% 추가 피해. 대상별 6초, 시전당 최대 2명. [122 설계와 검증](Docs/Items/W6/frozen-fissure-122/RESULTS.md) |
| 상태이상 조합 | 123 | 4m 안에서 가장 가까운 출혈 적을 향해 ±40° 안으로 걸으면 이동속도 +2. [최초 구현과 검증](Docs/Items/W6/bloodtrail-receptor-123/RESULTS.md) |
| 상태이상 조합 | 124 | 출혈 중인 적에게 Q·W가 직접 적중하면 예정된 출혈 1틱을 즉시 적용한다. 대상별 발동 간격 4초. [124 최초 구현](Docs/Items/W6/clot-disruptor-124/RESULTS.md) |
| 상태이상 조합 | 125 | 독·출혈·둔화 중 2종 이상이 걸린 적에게 E·R 첫 직접 적중 피해 +22%. 대상별 6초, 시전당 최대 2명. [125 설계와 검증](Docs/Items/W6/compound-antigen-125/RESULTS.md) |
| 상태이상 조합 | 127 | 이미 출혈 중인 적에게 직접 공격으로 중독을 새로 걸면 공격력 25% 즉시 피해. 대상별 5초. [127 설계와 검증](Docs/Items/W6/nerve-wick-127/RESULTS.md) |
| 상태이상 조합 | 128 | 둔화·출혈 적에게 Q 직접 적중 시 기존 간격으로 마지막에 출혈 1틱 추가. 같은 출혈 부여당 한 번, Q당 최대 1명. [128 최초 구현](Docs/Items/W6/slow-coagulum-128/RESULTS.md) |
| 상태이상 조합 | 129 | 독과 출혈이 모두 걸린 적 6명 처치 시 체력 1 회복. 회복 뒤 12초간 누적 정지. [129 설계와 검증](Docs/Items/W6/serum-leech-129/RESULTS.md) |
| 상태이상 조합 | 130 | 둔화된 일반 적 처치 시 반경 1.5m의 일반 적 최대 2명에게 1.2초간 15% 둔화. 발동 간격 4초. [130 설계와 검증](Docs/Items/W6/cold-bloom-130/RESULTS.md) |

</details>

<details>
<summary>이전 밸런스 조정과 아이콘 변경 이력</summary>

아래 문서는 각 작업 당시의 입력값과 화면을 보존한다. 135 백혈구 방벽은 재설계 대기 항목이다.

- [120·121·126 삭제 기록](Docs/Items/W6/removed-120-121-126-2026-12-10/RESULTS.md)
- [이동과 상태이상 밸런스 조정](Docs/Items/W6/balance-2026-12-10/RESULTS.md) · [후속 조정과 중복 검토](Docs/Items/W6/followup-2026-12-10/RESULTS.md)
- [교체 전 게임과 노션 아이콘 대조](outputs/item-icon-audit-2026-11-19/game-notion.png)

</details>
