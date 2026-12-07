# OPEN_SOURCE_DEPENDENCIES — 외부 패키지·도구 장부

- 버전 1.0 · 날짜 2026-11-23 · 최초 작성 Claude
- 목적: 프로젝트에 **실제로 들어와 있는** 외부 패키지·도구의 이름, 출처, 고정 버전, 라이선스, 도입 이유, 사용 위치, 제거 방법을 한곳에서 관리한다.
- 검토·후보 평가는 [29 OSS-000](29_오픈소스검토_OSS-000.md). 게임 에셋(그림·음악·폰트)과 AI 콘텐츠는 [ASSET_LICENSES](ASSET_LICENSES.md).
- 규칙: 새 패키지를 추가·제거·버전 변경할 때 같은 작업 안에서 이 표를 갱신하고, 검증 증거(artifacts 경로)를 WORKLOG에 남긴다. 기능이 겹치는 패키지는 추가 전에 기존 항목과 비교한다.

## 1. 사용 중 (2026-11-23 packages-lock.json 기준)

### 직접 선언 (game/Packages/manifest.json)

| 이름 | 출처 | 버전(고정) | 라이선스 | 도입 이유 | 사용 위치 | 제거 방법 |
|---|---|---|---|---|---|---|
| com.unity.pipeline | Unity Registry | 1.0.1 | Unity 패키지 약관 (원문 확인 필요) | AI/CLI가 실행 중 Editor를 로컬 HTTP로 조작(장면·Play·캡처·콘솔) | Editor 전용. 게임 코드 참조 없음 | `unity pipeline` 제거 명령 또는 manifest에서 삭제 → Compile 재검증 |
| com.unity.test-framework | 내장(builtin) | 1.8.0 | Unity | EditMode/PlayMode 자동 테스트 | `Assets/Game/Tests/**` | 테스트 어셈블리 제거 후 manifest에서 삭제 (권장하지 않음) |
| com.unity.modules.jsonserialize / ui / uielements | 내장 모듈 | 1.0.0 | Unity | JSON 설정, UI Toolkit | Presentation | 해당 기능 제거 시 |

### 전이 의존성 (직접 선언 안 함 — 이 패키지들에 기대는 코드를 쓰지 말 것)

| 이름 | 버전 | 끌어온 패키지 | 메모 |
|---|---|---|---|
| com.unity.nuget.newtonsoft-json | 3.2.2 | pipeline 추정 | 저장 시스템에 쓰려면 manifest에 명시 선언 후 이 표 1번 섹션으로 이동 |
| com.unity.nuget.mono-cecil | 1.11.6 | pipeline/test 추정 | 게임 코드 사용 금지 |
| com.unity.ext.nunit | 2.1.0 | test-framework | 테스트 전용 |

### 개발 도구 (게임 배포물에 포함하지 않음)

| 이름 | 위치 | 버전 | 라이선스 | 메모 |
|---|---|---|---|---|
| Unity CLI | `tools/unity-cli/bin/unity.exe` | 1.0.1 | Unity | 공식 CDN, 서명·SHA-256 확인(26 ENV). Git 제외. 재설치: `tools/install-unity-cli.ps1` |

## 2. 도입 예정 (아직 설치 안 됨)

| 이름 | 예정 시점 | 고정할 버전/참조 | 라이선스 | 근거 |
|---|---|---|---|---|
| com.unity.inputsystem | 2단계 | 1.20.1 | Unity | 26 ENV, 29 OSS-000 |
| UnityHFSM | 3단계(조건부) | `https://github.com/Inspiaaa/UnityHFSM.git#v2.3.0` | MIT | 29 OSS-000 C항 |
| UniTask | 저장 단계(조건부) | `https://github.com/Cysharp/UniTask.git?path=src/UniTask/Assets/Plugins/UniTask#2.5.11` | MIT | 29 OSS-000 E항 |
| Steamworks.NET | 4단계 | `https://github.com/rlabrecque/Steamworks.NET.git?path=/com.rlabrecque.steamworks.net#<도입 시 최신 태그>` | MIT | 29 OSS-000 F항 |

## 3. 검토 후 도입하지 않기로 한 것

