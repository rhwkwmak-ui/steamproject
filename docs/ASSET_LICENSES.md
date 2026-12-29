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

## 외교 콘텐츠 — 2026-11-24 [Claude]

| ID·종류 | 도구·출처/날짜 | 실제 파일·사용처 | 권리/표기·상태 |
|---|---|---|---|
| AI-TEXT-004: 외교 화면 문구, 지도자 상황별 대사, 협정·제재·전쟁·중재 결과 설명, 외교 뉴스 문장 | Claude(Claude Code, Opus 계열), 2026-11-24, 사용자 요청과 SOURCE-004 6~7장 기반. 공개 URL 없음 | Core/Sim/IntegratedWorld.Diplomacy.cs(DiplomacyText·명령 결과), DiplomacyEngine.cs·DiplomacyAI.cs·DiplomacySystem.cs(기록/뉴스), Presentation/DiplomacyPanel.cs·IntegratedOverlay.cs. 정치 화면 외교 탭·도구 막대 알림 | AI 작성 문구가 개발 플레이어에 포함됨. 표기 문구 미확정, 출시 전 서비스 조건·설문 대조 대기. 정식 배포 승인 아님 |

신규 외부 패키지·이미지·음원·폰트·복사 코드는 없다. 지도자 초상은 기존 AI-VIS-003(IntegratedOverlay.Portrait)을 재사용한다. 게임 UI에 실시간 외부 LLM은 연결하지 않았다.

2026-11-24 [Claude] 수정 이력: AI-TEXT-004 등록. 기존 행은 수정하지 않았다.

## 2026-11-24 [GPT] FIELD-LEADERS-01

| ID | 제작·입력 | 게임에서 보이는 곳 | 상태 |
| --- | --- | --- | --- |
| AI-VIS-004 | OpenAI Codex가 프로젝트에서 작성한 절차 픽셀·메시·셰이더. 사용자가 첨부한 마을·필드 화면에서 채광과 원근 방향을 참고했다. 외부 이미지 파일·텍스처·리핑 데이터 사용 없음 | Presentation/FieldPixelArt.cs, SpriteFactory.cs, FieldLandscape.cs, FieldLens.cs, RealmAtlas.cs, Resources/HighlandField.shader, FieldLens.shader. 네 종족 수도·인물·숲·유적·수면·산지·대륙 지도와 화면 초점 | 프로토타입 포함. 출시 미술·표기 검토 대기 |
| AI-TEXT-005 | OpenAI Codex가 사용자 제안의 여섯 성격과 협상 사례에 맞춰 작성한 한국어 문구 | Core/Sim/LeaderCouncil.cs, Presentation/DiplomacyPanel.cs, RealmAtlas.cs. 교섭·거절·역제안·연구·배당·임시 수도 이름 | 프로토타입 포함. 외부 LLM 서비스 호출 없음 |

2026-11-24 [GPT] 수정 이력. 새 노출 콘텐츠를 등록했다.

## 2026-11-25 [GPT] R02 자동 건설 UI

| ID | 제작·입력 | 게임에서 보이는 곳 | 상태 |
| --- | --- | --- | --- |
| AI-VIS-005 | Antigravity가 기존 프로젝트 픽셀 스타일과 R02 작업 지시를 바탕으로 작성한 절차 스프라이트·아이콘. Claude 통합 세션이 프로젝트 코드에 반영 | Presentation/SpriteFactory.cs·PrototypeMapView.cs·PrototypeHud.cs. 건설 버튼 아이콘, 배치 윤곽 및 실루엣, 공사 불꽃·먼지·마법 효과 | 외부 이미지·폰트·음원 파일 도입 없음. 프로토타입 장면에 적용. 사람의 미술 평가 및 출시 표기 대기 |
| AI-TEXT-006 | Antigravity가 R02와 기존 한국어 UI를 바탕으로 작성한 건설 문구 | Presentation/PrototypeHud.cs·PrototypeBootstrap.cs·PrototypeMapView.cs·PlayerInputController.cs. 건설 비용·배치 오류·현장 대기/이동/공사 상태 안내 | 프로토타입 장면에 적용. 게임에서 실시간 외부 모델 호출 없음 |

2026-11-25 [GPT] 수정 이력. R02 패치에 구현된 플레이어 노출 콘텐츠를 등록했다.

## 2026-11-25 [Claude] R02 자동 건설 통합

