# 130 냉포 발아체

2026-12-09 · `cold_bloom` · Unity 6000.3.9f1

둔화된 **일반 적**을 처치하면 반경 **1.5m**에서 가장 가까운 일반 적 **최대 2명**에게 **1.2초간 15% 둔화**를 건다. 발동 간격은 **4초**다. 발동 위치에는 서리색 파문이 나타난다. [원본 기획](../../ITEM_REVIEW_2026-11-15.md#130-냉포-발아체)

- 적을 쓰러뜨린 피해가 반영되기 직전의 상태와 위치를 사용한다. 일반 몬스터만 발동 원점과 대상이 될 수 있다. 엘리트와 보스, 환경 피해가 마무리한 처치는 제외한다.
- 처치된 적에서의 수평 거리로 두 대상을 고르고, 동거리는 논리적 적 ID로 정한다. 유효 대상이 없어 전파하지 못하면 4초 대기를 소모하지 않는다.
- 전파 둔화는 별도 출처를 사용한다. 냉포 발아체의 둔화만 걸린 적은 재전파 조건을 충족하지 않는다. 전파 둔화와 별도로 걸린 둔화가 함께 존재하면 재전파 조건을 충족한다. 여러 둔화 중 가장 강한 효과가 적용되며, 강한 둔화가 먼저 끝나면 남은 전파 둔화가 이어진다.
- Normal 슬롯은 남은 4초 대기를 저장한다. 전파 둔화는 런타임 청크 복귀 때 출처와 남은 시간을 유지한다. F8에서 제거하면 활성 적과 보관된 적의 전파 둔화가 해제되고, 다시 획득하면 새 대기를 사용한다.
- 유틸리티 보상에서 한 번 획득할 수 있다. 노션 원화가 열리지 않아 내장 이미지 생성 도구로 만든 투명 PNG를 임시 적용했다. [카드 아이콘](../../../../Assets/Resources/ItemIcons/cold_bloom.png)

## 검증

- Hub 검사 63개를 통과했다. 일반·엘리트·보스 및 환경 피해의 범위, 반경 경계, 가장 가까운 두 명, 15% 둔화와 1.2초 종료, 4초 전후, 강한 둔화와 전파 둔화의 공존을 확인했다. 청크 복귀 후 전파 둔화 단독으로는 연쇄되지 않고, 별도의 둔화가 있으면 발동하는지 확인했다. 026과 두 획득 순서, 122 시간 소모, F8 제거 및 Normal 슬롯 복원도 검사했다. [Hub 검사](hub.json)
- 새 Unity 프로세스의 MainMenu 이어하기 검사 10개를 통과했다. 130·026을 복원한 뒤 남은 대기 시간을 검사했고, 대기 종료 후 다음 유효 처치부터 다시 발동했다. [이어하기 검사](continue.json)
- 장 바이옴 필드 검사 25개를 통과했다. W로 026 둔화를 건 일반 적을 실제 Q 입력으로 처치했다. 검증용 Q 타격 범위는 처치 대상 한 명에게 맞췄다. 미장착 시 전파 0명, 장착 시 두 명에게 15% 둔화를 확인했다. [필드 검사](field.json) · [장착 전후 GIF](../../../../outputs/cold-bloom-130-2026-12-09/field-comparison.gif)
- 1366×768과 1920×1080의 보상·보유 카드 검사를 각각 47개 통과했다. 아이콘과 두 줄 설명이 카드 안에 들어갔다. [1366×768 보상](../../../../outputs/cold-bloom-130-2026-12-09/reward-1366x768.png) · [1920×1080 보상](../../../../outputs/cold-bloom-130-2026-12-09/reward-1920x1080.png) · [1366×768 보유](../../../../outputs/cold-bloom-130-2026-12-09/inventory-1366x768.png) · [1920×1080 보유](../../../../outputs/cold-bloom-130-2026-12-09/inventory-1920x1080.png)
- 둔화 계열 13,780개, 112 마찰 점액 52개, 121 전염 점액 91개, 122 동결 균열 74개, 129 혈청 흡착체 59개, Hub 기준선 27개의 회귀 검사를 통과했다. 정적 감사 자체 검사 57개를 통과했고, 카탈로그 108종 기준 직접 수치 차이는 0건이다. [검증 요약](verification.json)

## 재현

격리 프로젝트의 `Assets/_Project/Editor/W0`에 130번 검사와 기존 Hub 도구를 둔다. 출력 인수에는 절대 경로를 지정한다. [검사 코드](../../../../Tools/ItemBaselineUnity/ColdBloomChecks.cs) · [격리 프로젝트 구성](../../../../Tools/ItemBaselineUnity/README.md)

| 검사 | 실행 메서드 | 인수 |
| --- | --- | --- |
| Hub | `NecrocisEditor.ColdBloomChecks.Run` | `-bloom130Report` |
| 별도 실행 이어하기 | `NecrocisEditor.ColdBloomChecks.RunContinue` | `-bloom130PriorReport`에 Hub 원본 JSON, `-bloom130ContinueReport`에 새 경로 |
| 장 바이옴 | `NecrocisEditor.ColdBloomChecks.RunVisual` | `-bloom130VisualReport -soleWidth 1366 -soleHeight 768` |
| 보상·보유 카드 | `NecrocisEditor.CiliatedSoleGameViewChecks.RunCards` | `-cardCopyReport -cardIds cold_bloom -captureCards`, 각 해상도의 `-soleWidth`·`-soleHeight` |

## 임시 아이콘 생성 프롬프트

```text
One original isolated transparent inventory sprite for Cold Bloom (냉포 발아체), an organic dark roguelike item icon. A low, tight cluster of four cold blue-gray chitin petals unfurling from a round soot-purple spore bud. Frosted ivory edges and tiny pale cyan crystalline veins hug the surface; hollow biological hollows and rough inner membranes, subtle desaturated blue light, dark muted shadows. Strong small-scale silhouette readable at 96 pixels. Organic hand-painted texture, clean edges, centered single object in three-quarter view, with generous margin. Truly transparent alpha around it. No letters, panel, background, detached snowflakes, dust, or shadow outside the object.
```