| 이름 | 이유 (상세: 29 OSS-000) |
|---|---|
| CoplayDev/unity-mcp | 공식 CLI+Pipeline과 기능 중복, Python/uv 추가 의존 |
| IvanMurzak/Unity-MCP | 기능 중복, 기본 흐름이 외부 클라우드 엔드포인트 사용 |
| Unity-Technologies/2d-extras (GitHub) | 개발 중단·읽기 전용. 필요 시 공식 com.unity.2d.tilemap.extras 사용 |
| Syomus/ProceduralToolkit | 메시 생성 중심, 필요한 기능(노이즈) 대비 과한 의존 |
| DOTS(Entities) 전환 | 구조 전면 교체급. 측정 후 Jobs/Burst만 국소 검토 |
| Chilly5/OpenEmpires | 라이브러리가 아닌 참고 프로젝트. 코드 복사 없음 |
| roy-t/AStar (RoyT.AStar) | MIT, .NET Standard 2.0. 우리 규칙(대각 모서리 금지·다중 목표·연결 영역 사전 차단)과 맞지 않고, 자체 A*가 측정상 병목이 아님 (29 OSS-000 8장) |
| BlueRaja/High-Speed-Priority-Queue-for-C-Sharp | MIT, 5.1.0 이후 갱신 없음(2021). 자체 이진 힙으로 충분 (29 OSS-000 8장) |
| NativeFlowField 등 flow field 구현 | DOTS/GPU 기반이라 Core 엔진 비참조 원칙과 충돌, 라이선스 원문 미확인. 같은 목적지 대규모 이동이 실제 병목이 될 때 재검토 |

## 수정 이력

2026-11-23 [Claude]: 최초 작성. packages-lock.json·26 ENV를 근거로 현재 의존성 기록, 후보는 29 OSS-000 연결. 실제 패키지 변경 없음.
2026-11-23 [Claude]: 경로탐색·우선순위 큐 오픈소스 3종을 검토 후 미도입 목록에 추가(CORE-CONTROL-20261123-Claude). 패키지 변경 없음.

## 2026-11-25 URP 실제 도입 보완 — R03/R05

현재 manifest/lock 및 설치 패키지 메타데이터에서 `com.unity.render-pipelines.universal` **17.6.0**을 확인했다. Claude R03 도입 결과를 사용자 최신 기술 선택 위임(D-020)에 따라 유지·활용한다. 새 엔진/카메라 패키지는 R05에서 추가하지 않았다.

| 이름 | 출처 URL | 라이선스·표기 | 실제 사용/유지 이유 | 제거 영향 |
|---|---|---|---|---|
| Unity Universal Render Pipeline 17.6.0 | [Unity 공식 안내](https://docs.unity.com/en-us/engine/6000.5/manual/packages-list/packages-all/pack-core/com-unity-render-pipelines-universal), [제작자 소스](https://github.com/Unity-Technologies/Graphics/tree/master/Packages/com.unity.render-pipelines.universal) | 설치본 LICENSE.md: Unity Companion License. [라이선스 원문](https://unity.com/legal/licenses/unity-companion-license). 표기: com.unity.render-pipelines.universal copyright © 2020 Unity Technologies ApS. 패키지의 라이선스/제3자 고지는 배포물에서 보존 | Rendering/DioramaPipeline·Renderer, 3D 조명·스프라이트 셰이더·Volume. 두 시점에서 사용 | manifest 삭제만으로 끝나지 않으며 Graphics/Quality·셰이더·후처리·asmdef와 화면/빌드 회귀 검토 필요 |

해석된 의존 패키지 목록/버전과 AI 렌더링 콘텐츠는 [ASSET_LICENSES의 R03 절](ASSET_LICENSES.md)에 보존했다. 버전 근거는 로컬 lock/메타데이터이며 위 웹 페이지가 Unity 6000.6.10f1에서 이 버전을 테스트했다는 의미는 아니다. 실행 증거는 19/WORKLOG의 해당 작업 기록을 따른다.

2026-11-25 [GPT] 수정 이력: 기존 장부 표는 보존하고 R03 실제 도입과 R05 유지 근거·출처/표기를 추가했다.
