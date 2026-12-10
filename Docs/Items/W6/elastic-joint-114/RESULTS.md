# 114 탄성 관절

2026-12-10 후속 조정으로 최소 걷기 시간 조건을 제거했다. 걷다가 **100° 이상** 방향을 바꾸면 **1초 동안 걷기 이동속도 +2**가 적용된다. 발동 간격은 **2.5초**다. 아래는 최초 구현 기록이다.

2026-12-03 · `elastic_joint` · Unity 6000.3.9f1

**0.5초** 이상 연속으로 걸은 뒤 실제 수평 이동 방향을 **100° 이상** 바꾸면 **0.7초**간 걷기 이동속도가 **+0.55** 오른다. **재발동 대기 2.5초**는 방향 전환 성공부터 센다. 도감의 114번 원화를 사용했고, 발동 순간 발밑에 주황색 파문을 재생한다. 2026-12-03 사용자 요청으로 기존 제외 목록에 있던 114를 일반 보상에 복구했다. [원본 기획과 후속 결정](../../ITEM_REVIEW_2026-11-15.md#114-탄성-관절)

- 물리 이동이 실제로 성립한 일반 걷기 발걸음만 센다. 멈춤, 막힌 걸음, 대시, 강제 이동, 순간이동, 장면 전환은 연속 걷기를 끊는다. 각도는 직전 발걸음과 새 발걸음 사이에서 판정한다.
- 111의 걷기 이속은 114와 합산된다. 112 장판과 113 잔상은 기존 일반 대시 시점을 사용한다.
- 슬롯에는 보유 상태와 남은 이속 증가·재발동 대기를 담는다. 이어하기 후 연속 걷기는 새로 시작한다.

## 검증

- Hub 검사 57개를 통과했다. 0.48초·100°와 0.50초·99.9°에서는 발동하지 않고, 0.50초·100°에서 발동했다. 실제 키 입력으로 90°와 135°를 구분하고, 발동 중 스탯과 물리 이동속도 모두 10.55를 확인했다. 멈춤, 지형에 막힌 이동, 대시는 걷기를 끊었고, 재발동 대기 중에는 타이머가 갱신되지 않았다. [Hub 검사](hub.json)
- 111~114의 획득 순서를 뒤집어도 111·114 합산 이속 13.55, 112 범위 안의 적 이속 7.50, 113의 추가 피해 12가 적용됐다. F8에서 114만 제거했고, 저장한 Normal 슬롯을 복원해 남은 버프와 재발동 대기를 확인했다. 새 Unity 실행의 MainMenu 이어하기 검사도 통과했다. [이어하기 검사](continue.json)
- 실제 장 바이옴에서 걷다가 반대 방향으로 전환해 버프의 발동, 발밑 파문, 만료를 촬영했다. [필드 검사](field.json) · [플레이 GIF](../../../../outputs/elastic-joint-114-2026-12-03/turn.gif)
- 1366×768과 1920×1080에서 보상·보유 카드의 원화와 두 줄 설명을 확인했다. [보상 카드](../../../../outputs/elastic-joint-114-2026-12-03/reward-card-1920x1080.png)
- 같은 걷기 관측을 사용하는 055 회귀 검사 715개, 113 회귀 검사 77개, Hub 기준 검사 27개를 통과했다. 정적 도구의 자체 검사 57개도 통과했고, 카탈로그 92종 기준 코드·씬·프리팹 수치 차이는 0건이었다. [검증 요약](verification.json)

## 재현

격리 Unity 프로젝트의 `Assets/_Project/Editor/W0`에서 Hub 검사 헬퍼와 `ElasticJointChecks`를 실행한다. 각 인수에는 분리된 절대 출력 경로를 준다. [검사 코드](../../../../Tools/ItemBaselineUnity/ElasticJointChecks.cs) · [격리 프로젝트 구성](../../../../Tools/ItemBaselineUnity/README.md)

| 검사 | 실행 메서드 | 인수 |
| --- | --- | --- |
| Hub | `NecrocisEditor.ElasticJointChecks.Run` | `-jointReport` |
| 별도 실행 이어하기 | `NecrocisEditor.ElasticJointChecks.RunContinue` | `-jointPriorReport`에 Hub의 원본 보고서, `-jointContinueReport`에 새 경로 |
| 장 바이옴 | `NecrocisEditor.ElasticJointChecks.RunVisual` | `-jointVisualReport`와 결과 경로, `-soleWidth 1366 -soleHeight 768` |
| 보상·보유 카드 | `NecrocisEditor.CiliatedSoleGameViewChecks.RunCards` | `-cardCopyReport`와 결과 경로, `-cardIds elastic_joint -captureCards`와 각 해상도의 `-soleWidth`·`-soleHeight` |
