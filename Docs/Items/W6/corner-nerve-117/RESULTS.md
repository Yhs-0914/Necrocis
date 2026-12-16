# 117 모서리 감각

2026-12-04 · `corner_nerve` · Unity 6000.3.9f1

이동 판정 가장자리에서 단단한 벽 표면까지 수평 거리가 **0.6m 이하**인 상태로 걸으면 걷기 이동속도가 **+0.35** 오른다. 걷기가 멈추거나 벽에서 벗어나면 보너스가 끝난다. 보상 목록에 복구했으며, 카드에는 도감의 원화를 사용했다. 처음 효과가 적용되는 발걸음에 황백색 파문이 짧게 보인다. [원본 기획과 복구 결정](../../ITEM_REVIEW_2026-11-15.md#117-모서리-감각)

- 고정 물리 벽, 맵의 고정 벽, 낮은 쪽에서 마주하는 상향 절벽을 감지한다. 평평한 바닥, 트리거, 적과 움직이는 물체, 부서지는 잔해, 용암·낭떠러지처럼 비어 있는 지형은 대상에서 제외한다.
- 일반 걷기 발걸음에 적용한다. 대시 속도나 보스 강제 이동·지형 이동 경로와는 별개다. 111·114의 걷기 속도 증가와 합산된다.
- 슬롯에는 보유 상태를 저장한다. 이어하기 후 현재 벽과 걷기 조건에서 다시 판정한다.

## 검증

- Hub 검사 69개를 통과했다. 고정 벽과 0.60m 간격일 때 실제 이동속도는 10.350이었다. 0.61m에서 기본 이속 10으로 돌아왔고, 정지·트리거·움직이는 충돌체·평평한 바닥은 보너스를 주지 않았다. 대시 시작이나 강제 이동에서도 117의 보너스가 해제됐다. [Hub 검사](hub.json)
- 111~117을 정순과 역순으로 얻어 검사했다. 걷기 이속은 111·114·117 동시 적용 시 13.90이었다. 112의 둔화와 115의 밀침, 113의 첫 적중 잔상은 각각 기존 시점에 발동했고, 116은 정상 지형 이동을 기다렸다. F8에서 117을 개별 제거하고 Normal 슬롯을 복원한 뒤 벽을 따라 다시 걸어 보너스를 확인했다. [Hub 검사](hub.json)
- 새 Unity 실행에서 MainMenu 이어하기로 일곱 아이템을 복원했다. 가만히 있을 때 이속 10, 벽을 따라 걸을 때 10.35를 측정했다. [이어하기 검사](continue.json)
- 실제 장 바이옴에서 상향 절벽을 따라 걸을 때 10.35, 멈춘 뒤 10.00을 확인했다. 1366×768과 1920×1080에서 보상·보유 카드의 원화와 설명도 확인했다. [필드 검사](field.json) · [플레이 GIF](../../../../outputs/corner-nerve-117-2026-12-04/wall-walk.gif) · [보상 카드](../../../../outputs/corner-nerve-117-2026-12-04/reward-card-1920x1080.png)
- 055 광폭 혈류, 114 탄성 관절, 116 착지 연골 회귀 검사를 통과했다. 정적 도구 자체 검사 57개를 통과했고, 카탈로그 95종 기준으로 코드·씬·프리팹 수치 차이는 0건이었다. [검증 요약](verification.json)

## 재현

격리 Unity 프로젝트의 `Assets/_Project/Editor/W0`에 `CornerNerveChecks`와 Hub 검사 헬퍼를 둔다. 각 출력 인수는 별도 절대 경로를 사용한다. [검사 코드](../../../../Tools/ItemBaselineUnity/CornerNerveChecks.cs) · [격리 프로젝트 구성](../../../../Tools/ItemBaselineUnity/README.md)

| 검사 | 실행 메서드 | 인수 |
| --- | --- | --- |
| Hub | `NecrocisEditor.CornerNerveChecks.Run` | `-cornerReport` |
| 별도 실행 이어하기 | `NecrocisEditor.CornerNerveChecks.RunContinue` | `-cornerPriorReport`에 Hub 원본 JSON, `-cornerContinueReport`에 새 경로 |
| 절벽 옆 걷기 | `NecrocisEditor.CornerNerveChecks.RunVisual` | `-cornerVisualReport`와 결과 경로, `-soleWidth 1366 -soleHeight 768` |
| 보상·보유 카드 | `NecrocisEditor.CiliatedSoleGameViewChecks.RunCards` | `-cardCopyReport`와 결과 경로, `-cardIds corner_nerve -captureCards` 및 각 해상도의 `-soleWidth`·`-soleHeight` |
