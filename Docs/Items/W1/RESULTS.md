# W1 결과 — 반복 스탯 8종 구조 정리

2026-11-16(KST). 기준은 [W0 설명 동기화 검증 완료 상태](../W0/description-sync-2026-11-16/RESULTS.md)다.

**반복 스탯 8종의 W1 작업과 검증을 완료했다.** 수치·ID·이름·기존 설명 문자열·적용 순서·저장 schema2·슬롯 무제한을 유지했다. 다른 범주, 새 아이템, W2 교체 계열 구현은 진행하지 않았다.

작업 폴더는 `/Users/kjh/local_dev/Necrocis-item-plan`이다. 기존 작업 폴더 `/Users/kjh/local_dev/Necrocis`의 미커밋 작업은 건드리지 않았다.

## 1. 유지한 8종

| ID | 이름 | 효과 | 중복 처리 |
| --- | --- | --- | --- |
| `dense_muscle` | 응축 근육 | 공격력+1 | 고정값 합산 |
| `hardened_muscle` | 경화 근육 | 공격력+2 | 고정값 합산 |
| `vital_cell` | 생명 세포 | 최대HP+1,획득 시HP1 회복 | 최대HP 합산,획득당 회복1회 |
| `vital_organ` | 생명 장기 | 최대HP+2,획득 시HP2 회복 | 최대HP 합산,획득당 회복1회 |
| `swift_cell` | 신속 세포 | 공격속도+15% | PercentAdd 합산 |
| `elastic_fiber` | 탄성 섬유 | 이동속도+0.5 | 고정값 합산 |
| `elongated_fiber` | 신장 섬유 | 공격 범위+10% | PercentAdd 합산 |
| `active_fiber` | 활성 섬유 | 이동속도+1 | 고정값 합산 |

001~004는 의도한 별도 반복 보상으로 유지했다. 다른 스탯 보정과 합산하는 순서도 기존 CharacterStats 경로를 그대로 사용한다. 보상 Role과 Category를 재분류하지 않았고,현재8종의 보상 활성도 모두 true로 유지했다.

## 2. 구조를 정리한 부분

- [PlayerStatItemCatalog.cs](../../../Assets/_Project/Scripts/Gameplay/Items/PlayerStatItemCatalog.cs): 숫자를 설명 문자열과 별도로 중복 작성하던 구조를 정리했다. 하나의 읽기 전용 정의에서 **설명·typed modifier·획득 회복량**을 만든다. ID 중복,지원하지 않는 타입/모드,잘못된 수치를 검증한다.
- [PlayerStatItemEffects.cs](../../../Assets/_Project/Scripts/Gameplay/Items/Execution/PlayerStatItemEffects.cs):8종의 적용·제거 경로를 한 곳으로 분리했다. 보정의 source는 공유 정의가 아니라 **각 획득 인스턴스**이므로 하나를 제거해도 다른 중복 보유분을 지우지 않는다.
- [PlayerItemManager.cs](../../../Assets/_Project/Scripts/Gameplay/Items/PlayerItemManager.cs):8종은 새 실행 경로만 사용한다. 문자열 Enum.Parse 변환을 제거하고 정의의 typed modifier를 전달한다. 기존 공개 획득·제거·복원 API와 특수 아이템 경로는 유지한다.
- [CampaignRewardRules.cs](../../../Assets/_Project/Scripts/Core/Balance/CampaignRewardRules.cs): 반복 정의의 `EnabledForRewards`를 시작/일반/갱신 후보에서 확인한다. 새 반복 정의의 기본값은 false지만 기존8종은 모두 명시적으로 true다. 새 추첨 가능 여부와 이전 저장 복원 가능 여부를 분리했다.
- 검사 도구는 C#에서 생성되는 설명을 Node에 다시 구현하지 않는다. 정적 보고서는8개 문구를 ‘C# 생성·정적 미관측’으로 표시하고,정확한 문구는 실제 Unity 검사에서 확인한다.

설명 자체를 유리하게 바꾸거나 수치를 조정한 작업은 아니다. [변경 전8종 설명](before-stat-descriptions.json)과 실제 Hub의 설명이 일치한다.

## 3. 오류 구성과 기존 적용 순서

반복 아이템에 별도 `Implementation`까지 연결하면 구 구조에서는 두 경로를 실행할 수 있었다. 현재8종은 별도 구현 연결이 없어 정상 동작 변화는 없었다. 새 구조에서는 충돌을 조용히 무시하지 않고 **획득/교체 전 거부**한다. 스탯 수신자나 필요한 회복 연결이 준비되지 않은 경우도 보유 목록을 먼저 바꾸지 않는다.

