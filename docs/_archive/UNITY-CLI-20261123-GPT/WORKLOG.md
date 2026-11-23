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
