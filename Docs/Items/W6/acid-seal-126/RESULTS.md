# 126 산성 밀봉포

2026-12-10에 게임에서 삭제했다. 아래 내용은 삭제 전 구현 기록이다. [삭제 기록](../removed-120-121-126-2026-12-10/RESULTS.md)

2026-12-07 · `acid_seal` · Unity 6000.3.9f1

이미 중독된 적에게 **Q가 직접 적중**하면 적이 있던 바닥에 **반경 0.9m**의 산성 장판이 생긴다. **2초 동안 1초마다 0.4 피해**를 주며, 발동 간격은 **5초**, 최대 **1개**다. [원본 기획](../../ITEM_REVIEW_2026-11-15.md#126-산성-밀봉포)

- Q 적중 직전의 중독 여부를 사용한다. 그 Q로 처음 중독된 적은 이후 타격에서 조건을 충족한다. 면역에 막힌 Q는 발동 기회를 소모하지 않는다. 적을 처치한 유효 Q는 마지막 적중 위치에 장판을 남긴다.
- 장판은 고정 위치에서 1초와 2초에 피해를 준다. 범위 판정은 적과 중심의 수평 거리로 계산한다. 장판 안에 들어온 적은 중독 여부와 관계없이 피해를 입는다. 다시 Q를 맞혀도 장판 수명과 다음 틱 시각은 유지된다.
- 016~018 산성 계열과 틱 처리기를 공유하며, 126은 별도의 장판 한도·발동 시계·피해 출처를 갖는다. 노란 황록색 테두리로 126의 피해 범위를 표시한다. 126은 한 번 획득하는 일반 공격 보상으로 등록했다.
- 자연 소멸 후 남은 소수 피해는 같은 획득의 다음 장판으로 이어진다. 아이템 제거, 소유자 사망·비활성화, 씬 전환, 런 복원 시 해당 장판과 소수 피해를 정리한다. Normal 슬롯은 보유 아이템을 복원하고 장판과 발동 대기는 새로 시작한다.
- 노션 원화가 열리지 않아 내장 이미지 생성 도구로 만든 투명 PNG를 임시 적용했다. [카드 아이콘](../../../../Assets/Resources/ItemIcons/acid_seal.png)

## 검증

- Hub 검사 63개를 통과했다. 적중 전 중독 여부, 유효 Q와 면역 Q, W·E 제외, 사망 적 위치, 반경 안팎과 두 틱, 5초 발동 간격을 확인했다. 017·024와는 양쪽 획득 순서로 장판 한도, 틱 시각과 소수 피해 출처를 검사했다. F8 제거와 Normal 슬롯 복원도 확인했다. [Hub 검사](hub.json)
- 새 Unity 프로세스의 MainMenu 이어하기 검사 8개를 통과했다. 126·017·024를 복원하고 W로 중독을 건 뒤 Q로 두 산성 장판을 만들었다. [이어하기 검사](continue.json)
- 장 바이옴 필드 검사 21개를 통과했다. W로 중독시킨 적에게 실제 Q를 눌렀을 때 미장착 시 장판 틱 0회, 장착 시 0.4씩 두 번을 확인했다. [필드 검사](field.json) · [장착 전후 GIF](../../../../outputs/acid-seal-126-2026-12-07/field-comparison.gif)
- 1366×768과 1920×1080에서 보상·보유 카드 검사를 각각 47개 통과했다. 아이콘과 두 줄 설명이 카드 안에 들어갔다. [1366×768 보상](../../../../outputs/acid-seal-126-2026-12-07/reward-1366x768.png) · [1920×1080 보상](../../../../outputs/acid-seal-126-2026-12-07/reward-1920x1080.png) · [1366×768 보유](../../../../outputs/acid-seal-126-2026-12-07/inventory-1366x768.png) · [1920×1080 보유](../../../../outputs/acid-seal-126-2026-12-07/inventory-1920x1080.png)
- 산성 계열 14,101개, 독 6,006개, 124 응고 방해소 60개, 125 복합 항원 102개, Hub 기준선 27개의 회귀 검사를 통과했다. 산성 회귀는 지도 밖 격리 표적의 경로를 열어 실제 공허 탄환이 적중해도 산성 장판이 생기지 않는지 검사했다. 정적 감사 자체 검사 57개를 통과했고, 카탈로그 104종 기준 직접 수치 차이는 0건이다. [검증 요약](verification.json)

## 재현

격리 프로젝트의 `Assets/_Project/Editor/W0`에 126번 검사와 기존 Hub 도구를 둔다. 출력 인수에는 절대 경로를 지정한다. [검사 코드](../../../../Tools/ItemBaselineUnity/AcidSealChecks.cs) · [격리 프로젝트 구성](../../../../Tools/ItemBaselineUnity/README.md)

| 검사 | 실행 메서드 | 인수 |
| --- | --- | --- |
| Hub | `NecrocisEditor.AcidSealChecks.Run` | `-acidSeal126Report` |
| 별도 실행 이어하기 | `NecrocisEditor.AcidSealChecks.RunContinue` | `-acidSeal126PriorReport`에 Hub 원본 JSON, `-acidSeal126ContinueReport`에 새 경로 |
| 장 바이옴 | `NecrocisEditor.AcidSealChecks.RunVisual` | `-acidSeal126VisualReport -soleWidth 1366 -soleHeight 768` |
| 보상·보유 카드 | `NecrocisEditor.CiliatedSoleGameViewChecks.RunCards` | `-cardCopyReport -cardIds acid_seal -captureCards`, 각 해상도의 `-soleWidth`·`-soleHeight` |

## 임시 아이콘 생성 프롬프트

```text
Transparent isolated game inventory sprite for Acid Seal (산성 밀봉포), original dark organic hand-painted roguelike art. A compact folded piece of ashen leathery membrane wrapped tightly around a vivid olive-green droplet of caustic fluid. Jagged intact gray-brown chitin seals the organic pouch at the edges, a few deep oval pores and luminous yellow-green veins within the silhouette, readable compact three-quarter silhouette at 96 px. Single object, centered, generous clean margins, no lettering, no frames, no scene, no cast shadows or splashes outside the silhouette. Actual transparent alpha around object.
```
