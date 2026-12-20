# W0 Unity 기준선 검사

산성016~018과 공통 보상 한 계열 한 칸 규칙은 [산성 결과](../../Docs/Items/W3/acid-016-018/RESULTS.md)를 따른다. 현재 세 단계가 모두 보상 활성 상태이므로 재검사에는 `--published`를 사용한다.

```sh
node Docs/Items/W3/acid-016-018/run-validation.mjs rerun-new-folder --published
```

`AcidItemChecks`는 실제 Menu→Hub의 단계·조합·Q/E/R 경로·소수 피해·수명·복원과 보상 규칙을 검사한다. 직접 Editor 실행 시 `-acidReport ABSOLUTE_JSON -acidPublished`를 지정한다. 그래픽 확인은 `-nographics`를 제외하고 `-acidVisualDir ABSOLUTE_FOLDER`를 추가한다. 입력·판정 확인은 게임의 LateUpdate에서 진행하며, 보고서의 제어된 검사 조건과 자연 플레이 평가를 구별한다.

유지형 광선010~012 후속 검사는 [확정 계약](../../Docs/Items/W3/sustained-beam-2026-11-17/approved-contract.json)과 [결과](../../Docs/Items/W3/sustained-beam-2026-11-17/RESULTS.md)를 따른다. `SustainedBeamChecks`는 실제 MainMenu→Hub에서 가상 W 입력·시간·조합·수명·복원을 확인하며, 그래픽을 켜면 같은 검사에서 실제 광선 화면도 캡처한다. 검사 전용 InputSettings 복사본과 저장 경로를 사용한다.

해당 작업의 표식 있는 복사본이 준비된 경우 아래 명령으로 재실행한다. 결과 폴더 이름은 새 이름을 사용한다. 마지막 인수를 생략하면 기존 관통·광선·분열·저장 회귀까지 수행한다.

```sh
node Docs/Items/W3/sustained-beam-2026-11-17/run-validation.mjs rerun-new-folder sustained
```

그래픽 실행은 같은 격리 Editor에서 `-executeMethod NecrocisEditor.SustainedBeamChecks.Run -sustainedReport ABSOLUTE_REPORT_JSON -sustainedVisualDir ABSOLUTE_CAPTURE_FOLDER`를 사용하고 `-nographics`를 제외한다. 실제 렌더 확인과 자연 전투/밸런스 평가는 구별한다. 이전 즉발 광선 기대값은 해당 결과 폴더의 `before-tools/`에 이력으로 보관한다.

설치된 Unity Editor로 **새 복사본**을 만들어 기존 캠페인/아이템 검사와 MainMenu→Hub 프로브를 실행한다. 게임 수치·씬·프리팹은 수정하지 않는다. 이 폴더의 C# 파일은 실행 도구가 검사 복사본의 Editor 폴더에만 넣는다.

```sh
node Tools/ItemBaselineUnity/run.mjs \
  --editor /Applications/Unity/Hub/Editor/6000.3.9f1/Unity.app/Contents/MacOS/Unity
```

- 기본 원본: 이 도구가 속한 저장소. `--source PATH`로 지정 가능.
- 기본 복사본: `tmp/w0-unity-TIMESTAMP`. `--work-dir PATH`는 새/빈 폴더만 허용.
- 기본 결과: `output/item-baseline-w0/TIMESTAMP`. `--output PATH`도 새/빈 폴더만 허용.
- 한 Editor 실행의 기본 제한: 600초. `--timeout-seconds`로 지정.
- `ProjectVersion.txt`와 같은 Editor 실행 파일을 지정한다. 설치·업그레이드·라이선스 변경은 하지 않는다.

원본의 Assets/Packages/ProjectSettings만 복사한다. Library와 사용자 저장은 복사하지 않으며, 실제 메뉴 검사 전 company/product와 저장 root를 검사 전용으로 분리한다. `.w0-isolated-project.json`의 원본/복사본 경로가 맞는 batch 프로젝트에서만 C# 진입점이 동작한다. 원본 게임의 Editor 폴더에 이 파일을 설치하지 않는다.

세 검사:

