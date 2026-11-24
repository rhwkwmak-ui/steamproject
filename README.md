# 살아있는 국가 — Steam PC 게임 개발

아기자기한 판타지 2.5D 픽셀 아트 국가 운영 게임. 실시간 건설·경제·전쟁을 장관과 유닛에 지시하고 선택적으로 주인공을 성장시킨다. 한 판 목표 3~6시간이며 세부 규칙은 사용자와 결정한다.

## 시작

작업 루트는 C:\STAEM_MAKER. GPT와 Claude 모두 [AGENTS](AGENTS.md) → [WORKLOG](WORKLOG.md) → [현재 상태](docs/19_현재상태.md)를 먼저 읽는다. 공유 문서는 번호별 docs가 정본이다. 기존 WORKLOG는 수정하지 않고 끝에 추가한다.

- [기획](GAME_DESIGN.md), [구조](ARCHITECTURE.md), [시스템](SYSTEMS.md), [로드맵](DEVELOPMENT_ROADMAP.md), [결정](TECHNICAL_DECISIONS.md)
- [UI](UI_UX_GUIDE.md), [미술·음향](ART_STYLE_GUIDE.md), [변경 기록](CHANGELOG.md), [출처·AI 사용](docs/ASSET_LICENSES.md)
- [Unity 설치·CLI·검증 절차](docs/26_Unity_환경과_자동화_ENV-000.md), [실험 장면 실행](game/README.md), [도시·외교·시장 통합 범위](docs/32_통합경제외교시장_PROTO-003.md)

## 재현

Unity Editor **6000.6.10f1**, C#. 기존 프로젝트는 game 폴더다. 새 프로젝트로 덮어쓰지 않는다.

```powershell
& .\tools\inspect-unity.ps1
& .\tools\install-unity-cli.ps1
& .\tools\test-core.ps1
& .\tools\unity-check.ps1 -Action Compile
& .\tools\unity-check.ps1 -Action EditMode
& .\tools\unity-check.ps1 -Action PlayMode
& .\tools\unity-check.ps1 -Action Build
```

각 Unity 검증은 실행별 artifacts/unity 폴더에 로그·결과를 남긴다. 실제 통과 여부는 상태 문서와 결과 파일로 확인한다. 자동 검사 통과가 사람의 조작·시각 평가를 대신하지 않는다. Git 작성자·원격·첫 커밋 상태도 현재 상태에서 확인한다.
