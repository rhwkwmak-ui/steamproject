# Unity 프로토타입 — 설치와 실행

- 상태: M1 소스 작성, Unity import/컴파일/플레이·Windows 빌드 미검증.
- 사용자 확정: Unity + C# (2026-11-23). 에디터는 아직 설치하지 않았다고 사용자 확인.
- 기술 기준: Unity 6.3 LTS **6000.3.29f1**, Windows x64·Mono, 기본 렌더링과 UI Toolkit.
- 본편 규칙이 아닌 임시 실험: 32×20 평면 격자, 한 칸 도형과 L자 도형, 카메라/단축키 설정.

## 1. 먼저 설치

1. [Unity Hub 공식 설치 안내](https://docs.unity.com/en-us/hub/install-hub)에서 Windows용 Hub를 설치하고 본인 계정으로 로그인한다.
2. 본인에게 적용되는 라이선스를 활성화한다. 이 작업에서 계정 로그인이나 라이선스 동의를 대신 수행하지 않았다.
3. Hub에서 **6000.3.29f1**을 설치한다. 목록에 없으면 [해당 버전 공식 릴리스](https://unity.com/releases/editor/whats-new/6000.3.29f1)에서 Hub 설치 경로를 이용한다. [에디터 설치 공식 안내](https://docs.unity.com/en-us/hub/install-editors)
4. Hub의 프로젝트 관리에서 기존 프로젝트를 추가하고 **이 README가 있는 game 폴더**를 선택한다. 상위 기획 폴더를 선택하거나 새 프로젝트로 덮어쓰지 않는다. [Hub 프로젝트 관리 안내](https://docs.unity.com/en-us/hub/projects)
5. 첫 가져오기/패키지 확인이 끝나면 Console의 오류를 먼저 확인한다. 에디터가 생성한 설정·패키지 잠금·필요 메타데이터는 검토 후 원본으로 관리한다.

6000.3.29f1은 공식 릴리스 존재를 확인해 고정한 초기 기술 버전이며 이 프로젝트에서 실행 검증한 버전이라는 의미는 아니다. 필요한 Unity 기능은 아직 최소 내장 모듈만 사용한다. URP·외부 에셋·Input System 패키지는 추가하지 않았다. 입력은 UI Toolkit의 기본 이벤트 경로를 시험하며, 최종 입력 체계를 결정한 것은 아니다.

## 2. 처음 플레이

Unity 메뉴 **Living Nation → Open Prototype** 또는 `Assets/Game/Scenes/Prototype.unity`를 연 뒤 Play를 누른다.

- 위쪽 버튼으로 도형 선택 → 지도에서 필요한 칸 미리보기 → 왼쪽 클릭으로 배치.
- 지도 경계/겹침은 색과 문자로 원인을 표시하는 소스가 있다. 실제 표시와 입력 경계는 아래 검사로 확인해야 한다.
- Esc, 지도 위 우클릭, 취소 버튼으로 미확정 배치 취소.
- 건설 도구가 없을 때 건물을 클릭해 선택 표시.
- WASD 이동, 휠 확대/축소, 가운데 버튼 드래그 이동.
- HUD 위 입력은 세계 입력 영역과 분리했다. 실제 클릭 누수·드래그·키 포커스는 Unity에서 검증 전이다.

도형은 런타임에 기본 흰색 스프라이트로 그리며 정식 미술 에셋이 아니다. 한국어는 Windows 시스템 폰트를 조회하는 초안이며 폰트 파일을 포함하지 않는다. 다른 PC·배율에서 가독성은 검증해야 한다.

인구·식량·생산·자원 비용·유지·저장·전투·주인공은 이번 M1에 없다. 취소 테스트는 배치 상태가 바뀌지 않는다는 검사이며 경제 비용 환급 검사가 아니다.

## 3. 실제 확인할 장면

| 검사 | 기대 결과 | 현재 상태 |
|---|---|---|
| 최초 가져오기·Play | 컴파일 오류 없이 격자와 한국어 UI 표시 | 미실행 |
| UI 위 클릭/휠 | 건물이 생기거나 카메라가 움직이지 않음 | 미실행 |
| L자 footprint | L 내부의 빈칸은 다른 도형에 사용 가능 | 코어 검사 통과, 화면 미검증 |
| 경계·겹침 실패 | 배치 수·점유 상태 무변경 | 코어 검사 통과, 화면 미검증 |
| Esc/버튼 취소 | 미리보기 해제·건물 수 무변경 | 코어 검사 통과, 입력 미검증 |
| 줌/창 크기 변경 | 표시된 칸과 실제 배치가 일치 | 미실행 |
| 드래그 중 포커스 이탈 | 카메라/키/포인터 캡처가 고착되지 않음 | 미실행 |
| 에디터 밖 Windows 실행 | 같은 조작 가능, 한국어 표시·초기화 확인 | 미실행 |

## 4. 재현 가능한 도구

상위 프로젝트 폴더에서 실행한다. 기본 위치 외의 에디터는 `-UnityPath`로 지정한다.

```powershell
# 엔진 밖의 배치 코어 검사. 실제 10개 통과 확인.
& .\tools\test-core.ps1
# 설치한 Unity 에디터 열기
& .\tools\unity-prototype.ps1 -Action Open
# Unity로 Windows 개발 빌드 생성. 설치/라이선스 필요, 아직 미실행.
& .\tools\unity-prototype.ps1 -Action Build
```

빌드 메뉴도 **Living Nation → Build Windows Prototype**에 있다. 예상 출력은 상위 `builds/windows/LivingNationPrototype.exe`, 빌드 로그는 상위 `logs/unity-build.log`다. 현재 플레이어 파일은 생성하지 않았다. 도구가 성공을 보고해도 실행 파일을 직접 플레이한 결과는 별도로 기록한다.

## 5. 구조와 다음 작업

- `Assets/Game/Core`: 엔진 비의존 격자·정의·정확한 점유 검사·배치/취소 상태. `noEngineReferences` 어셈블리.
- `Assets/Game/Presentation`: Unity 카메라·도형·UI Toolkit·입력/논리 좌표 변환.
- `Assets/Game/Resources`: 실험 JSON·기본 UI 테마. 본편 밸런스와 분리.
- `Assets/Game/Editor`: 장면 열기·Windows 빌드 진입점.
- 상위 `tests/Core`: 독립 실행 검사. Unity Test Runner·렌더 검사와 다름.

다음은 설치 후 M1을 실제 검증하고, 실패를 수정한 뒤 [PLAN M2](../docs/07_개발로드맵_PLAN-000.md)의 인구·식량·생산·시간/재고를 연결하는 것이다. 코드 존재만으로 M1 전체를 완료하지 않는다. 전체 기준은 [ARCH](../docs/05_시스템아키텍처_ARCH-000.md)·[PROTO](../docs/08_초기프로토타입_PROTO-001.md)·[UIUX](../docs/09_UIUX_설계.md)를 따른다.