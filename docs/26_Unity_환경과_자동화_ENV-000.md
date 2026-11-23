# 26. Unity 개발 환경과 자동화 — ENV-000

- 버전: 0.1 / 기준일: 2026-11-23 / 작업: UNITY-CLI-20261123-GPT
- 사용자 원문: [SOURCE-002](25_Unity_CLI_개발지침_SOURCE-002.txt). 최신 결과: [현재 상태](19_현재상태.md).

## 실제 환경

Windows OS 빌드 10.0.26200.0, 64비트 프로세스에서 파일·명령 실행이 가능하다. Unity Hub 4.0.1 설치/실행과 Editor 6000.6.10f1 파일을 확인했다. 사용자 선택으로 초기 6000.3.29f1 핀을 **6000.6.10f1로 갱신**했다. 에디터 경로는 C:\Program Files\Unity\Hub\Editor\6000.6.10f1\Editor\Unity.exe다.

Hub가 기록한 사용자 CLI 경로는 실제 파일이 없고, WindowsApps 내부 CLI는 실행 권한 오류가 났다. 공식 CDN의 독립 CLI **1.0.1**을 tools/unity-cli/bin/unity.exe에 설치했다. 공식 manifest SHA-256 일치와 Unity Technologies SF의 유효한 Windows 서명을 확인했다. 전역 PATH·에이전트 설정을 바꾸지 않는다. tools/install-unity-cli.ps1이 같은 버전과 서명을 검사해 재현한다. 공급사 바이너리와 다운로드는 Git 제외이며 CLI를 게임 배포물에 넣지 않는다.

CLI --help, editors -i --json, pipeline 도움말/설치/목록 명령을 실제 실행했다. 로그인과 활성 라이선스를 확인했으며 최신 진단에서는 에디터 약관 동의 상태도 true다. 계정·약관 동의/라이선스 활성화 명령은 이 작업에서 대신 실행하지 않았다. 진단 파일은 계정 ID·토큰·라이선스 일련번호를 기록하지 않는다.

## 프로젝트와 패키지

기존 game을 재사용했다. Core(엔진 비의존)·Presentation·Editor를 분리하고 Tests/EditMode·PlayMode 어셈블리를 추가했다. Editor가 실제 패키지 해석과 ProjectSettings/패키지 잠금 파일을 생성했다. 라이브러리/캐시는 Git 제외, Assets/.meta·Packages/manifest.json·packages-lock.json·검토한 ProjectSettings는 원본 관리 대상이다.

- com.unity.pipeline 1.0.1: 실제 CLI 설치 후 Editor가 해석했다.
- com.unity.test-framework 1.8.0: 설치된 에디터의 내장 package.json에서 버전을 확인해 선언했다.
- UI Toolkit은 내장 모듈을 사용한다. 현재 Input System 패키지는 아직 추가하지 않았다. 다음 조작 단계에서 공식 6000.6 호환 **1.20.1**과 Input Actions/UI 경로를 함께 적용·검증한다. 패키지를 설치했다는 주장과 계획을 구분한다.
- 렌더링은 기존 Built-in 도형 골격을 유지한다. URP/HDRP는 설치되지 않았다. 2D 스프라이트+3D 공간의 첫 미술 비교에서 URP의 3D Renderer와 정렬/가림/그림자를 검증한 뒤 전환 범위를 정한다. 2D 전용 Renderer와 3D 혼합을 검증 없이 동일하다고 보지 않는다. 최종 투영은 미정이다.

## 실행 절차

C:\STAEM_MAKER에서 실행한다. 각 에디터 작업은 같은 프로젝트에 하나씩 실행한다. 다른 AI/사람이 연 에디터를 종료하거나 공유 작업을 덮어쓰지 않는다.

```powershell
& .\tools\inspect-unity.ps1
& .\tools\install-unity-cli.ps1
& .\tools\unity-cli.ps1 --version
& .\tools\unity-cli.ps1 editors -i --json
& .\tools\test-core.ps1
& .\tools\unity-check.ps1 -Action Compile
& .\tools\unity-check.ps1 -Action EditMode
& .\tools\unity-check.ps1 -Action PlayMode
& .\tools\unity-check.ps1 -Action Build
```

unity-check는 공식 Editor 배치 진입점을 사용한다. Compile/Build는 -batchmode -quit -executeMethod, 테스트는 -runTests -testPlatform -testResults이며 테스트 완료 전 -quit을 함께 넣지 않는다. Compile은 실제 C# 컴파일 후 장면의 Bootstrap/설정 파일을 검사하는 자체 진입점의 완료 표식을 확인한다. 테스트는 종료 코드와 NUnit XML의 실행 수·성공 수를 함께 확인하며 0개·건너뜀을 통과로 보지 않는다. Build는 해당 실행 로그·플레이어 존재와 이번 BuildReport의 성공 영수증을 확인한다. 증분 빌드에서 재사용한 엔진 EXE의 파일 날짜만으로 실패를 판단하지 않는다. 컴파일은 그래픽 없는 모드, PlayMode는 그래픽 경로를 사용한다.

