# R02 자동 건설 통합 보고 — Claude 총괄

2026-11-25 [Claude] / 총괄 이관 후 첫 통합 (TASKBOARD "총괄 이관 — 2026-11-25 21:05 KST")

## 1. 발송과 회수

| 단계 | 담당 | 결과 | 원 응답 |
|---|---|---|---|
| 읽기 검토 | Claude CLI | 회수. 확정 결함 0, 보완 4(상태 조회 계약, 접근 불가 자리 영구 대기, 구 저장 미배정 현장, 엘프 수동 배정) | artifacts/ai-team/2026-11-25T11-48-17-187Z-claude-f3c4b977 |
| 읽기 검토 | Antigravity CLI | 1차는 셸 도구 자동 거절로 빈 응답. 파일 지정·셸 금지 지시(tasks/R02-ANTIGRAVITY-CONSTRUCTION-READONLY.md)로 재발송해 회수 | artifacts/ai-team/2026-11-25T11-49-02-494Z-antigravity-93ee2259 |
| 구현 패치 | Antigravity CLI | 회수. Presentation 5개 파일 30 hunk | artifacts/ai-team/2026-11-25T11-56-45-614Z-antigravity-d87e9814 |
| 구현 패치 | Claude CLI | 회수. Core 2개 + ControlTests 5개 | artifacts/ai-team/2026-11-25T12-00-10-704Z-claude-d9f12b8d |

사용자 터미널의 `implement all` 실행 두 번(PID 36376, 13168)은 결과 파일 없이 종료돼 `cli-team-*` 잠금만 남았다. 소유 PID가 없음을 확인한 뒤 그 잠금만 지우고 개별 재발송했다.

## 2. 패치 대조와 통합

- 두 패치 모두 hunk 줄 수가 틀려 그대로는 `git apply`가 거부했다. 내용은 바꾸지 않고 hunk 머리의 줄 수만 다시 계산해 적용했다(충돌 0).
- **Antigravity 패치:** `Cell == Cell` 컴파일 오류 1건을 `Equals`로 고쳤다. 현장 상태 판별(`ConstructionStateView.Inspect`)과 배치 미리보기의 일꾼 검사(`HasAvailableBuilder`)는 Core 규칙을 Presentation에 복제하고 있었다. 이를 Core 조회(`SiteStatus`, `ValidateAutoPlacement`)로 바꿔 연결하고 복제 코드를 제거했다.
- **Claude 패치:** 그대로 수용했다. 다만 접근 불가 검사 1개는 아래 총괄 결정에 맞춰 시나리오를 바꿨다.

## 3. 총괄 프로토타입 결정 (사용자 위임 범위)

1. **접근 불가 자리 거부:** 건설 일꾼이 닿을 수 없는 자리는 비용 차감 전에 `Unreachable`로 거부한다. 기준은 다음 둘 중 하나와 같은 연결 영역이면 닿을 수 있다고 본다: 건설 가능 유닛(상태 무관), 또는 건설 일꾼을 생산하는 완공 건물의 둘레. 미리보기도 같은 조회(`ValidateAutoPlacement`)를 쓰므로 녹색으로 보이면 클릭이 실패하지 않는다. 배치 후 경로를 잃은 현장은 다른 대기 현장을 막지 않고 건너뛴다.
2. **자체 건설 종족(엘프·소모형)의 수동 배정 차단:** 이런 현장에 수동으로 일꾼을 붙이면 `AssignBuilders`가 새 오류 `CommandError.SelfConstruction`(열거형 끝에 추가)으로 거부한다. 일꾼 공정과 마법 공정이 겹쳐 쌓이는 것을 막는다.
3. **구 저장 이관:** 세계 복원 시, 일꾼이 아무도 없고 자동 표시도 없는 미완공 현장(이전 UI가 남긴 것)은 자동 대기열에 넣는다. 일꾼이 붙은 수동 현장과 자체 건설 종족은 건드리지 않는다. 저장 스키마는 바꾸지 않았다.
4. **소모형 종족의 취소:** 기존 규칙대로 비용은 환불하고, 소모된 일꾼은 돌려주지 않는다.
5. **범위 방어:** 지도 밖 극단 좌표는 일꾼 검색이나 둘레 계산 전에 범위 오류로 거부한다(GPT 독립 검증이 재현한 정지 경로). `CrewCanReach`에도 범위 방어를 넣었다.

