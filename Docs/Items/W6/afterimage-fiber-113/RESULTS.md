# 113 잔상 근섬유 최초 구현

[현재 수치와 검증](buff-2026-12-03/RESULTS.md)

2026-12-03 · `afterimage_fiber` · Unity 6000.3.9f1

일반 대시를 정상 완료하면 **1.3초** 동안 첫 유효 Q·W 직접 적중을 기다린다. 적중을 처리한 시점의 공격력을 기준으로 **0.18초 뒤 35%** 피해를 그 적 한 마리에게 준다. **재발동 대기 3초**는 직접 적중 시점부터 센다. 카드에는 이동·대시 도감의 113번 원화를 사용했다. [기획과 조합 확인 항목](../../ITEM_REVIEW_2026-11-15.md#113-잔상-근섬유)

| 상황 | 적용 기준 |
| --- | --- |
| 빗나감, 면역, 차단 | 적중 기회를 유지한다. |
| Q가 여러 적에게 닿거나 W가 관통·다중 적중 | 최초 유효 적중의 대상 한 마리를 예약한다. |
| W 광선 및 부가 공격 | W 본체 광선은 직접 적중에 포함한다. 분열·증식·후방 추가탄, E·R, 각종 장판과 지속 피해는 발동하지 않는다. |
| 적 사망·비활성화·풀 재사용 | 예약 당시의 적이 같은 생명으로 필드에 있을 때만 피해를 적용한다. 직접 적중에 사망했다면 재발동 대기만 시작된다. |
| 111·112 동시 보유 | 112는 출발점에 점액을 남기고, 111과 113은 일반 대시 완료 시 각각 이속과 적중 기회를 얻는다. |
| 저장·정리 | 보유와 적중 가능 시간 또는 재발동 대기를 슬롯에 저장한다. 대상에 묶인 예약은 아이템 제거, 플레이어 사망, 장면 전환, 복원에서 정리한다. |

적에게 추가 피해가 적용되는 순간 청백색 섬광과 얇은 파문을 기존 전투 VFX 풀에서 재생한다.

## 실측 결과

- Hub 검사 76개를 통과했다. 기본 공격력 20에서 Q가 적 두 마리의 HP를 각각 20 줄였고, 첫 대상에게만 7을 더 줄였다. 피격 차단과 빗나감은 발동 기회를 유지했다. 공격력 40으로 바뀌기 전에 예약한 Q 잔상은 7을 유지했고, 일반 W 투사체와 W 광선도 각각 잔상을 발동했다. 적 오브젝트를 비활성화한 뒤 같은 오브젝트에 새 적을 설정해도 피해가 넘어가지 않았다. [Hub 검사](hub.json)
- 111·112·113을 정순과 역순으로 얻었을 때 112는 적 이동속도 10을 7.5로 낮췄다. 대시 완료 뒤 111 이속과 113 적중 기회가 함께 적용됐다. F8에서 113을 빼면 대상에 대한 예약이 사라졌다. [Hub 검사](hub.json)
- 슬롯 저장 후 동일 실행에서 남은 적중 가능 시간과 재발동 대기를 각각 복원했다. 별도 Unity 실행의 MainMenu에서 세 아이템과 남은 재발동 대기를 이어한 뒤 새 대시로 113을 다시 발동할 수 있는 상태까지 확인했다. 장판이 활성화된 상태로 Unity를 닫을 때 종료 중인 풀을 새로 만들던 경로도 정리했다. [이어하기 검사 11개](continue.json)
- 장 바이옴에서 대시 후 W로 BCell을 맞혔다. 공격력 20에서 잔상 피해 7, 지연 0.1833초를 실측했다. [필드 검사 10개](field.json) · [실제 전투 GIF](../../../../outputs/afterimage-fiber-113-2026-12-03/afterimage.gif)
- 1366×768과 1920×1080에서 보상·보유 카드의 아이콘과 설명을 확인했다. [1366 검사](cards-1366.json) · [1920 검사](cards-1920.json) · [보상 카드](../../../../outputs/afterimage-fiber-113-2026-12-03/reward-card-1920x1080.png)
- 정적 검사 57개를 통과했다. 카탈로그 91종 기준 코드·씬·프리팹 수치 차이는 0건이다. 111 검사 81개, 112 검사 52개와 캠페인·아이템·Hub·설명·반복 스탯 기준 검사도 통과했다. [검증 요약](verification.json)

## 검증 재현

격리 프로젝트의 `Assets/_Project/Editor/W0`에 아래 검사 파일과 기존 Hub 검사 헬퍼를 복사한다. 출력에는 절대 경로를 사용한다. Hub 검사와 이어하기는 각각 별도 Editor 프로세스에서 실행한다. 필드와 카드 검사는 Game View로 렌더링한다. [113 검사 코드](../../../../Tools/ItemBaselineUnity/AfterimageFiberChecks.cs) · [격리 프로젝트 구성](../../../../Tools/ItemBaselineUnity/README.md)

| 검사 | Unity 메서드 | 결과 경로 인수 |
| --- | --- | --- |
| Hub | `NecrocisEditor.AfterimageFiberChecks.Run` | `-fiberReport` |
| MainMenu 이어하기 | `NecrocisEditor.AfterimageFiberChecks.RunContinue` | `-fiberPriorReport`에 Hub의 원본 JSON, `-fiberContinueReport`에 새 경로 |
| 장 바이옴 | `NecrocisEditor.AfterimageFiberChecks.RunVisual` | `-fiberVisualReport`와 결과 경로, `-soleWidth 1366 -soleHeight 768` |
| 보상·보유 카드 | `NecrocisEditor.CiliatedSoleGameViewChecks.RunCards` | `-cardCopyReport`와 결과 경로, `-cardIds afterimage_fiber -captureCards`, 각 해상도의 `-soleWidth`·`-soleHeight` |
