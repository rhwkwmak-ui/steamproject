# Unity 프로토타입 — 실행과 검사

- 기준: 사용자 선택 **6000.6.10f1**, C#, Windows x64·Mono. 실제 최신 결과는 [현재 상태](../docs/19_현재상태.md).
- 내용: 32×20 임시 평면 격자·한 칸/L자 도형 배치·카메라·선택·취소·UI Toolkit. 본편 지도/미술/수치를 확정한 것이 아니다.
- 인구·경제·시간·유닛·저장·전투는 아직 없다. 사용자 게임 비전은 [GDD](../docs/04_게임전체기획_GDD-000.md)를 따른다.

## 열기

Unity Hub에서 이 game 폴더를 기존 프로젝트로 추가한다. 새 프로젝트로 덮어쓰지 않는다. Editor 로그인/라이선스는 본인 계정에서 관리한다. 이번 확인에서 설치·로그인·활성 라이선스·약관 동의 상태가 확인됐다. 다른 PC는 별도 준비가 필요하다.

상위 C:\STAEM_MAKER에서 `& .\tools\unity-prototype.ps1 -Action Open`을 실행하거나 Hub로 연다. Unity 메뉴 Living Nation → Open Prototype, 또는 Assets/Game/Scenes/Prototype.unity를 연 뒤 Play를 누른다.

- 위 버튼으로 도형 선택 → 지도 미리보기 → 왼쪽 클릭으로 배치.
- Esc/지도 우클릭/취소 버튼은 미확정 배치를 취소한다.
- 도구가 없을 때 건물을 클릭해 선택한다.
- WASD 이동, 휠 줌, 가운데 드래그 이동. UI 위 입력과 포커스 복구는 사람의 실제 조작 검사가 남아 있다.

## 자동 검증과 Windows 빌드

```powershell
& .\tools\inspect-unity.ps1
& .\tools\test-core.ps1
& .\tools\unity-check.ps1 -Action Compile
& .\tools\unity-check.ps1 -Action EditMode
& .\tools\unity-check.ps1 -Action PlayMode
& .\tools\unity-check.ps1 -Action Build
```

같은 game에 에디터가 열려 있으면 배치 도구가 중복 점유를 막는다. 에디터를 정상 종료하거나 [CLI 라이브 연결 절차](../docs/26_Unity_환경과_자동화_ENV-000.md)를 따른다. 각 실행의 artifacts/unity 하위에 로그·summary.json·테스트 XML이 있다. 실행하지 않은 검사와 사람 평가를 완료로 바꾸지 않는다.

Windows 결과는 상위 builds/windows/LivingNationPrototype.exe다. 개발 빌드이며 Steam 출시 빌드가 아니다. 빌드 생성·초기화·실제 조작·성능은 별도로 확인한다.

## 구조와 다음 작업

- Assets/Game/Core: 엔진 비의존 정의·정확한 격자 점유·배치/취소.
- Presentation: 카메라/화면 변환·도형·UI. Resources: 임시 JSON·테마.
- Editor: 장면 검증/열기·Windows 빌드. Tests/EditMode와 PlayMode: Unity 통합 검사.
- 상위 tests/Core: C# 독립 실행 배치 검사 10개. Unity 검사를 대신하지 않는다.

실제 Editor가 생성한 설정과 패키지 잠금을 관리한다. 현재 Built-in 렌더링과 UI Toolkit을 사용하며 Input System/URP 전환은 다음 단계의 검증 대상이다. OS 폰트 조회로 한국어를 표시하고 폰트 파일은 포함하지 않는다. 정식 아트 에셋/음원은 없다.

다음은 [PLAN](../docs/07_개발로드맵_PLAN-000.md) 2단계 유닛 생성/선택/이동·기초 경로·단일 시계·최소 저장이다. 기존 경제 실험은 3단계로 연결한다.

## 수정 이력

2026-11-23 [GPT]: SOURCE-002와 설치 버전 선택을 반영해 미설치 당시 안내를 갱신했다. 변경 전 문서는 docs/_archive/UNITY-CLI-20261123-GPT/game/README.md에 보존했다.
