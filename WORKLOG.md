# 작업 이력 (WORKLOG)

## 2026-11-19
- 기존 작업 위치 확인: 프로젝트 문서 없음, 기존 기획/코드는 `Documents\CivilizationGameDesign\history`, `Documents\New project_게임제작`(JS 프로젝트로 추정)에 있음 — 이 대화에는 미연결이라 내용 미확인
- `C:\STAEM_MAKER` 작업 폴더 연결 (빈 폴더에서 시작)
- 개발 도구·오픈소스·Steam 연동·Claude 연동(godot-mcp) 조사 → `docs/01_개발도구_오픈소스_조사.md`
- 음악·디자인 제작 계획 수립 → `docs/02_음악_디자인_제작계획.md`
- 일괄 설치 스크립트 작성 → `tools/install_tools.ps1` (사용자가 직접 실행 필요, 미설치 상태)

### 다음 할 일
- [ ] 엔진 결정 (Godot vs 기존 JS 유지) — 기존 폴더 연결 후 판단
- [ ] `install_tools.ps1` 실행
- [ ] 게임 시스템 세부 설계 (코어 루프, 경제, 테크트리, AI, 저장, Steam 연동)

## 2026-11-23 [GPT]
- 한 일: 공유 작업 루트를 C:\STAEM_MAKER로 통일하고 GPT·Claude 시작 지침 및 WORKLOG 덧붙이기 규칙을 기록했다. (WORKSPACE-20261123-GPT)
  이전 기획·Unity 소스·검사를 복사하고 번호별 docs와 tools 경로를 연결했다. 기존 조사 2문서·설치 스크립트와 원문 142개 보관본을 보존했다.
  현행 Markdown 27개 검사와 새 경로의 배치 코어 10/10 검사를 통과했다. 게임에 표시되는 AI UI 텍스트/절차적 도형 사용처를 등록했다.
- 바꾼/만든 파일:
  - AGENTS.md, CLAUDE.md, .gitignore, .gitattributes
  - docs\03_공유작업기준_및_문서안내.md
  - docs\04_게임전체기획_GDD-000.md, docs\05_시스템아키텍처_ARCH-000.md, docs\06_결정기록_DEC-000.md, docs\07_개발로드맵_PLAN-000.md
  - docs\08_초기프로토타입_PROTO-001.md, docs\09_UIUX_설계.md, docs\10_그래픽_스타일.md, docs\11_음악_사운드.md, docs\12_테스트계획.md, docs\13_품질과제.md
  - docs\14_엔진비교_및_선택기록.md, docs\15_전체기획_보완검토.md, docs\16_구상기록_참고.md, docs\17_개발원칙.md, docs\18_협업절차.md, docs\19_현재상태.md
  - docs\20_작업양식.md, docs\21_결정양식.md, docs\22_시스템양식.md, docs\23_최초지침_SOURCE-000.txt, docs\24_마스터프롬프트_SOURCE-001.txt, docs\ASSET_LICENSES.md
  - docs\_archive\GPT_20261123\ (원본 보관, 전체 목록/해시는 아래 manifest)
  - game\ (Unity M1 소스·장면·메타데이터·설정·실행 안내), tests\Core\PlacementTests.cs
  - tools\coordination.ps1, tools\test-core.ps1, tools\unity-prototype.ps1, tools\check_workspace.ps1, tools\workspace_migration_20261123.json
  - WORKLOG.md (이 항목만 맨 아래 추가, 기존 기록 유지)
- 결정한 것: 사용자가 `Unity+C# 유지 (기존 선택)`라고 재확인했다. Godot/JS는 이전 조사 후보로 보존하며 채택안으로 보지 않는다. 기존 아기자기한 판타지 2.5D 방향은 유지하고 최종 투영·픽셀/타일·팔레트는 미정이다. 이전 Documents 폴더는 출처/보관용으로만 두고 새 작업은 여기서 진행한다.
- 다음 할 일:
  - [ ] 코어 루프와 인구·식량·생산/경제의 용어·입출력·미정 선택을 순차 상세 설계한다.
  - [ ] Unity Hub와 6000.3.29f1 설치·본인 계정/라이선스 활성화 후 game 폴더를 연다. 이전 확인은 미설치 상태다.
  - [ ] M1 Unity import·컴파일·입력/한국어/배율·취소·카메라/선택을 실제 검증하고 Windows 빌드/실행을 확인한다. 현재는 모두 미검증이다.
  - [ ] 이후 테크트리·AI·저장/이전·Steam 연동 경계를 검토한다. 정식 수치·추가 기능·시각 방향은 임의 확정하지 않는다.
  - [ ] 외부 에셋/코드 또는 AI 콘텐츠를 새로 쓰면 ASSET_LICENSES의 출처·권리·표기·실제 사용처를 갱신한다.

