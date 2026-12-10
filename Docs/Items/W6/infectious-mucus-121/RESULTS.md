# 121 전염 점액

2026-12-10에 게임에서 삭제했다. 아래 내용은 삭제 전 구현 기록이다. [삭제 기록](../removed-120-121-126-2026-12-10/RESULTS.md)

2026-12-06 · `infectious_mucus` · Unity 6000.3.9f1

중독된 적을 처치하면 수평 **2m** 안에서 중독 상태가 아닌 가장 가까운 적 **1명**에게 독의 남은 틱을 옮긴다. 전이에 성공하면 **3초** 대기가 시작된다. 같은 독은 한 번만 옮겨진다. 보상은 일반 공격 풀에서 한 번 획득할 수 있다. [원본 기획](../../ITEM_REVIEW_2026-11-15.md#121-전염-점액)

- 독이 여러 출처에서 들어왔으면 틱 피해를 간격으로 나눈 값이 가장 큰 독을 고른다. 같으면 다음 틱이 먼저 돌아오는 독을 선택한다. 남은 틱의 피해량, 간격, 다음 틱 시각과 종료 시각을 승계한다. 이미 처리된 틱이나 피해원의 소수 HP 누적값은 새 대상에 옮기지 않는다.
- 독 틱으로 적을 처치해도 후속 틱이 남아 있으면 전이한다. 078 감염 전이는 같은 처치에서 별도의 새 독을 생성할 수 있다.
- 121이나 원본 독을 건 아이템이 제거되면 옮겨진 독도 만료된다. 독성 점막을 상위 등급으로 교체할 때도 이전 등급의 독이 사라진다. 적이 같은 런에서 비활성화됐다 돌아오는 경우도 같은 획득 상태를 참조한다.
- 전이 순간에는 기존 감염 전이 선을 한 대상에게 표시하고, 대상에게 녹색 중독 표시를 켠다. Normal 저장에는 남은 대기 시간을 기록한다.
- 노션 원화는 현재 접근할 수 없어 기본 이미지 생성 도구로 만든 투명 PNG를 임시 적용했다. [카드 아이콘](../../../../Assets/Resources/ItemIcons/infectious_mucus.png)

## 검증

- Hub 검사 91개를 통과했다. 2m 경계 안의 한 대상만 전이받았고, 가까운 중독 적과 2.01m 밖의 적은 건너뛰었다. 처음 적이 7 피해 틱을 이미 한 번 받은 뒤 처치되면, 새 대상은 원래 시각에 7 피해를 세 번 받아 총 21 HP를 잃었다. 남은 틱이 없거나 대상이 없으면 대기 시간이 생기지 않았다. 옮겨진 독은 대기가 끝난 뒤에도 재전이하지 않았다. [Hub 검사](hub.json)
- 023 독성 점막, 078 감염 전이와 양방향으로 획득했다. 023의 남은 틱과 078이 새로 만든 독이 각각 같은 대상에게 적용됐고, 023을 빼면 121이 옮긴 023의 틱만 사라졌다. F8에서 121을 빼고 실제 Normal 슬롯을 불러오는 검사도 진행했다. [Hub 검사](hub.json)
- 전이받은 적을 일시 정지하고 복원했을 때, 유효한 독의 소수 HP 값 0.5가 유지됐다. 일시 정지 직전이나 일시 정지 중에 121을 빼면 복원 시 해당 독과 소수 HP 값이 함께 정리됐다. [Hub 검사](hub.json)
- Unity를 종료한 뒤 새 프로세스의 MainMenu 이어하기 검사 11개를 통과했다. Normal 슬롯에서 아이템과 남은 대기를 불러왔고, 대기가 끝나는 시점에 다시 전이할 수 있었다. [이어하기 검사](continue.json)
- 장 바이옴의 일반 적에게 같은 W 투사체를 적중시킨 뒤 비교했다. 023만 보유했을 때 옆 적의 실제 HP 손실은 0, 121을 함께 보유했을 때는 첫 전이 틱으로 1이었다. 반경 밖의 세 번째 적에는 독이 옮겨가지 않았다. [필드 검사](field.json) · [전이 비교 GIF](../../../../outputs/infectious-mucus-121-2026-12-06/poison-transfer-comparison.gif)
- 1366×768과 1920×1080에서 보상·보유 카드 검사를 각각 47개 통과했다. 임시 아이콘과 두 줄 설명, 글자 그림자가 테두리 안에 표시됐다. [1366×768 보상](../../../../outputs/infectious-mucus-121-2026-12-06/reward-1366x768.png) · [1920×1080 보상](../../../../outputs/infectious-mucus-121-2026-12-06/reward-1920x1080.png) · [1366×768 보유](../../../../outputs/infectious-mucus-121-2026-12-06/inventory-1366x768.png) · [1920×1080 보유](../../../../outputs/infectious-mucus-121-2026-12-06/inventory-1920x1080.png)
- 독 6,006개, 출혈 784개, Hub 기준선 27개의 회귀 검사를 통과했다. 정적 도구 자체 검사 57개가 통과했고, 카탈로그 99종 기준 코드·씬·프리팹의 수치 차이는 0건이었다. [검증 요약](verification.json)

## 재현

격리 프로젝트의 `Assets/_Project/Editor/W0`에 `InfectiousMucusChecks`와 기존 Hub 검사 헬퍼를 둔다. 각 출력 인수에는 절대 경로를 지정한다. [검사 코드](../../../../Tools/ItemBaselineUnity/InfectiousMucusChecks.cs) · [격리 프로젝트 구성](../../../../Tools/ItemBaselineUnity/README.md)

| 검사 | 실행 메서드 | 인수 |
| --- | --- | --- |
| Hub | `NecrocisEditor.InfectiousMucusChecks.Run` | `-mucus121Report` |
| 별도 실행 이어하기 | `NecrocisEditor.InfectiousMucusChecks.RunContinue` | `-mucus121PriorReport`에 Hub 원본 JSON, `-mucus121ContinueReport`에 새 경로 |
| 장 바이옴 | `NecrocisEditor.InfectiousMucusChecks.RunVisual` | `-mucus121VisualReport`, `-soleWidth 1366 -soleHeight 768` |
| 보상·보유 카드 | `NecrocisEditor.CiliatedSoleGameViewChecks.RunCards` | `-cardCopyReport`, `-cardIds infectious_mucus -captureCards` 및 각 해상도의 `-soleWidth`·`-soleHeight` |
| 독·출혈 | `NecrocisEditor.PoisonItemChecks.Run`, `NecrocisEditor.BleedItemChecks.Run` | 각각 `-poisonReport`, `-bleedReport -bleedPublished` 및 결과 경로 |
| Hub 기준선 | `NecrocisEditor.ItemBaselineW0Checks.Run` | `-w0Report`와 결과 폴더 |

## 임시 아이콘 생성 프롬프트

```text
Use case: stylized-concept. Asset type: transparent inventory icon for Necrocis, a dark organic roguelike, item 121 Infectious Mucus. One compact asymmetric trail of an olive-green translucent mucus membrane, a wide low central form split into two tapered branches with one attached amber-green droplet at each tip. Hand-painted retro game icon with a strongly readable organic shape in a 100-pixel square. Chitinous scalloped holes, subtle soft reflections, restrained olive green and pale yellow-green rim highlights, deep warm shadows, no neon. Three-quarter side view with a gentle lower-left to upper-right angle. Whole object centered with a small clean margin and true transparent background. No scenery, cast shadow, lettering, symbols, frame, texture backdrop or other objects.
```