| ID | 제작·입력 | 게임에서 보이는 곳 | 상태 |
| --- | --- | --- | --- |
| AI-TEXT-007 | Claude(Claude Code 총괄 세션 및 Claude CLI), 2026-11-25, R02 지시서와 SOURCE-005 기반. 외부 모델 호출 없음 | Presentation/GameText.cs(`SelfConstruction` 오류 문구), PlayerInputController.cs(배치 거부 문구 "일꾼이 갈 수 없는 자리입니다." 등), Core 주석. 건설 배치 커서 안내·실패 알림 | 프로토타입 장면에 적용. 출시 문구 검토 대기 |

위 AI-VIS-005·AI-TEXT-006(Antigravity 작성)은 Claude 총괄이 패치를 통합하며 Cell 비교 1줄을 고치고, 현장 상태 판별을 Core `SiteStatus`로, 배치 미리보기 검사를 Core `ValidateAutoPlacement`로 연결했다. 그림·효과의 절차 생성 방식은 바꾸지 않았다. 새 외부 에셋·패키지 도입 없음.

2026-11-25 [Claude] 수정 이력: AI-TEXT-007 등록. 기존 행은 수정하지 않았다.

## 2026-11-25 [Claude] R03 HD-2D 렌더링 전환

| 구분 | 이름·버전 | 출처·라이선스 | 사용처 | 상태 |
| --- | --- | --- | --- | --- |
| 엔진 패키지 | com.unity.render-pipelines.universal 17.6.0 (URP), 함께 해석된 render-pipelines.core·universal-config·shadergraph 17.6.0, burst 2.0.0, collections 6.6.0, graph-authoring 1.0.0, test-framework.performance 6.6.0 (Editor 내장 builtin), profiling.core 1.0.3·searcher 4.9.5 (Unity 레지스트리) | Unity Technologies 1차 패키지, Unity Companion License / Unity 약관. 사용자 지시("오픈소스 뒤져서라도 구현해", 2026-11-25)로 도입 | game/Packages/manifest.json·packages-lock.json, Assets/Game/Rendering(DioramaPipeline/Renderer), 셰이더 3종, FieldLens(Volume) | 빌드 포함. 제거 시 manifest 항목 삭제 + GraphicsSettings 기본 파이프라인 해제 |
| AI-VIS-006 | Claude(Claude Code 총괄): 3D 디오라마 지형·절벽 받침·바위 산괴 메시, 지형/스프라이트/그림자/오버레이 셰이더, 해·주변광, 후처리 값 | 외부 이미지·코드 복제 없음. HD-2D는 공개된 일반 기법(도트 빌보드 + 3D 배경 + 피사계 심도·빛 번짐)만 참고 | Presentation/IsoProjection·CameraRig·DioramaStage·FieldLandscape·PrototypeMapView·FieldLens·SpriteMaterials, Resources/HighlandField·PixelSpriteLit·SpriteShadow·OverlaySprite.shader | 프로토타입 장면 적용. 사람 미술 평가 대기 |
| AI-VIS-007 / AI-TEXT-008 | Antigravity R03: 일꾼 걷기 4프레임, 나무 4종, 바위산 3종, 돌무더기, 지형 타일셋(GroundAtlas 8타일), 건물 도트 개선, 나무·양피지 픽셀 UI(9-slice·아이콘·메뉴 팝업) 및 UI 문구 | 코드 절차 생성. 외부 이미지·폰트 없음 | Presentation/SpriteFactory·FieldPixelArt·PrototypeHud·PrototypeBootstrap | 프로토타입 장면 적용. 사람 미술 평가 대기 |

참고 자료: 사용자가 제공한 옥토패스 트래블러 대륙의 패자 사전예약 영상(사용자 로컬 파일)에서 화면 연출 특징만 관찰했다. 프레임 이미지는 세션 임시 폴더에만 두고 프로젝트·빌드에 넣지 않았다. 검색에서 찾은 `Jiaquarium/unity-URP-2.5D-lit-shader`는 라이선스 표기가 없어 코드를 사용하지 않았다. 역분석 도구로 상용 게임의 셰이더·그림을 추출하는 방식은 쓰지 않았다.

2026-11-25 [Claude] 수정 이력: R03 도입 기록 추가. 기존 행은 수정하지 않았다.

## 2026-11-25 [GPT] R05 주인공·두 시점

