# 129 혈청 흡착체

2026-12-09 · `serum_leech` · Unity 6000.3.9f1

독과 출혈이 **모두** 걸린 서로 다른 적 **6명**을 처치하면 **체력 1**을 회복한다. 실제로 회복한 뒤 **12초간** 처치 누적을 멈춘다. 회복 시 플레이어 주변에 황금색 파문이 나타난다. [원본 기획](../../ITEM_REVIEW_2026-11-15.md#129-혈청-흡착체)

- 처치를 확정한 피해가 체력에 반영되기 직전의 상태를 읽는다. 직접 공격, 장판, 소환체, 독·출혈의 지속 피해에 의한 플레이어 처치를 포함한다. 만료 시 처리되는 마지막 독 또는 출혈 틱은 그 틱의 상태로 인정한다. 환경 피해가 마무리한 적은 누적 대상에서 제외한다.
- 적마다 논리적 생명 ID로 한 번만 센다. 같은 Unity 오브젝트를 재사용한 새 적은 별개의 처치로 센다. 회복 콜백 중 발생한 추가 처치도 이미 시작한 12초 대기의 적용을 받는다.
- 체력이 가득 차면 6명분을 비축한다. 체력이 줄어든 뒤 조건을 충족하는 다음 처치에서 비축분을 쓰고 대기가 시작된다. 대기 중 처치는 누적하지 않으며 일시정지 메뉴는 대기 시간도 멈춘다.
- Normal 슬롯에 진행 중인 처치 수와 남은 정지 시간을 저장한다. 옛 저장 데이터의 기본값은 0이다. F8 제거 후 다시 획득하면 새 누적을 시작한다.
- 생존 보상에서 한 번 획득할 수 있다. 노션 원화가 열리지 않아 내장 이미지 생성 도구로 만든 투명 PNG를 임시 적용했다. [카드 아이콘](../../../../Assets/Resources/ItemIcons/serum_leech.png)

## 검증

- Hub 검사 59개를 통과했다. 상태 하나만 있는 적과 환경 피해의 제외, 처치 순간의 상태, 중복 알림과 오브젝트 재사용, 장판·독·출혈 마지막 틱, 6명째 회복, 12초 전후와 일시정지, 최대 체력 비축, 024·029 두 획득 순서, F8 제거와 실제 Normal 슬롯 누적 복원을 확인했다. [Hub 검사](hub.json)
- 새 Unity 프로세스의 MainMenu 이어하기 검사 10개를 통과했다. 보유 아이템과 남은 대기를 복원하고 대기 종료 후 누적이 재개되는지 확인했다. [이어하기 검사](continue.json)
- 장 바이옴 필드 검사 41개를 통과했다. W로 독·출혈을 걸고 Q로 적을 처치했다. 여섯 번째 적에게 실제 Q를 입력했을 때 미장착 0, 장착 시 체력 1 회복을 확인했다. [필드 검사](field.json) · [장착 전후 GIF](../../../../outputs/serum-leech-129-2026-12-09/field-comparison.gif)
- 1366×768과 1920×1080에서 보상·보유 카드 검사를 각각 47개 통과했다. 아이콘과 두 줄 설명이 카드 안에 들어갔다. [1366×768 보상](../../../../outputs/serum-leech-129-2026-12-09/reward-1366x768.png) · [1920×1080 보상](../../../../outputs/serum-leech-129-2026-12-09/reward-1920x1080.png) · [1366×768 보유](../../../../outputs/serum-leech-129-2026-12-09/inventory-1366x768.png) · [1920×1080 보유](../../../../outputs/serum-leech-129-2026-12-09/inventory-1920x1080.png)
- 독 6,006개, 출혈 784개, 혈액 계약 2,284개, 121 전염 점액 91개, 127 신경 심지 94개, 128 한랭 응고체 105개, Hub 기준선 27개의 회귀 검사를 통과했다. 정적 감사 자체 검사 57개를 통과했고, 카탈로그 107종 기준 직접 수치 차이는 0건이다. [검증 요약](verification.json)

## 재현

격리 프로젝트의 `Assets/_Project/Editor/W0`에 129번 검사와 기존 Hub 도구를 둔다. 출력 인수에는 절대 경로를 지정한다. [검사 코드](../../../../Tools/ItemBaselineUnity/SerumLeechChecks.cs) · [격리 프로젝트 구성](../../../../Tools/ItemBaselineUnity/README.md)

| 검사 | 실행 메서드 | 인수 |
| --- | --- | --- |
| Hub | `NecrocisEditor.SerumLeechChecks.Run` | `-serum129Report` |
| 별도 실행 이어하기 | `NecrocisEditor.SerumLeechChecks.RunContinue` | `-serum129PriorReport`에 Hub 원본 JSON, `-serum129ContinueReport`에 새 경로 |
| 장 바이옴 | `NecrocisEditor.SerumLeechChecks.RunVisual` | `-serum129VisualReport -soleWidth 1366 -soleHeight 768` |
| 보상·보유 카드 | `NecrocisEditor.CiliatedSoleGameViewChecks.RunCards` | `-cardCopyReport -cardIds serum_leech -captureCards`, 각 해상도의 `-soleWidth`·`-soleHeight` |

## 임시 아이콘 생성 프롬프트

```text
One isolated transparent inventory sprite for Serum Leech (혈청 흡착체), original dark organic hand-painted roguelike art. A small doubled-over charcoal and dark mauve leech-like organ with blunt plated ridges, two soft cracked ivory suction pads tucked underneath, and one translucent muted amber serum sac protected by red-brown tissue. Compact distinct comma-like shape, realistic organic surface detail and strong silhouette at 96 pixels, subdued palette, centered three-quarter view. Transparent alpha around the entire object. No lettering, frame, backdrop, cast shadow, detached fluid, or scene.
```