각 실행은 artifacts/unity/시각-고유ID-작업/에 Editor.log·summary.json과 해당 results.xml을 남긴다. 이전 성공 파일을 재사용하지 않는다. 시간 제한 시 이 도구가 생성한 프로세스만 종료한다. 실패 로그와 이전 결과를 지우지 않는다. 자동 초기화 검사·빌드 성공·실제 사람이 Windows 플레이어를 조작한 결과는 서로 구분한다.

## 실행 중 Editor와 AI 연결

CLI와 Editor 배치 실행은 다른 도구다. Pipeline은 실행 중 Editor의 로컬 명령 서버를 제공한다. 현재 프로젝트 설치 명령을 실제 성공시켰다.

```powershell
& .\tools\unity-cli.ps1 pipeline install --project-path 'C:\STAEM_MAKER\game' --version 1.0.1 --non-interactive
& .\tools\unity-prototype.ps1 -Action Open
& .\tools\unity-cli.ps1 pipeline editors --json
& .\tools\unity-cli.ps1 command --project-path 'C:\STAEM_MAKER\game' --limit 20 --json
```

그 다음 반환된 명령 목록과 매개변수 또는 실제 --help를 읽고 조작한다. CLI 도움말에는 editor.playmode start가 예시로 있지만, 프로젝트 연결 뒤 반환 스키마를 우선한다. 연결 경로를 항상 명시해 다른 튜토리얼/다른 프로젝트에 명령을 보내지 않는다. 임의 HTTP 포트·명령 이름을 만들어 호출하지 않는다. Pipeline 서버는 개발용 로컬 접근으로 한정하고 외부 네트워크에 공개하지 않는다.

Codex/Claude는 같은 tools 진입점과 공유 원칙을 읽어 실행할 수 있다. 선택적인 unity setup/skill install은 사용자 전역 설정을 바꾸므로 이번에 자동 설치하지 않았다. 이 파일이 다른 AI 대화에 메시지를 전송한 것은 아니다.

## 검증과 Git

컴파일·Unity 검사·빌드별 현재 결과와 문제는 [STATE](19_현재상태.md), 검사 범위는 [TEST](12_테스트계획.md)를 따른다. 코드 생성만으로 실행 성공을 보고하지 않는다. 사람 검사는 UI 클릭 누수·줌 좌표·포커스 복구·한국어·배율·가독성과 재미를 기록한다.

로컬 Git main이 있고 사용자가 제공한 작성자 정보를 이 저장소에만 설정했다. 원격/푸시는 없으며 첫 커밋 결과는 STATE/WORKLOG를 따른다. 임의 이름·메일을 만들지 않는다. 변경 전 사본은 docs/_archive/UNITY-CLI-20261123-GPT에 보존했다. git-index 잠금 아래 확인한 프로젝트 원본을 검토해 복구 커밋을 만든다. 다른 AI 변경을 add .로 섞지 않는다.

## 공식 근거 — 2026-11-23 확인

- [Unity CLI 설치·사용](https://docs.unity.com/en-us/unity-cli/use-unity-cli): 독립 CLI와 설치 위치, Editor 관리.
- [CLI 명령 안내](https://docs.unity.com/en-us/unity-cli/reference/editor-project-commands): Editor·프로젝트·테스트·명령 발견.
- [Pipeline 설치](https://docs.unity.com/en-us/unity-cli/unity-pipeline/unity-pipeline-package): Unity 6 이상, 프로젝트 연결과 서버 확인.
- [Editor 배치 실행](https://docs.unity.com/en-us/engine/6000.6/manual/unity-editor/command-line-arguments): 프로젝트·로그·실행 메서드.
- [Input System 6000.6](https://docs.unity.com/en-us/engine/6000.6/manual/packages-list/packages-all/pack-safe/com-unity-inputsystem): 1.20.1 호환 버전.

## 수정 이력

2026-11-23 [GPT]: 기존 프로젝트를 보존하며 새 CLI 환경 지침을 통합했다. 상태와 검증 증거는 완료 시 STATE/WORKLOG에서 갱신한다.

## 이번에 확인한 라이브 연결

전용 Editor에서 경로를 지정해 명령 스키마를 조회한 뒤 scene open → editor.playmode start → capture game_view → console get → editor.playmode stop → editor quit을 실제 실행했다. Pipeline 1.0.1과 127.0.0.1 연결을 확인했다. artifacts/unity/live-editor에 스키마·캡처·오류 조회 증거를 남겼다. 캡처에서 초기 버튼 대비 문제를 발견해 공통 ActionButton의 글자색을 수정했다. 최종 화면/빌드 증거는 STATE를 따른다. 다른 사람이 연 튜토리얼 프로젝트는 조작/종료하지 않았다.