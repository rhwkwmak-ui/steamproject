# Unity 프로토타입 — 실행과 검사

- 기준: 사용자 선택 **6000.6.10f1**, C#, Windows x64·Mono. 실제 최신 결과는 [현재 상태](../docs/19_현재상태.md).
- 내용: 32×32 사각 논리 격자·아이소메트릭 픽셀 실험, 일꾼/채집/건설, 4종족/8지도자 도시·식량·실제 거래·국제 주식시장·안전 저장/복원.
- 기초 전투·본편 시민/행복/유지비·장관·연구·혼인·승패·Steam은 후속 범위다. 사용자 게임 비전은 [GDD](../docs/04_게임전체기획_GDD-000.md)를 따른다.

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

## 1차 플레이 프로토타입 (2026-11-23 [Claude]) — 현재 기준

위 "내용"·"열기" 절의 도형 배치 설명은 이전 M1 기준이다. 지금 장면은 **1차 플레이 프로토타입**이다. 구조·조작·테스트·미구현 목록은 [30 PROTO-002](../docs/30_1차프로토타입_PROTO-002.md)가 정본이다.

- 32×32 **사각 격자** 맵(사용자 확정)을 2:1 아이소메트릭 임시 픽셀 스프라이트로 표시.
- 마을회관·일꾼 3명으로 시작 → 선택·이동 → 나무/돌 채집·운반 → 집/창고 건설 → 인구·저장 한도 증가 → 일꾼 생산. 정지·1/2/4배속.
- 게임 규칙은 `Assets/Game/Core/Sim`(엔진 비참조), 수치·맵은 `Resources/PrototypeConfig.json`.
- 조작: 좌클릭/드래그 선택, 우클릭 이동·채집·건설, Z 집, X 창고, T 일꾼, Del 제거, Space 정지, 1·2·3 배속, WASD·휠 카메라.
- ⚠️ 작성 세션에서 Unity 컴파일·테스트·플레이를 실행하지 못했다. 위 "자동 검증" 명령을 먼저 실행한다. `test-core.ps1`은 이제 배치 테스트와 시뮬레이션 테스트(tests/Core/SimulationTests.cs)를 각각 빌드·실행한다.


## 통합 버전 조작

논밭(C)·돼지 농장(V)을 건설하고 완공된 건물을 선택해 상단 배정 +1로 실제 여분 일꾼을 투입한다. 정치 · 국제경제에서 지도자/협상·시장·정세를 사용한다. 매매는 수량 입력 후 검토/확인한다. 저장/불러오기와 8인 새 실험 선택이 있다. 엘프는 마법 자동 운영이다. Space 정지, 1/2/3 키는 1/2/5배속이다. [통합 실험 상세](../docs/32_통합경제외교시장_PROTO-003.md)와 [Claude 조작 안내](../docs/30_1차프로토타입_PROTO-002.md)를 참고한다.

2026-11-24 [GPT] 수정 이력: 통합 기능과 현재 조작/한계로 초기 안내를 갱신했다. 오래된 실행 증거 대신 STATE를 따른다.
