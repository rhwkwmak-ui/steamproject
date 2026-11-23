# ASSET_LICENSES — 외부 출처와 AI 콘텐츠 사용 기록

- 상태: 초기 등록 / 버전: 1.0 / 확인일: 2026-11-23 / 담당: GPT
- 기존 ASSET-001의 역할을 이 파일로 통합한다. [이전 원문](_archive/GPT_20261123/docs/ASSET-001.md)은 보존한다.
- 상태: 후보/프로토타입 사용/권리 검토/배포 승인/폐기를 구별한다. 미확인은 상업 배포 승인으로 쓰지 않는다.

## 1. 외부 에셋·코드와 플랫폼 의존

이번 이관에서 외부 이미지/음원/폰트 파일·서드파티 라이브러리를 새로 다운로드하거나 통합하지 않았다. 현재 Unity 소스가 사용하는 플랫폼 자원과 조건 확인 항목은 다음과 같다.

| ID·사용처 | 출처 URL | 라이선스·확인 상태 | 표기 문구·배포 상태 |
|---|---|---|---|
| DEP-UNITY: 기본 스프라이트/테마 API, game/Assets/Game/Presentation/PrototypeMapView.cs 및 Resources/PrototypeTheme.tss | [Unity Editor Software Terms](https://unity.com/legal/editor-terms-of-service/software) | Unity 제공 구성요소. 공식 약관 페이지 확인, 사용자 적용 라이선스/배포 고지의 구체 적용은 설치/출시 때 확인 필요 | 표기 문구 미확정. 에디터/플레이어 미설치·미빌드, 정식 배포 승인 아님 |
| DEP-FONT: PrototypeHud.cs의 Malgun Gothic/Arial 등 OS 폰트 조회 | [Unity OS 폰트 조회 API](https://docs.unity3d.com/6000.3/Documentation/ScriptReference/Font.CreateDynamicFontFromOSFont.html) | 폰트 파일을 복제/포함하지 않음. 개별 폰트의 재배포 권리를 이 API 문서로 판단하지 않음 | 별도 폰트 파일·크레딧 문구 없음. 실제 PC 표시/배포 조건 확인 대기 |

새 외부 파일을 받으면 아래 필드를 실제 자료로 채운다. 조사 문서의 추천 목록을 설치/허용 완료 목록으로 옮기지 않는다.

| 자산 ID·버전·파일/해시·사용 장면 | 제작자·출처 URL·취득일 | 정확한 라이선스·상업 이용 근거 | 필요한 표기 문구·제약·증빙 위치 | 수정·파생·검토 담당/날짜 | 통합·배포 상태 |
|---|---|---|---|---|---|

현재 추가 도입 행 없음. GodotSteam·Steamworks 바인딩·Kenney·외부 음악 등은 설치/사용하지 않았다.

## 2. 게임에 들어간 AI 유래 콘텐츠

| ID·종류 | 생성 도구·날짜·출처 | 실제 파일 | 플레이어가 접하는 위치 | 권리/수정/출시 상태 |
|---|---|---|---|---|
| AI-TEXT-001: M1 UI 문구·도형 이름·안내/상태 메시지 | GPT(Codex), 2026-11-23. 이전 프로젝트 대화, 공개 URL 없음. 정확한 모델/서비스 플랜 미기록 | game/Assets/Game/Presentation/PrototypeHud.cs, PrototypeBootstrap.cs, game/Assets/Game/Resources/PrototypeConfig.json | Prototype.unity의 제목·버튼·조작 안내·선택/배치/취소/실패 안내 | 프로토타입 소스에 포함. 생성 서비스 조건·최종 문구 검토 대기, 정식 배포 승인 아님 |
| AI-VIS-001: 임시 격자·도형의 절차적 표현 | GPT가 작성한 코드, 2026-11-23. 이미지 생성 도구 출력은 없음 | game/Assets/Game/Presentation/PrototypeMapView.cs | M1 지도·건물·미리보기·선택 강조 | AI 코드 보조로 만든 절차적 표현임을 기록. 생성 이미지와 구분하며 출시 설문 분류는 실제 배포 상태로 검토 |

AI 생성 그림 파일·음원 파일·스토리/지도자 대사는 현재 없다. 실제 Unity 실행은 미검증이며 표는 소스에 포함된 사용처를 기록한 것이다. 코드 작성 보조 이력은 이관 manifest와 WORKLOG에서 추적한다.

새 AI 그림/음악/텍스트는 도구·모델·플랜·생성일·입력 참조물 출처/권리·원본/수정 파일·실제 장면·수정 이력을 기록한다. 사람이 다듬어도 AI 유래를 지우지 않고, 교체/폐기한 경우 그 상태를 남긴다. 비밀 키나 결제 정보는 저장하지 않는다.

## 3. Steam 확인 근거

2026-11-23 공식 Content Survey를 확인했다. 플레이어가 소비하는 배포 콘텐츠의 사전 생성 AI와 실행 중 생성 AI를 구분하며, 후자는 불법 콘텐츠 생성을 막는 보호 장치 설명도 요구한다. 개발 도구의 일반적인 효율 향상이 이 항목의 초점은 아니라고 안내한다. [Steam 공식 설문 문서](https://partner.steamgames.com/doc/gettingstarted/contentsurvey?language=english)

출시 전 당시 공식 문서/설문을 다시 확인해 실제 배포 파일·상점 표현과 대조한다. AI 사용 기록이나 설문 기재가 권리·심사 통과를 보장하는 것은 아니다. 실시간 생성형 서비스를 채택한 상태가 아니다.

## 수정 이력

2026-11-23 [GPT]: 사용자 지정 경로에 등록부 생성. 이전 프로토타입의 AI UI 텍스트와 절차적 도형 사용처를 등록하고, 외부 도입 파일·플랫폼 자원·AI 콘텐츠를 구분했다.