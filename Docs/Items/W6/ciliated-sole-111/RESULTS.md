# 111 섬모 신발 최초 구현

2026-12-03 사용자가 선택한 현재 수치는 걷기 이동속도 **+3**, 지속시간 **1초**다. 아래 실측과 화면은 최초 수치의 기록이다. [현재 수치와 검증](burst-2026-12-03/RESULTS.md) · [이전 +2·1.6초 실측](buff-2026-12-03/RESULTS.md)

일반 대시가 정상 완료되는 순간부터 **1.2초간 걷기 이동속도 +0.7**을 적용한다. 다음 발동은 첫 발동으로부터 **2초** 뒤 가능하다. 대시 중 속도는 대시 자체의 설정을 사용한다. 버프와 재발동 대기는 게임 시간으로 흐르며, 일반 걷기 속도는 기존 이동속도 보정과 함께 계산한다. [도감 원문](../../ITEM_REVIEW_2026-11-15.md#111-섬모-신발)

인계 브랜치 `kjh4845`의 `9a9b493`을 기준으로, 062의 같은 지형 이동 실측과 069의 별도 Unity 프로세스 이어하기 절차를 적용했다. [원본 인수인계 README](https://github.com/Yhs-0914/Necrocis/blob/kjh4845/README.md) · [062 이동 실측](https://github.com/Yhs-0914/Necrocis/blob/kjh4845/Docs/Items/W4/overclock-nerve-062/RESULTS.md) · [069 이어하기](https://github.com/Yhs-0914/Necrocis/blob/kjh4845/Docs/Items/W4/bio-gamble-069/RESULTS.md)

## 장 바이옴 실측

Normal 새 게임으로 장 바이옴에 진입한 뒤, 같은 평지·출발점·고정 카메라에서 실제 Space와 오른쪽 방향키를 입력했다. 일반 보상 후보 계산으로 나온 세 카드 중 111을 선택했다. 측정 구간에서는 적과 지형 위험 요소를 비활성화했다.

| 조건 | Space 대시 거리 | 대시 직후 1초 걷기 | 75회 걷기 물리 갱신 중 보너스 적용 |
| --- | ---: | ---: | ---: |
| 획득 전 | 3.20m | 10.00m | 0회 |
| 111 보상 선택 후 | 3.20m | 10.70m | 58회 |

버프는 대시 완료 시점부터 계산된다. 걷기 입력이 물리에 반영되기 전에도 시간이 흐른다. 111 보유 시 58회의 강화된 걸음 뒤 일반 속도로 돌아왔고 17회를 더 걸었다. GIF의 경과 시간·거리·걷기 속도는 게임 프레임 값을 사용했다. [프레임별 실측](field.json)

![같은 장 지형에서 111 획득 전후의 대시와 걷기 비교](../../../../outputs/ciliated-sole-111-2026-12-03/walk.gif)

## 적용 경계

- 대시 도중 지형이 이동을 거부하거나 충돌로 전방 이동이 막히면 발동을 건너뛴다. 계속 전진하는 경사면·벽면 미끄러짐은 정상 이동으로 본다.
- 공격 스킬 돌진, 지형 이동, 보스 강제 이동, 위치 재배치에는 일반 대시 완료 이벤트가 발생하지 않는다. 일반 대시를 도중에 끊어도 재발동 대기를 소비하지 않는다.
- 111의 개별 제거는 111이 더한 속도와 두 타이머를 지운다. 저장 슬롯에는 지속 및 재발동 대기 시간을 각각 남은 초로 적는다. 타이머가 없는 호환 저장은 버프 없이 발동 가능한 상태에서 시작한다.

## 정적 검사와 타이머 검사

Unity 6000.3.9f1의 Roslyn으로 계약·게임·Editor 검사 어셈블리를 컴파일했다. 카탈로그 89종을 확인했고 정적 검사에서 코드와 씬·프리팹의 직접 수치 차이는 0건이었다. 기존 정적 검사 도구 회귀 테스트 57건을 통과했다. 타이머 로직은 1.2초 만료, 2초 재발동 경계, 제거, 다른 시간 기준에서의 저장값 적용 및 타이머가 없는 저장에 대해 단독으로 확인했다. [검증 요약](verification.json)

## 단독·조합·저장

MainMenu에서 Normal 새 게임으로 Hub에 진입한 후 111 보상 카드의 선택 버튼을 눌렀다. 같은 위치에서 오른쪽 방향키를 눌러 물리 갱신 10회의 이동 거리를 기준으로 측정했다.

| 조건 | 걷기 속도 |
| --- | ---: |
| 111 획득 전 | 10.00 |
| 111 보유, 정상 대시 완료 직후 | 10.70 |
| 062 과속 신경과 111 동시 보유, 버프 활성 | 12.70 |
| 버프 만료 또는 111만 제거, 062 보유 | 12.00 |

062와의 두 획득 순서에서 2초 이내 재발동 차단과 대기 종료 후 재발동을 확인했다. 두 순서를 각각 Normal 슬롯에 저장하고 제거 후 복원해 이동속도와 남은 타이머 두 개를 확인했다. 보스 강제 이동으로 끊긴 대시, 이동을 거부한 지형, 스킬·지형 이동 잠금에서도 효과가 발동하지 않았다. 111 전용 Unity Play Mode 검사 78건과 기존 아이템 공통 회귀 검사 131건을 통과했다. [실측·조합 검사 결과](checks.json)

별도 Unity 프로세스에서 실제 메인 메뉴의 계속하기 버튼으로 Hub 슬롯을 열었다. 062와 111의 획득 순서, 현재 HP **5**, 최대 HP **8**, 걷기 속도 **12.70**이 복원됐다. 저장 직전 버프·재발동 대기는 각각 1.183초와 1.983초였고, 이어하기에서 플레이가 진행된 뒤 관측값은 0.664초와 1.464초였다. 두 타이머의 차이는 0.8초로 유지됐다. 실제 F8 검색 결과에서 111을 제거하자 062만 남아 속도가 12.00으로 돌아왔다. [저장 실행](slot-write.json) · [새 프로세스 이어하기와 F8 제거](slot-continue.json)

## 보상·보유 카드

그래픽을 켠 Unity Game View에서 1366×768과 1920×1080의 선택·보유 화면을 각각 촬영했다. 두 해상도에서 설명이 두 줄로 표시됐고 실제 글자·그림자 메시가 카드 테두리 안에 들어갔다. 도감 B안 원본은 인계 문서에 해시와 개인 경로가 기록돼 있다. GitHub 브랜치에서 원본 PNG를 확인할 수 없어 런타임 대체 아이콘을 사용했다. [1366×768 검사](cards-1366x768.json) · [1920×1080 검사](cards-1920x1080.json)

![111 보상 카드 확대](../../../../outputs/ciliated-sole-111-2026-12-03/card.png)

[1366×768 보상](../../../../outputs/ciliated-sole-111-2026-12-03/1366x768/selection.png) · [1366×768 보유](../../../../outputs/ciliated-sole-111-2026-12-03/1366x768/inventory.png) · [1920×1080 보상](../../../../outputs/ciliated-sole-111-2026-12-03/1920x1080/selection.png) · [1920×1080 보유](../../../../outputs/ciliated-sole-111-2026-12-03/1920x1080/inventory.png)

## 재현

1. Unity 6000.3.9f1을 사용한다. [Unity 검사 안내](../../../../Tools/ItemBaselineUnity/README.md)에 따라 원본의 `Assets`·`Packages`·`ProjectSettings`를 새 격리 프로젝트로 복사하고 `.w0-isolated-project.json`을 만든다.
2. `HubItemPlayMode.cs`, `HubCombatFixture.cs`, `CiliatedSoleItemChecks.cs`를 격리 복사본의 `Assets/_Project/Editor/W0`에 복사한다.
3. 격리 프로젝트에서 `-batchmode -nographics -projectPath <격리 경로> -executeMethod NecrocisEditor.CiliatedSoleItemChecks.Run -ciliatedSoleReport <결과 JSON 경로> -logFile <로그 경로>`로 실행한다.
4. 새 프로세스 이어하기는 먼저 `NecrocisEditor.CiliatedSoleItemChecks.WriteSlot`에 `-soleWriteReport <저장 결과 JSON>`을 준다. 프로세스가 끝난 뒤 같은 복사본에서 `NecrocisEditor.CiliatedSoleItemChecks.ContinueSlot`을 `-solePriorReport <저장 결과 JSON> -soleContinueReport <복원 결과 JSON>`으로 실행한다. 원본 저장 경로가 들어 있는 격리 실행 직후의 저장 결과 JSON을 사용한다.
5. 그래픽 검사에는 `CardDescriptionChecks.cs`, `CiliatedSoleGameViewChecks.cs`, `CiliatedSoleFieldChecks.cs`를 추가로 복사한다. `-batchmode`와 `-nographics`를 빼고 `NecrocisEditor.CiliatedSoleGameViewChecks.RunCards`를 `-cardIds ciliated_sole -captureCards -soleWidth 1366 -soleHeight 768 -cardCopyReport <결과 JSON>`으로 실행한다. 두 번째 검사는 너비와 높이를 1920, 1080으로 바꾼다. 필드 영상 원본은 `NecrocisEditor.CiliatedSoleFieldChecks.Run`에 `-soleWidth 1366 -soleHeight 768 -soleFieldReport <결과 JSON>`을 주면 저장된다.
