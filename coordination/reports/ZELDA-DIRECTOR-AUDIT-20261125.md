# 젤다 게임 디렉터 관점 종합 프로젝트 점검 및 완성도 도약 보고서

- 작성일: 2026-11-25 (Asia/Seoul)
- 역할: 젤다 스타일 게임 디렉터 · 시스템 아키텍트 (독립 점검 및 독자 모듈 개발)
- 작업 원칙 준수: **기존 파일 일절 무수정 보존** (`presentation`·`shared-docs`·`simulation-core`·`unity-editor` 활성 잠금 존중, 신규 점검 문서와 독자 시스템 파일만 생성)
- 점검 범위: 기획·아키텍처·운영 문서 전수([03 공유 기준](../../docs/03_공유작업기준_및_문서안내.md) ~ [38 CLI 연결](../../docs/38_CLI총괄연결_CLI-001.md)), [WORKLOG](../../WORKLOG.md), 코어 시뮬레이션(`game/Assets/Game/Core`), URP HD-2D 표현·UI 계층(`game/Assets/Game/Presentation`), 리소스 JSON 4종, 최신 실제 빌드 캡처([city.png](../../artifacts/visual/r03-final/city.png))

---

## 1. 프로젝트 종합 진단 요약

### 1.1. 현재까지 구축된 강점 (보존해야 할 핵심 자산)
1. **엔진 비의존 시뮬레이션 코어의 견고함:** `LivingNation.Core.Sim`은 `UnityEngine` 참조가 전혀 없으며, 단일 시간축(`SimClock`), 원자적 자원 원장(`Stockpile`), 4방향 연결 영역(`GridMap.RegionOf`) 기반 O(1) 도달성 판정과 다중 목표 A*(`Pathfinder`), 건물 배치 시 유닛 고립 방지(`CheckTrap`)까지 탄탄하게 설계되어 있다.
2. **수직 통합된 국가·외교·금융 원장:** 4종족·8지도자 도시 생산(`ProductionSystem`) → 28쌍 방향성 외교·대외신인도·단계적 제재·6성격 궁정 교섭(`DiplomacyEngine`, `LeaderCouncil`) → 실물 생산/교역/정치 위험 연동 주가(`StockMarketSystem`)가 단일 틱 파이프라인으로 맞물려 돌아간다.
3. **엄격한 저장 불변식 검증:** `WorldSnapshot`·`CitySnapshot`·`DiplomacySnapshot`이 IEEE-754 비트 보존 및 범위·해시·소유권 검증 후 세션을 원자적으로 교체하여 세이브 오염을 원천 차단한다.
4. **HD-2D 디오라마 전환의 초석 확보:** R03에서 3D 지형 메시, 알파 테스트 그림자 대리체(`SpriteShadow.shader`), 보케 피사계 심도·블룸(`FieldLens`), 양피지·목재 9-slice 픽셀 HUD의 골격이 마련되었다.

### 1.2. 왜 아직 '살아 있는 판타지 게임'보다 '정적인 관리표'처럼 느껴지는가? (디렉터 핵심 진단)
현재 프로젝트는 **백엔드 수치 원장(외교·주식·식량 수식)은 깊지만, 정작 플레이어가 매 순간 바라보는 32×32 현장(Field)에는 '사건·상호작용·모험·전술'이 비어 있다.**

젤다 시리즈(*야생의 숨결 · 왕국의 눈물 · 투영의 지혜*)의 디렉팅 철학으로 진단하면 세 가지 결정적 연결고리가 빠져 있다.

