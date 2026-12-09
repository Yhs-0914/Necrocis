# 123 혈흔 추적기

2026-12-06 · `bloodtrail_receptor` · Unity 6000.3.9f1

수평 **4m** 안에서 가장 가까운 출혈 중인 적을 향해 **±40° 이내**로 걸으면 **이동속도 +0.55**. 유틸리티 보상에 등록했고, 추격이 시작될 때 발밑에 붉은 잔입자를 표시한다. [원본 기획](../../ITEM_REVIEW_2026-11-15.md#123-혈흔-추적기)

- 붙잡을 적은 거리로 먼저 고른다. 더 가까운 출혈 대상이 방향 조건을 벗어나면 멀리 있는 적으로 바꾸지 않는다. 거리와 방향은 수평면에서 계산하며 경계 4m와 ±40°를 포함한다.
- 지형이 대각선 이동을 막으면 실제로 허용된 축의 방향을 다시 검사한다. 보너스 이동 거리로 경계를 넘을 때는 일반 걷기 거리로 한 번 더 시도한다. 정지, 막힌 걸음, 대시, 강제 이동에서는 보너스를 적용하지 않는다.
- 기존 출혈 상태를 읽으므로 다른 출혈 효과와 함께 작동하고, 기존 고정 이속 보정과 합산한다. 적이 죽거나 출혈이 끝나면 다음 걷기 판정에서 해제한다. Normal 슬롯에는 보유 여부를 저장하며 이어하기 뒤 새 걸음부터 조건을 계산한다.
- 현재 노션 원화가 열리지 않아 내장 이미지 생성 도구로 만든 투명 PNG를 임시 적용했다. [카드 아이콘](../../../../Assets/Resources/ItemIcons/bloodtrail_receptor.png)

## 검증

- Hub 검사 86개를 통과했다. 4.00m와 ±40°는 포함했고, 4.01m와 ±40.1°는 제외했다. 건강한 가까운 적은 선택에서 건너뛰고, 가까운 출혈 적이 이미 있으면 그 적을 기준으로 각도를 판정했다. 움직이는 중 앞쪽 적이 더 가까워지거나 기존 대상이 사망하면 추격 대상이 바뀌었다. 출혈 만료와 비활성화 뒤에는 기본 이속 10으로 돌아갔다. [Hub 검사](hub.json)
- 실제 키보드 걸음과 지형의 축별 허용을 함께 검사했다. 대각선이 막혀 앞쪽으로 미끄러지면 이속 10.55가 적용됐고, 대상을 향하지 않는 옆쪽 미끄러짐은 기본 속도를 썼다. 보너스 거리만 경계에 걸리는 경우 기본 거리로 이동했고, 입력이 전부 막히거나 별도 이동 실행으로 이동할 때는 추격 보너스가 꺼졌다. [Hub 검사](hub.json)
- 029 출혈 기관의 W 적중으로 출혈을 건 뒤 111 섬모 신발과 양방향 획득 조합을 검증했다. 일반 대시에 123의 걷기 보정은 적용되지 않았고, 대시 뒤 출혈 적을 향해 걸을 때 실제 이속 13.550m/s를 확인했다. F8에서 123만 제거하면 이속이 즉시 10으로 돌아왔고 Normal 슬롯으로 123과 029를 복원했다. [Hub 검사](hub.json)
- 별도 Unity 프로세스의 MainMenu 이어하기 검사 9개를 통과했다. 정지 시 이속 10, 새 적에게 W로 출혈을 건 뒤 실제 추격 이속 10.550m/s를 확인했다. [이어하기 검사](continue.json)
- 장 바이옴에서 같은 일반 적에게 W 투사체로 출혈을 건 뒤 걸었다. 필드 검사 17개를 통과했고, 장착 전 10.000m/s와 장착 후 10.550m/s를 실측했다. 발동할 때 붉은 잔입자를 표시하고 정지하면 이속은 다시 10으로 돌아왔다. [필드 검사](field.json) · [추격 비교 GIF](../../../../outputs/bloodtrail-receptor-123-2026-12-06/pursuit-comparison.gif)
- 1366×768과 1920×1080에서 보상·보유 카드 검사를 각각 47개 통과했다. 임시 아이콘과 설명 두 줄, 글자 그림자가 카드 테두리 안에 표시됐다. [1366×768 보상](../../../../outputs/bloodtrail-receptor-123-2026-12-06/reward-1366x768.png) · [1920×1080 보상](../../../../outputs/bloodtrail-receptor-123-2026-12-06/reward-1920x1080.png) · [1366×768 보유](../../../../outputs/bloodtrail-receptor-123-2026-12-06/inventory-1366x768.png) · [1920×1080 보유](../../../../outputs/bloodtrail-receptor-123-2026-12-06/inventory-1920x1080.png)
- 117 모서리 감각 69개, 118 쌍박 보행 86개, 119 안정 족궁 98개, 116 착지 연골 88개, 출혈 784개, Hub 기준선 27개의 회귀 검사를 통과했다. 정적 검사 도구 자체 테스트 57개가 통과했고, 카탈로그 101종 기준 코드·씬·프리팹의 수치 차이는 0건이었다. [검증 요약](verification.json)

## 재현

격리 프로젝트의 `Assets/_Project/Editor/W0`에 `BloodtrailReceptorChecks`와 기존 Hub 검사 헬퍼를 둔다. 각 출력 인수에는 절대 경로를 지정한다. [검사 코드](../../../../Tools/ItemBaselineUnity/BloodtrailReceptorChecks.cs) · [격리 프로젝트 구성](../../../../Tools/ItemBaselineUnity/README.md)

| 검사 | 실행 메서드 | 인수 |
| --- | --- | --- |
| Hub | `NecrocisEditor.BloodtrailReceptorChecks.Run` | `-bloodtrailReport` |
| 별도 실행 이어하기 | `NecrocisEditor.BloodtrailReceptorChecks.RunContinue` | `-bloodtrailPriorReport`에 Hub 원본 JSON, `-bloodtrailContinueReport`에 새 경로 |
| 장 바이옴 | `NecrocisEditor.BloodtrailReceptorChecks.RunVisual` | `-bloodtrailVisualReport`, `-soleWidth 1366 -soleHeight 768` |
| 보상·보유 카드 | `NecrocisEditor.CiliatedSoleGameViewChecks.RunCards` | `-cardCopyReport`, `-cardIds bloodtrail_receptor -captureCards` 및 각 해상도의 `-soleWidth`·`-soleHeight` |
| 이동 회귀 | `NecrocisEditor.CornerNerveChecks.Run`, `NecrocisEditor.TwinStepChecks.Run`, `NecrocisEditor.SteadyStepChecks.Run`, `NecrocisEditor.LandingPadChecks.Run` | 각각 `-cornerReport`, `-twinReport`, `-steadyReport`, `-landingReport`와 결과 경로 |
| 출혈·Hub 기준선 | `NecrocisEditor.BleedItemChecks.Run`, `NecrocisEditor.ItemBaselineW0Checks.Run` | `-bleedReport`와 결과 경로 및 `-bleedPublished`, `-w0Report`와 결과 폴더 |

## 임시 아이콘 생성 프롬프트

```text
Use case: stylized-concept. Asset type: transparent item icon for Necrocis, a hand-painted dark organic roguelike. One isolated asymmetrical sensory receptor that tracks a blood trail: a compact curved off-white skeletal husk cupping a deep burgundy sensory node, with three short tapering muted crimson tendrils sweeping back. Slightly porous chitin and curved bone ridges, restrained rust-red highlights, strong legible silhouette, no gore or dripping scene, readable at 100-pixel item-card scale. Centered three-quarter view against real transparent alpha with clean margin. No text, symbols, frame, ground, shadows outside the silhouette, environment, or other objects.

Use case: background-extraction. Preserve the existing warm bone shell, deep burgundy sensory node, and three red tapered tendrils exactly. Deliver a clean transparent item sprite with no halo. Every pixel outside the solid painted silhouette, including the gaps between tendrils and around the tips, must be fully transparent. Remove the red and beige light clouds around the outline. Preserve only a narrow antialiased contour at the actual object boundary. Keep the illustration sharp and centered, with a small clean margin and true alpha. No letters, ground, border, scene, drop shadow, glow, or new detail.
```
