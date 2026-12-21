# R08 통합 보고 — PC 화면 설정·104×104 이웃 나라 대륙·서기 연도·SCV 채집/운반 모션·문명식 건물/기술 도감·시점 전환 고도화

- **작업 ID**: `R08-CIV-UX-NEIGHBORS-20261221`
- **담당**: `[Antigravity]` (총괄디렉터 위임)
- **관련 결정**: [D-023](../../docs/06_결정기록_DEC-000.md)
- **기준 에디터**: Unity `6000.6.10f1` (URP `17.6.0`)

---

## 1. 사용자 직접 플레이 피드백 6개 항목 및 구현 내역

1. **PC 화면 조절 및 해상도·창 모드 설정창 (`DisplaySettingsModal.cs`, `ProjectSettings.asset`)**
   - `ProjectSettings.asset`의 `resizableWindow: 1`을 활성화해 Windows 창 테두리 드래그 크기 조절을 지원.
   - 상단 HUD의 `[설정]` 버튼(단축키 `F10`)으로 여는 **화면 · 조작 설정창(`settings-modal`)**을 신설: 해상도 선택(`1280×720`, `1600×900`, `1920×1080`, `2560×1440`, 현재 모니터 기본 해상도), 창 모드(`창 모드 (크기 조절 가능)` / `테두리 없는 전체화면` / `전용 전체화면`), UI 배율(`90%` / `100%` / `115%`), 자유 맵 카메라 이동 속도(`느림` / `보통` / `빠름`), 화면 가장자리 마우스 이동(Edge Scroll) 켜기/끄기 및 `PlayerPrefs` 자동 보존(`-captureOut` 자동 시각 캡처 시에는 강제 해상도 변경 우회).

2. **이웃 나라까지 직접 보이는 `104 × 104` 심리스 광역 지도 (`FieldLandscape.cs`, `PrototypeMapView.Neighbors.cs`)**
   - 기존 저장 해시(`Resources/*.json`)와 본국 `(0..31, 0..31)` 시뮬레이션·테스트 계약을 100% 유지하면서, 3D HD-2D 디오라마 지형을 `(-36..68, -36..68)` **`104 × 104` 격자**(면적 10배 이상)로 확장.
   - `HighlandField.shader`의 음수 UV 절벽 치마 규칙(`uv.y < -40`)과 황금 점선 보로노이 국경선(`m.a`)이 정확히 동작하도록 `FieldLandscape` 정점/UV 매핑을 일반화.
   - 본국 사방 7개 방위 섹터에 `IntegratedWorld.Nations`의 실제 이웃 7개 왕국 성채·종족 건물·실시간 일꾼·국경 하천 및 석조 교량 회랑·클릭 즉시 해당 국가 외교 창을 여는 플로팅 왕국 배너(`neighbor-banner-{n}`)와 성채 클릭 외교 연결을 구현.

3. **문명 스타일 `서기 N년` 연도 표시 (`PrototypeHud.cs`)**
   - 정신없이 돌아가던 `"1일차 06:50"` 시·분 시계를 제거하고, 문명 시리즈처럼 차분한 역사 연도 **`"서기 N년"`**으로 상단 시간 표시를 일원화.

4. **스타크래프트 SCV 스타일 일꾼 자원 채집 타격 & 자원 운반 애니메이션 (`DirectorPixelArt.cs`, `PrototypeMapView.cs`, `PrototypeMapView.Director.cs`)**
   - 일꾼이 자원을 캘 때(`UnitState.Gathering`) 자원 쪽으로 몸을 기울이며 곡괭이/도끼를 휘두르는 2프레임 도구 스윙(`HarvestToolSwing`)과 광석 불꽃·나무 파편이 튀는 3프레임 이펙트(`HarvestSpark`)를 추가.
   - 자원을 들고 본성/저장소로 복귀할 때(`CarryingAmount > 0`) 기존 단색 점 대신 통나무 묶음(`wood`), 하늘색 미네랄 결정(`iron`), 황금 원석(`gold`), 석재 블록(`stone`), 곡물 바구니(`food`) 픽셀 화물 스프라이트(`ResourceCargo`)를 품에 안고 흔들며 운반하도록 구현.