## 2026-11-23 [GPT]
- 한 일: Unity CLI 지침을 통합하고 설치된 Editor 6000.6.10f1·공식 CLI 1.0.1·Pipeline 1.0.1·Test Framework 1.8.0을 실제 연결했다. (UNITY-CLI-20261123-GPT)
  기존 프로젝트의 컴파일/UI 콜백·장면 파싱·버튼 대비를 수정하고 코어 10/10, EditMode 3/3, PlayMode 1/1, 최종 Compile/Windows 빌드를 통과했다. CLI Play/Stop·한국어 화면/오류 0개를 확인했다.
  요청한 문서 진입점과 자동화·라이선스 기록을 만들고, 사용자 Git 작성자로 첫 로컬 복구 커밋 5657f92를 생성했다. 이전 Claude 자료·WORKLOG를 보존했다. 원격/푸시는 없다.
- 바꾼/만든 파일:
  - README.md, GAME_DESIGN.md, ARCHITECTURE.md, SYSTEMS.md, DEVELOPMENT_ROADMAP.md, TECHNICAL_DECISIONS.md, UI_UX_GUIDE.md, ART_STYLE_GUIDE.md, CHANGELOG.md
  - AGENTS.md, CLAUDE.md, .gitignore, docs\03~10 현행 기획/설계, docs\12_테스트계획.md, docs\17_개발원칙.md, docs\18_협업절차.md, docs\19_현재상태.md, docs\ASSET_LICENSES.md
  - docs\25_Unity_CLI_개발지침_SOURCE-002.txt, docs\26_Unity_환경과_자동화_ENV-000.md, docs\27_시스템목록_SYSTEMS-000.md, docs\_archive\UNITY-CLI-20261123-GPT\ (변경 전 사본)
  - tools\inspect-unity.ps1, tools\install-unity-cli.ps1, tools\unity-cli.ps1, tools\unity-check.ps1, tools\unity-prototype.ps1, tools\test-core.ps1, tools\check_workspace.ps1, tools\third-party-notices\, tools\unity_setup_20261123.json
  - game\README.md, game\Packages\manifest.json·packages-lock.json, game\ProjectSettings\, game\Assets\Game\Editor\PrototypeBuild.cs, Presentation\PrototypeHud.cs, Scenes\Prototype.unity, Tests\ (.meta 포함)
  - WORKLOG.md (이 항목만 끝에 추가). 상세 소스 목록은 Git 5657f92, 검증 경로·해시는 tools\unity_setup_20261123.json 참조.
- 결정한 것: 사용자가 설치된 6000.6.10f1을 사용하도록 선택했다. 최신 지침의 픽셀 아트 방향과 환경 → 지도/유닛 조작·시간/저장 → 경제/기초 전투 → 장기 확장 순서를 반영했다. 본편 미정 수치/권한/투영은 확정하지 않았다. 기존 경제 계획은 3단계로 연결한다.
- 다음 할 일:
  - [ ] 사람이 현재 배치/카메라/UI 입력·포커스·배율을 검사하고 builds\windows\LivingNationPrototype.exe를 직접 실행해 확인한다. 자동 초기화/빌드 통과는 사람 플레이·성능 통과가 아니다.
  - [ ] 2단계 유닛 생성·선택·이동·기초 격자 경로와 단일 시계를 작은 실험으로 구현한다.
  - [ ] Input System 입력 경계·UI 컴포넌트·정지/실험 배속·최소 안전 저장/로드를 연결한다. Input System/URP는 아직 설치하지 않았다.
  - [ ] 이후 경제/기초 전투와 장기 AI·종족·외교를 사용자와 순차 설계한다. 실제 부하를 측정하고 필요한 부분만 최적화한다.

