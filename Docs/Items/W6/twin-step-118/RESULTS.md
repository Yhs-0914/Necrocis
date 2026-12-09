# 118 쌍박 보행

2026-12-04 · `twin_step` · Unity 6000.3.9f1

일반 대시를 정상 완료한 뒤 **1.5초 안에 1.5m 이상** 걸으면 해당 대시의 남은 대기시간이 **최대 0.25초** 줄어든다. 한 대시에서 한 번만 적용되며, 감소에 성공한 때부터 **4초** 동안 다시 발동할 수 없다. 일반 보상에 복구했고, 도감 원화와 발동 순간 나타나는 두 개의 주황빛 파문을 적용했다. [원본 기획과 복구 결정](../../ITEM_REVIEW_2026-11-15.md#118-쌍박-보행)

- 물리 판정을 통과한 수평 걷기 거리를 합산한다. 돌아서거나 잠깐 멈춰도 1.5초 창 안의 걷기 거리는 누적된다. 대시·강제 이동·막힌 입력은 거리에 들어가지 않는다.
- 남은 대기시간이 0.25초보다 짧으면 0까지만 줄인다. 이미 준비된 대시는 118의 재발동 대기를 시작하지 않는다. 새 대시가 시작되면 이전 대시의 거리 집계를 닫는다.
- 슬롯에는 보유 상태와 118의 남은 재발동 대기를 기록한다. 이어하기에서는 진행 중이던 대시의 걷기 거리 집계를 종료한다.

## 검증

- Hub에서 검사 86개를 통과했다. 1.49m는 발동하지 않았고 1.50초 경계에 1.50m를 채우면 발동했다. 경과 시간이 1.50초를 넘으면 발동하지 않았다. 남은 대기가 0.10초인 경우 0까지만 줄었다. 정상 대시 이후 왕복 걷기로 0.25초를 줄인 뒤 실제 두 번째 대시가 원래 대기 종료 전에 시작됐다. 중단된 대시, 강제 이동과 막힌 걷기는 발동하지 않았다. [Hub 검사](hub.json)
- 111~118을 두 획득 순서로 확인했다. 111·117의 이동속도 증가로 실제 걷기 거리를 채웠고, 114·112·113·115·116의 기존 발동 조건도 유지됐다. F8에서 118만 제거할 수 있었고, 슬롯 복원에서 남은 4초 대기와 이전 대시 거리의 초기화를 각각 확인했다. [Hub 검사](hub.json)
- 새 Unity 실행의 MainMenu에서 이어하기 검사 11개를 통과했다. 측정 시점의 남은 재발동 대기 2.818초를 복원했고, 재사용이 가능해진 다음 대시에서 다시 0.25초를 줄였다. [이어하기 검사](continue.json)
- 실제 장 바이옴에서 대시를 마치고 일정 거리를 걷자 대기시간이 0.25초 줄어들었다. 두 번째 대시의 실제 입력이 원래 대기 종료 전에 받아들여졌고, 발동 파문을 함께 촬영했다. [필드 검사](field.json) · [플레이 GIF](../../../../outputs/twin-step-118-2026-12-04/double-dash.gif)
- 1366×768과 1920×1080에서 보상·보유 카드의 원화와 두 줄 설명을 확인했다. 정적 도구 자체 검사 57개를 통과했고, 카탈로그 96종 기준으로 코드·씬·프리팹 수치 차이는 0건이었다. [보상 카드](../../../../outputs/twin-step-118-2026-12-04/reward-card-1920x1080.png) · [검증 요약](verification.json)
- 055 광폭 혈류 715개, 115 압력 주머니 73개, 117 모서리 감각 69개와 Hub 기준 검사 27개를 다시 통과했다. [검증 요약](verification.json)

## 재현

격리 Unity 프로젝트의 `Assets/_Project/Editor/W0`에 `TwinStepChecks`와 Hub 검사 헬퍼를 둔다. 출력 인수에는 별도 절대 경로를 사용한다. [검사 코드](../../../../Tools/ItemBaselineUnity/TwinStepChecks.cs) · [격리 프로젝트 구성](../../../../Tools/ItemBaselineUnity/README.md)

| 검사 | 실행 메서드 | 인수 |
| --- | --- | --- |
| Hub | `NecrocisEditor.TwinStepChecks.Run` | `-twinReport` |
| 별도 실행 이어하기 | `NecrocisEditor.TwinStepChecks.RunContinue` | `-twinPriorReport`에 Hub 원본 JSON, `-twinContinueReport`에 새 경로 |
| 장 바이옴 | `NecrocisEditor.TwinStepChecks.RunVisual` | `-twinVisualReport`와 결과 경로, `-soleWidth 1366 -soleHeight 768` |
| 보상·보유 카드 | `NecrocisEditor.CiliatedSoleGameViewChecks.RunCards` | `-cardCopyReport`와 결과 경로, `-cardIds twin_step -captureCards` 및 각 해상도의 `-soleWidth`·`-soleHeight` |
