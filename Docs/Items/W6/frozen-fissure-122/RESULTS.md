# 122 동결 균열

2026-12-06 · `frozen_fissure` · Unity 6000.3.9f1

둔화가 걸린 적에게 E·R이 처음 직접 적중하면 둔화 **최대 0.75초**를 소모해 **공격력 55%**의 추가 피해를 준다. 대상별 발동 간격 **6초**, 시전당 **최대 2명**이다. 일반 공격 보상 풀에 한 번 획득할 수 있는 아이템으로 등록했다. [원본 기획](../../ITEM_REVIEW_2026-11-15.md#122-동결-균열)

- 둔화가 0.75초 미만이면 그 잔여 시간을 소모하고 동일한 55%를 적용한다. 공격력은 시전 순간을 기준으로 한다. 여러 둔화가 겹치면 비율이 가장 큰 출처 하나를 고르고, 동률이면 종료가 가장 늦은 것을 소모한다. 그 외 출처는 원래 종료 시각을 유지한다.
- 첫 유효한 직접 적중 직전의 둔화를 판정한다. 같은 시전의 후속 화살이나 R의 바이러스 폭발, Q·W와 지속 피해는 제외한다. 시전의 기본 피해만으로 처치됐거나 직접 피해가 무효·반사된 표적에서는 발동하지 않는다.
- 보스도 기존 둔화가 있고 직접 피해를 받아 살아남으면 같은 조건으로 적용한다. 추가 피해 역시 일반 피해 판정을 거친다.
- 026과 같은 출처의 둔화가 E·R 적중에서 갱신되면 갱신된 시간에서 차감한다. 112 장판에서 차감한 시간은 같은 장판의 반복 갱신에도 반영하고, 새 장판은 별도 출처가 된다.
- 대상별 대기는 적의 런타임 생명에 연결한다. 같은 적이 청크에서 나갔다 돌아와도 대기를 공유하고, 이어하기로 새로 생성된 적은 새 대기를 사용한다. Normal 슬롯에는 아이템 보유를 기록한다.
- 노션 원화는 현재 접근할 수 없어 기본 이미지 생성 도구로 만든 투명 PNG를 임시 적용했다. 발동 시 청백색 파편으로 표시한다. [카드 아이콘](../../../../Assets/Resources/ItemIcons/frozen_fissure.png)

## 검증

- Hub 검사 74개를 통과했다. 공격력 20에서 추가 피해 11을 확인했다. 둔화 0.31초는 전량, 긴 둔화는 0.75초를 소모했다. 가장 강한 둔화가 없어지면 약한 출처가 기존 종료 시각까지 이어졌고, 무효 처리된 타격은 둔화를 소모하지 않았다. 두 번째 발동은 대상별 6초가 지난 뒤에 가능했다. 같은 적이 청크에서 나갔다 복원된 직후에는 기존 대기가 남아 있었다. [Hub 검사](hub.json)
- 전사·궁수·마법사의 E·R 여섯 경로를 검증했다. 전사 E로 세 적을 맞혀도 두 대상만 발동했다. 궁수 E의 여러 화살은 시전 한도를 공유했고, 궁수 R의 바이러스 폭발에 맞은 옆 적에는 발동하지 않았다. 둔화된 보스에게 마법사 R을 시전한 뒤 공격력을 20에서 40으로 올려도 추가타는 시전 시점 기준인 11이었다. [Hub 검사](hub.json)
- 026 빙결 신경과 112 마찰 점액 각각을 122와 양방향으로 획득했다. 026의 같은 타격 갱신과 112의 매 프레임 갱신에서 소모한 시간이 복구되지 않았다. F8에서 122만 제거하고 실제 Normal 슬롯으로 두 아이템을 복원했다. [Hub 검사](hub.json)
- 새 Unity 프로세스의 MainMenu 이어하기 검사 8개를 통과했다. 026과 122 보유가 복원됐고, 새 적에게 추가 피해 11이 들어갔다. [이어하기 검사](continue.json)
- 장 바이옴 필드 검사 18개를 통과했다. 공격력 20에서 키보드 E로 같은 일반 적을 맞혔을 때 즉시 HP 손실은 장착 전 5, 장착 후 16이었다. 기존 둔화의 종료 시각이 0.75초 앞당겨졌고 별도의 청백색 파편이 나타났다. [필드 검사](field.json) · [장착 전후 GIF](../../../../outputs/frozen-fissure-122-2026-12-06/fissure-comparison.gif)
- 1366×768과 1920×1080에서 보상·보유 카드 검사를 각각 47개 통과했다. 최종 설명 두 줄과 그림자, 임시 아이콘이 카드 안에 표시됐다. [1366×768 보상](../../../../outputs/frozen-fissure-122-2026-12-06/reward-1366x768.png) · [1920×1080 보상](../../../../outputs/frozen-fissure-122-2026-12-06/reward-1920x1080.png) · [1366×768 보유](../../../../outputs/frozen-fissure-122-2026-12-06/inventory-1366x768.png) · [1920×1080 보유](../../../../outputs/frozen-fissure-122-2026-12-06/inventory-1920x1080.png)
- 둔화 13,780개, 112 마찰 점액 52개, 독 6,006개, 121 전염 점액 91개, Hub 기준선 27개의 회귀 검사를 통과했다. 정적 검사 도구의 자체 검사 57개가 통과했고, 카탈로그 100종 기준 코드·씬·프리팹의 수치 차이는 0건이었다. [검증 요약](verification.json)

## 재현

격리 프로젝트의 `Assets/_Project/Editor/W0`에 `FrozenFissureChecks`와 기존 Hub 검사 헬퍼를 둔다. 각 출력 인수에는 절대 경로를 지정한다. [검사 코드](../../../../Tools/ItemBaselineUnity/FrozenFissureChecks.cs) · [격리 프로젝트 구성](../../../../Tools/ItemBaselineUnity/README.md)

| 검사 | 실행 메서드 | 인수 |
| --- | --- | --- |
| Hub | `NecrocisEditor.FrozenFissureChecks.Run` | `-fissureReport` |
| 별도 실행 이어하기 | `NecrocisEditor.FrozenFissureChecks.RunContinue` | `-fissurePriorReport`에 Hub 원본 JSON, `-fissureContinueReport`에 새 경로 |
| 장 바이옴 | `NecrocisEditor.FrozenFissureChecks.RunVisual` | `-fissureVisualReport`, `-soleWidth 1366 -soleHeight 768` |
| 보상·보유 카드 | `NecrocisEditor.CiliatedSoleGameViewChecks.RunCards` | `-cardCopyReport`, `-cardIds frozen_fissure -captureCards` 및 각 해상도의 `-soleWidth`·`-soleHeight` |
| 둔화·112·독·121 | `NecrocisEditor.SlowItemChecks.Run`, `NecrocisEditor.FrictionMucusChecks.Run`, `NecrocisEditor.PoisonItemChecks.Run`, `NecrocisEditor.InfectiousMucusChecks.Run` | 각각 `-slowReport -slowPublished`, `-frictionReport`, `-poisonReport`, `-mucus121Report`와 결과 경로 |
| Hub 기준선 | `NecrocisEditor.ItemBaselineW0Checks.Run` | `-w0Report`와 결과 폴더 |

## 임시 아이콘 생성 프롬프트

```text
Use case: stylized-concept. Asset type: transparent inventory sprite for Necrocis, a dark hand-painted organic roguelike. Create a single frozen fissure, an uneven dark slate-blue chitin fragment split in two by one sharply readable diagonal hairline fracture with pale glacial cyan light deep in the crack. Minimal skeletal pores with chitin ridges, small angular ice crystals fused to the outer contour, muted slate, steel, off-white and restrained ice teal, rich deep shadows, chunky clean edges and readable at 100 pixels. Compact nearly square silhouette with some asymmetry; three-quarter tilted view and a small clean transparent margin. One object only. Actual alpha transparency. No ground, glow outside the silhouette, smoke, UI, label, border, scenery or other objects.
```