## 2026-11-23 [Claude]
- 한 일: 사용자가 준 오픈소스 활용 지침(SOURCE-003)의 STEP 1~2를 수행했다. GPT가 남긴 Unity 환경·검증 증거(artifacts, unity_setup_20261123.json)를 읽어 환경을 분석하고, 지침의 후보 9종(unity-mcp 2종, OpenEmpires, UnityHFSM, 2d-extras, ProceduralToolkit, UniTask, ECS 샘플)과 추가 공식 후보(Input System, URP, Localization, Steamworks.NET 등)의 라이선스·유지보수·Unity 6 호환·Core 엔진 비참조 규칙 적합성을 평가했다.
  패키지 설치·manifest 수정·코드 변경·Unity 실행은 하지 않았다. (이 Claude 세션은 PC 명령 실행 불가, 패키지 통합은 18 WORKFLOW의 단일 담당 규칙)
- 바꾼/만든 파일:
  - docs\28_오픈소스활용지침_SOURCE-003.txt (사용자 원문 그대로)
  - docs\29_오픈소스검토_OSS-000.md (평가·도입 일정·절차)
  - docs\OPEN_SOURCE_DEPENDENCIES.md (현재 의존성 장부 + 도입 예정/미도입 목록)
  - WORKLOG.md (이 항목만 끝에 추가)
- 결정한 것: 없음(권고만). 권고 요지 — 공식 Unity CLI+Pipeline 유지, unity-mcp 2종 보류, 2d-extras 저장소·ProceduralToolkit·DOTS 미도입, UnityHFSM은 Core가 noEngineReferences라 3단계 조건부(별도 어셈블리), UniTask는 저장 단계에서 Awaitable 우선 후 조건부.
- 다음 할 일:
  - [ ] (사용자) 맵 좌표계 사각 격자 유지 여부 확인 — 기술 권고는 사각(현재 PlacementWorld·footprint 건설과 일치)
  - [ ] (GPT, shared-docs 잠금) 03 문서 목록에 28·29·OPEN_SOURCE_DEPENDENCIES 추가, 19 현재상태에 OSS 검토 반영
  - [ ] (패키지 담당) Input System 1.20.1 도입 시 29 OSS-000 5장 절차 + OPEN_SOURCE_DEPENDENCIES 갱신
  - [ ] 2단계: Core에 단일 시계·유닛 상태(자체 경량 FSM)·격자 A*·주입형 PRNG를 외부 의존 없이 구현하고 Core 테스트 먼저

## 2026-11-23 [Claude]
- 한 일: 작업 이력 확인 후 1차 프로토타입(30 PROTO-002)을 실제 검증했다. (VERIFY-PROTO002-20261123-Claude)
  - 참고: 30 PROTO-002 코드·문서를 만든 이전 Claude 작업은 WORKLOG 항목이 없었다. 이 항목으로 존재와 검증 상태를 기록한다.
  - test-core 27/27(배치 10 + 시뮬레이션 17), Unity Compile(경고/오류 0), EditMode 4/4, PlayMode 통과, Windows Build 통과, 빌드 플레이어 10초 창 모드 구동(초기화 오류 없음).
  - 증거: artifacts\unity\20261123-224949-3a099b2c-Compile, 20261123-225012-66b48bdb-EditMode, 20261123-225027-fc85c9d0-PlayMode, 20261123-225050-8002cd1a-Build, player-smoke-20261123-225138\Player.log
  - 임시 Core 시나리오 검사(scratchpad, 저장소 미포함): 30분 장기 진행 예외 없음, 64x64 일꾼 200명 평균 0.012ms/틱. 결함 3건 재현 — 건물로 일꾼 가두기 가능, 숲 안쪽 나무 우클릭 시 채집 실패(대체 노드 없음), 저장 한도 초과로 멈춘 일꾼이 창고 완공 후에도 자동 반납 안 함.
  - 도구 문제: tools\check_workspace.ps1(및 test-core.ps1, unity-prototype.ps1)이 BOM 없는 UTF-8이라 Windows PowerShell 5.1에서 한글 경로를 잘못 읽어 거짓 실패 10건을 낸다. UTF-8로 읽어 돌리면 실제 실패는 1건 — docs\OPEN_SOURCE_DEPENDENCIES.md 번호 규칙 위반.
