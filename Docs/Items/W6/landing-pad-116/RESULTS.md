# 116 착지 연골

2026-12-04 · `landing_pad` · Unity 6000.3.9f1

절벽 오르내리기 또는 용암 건너기를 정상 완료하면 **2초** 동안 처음 받는 직접 전투 피해가 **20% 감소**한다. **재발동 대기 10초**는 착지 시점부터 센다. 116번 도감 원화를 카드에 넣었고, 착지와 보호 발동 순간에 각각 청백색 파문을 재생한다. [원본 기획](../../ITEM_REVIEW_2026-11-15.md#116-착지-연골)

- 지형 이동 모터가 유효한 이동을 완료해 착지했을 때만 보호가 열린다. 이동 요청이 막히거나 도중에 취소된 경우, 일반 대시, 보스 강제 이동, 단순 위치 이동에는 보호가 열리지 않는다.
- 적의 접촉·투사체·직접 패턴 피해를 받으면 보호를 한 번 사용한다. 무적 판정, 지형 피해, 상태 이상 틱, 방어를 우회하는 피해와 체력 비용은 보호를 소비하지 않는다.
- 외골격을 포함한 기존 피해 배율과 116의 배율을 먼저 적용한다. 보호막은 남은 피해를 흡수하고 반사 피부는 실제 HP 손실을 기준으로 계산한다. 보호막이 줄어든 피해를 전부 흡수해도 116의 보호는 한 번 사용된다.
- 보유 상태, 남은 보호 시간과 재발동 대기를 저장한다. 이어하기에서 남은 시간을 복원한다.

## 검증

- Hub에서 검사 88개를 통과했다. 일반 대시·강제 이동·거부 경로·이동 도중 취소는 보호가 열리지 않았다. 첫 직접 피해 5는 4, 두 번째는 5였다. 무적·지형·지속 피해·우회 피해·체력 비용은 보호를 유지했다. 2초 만료와 10초가 지난 뒤 재발동을 확인했다. [Hub 검사](hub.json)
- 외골격·보호막·반사 피부를 함께 갖고 있을 때 피해 15에 외골격 ×0.75, 116 ×0.8을 적용해 9가 되고, 보호막이 그중 1을 흡수했다. 플레이어 HP는 8 줄었고 적에게 6을 반사했다. 획득 순서를 뒤집어도 같았으며, 보호막이 전량 흡수한 경우에도 116을 한 번 소비했다. [Hub 검사](hub.json)
- 111~115의 정순·역순 조합에서 지형 이동은 116만 발동시켰다. F8에서 116만 빼면 즉시 보호가 사라졌다. Normal 슬롯을 불러와 남은 보호 시간과 재발동 대기, 첫 피해 감소를 확인했다. [Hub 검사](hub.json)
- 새 Unity 실행의 MainMenu에서 이어하기 검사 9개를 통과했다. 측정 시점에 남은 보호는 1.484초, 재발동 대기는 9.484초였다. 이어하기 뒤 첫 피해 5가 4로 줄었고 그 시점에 보호를 소비했다. [이어하기 검사](continue.json)
- 실제 장 바이옴에서 절벽을 오르고 내려가는 경로, 위 바이옴에서 용암을 건너는 경로를 검증했다. 착지 뒤 제어한 직접 피해 5가 세 경로에서 모두 4로 줄었다. [장 바이옴 검사](climb.json) · [오르기 GIF](../../../../outputs/landing-pad-116-2026-12-04/climb.gif) · [위 바이옴 검사](lava.json) · [용암 건너기 GIF](../../../../outputs/landing-pad-116-2026-12-04/lava.gif)
- 1366×768과 1920×1080에서 보상·보유 카드의 원화와 두 줄 설명을 확인했다. 보호막 회귀 검사 1,055개, 115 회귀 검사 73개, Hub 기준 검사 27개와 정적 도구 자체 검사 57개를 통과했다. 카탈로그 94종에서 코드·씬·프리팹 수치 차이는 0건이었다. [보상 카드](../../../../outputs/landing-pad-116-2026-12-04/reward-card-1920x1080.png) · [검증 요약](verification.json)

## 재현

격리 Unity 프로젝트의 `Assets/_Project/Editor/W0`에서 Hub 검사 헬퍼와 `LandingPadChecks`를 실행한다. 각 인수에 별도 절대 경로를 준다. [검사 코드](../../../../Tools/ItemBaselineUnity/LandingPadChecks.cs) · [격리 프로젝트 구성](../../../../Tools/ItemBaselineUnity/README.md)

| 검사 | 실행 메서드 | 인수 |
| --- | --- | --- |
| Hub | `NecrocisEditor.LandingPadChecks.Run` | `-landingReport` |
| 별도 실행 이어하기 | `NecrocisEditor.LandingPadChecks.RunContinue` | `-landingPriorReport`에 Hub 원본 JSON, `-landingContinueReport`에 새 경로 |
| 실제 지형 이동 | `NecrocisEditor.LandingPadChecks.RunVisual` | `-landingVisualReport`와 출력 경로 및 `-soleWidth 1366 -soleHeight 768`. 용암은 `-landingLava`를 추가한다. |
| 보상·보유 카드 | `NecrocisEditor.CiliatedSoleGameViewChecks.RunCards` | `-cardCopyReport`와 경로, `-cardIds landing_pad -captureCards` 및 각 해상도의 `-soleWidth`·`-soleHeight` |
