# 128 한랭 응고체

2026-12-09 · `slow_coagulum` · Unity 6000.3.9f1

**둔화 중인 적에게 Q가 직접 적중**하면 기존 출혈 하나의 지속시간이 **0.6초** 늘어난다. 같은 출혈 부여당 **한 번**, Q 한 번에 **최대 한 명**이며, 발동 시 서리색과 붉은색 타격 효과를 표시한다. [원본 기획](../../ITEM_REVIEW_2026-11-15.md#128-한랭-응고체)

- 둔화와 출혈은 Q 적중 전에 확인한다. Q로 처음 건 둔화나 출혈은 다음 타격부터 발동 조건이 된다. 면역에 막힌 피해는 한도에 포함하지 않는다. Q 한 번에서 유효하게 연장된 첫 적만 적용된다.
- 출혈이 여럿이면 아직 연장되지 않은 출처 중 초당 피해가 가장 큰 출처를 사용한다. 초당 피해가 같으면 다음 틱이 이른 출처를 고른다. 같은 출처가 활성 상태에서 갱신되면 한 번 얻은 0.6초를 유지한다. 만료 뒤 새로 건 출혈은 다시 연장할 수 있다.
- 예정된 틱의 시각, 간격, 출처, 피해량을 그대로 사용한다. 연장된 구간에 다음 틱이 들어올 때 예정된 시각에 피해를 준다. 124 응고 방해소와 함께 사용하면 124는 원래 예정된 틱을 앞당기고, 128은 출혈 종료 시각을 늦춘다.
- 청크에 보관된 같은 출혈은 연장 표시를 유지한다. F8 제거 이후에는 발동이 중단되고, 이미 적용된 연장은 해당 출혈이 끝날 때까지 유지된다. Normal 슬롯은 보유 아이템을 복원한다.
- 일반 공격 보상에서 한 번 획득할 수 있다. 노션 원화가 열리지 않아 내장 이미지 생성 도구로 만든 투명 PNG를 임시 적용했다. [카드 아이콘](../../../../Assets/Resources/ItemIcons/slow_coagulum.png)

## 검증

- Hub 검사 105개를 통과했다. Q 발동과 W·E 제외, Q당 한 명, 면역, 추가 틱 0회와 1회, 026·029 조합과 갱신, 다중 출혈 선택, 124와 두 획득 순서, 청크 복귀, F8 제거와 Normal 슬롯 복원을 확인했다. [Hub 검사](hub.json)
- 새 Unity 프로세스의 MainMenu 이어하기 검사 9개를 통과했다. 128·026·029 보유를 복원하고 Q로 출혈을 연장했다. [이어하기 검사](continue.json)
- 장 바이옴 필드 검사 32개를 통과했다. W로 026 둔화와 029 출혈을 건 뒤 실제 Q를 눌렀다. 이 타이밍에 장착 전 4틱, 장착 후 5틱이 원래 0.8초 간격에서 발생했다. [필드 검사](field.json) · [장착 전후 GIF](../../../../outputs/slow-coagulum-128-2026-12-09/field-comparison.gif)
- 1366×768과 1920×1080의 보상·보유 카드 검사를 각각 47개 통과했다. 아이콘과 두 줄 설명이 카드 안에 들어갔다. [1366×768 보상](../../../../outputs/slow-coagulum-128-2026-12-09/reward-1366x768.png) · [1920×1080 보상](../../../../outputs/slow-coagulum-128-2026-12-09/reward-1920x1080.png) · [1366×768 보유](../../../../outputs/slow-coagulum-128-2026-12-09/inventory-1366x768.png) · [1920×1080 보유](../../../../outputs/slow-coagulum-128-2026-12-09/inventory-1920x1080.png)
- 둔화 13,780개, 출혈 784개, 122 동결 균열 74개, 124 응고 방해소 60개, 127 신경 심지 94개, Hub 기준선 27개의 회귀 검사를 통과했다. 정적 감사 자체 검사 57개를 통과했고, 카탈로그 106종 기준 직접 수치 차이는 0건이다. [검증 요약](verification.json)

## 재현

격리 프로젝트의 `Assets/_Project/Editor/W0`에 128번 검사와 기존 Hub 도구를 둔다. 출력 인수에는 절대 경로를 지정한다. [검사 코드](../../../../Tools/ItemBaselineUnity/SlowCoagulumChecks.cs) · [격리 프로젝트 구성](../../../../Tools/ItemBaselineUnity/README.md)

| 검사 | 실행 메서드 | 인수 |
| --- | --- | --- |
| Hub | `NecrocisEditor.SlowCoagulumChecks.Run` | `-coagulum128Report` |
| 별도 실행 이어하기 | `NecrocisEditor.SlowCoagulumChecks.RunContinue` | `-coagulum128PriorReport`에 Hub 원본 JSON, `-coagulum128ContinueReport`에 새 경로 |
| 장 바이옴 | `NecrocisEditor.SlowCoagulumChecks.RunVisual` | `-coagulum128VisualReport -soleWidth 1366 -soleHeight 768` |
| 보상·보유 카드 | `NecrocisEditor.CiliatedSoleGameViewChecks.RunCards` | `-cardCopyReport -cardIds slow_coagulum -captureCards`, 각 해상도의 `-soleWidth`·`-soleHeight` |

## 임시 아이콘 생성 프롬프트

```text
One original transparent inventory sprite for Cold Coagulum (한랭 응고체), a dark organic hand-painted roguelike. A compact irregular clot of deep wine-red fibrous tissue frozen inside a slate-blue translucent shell. Three or four sharp pale ice ridges and fine cool-white fracture lines follow the chitinous surface, keeping the red center visible through a natural opening. Restrained saturation, hand-painted organic detail, clear silhouette at 96 px, single three-quarter-view object centered with clean margins. Actual transparent alpha beyond the object. No frame, lettering, snowflakes, detached debris, fog, cast shadow, or backdrop.
```
