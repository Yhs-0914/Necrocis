# 124 응고 방해소

2026-12-07 · `clot_disruptor` · Unity 6000.3.9f1

출혈 중인 적의 **후방 120°**에서 **Q·W가 직접 적중**하면 기존에 예정된 **출혈 1틱**을 즉시 처리한다. 대상별 발동 간격은 **4초**다. 일반 공격 보상에 한 번 획득할 수 있는 아이템으로 등록했고, 발동할 때 붉은 파문을 표시한다. [원본 기획](../../ITEM_REVIEW_2026-11-15.md#124-응고-방해소)

- 적중 직전 적의 논리 방향을 읽는다. Q는 적에서 공격 시작점으로 향하는 방향, W는 투사체와 광선의 실제 입사 방향을 사용한다. 후방 중심에서 양쪽 60° 경계를 포함한다.
- 직접 피해가 유효하고 적이 생존했을 때, 적중 전에 예약돼 있던 미래 틱 하나를 차감해 즉시 처리한다. 출혈이 여러 개면 다음 틱의 피해가 가장 큰 출처를 골라 쓰고, 같으면 더 이른 틱을 고른다. 이미 예정 시각이 도달한 피해는 기존 출혈 처리에 맡긴다.
- 원래 출혈 피해원과 소수 HP 누적값을 사용한다. 앞당긴 틱의 원래 시각은 건너뛰고 이후 틱과 상태 종료 시각은 그대로 둔다. 새로 걸린 출혈은 다음 직접 적중부터 대상이 된다. 분열탄, 보조 광선, 스킬, 간접 피해는 발동 범위 밖이다.
- 대상별 대기는 적의 런타임 생명에 연결한다. Normal 슬롯에는 아이템 보유를 저장하고, 새로 생성되는 적에는 새 대기를 사용한다.
- 노션 원화가 열리지 않아 내장 이미지 생성 도구로 만든 투명 PNG를 임시 적용했다. [카드 아이콘](../../../../Assets/Resources/ItemIcons/clot_disruptor.png)

## 검증

- Hub 검사 60개를 통과했다. 후방 양쪽 60°는 포함하고 60.1°·측면·정면은 제외했다. 적이 피해 처리 콜백 중 돌아도 적중 직전 방향을 사용했고, 무효 타격과 분열탄은 발동하지 않았다. 동일 적의 두 번째 발동은 4초 뒤에 가능했다. 다른 적은 별도 대기를 쓰고, 같은 적이 청크에서 나갔다 돌아오면 기존 대기를 유지했다. [Hub 검사](hub.json)
- 7 피해로 예정된 4틱 중 첫 틱을 Q 직후 앞당겼다. 이후 틱의 시각은 각각 원래 1.0초·1.5초·2.0초였고, 합계는 28 피해였다. 다중 출혈은 피해가 큰 다음 틱, 동률이면 먼저 예정된 틱을 사용했다. 마지막 1.5 피해 틱을 앞당겼을 때 기존 소수 누적은 0.5였고 예정 시각에 같은 틱이 다시 발생하지 않았다. [Hub 검사](hub.json)
- 일반 W 광선, 보조 광선 범위, 029 출혈 기관과 두 획득 순서를 검사했다. 처음 출혈을 거는 적중에서는 발동하지 않았고 후속 적중에서 기존 틱을 사용했다. F8에서 124만 제거하고 Normal 슬롯으로 124와 029를 복원했다. [Hub 검사](hub.json)
- 새 Unity 프로세스의 MainMenu 이어하기 검사 7개를 통과했다. 보유한 124와 029를 복원했고, 새 적의 출혈 틱을 앞당겼다. [이어하기 검사](continue.json)
- 장 바이옴 필드 검사 23개를 통과했다. 같은 일반 적에게 W로 출혈을 건 뒤 실제 Q 키를 누르자 즉시 HP 손실이 장착 전 1, 장착 후 4였다. 원래 출혈 시각이 지나면 두 경우 모두 총 4 HP가 줄었다. [필드 검사](field.json) · [장착 전후 GIF](../../../../outputs/clot-disruptor-124-2026-12-07/bleed-tick-comparison.gif)
- 1366×768과 1920×1080에서 보상·보유 카드 검사를 각각 47개 통과했다. 임시 아이콘과 설명 두 줄, 글자 그림자가 카드 테두리 안에 표시됐다. [1366×768 보상](../../../../outputs/clot-disruptor-124-2026-12-07/reward-1366x768.png) · [1920×1080 보상](../../../../outputs/clot-disruptor-124-2026-12-07/reward-1920x1080.png) · [1366×768 보유](../../../../outputs/clot-disruptor-124-2026-12-07/inventory-1366x768.png) · [1920×1080 보유](../../../../outputs/clot-disruptor-124-2026-12-07/inventory-1920x1080.png)
- 출혈 784개, 113 잔상 근섬유 77개, 122 동결 균열 74개, 123 혈흔 추적기 86개, 보호막 1,055개, Hub 기준선 27개의 회귀 검사를 통과했다. 정적 도구 자체 검사 57개가 통과했고, 카탈로그 102종 기준 코드·씬·프리팹의 수치 차이는 0건이었다. [검증 요약](verification.json)

## 재현

격리 프로젝트의 `Assets/_Project/Editor/W0`에 `ClotDisruptorChecks`와 기존 Hub 검사 헬퍼를 둔다. 각 출력 인수에는 절대 경로를 지정한다. [검사 코드](../../../../Tools/ItemBaselineUnity/ClotDisruptorChecks.cs) · [격리 프로젝트 구성](../../../../Tools/ItemBaselineUnity/README.md)

| 검사 | 실행 메서드 | 인수 |
| --- | --- | --- |
| Hub | `NecrocisEditor.ClotDisruptorChecks.Run` | `-clot124Report` |
| 별도 실행 이어하기 | `NecrocisEditor.ClotDisruptorChecks.RunContinue` | `-clot124PriorReport`에 Hub 원본 JSON, `-clot124ContinueReport`에 새 경로 |
| 장 바이옴 | `NecrocisEditor.ClotDisruptorChecks.RunVisual` | `-clot124VisualReport`, `-soleWidth 1366 -soleHeight 768` |
| 보상·보유 카드 | `NecrocisEditor.CiliatedSoleGameViewChecks.RunCards` | `-cardCopyReport`, `-cardIds clot_disruptor -captureCards` 및 각 해상도의 `-soleWidth`·`-soleHeight` |
| 출혈·보호막 | `NecrocisEditor.BleedItemChecks.Run`, `NecrocisEditor.ShieldItemChecks.Run` | `-bleedReport -bleedPublished`, `-shieldReport -shieldPublished` 및 결과 경로 |
| 113·122·123 | `NecrocisEditor.AfterimageFiberChecks.Run`, `NecrocisEditor.FrozenFissureChecks.Run`, `NecrocisEditor.BloodtrailReceptorChecks.Run` | 각각 `-fiberReport`, `-fissureReport`, `-bloodtrailReport`와 결과 경로 |
| Hub 기준선 | `NecrocisEditor.ItemBaselineW0Checks.Run` | `-w0Report`와 결과 폴더 |

## 임시 아이콘 생성 프롬프트

```text
Use case: stylized-concept. Asset type: transparent Necrocis item icon for 124 Clot Disruptor, a hand-painted dark organic roguelike with bone and muted crimson. One compact organic capsule composed of two ribbed dark burgundy clot-like shell plates partly separated by a narrow cream-colored enzyme seam, with a single small chipped ivory spine wedged between the plates. Organic chitin pores, restrained crimson rim highlights, dark brown shadows, readable silhouette at 100 pixels. Centered three-quarter view of only the object, near-square composition, small clean margin, true alpha transparency outside the silhouette. No people, scene, ground, letters, borders, floating effects, haze, or droplets outside the object.
```