1. `CampaignBalanceChecks.Run`: 기존 Edit Mode 캠페인 검사.
2. `ItemBalanceReviewChecks.Run`: 기존 빈 Play Mode 씬의 아이템 회귀 검사. 시작 인덱스 콜백과 겹치지 않게 Edit Mode에서 2초 후 시작한다. 기존 검사 기대값은 바꾸지 않는다.
3. `ItemBaselineW0Checks.Run`: 실제 MainMenu 씬의 New Game/Normal 버튼 콜백→Hub 전환, 30프레임 이상 진행, 단일 플레이어·114종 카탈로그, 숫자 필드 및 설명 기록, 반복 스탯 개별 제거·JSON 복원·격리된 실제 세션 저장 검사.

별도 [CardDescriptionChecks](CardDescriptionChecks.cs)는 보상 카드와 인벤토리 카드가 카탈로그의 아이콘을 표시하는지 확인한다. 아이콘이 없어서 ‘이미지 없음’을 표시한 ID는 보고서의 `rewardCardsWithoutIcon`, `inventoryCardsWithoutIcon`에 각각 기록한다. 두 목록 중 하나라도 비어 있지 않으면 검사에 실패한다. 등록된 아이콘은 카드에서도 같은 스프라이트를 원본 비율로 표시해야 한다.

프로브는 실제 Unity 오브젝트에서 코드 기본/Hub runtime/fallback prefab 값을 읽는다. 차이를 없애려고 수치를 고치지 않는다. `hub-runtime.json`의 필드 값은 런타임 설정을 확인한 것이며, 모든 전투 효과의 피해량·UI 시각을 플레이로 검증했다는 뜻이 아니다. headless이므로 화면 배치·실제 렌더링은 미검증이다.

`unity-run-summary.json`에 명령·exit·로그·compiler error·managed exception·엔진 Error줄을 구분한다. 검사 assertion 통과와 에디터 전체 무오류를 혼동하지 않는다. Unity가 import 중 lock파일을 바꾸면 원본/해결된 패키지 해시도 기록한다.

- Hub 프로브 exit0: 검사 성공, 숫자 차이 없음.
- Hub 프로브 exit2: 실행 검사 성공, 코드와 씬/프리팹 값 차이 유지.
- Hub 프로브 exit1: 검사 실패 또는 수집한 Console Error/Exception/Assert 존재.
- Node 실행 도구 exit1/`REVIEW_REQUIRED`: 차이·실패·timeout·engine error 등이 하나라도 있거나 필요한 결과가 없음. 이것을 Unity C# 컴파일 오류로 단정하지 않는다.

초기 조사에서는 즉시 Play Mode 전환 중 UnityEditor.Search 인덱스 예외가 발생했다. 2초 준비 후 실제 Hub 실행에서는 재발하지 않았지만, 과거 로그를 삭제하거나 에러를 필터링해 통과시키지 않는다. 저장 경로도 추정하지 않고 실제 `SaveFileStore.GetPath`로 확인한다.

## 설명 기준 동기화 검증

현재 검사는 [090까지의 승인 기준](../../Docs/Items/W4/description-map-090.json)으로 84개 수치와 연결된 설명을 대조한다. 이 목록은 승인된 필드만 다루며 114개 등록 ID 검사는 [별도 기준](../BalanceChecks/expected_item_ids.json)을 사용한다. 과거 단계의 설명표는 당시 결과 재현용으로 유지한다.

```sh
node Tools/ItemBaselineUnity/run.mjs \
  --editor /Applications/Unity/Hub/Editor/6000.3.9f1/Unity.app/Contents/MacOS/Unity \
  --description-map Docs/Items/W4/description-map-090.json
```

`DescriptionValueChecks`는 승인 필드의 Hub/fallback 실제 로드값, 원래 인게임 설명 보존, 메모리에서 실행한 설명 정규화, 대표 수치 getter를 확인한다. 미승인 값은 별도 보존 목록으로 검사한다. 처형의 10% 미만과 심장 저격의 60% 이상 경계는 최대HP100·1600·1,000,000에서 경계 전/정확한 경계/경계 후를 구분하며, null·최대HP0·NaN 비교도 확인한다. 조회 과정에서 씬·프리팹 파일을 저장하지 않았는지 해시로 검사한다.

