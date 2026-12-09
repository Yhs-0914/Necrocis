# 125 복합 항원

2026-12-07 · `compound_antigen` · Unity 6000.3.9f1

독·출혈·둔화 중 **2종 이상**이 걸린 적에게 **E·R이 처음 직접 적중**하면 그 피해가 **22% 증가**한다. 대상별 발동 간격은 **6초**, 시전당 **최대 2명**이며 발동 시 산성 녹색·서리색 파문과 붉은 파편을 표시한다. [원본 기획](../../ITEM_REVIEW_2026-11-15.md#125-복합-항원)

- 적중 직전에 상태 종류를 센다. 같은 종류의 상태는 출처 수에 관계없이 하나로 계산한다. 스킬에 붙은 상태이상과 보유 아이템이 거는 상태이상은 피해 이후에 적용한다. 부채꼴 화살은 시전 예산을 공유하며, 조건을 충족하지 않은 첫 적중도 그 시전에서의 첫 적중으로 집계한다.
- 기존 E·R 피해원과 HP 처리 경로를 사용한다. 피해 게이트에 증폭된 피해를 전달하고, 방어에 막힌 타격은 대상별 대기와 시전 한도를 소모하지 않는다. 기본 공격, 지속 피해, 궁수 R 연쇄 폭발, 122 동결 균열의 별도 피해를 제외한다.
- 보상 추첨은 보유 아이템과 직업으로 두 종류를 걸 수 있을 때 125를 후보로 넣는다. 전사 E의 출혈, 궁수 E의 독, 독·출혈·둔화 계열 아이템, 078 감염 전이의 독, 촉수 군체와 112 마찰 점액의 둔화를 포함한다. 121 감염 점액은 기존 독을 옮기므로 독을 새로 거는 출처로 계산하지 않는다. 저장된 선택지에 다시 접근할 때도 같은 조건을 적용한다.
- 같은 적이 청크를 나갔다 돌아오면 대상별 대기를 유지한다. F8에서 제거하거나 런을 복원하면 시전 상태를 초기화한다. Normal 슬롯에서는 아이템을 복원하며, 이어하기 후 새 적은 새 대기를 사용한다.
- 노션 원화가 열리지 않아 내장 이미지 생성 도구로 만든 투명 PNG를 임시 적용했다. [카드 아이콘](../../../../Assets/Resources/ItemIcons/compound_antigen.png)

## 검증

- Hub 검사 102개를 통과했다. 모든 2종 조합과 3종 상태, 같은 상태 중복, 면역 타격과 시전당 제한, 대상별 6초 전후, 청크 복귀를 확인했다. 026·029 및 122와는 각각 양쪽 획득 순서를 확인했다. 세 직업의 E·R, 기본 공격·지속 피해·궁수 R 폭발 제외, F8 제거 및 재획득, Normal 슬롯 복원을 검사했다. [Hub 검사](hub.json)
- 새 Unity 프로세스의 MainMenu 이어하기 검사 7개를 통과했다. 125·026·029를 복원했고 새 적에게 125의 증폭을 확인했다. [이어하기 검사](continue.json)
- 장 바이옴 필드 검사 13개를 통과했다. 독·둔화 상태인 같은 유형의 일반 적에게 실제 E 입력을 사용했다. 즉시 HP 손실은 미장착 50, 장착 61이었다. [필드 검사](field.json) · [장착 전후 GIF](../../../../outputs/compound-antigen-125-2026-12-07/damage-comparison.gif)
- 1366×768과 1920×1080의 보상·보유 카드 검사를 각각 47개 통과했다. 두 줄 설명과 아이콘이 카드 안에 들어갔다. [1366×768 보상](../../../../outputs/compound-antigen-125-2026-12-07/reward-1366x768.png) · [1920×1080 보상](../../../../outputs/compound-antigen-125-2026-12-07/reward-1920x1080.png) · [1366×768 보유](../../../../outputs/compound-antigen-125-2026-12-07/inventory-1366x768.png) · [1920×1080 보유](../../../../outputs/compound-antigen-125-2026-12-07/inventory-1920x1080.png)
- 122 동결 균열, 124 응고 방해소, 독·출혈·둔화 및 Hub 기준선 회귀를 통과했다. 정적 감사 자체 검사 57개가 통과했다. 카탈로그 103종 기준 코드·씬·프리팹의 수치 차이는 0건이었다. [검증 요약](verification.json)

## 재현

격리 프로젝트의 `Assets/_Project/Editor/W0`에 125번 검사와 기존 Hub 도구를 둔다. 출력 인수에는 절대 경로를 지정한다. [검사 코드](../../../../Tools/ItemBaselineUnity/CompoundAntigenChecks.cs) · [격리 프로젝트 구성](../../../../Tools/ItemBaselineUnity/README.md)

| 검사 | 실행 메서드 | 인수 |
| --- | --- | --- |
| Hub | `NecrocisEditor.CompoundAntigenChecks.Run` | `-antigen125Report` |
| 별도 실행 이어하기 | `NecrocisEditor.CompoundAntigenChecks.RunContinue` | `-antigen125PriorReport`에 Hub 원본 JSON, `-antigen125ContinueReport`에 새 경로 |
| 장 바이옴 | `NecrocisEditor.CompoundAntigenChecks.RunVisual` | `-antigen125VisualReport -soleWidth 1366 -soleHeight 768` |
| 보상·보유 카드 | `NecrocisEditor.CiliatedSoleGameViewChecks.RunCards` | `-cardCopyReport -cardIds compound_antigen -captureCards`, 각 해상도의 `-soleWidth`·`-soleHeight` |

## 임시 아이콘 생성 프롬프트

```text
One isolated high-quality game inventory sprite for Compound Antigen (복합 항원), an original dark organic necrotic roguelike organ. Compact horizontally angled ash bone cell structure with three interlocking pods divided by thin perforated ivory ribs: olive poison, deep crimson bleed, and cool desaturated blue frost. Hand-painted intricate biological textures, crisp silhouette at 96 px, subdued highlights, low-medium saturation, dark-fantasy item icon with dim shadows within the object. No background, no shadows outside the silhouette, no framing, no letters, centered.
```