## 4. 최종 변경 파일

- Core: `GameSimulation.cs`(`ValidateAutoPlacement`, `CrewCanReach`, `SiteStatus`, `AdoptUnstaffedSites`, `AssignBuilders` 방어, `DispatchCrews` 종족 방어), `SimEntities.cs`(`ConstructionStatus`), `SimEvents.cs`(`SelfConstruction`), `WorldSnapshot.cs`(복원 후 이관 호출 1곳)
- Presentation: `SpriteFactory.cs`, `PrototypeMapView.cs`, `PrototypeHud.cs`, `PlayerInputController.cs`, `PrototypeBootstrap.cs`(Antigravity 패치 + 위 연결), `GameText.cs`(오류 문구 1줄)
- 검사: `tests/Core/ControlTests.cs`(자동 건설 검사 1 → 9), 신규 `game/Assets/Game/Tests/EditMode/AutoConstructionTests.cs`(실제 데이터 3개)
- 도구: `tools/ai-team.mjs`(고아 잠금 자동 회수, Antigravity 읽기 지시에서 셸 제외), `tests/Tools/ai-team.test.mjs`(+2)
- 문서: docs/37·19·ASSET_LICENSES(AI-TEXT-007) 끝에 추가, TASKBOARD, 이 보고서

## 5. 실행 결과

모두 최종 코드(범위 방어 포함)로 이 세션에서 실제 실행했다.

| 검사 | 결과 | 증거 |
|---|---|---|
| Core (`tools/test-core.ps1`) | 95/95: 배치 10, 시뮬레이션 17, 월드 16, 조작 24, 외교 22, 궁정 6 | artifacts/r02-integration/core-20261125-211914.log |
| 브리지 도구 (`node --test tests/Tools/ai-team.test.mjs`) | 22/22 | 이 세션 실행 출력 |
| Unity Compile | 통과 | artifacts/unity/20261125-211931-ada5e266-Compile |
| Unity EditMode | 24/24 (신규 AutoConstructionTests 3개 포함, skip 0) | artifacts/unity/20261125-211943-10a458c4-EditMode/results.xml |
| Unity PlayMode | 4/4 | artifacts/unity/20261125-211954-ae770d97-PlayMode/results.xml |
| Windows Build | 통과, builds/windows/build-receipt.json 21:20 KST | artifacts/unity/20261125-212011-0bd9e1f9-Build |
| 빌드 플레이어 12초 구동 (1280×720 창) | 12초 생존, 정상 종료 0, 오류 줄 0. 경고는 기존 UI Toolkit ICU 텍스트 데이터 1건 | artifacts/r02-integration/player-smoke-20261125-212032 |

통합 도중 중간 실행도 있었다: Antigravity 패치만 반영한 Compile 실패(Cell 비교) → 수정 후 통과, PlayMode 4/4. 범위 방어를 넣기 전 전체 실행도 Compile·EditMode 24/24·PlayMode 4/4·Build 모두 통과했다(20261125-2117xx~2118xx).

## 6. 미검증과 남은 일

- 사람의 실제 조작은 하지 않았다: 건물 선택 → 위치 클릭 → 대기·이동·착공 표시, 망치·먼지·정령 효과의 가독성, 작은 창과 고배율 화면.
- 프레임 비용 측정은 하지 않았다.
- 일꾼 사망·전투 등으로 현장이 영구히 고립될 때의 안내는 지금 "인력 대기"로만 보인다. 별도의 "접근 불가" 표시는 하지 않았다.
- 종족 ID `zerg`/"저그"는 기존 상용 게임의 진영 이름과 같다(Claude 읽기 검토 지적). 출시 전 고유한 이름으로 바꿀 것을 권한다. 이것은 사용자 결정 사항이다.