출력은 `description-checks.json`이다. 승인 값 검사가 PASS여도 미승인 숫자 차이 또는 낮은 수준의 엔진 Error로그가 있으면 전체 실행 요약은 REVIEW_REQUIRED를 유지한다. 설명을 고쳐 실패를 숨기거나 코드 기본값을 자동 승인하지 않는다.

## W1 반복 스탯 8종 검사

```sh
node Tools/ItemBaselineUnity/run.mjs \
  --editor /Applications/Unity/Hub/Editor/6000.3.9f1/Unity.app/Contents/MacOS/Unity \
  --description-map Docs/Items/W4/description-map-090.json \
  --repeatable-stats
```

`--repeatable-stats`는 `RepeatableStatItemChecks`를 격리 Editor 폴더에 넣어 실제 MainMenu→Hub에서 추가 실행한다. 결과는 `repeatable-stat-checks.json`이다. 카탈로그에서 기대값을 다시 계산하는 방식이 아니라, 승인된 8종의 기존 수치·설명 문자열을 독립된 기대값으로 대조한다.

검사 범위는8종 각각의3회 누적·개별 제거·JSON 반복 복원,28쌍의56가지 획득 순서,외부 보정 및 회복 출처 보존,24개 보유의 실제 저장파일 복원2회,정상 stat→stat 교체1건이다. 비활성 정의의 새 후보 제외와 기존 저장 복원 허용,수신자/회복 연결 누락·별도 Implementation 충돌의 사전 거부도 검사한다. 비활성 정의/잘못된 연결은 검사 중 메모리에만 잠시 주입하고 finally에서 되돌린다.

이 검사는 다른 범주의 전투 기능이나 화면 배치를 검증하지 않는다. 기존 과열 반경 차이 또는 엔진 라이선스 갱신 로그 때문에 전체 실행 요약이 REVIEW_REQUIRED여도 W1 개별 결과는 구분해서 읽는다.

## 체력 단위와 반사 피부 검사

`HealthHeartUnitChecks.cs`와 `ReflectionDamageChecks.cs`는 위 실행 도구로 만든 **표식이 있는 격리 프로젝트**의 `Assets/_Project/Editor/W0`에 복사해 실행한다. 기존 격리 복사본을 재사용할 때에는 원본 게임 Assets와 해시가 일치하는지 먼저 확인한다. 게임 원본의 Editor 폴더에 넣지 않는다. 각각 독립된 company/product와 저장 경로를 생성한다.

```sh
/Applications/Unity/Hub/Editor/6000.3.9f1/Unity.app/Contents/MacOS/Unity \
  -batchmode -nographics -projectPath /path/to/marked-isolated-project \
  -executeMethod NecrocisEditor.ReflectionDamageChecks.Run \
  -reflectionReport /path/to/new-results/reflection-runtime.json \
  -logFile /path/to/new-results/unity-reflection.log
```

체력 UI 검사는 진입점을 `NecrocisEditor.HealthHeartUnitChecks.Run`, 결과 인수를 `-healthReport`로 바꾼다. 이전 실행 결과를 덮어쓰지 않도록 새 결과 폴더를 사용한다.

반사 검사는 실제 피해 처리기를 호출하고, 적의 차단하지 않는 damage gate에서 전달량을 관찰한 뒤 실제 HP·소수 잔여량도 대조한다. 소수 피해 누적, 외골격, 보호막 전체/부분 흡수, 세 아이템의 획득 순서 6가지, 콜백 중 회복·공격자 재사용·아이템 변경, 부활과 치명 피해를 검사한다. 보호막은 정상 저장 상태를 복원해 준비하며 20초 대기시간 자체는 검사하지 않는다. 치명 피해 검사는 실제 계산·아이템 연결을 유지하고 사망 화면 연결만 잠시 분리한다.