| ID | 도구·날짜·출처 | 게임 내 실제 사용처 | 상태 |
|---|---|---|---|
| AI-VIS-008 | GPT/Codex, 2026-11-25. 외부 그림/폰트/게임 자산 복제 없이 코드 작성. 기존 R03 절차 도트 인물을 임시로 재사용하고 보라색 배색·금색 표식을 추가 | Presentation/PrototypeMapView.cs의 주인공 Body/Crown/Ring, CameraRig·PrototypeBootstrap.Hero의 사선 추적/탑뷰, FieldLens의 탑뷰 피사계 심도 비활성화 | 프로토타입 렌더 적용. 정식 종족/성별별 주인공 원화·애니메이션 승인 아님 |
| AI-TEXT-009 | GPT/Codex, 2026-11-25. 사용자 시점 선택과 기존 게임 요구에 근거해 문구 작성 | PrototypeBootstrap.Hero.cs의 전환 버튼/조작 안내·대상 부재 알림, PrototypeBootstrap.cs의 주인공 선택 패널, PlayerInputController의 이동 안내, GameText.cs의 주인공 도착/해산 제한 문구 | 게임 UI에 사용. Steam 제출 시 실제 포함되는 AI 텍스트/시각 콘텐츠를 이 장부에서 취합 |

R05에서 새 외부 패키지/이미지/음악/폰트를 추가하지 않았다. Claude R03의 URP 17.6.0 도입은 D-020의 최신 기술 위임에 근거해 유지한다. [의존성 장부](OPEN_SOURCE_DEPENDENCIES.md)에 공식 출처·라이선스/표기 및 실제 사용 범위를 보완했다.

2026-11-25 [GPT] 수정 이력: AI-VIS-008/AI-TEXT-009 추가. 기존 항목은 수정하지 않았다.


## 2026-12-07 [Antigravity] R06 창발 월드·간접 전술·영웅/보스·내정 장관 콘텐츠

| ID | 도구·날짜·출처 | 게임 내 실제 사용처 | 상태 |
|---|---|---|---|
| AI-VIS-009 | Antigravity, 2026-12-07. 외부 이미지·폰트·상용 에셋 복제 없이 런타임 절차 픽셀·조명 코드 작성 | `Presentation/DirectorPixelArt.cs`, `PrototypeMapView.Director.cs`, `DioramaStage.cs`. 왕관·망토·검 주인공 4프레임, 4종족 병사·침략자 4프레임, 고대 유적·바람 성소·화염 드래곤 보스 제단·점령 봉화대 깃발·원소/기후 입자, 시간대 색온도 보간 및 URP 점광원 3기 | 프로토타입 렌더 포함. 새 외부 에셋 라이선스/표기 없음. 정식 상업 원화 승인 아님 |
| AI-TEXT-010 | Antigravity, 2026-12-07. 사용자 결정 D-021과 기존 기획(SOURCE-005·GDD)을 바탕으로 한국어 전술/탐험/내정 UI 문구 작성 | `Core/Director/*.cs`, `Core/Sim/IntegratedWorld.Director.cs`, `Presentation/DirectorHudPanel.cs`, `CivicMinisterPanel.cs`, `PrototypeBootstrap.Director.cs`. 기후·민심 배지, 영웅 스킬 4종·유적/보스 안내, 간접 전술 명령·태세 토글·휴대 식량 상태 카드, 4부 장관 위임/보류 보고 | 개발 플레이어 포함. 실시간 외부 LLM 호출 없음. 출시 전 최종 문구·Steam 설문 대조 대기 |

R06에서 새 외부 패키지·이미지·음원·폰트 파일을 다운로드하거나 추가하지 않았다. URP 17.6.0은 사용자 응답(`일단 적용해봐`, D-021)에 근거해 현행 적용을 유지한다.

2026-12-07 [Antigravity] 수정 이력: AI-VIS-009/AI-TEXT-010 추가. 기존 항목은 수정하지 않았다.

## AI-TEXT-011 — 장관 위임과 연구 방침 (2026-12-07)
GPT 작성. 내정·장관 탭의 직접 관리/위임 버튼, 수확·복지·균형 연구 방침, 설명 및 첫 위임 대기 보고에 사용. 외부 원문·에셋 없음.

## AI-TEXT-012 — 전술 명령 결과 (2026-12-07)
GPT 작성. 도시 전술 명령 결과 안내에 수락 병력 수와 경로 없음·기존 명령 유지 문구를 사용한다.

