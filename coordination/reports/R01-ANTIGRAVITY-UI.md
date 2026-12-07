# 총괄 접수 — antigravity R01 한정 검토

원 작업 전체를 완료한 보고서가 아니라 범위를 줄인 읽기 검토 결과다. 원 응답: C:\STAEM_MAKER\artifacts\ai-team\2026-11-25T11-21-08-656Z-antigravity-e69d8bfd\response.md. 총괄 확인과 제한은 아래에 추가한다.

## R01-ANTIGRAVITY-UI-READONLY 검토 보고

기준 요구사항([33_간접명령과_상태UI_SOURCE-005.txt](file:///C:/STAEM_MAKER/docs/33_간접명령과_상태UI_SOURCE-005.txt#L5)): 일꾼은 직접 조작하지 않고, 화면에 상시 표시된 UI에서 **건물 종류 선택 → 위치 지정**만 하면 일꾼이 자동으로 이동해 건설해야 한다.

### 핵심 격차 (3건)

1. **배치 확정 시 일꾼 자동 배정 부재 (`Selection.Units` 의존)**
   - [PlayerInputController.cs](file:///C:/STAEM_MAKER/game/Assets/Game/Presentation/PlayerInputController.cs#L482-L507)의 `ConfirmPlacement(bool keepPlacing)`는 `Selection.Units`에서 `unit.Def.CanBuild`인 선택 일꾼만 `ids`에 모아 `sim.PlaceBuilding(def.Id, origin, ids)`(L499)에 전달한다.
   - 일꾼을 미리 선택하지 않으면 빈 `ids`가 전달되고 `" — 일꾼을 선택하고 현장을 우클릭해 건설하세요"`(L504) 안내를 출력해, 위치 확정만으로 자동 건설이 시작되지 않는다.

2. **일꾼 직접 조작 전제의 입력·HUD 잔존**
   - [PlayerInputController.cs](file:///C:/STAEM_MAKER/game/Assets/Game/Presentation/PlayerInputController.cs#L266-L322)의 `ClickSelect`/`BoxSelect`, `SelectNextIdle`(L355-L376), `IssueContextCommand`(L405-L452; L413 `"명령할 일꾼을 먼저 선택하세요"`, L432 `sim.AssignBuilders`), `ContextHint`(L128-L144; L141 `"우클릭: 건설 돕기"`)가 일꾼 수동 선택과 우클릭 건설 지시를 전제로 한다.
   - [PrototypeHud.cs](file:///C:/STAEM_MAKER/game/Assets/Game/Presentation/PrototypeHud.cs#L95-L97)의 `idleButton`·`SetIdleCount`(L272-L276) 및 `help` 안내문(L154)도 일꾼 수동 조작 흐름을 노출한다.

3. **자동 배정 결과 피드백 인터페이스 부재**
   - [PrototypeHud.cs](file:///C:/STAEM_MAKER/game/Assets/Game/Presentation/PrototypeHud.cs#L140-L153)의 `buildPanel`과 [PlayerInputController.cs](file:///C:/STAEM_MAKER/game/Assets/Game/Presentation/PlayerInputController.cs#L466-L472)의 `BeginPlacement`, `RefreshPreview`(L113-L125)는 상시 건물 선택 → 위치 미리보기 → 좌클릭 확정 골격을 이미 갖추고 있다.
   - 그러나 `ConfirmPlacement`(L499-L505)는 로컬 `ids.Count`와 `queued` 플래그로만 알림을 생성해, 코어가 자동 배정한 일꾼 수나 가용 일꾼 대기 상태를 HUD에 전달·표시할 수 없다.

### 최소 UI/Core 인터페이스 변경 제안

- **Core (`GameSimulation`)**: 기존 회귀 호환을 위해 `PlaceBuilding(string, Cell, IList<int>)`는 유지하고, 자동 배정 진입점 `PlaceBuildingAuto(string buildingId, Cell origin)`(또는 `bool autoAssignBuilders` 오버로드)을 추가한다. 반환 `CommandResult.Value`에 즉시 자동 배정된 일꾼 수(`0`이면 미배정 건설 대기 등록)를 담는다.
- **Presentation (`PlayerInputController`, `PrototypeHud`)**: `ConfirmPlacement`에서 `Selection.Units` 의존을 제거하고 `PlaceBuildingAuto`를 호출해 `result.Value` 기준으로 `"일꾼 N명 자동 이동"` 또는 `"건설 등록 · 가용 일꾼 자동 이동 대기"`를 안내한다. `PrototypeHud`는 `buildPanel`을 유지하고 정책 확정 후 `help`(L154) 문구와 `idleButton` 노출만 정리한다.

### 미결정 사용자 정책 질문

1. **자동 배정 기준**: 유휴 일꾼 우선 여부, 최단 거리 우선 여부, 전원 작업 중일 때 채집 일꾼 차출 vs 대기 후 투입, 건물당 기본 투입 인원(1명 vs 복수).
2. **수동 일꾼 조작 처리**: 일꾼 선택·우클릭 명령·`유휴 일꾼 (.)` 버튼을 즉시 비활성화할지, 기존 조작 회귀 검증용으로 분리 유지할지.
3. **현장 취소·대기 순서**: 미완공 현장 클릭 후 취소([PlayerInputController.cs](file:///C:/STAEM_MAKER/game/Assets/Game/Presentation/PlayerInputController.cs#L527-L536) `CancelSelected`)를 유지할지, 다수 미완공 현장의 자동 처리 순서(선입선출/거리순).

### 미확인 범위

- 지정된 3개 파일만 읽기 전용으로 검토했으며, `GameSimulation.PlaceBuilding` 내부 구현과 실제 Unity 실행·화면 출력은 확인하지 못했다.


## 총괄 후속 확인

선택 일꾼 없이 배치해 자동 건설한다는 SOURCE-005와 현재 Selection.Units 의존 경로의 차이를 접수한다. 제안 중 CommandResult.Value를 일꾼 수로 사용하는 부분은 채택하지 않는다. 현재 GameSimulation.cs:400은 site.Id를 반환하므로 건물 ID 계약을 보존하고 배정 인원/대기 상태를 별도 조회/필드로 설계해야 한다. 일꾼 직접 조작을 주 UI로 쓰지 않는 방향은 이미 사용자 확정이므로 재질문하지 않는다. 필요 인원/작업 중 차출/대기 우선순위만 후속 구현 때 모아 확인한다. 실제 화면 검증은 아니다.