| 핵심 축 | 현재 상태의 한계 | 젤다 디렉터식 완성도 해법 |
|---|---|---|
| **① 화학적 상호작용 (Chemistry Engine)** | 낮/밤 숫자만 흐르고 지형·기후·불·물·마법의 현장 변화가 전무함 | **시간대(새벽·낮·황혼·밤) × 기후(비·건조풍·안개·마나 조류) × 타일 원소(화재·습윤·증기·전격·성소 빛)**가 생산·전투·시야·종족 특성에 곱연산으로 반응해야 함 |
| **② 간접 지휘와 영웅 개입의 호흡 (D-002 · D-019 · SOURCE-005)** | 간접 건설(R02)만 있고 전투 부대 자율 명령·보급·업그레이드와 주인공의 현장 할 일이 없음 | **탑뷰**에서는 부대에 `구역 점령(어택땅)·진지 방어·표적 제거·휴식 보급`을 지시하고, **주인공 시점**에서는 영웅이 전술 스킬(비 기원·돌풍·왕의 깃발·뇌광)과 **유적/성소/보스 둥지 탐험**으로 전황과 경제를 뒤흔들어야 두 시점 전환(D-019)에 진짜 게임적 이유가 생김 |
| **③ 위기↔회복 루프와 장관 위임 (D-001)** | 식량이 0이 되어도 아무 페널티가 없고, 도시가 커질 때 위임할 장관이 없음 | 식량·주거·전쟁 피로가 **시민 행복도와 단계적 위기(배급제→기근)**를 만들되 명확한 **회복 경로(비상 배급·수입·내정 복구)**를 제공하고, **4부 장관(경제·국방·과학·내정)**이 플레이어가 정한 예산 보존선 안에서 반복 운영을 대행해야 함 |

---

## 2. 기존 코드·UI·데이터·문서 정밀 점검 (수정 필요 항목 10선)

현재 파일은 지시에 따라 수정하지 않았으며, 잠금 해제 후 즉시 반영할 수 있도록 정확한 위치와 원인을 기록한다.

### 2.1. 즉시 수정해야 할 실제 코드·UI 결함 (Critical / High)

