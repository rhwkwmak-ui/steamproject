# 게임 프로젝트 — 시작 안내

이 폴더는 Codex와 Claude가 함께 사용하는 게임 기획·개발 작업 공간이다. Windows PC·Steam 상업 출시를 목표로 한다. Unity+C#이 사용자 선택으로 확정되었다. M1의 격자·배치·카메라·UI 소스가 있으며 배치 코어 10검사 통과, Unity 설치·실제 화면과 Windows 플레이어 검증은 아직이다.

## 먼저 읽기

1. [공통 작업 원칙 RULES-000](RULES-000.md)
2. [동시 작업·Git·인계 WORKFLOW-000](WORKFLOW-000.md)
3. [현재 상태 STATE-000](STATE-000.md)
4. [개발 단계 PLAN-000](PLAN-000.md)
5. [개발 문서 안내](docs/README.md)에서 맡은 주제만 읽는다.

같은 세션에서 이미 읽은 원칙을 전부 반복해서 읽을 필요는 없다. 새 작업과 저장 전에는 담당·잠금·대상 파일의 최신 내용을 확인한다.

## 기준 파일

| 파일 | 역할 |
|---|---|
| [AGENTS](AGENTS.md) / [CLAUDE](CLAUDE.md) | 두 AI가 같은 공통 기준을 읽도록 안내 |
| [GDD-000](GDD-000.md) | 현재 전체 게임 비전·방향·미정 |
| [ARCH-000](ARCH-000.md) | 시스템 관계와 초기 모듈·데이터·시간·저장/확장 구조 |
| [DEC-000](DEC-000.md) | 사용자 결정·변경 근거·기술 제안 구별 |
| [ENGINE-001](docs/ENGINE-001.md) | Unity/Godot 비교·Unity+C# 사용자 선택·버전 기준 |
| [PROTO-001](docs/02_SystemDesign/PROTO-001.md) | 첫 인구·식량·생산 실험 요구 |
| [UIUX-001](docs/UIUX-001.md) / [ART-001](docs/ART-001.md) / [AUDIO-001](docs/AUDIO-001.md) | 조작·표시·시각·음향 가이드 |
| [TEST-001](docs/TEST-001.md) / [DEBT-001](docs/DEBT-001.md) | 실제 검증 기준과 알려진 위험 |
| [ASSET-001](docs/ASSET-001.md) | 출처·상업 이용·AI 생성·Steam 요구 관리. 실제 등록 0건 |
| [REVIEW-000](REVIEW-000.md) / [IDEA-000](IDEA-000.md) | 15항목 점검 대안 / 과거 내용 포함 구상 수집 |
| [SOURCE-000](SOURCE-000.txt) / [SOURCE-001](SOURCE-001.txt) | 사용자 원문 보존. 현재 확정은 DEC/GDD로 확인 |
| [coordination 안내](coordination/README.md) / [작업 양식](templates/TASK.md) | 담당·범위·초안·검토·검증·인계 |
| [결정 양식](templates/DECISION.md) / [시스템 양식](templates/SYSTEM.md) | 필요한 후속 상세 설계 |
| [협업 도구](scripts/coordination.ps1) / [문서 검사](scripts/check-docs.ps1) | 편집 잠금 / 활성 문서 존재·UTF-8·링크·진입 기준 확인 |
| history/ | 변경 전 자료와 해시. 현재 규칙으로 사용하지 않음 |

사용자가 제안한 번호별 docs 구조는 기존 ID에 대응시키며 문서를 이중 복제하지 않았다. game은 Unity Assets/Packages/ProjectSettings 구조로 작성했고 tests/Core는 엔진 비의존 검사다. [설치·실행 안내](game/README.md)를 확인한다. scripts가 도구 폴더 역할을 한다.

## Claude와 함께 이어가기

같은 폴더에 접근하는 Claude에게 이 폴더를 지정하고 아래 내용을 전달하면 된다. 폴더 작성만으로 다른 대화에 자동 전송되지는 않는다.

> CLAUDE.md부터 RULES-000.md, WORKFLOW-000.md, STATE-000.md를 확인해 주세요. Unity+C#은 확정이고 M1 소스와 코어 테스트가 있습니다. Unity 에디터는 아직 설치하지 않았으며 실제 Unity 검증이 필요합니다. PLAN-000.md와 docs/README.md에서 맡은 작업을 확인하고, 고유 작업 파일과 수정 범위를 정해 주세요. 공통 파일 수정 전 shared-docs 잠금, Git 변경 전 git-index 잠금을 지켜 주세요. 기존 게임의 확정/미정과 기술 실험을 구별하고 실제 실행한 검사만 보고해 주세요.

서로 다른 복사본에서는 로컬 잠금이 공유되지 않는다. 폴더를 옮겨도 내부 상대 링크는 유지되며 별도 동기화 방식은 실제로 정해야 한다.

## 현재 다음 단계와 확인

다음은 Unity 6000.3.29f1 설치/활성화 후 [M1 설치·실행 안내](game/README.md)에 따라 프로젝트를 열고 실제 검증하는 것이다. 코어 10검사 통과와 Unity 실행/전체 성능·확장성 검증을 구분한다.

```powershell
& .\scripts\check-docs.ps1
& .\scripts\coordination.ps1 -Action Status
git status --short
```

Git은 로컬 초기화만 완료했고 작성자 이름/이메일이 없어 첫 커밋은 아직 없다. 원격·푸시는 없다. 작성자 설정 후 첫 커밋에는 검토한 파일만 포함한다. 변경 이력의 실제 상태는 Git과 작업 기록에서 확인한다.