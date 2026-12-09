# 127 신경 심지

2026-12-09 · `nerve_wick` · Unity 6000.3.9f1

이미 출혈 중인 적에게 **직접 공격으로 중독을 새로 걸면 공격력의 25%를 즉시 추가 피해**로 준다. 대상별 발동 간격은 **5초**다. 모든 독이 사라지고 다시 중독될 때 새 발동 기회가 생긴다. 발동 시 황록색과 붉은색 타격 효과를 표시한다. [원본 기획](../../ITEM_REVIEW_2026-11-15.md#127-신경-심지)

- 출혈 여부와 공격력은 직접 적중 직전에 읽는다. 공격 하나에서 처음 출혈과 독을 함께 걸거나 활성 독을 갱신할 때는 발동하지 않는다. 여러 독이 겹쳐 있어도, 마지막 독이 끝난 뒤 발생한 첫 전환만 자격을 얻는다.
- Q와 주력 W의 투사체·광선, E·R 본체의 아이템 독, 궁수 E 본체의 고유 독이 발동할 수 있다. 분열탄, 보조 광선, 전이 독, 처치 감염, 지속 피해는 발동 조건에서 제외한다. 직접 피해가 면역에 막히면 발동하지 않는다.
- 즉시 피해는 신경 심지의 고유 출처로 정산한다. 같은 논리적 적에게는 대상별 대기가 적용되고, 관계없는 적은 각자 대기를 사용한다. F8 제거, 소유자 비활성화·사망, 런 복원에서 획득 상태와 소수 피해 잔여량을 정리한다.
- 일반 공격 보상에서 한 번 획득할 수 있다. 노션 원화에 접근할 수 없어 내장 이미지 생성 도구로 만든 투명 PNG를 임시 적용했다. [카드 아이콘](../../../../Assets/Resources/ItemIcons/nerve_wick.png)

## 검증

- Hub 검사 94개를 통과했다. 출혈·중독 순서, 독 갱신과 복수 출처, 대상별 5초와 청크 복귀, 면역 타격, Q·W·E와 지연형 R, 궁수 E 고유 독, 126번과의 연계를 확인했다. F8 제거 전후의 소수 피해와 Normal 슬롯 저장·복원도 검사했다. [Hub 검사](hub.json)
- 새 Unity 프로세스의 MainMenu 이어하기 검사 7개를 통과했다. 127·023·029 보유를 복원하고 새 적에서 발동을 확인했다. [이어하기 검사](continue.json)
- 장 바이옴 필드 검사 20개를 통과했다. W로 출혈을 걸고 Q로 처음 독을 걸었을 때, 공격력 40 기준 즉시 피해가 미장착 40에서 장착 50으로 늘었다. [필드 검사](field.json) · [장착 전후 GIF](../../../../outputs/nerve-wick-127-2026-12-09/field-comparison.gif)
- 1366×768과 1920×1080에서 보상·보유 카드 검사를 각각 47개 통과했다. 아이콘과 두 줄 설명이 카드 안에 들어갔다. [1366×768 보상](../../../../outputs/nerve-wick-127-2026-12-09/reward-1366x768.png) · [1920×1080 보상](../../../../outputs/nerve-wick-127-2026-12-09/reward-1920x1080.png) · [1366×768 보유](../../../../outputs/nerve-wick-127-2026-12-09/inventory-1366x768.png) · [1920×1080 보유](../../../../outputs/nerve-wick-127-2026-12-09/inventory-1920x1080.png)
- 독 6,006개, 출혈 784개, 122 동결 균열 74개, 125 복합 항원 102개, 126 산성 밀봉포 63개, Hub 기준선 27개의 회귀 검사를 통과했다. 정적 감사 자체 검사 57개를 통과했고, 카탈로그 105종 기준 직접 수치 차이는 0건이다. [검증 요약](verification.json)

## 재현

격리 프로젝트의 `Assets/_Project/Editor/W0`에 127번 검사와 기존 Hub 도구를 둔다. 출력 인수에는 절대 경로를 지정한다. [검사 코드](../../../../Tools/ItemBaselineUnity/NerveWickChecks.cs) · [격리 프로젝트 구성](../../../../Tools/ItemBaselineUnity/README.md)

| 검사 | 실행 메서드 | 인수 |
| --- | --- | --- |
| Hub | `NecrocisEditor.NerveWickChecks.Run` | `-wick127Report` |
| 별도 실행 이어하기 | `NecrocisEditor.NerveWickChecks.RunContinue` | `-wick127PriorReport`에 Hub 원본 JSON, `-wick127ContinueReport`에 새 경로 |
| 장 바이옴 | `NecrocisEditor.NerveWickChecks.RunVisual` | `-wick127VisualReport -soleWidth 1366 -soleHeight 768` |
| 보상·보유 카드 | `NecrocisEditor.CiliatedSoleGameViewChecks.RunCards` | `-cardCopyReport -cardIds nerve_wick -captureCards`, 각 해상도의 `-soleWidth`·`-soleHeight` |

## 임시 아이콘 생성 프롬프트

```text
One isolated, transparent inventory sprite for Nerve Wick (신경 심지), an original dark organic roguelike. A short twisted bundle of frayed pale ivory sinew and gray chitin resembling a thick curled nerve wick, pinched into a knot by two desaturated crimson vein bands. At one frayed end the fibers are saturated with restrained olive-green venom, with tiny gold-green points inside the fibers and a few dull red inner traces. Organic hand-painted shaded texture, coherent compact form, strong readable silhouette at 96 px, small clean margin on every side. Single object in three-quarter view, no ground, lettering, border, motifs outside the object, detached splash or cast shadow. True alpha transparency outside the object.
```