## AI-TEXT-013 — 장관 보급·예산 (2026-12-07)
GPT 작성. 국방 장관의 보급 보류 사유, 병사 보급 시 국가 식량 지출 안내, 장관별 자원 보존선 조작과 표시 문구.

## AI-TEXT-014 — 변경 개척 데모 (2026-12-08)
GPT 작성. 목표·행동 안내·탐험과 주둔지 결말·저장/종료 메시지와 Windows 데모 동봉 플레이 안내에 사용. 별도 외부 원화·음악 도입 없음.


## 2026-12-08 [Antigravity] R07 4종족 12병종 도트·개조 휘장·전술 UI 및 인계 반영

| ID | 도구·날짜·출처 | 게임 내 실제 사용처 | 상태 |
|---|---|---|---|
| AI-VIS-010 | Antigravity(및 직전 CASUALRULE 인계분 포함), 2026-12-08. 외부 이미지·폰트·상용 에셋 복제 없이 절차 픽셀 및 USS 스타일 작성 | `Presentation/DirectorPixelArt.cs`, `PrototypeMapView.Director.cs`, `Resources/RoyalCouncil.uss`. 4종족 근접·원거리·정예 12병종 + 약탈병 2종(총 14종 4프레임 도트), 특화 개조 휘장 3종(방벽/화력/기동), 원거리 투사체 궤적, 왕국 집무실 스타일 | 프로토타입 렌더 포함. 정식 상업 원화 승인 아님 |
| AI-TEXT-011 | Antigravity(및 직전 CASUALRULE 국정 방침 문구 인계분 포함), 2026-12-08. 사용자 결정 D-022에 맞춰 한국어 병종·특성·개조·국정 안내 작성 | `Core/Director/DirectorDefinitions.cs`·`TacticalCommandSystem.cs`, `Core/Sim/IntegratedWorld.Director.cs`·`IntegratedWorld.RealmDirection.cs`, `Presentation/DirectorHudPanel.cs`·`PrototypeBootstrap.Frontier.cs`·`PrototypeHud.cs` | 개발 플레이어 포함. 실시간 외부 LLM 호출 없음. 출시 전 문구·Steam 설문 대조 대기 |

2026-12-08 [Antigravity] 수정 이력: AI-VIS-010/AI-TEXT-011 추가. 기존 항목은 수정하지 않았다.


## 2026-12-21 [Antigravity] R08 이웃 나라 광역 맵·SCV 채집/화물 도트·문명식 건물/기술 도감·설정창

| ID | 도구·날짜·출처 | 게임 내 실제 사용처 | 상태 |
|---|---|---|---|
| AI-VIS-015 | Antigravity, 2026-12-21. 외부 이미지·폰트·상용 에셋 복제 없이 런타임 절차 픽셀 및 지형 메쉬 코드 작성 | `Presentation/DirectorPixelArt.cs`, `PrototypeMapView.cs`, `PrototypeMapView.Neighbors.cs`, `FieldLandscape.cs`, `CivilizationCodexPanel.cs`. 일꾼 채집 곡괭이/도끼 2프레임 스윙, 광석 스파크/나무 파편 3프레임 이펙트, 5종 자원 운반 화물(통나무/미네랄 철/금광석/석재/곡물 바구니) 14×14 도트, `104×104` 이웃 7개국 국경/하천/석조 다리 투영 및 건물·기술 도감 카드 일러스트 | 프로토타입 렌더 포함. 외부 에셋 라이선스 없음. 정식 상업 원화 승인 아님 |
| AI-TEXT-015 | Antigravity, 2026-12-21. 사용자 결정 D-023에 근거해 한국어 건물/기술 도감·화면 설정·이웃 나라 외교 배너·시점 안내 문구 작성 | `Presentation/CivilizationCodexPanel.cs`, `DisplaySettingsModal.cs`, `PrototypeMapView.Neighbors.cs`, `PrototypeBootstrap.Hero.cs`, `PrototypeHud.cs`, `Core/Sim/IntegratedWorld.Director.cs`. `"서기 N년"` 연도 표시, 건물/기술 효과 설명, 해상도·창 모드 설정창, 이웃 왕국 배너 및 `Tab`/`M` 시점 안내 | 개발 플레이어 포함. 실시간 외부 LLM 호출 없음. 출시 전 문구·Steam 설문 대조 대기 |

