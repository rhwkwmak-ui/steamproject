# TASK-PROTOTYPE-001 — Unity 선택과 조작 골격

- 작업 상태: 소스 작성·코어 검사 완료 / Unity 수락 검증 대기. M1 전체 완료 아님.
- 담당: Codex-Unity-M1 / 날짜: 2026-11-23
- 사용자 근거: 엔진 질문에 `Unity + C# (추천)` 선택. 후속 설치 상태 질문에 `아직 설치하지 않았어요` 응답.
- 범위: 선택 반영, M1 소스·독립 배치 검사·설치/실행/빌드 안내. 계정 로그인·라이선스 동의는 대신 수행하지 않음.

## 1. 기준과 보존

GDD/ARCH/DEC 0.13, RULES/WORKFLOW 1.1, STATE/PLAN 0.2, 분야 가이드 0.1 확인. shared-docs 잠금을 획득하고 변경 전 기준 16개 파일을 history/unity-choice-20261123-before와 SHA256 manifest에 보존했다. SOURCE와 IDEA/REVIEW·기존 history 내용은 수정하지 않았다.

## 2. 실제 변경

- DEC D-014와 GDD/ARCH 0.14: 사용자 Unity+C# 선택, 초기 6000.3.29f1 핀, 기존 본편 규칙 유지.
- RULES 1.2, STATE/PLAN 0.3, AGENTS/CLAUDE·README·해당 분야 가이드: 선택 대기 문구 해소, M1 소스/코어 통과와 Unity 미검증 구분.
- game: Core·Presentation·Editor 어셈블리, JSON 임시 데이터, 기본 테마, Bootstrap 장면과 안정 GUID 메타데이터, Unity 버전/최소 모듈 manifest, 한국어 설치/실행 README.
- Core: Cell, 불변 footprint 정의, 정확한 점유 검사·배치와 도구 취소. noEngineReferences.
- Presentation: 임시 평면 격자/도형, 카메라 이동·줌·중간 버튼 드래그, 선택, 고스트·취소·사유, UI Toolkit 세계/HUD 입력 영역 분리. 실제 엔진 검증은 대기.
- scripts/test-core.ps1·tests/Core: 엔진 없는 C# 컴파일/Console 검사. scripts/unity-prototype.ps1·Editor/PrototypeBuild: 에디터 열기와 Windows 빌드 진입점 소스.
- 문서 검사: game 최상위 README 포함, 엔진 캐시는 순회하지 않음.

## 3. 실험 설정과 설계 영향

32×20 평면 지도, 한 칸/L자 도형, 카메라 속도12·줌4~18/초기12는 PrototypeConfig의 임시 테스트 값이다. 검증용 지도 크기 가드는 M1에만 적용한다. 본편 2.5D 스타일·전체 지도·국가·종족·건물 수치의 사용자 확정이 아니다.

경제/자원 비용·인구·식량·생산·틱·저장·군사·주인공은 이번 M1에서 구현하지 않았다. 취소의 무변경 검사는 배치 상태 기준이며 비용 환급이나 세이브 호환성 검사가 아니다. 기존 저장 파일이 없어 이전 구현도 아직 없다.

초기 렌더링과 UI Toolkit은 가역적인 구현 선택이다. 외부 Input System·URP·에셋·온라인 AI·새 서버를 도입하지 않았다. 기본 UI Toolkit 이벤트 경로로 세계 입력을 분리했고, 최종 입력 체계는 실제 사용 후 검토한다. OS 폰트를 조회하며 폰트 파일을 배포물에 복제하지 않았다. 한국어 가독성은 미검증.

## 4. 실제 검증

- Windows C# 컴파일러로 Core+Console 검사 컴파일 성공, 10/10 통과: L자 빈칸, 부분 경계/겹침 무변경, 미리보기 무변경, 취소, 중복 명령, 좌표 오버플로, 중복 셀 거절, 원본 배열 변조 방지, 실패 뒤 ID 보존.
- 신규 PowerShell 두 도구 구문 오류 0, JSON/asmdef 5개 파싱 성공.
- 활성 Markdown 29개·필수 파일31개 검사 통과, 두 AI 지침 본문 동일.
- 실제 에셋 파일11개의 메타데이터 존재, 메타데이터17개 GUID 중복 없음, 장면 Bootstrap 스크립트 참조 일치, 게임 소스 엄격 UTF-8 확인.
- 변경 전 16파일 해시 일치. Git에서 Console 검사 출력은 제외됨. 커밋/푸시는 수행하지 않음.
- 에디터 미설치 시 실행 도구가 명확히 거절하는 경로 확인. 이것을 Unity 빌드 실행으로 기록하지 않음.
- 증거와 현재 파일 해시: [검증 기록](TASK-PROTOTYPE-001-verification.json).

Unity import·Unity 어댑터 컴파일·Play·입력 누수/좌표·한국어/UI 배율·Windows 빌드/실행·성능·재미 검사는 미실행이다. Unity API 문서는 확인했으나 실제 컴파일을 대신하지 않는다.

## 5. 남은 문제와 인계

사용자 확인상 Unity 미설치. Q-001 엔진 선택은 해결, Q-007 설치/Unity 검증 공백은 미해결로 기록했다. M1 코드를 실행 검증 완료 또는 플레이 가능한 완성 게임이라고 보고하지 않는다.

다음: game/README에 따라 Unity Hub/6000.3.29f1 설치·계정/라이선스 활성화 → game을 기존 프로젝트로 열기 → Prototype 장면 import/Play → 문서의 수락 장면 검사·필요 수정 → Windows 빌드와 실제 플레이. 그 이후 PLAN M2 경제 코어 연결.

재개 순서: AGENTS 또는 CLAUDE → RULES/WORKFLOW → STATE → game/README → 이 작업의 실패/미실행 항목. 다른 AI에 메시지를 보내거나 작업을 배정하지 않았다. 파일 접근으로 인계 가능.

## 6. 잠금

shared-docs / Codex-Unity-M1 / TASK-PROTOTYPE-001로 통합했다. 실제 게임 인덱스/브랜치/커밋 변경은 하지 않았다. 최종 저장·검사 후 자기 token으로 shared-docs 해제 완료. Status 빈 배열 확인.