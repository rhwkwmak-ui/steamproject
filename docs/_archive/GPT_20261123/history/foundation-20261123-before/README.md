# 게임 프로젝트 — 시작 안내

이 폴더는 Codex와 Claude가 함께 읽고 사용하는 게임 기획 작업 공간이다. 현재는 상위 기획 단계이며 게임 엔진·게임 코드·실행 가능한 게임은 아직 없다. 보조 스크립트는 문서 협업 도구다.

## 처음 읽는 순서

1. [공통 작업 원칙 RULES-000](RULES-000.md)
2. [동시 작업·인계 WORKFLOW-000](WORKFLOW-000.md)
3. [현재 상태 STATE-000](STATE-000.md)
4. [진행 계획 PLAN-000](PLAN-000.md)
5. 맡은 작업에 필요한 기획·구조·결정만 읽는다.

같은 세션에서 원칙을 이미 읽었다면 다시 전부 읽지 않아도 된다. 새 작업과 저장 직전에는 현재 상태, 담당 범위, 잠금과 대상 파일의 최신 내용을 다시 확인한다.

## 파일 안내

| 파일 | 역할 |
|---|---|
| [AGENTS.md](AGENTS.md) / [CLAUDE.md](CLAUDE.md) | 두 AI의 시작 지침. 같은 공통 원칙을 참조 |
| [RULES-000.md](RULES-000.md) | 사용자 결정권·설계·문서·구현·검증·성능·협업의 공통 원칙 |
| [WORKFLOW-000.md](WORKFLOW-000.md) | 파일 담당, 편집 잠금, 분업, 재확인, 충돌 처리와 인계 |
| [STATE-000.md](STATE-000.md) | 현재 단계·최신 버전·확정 요약·다음 미정 사항 |
| [PLAN-000.md](PLAN-000.md) | 상위 기획부터 검증까지의 순서와 단계별 산출물 |
| [GDD-000.md](GDD-000.md) | 현재 게임 전체 기획 |
| [ARCH-000.md](ARCH-000.md) | 시스템 책임·관계·AI 구조의 검토안 |
| [DEC-000.md](DEC-000.md) | 사용자 결정과 변경 근거 |
| [REVIEW-000.md](REVIEW-000.md) | 전체 점검 15항목과 미채택 대안·권고 |
| [IDEA-000.md](IDEA-000.md) | 사용자 구상과 과거 수집 내용. 최신 확정 규칙과 구분 |
| [SOURCE-000.txt](SOURCE-000.txt) | 최초 사용자 지침 원문. 현재 게임 설정으로 자동 적용하지 않음 |
| [coordination/README.md](coordination/README.md) | 작업별 초안·검토·인계 보관 방식 |
| [templates/TASK.md](templates/TASK.md) | 작업 인계 양식 |
| [templates/DECISION.md](templates/DECISION.md) | 주요 결정 기록 양식 |
| [templates/SYSTEM.md](templates/SYSTEM.md) | 후속 상세 시스템 설계 양식 |
| [scripts/coordination.ps1](scripts/coordination.ps1) | 공통 문서 편집자 조율용 잠금 |
| [scripts/check-docs.ps1](scripts/check-docs.ps1) | 문서 존재·연결·UTF-8·시작 지침 참조 확인 |
| history/ | 변경 전 문서 보관. 평상시 최신 기획으로 읽지 않음 |

## Claude와 공유하는 방법

같은 폴더에 접근할 수 있는 환경에서 이 폴더를 작업 대상으로 지정하고 다음 요청을 전달한다. 이 파일을 만들었다고 Claude의 다른 대화에 자동 전달되지는 않는다.

> 이 폴더의 CLAUDE.md부터 읽고 RULES-000.md, WORKFLOW-000.md, STATE-000.md를 확인해 주세요. 기존 확정 사항과 미정을 구분하고 PLAN-000.md에서 현재 단계와 작업 범위를 정리해 주세요. 맡은 범위와 다른 AI의 작업을 확인하기 전에는 공통 문서를 수정하지 마세요. 게임 규칙을 임의 확정하지 말고, 필요한 제안은 별도 초안으로 작성해 주세요.

폴더를 다른 위치로 옮겨도 내부 링크는 상대 경로를 사용한다. 두 AI가 서로 다른 복사본을 편집하면 로컬 잠금이 공유되지 않으므로 인계·통합 담당을 명확하게 정해야 한다.

## 검증

문서 변경 후 프로젝트 루트에서 다음 도구를 사용한다.

```powershell
& .\scripts\check-docs.ps1
& .\scripts\coordination.ps1 -Action Status
```

문서 검사 통과는 게임 규칙·밸런스·성능이 검증됐다는 뜻이 아니다. 현재 상태와 실제 검증 범위를 인계 기록에 남긴다.