- 바꾼/만든 파일:
  - docs\30_1차프로토타입_PROTO-002.md (검증 상태·7장 표 갱신, 10장 추가, 수정 이력)
  - WORKLOG.md (이 항목만 끝에 추가)
  - builds\windows\ (Build 검사로 재생성), artifacts\ (검사 증거)
- 결정한 것: 없음. 코드·도구·공통 문서(03, 19)는 수정하지 않았다. git이 PATH에 없어 커밋하지 않았다.
- 다음 할 일:
  - [ ] (사람) 빌드 플레이어로 선택·우클릭·드래그·배치·배속·카메라 조작을 직접 확인한다. 자동 검사와 10초 구동은 사람 플레이 통과가 아니다.
  - [ ] 재현 결함 3건 수정 + Core 회귀 테스트 추가 (30 PROTO-002 10장)
  - [ ] tools\*.ps1 중 한글 포함 스크립트를 UTF-8 BOM으로 저장해 PowerShell 5.1 오판 해소
  - [ ] OPEN_SOURCE_DEPENDENCIES.md 번호 부여(예: 31_) 또는 check_workspace 예외 등록 — 링크 갱신 필요
  - [ ] (shared-docs 잠금) 03 문서 목록에 28·29·30·OSS 추가, 19 현재상태에 2단계 유닛·시계·채집·건설 구현과 이번 검증 반영
  - [ ] 최소 저장/불러오기(ID 스냅샷) — 로드맵 2단계 완료 조건

## 2026-11-23 [Claude]
- 한 일: 사용자 요청 "기본 게임 시스템과 조작 우선 개선, 필요하면 오픈소스로 최적화"를 수행했다. (CORE-CONTROL-20261123-Claude)
  - 오픈소스(roy-t/AStar, BlueRaja 우선순위 큐, NativeFlowField)를 검토했으나 도입하지 않았다. 먼저 측정해 보니 병목은 라이브러리가 아니라 알고리즘이었다. 그래서 연결 영역 라벨, O(1) 다중 목표 휴리스틱, 다중 목표 탐색 1회로 자체 최적화했다.
    - 벽 너머 이동 명령: 22.5ms → 0.02ms
    - 도달 불가 채집 명령: 3.5ms → 0.025ms
    - 일꾼 200명 틱: 0.035ms → 0.021ms
  - 기본 시스템:
    - 유닛을 가두는 배치를 거부한다.
    - 이동은 닿을 수 있는 쪽으로 분산한다.
    - 숲 안쪽 나무는 근처 나무로 대체한다.
    - 일꾼은 서로 다른 칸에서 일한다.
    - 반납 건물은 걸어서 가는 거리로 고른다.
    - 저장 공간이 차면 대기 후 자동으로 반납하고 재개한다.
    - 완공 후 근처 현장을 돕거나 이전 채집으로 복귀한다.
    - 건설·생산을 취소하면 저장 한도 안에서 환불한다.
    - 집결 지점, 반납 명령을 추가했다.
  - 조작: 커서 옆 안내, 마을회관 우클릭 집결, 저장 건물 우클릭 반납, Del/버튼 취소, `.` 유휴 일꾼, H 시점, 더블클릭 같은 유닛, Shift 연속 배치 시 일꾼이 앞 현장을 마치고 이어서 짓기, 매 프레임 열거자 할당 제거.
  - 작업 중 GPT INTEGRATED-V2가 같은 Core/Presentation을 동시에 수정 중인 것을 발견하고 편집을 멈췄다. 사용자가 "Claude 변경 유지, GPT가 병합"을 선택해 이어서 진행했다. 확인 시점까지 GPT가 제 변경을 모두 보존하며 병합했다.
- 검증:
  - test-core 배치 10/10, 시뮬레이션 17/17, 월드(GPT) 15/15, 조작 15/15
  - Unity Compile 통과 (artifacts\unity\20261123-232835-11150628-Compile)
  - EditMode 9/10 (20261123-233015-92320ba2-EditMode). 실패 1은 GPT의 IntegratedWorldTests.RealCityTradeMarketAndJsonSaveFormOneWorkingLoop "거절: 국가의 부족 자원…"이다. GPT 자신의 23:28 실행에서도 동일하게 실패했고, 거래 판정 입력은 이번 변경과 연결되지 않는다.
  - PlayMode 1/1 (20261123-233031-ad17b2a9-PlayMode)
  - check_workspace 통과(문서 41)
  - Windows 빌드·사람 플레이는 미실행 (GPT 통합 진행 중)
