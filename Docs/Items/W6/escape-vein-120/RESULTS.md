# 120 도주 정맥

2026-12-10에 게임에서 삭제했다. 아래 내용은 삭제 전 구현 기록이다. [삭제 기록](../removed-120-121-126-2026-12-10/RESULTS.md)

2026-12-05 · `escape_vein` · Unity 6000.3.9f1

전투 피해로 실제 HP가 줄면 **1.5초 동안 걷기 이동속도 +0.85**, 발동 간격 **8초**. 원본 도감 이미지의 120번 그림을 보상·보유 카드와 F8 목록에 사용한다. 일반 생존 보상에 등록하고, 발동 순간 발밑에 붉은 파문을 표시한다. [원본 기획](../../ITEM_REVIEW_2026-11-15.md#120-도주-정맥)

- 직접 공격·접촉과 적의 지속 피해에 적용한다. 피해 감소와 보호막 처리가 끝나고 실제 정수 HP 손실이 확정된 시점에 발동한다. 부활로 살아남은 경우에도 처리 결과 HP가 이전보다 줄었다면 발동한다.
- 무적, 보호막 전량 흡수, 정수 HP 감소로 이어지지 않은 소수 피해, 지형 피해, 자해·HP 비용은 발동 조건에서 제외한다.
- 이동이 잠겨 있을 때도 남은 시간은 흐른다. 잠금이 풀리면 남은 시간만큼 걷기에 적용된다. 일반 대시는 고유 속도를 사용하며, 기존의 걷기 속도 증감과 합산한다.
- 지속 시간과 재발동 대기는 발동 시점부터 각각 흐른다. Normal 슬롯에는 두 남은 시간을 기록하고, 이어하기에서 복원한다. 기존 저장의 기본값은 0이다. F8에서 제거하면 두 타이머와 속도 보너스를 정리한다.

## 검증

- Hub 검사 125개를 통과했다. 무적·보호막 전량 흡수·지형 피해·우회 피해·HP 비용에서 두 타이머는 0이었다. 같은 피해원에서 소수 피해 0.5가 두 번 쌓여 1 HP가 줄었을 때 처음 발동했다. 적의 지속 피해와 066 부활 처리 후 HP 감소도 확인했다. 발동 경계는 1.5초와 8초였고, 중간에 다시 맞아도 두 타이머는 연장되지 않았다. [Hub 검사](hub.json)
- 잠긴 이동 거리 0m를 확인했고, 잠금이 풀린 뒤 실제 이동은 10.850m/s였다. 070·032·071과 양방향으로 획득했을 때 피해 8은 방어 적용 후 6, 보호막 소진 후 실제 HP 손실 5였다. 반사는 정수 피해 3이었고, 이속은 10 − 1.5 + 0.85 = 9.35였다. [Hub 검사](hub.json)
- 111~120을 양방향으로 획득한 뒤 피격·대시를 이어서 확인했다. 피격 시 120이 발동했고, 일반 대시 완료 뒤 111을 더하면 이속 13.85였다. 113의 후속 적중 대기는 별도로 시작됐다. F8에서 한글 이름으로 120만 빼면 이속이 10으로 돌아왔고, 같은 프로세스에서 Normal 슬롯을 불러오면 두 남은 시간과 이속 10.85가 복원됐다. [Hub 검사](hub.json)
- 새 Unity 프로세스에서 실제 MainMenu 이어하기 검사 11개를 통과했다. Hub 진입 직후 지속 시간 0.993초, 재발동 대기 7.493초가 남아 있었고 이속은 10.85였다. 지속 시간이 끝나면 이속은 10으로 돌아왔고, 남은 재발동 대기 중의 새 피격은 이속을 올리지 않았다. [이어하기 검사](continue.json)
- 장 바이옴 실측 검사 14개를 통과했다. 같은 일반 적에게 접촉한 뒤 키보드로 반대 방향으로 달렸을 때, 걷기 속도는 10.000m/s에서 10.850m/s로 올랐다. 두 경우 모두 실제 HP 손실은 1이었다. [필드 검사](field.json) · [장착 전후 비교 GIF](../../../../outputs/escape-vein-120-2026-12-05/retreat-comparison.gif)
- 1366×768과 1920×1080에서 보상·보유 카드 검사를 각각 47개 통과했다. 원본 아이콘과 두 줄 설명이 카드 안에 표시됐다. [1366×768 보상](../../../../outputs/escape-vein-120-2026-12-05/reward-1366x768.png) · [1920×1080 보상](../../../../outputs/escape-vein-120-2026-12-05/reward-1920x1080.png) · [1366×768 보유](../../../../outputs/escape-vein-120-2026-12-05/inventory-1366x768.png) · [1920×1080 보유](../../../../outputs/escape-vein-120-2026-12-05/inventory-1920x1080.png)
- 보호막 1,055개, 116 착지 연골 88개, 119 안정 족궁 98개, 전투 회복 510개, Hub 기준선 27개의 회귀 검사를 통과했다. 정적 검사 도구의 자체 테스트 57개가 통과했고, 카탈로그 98종을 포함한 코드·씬·프리팹의 수치 차이는 0건이었다. [검증 요약](verification.json)

## 재현

격리 Unity 프로젝트의 `Assets/_Project/Editor/W0`에 `EscapeVeinChecks`와 Hub 검사 헬퍼를 둔다. 각 출력 인수는 별도 절대 경로를 사용한다. [검사 코드](../../../../Tools/ItemBaselineUnity/EscapeVeinChecks.cs) · [격리 프로젝트 구성](../../../../Tools/ItemBaselineUnity/README.md)

| 검사 | 실행 메서드 | 인수 |
| --- | --- | --- |
| Hub | `NecrocisEditor.EscapeVeinChecks.Run` | `-veinReport` |
| 별도 실행 이어하기 | `NecrocisEditor.EscapeVeinChecks.RunContinue` | `-veinPriorReport`에 Hub 원본 JSON, `-veinContinueReport`에 새 경로 |
| 장 바이옴 | `NecrocisEditor.EscapeVeinChecks.RunVisual` | `-veinVisualReport`와 결과 경로, `-soleWidth 1366 -soleHeight 768` |
| 보상·보유 카드 | `NecrocisEditor.CiliatedSoleGameViewChecks.RunCards` | `-cardCopyReport`와 결과 경로, `-cardIds escape_vein -captureCards` 및 각 해상도의 `-soleWidth`·`-soleHeight` |
| 기존 보호막 | `NecrocisEditor.ShieldItemChecks.Run` | `-shieldReport`와 결과 경로, `-shieldPublished` |
| 착지 연골·안정 족궁·전투 회복 | `NecrocisEditor.LandingPadChecks.Run`, `NecrocisEditor.SteadyStepChecks.Run`, `NecrocisEditor.RecoveryItemChecks.Run` | 각각 `-landingReport`, `-steadyReport`, `-recoveryReport`와 결과 경로 |
| Hub 기준선 | `NecrocisEditor.ItemBaselineW0Checks.Run` | `-w0Report`와 결과 폴더 |
