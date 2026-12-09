# 119 안정 족궁

2026-12-04 · `steady_step` · Unity 6000.3.9f1

실제로 걷는 중 일반 적과 접촉하면 받는 넉백 거리가 **25%** 줄어든다. 발걸음이 성립한 물리 프레임을 기준으로 한다. 일반 생존 보상에 추가했고, 도감 원화와 접촉 피해를 받으며 밀침이 줄었을 때의 옅은 황금빛 파문을 적용했다. [원본 기획](../../ITEM_REVIEW_2026-11-15.md#119-안정-족궁)

- 일반 적 접촉 넉백의 요청 거리만 ×0.75로 줄이고, 기존 이동 제한을 거쳐 실제 위치에 반영한다. 피해량과 보호막 계산은 기존 경로를 따른다.
- 정지, 막힌 걷기 입력, 대시, 별도 이동 실행에서는 일반 접촉의 원래 거리를 쓴다. 엘리트·보스 접촉, 보스 강제 이동, 지형 이동은 119의 적용 범위 밖이다.
- 보유 상태를 보상·F8·슬롯에서 관리한다. 별도의 재발동 대기 없이 접촉 순간의 걷기 상태를 매번 읽는다.

## 검증

- Hub 검사 98개를 통과했다. 장착 전 걷기와 장착 후 정지는 0.800m, 장착 후 실제 걷기는 0.600m였다. 일반 적 접촉 피해는 4로 같았다. 벽에 막힌 입력, 엘리트·보스 접촉, 일반 대시와 별도 이동 실행에서는 0.800m가 유지됐다. 보스가 직접 지정한 이동 위치와 보호막 전량 흡수 처리도 확인했다. [Hub 검사](hub.json)
- 111~119의 두 획득 순서를 확인했다. 벽을 따라 걸을 때 117은 이속 10.35를 제공했고, 119의 밀침을 받은 뒤 벽에서 멀어지면 이속은 10으로 돌아왔다. 접촉으로 116·118의 지형·대시 조건이 열리지 않았다. F8에서 119만 뺐을 때 0.800m, 실제 Normal 슬롯을 다시 불러왔을 때 걸으며 0.600m가 측정됐다. [Hub 검사](hub.json)
- 새 Unity 실행의 MainMenu 이어하기 검사 14개를 통과했다. 같은 아이템을 보유한 채 정지 시 0.800m, 걷기 중 0.600m를 다시 실측했다. [이어하기 검사](continue.json)
- 장 바이옴에서 일반 적의 PhysX 접촉을 그대로 발생시키고, 검사 기준 넉백 0.800m를 장착 여부에 따라 비교했다. 장착 시 0.600m로 줄었고, 실제 HP 손실은 두 경우 모두 1이었다. [필드 검사](field.json) · [장착 전후 비교 GIF](../../../../outputs/steady-step-119-2026-12-04/contact-comparison.gif)
- 1366×768과 1920×1080에서 보상·보유 카드의 원화와 설명을 확인했다. [보상 카드](../../../../outputs/steady-step-119-2026-12-04/reward-card-1920x1080.png)
- 보호막 회귀 검사 1,055개, 116 착지 연골 회귀 검사 88개, 118 쌍박 보행 회귀 검사 86개를 통과했다. 정적 도구의 자체 검사 57개를 통과했고, 카탈로그 97종 기준 코드·씬·프리팹의 수치 차이는 0건이었다. [검증 요약](verification.json)

## 재현

격리 Unity 프로젝트의 `Assets/_Project/Editor/W0`에 `SteadyStepChecks`와 Hub 검사 헬퍼를 둔다. 각 출력 인수는 별도 절대 경로를 사용한다. [검사 코드](../../../../Tools/ItemBaselineUnity/SteadyStepChecks.cs) · [격리 프로젝트 구성](../../../../Tools/ItemBaselineUnity/README.md)

| 검사 | 실행 메서드 | 인수 |
| --- | --- | --- |
| Hub | `NecrocisEditor.SteadyStepChecks.Run` | `-steadyReport` |
| 별도 실행 이어하기 | `NecrocisEditor.SteadyStepChecks.RunContinue` | `-steadyPriorReport`에 Hub 원본 JSON, `-steadyContinueReport`에 새 경로 |
| 장 바이옴 | `NecrocisEditor.SteadyStepChecks.RunVisual` | `-steadyVisualReport`와 결과 경로, `-soleWidth 1366 -soleHeight 768` |
| 보상·보유 카드 | `NecrocisEditor.CiliatedSoleGameViewChecks.RunCards` | `-cardCopyReport`와 결과 경로, `-cardIds steady_step -captureCards` 및 각 해상도의 `-soleWidth`·`-soleHeight` |
