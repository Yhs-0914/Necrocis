# 112 마찰 점액 최초 구현

2026-12-03 상향 이후 반경은 **3m**, 둔화율은 **25%**다. 아래는 최초 구현의 실측과 화면을 기록한 것이다. [현재 수치와 장판 검증](buff-2026-12-03/RESULTS.md)

일반 대시 시작 위치에 **반경 1m·지속 1.8초**의 점액을 남긴다. 안에 있는 적은 이동속도가 **18% 감소**한다. 새 흔적이 생기면 이전 흔적과 그 둔화를 지운다. [도감의 112번 기획](../../ITEM_REVIEW_2026-11-15.md#112-마찰-점액)

## 발동·둔화·저장

- 112는 일반 대시 시작에 발동한다. 이미 시작한 대시가 도중에 끊기면 그때 생성한 흔적은 남은 시간 동안 유지된다. 스킬·지형 이동으로 일반 대시가 막힌 입력은 흔적을 만들지 않는다. 111은 일반 대시를 정상 완료할 때 발동한다.
- 대상 중심이 수평 반경 1m 밖으로 나가면 112 둔화를 제거한다. 흔적이 사라지기 전에 다시 들어오면 남은 시간 동안 적용한다. 더 강한 둔화와 함께 걸리면 현재 가장 강한 둔화만 속도에 반영된다.
- F8로 112를 제거하거나 플레이어가 사망하거나 씬이 바뀌면 흔적을 정리한다. Normal 슬롯에는 112 보유를 저장한다. 이어하기 시 기존 지형의 흔적은 초기화된다.

Hub에서 실제 Space 입력과 보상 카드 선택을 사용했다. 반경 안의 적은 속도 **10.00 → 8.20**, 밖에 있는 적은 **10.00**으로 측정됐다. 30% 둔화가 우선 적용돼 7.00이 됐다가 그 효과가 끝나자 8.20으로 돌아왔다. 111과의 양방향 획득, 대시 중단, 새 흔적 교체, F8 개별 제거와 Normal 슬롯 복원을 확인했다. [Hub 검사](checks.json)

별도 Unity 실행에서 메인 메뉴의 계속하기로 Normal 슬롯을 열었을 때 111과 112의 보유 상태가 복원됐다. 이어하기 직후에는 흔적이 없었고, 새 대시로 만든 흔적 안의 적은 다시 8.20으로 움직였다. 111 전용 회귀 검사 81건과 기존 아이템 공통 검사 131건도 통과했다. [별도 프로세스 이어하기](continue.json) · [111 회귀 검사](111-regression.json)

인수인계 README의 공통 검사도 112가 포함된 작업본에서 실행했다. 정적 검사 57건을 통과했고 카탈로그 90종을 확인했다. Unity 6000.3.9f1의 캠페인, 기존 아이템, Hub·최종전 대체 프리팹, 설명, 반복 스탯 검사 모두 종료 코드 0을 반환했다. 코드 기본값과 Hub·최종전 대체 프리팹의 수치 차이는 0건이다. Unity 시작 로그에는 라이선스 토큰 갱신 오류가 별도로 기록됐다. [인수인계 공통 검사 결과](handoff-baseline.json)

## 장 바이옴 화면과 카드

일반 난이도로 장 바이옴에 진입해 같은 지형에서 대시 직후 흔적과 만료 화면을 촬영했다. 반경 안에 둔 검사 대상의 이동속도는 8.20이었다. [필드 검사](field.json)

![장 바이옴에서 대시 출발점에 남는 마찰 점액](../../../../outputs/friction-mucus-112-2026-12-03/trace.gif)

카드 아이콘은 사용자가 첨부한 이동·대시 도감의 위쪽 두 번째 칸에서 추출했다. 1366×768과 1920×1080의 보상·보유 카드에서 두 줄 설명과 카드 경계를 확인했다. [Unity 스프라이트](../../../../Assets/Resources/ItemIcons/friction_mucus.png) · [보상 카드 확대](../../../../outputs/friction-mucus-112-2026-12-03/card.png)

[1366×768 보상](../../../../outputs/friction-mucus-112-2026-12-03/1366x768/selection.png) · [1366×768 보유](../../../../outputs/friction-mucus-112-2026-12-03/1366x768/inventory.png) · [1920×1080 보상](../../../../outputs/friction-mucus-112-2026-12-03/1920x1080/selection.png) · [1920×1080 보유](../../../../outputs/friction-mucus-112-2026-12-03/1920x1080/inventory.png) · [검증 요약](verification.json)

## 재현

Unity 6000.3.9f1의 표식 있는 격리 복사본을 준비하고 `HubItemPlayMode.cs`, `HubCombatFixture.cs`, `FrictionMucusChecks.cs`, `CiliatedSoleGameViewChecks.cs`, `CardDescriptionChecks.cs`를 복사본의 `Assets/_Project/Editor/W0`에 둔다. [기존 격리 검사 안내](../../../../Tools/ItemBaselineUnity/README.md)

- 동작 검사는 `-batchmode -nographics -executeMethod NecrocisEditor.FrictionMucusChecks.Run -frictionReport <Hub 결과 JSON>`으로 실행한다.
- 종료 후 같은 복사본에서 `-batchmode -nographics -executeMethod NecrocisEditor.FrictionMucusChecks.RunContinue -frictionPriorReport <격리 저장 경로를 포함한 Hub 결과 JSON> -frictionContinueReport <복원 결과 JSON>`을 실행한다.
- 그래픽 실행은 `-executeMethod NecrocisEditor.FrictionMucusChecks.RunVisual -soleWidth 1366 -soleHeight 768 -frictionVisualReport <필드 결과 JSON>`으로 한다. 카드 검사는 `-executeMethod NecrocisEditor.CiliatedSoleGameViewChecks.RunCards -cardIds friction_mucus -captureCards -soleWidth 1366 -soleHeight 768 -cardCopyReport <카드 결과 JSON>`으로 실행하고 두 번째 실행에 1920, 1080을 지정한다.