HP 아이템은 기존대로 보정 적용 후 기존 `PlayerStats.Heal` 연결로 한 번 회복한다. 복원 중에는 획득 회복을 호출하지 않는다. **Manager 단독 복원은 현재HP 복원을 담당하지 않는다.** 실제 세션 복원은 아이템으로 최대HP를 복원한 뒤 저장된 현재HP를 설정하는 기존 순서를 유지한다. 이 구분을 무시하고 추가 회복이나 순서 변경을 넣지 않았다.

보상 소진 판단은 현재의 `owned` 기준을 유지했다. 후보에 한 번 보였다는 이유로 소진하는 새 이력 규칙은 추가하지 않았다.

## 4. 검증 결과

| 검증 | 결과 |
| --- | --- |
| W1 실제 MainMenu→Hub 실행 검사 | **2,818 assertions 통과,실패0·수집된 Console 오류0** |
| 개별 아이템 검사 | 8종 각각3회 획득·한 개 제거·JSON 반복 복원 |
| 획득 순서 검사 | 28개 쌍,총56가지 순서에서 최종 스탯 일치 |
| 정상 stat→stat 교체 | 응축2개 중 하나를 경화로 교체,다른 source와 개수 보존 |
| 보상 활성 제한 | 시작·일반·갱신3개 경로에서 비활성 정의 제외;기존 보유는 회복 없이 복원 |
| 실제 저장 파일 복원 | 8종×3개=24개 보유를 저장하고 실제 세션 복원2회;저장HP·개수·스탯 유지 |
| 외부 효과 보존 | 외부 가산/곱산 보정,기존 회복 출처의 소수 잔여량 유지 |
| 설명·정의 검사 | 8종의 기존 문구·수치·모드·회복량,읽기 전용 보정,잘못된 정의 거부 |
| 기존 Unity 회귀 | 캠페인433·아이템120·실제Hub27·설명/체력경계332건 통과 |
| C# 계산·성장·보상 | 6,216/6,216 assertions 통과 |
| 자산 기준값 | 206/206 통과 |
| 정적 검사 도구 | 26개 단위시험 통과 |

[전체 검증 요약](verification-summary.json) · [변경 범위·해시 대조](change-integrity.json) · [W1 최종 실행 결과](repeatable-stat-checks-final.json) · [기존 회귀 실행 요약](unity-first/unity-run-summary.json) · [실제 Hub 카탈로그/값](unity-first/hub-runtime.json) · [계산 결과](harness/math_checks.json) · [자산 결과](harness/asset_checks.json) · [정적 검사 결과](static-baseline.md)

assertion 수는 여러 체크를 합한 개수이며,서로 다른2,818개 플레이 시나리오를 뜻하지 않는다. 실제 입력 경로는 MainMenu의 새 게임/Normal 버튼 콜백으로 Hub에 들어가 프레임 진행을 확인했다. headless이므로 화면 배치·아이콘 시인성·다른 범주의 실전 전투 검증은 포함하지 않았다.

## 5. 범위 보존과 남은 사항

이번 W1에서 기존 게임 파일은 카탈로그·매니저·보상 후보 규칙 3개를 수정했고, 반복 스탯 실행기와 meta를 추가했다. W1 직전의 3,158개 파일 해시와 대조해 나머지 3,155개가 동일함을 확인했다. 씬·프리팹·이미지·세이브 스키마·기존 특수 효과는 바꾸지 않았다. W0에서 맞춘 59개 값과 체력 경계도 유지했다. 실제 테스트한 복사본과 현재 게임 코드의 해시도 일치한다.

기존 과열 기관의 미기재 반경 차이(코드4/Hub2.5),다른 범주의 조합/출처 정책은 그대로 남아 있다. 최종 Editor 로그에도 기존 라이선스 갱신용 token 부재 메시지가 남지만,W1 검사에서 수집된 관리형 오류는 없었다. 전체 도구의 REVIEW_REQUIRED와 이번 W1 대상의 PASS를 구분한다.

**W2는 시작하지 않았다.** 다음 단계는 별도 요청 시 관통007/008/009 계열이며,W1의 결과를 모든 아이템 구조·조합이 이미 완성됐다는 뜻으로 확대하지 않는다.