체력 검사 도구의 반사 기대값도 사용자 결정에 따라 ‘실제 HP 손실 0이면 반사 0’으로 갱신했다. 수정 전 결과는 [체력 단위 감사](../../Docs/Items/W1/health-units-2026-11-16/RESULTS.md), 수정 전 실패와 수정 후 통과는 [반사 수정 기록](../../Docs/Items/W1/reflection-fix-2026-11-16/RESULTS.md)에 보존한다.

## W2 관통 계열 검사

같은 격리 프로젝트 방식으로 아래 두 소스를 Editor/W0에 복사해 실행한다. 원본 게임 Assets·새 아이콘·meta와 격리 복사본의 해시가 일치해야 한다.

| 소스 / 진입점 | 결과 인수 | 범위 |
| --- | --- | --- |
| `PiercingTierChecks.cs` / `NecrocisEditor.PiercingTierChecks.Run` | `-piercingReport /path/to/new-results/tiers.json` | 단계 교체·후보·기존 저장·혼합 저장·실제 파일 복원·카드 연결 |
| `PiercingCombatChecks.cs` / `NecrocisEditor.PiercingCombatChecks.Run` | `-piercingCombatReport /path/to/new-results/combat.json` | 실제 탄환·광선·유도·벽 반사·왕복·발사 후 교체/제거·풀 재사용 |

상위 획득은 기존 하위 한 개를 교체하고 같은 단계·하위는 거부한다. `tiers.json`의 `enabledRewardIds`에서 최종 세 단계 활성 상태를 별도로 확인한다. 007·009의 아이콘은 Resource 경로·import 크기와 실제 카드 생성 경로로 확인하며 화면 육안 승인으로 확대하지 않는다.

전투 검사는 제어한 위치·시간으로 실제 게임 처리기를 호출하고, 적의 피해 요청량과 **실제 정수 HP·소수 잔여량**을 함께 검사한다. 009의 100→90→81이 80HP + 0.99999 잔여량으로 처리되면 실패한다. 비행 중 관통 단계 변경은 기존 탄에 소급되지 않아야 하며 다른 아이템의 조회까지 동결했다고 가정하지 않는다.

W2 시점의 회귀 카탈로그는 70종(기존 68 + 신규 007·009)이었다. 이전 실행 결과를 새 카탈로그 결과로 덮어쓰지 않는다. [W2 결과](../../Docs/Items/W2/RESULTS.md)에 당시 명령·실패·수정 후 검증이 있다.

## W3 광선 010~012 검사

광선 묶음 시점의 회귀 기대값은 **72종**(W2 70 + 010·012)이었다. 같은 격리 Editor/W0 방식으로 `BeamTierChecks.cs`와 `BeamCombatChecks.cs`를 복사한다. 이후 카탈로그 추가는 아래 최신 묶음의 기대값을 따른다.

- `NecrocisEditor.BeamTierChecks.Run -beamTierReport /path/to/new-results/beam-tiers.json`: 두 계열 독립 교체·보상·혼합 저장·실제 파일 복원·카드 연결. 최종 `enabledBeamIds`가 세 단계인지 확인한다.
- `NecrocisEditor.BeamCombatChecks.Run -beamCombatReport /path/to/new-results/beam-combat.json`: 실제 RangedAttack·최근접 직접 대상 제한·가산 보너스·호환·실제 코루틴 예약 검사.

비동기 전투 검사는 기존 `GameplayFocusOwner.TestFocusOverride`를 한정 적용하고 이전 값을 복원한다. 실제 필수 시작 보상 UI의 선택 콜백을 완료해 pause lease를 해제한다. `Time.timeScale`을 강제로 쓰지 않으며 시간 진행이 없으면 진단과 함께 실패한다.

실제 0.5초 예약을 0.25/0.7/1.2초 관측점에서 검사한다. 예약 기본 피해·직접 대상 제한은 유지하고 발수·후방·유도는 현재 보유를 사용한다. 아이템 제거와 세션 복원/활성 씬/공격 비활성 경계는 구분한다. 검사 위치·피해·발동 확률을 제어하므로 자연 플레이나 화면 육안 검수와 구별한다. [광선 결과](../../Docs/Items/W3/beam-010-012/RESULTS.md)에 실제 실행 명령과 수정 전 실패를 보관한다.

