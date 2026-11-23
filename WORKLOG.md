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