5. **정책 자동 기능 제거 및 문명식 `[건물 [F2]]` · `[기술 [F3]]` 핵심 도감 UI (`CivilizationCodexPanel.cs`, `CivicVitalityAndMinisterSystem.cs`, `IntegratedWorld.Director.cs`)**
   - 좌측 자동 국정 정책 패널(`왕국 집무실`) 노출과 자동 정책 집행을 기본 비활성화.
   - 상단 핵심 액션 바에 **`[건물 [F2]]`**·**`[기술 [F3]]`** 탭 버튼을 배치하고, 문명 스타일 카드형 도감 모달(`civ-codex-modal`)을 구현:
     - **건물 탭**: 현재 종족이 건설 가능한 모든 시설의 `58×58` 픽셀 일러스트, 건물 역할·생산/인구/저장 효과 수치, 필요 자원 비용, 원클릭 **`[지도에 건설 배치]`** 버튼 제공.
     - **기술 탭**: 플레이어가 직접 자원을 투자해 연구하는 5대 문명 기술(`종족 전통 계승`, `농경 · 생산 혁신`, `군제 · 병기 개량`, `시민 윤리 · 복지`, `왕립 정예 군단 교리`)의 픽셀 일러스트, 단계별 영구 효과, 비용, 원클릭 **`[기술 연구 실행]`** 버튼 제공(`TryDirectResearchBranch` / `TryResearchTechnology`).

6. **직관적인 왕 추적 시점 ↔ 캐릭터 없는 자유 맵 이동 시점 전환 (`CameraRig.cs`, `PlayerInputController.cs`, `PrototypeBootstrap.Hero.cs`)**
   - 기본 시작 시점을 **`왕 추적 시점(HeroFollow)`**으로 유지하고, `Tab`(또는 `F4`, 상단 `[자유 맵 시점 [Tab]]` / `[왕 시점 복귀 [Tab]]` 버튼) 한 번으로 즉시 전환.
   - 자유 맵 시점에서는 캐릭터 추적 없이 우클릭 드래그·휠클릭 드래그·`WASD`/방향키·화면 가장자리 스크롤로 이웃 나라 국경 너머까지 자유롭게 이동하고 마우스 휠로 광역 줌아웃(`MaxFreeMapZoom = 24f`) 가능.
   - 상단 **`[캐릭터 없이 맵만 보기 [M]]`** 버튼(단축키 `M`)을 누르면 왕·일꾼·병사 캐릭터를 숨기고 좌클릭 드래그만으로도 순수하게 지형·건물·이웃 나라 지도를 탐색하는 모드를 지원.

---

## 2. 자동 검증 및 실행 증거

| 검증 항목 | 결과 | 증거 경로 |
|---|---|---|
| Core 독립 C# 테스트 + 30분 벤치마크 | **108/108 통과** (배치 10·시뮬 17·월드 16·조작 24·성격 6·외교 22·디렉터 13), 평균 `0.0048 ms/tick`, Gen0 `5회` | `tools/test-core.ps1 -Benchmark` |
| Unity 배치 컴파일 (`Compile`) | **통과** (오류 0) | [Compile summary](../../artifacts/unity/20261221-201237-db22296f-Compile/summary.json) |
| Unity `EditMode` 회귀 테스트 | **45/45 통과** | [EditMode summary](../../artifacts/unity/20261215-225256-fefa6a9b-EditMode/summary.json) |
| Unity `PlayMode` 통합 테스트 | **8/8 통과** (건물/기술 도감·설정창·시점/순수 맵 전환·연도 표시 검증 포함) | [PlayMode summary](../../artifacts/unity/20261221-201318-367c7c35-PlayMode/summary.json) |
| Windows 독립 실행 빌드 (`Build`) | **통과** (`builds/windows/LivingNationPrototype.exe`) | [Build summary](../../artifacts/unity/20261221-201352-0dec949b-Build/summary.json) |
| 자체 시각 캡처 3종 & 로그 검수 | **통과** (`Player.log` 런타임 오류 0) | [왕 추적 시점](../../artifacts/visual/r08-final-hero/hero-follow.png), [자유 맵 시점](../../artifacts/visual/r08-final-top/top-view.png), [이웃 나라 광역 뷰](../../artifacts/visual/r08-final-neighbors/wide-neighbors.png) |

> **검증 경계**: 배치 테스트·독립 빌드·자체 3시점 화면 캡처까지 검증 완료했으며, 다양한 실제 모니터 배율에서의 장시간 수동 플레이 체감과 후반 밸런스는 사람 플레이 검증 영역이다.