## W3 분열 013~015 검사

현재 카탈로그 기대값은 **74종**(이전72 + 013·015)이다. 같은 격리 복사본의 Editor/W0에 다음 도구를 복사한다.

- `NecrocisEditor.SplitTierChecks.Run -splitTierReport /path/to/new-results/split-tiers.json`: 세 계열 독립 교체·보상·혼합 저장 216가지·실제 파일 복원·카드 연결. 최종 `enabledSplitIds`가 세 단계인지 확인한다.
- `NecrocisEditor.SplitCombatChecks.Run -splitCombatReport /path/to/new-results/split-combat.json`: 실제 풀의 추가 탄, 관통/왕복/광선 조합, 피해 기준, 재분열·적중 효과 차단, 공허 보존, 재진입·재발사·예약·풀 포화.
- `NecrocisEditor.SplitPoolCapacityChecks.Run -splitPoolReport /path/to/new-results/split-pool.json`: 격리 Edit Mode에서 실제 Hub 풀의 원탄4+추가8 용량 검사. 초기 API가 없는 코드에서도 같은 fixture가 부족 용량을 보여 준다. 실제 분열 생성은 위 전투 검사에서 별도로 확인한다.

분열 단계의 과거 설명 검증은 `Docs/Items/W3/split-013-015/description-map.json`을 사용했다. 원본 W0의59개 숫자는 그대로이며 014의 승인된 문구만 갱신한 사본이다. 원본을 덮어쓰지 않는다.

예약 관측 fixture는 생성 직후 부모 표적 재접촉으로 탄이 사라지는 것을 막으려고 표적 콜라이더를 잠시 제어한다. 게임에는 이 제외 정책을 추가하지 않았다. 풀 검사는 원자적 쌍 예약이 아니라 필요한 비활성 용량과 포화 시 대여 확장을 확인한다. [분열 결과](../../Docs/Items/W3/split-013-015/RESULTS.md)에 원본 부족 용량 실패와 최종 검증을 보관했다.

## 기본 Q 몬스터별 적중 검사

`HubItemPlayMode`, `HubCombatFixture`, `MeleeRosterChecks`를 격리된 테스트 복사본의 Editor 폴더에 함께 둔다. 아래 두 명령은 각각 새 게임에서 시작한다. `UNITY`는 프로젝트에 맞는 Unity 실행 파일, `PROJECT`는 격리 표식이 있는 테스트 프로젝트, `RESULTS`는 새 결과 폴더의 절대 경로다.

```sh
mkdir -p "$RESULTS/world" "$RESULTS/final"
"$UNITY" -batchmode -projectPath "$PROJECT" -executeMethod NecrocisEditor.MeleeRosterChecks.Run \
  -meleeRosterReport "$RESULTS/world/result.json" -meleeCapture -logFile "$RESULTS/world/editor.log"
"$UNITY" -batchmode -projectPath "$PROJECT" -executeMethod NecrocisEditor.MeleeRosterChecks.RunFinal \
  -meleeRosterReport "$RESULTS/final/result.json" -meleeCapture -logFile "$RESULTS/final/editor.log"
```

`Run`은 4개 지역의 스폰 규칙과 몬스터 정의 목록을 대조하고 분열 개체·소환체·지역 보스 단계를 검사한다. `RunFinal`은 최종전 소환수, 기둥, 약화 보스, 본체와 반사·분리 상태를 검사한다. `-meleeCapture`를 빼면 이미지 저장을 건너뛴다.

각 표적의 첫 공격은 아이템 없이 공격력 1로 Q 입력을 재생한다. `before`와 `after`는 이때의 HP다. 이후 체력을 복원하며 실제 근접공격 함수를 방향별로 호출한다. `losses`는 +X부터 Y축 기준 45도씩 회전한 8회 결과이고 `missLoss`는 사거리 밖 손실이다. 정상 표적의 기대값은 각각 1과 0이다. 보스의 반사·분리 중에는 적중 이벤트 1회, HP 손실 0을 별도로 확인한다.