2026-12-21 [Antigravity] 수정 이력: 기존 AI-TEXT-011~014 번호와의 중복을 피해 R08 항목을 AI-VIS-015/AI-TEXT-015로 추가했다. 기존 항목은 수정하지 않았다.

2026-12-21 [GPT] 수정 이력 · AI-TEXT-016. 국정 업무별 직접·자동 선택, 다음 수확량, 무역협정·긴급 수입, 비축 기준, 직접 지휘·보급, 연구 안내 문구와 데모 안내를 작성했다. 실제 표시 위치는 Core/Sim/IntegratedWorld.RealmDirection.cs, Core/Director/CivicVitalityAndMinisterSystem.cs, Presentation/PrototypeBootstrap.Frontier.cs, CivilizationCodexPanel.cs, DirectorHudPanel.cs, PrototypeBootstrap.Director.cs 및 game/데모_안내.txt다. 개발 플레이어에 포함되며 정식 배포 전 Steam 설문과 대조한다. 이 작업에서 외부 소재·음악이나 실시간 생성 호출은 추가하지 않았다.


## 2026-12-22 [Antigravity] R09 HD-2D 전선 병영·궁병 막사·표적 비콘 도트 및 블러드 UI 문구

| ID | 도구·날짜·출처 | 게임 내 실제 사용처 | 상태 |
|---|---|---|---|
| AI-VIS-016 | Antigravity, 2026-12-22. 외부 이미지·폰트 복제 없이 절차 픽셀 및 URP HLSL 셰이더 코드 작성 | `Resources/PixelSpriteLit.shader`, `Presentation/DirectorPixelArt.cs`·`PrototypeMapView.cs`·`PrototypeMapView.Director.cs`. 전선 병영(48×46), 궁병 막사(44×50), 공격 구역 표적 비콘(32×32), 따뜻한 화로 글로우 헤일로(24×24), 점선 진격로 도트, 4-tap HD-2D 림 라이팅 | 코드 반영(Unity 빌드 검증 대기). 외부 에셋 라이선스 없음 |
| AI-TEXT-016 | Antigravity, 2026-12-22. 사용자 결정 D-024 기반 한국어 블러드 병영/공격 구역 안내 문구 작성 | `Core/Director/CombatSpawnerSystem.cs`, `Presentation/DirectorHudPanel.cs`, `PrototypeBootstrap.Director.cs` | 코드 반영. 실시간 외부 LLM 호출 없음 |

2026-12-22 [Antigravity] 수정 이력: AI-VIS-016/AI-TEXT-016 추가. 기존 항목은 수정하지 않았다.

## 2026-12-22 [GPT] AI-VIS-ART22 수정 이력

Codex가 직접 작성한 tools/illuminate.mjs와 Node 내장 기능으로 원본 픽셀을 생성했다. 제3자 그림·게임 추출물·외부 코드·폰트 추가 없음. AI 보조 제작 그래픽으로 출시 전 공개 검토에 포함한다. 실행 중 생성 AI 호출 없음.

- game/Assets/Game/Resources/CrownFigures.png, CrownEmber.png → 도시, 이웃, 전장, 화염 드래곤 제단, 지도자 교섭과 대륙 지도.
- CrownSeats.png, CrownHomes.png, CrownGrove.png → 종족 본성, 생활 시설, 숲, 배치 미리보기와 대륙 표시. 미사용 생산 시설 후보 2칸 포함.
- CrownFrame.png, CrownIcons.png, CrownSkin.uss → 상단 자원·시계, 종족 인장, 지휘창 테두리와 버튼 상태. 성배 아이콘은 미연결. CrownSwatches.png는 팔레트 참고용.
- HighlandField.shader, PixelSpriteLit.shader → 지면·수변과 도트 명암 조정. 상세 사용처와 후속 항목은 10 ART22 참조.

## 2026-12-23 [GPT] REALM-20261223

- AI-VIS-REALM23 — GPT 작성 tools/illuminate.mjs로 제작한 자체 픽셀 시트 CrownCommands.png(메뉴·전술 유닛·연구), CrownDistricts.png(건물·도감), CrownHeroes.png(영웅 목록·전장 동작 9종). 외부 원본이나 타 게임 이미지 사용 없음.
- AI-TEXT-REALM23 — GPT 작성 한국어 행동 안내, 교역소·축복 제단 문구, 전술 유닛 이름, 영웅 역할 설명, 시설과 기술 효과 및 상태 메시지. 게임 내 사전 제작 콘텐츠로 출시 공개 목록에 포함. 이번 변경에 외부 코드·음악·이미지 추가 없음.

