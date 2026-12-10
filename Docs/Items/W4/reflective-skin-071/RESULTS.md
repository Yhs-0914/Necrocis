# 071 반사 피부

피격으로 **실제 잃은 체력의 75%**를 그 공격자에게 한 번 돌려준다. 2026-12-05에 확인한 노션 071 원문과 허브·최종전 대체 플레이어의 계수 0.75가 일치한다. 기존 반사 동작을 유지하고 카드에 반사 대상을 명시했다. [노션 도감 071](https://app.notion.com/p/Necrocis-160-41480f66dafa80a28368e3eda16a12ca#3351ca3199d94561a990d207984db27f)

## 장 지역에서 네 번 맞았을 때

일반 난이도 신규 런의 장 지역에서 같은 위치와 같은 B세포 설정(공격력 1, HP 4)으로 두 번 촬영했다. 두 번째 시연은 실제 보상 카드를 눌러 반사 피부를 획득했다. 비교를 위해 다른 몬스터와 지형 피해를 끄고 B세포의 실제 투사체 발사 시점을 맞췄다. 플레이어는 공격하지 않았다. [장착 전후 GIF](../../../../outputs/reflective-skin-071-2026-12-05/reflective-skin.gif) · [프레임별 실측](field.json)

| 피격 횟수 | 플레이어 HP (두 경우) | 미장착 B세포 HP | 장착 B세포 HP | 누적 반사 피해 | 공격자에 남은 소수 피해 |
| ---: | ---: | ---: | ---: | ---: | ---: |
| 0 | 10 | 4 | 4 | 0 | 0 |
| 1 | 9 | 4 | 4 | 0.75 | 0.75 |
| 2 | 8 | 4 | 3 | 1.50 | 0.50 |
| 3 | 7 | 4 | 2 | 2.25 | 0.25 |
| 4 | 6 | 4 | 1 | 3.00 | 0 |

선택·보유 카드 모두 “잃은 체력의 75%를 / 공격자에게 반사” 두 줄이다. 1366×768과 1920×1080에서 기존 붉은 아이콘과 카드 글자·그림자의 테두리 여백을 확인했다. [카드](../../../../outputs/reflective-skin-071-2026-12-05/card.png) · [1366×768 검사](card-1366x768.json) · [1920×1080 검사](card-1920x1080.json)

## 아이템 조합과 획득 순서

- 반사는 방어 효과와 보호막 적용 후 **정산된 HP 손실**을 읽는다. 완전 흡수·무적·HP가 줄지 않은 소수 피격은 반사량 0이다. 자기 HP 비용이나 공격자가 없는 지형 피해는 주변의 다른 적에게 돌아가지 않는다. 공격자가 풀에 반환되어 다른 개체로 재사용된 경우도 확인했다. [반사 전용 검사](reflection.json)
- 반사 피부·외골격·혈소판 막·생체 장막·피의 계약을 120가지 순서로 획득했다. 매번 보호막이 첫 타격을 막았고 이후 외골격이 고정한 피해 1마다 0.75가 반사됐다. 피의 계약의 네 번째 타격도 같았다. [획득 순서 검사](defense-orders.json)
- 분열 재생이 HP 10을 4로 정산한 치명타는 손실 6에서 4.5를 반사했다. HP 1에서 4로 부활한 경우는 손실 0, 반사 0이었다. [부활·초과 피해·재획득 검사](reflection.json)

## 실제 슬롯과 이어하기

반사 피부·혈소판 막·피의 계약의 획득 순서 6가지마다 일반 슬롯을 쓰고 인벤토리를 비운 뒤 파일에서 복원했다. 이어서 별도의 Unity 프로세스에서 메인 메뉴의 이어하기 버튼으로 같은 조건을 확인했다. HP 7/10, 획득 순서, 소진된 보호막, 계약 피격 횟수 3이 복원됐다. [순서별 저장과 복원](slots.json) · [프로세스 재시작 후 이어하기](continue.json)

복원 후 새 공격자가 준 피해 2에 네 번째 계약 피격의 +1이 붙어 플레이어가 HP 3을 잃었고, 반사 피해는 2.25였다. 같은 적의 다음 타격에서 0.75가 더해져 그 적의 총 HP 손실이 3이 됐다. 아이템 제거 뒤 반사 횟수는 늘지 않았다. 이 검사는 새 공격자의 누적을 관찰한다.

**재현** — Unity 6000.3.9f1의 격리 프로젝트에서 공통 도구와 해당 검사 스크립트를 Editor 폴더에 복사해 실행한다. 일반 슬롯은 첫 번째 저장 검사의 보고서에 기록된 별도 경로를 사용한다. [검증 색인](verification.json)

| 확인 항목 | 실행 메서드 | 인자 |
| --- | --- | --- |
| 반사·소수·피격 경계 | `NecrocisEditor.ReflectionDamageChecks.Run` | `-reflectionReport <절대경로>/reflection.json` |
| 방어 조합 120순서 | `NecrocisEditor.ExoskeletonItemChecks.Run` | `-armorReport <절대경로>/defense-orders.json` |
| 여섯 순서 저장·복원 | `NecrocisEditor.ReflectiveSkinSlotChecks.Run` | `-skinSlotsReport <절대경로>/slots.json` |
| 새 프로세스 이어하기 | `NecrocisEditor.ReflectiveSkinSlotChecks.Continue` | `-skinSave <slots.json의 saveRoot> -skinContinueReport <절대경로>/continue.json` |
| 게임 화면 촬영 | `NecrocisEditor.ReflectiveSkinFieldChecks.Run` | 그래픽 에디터에서 `-skinFieldReport <절대경로>/field.json` |
| 선택·보유 카드 | `NecrocisEditor.CardDescriptionChecks.Run` | 각 Game View 해상도에서 `-cardIds reflective_skin -captureCards -cardCopyReport <절대경로>/cards.json` |
