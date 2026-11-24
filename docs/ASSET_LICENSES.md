# ASSET_LICENSES — 외부 출처와 AI 콘텐츠 사용 기록

- 상태: 초기 등록 / 버전: 1.1 / 확인일: 2026-11-23 / 담당: GPT
- 기존 ASSET-001의 역할을 이 파일로 통합한다. [이전 원문](_archive/GPT_20261123/docs/ASSET-001.md)은 보존한다.
- 상태: 후보/프로토타입 사용/권리 검토/배포 승인/폐기를 구별한다. 미확인은 상업 배포 승인으로 쓰지 않는다.

## 1. 외부 에셋·코드와 플랫폼 의존

이번 이관에서 외부 이미지/음원/폰트 파일·서드파티 라이브러리를 새로 다운로드하거나 통합하지 않았다. 현재 Unity 소스가 사용하는 플랫폼 자원과 조건 확인 항목은 다음과 같다.

| ID·사용처 | 출처 URL | 라이선스·확인 상태 | 표기 문구·배포 상태 |
|---|---|---|---|
| DEP-UNITY: 기본 스프라이트/테마 API, game/Assets/Game/Presentation/PrototypeMapView.cs 및 Resources/PrototypeTheme.tss | [Unity Editor Software Terms](https://unity.com/legal/editor-terms-of-service/software) | Unity 제공 구성요소. 공식 약관 페이지 확인, 사용자 적용 라이선스/배포 고지의 구체 적용은 설치/출시 때 확인 필요 | 표기 문구 미확정. 에디터 설치·개발 플레이어 빌드 확인, 정식 배포 승인 아님 |
| DEP-FONT: PrototypeHud.cs의 Malgun Gothic/Arial 등 OS 폰트 조회 | [Unity OS 폰트 조회 API](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Font.CreateDynamicFontFromOSFont.html) | 폰트 파일을 복제/포함하지 않음. 개별 폰트의 재배포 권리를 이 API 문서로 판단하지 않음 | 별도 폰트 파일·크레딧 문구 없음. 실제 PC 표시/배포 조건 확인 대기 |

새 외부 파일을 받으면 아래 필드를 실제 자료로 채운다. 조사 문서의 추천 목록을 설치/허용 완료 목록으로 옮기지 않는다.

| 자산 ID·버전·파일/해시·사용 장면 | 제작자·출처 URL·취득일 | 정확한 라이선스·상업 이용 근거 | 필요한 표기 문구·제약·증빙 위치 | 수정·파생·검토 담당/날짜 | 통합·배포 상태 |
|---|---|---|---|---|---|

추가 패키지/CLI는 아래 SOURCE-002 도입 기록을 따른다. GodotSteam·Steamworks 바인딩·Kenney·외부 음악 등은 설치/사용하지 않았다.

## 2. 게임에 들어간 AI 유래 콘텐츠

| ID·종류 | 생성 도구·날짜·출처 | 실제 파일 | 플레이어가 접하는 위치 | 권리/수정/출시 상태 |
|---|---|---|---|---|
| AI-TEXT-001: M1 UI 문구·도형 이름·안내/상태 메시지 | GPT(Codex), 2026-11-23. 이전 프로젝트 대화, 공개 URL 없음. 정확한 모델/서비스 플랜 미기록 | game/Assets/Game/Presentation/PrototypeHud.cs, PrototypeBootstrap.cs, game/Assets/Game/Resources/PrototypeConfig.json | Prototype.unity의 제목·버튼·조작 안내·선택/배치/취소/실패 안내 | 프로토타입 소스에 포함. 생성 서비스 조건·최종 문구 검토 대기, 정식 배포 승인 아님 |
| AI-VIS-001: 임시 격자·도형의 절차적 표현 | GPT가 작성한 코드, 2026-11-23. 이미지 생성 도구 출력은 없음 | game/Assets/Game/Presentation/PrototypeMapView.cs | M1 지도·건물·미리보기·선택 강조 | AI 코드 보조로 만든 절차적 표현임을 기록. 생성 이미지와 구분하며 출시 설문 분류는 실제 배포 상태로 검토 |

AI 생성 그림 파일·음원 파일·스토리/지도자 대사는 현재 없다. 표는 소스의 사용처를 기록하며 이번 Unity 자동 검사/라이브 화면에도 사용했다. 사람의 전체 조작/다른 PC 표시는 별도 검증이다. 코드 작성 보조 이력은 이관 manifest와 WORKLOG에서 추적한다.

새 AI 그림/음악/텍스트는 도구·모델·플랜·생성일·입력 참조물 출처/권리·원본/수정 파일·실제 장면·수정 이력을 기록한다. 사람이 다듬어도 AI 유래를 지우지 않고, 교체/폐기한 경우 그 상태를 남긴다. 비밀 키나 결제 정보는 저장하지 않는다.

## 3. Steam 확인 근거

2026-11-23 공식 Content Survey를 확인했다. 플레이어가 소비하는 배포 콘텐츠의 사전 생성 AI와 실행 중 생성 AI를 구분하며, 후자는 불법 콘텐츠 생성을 막는 보호 장치 설명도 요구한다. 개발 도구의 일반적인 효율 향상이 이 항목의 초점은 아니라고 안내한다. [Steam 공식 설문 문서](https://partner.steamgames.com/doc/gettingstarted/contentsurvey?language=english)

출시 전 당시 공식 문서/설문을 다시 확인해 실제 배포 파일·상점 표현과 대조한다. AI 사용 기록이나 설문 기재가 권리·심사 통과를 보장하는 것은 아니다. 실시간 생성형 서비스를 채택한 상태가 아니다.

## 수정 이력

2026-11-23 [GPT]: 사용자 지정 경로에 등록부 생성. 이전 프로토타입의 AI UI 텍스트와 절차적 도형 사용처를 등록하고, 외부 도입 파일·플랫폼 자원·AI 콘텐츠를 구분했다.
## SOURCE-002 도입 기록 — 2026-11-23

이 절이 위의 미설치/미실행 당시 상태를 갱신한다. Editor 6000.6.10f1, CLI 1.0.1, 실제 패키지 해석·Unity 실행 검사·Windows 빌드를 진행했다. 최종 검증은 STATE를 따른다. 새 이미지/음원/폰트 파일·지도자 대사는 추가하지 않았다. 기존 AI-TEXT-001·AI-VIS-001은 실제 검사에 사용되며 유래 기록을 유지한다.

| 항목·사용처 | 공식 출처 | 확인한 라이선스와 표기·상태 |
|---|---|---|
| CLI 1.0.1, tools/unity-cli/bin/unity.exe; 개발용만 | [공식 설치 안내](https://docs.unity.com/en-us/unity-cli/use-unity-cli), [공식 CDN manifest](https://public-cdn.cloud.unity3d.com/hub/prod/cli/1.0.1/latest.json) | Unity 제공 실행 도구. SHA-256 C06C2E86941162E8D46957D39A6089162AD52A00023433881B5E9A18EA220D17, 유효 Unity 서명 확인. 별도 공개 소스 라이선스/재배포 허용을 추정하지 않고 Git/게임 배포에서 제외. 별도 표기 문구 미확정 |
| 검토용 공식 install.ps1, tools/downloads; 실행하지 않음 | [공식 스크립트](https://unity.com/install.ps1) | Copyright (c) 2026 Unity Technologies. 별도 허용 라이선스 미명시, 검토용 보관·Git/게임 배포 제외. 전역 PATH/자동 skill 설치를 피하기 위해 직접 실행하지 않음 |
| com.unity.pipeline 1.0.1, Editor 개발 명령 서버 | [Pipeline 문서](https://docs.unity3d.com/Packages/com.unity.pipeline@1.0/manual/index.html), [Unity Terms](https://unity.com/legal/terms-of-service) | LICENSE.md: Unity Terms of Service. com.unity.pipeline copyright © 2026 Unity Technologies. Third Party Notices의 개별 고지 원문 보존. Editor용 패키지의 게임 포함 여부는 별도 대조 |
| com.unity.test-framework 1.8.0, Edit/PlayMode 검사 | [Test Framework 문서](https://docs.unity3d.com/Packages/com.unity.test-framework@1.8/manual/index.html), [Unity Companion License](https://unity.com/legal/licenses/unity-companion-license) | LICENSE.md: Unity Companion License, Unity 의존 프로젝트 조건. Test Framework copyright © 2024 Unity Technologies ApS. 검사 어셈블리는 일반 플레이어에서 제외 |
| com.unity.ext.nunit 2.1.0, 검사 의존 | [공식 레지스트리](https://packages.unity.com/com.unity.ext.nunit), [Unity Package Distribution License](https://unity3d.com/legal/licenses/Unity_Package_Distribution_License) | Unity 패키지는 해당 Distribution License. 포함 NUnit 3.5 MIT: Copyright © 2018 Charlie Poole, Rob Prouse. MIT 고지/허용/면책 전문 보존 필요 |
| com.unity.nuget.mono-cecil 1.11.6, Pipeline 의존 | [패키지 문서](https://docs.unity3d.com/Packages/com.unity.nuget.mono-cecil@1.11/manual/index.html) | Unity 포장 부분 Companion License. Mono.Cecil MIT: Copyright (c) 2008–2015 Jb Evain; 2008–2011 Novell, Inc. 원문 고지 보존 |
| com.unity.nuget.newtonsoft-json 3.2.2, Pipeline 의존 | [패키지 문서](https://docs.unity3d.com/Packages/com.unity.nuget.newtonsoft-json@3.2/manual/index.html) | Unity 포장 부분 Companion License. 내부 각 구성요소의 개별 고지 전문 보존. 전체를 한 라이선스로 단순화하지 않음 |

취득 근거는 실제 packages-lock.json과 해석된 package.json/라이선스다. [원문 고지 manifest](../tools/third-party-notices/manifest.json)에 파일·패키지·버전·SHA-256을 기록하고 LICENSE/Third Party Notices를 원문 그대로 보존했다. 표의 요약은 전체 고지를 대신하지 않는다. 출시 전 실제 플레이어에 포함된 의존성의 고지·상업 사용 조건을 재대조한다. 내장 모듈은 Unity 라이선스와 함께 관리한다.

2026-11-23 [GPT] 수정 이력: 실제 도입된 CLI·Pipeline·테스트 패키지와 전이 의존성을 등록했다. 계정 로그인/라이선스 활성화 명령은 대신 실행하지 않았다. 새 AI 미디어는 없고 UI 콜백 수정은 기존 AI 콘텐츠의 출처를 바꾸지 않는다.
## SOURCE-004 통합 콘텐츠 — 2026-11-24

| ID·종류 | 도구·출처/날짜 | 실제 파일·사용처 | 권리/표기·상태 |
|---|---|---|---|
| AI-TEXT-003: 협상·실패/수락·시장·저장 안내, 임시 지도자/기업/시설 명칭 | GPT(Codex), 2026-11-23~24, 사용자 대화/SOURCE-004 기반. 공개 URL 없음. 정확한 생성 모델/서비스 플랜 미기록 | Core/Sim/IntegratedWorld.cs, Presentation/IntegratedOverlay.cs·IntegratedPersistence.cs·PrototypeBootstrap.cs·GameText.cs, Resources/IntegratedWorld.json·PrototypeConfig.json. Prototype.unity의 정치/시장/도시 화면과 사건 | AI 작성 문구가 개발 플레이어에 포함됨. 필요 표기 문구 미확정, 최종 편집/생성 서비스 조건·출시 설문 대조 대기. 정식 배포 승인 아님 |
| AI-VIS-003: 절차 픽셀 건물·지도자 초상 | GPT(Codex), 같은 날짜. 외부 참조 이미지/다운로드 없음. 기존 Claude의 코드 스프라이트 체계 확장 | Presentation/SpriteFactory.cs의 Structure, IntegratedOverlay.cs의 Portrait. 종족별 성/대표 식량 시설 및 정치 화면의 임시 초상. 런타임 Texture2D 생성·캐시·해제 | 이미지 생성 모델 호출은 없지만 AI 작성 코드가 만든 플레이어 노출 그림으로 유래를 보수적으로 기록. 별도 외부 에셋 라이선스/URL·표기 문구 없음. 최종 미술/서비스 조건 검토 대기 |

기존 Claude의 채집/조작 코드·최적화는 보존했다. 신규 외부 패키지·이미지·음원·폰트·복사 코드는 추가하지 않았다. Unity 내장 Painter2D/JsonUtility 등 기존 엔진 API 사용은 위 DEP-UNITY에 속한다. 게임 UI에 실시간 외부 LLM 서비스는 연결하지 않았다. 코드 작성 보조와 플레이어에게 표시하는 AI 콘텐츠를 구분해 출시 목록을 대조한다.

2026-11-24 [GPT] 수정 이력: ASSET_LICENSES v1.2. 실제 게임 내 문구·절차 그림의 사용 파일과 개발 플레이어 포함 상태를 등록했다. 새 권리 승인/라이선스 재검증을 했다고 표시하지 않는다.