- 바꾼/만든 파일:
  - game\Assets\Game\Core\Sim\GridMap.cs, Pathfinder.cs, WorkerBehavior.cs, GameSimulation.cs, SimEntities.cs, SimEvents.cs, Stockpile.cs (GPT가 같은 파일에 병합 중)
  - game\Assets\Game\Presentation\PlayerInputController.cs, PrototypeHud.cs, PrototypeMapView.cs, PrototypeBootstrap.cs, GameText.cs, CameraRig.cs
  - tests\Core\ControlTests.cs (신규 15), tests\Core\SimulationBench.cs (신규)
  - tools\test-core.ps1 (ControlTests 등록, -Benchmark), tools\check_workspace.ps1 (OPEN_SOURCE_DEPENDENCIES 허용, UTF-8 BOM 저장 — PS 5.1 오판 해소)
  - docs\29_오픈소스검토_OSS-000.md (8장), docs\30_1차프로토타입_PROTO-002.md (v0.2, 4·5·8장 갱신, 11장 추가), docs\OPEN_SOURCE_DEPENDENCIES.md (미도입 3종)
  - WORKLOG.md (이 항목만 끝에 추가)
- 결정한 것:
  - 사용자 결정: 충돌 처리는 "Claude 변경 유지, GPT가 병합"
  - 오픈소스 미도입, 자체 최적화. 프로토타입 동작(환불 100%·대체 반경 6 등)은 실험값이며 본편 규칙으로 확정하지 않는다.
  - 공통 문서(03·19)는 GPT의 shared-docs 잠금 중이라 수정하지 않았다. 패키지 변경 없음.
- GPT 인계 (INTEGRATED-V2 병합 시 확인 요청):
  - CitySnapshot.BuildingSnapshot에 집결 지점(HasRally, RallyCell, RallyNodeId, RallyResourceId)이 없어 저장/불러오기 후 집결 지점이 사라진다.
  - UnitState는 끝에만 추가하는 규칙이다 (WaitingToDeposit=7, 이후 GPT 값). 저장에 정수로 들어간다.
  - tests\Core\ControlTests.cs가 조작·기본 시스템 동작의 계약이다. 병합 후에도 test-core로 15/15를 유지해 달라.
  - 03 문서 목록에 30·31과 이 변경, 19 현재상태에 v0.2 조작·시스템 반영이 필요하다.
- 다음 할 일:
  - [ ] (사람) 통합 빌드로 커서 안내·우클릭 반납/집결·Del 취소·`.`/H·더블클릭·Shift 연속 배치 감각을 직접 확인
  - [ ] (GPT) 위 인계 사항 병합, 교역 EditMode 실패 해결 후 Windows 빌드
  - [ ] 큰 지도 도입 시 갇힘 검사 최악 비용(128×128에서 0.3ms, 지도 크기에 비례) 캐시/국소화
  - [ ] 유닛 간 밀어내기, 완성 건물 철거 여부는 사용자 결정 후

## 2026-11-24 [Claude]
- 한 일: 사용자 요청으로 터미널용 Claude Code를 최신으로 맞췄다. 이미 설치돼 있던 두 설치본(공식 `~\.local\bin`, winget)을 각각 2.1.331, 2.1.330으로 업데이트했다. 새 셸에서 `claude`가 `~\.local\bin\claude.exe` 2.1.331로 실행되는 것을 확인했다.
- 바꾼/만든 파일: 프로젝트 파일 변경 없음. 사용자 PATH는 winget 업그레이드가 다시 기록했다. WORKLOG.md (이 항목만 추가)
- 결정한 것: 없음. 중복 winget 설치본은 삭제하지 않았다.
- 다음 할 일:
  - [ ] (사용자) 새 PowerShell/Windows Terminal에서 `cd C:\STAEM_MAKER` 후 `claude` 실행. VS Code 내장 터미널은 VS Code를 완전히 재시작한 뒤 사용