1. **[결함 C-01] 시점 전환 버튼(`toggle-play-view`) 화면 누락 (초기화 순서 역전)**
   - **위치:** [PrototypeBootstrap.cs](../../game/Assets/Game/Presentation/PrototypeBootstrap.cs#L92-L93), [PrototypeBootstrap.Hero.cs](../../game/Assets/Game/Presentation/PrototypeBootstrap.Hero.cs#L13-L19)
   - **원인:** `PrototypeBootstrap.Initialize()` 92줄에서 `hud.AttachIntegratedControls()`가 먼저 실행되어 `integrated-toolbar`의 자식들을 새 픽셀 HUD로 옮긴 뒤 `toolbar.style.display = DisplayStyle.None`으로 숨긴다. 그런데 바로 다음 줄(93줄) `InitializeHeroView()`가 이미 숨겨진 `integrated-toolbar`에 `viewToggle` 버튼을 추가하므로 화면에 버튼이 나타나지 않는다(`F4` 단축키만 동작하고 UI 버튼 클릭 불가).
   - **개선안:** `InitializeHeroView()`를 `hud.AttachIntegratedControls()` **이전**에 호출하고, `AttachIntegratedControls()`에서 `btn.name == "toggle-play-view"`를 `realmActionsBar`에 함께 배치하도록 연결한다.

2. **[결함 C-02] 좌상단 `대륙 지도` · `정치 · 국제경제` 버튼 한글 텍스트 넘침 (실제 캡처 확인)**
   - **위치:** [city.png](../../artifacts/visual/r03-final/city.png), [PrototypeHud.cs](../../game/Assets/Game/Presentation/PrototypeHud.cs#L614-L631)
   - **원인:** `StyleRealmButton()`에서 아이콘 여백(`paddingLeft = 34`, `paddingRight = 14`)을 주었으나 `button.style.width = StyleKeyword.Auto`, `button.style.flexShrink = 0`, `button.style.whiteSpace = WhiteSpace.NoWrap`이 명시되지 않아 버튼 배경 폭이 좁게 고정된 채 한글 텍스트(`정치 · 국제경제`)가 양피지 프레임 바깥 초원 위로 흘러나온다.
   - **개선안:** `StyleRealmButton`에 `width = StyleKeyword.Auto`, `minWidth = 112`(텍스트 길이에 비례), `flexShrink = 0`, `whiteSpace = WhiteSpace.NoWrap`을 지정하고 좌상단 아이콘과 텍스트 간격을 정리한다.

3. **[결함 C-03] 연속 간접 건설(`AutoCrew`) 시 완공 직후 인접 대기 현장 외면 현상**
   - **위치:** [WorkerBehavior.cs](../../game/Assets/Game/Presentation/PrototypeHud.cs) → 정확히는 [WorkerBehavior.cs](../../game/Assets/Game/Core/Sim/WorkerBehavior.cs#L255-L289) 및 [GameSimulation.cs](../../game/Assets/Game/Core/Sim/GameSimulation.cs#L450-L459)
   - **원인:** 플레이어가 `Shift+클릭`으로 건물 여러 개를 간접 건설(`PlaceBuildingAuto` → `AutoCrew = true`)로 배치했을 때, 첫 건물을 완공한 일꾼은 `AfterConstruction()` → `GoToNearestSite()`에서 `if (building.Completed || building.AutoCrew) continue;`(286줄) 조건 때문에 바로 옆의 `AutoCrew` 대기 현장을 건너뛰고 이전 채집 작업(`ResumeGatherResourceId`)으로 돌아가 버린다. 이후 `DispatchCrews()`는 `unit.State == UnitState.Idle`인 일꾼만 찾으므로, 모든 일꾼이 채집 중이면 **나머지 간접 건설 현장이 영구히 `인력 대기`에 머무는 병목**이 생긴다.
   - **개선안:** `AfterConstruction()`에서 `AutoCrew` 대기 현장 중 아직 작업자가 없는 현장(`!sim.HasCrew(building.Id)`)을 우선 이어받게 하거나, `DispatchCrews()`가 채집 복귀 직후 일꾼을 배정할 수 있도록 우선순위 규칙을 일원화한다.

4. **[결함 C-04] 식량 고갈(`food == 0`) 무페널티로 인한 경제 긴장감 상실**
   - **위치:** [IntegratedWorld.cs](../../game/Assets/Game/Core/Sim/IntegratedWorld.cs#L241-L244)
   - **원인:** `consume = Math.Min(consume, city.Stock.Amount("food"))`로 재고만큼만 차감하고 미충족 식량(`shortfall`)을 버린다. 식량이 0이어도 노동·건설·모집 효율이 100% 유지되어 식량 시설을 지을 실질적 압박이 약하다.
   - **개선안:** 미충족 소비량을 집계해 단계적 기근 상태(주의 → 배급제 생산 감속 → 행복도 하락)와 플레이어 경고 알림을 발생시키고, 식량 재확보 시 즉시 회복되는 루프를 연결한다(이번 독자 모듈 `CivicVitalitySystem`에 완결 구현).

5. **[결함 C-05] 도시 내 철(`iron`)·금화(`gold`) 자체 수급 수단 부재**
   - **위치:** [PrototypeConfig.json](../../game/Assets/Game/Resources/PrototypeConfig.json#L68-L83), [PrototypeConfig.json](../../game/Assets/Game/Resources/PrototypeConfig.json#L429-L462)
   - **원인:** 자원 정의에는 `I`(철), `G`(금화) 심벌이 있으나 32×32 지도 `rows`에는 `T`(나무)와 `S`(돌)만 존재한다. 광산·대장간·시장 건물이 없어 초기 지급분 소진 후 외교 거래 없이는 철/금화를 얻을 수 없다.
   - **개선안:** 산악/바위 인접 광맥(`I`, `G`) 배치 및 광산·시장 시설 추가, 그리고 필드 유적/야영지 탐험 보상으로 중반 자원 루프를 개방한다(콘텐츠 해시 변경 시 세이브 이전 fixture 동반).

### 2.2. 카메라·HD-2D 표현·UX 완성도 개선 항목 (Medium / Polish)

6. **[개선 P-01] 건물 뒤 유닛 가림(Occlusion) 실루엣 부재**
   - **현상:** [city.png](../../artifacts/visual/r03-final/city.png)에서 시작 성(`3×3`, `heightPx: 38`) 뒤편에 서 있는 일꾼 2명이 성 지붕에 가려 머리 끝만 보인다. 주인공 추적 시점(D-019)에서도 주인공이 성이나 세계수 뒤로 가면 시야에서 사라진다.
   - **개선안:** 건물/수목 셰이더(`PixelSpriteLit.shader`)에 주인공·선택 유닛 스크린 좌표 반경 디더링 투명화(Cutout) 패스를 넣거나, 가려진 유닛에 반투명 실루엣 스프라이트(`ZTest Greater`)를 덧그린다(독자 모듈 `CameraDirectorMath`에 가림 반경·투명도 계산기 선행 구현).

7. **[개선 P-02] 시점 전환(`HeroFollow` ↔ `TopView`) 즉시 절단(Hard Cut) 및 피사계 심도 과다**
   - **위치:** [CameraRig.cs](../../game/Assets/Game/Presentation/CameraRig.cs#L60-L70), [FieldLens.cs](../../game/Assets/Game/Presentation/FieldLens.cs#L67-L76)
   - **현상:** 시점 전환 시 각도(30°↔55°)와 줌이 1프레임에 즉시 바뀌어 공간 방향 감각이 끊기며, 기본 화면에서 `focalLength = 300, aperture = 1.1` 보케 블러가 너무 강해 화면 가장자리 나무·돌 노드가 흐릿하게 뭉개진다.
   - **개선안:** 임계 감쇠 스프링(Critically-Damped Spring, 약 0.35초 전환)으로 피치·거리·초점을 부드럽게 보간하고, `TopView`에서는 조리개를 `f/5.6~f/8` 수준으로 넓혀 전략 지도 판독성을 확보한다(`CameraDirectorMath`에 정밀 수식 구현 완료).

8. **[개선 P-03] 식량 시설 설명 문구와 실제 UI 위치 불일치**
   - **위치:** [PrototypeConfig.json](../../game/Assets/Game/Resources/PrototypeConfig.json#L302) 외 5곳
   - **현상:** `"선택 후 정치 메뉴에서 일꾼 배정"`이라고 적혀 있으나 실제 `배정 +1 / 회수 -1` 버튼은 좌하단 건물 선택 카드(`foodLaborRow`)에 있다. 또한 건설 카드 목록에서 마우스를 올리기 전까지 자원 비용 아이콘이 보이지 않아 초보자가 왜 버튼이 반투명(`opacity: 0.55`)인지 즉시 알기 어렵다.
   - **개선안:** 설명 문구를 `"완공 후 건물 선택 창에서 일꾼 배정"`으로 바로잡고(세이브 콘텐츠 해시 갱신 시 함께 반영), 건설 버튼 우측에 소형 비용 배지(예: `나무 20`)를 상시 표기한다.

9. **[개선 P-04] 외교 AI의 대플레이어 능동 제안 부재**
   - **위치:** [DiplomacyAI.cs](../../game/Assets/Game/Core/Sim/DiplomacyAI.cs), [35 외교 문서](../../docs/35_외교시스템_대외신인도_DIP-001.md#L85)
   - **현상:** AI끼리는 협정·원조·전쟁을 활발히 수행하지만, 플레이어에게는 참전 요청/평화 제안 외에 먼저 무역협정·불가침·특사 거래를 제안하지 않아 플레이어가 먼저 외교 창을 열기 전까지 외교적 생동감이 체감되지 않는다.
   - **개선안:** 기존 `외교 결정 대기` 배지 UI를 재사용해 AI 지도자가 성격(`세종형` 연구 제휴, `메디치형` 지분 투자, `칭기즈 칸형` 철 공물 요구 등)에 맞는 능동 제안을 주기적으로 보내도록 확장한다.

10. **[개선 P-05] 현행 정본 문서의 R02·R03 반영 지연 정리**
    - **위치:** [19 현재상태](../../docs/19_현재상태.md#L18), [27 시스템목록](../../docs/27_시스템목록_SYSTEMS-000.md#L16-L18), [OPEN_SOURCE_DEPENDENCIES](../../docs/OPEN_SOURCE_DEPENDENCIES.md)
    - **현상:** `shared-docs` 잠금 교차로 인해 일부 문서 본문에 여전히 "URP 미설치", "컨테이너 스키마 2/3", "간접 건설 미구현" 구절이 남아 있다.
    - **개선안:** `shared-docs` 인계 시 스키마 4 / 세계 v3, R02 자동 건설, R03 URP 17.6.0(사용자 최종 유지 확인 조건부), R05 주인공 시점 진행 결과를 일괄 동기화한다.

---

## 3. 젤다 디렉터의 독자 시스템 개발 — `LivingNation.ZeldaDirector`

기존 파일을 단 한 줄도 건드리지 않고, 코어 아키텍처 원칙(엔진 비의존 순수 C#, 결정론적 단일 시드 RNG, 원자적 자원 원장 계약, 진행 상태 전체 스냅샷 저장·검증·복원, 틱 경로 무할당 지향)을 100% 준수하여 **`systems/ZeldaDirector/`** 아래에 즉시 통합 가능한 5개 핵심 모듈을 독자 개발·검증했다.

```mermaid
flowchart TB
  subgraph Existing["기존 LivingNation.Core (무수정 보존)"]
    IW[IntegratedWorld / GameSimulation]
    SP[Stockpile 단일 자원 원장]
    LH[LeaderHero 주인공 유닛]
  end

  subgraph ZD["신규 독자 개발: LivingNation.ZeldaDirector"]
    BR[CoreWorldBridge 무침투 어댑터]
    CH[1. WorldChemistrySystem<br/>주야간 · 기후 · 불/물/증기/번개/마나 상성]
    TC[2. TacticalCommandSystem<br/>SOURCE-005 점령·방어·표적·휴식 · 보급 · 업그레이드]
    HE[3. HeroExpeditionSystem<br/>영웅 육성 · 원소 전술기 4종 · 유적/성소/보스 탐험]
    CV[4. CivicVitalityAndMinisterSystem<br/>식량 위기↔회복 · 행복도 · 내구 보수 · 4부 장관 위임]
    CM[5. CameraDirectorMath<br/>D-019 스프링 시점 전환 · 적응형 DOF · 건물 뒤 가림 계산]
  end

  IW --> BR
  SP <--> BR
  LH --> BR
  BR --> CH
  CH --> TC
  CH --> HE
  CH --> CV
  HE --> TC
  CV --> BR
  CM -. 표현 계층 즉시 연결 .-> IW
```

### 3.1. 모듈별 핵심 기능 요약

| 모듈 파일 | 해결하는 기획 과제 | 핵심 메커니즘과 불변식 |
|---|---|---|
| [DirectorDefinitions.cs](../../systems/ZeldaDirector/Core/DirectorDefinitions.cs) | 데이터/상태 분리 · 미정 수치 격리 | 기후·원소·부대 병종·업그레이드·영웅 스킬·랜드마크·장관 정책 불변 정의 및 유효성 검증(`Experimental` 수치 명시) |
| [WorldChemistrySystem.cs](../../systems/ZeldaDirector/Core/WorldChemistrySystem.cs) | 정적인 지도에 젤다식 화학 반응 부여 | 주야간 4단계, 기후 5종 전환, 셀별 `Burning`·`Wet`·`Steam`·`Shocked`·`ManaCharged`·`SanctuaryLit` 연쇄 반응(비→진화+증기, 건조풍→불길 번짐, 습윤+뇌광→범위 감전, 수분→농작물 배율 보너스) |
| [TacticalCommandSystem.cs](../../systems/ZeldaDirector/Core/TacticalCommandSystem.cs) | [SOURCE-005](../../docs/33_간접명령과_상태UI_SOURCE-005.txt) 자율 전투·상태 카드·업그레이드 | `CaptureZone`(어택땅·구역 점령률), `DefendPost`(거점 사수·추격 한계 반경 복귀), `FocusTarget`(표적 집중), `RestAndSupply`(휴식·식량 재보급·체력 회복), 자율 후퇴 정책 옵션화(`D-009`), 유닛별 체력·보급·유지비 읽기 모델 및 원자적 자원 투입 업그레이드 |
| [HeroExpeditionSystem.cs](../../systems/ZeldaDirector/Core/HeroExpeditionSystem.cs) | `D-002` 영웅 개입 · `D-019` 주인공 시점 가치 · 보스/유적 | 주인공 레벨·스태미나·마나·유물 장착, 기후/원소와 맞물리는 전술 스킬 4종(`왕의 깃발`·`돌풍 베기`·`청우의 기도`·`뇌광 각인`), `고대 유적`·`정령 성소`·`보스 둥지(화염 드래곤 등)` 탐험·전투·전설 유물 보상 |
| [CivicVitalityAndMinisterSystem.cs](../../systems/ZeldaDirector/Core/CivicVitalityAndMinisterSystem.cs) | 식량 부족 파급·회복 · 건물 유지/보수 · 4부 장관 위임 | 식량 충족·주거·피로·성소 효과 기반 행복도 관성 모델, 기근 단계와 즉시 회복 경로, 본성 함락 불변식(`D-012`)을 지키는 건물 내구/보수, 공짜 자원 생성 없이 예산 보존선(`ReserveFloor`) 안에서 집행·보고하는 경제·국방·과학·내정 4장관 |
| [CameraDirectorMath.cs](../../systems/ZeldaDirector/Core/CameraDirectorMath.cs) | `D-019` 시점 전환 멀미 방지 · 가림 해소 · 탑뷰 가독성 | 무진동 임계 감쇠 스프링(`CriticallyDampedSpring`) 카메라 보간, 주인공 시점↔탑뷰 적응형 피사계 심도(탑뷰 블러 완화), 건물 뒤 유닛 가림 판정 및 디더링 컷아웃 계수 계산 |
| [DirectorWorldCoordinator.cs](../../systems/ZeldaDirector/Core/DirectorWorldCoordinator.cs) & [CoreWorldBridge.cs](../../systems/ZeldaDirector/Bridge/CoreWorldBridge.cs) | 단일 시간축 통합 · 저장/복원 · 기존 코어 무침투 연동 | 단일 틱 실행 순서 보장, `DirectorSnapshot` 전체 직렬화·검증·복원, 실제 `IntegratedWorld`·`Stockpile`·`LeaderHero`와의 무수정 어댑터 연동 |

---

## 4. 기존 프로젝트 통합 가이드 (잠금 해제 후 3단계 연결)

현재 다른 작업(`R05-HERO-VIEWS-20261125`)이 종료되고 파일 잠금이 풀리면 아래 3단계만으로 본편 프로젝트에 무결점 통합할 수 있다.

1. **1단계 (Core 복사 및 저장 버전 연결):** `systems/ZeldaDirector/Core/*.cs`와 `Bridge/CoreWorldBridge.cs`를 `game/Assets/Game/Core/Director/`로 배치하고, `WorldSnapshot` 스키마 이전 경로에 `DirectorSnapshot` 선택 필드를 추가한다(구 버전 저장 로드 시 기본값 자동 초기화 지원).
2. **2단계 (카메라·렌더링 품질 패치):** `CameraRig.cs`와 `FieldLens.cs`에 `CameraDirectorMath`의 스프링 전환 및 탑뷰 조리개 완화를 연결하고, `PrototypeHud.cs`의 좌상단 버튼 폭과 `PrototypeBootstrap.cs`의 시점 버튼 초기화 순서(결함 C-01, C-02)를 수정한다.
3. **3단계 (간접 전술·장관·탐험 UI 노출):** 건물/유닛 선택 패널(`selection-panel`)에 `TacticalCommandSystem.InspectUnit()` 상태 카드·업그레이드 버튼과 `CaptureZone / DefendPost / RestAndSupply` 명령 버튼을 붙이고, 정치 창(`IntegratedOverlay`)에 `장관 위임` 탭을 추가한다.

---

## 5. 사용자에게 한 번에 확인할 핵심 미정 규칙 질문 (설계 원칙 준수)

사용자 지시(*"잘 모르는 게 있으면 나한테 한 번에 직접 물어봐"*)와 [17 개발 원칙](../../docs/17_개발원칙.md)에 따라, 이번 독자 시스템에서는 아래 항목들을 임의 확정하지 않고 **설정값/정책 열거형으로 분리**해 두었다. 본편 통합 전 사용자 선택만 받으면 즉시 고정된다.

1. **전투 부대의 자율 후퇴 권한 (`D-009`):** 어택땅(구역 점령) 명령 중 전력이 크게 불리하거나 식량 보급이 바닥났을 때, ① 플레이어가 정한 위험 감수 기준(예: 체력 25% 이하)에서 본성으로 자동 후퇴 후 보고할지, ② 별도 후퇴 명령 전까지 끝까지 교전할지? *(추천: ① 부대별 '신중/표준/결사항전' 태세 토글 제공)*
2. **전투 유닛의 개별 식량 보급과 국가 식량 재고의 관계 (`SOURCE-005`):** 유닛 클릭 시 보이는 식량 수치가 ① 본성/보급소에서 채워 나가는 '개인 휴대 보급량(소진 시 전투력/이동 저하, 휴식 명령으로 국가 재고에서 재보충)'인지, ② 단순히 해당 유닛이 주기마다 국가 창고에서 먹는 소비량 표시인지? *(추천: ① 휴대 보급량 + 휴식 재보충 — 원정 거리와 휴식 명령의 전략적 의미가 살아남)*
3. **URP 렌더링 파이프라인 정식 유지 여부 (`R03` / `D-019`):** R03에서 적용된 URP 17.6.0 기반 보케 피사계 심도·그림자·블룸 구성을 본편 기본 파이프라인으로 확정할지 여부.
4. **제4종족(`저그` 가칭)의 고유 정식 명칭 방향:** 상업 출시 저작권 안전성을 위해 외계 군체 종족의 정식 명칭(예: 하이브본, 크리살리스, 스웜킨 등)을 어느 분위기로 정할지 여부.
