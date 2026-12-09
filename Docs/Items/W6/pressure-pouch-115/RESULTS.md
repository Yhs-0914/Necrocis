# 115 압력 주머니

2026-12-03 · `pressure_pouch` · Unity 6000.3.9f1

일반 대시를 정상 완료하면 도착점의 수평 반경 **1.1m**에서 일반 적을 바깥쪽으로 **최대 0.55m** 밀어낸다. 대상이 도착점에 겹쳐 있으면 플레이어 정면으로 밀어낸다. 재발동 대기 **3초**는 정상 대시 완료 시점부터 센다. 범위에 적이 없을 때도 충격파가 발생하고 대기가 시작된다. [원본 기획](../../ITEM_REVIEW_2026-11-15.md#115-압력-주머니)

- 엘리트·보스·위치 고정 대상은 움직이지 않으며, 밀침은 피해를 주지 않는다.
- 벽 너머의 대상은 충격파를 받지 않는다. 벽이나 낭떠러지, 전투 구역 경계가 이동을 가로막으면 마지막 안전 지점까지만 밀어낸다.
- 도감의 115번 원화를 카드에 넣었다. 발동 순간 도착점을 중심으로 황금빛 지면 파문이 퍼진다.
- 슬롯에는 보유 상태와 남은 재발동 대기를 기록한다. 충격파와 한 번 끝난 밀침은 복원 때 반복되지 않는다.

## 검증

- Hub 검사 73개를 통과했다. 정확히 1.1m에 있는 적은 0.55m 밀렸다. 1.11m에 있는 적, 엘리트·보스·위치 고정 대상은 기존 위치에 머물렀다. 벽 앞에서는 0.350m에서 멈췄고, 벽 뒤 대상과 단차 아래로 내려가는 경로도 확인했다. 대시 출발이나 중단은 재발동 대기를 시작하지 않았다. [Hub 검사](hub.json)
- 111~115의 두 획득 순서에서 111의 이속, 112의 둔화, 113의 잔상, 114의 걷기 조건이 함께 동작했다. F8에서 115만 제거하고 Normal 슬롯을 다시 불러와 남은 재발동 대기를 확인했다. [Hub 검사](hub.json)
- 별도 Unity 실행의 MainMenu 이어하기에서 다섯 아이템과 115의 남은 재발동 대기가 복원됐다. 새 대시의 충격파와 넉백을 확인했다. 112 장판이 남은 채 Unity가 종료될 때 풀에 오브젝트를 다시 넣던 경로를 정리했다. [이어하기 검사](continue.json)
- 실제 장 바이옴에서 대시가 끝난 위치를 중심으로 충격파가 퍼졌고 BCell을 0.550m 밀었다. 같은 지형에 잠긴 중간 보스 경계를 구성한 검사에서는 경계를 넘기 전에 0.150m에서 멈췄다. [필드 검사](field.json) · [플레이 GIF](../../../../outputs/pressure-pouch-115-2026-12-03/pulse.gif)
- 1366×768과 1920×1080에서 보상·보유 카드의 원화와 설명을 확인했다. 113과 114 검사, Hub 기준 검사 27개, 정적 도구 자체 검사 57개도 통과했다. 코드·씬·프리팹의 93종 카탈로그 수치 차이는 0건이었다. [보상 카드](../../../../outputs/pressure-pouch-115-2026-12-03/reward-card-1920x1080.png) · [검증 요약](verification.json)

## 재현

격리 Unity 프로젝트의 `Assets/_Project/Editor/W0`에서 Hub 검사 헬퍼와 `PressurePouchChecks`를 실행한다. 각 인수에는 별도 절대 경로를 준다. [검사 코드](../../../../Tools/ItemBaselineUnity/PressurePouchChecks.cs) · [격리 프로젝트 구성](../../../../Tools/ItemBaselineUnity/README.md)

| 검사 | 실행 메서드 | 인수 |
| --- | --- | --- |
| Hub | `NecrocisEditor.PressurePouchChecks.Run` | `-pouchReport` |
| 별도 실행 이어하기 | `NecrocisEditor.PressurePouchChecks.RunContinue` | `-pouchPriorReport`에 Hub 원본 JSON, `-pouchContinueReport`에 새 경로 |
| 장 바이옴 | `NecrocisEditor.PressurePouchChecks.RunVisual` | `-pouchVisualReport`와 결과 경로, `-soleWidth 1366 -soleHeight 768` |
| 보상·보유 카드 | `NecrocisEditor.CiliatedSoleGameViewChecks.RunCards` | `-cardCopyReport`와 결과 경로, `-cardIds pressure_pouch -captureCards`와 각 해상도의 `-soleWidth`·`-soleHeight` |