## 2026-11-24 [GPT]
- 한 일: VS Code 터미널에서 Codex CLI를 시작하는 절차를 안내하기 위해 현재 셸과 OpenAI 공식 문서를 확인했다. Node/npm은 PATH에 있고 codex 명령은 현재 셸에서 인식되지 않았다. 설치·로그인·Codex 실행은 수행하지 않았다.
- 바꾼/만든 파일: WORKLOG.md (이 항목만 FileMode.Append 배타 쓰기로 추가; 다른 담당 shared-docs 잠금 보존)
- 결정한 것: 없음. 게임 코드와 설정 변경 없음.
- 다음 할 일:
  - [ ] VS Code 터미널에서 Codex CLI 설치 후 ChatGPT 계정 로그인 및 프로젝트 폴더 실행
## 2026-11-24 [GPT]
- 한 일: 사용자가 현재 UI를 엑셀처럼 느끼며, 구상을 무작정 나열하기보다 간단하고 편리한 조작과 2.5D 도트게임 분위기를 원한다고 피드백했다. PrototypeHud.cs와 IntegratedOverlay.cs, UIUX/ART 문서를 읽고 상시 툴바 중복·건설 목록/긴 도움말·실험 기능 상시 노출을 확인했다. Kenney Pixel Adventure/Pixel UI Pack 및 Sprout Lands UI의 제작자 자료와 이용 조건을 조사해 추천했다.
- 바꾼/만든 파일: WORKLOG.md (이 항목만 FileMode.Append 배타 쓰기; 다른 담당 shared-docs 잠금 보존). 게임 코드·에셋·정본 문서는 변경하지 않았다.
- 결정한 것: 사용자 방향은 간단하고 편리한 조작 및 픽셀 UI. 특정 에셋·색상·자동 노동 배정·최종 레이아웃은 미채택 제안이다. 에셋 다운로드/구매/도입, Unity 실행 및 실제 플레이 검증은 하지 않았다.
- 다음 할 일:
  - [ ] 선택한 스타일로 지도 중심 HUD 시안을 먼저 비교하고, 건물 선택 시 관련 행동만 표시하는 흐름을 검증
  - [ ] 저장/로드는 게임 메뉴, 새 실험/종족 교체는 개발용 메뉴로 옮기는 UI 개편 검토; 기존 게임 기능을 임의 삭제하지 않음
  - [ ] 채택 에셋 실제 도입 시 ASSET_LICENSES에 출처·라이선스·실제 파일/사용처 기록
- 조사 출처 (2026-11-24): https://kenney.nl/assets/ui-pack-pixel-adventure (CC0), https://kenney.nl/assets/pixel-ui-pack (CC0), https://cupnooble.itch.io/sprout-lands-ui-pack (무료 비상업용 / Premium 상업 이용 허용, 당시 최소 $3.99)
## 2026-11-24 [GPT]
- 한 일: 사용자 직접 지시로 일꾼/일반 전투 유닛의 간접 명령 중심 조작을 재확인하고 SOURCE-005에 원문을 보존했다. 기존 GDD 3장 군사 명령도 이미 자율 수행 방향이며, 현재 프로토타입의 일꾼 선택/우클릭 명령 중심 흐름과 구분했다.
- 바꾼/만든 파일: docs/33_간접명령과_상태UI_SOURCE-005.txt, WORKLOG.md (이 항목만 배타 Append). shared-docs 및 simulation-core의 GPT-integrated-v2 잠금은 보존했다. 기존 정본과 게임 코드는 수정하지 않았다.
- 결정한 것 (사용자 확정): 주요 선택지는 화면 UI에 깔끔하게 제공. 건물 종류 선택→위치 지정→일꾼 자동 건설. 전투 명령은 구역 점령(어택땅)·진지 방어·휴식 등이며 명령 후 자동 수행. 각 전투 유닛 클릭으로 체력·식량 수치·유지비 조회 및 자원을 투입한 업그레이드 가능.
- 미정/경계: 일꾼 배정 우선순위·부족/차단 시 처리, 점령 판정·방어 추격 범위·휴식 효과·자동 후퇴·개별 식량 수치의 의미/국가 재고와 관계·업그레이드 비용/효과/시간은 미정이다. 기존 종족별 건설 예외와 선택적 주인공 직접 활동을 이번 지시로 일괄 삭제하지 않는다. 실제 UI 배치/스타일 채택과 구현·자동 검사·Unity/Windows 플레이는 수행하지 않았다.
- 다음 할 일:
  - [ ] shared-docs 담당 인계 후 SOURCE-005를 근거로 04/06/09/27 및 구현 상태 문서에 통합 (기존 직접 조작 프로토타입은 구현 이력으로 명확히 구분)
  - [ ] UI에 건설/작전의 간결한 진입점을 두고, 배치 명령에서 자동 건설 작업으로 이어지는 기본 흐름 구현
  - [ ] 전투 명령의 자율 수행 및 유닛 상태 카드/자원 소비 업그레이드를 단계별 구현·검증
