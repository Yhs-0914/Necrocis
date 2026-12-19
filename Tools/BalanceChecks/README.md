# BalanceChecks — W0 기준선 검사

실제 프로젝트 C# 파일을 링크해 계산·보상·성장·저장 DTO를 검사한다. Unity 물리, 생명주기, UI, JsonUtility 직렬화 및 실제 씬 로드는 검사하지 않는다. `EngineShim.cs`는 제한된 API 대체이며 게임 로직을 복제하지 않는다.

저장된 자산의 현재값을 읽어 입력 JSON으로 내보내고, 기존 기준값과 다른 항목은 실패로 남긴다. 입력 추출 성공과 자산 기준값 통과는 서로 다르다. `asset_checks.json`이 FAIL인데 C# 계산이 PASS여도 전체 기준선 통과로 해석하지 않는다.

저장소 루트에서 실행:

```sh
uv run --no-project --with PyYAML==6.0.3 --python 3.10 \
  Tools/BalanceChecks/validate_assets.py --output-dir /tmp/necrocis-w0/harness

dotnet build Tools/BalanceChecks/BalanceChecks.csproj --nologo

dotnet run --no-build --project Tools/BalanceChecks/BalanceChecks.csproj -- \
  /tmp/necrocis-w0/harness/validation_inputs.json \
  /tmp/necrocis-w0/harness/math_checks.json
```

`validate_assets.py`는 기준값 차이가 있으면 exit 1을 반환하면서도 유효하게 읽은 실제 입력과 전체 실패 목록을 기록한다. `&&`로 다음 검사를 숨기지 말고 결과를 확인한 뒤 계산 검사를 별도로 실행한다. 잘못된 파일/필드 구조 등 입력 추출 자체의 오류는 정상 입력으로 간주하지 않는다.

출력:

- `validation_inputs.json`: 현재 직렬화 자산과 현재 카탈로그에서 추출한 실제 입력
- `asset_checks.json`, `asset_checks.txt`: 기존 자산 기준값, 실제값·수치 출처, 불일치 및 관찰 기록
- `math_checks.json`: 검사한 assertion 수, 통과·실패 수, 모든 실패 메시지

## 아이템 등록 검사

[expected_item_ids.json](expected_item_ids.json)은 승인된 등록 ID의 기준 목록이다. 090까지의 기존 88종, 091~110에서 통합한 12종, 111~130에서 남긴 14종을 합쳐 114종이다. 검사기는 게임 소스에서 읽은 ID를 이 목록과 비교하고 누락, 미승인 ID, 중복을 각각 기록한다. 추출 순서는 기존 시드 기반 보상 검사를 위해 유지한다.

- 이 숫자에는 기존 저장 복원 전용 5종이 포함된다. F8과 일반 보상 후보는 109종이며 [RemovedItemsChecks](../ItemBaselineUnity/RemovedItemsChecks.cs)에서 따로 검사한다.
- 등록 변경이 승인되면 해당 구간의 목록을 검토하고 [허브 실행 검사](../ItemBaselineUnity/ItemBaselineW0Checks.cs)와 함께 다시 실행한다. 예를 들어 100을 099로 통합한 경우 등록 목록에는 `burst_valve`만 두고, `opening_cartilage`는 저장 변환에서만 처리한다.
- 총수가 같아도 ID가 바뀌면 실패한다. 일반 보상 레벨 조건이나 아이콘 유무는 등록 검사와 별개다.

## W0 복구 내용

- 이동한 Contracts 파일과 출처별 HP 잔여량 구현을 실제 소스에서 링크한다.
- 저장 DTO를 하네스에서 복제하지 않고 `SaveModels.cs`와 관련 계약을 링크한다.
- `ProgressionPolicyBindings.ResolveActiveConfig`를 하네스의 명시된 설정 공급원에 연결한다.
- 제거된 소수 적HP/플레이어 정수HP 선택 API 검사를 현행 공통 정수HP·출처별 잔여 누적 계약으로 교체한다. 출처 독립·영속 출처 매핑 복원·개별 출처 제거·생명주기·preview 중복 적용 방지를 검사한다.
- 피해 NaN/Infinity는 현재 ledger의 명시적 예외 계약을 검사한다. 게임 코드를 바꾸지 않는다.
- 카탈로그 추출 위치를 `PlayerItemManager` 내부가 아닌 실제 `ItemDefinitions`와 계열별 카탈로그로 맞춘다.
- `maxItemSlots` 직렬화 필드가 남았다는 사실만으로 3슬롯 제한이라 판단하지 않는다. 이 사용되지 않는 legacy 필드는 관찰 기록에 두고 실제 인벤토리 제한은 Unity 검증에서 확인한다.

몬스터·성장·드랍·아이템 수치의 기존 기대값은 불일치를 없애려고 바꾸지 않는다. 구조/API 변경으로 검사 내용이 달라졌으므로 과거 assertion 수와 현재 수를 동일한 테스트 집합으로 비교하지 않는다.

`export_values.py`와 `review_balance.py`는 과거 밸런스 보고서 생성 도구이며 위 W0 실행 경로에 포함하지 않는다. 이번 복구에서 해당 보고서나 게임 수치를 갱신하지 않았다.

## 잘못된 입력을 검출하는지 확인

```sh
uv run --no-project --with PyYAML==6.0.3 --python 3.10 \
  Tools/BalanceChecks/test_validate_assets.py
```

Hub와 최종전 fallback의 PlayerItemCombatEffects 블록을 메모리 입력에서 각각 제거해 검사기가 실패를 기록하고 종료 코드 1을 반환하는지 검사한다. 카탈로그에서도 ID 누락, 중복, 통합 전 ID 재등록을 메모리에서 재현한다.