## 2026-12-23 [GPT] JOINT-20261223
- AI-TEXT-JOINT23 — 게임 내 영웅 편성 안내, 본성 수리, 습격 정보, 함락 및 재시작 문구. 기존 자체 제작 스프라이트와 색상·이동 효과를 사용했다. 외부 파일·음악·코드 추가 없음.

## 2026-12-23 [GPT] STAGE1-20261223
- AI-TEXT-STAGE1 — 상단 습격 안내, 보스 표시, 본성 피격량 및 직전 방어 결과 한국어 문구. 기존 UI 리소스 사용. 추가 외부 코드·이미지·음향 없음.

## 2026-12-28 [GPT] QA-20261228
- AI-TEXT-QA28 — 장관 위임·전선·관계·자원 수지 안내와 데모 설명서 한국어 문구. 기존 Crown 자원 아이콘 재사용. 외부 이미지·음악·코드 추가 없음. Notices 40개 포함 확인은 사용권 최종 판정과 별개다.

## 2026-12-28 [GPT] 상업 품질 첫 습격 안내
- AI-TEXT-COMMERCIAL — 성장 목표의 첫 습격 대기·교전 상태 및 남은 게임초를 나타내는 사전 제작 한국어 문구. 사용처는 Core/Director/KingdomProgressionSystem.cs와 Presentation/PrototypeBootstrap.Progression.cs의 게임 내 성장 목표 카드다.


## 2026-12-28 [Claude] VISUAL-R28
- AI-VIS-R28 — Claude가 수정한 tools/illuminate.mjs로 만든 자체 픽셀 시트. CrownFigures·Heroes·Seats·Homes·Grove·Ember·Districts·Commands·Icons(2배 도트 재생성), 새 CrownPeaks(산)·CrownMystic(투사체와 마법). 타 게임 이미지나 추출물 없음. AI 보조 제작이므로 출시 공개 목록에 포함한다.
- FONT-R28 — game/Assets/Game/Resources/RealmSerif.otf. Noto Serif CJK KR SemiBold에서 한글·라틴·기호만 남긴 부분 글꼴. Copyright 2017-2023 Adobe, SIL Open Font License 1.1. 고지 원문은 tools/third-party-notices/RealmSerif-OFL.txt. 사용처는 게임 UI 전체.


## 2026-12-28 [Antigravity] R30 — 엘든링×옥토패스 3D 디오라마·JRPG 도트·고풍 황금 UI 및 컨셉아트 기준

- **AI-CONCEPT-R30 (내부 개발 참고용, 게임 빌드 미포함)**: `docs/art/concept-references/{quarterview_50deg_reference,orthogonal_topview_reference,elden_ring_hd2d_limgrave}.jpg`. Antigravity(`image-generator`)로 생성한 내부 미술 방향 참고 시안. 게임 런타임 리소스(`game/Assets`)에 포함되지 않음.
- **AI-VIS-R30 (런타임 포함, 자체 절차 생성)**: `tools/art-pipeline.mjs`(`diorama-kit.mjs`, `actors.mjs`, `illuminate.mjs`)로 생성한 자체 원본 3D 메시·도트 아틀라스(`DioramaKit.bytes`, `DioramaKit.png`, `RealmActors.png`, `RealmHeroes.png`, `RealmDragon.png`, 리메이크된 `CrownFrame.png`·`CrownCommands.png`) 및 URP 셰이더(`DioramaSolid.shader`, `HighlandField.shader`). 타 게임 에셋 추출·외부 유료 모델·실시간 생성 AI 호출 없음. AI 보조 제작 그래픽으로 출시 전 Steam 공개 목록에 포함.


## 2026-12-29 [Claude] AUDIO-20261229
- AI-AUDIO-1229 — game/Assets/Game/Resources/Sound의 WAV 17개(효과음 14, 배경음 3). Claude가 작성한 tools/soundsmith.mjs가 사인파와 잡음을 계산해 만든 자체 합성음이며 선율도 이 코드에 직접 썼다. 외부 음원, 샘플, 음악 생성 서비스 사용 없음. 게임 내 효과음과 배경음으로 쓰이므로 AI 보조 제작 콘텐츠로 출시 공개 목록에 포함한다.