## 2026-11-24 [GPT]
- 한 일: 사용자 협업 방식 지시를 기록했다. 사용자 원문: "그리고 내가 특정 기능 구현을 지시했는데 잘모르는게 있으면 나한테 한번에 직접 물어봐"
- 바꾼/만든 파일: WORKLOG.md (이 항목만 FileMode.Append 배타 쓰기로 추가). 기존 문서·코드·다른 담당 잠금 변경 없음.
- 결정한 것 (사용자 직접 지시): 특정 기능 구현에 필요한 사용자 의도·게임 규칙·조작 방식이 불명확하면 관련 질문을 모아 한 번에 직접 확인한다. 이미 문서에 확정된 사항은 먼저 확인하고 재질문하지 않는다. 미정인 게임 규칙을 AI가 임의 확정하지 않는다. 답변이 필요한 구현은 보류하고 무관한 작업만 진행한다. 질문에는 필요한 경우 선택지와 추천 이유를 간결하게 제공한다.
- 다음 할 일:
  - [ ] 다음 기능 구현 전에 기존 정본/최신 사용자 지시에서 해소되지 않은 핵심 질문을 정리해 일괄 확인
## 2026-11-24 [GPT]
- 한 일: 사용자 요청에 따라 04 GDD·06 결정 기록·31 SOURCE-004·33 SOURCE-005와 최신 대화를 확인해 요구 게임 시스템을 대략 설명했다. 실시간 국가 운영, 종족별 차이, UI 기반 간접 명령, 생산/인구/유지, 자율 전투 및 유닛 상태/업그레이드, 연구/장관, 외교/무역/투자, 선택적 주인공 활동, 승패 방향을 묶어 요약했다.
- 바꾼/만든 파일: WORKLOG.md (이 항목만 배타 Append). 코드·기획 정본 변경, 설치, Unity/Windows 실행 없음.
- 결정한 것: 새 결정 없음. 미정 세부 규칙 및 예시 수치를 확정하거나 현재 구현 완료로 설명하지 않는다. 제3/4종족 예시는 기존 드루이드/저그를 대체하지 않는다.
- 다음 할 일:
  - [ ] 다음 기능 구현 전 사용자 요구 요약을 기준으로 미정 질문을 한 번에 확인하고, 합의된 범위만 구현
## 2026-11-24 [GPT]
- 한 일: SOURCE-004 V2 통합 실험을 구현했다. 기존 인간·엘프·드루이드·저그/8지도자를 유지하고 Claude CORE-CONTROL의 경로·채집·건설·조작·최적화 변경을 보존해 도시 식량/노동 → 실제 협상/거래 → 기업 주식 매매/원인 뉴스에 연결했다. (INTEGRATED-V2-20261123, 11월 23일 시작·24일 재개)
  저장/로드·집결·진행 중 작업/투자/난수 복원을 구현했고, 라이브 JSON 왕복에서 발견한 double 마지막 비트 차이를 저장 컨테이너 2의 정확한 수치 보존으로 수정했다. UI 저장/불러오기 교체 후 세계 전체 일치·Bootstrap 1개를 확인했다.
  Core 57/57(Claude 조작 15 포함), EditMode 14/14, PlayMode 2/2, 최종 Unity 컴파일/Windows Build와 10초 플레이어 초기화 통과. 라이브 콘솔 오류 0건(기존 Input Manager 폐기 예정 경고 1건), 1280×720 도시/정치/시장 화면 확인. 사람의 조작감/재미/대규모 성능은 미검증이다.
- 바꾼/만든 파일:
  - game\Assets\Game\Core\Sim\WorldDefinitions.cs, IntegratedWorld.cs, CitySnapshot.cs, WorldSnapshot.cs (신규), GameSimulation.cs·SimEntities.cs·WorkerBehavior.cs·SimClock.cs (기존 Claude 기반에 연결)
  - game\Assets\Game\Presentation\IntegratedOverlay.cs·IntegratedPersistence.cs·IntegratedSession.cs (신규), PrototypeBootstrap.cs·PrototypeHud.cs·PrototypeMapView.cs·SpriteFactory.cs·GameText.cs·PlayerInputController.cs, Resources\PrototypeConfig.json·IntegratedWorld.json 및 신규 .meta
  - tests\Core\WorldTests.cs, game\Assets\Game\Tests\EditMode\IntegratedWorldTests.cs, PlayMode\IntegratedUiTests.cs·LivingNation.PlayModeTests.asmdef, tools\test-core.ps1·unity-prototype.ps1. Claude의 ControlTests/SimulationBench·도구 변경은 보존했다.
  - docs\31_통합시스템확장_SOURCE-004.txt (사용자 파일과 SHA-256 동일), docs\32_통합경제외교시장_PROTO-003.md, docs\03~07·09·10·12·13·19·27·ASSET_LICENSES.md, AGENTS.md·CLAUDE.md·README.md·game\README.md, coordination\tasks\INTEGRATED-V2-20261123.md
  - docs\_archive\INTEGRATED-V2-20261123\ (작업/병합/재개 전 사본). 이전 WORKLOG 11,289바이트 접두부 보존 확인. 이번 항목만 끝에 추가.
  - 검증 증거: artifacts\unity\integrated-live-20261124\ (실제 명령 시나리오·Core 출력·디스크 왕복·UI 로드·화면·콘솔·부하·Player 로그), 20261124-213546-968ecbba-EditMode, 20261124-214130-a9bfc429-PlayMode, 20261124-214214-eb82f54c-Build. 실행 파일은 builds\windows\LivingNationPrototype.exe. saves\integrated-v1.json은 실험 플레이 저장이며 Git 제외.
- 결정한 것: 사용자 응답 `기존 특성 유지 + 새 경제 특성 추가`, `Claude 현재 작업까지, 나머지 GPT 진행`을 반영했다. 사각 논리 격자는 기존 사용자 확정을 따른다. 수치/배속·임시 인물/기업·픽셀 그림·8개 별도 도시 지도는 실험이며 본편 지리/밸런스/캐릭터 보너스 확정이 아니다. 신규 외부 패키지/에셋·LLM·Steam 연동은 없다. AI 문구/절차 그림의 실제 사용처를 장부에 기록했다.
  같은 시드/명령/틱과 저장 왕복 재현은 관련 검사로 확인했다. 작은 8도시·24일꾼 30분 Core만 측정해 평균 약 0.0063ms/틱·p95 0.0124ms(최대 3.857ms)를 기록했으며 화면/대규모 전투 성능으로 일반화하지 않는다.
  검토한 Claude 기반과 GPT 통합·공유 기록을 로컬 복구 단위로 보존한다. 캐시/도구 바이너리/빌드/사용자 저장은 제외, 원격 푸시 없음. 정확한 최신 커밋은 git log로 확인한다. 사용한 GPT 소유 잠금만 해제한다.
- 다음 할 일:
  - [ ] (사람) 실행 파일에서 선택→논밭/축사 건설→배정/회수→협상 수락/거절→매수/매도→저장/복원, 작은 창/배율/포커스·조작감을 평가한다.
  - [ ] 시민 인구·행복/기아 회복·유지비·철거 시 노동 해제·종족별 정식 콘텐츠를 사용자와 순차 설계하고 저장 이전 fixture를 만든다.
  - [ ] 공유 지리/물류·작은 전투를 먼저 검증한 뒤 연구·장관·고급 유닛/지도자 AI·혼인/승패로 확장한다.
  - [ ] 기업 지표를 실물 판매/현금흐름으로 확장할 때 중복 지급·시장 악용·상태별 외교 파급을 검증한다. Input System 전환·출시 저장 경로/Steam Cloud는 별도 검증한다.