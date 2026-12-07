# 38. 총괄 CLI 연결 — CLI-001

- 날짜: 2026-11-25 (Asia/Seoul) / 작업 CLI-BRIDGE-20261125 / 상태: 세 CLI 응답·프로젝트 파일 읽기 검증 완료.
- 요청: 사용자 `연결해줘 cli로`, 이후 `claude도 확인해줘 방금로그인했어`.
- 연관: [팀 운영](37_3AI협업운영_TEAM-001.md), [작업판](../coordination/TASKBOARD.md).

## 무엇이 연결됐는가

총괄이 로컬 프로세스로 각 공급자의 공식 CLI를 새로 실행하고, 지시문을 보내며, 표준 출력의 구조화된 답을 받아 파일로 기록한다. 기존 VS Code 터미널에 키 입력을 주입하거나 열려 있는 대화를 이어받는 방식이 아니다. 사용자에게 매번 지시문 복사를 요구하지 않고 총괄이 CLI 호출을 수행할 수 있다.

| 공급자 | 확인한 실행 경로/모드 | 실제 결과 |
|---|---|---|
| Codex CLI 0.172.0 | 기존 npm 설치의 codex.js를 기존 Node로 실행, exec·read-only·ephemeral·JSON | 연결 표식 응답, 실제 Get-Content 읽기와 최종 답 회수 성공 |
| Claude Code | 기존 `.local/bin/claude.exe`, print·plan·Read/Glob/Grep·JSON·세션 비저장 | 초기 인증 만료 오류를 기록. 사용자 로그인 후 연결 표식/Read 도구 파일 읽기·최종 답 회수 성공 |
| Antigravity CLI 1.5.17 | 기존 `%LOCALAPPDATA%/agy/bin/agy.exe` (`.gemini/bin/agy.exe` 대체 경로), print·plan·sandbox·JSON | 연결 표식 및 파일 읽기·최종 답 회수 성공 |

사용자 계정·기본 모델을 그대로 사용한다. API 키 발급/수집·토큰 복사·새 구독/과금 설정·프로그램 설치·전역 PATH/PowerShell 실행 정책 변경은 하지 않았다. CLI가 자체 관리하는 인증·대화 캐시는 공급자 프로그램의 기존 동작이다. 브리지의 작업 파일/응답/로그는 공유 작업 폴더 안에 둔다.

## 실행 도구

[ai-team.cmd](../tools/ai-team.cmd)는 `.ps1` 실행 정책을 바꾸지 않고 기존 Node로 [ai-team.mjs](../tools/ai-team.mjs)를 실행한다. 프로젝트 루트에서:

```text
tools\ai-team.cmd status
tools\ai-team.cmd probe all
tools\ai-team.cmd probe claude
tools\ai-team.cmd ask claude --file coordination/tasks/R01-CLAUDE-SYSTEMS.md
tools\ai-team.cmd ask antigravity --file coordination/tasks/R01-ANTIGRAVITY-UI.md --timeout 300
```

총괄도 같은 명령을 명령 실행 도구로 호출한다. `status`는 설치 경로와 마지막 결과/시각만 보여 주며 새 AI 호출을 하지 않는다. `probe`는 파일을 변경하지 않는 고정 표식 응답을 확인한다. `ask`는 `coordination/tasks` 안의 Markdown 파일을 전달해 **읽기 검토**를 받고, 보고서 원문은 각 작업의 `response.md`에 저장한다. 작업판/공통 보고서는 총괄이 검토 후 갱신한다.

현재 `ask`는 소스 수정·Unity/빌드·설치·Git 변경을 허용하지 않는 검토 경로다. R01-CODEX-VERIFY의 실제 테스트/빌드는 쓰기 가능한 검사 산출물이 필요하므로 이 검토 모드로 완료 처리하지 않는다. 코드 수정/실행 담당 작업은 파일 소유권과 필요한 권한을 별도 정한 후 지시한다. 연결 검증을 게임 개발 작업 완료로 쓰지 않는다.

각 호출은 유한한 새 작업이다. 자동 반복·상주 감독·예약·외부 네트워크 수신 서버는 만들지 않았다. CLI 기본 모델의 사용량/계정 한도가 적용되며 `status`의 이전 성공이 이후 호출 성공을 보장하지 않는다.

## 기록과 실패 처리

- `artifacts/ai-team/<시각>-<공급자>-<고유값>/`: request.json, prompt.txt, stdout.log, stderr.log, result.json, response.md.
- `artifacts/ai-team/<공급자>-latest.json`: 마지막 결과·기록 경로. 세션/결과 ID는 추적용이며 인증 토큰이 아니다.
- 공급자별 `cli-team-<공급자>` 잠금은 동시에 두 브리지 작업이 같은 담당자를 실행하지 않도록 한다. 기존 VS Code 대화를 멈추거나 재사용하지 않는다. 다른 잠금을 시간만 보고 해제하지 않는다.
- 실행 제한 시간·출력 상한을 둔다. 종료 코드는 물론 공급자의 종료 이벤트·오류/조기 종료 상태·최종 답을 확인한다. 인증 실패나 미완료 출력을 성공으로 바꾸지 않는다. 인증 갱신이 필요하면 실제 오류를 보고하고 사용자가 본인 로그인을 수행한다.
- Codex의 진행 안내와 최종 답을 구분한다. 원래 이벤트는 로그에 보존하며 최종 응답에는 마지막 완료 답만 사용한다. CLI 답변의 명령을 총괄 프로세스가 자동 실행하지 않는다.
- task 파일은 실제 경로를 확인해 coordination/tasks 밖의 파일·경로 이탈을 거절한다. 셸 문자열 평가 없이 실행 파일/인수로 실행한다. 권한 우회 옵션은 사용하지 않는다. 표준 출력/오류의 알려진 키/토큰 패턴을 가린다. 로그에는 프로젝트 검토 내용이 있을 수 있으므로 외부 공유하지 않는다.

## 실제 검증

1. 세 공급자 모두 고정 연결 표식에 정확히 응답했다.
2. 별도 challenge.txt의 무작위 첫 줄을 공급자에게 미리 알려 주지 않고 읽도록 지시했다. 세 공급자 모두 실제 파일 내용과 일치하는 최종 답을 돌려줬다. [최종 검사 결과](../artifacts/cli-team-20261125/file-read-validation-final.json).
3. [도구 검사](../tests/Tools/ai-team.test.mjs) **16/16** 통과: 성공/실패/부분 응답, Claude 인증 실패의 잘못된 success 표기, Codex 진행 안내 분리, 실제 종료 코드/한글/제한 시간, 없는 실행 파일, 경로 이탈, 알려진 토큰 가림, 제한 모드/알 수 없는 옵션 거절.
4. `ai-team.cmd status` 실제 실행 통과. 게임 소스/사용자 저장·기존 다른 AI 변경을 수정하지 않았다. 이 작업에서 Unity/Windows 게임 검사는 실행하지 않았다.

재현:

```text
node --test tests/Tools/ai-team.test.mjs
```

파일 읽기 시험 지시서: [CLI-BRIDGE-FILE-CHECK](../coordination/tasks/CLI-BRIDGE-FILE-CHECK.md). challenge는 로컬 artifacts에 있으므로 다른 PC에서는 먼저 시험 fixture를 준비해야 한다. 게임의 세 R01 본검토는 아직 이 연결 작업에서 발행하지 않았다.

## 공식 근거

Antigravity의 [headless mode](https://antigravity.google/docs/cli/headless/)에서 단발 CLI 요청과 JSON 응답·기존 인증 사용을 확인했고, 실제 설치된 `agy --help`의 플래그로 검증했다. Codex·Claude 역시 설치본의 `exec --help`/`--help`와 실제 응답을 우선했다. 공급자 내부 인증 파일/비공개 프로토콜은 조사하거나 복제하지 않았다.

## 수정 이력

2026-11-25 [GPT]: CLI 직접 전달/응답 회수 도구와 제한·기록·실제 검증을 신설했다. 37의 수동 최초 전달 방식은 연결 전 기록이며 현재는 본 문서의 검토 CLI 호출을 사용할 수 있다.
## 실행 검증 모드 추가 — 2026-11-25

사용자가 실제 작업의 PowerShell 차단을 지적해 확인한 R01 초기 오류는 `.ps1` 실행 정책이 아니라 Codex Windows 샌드박스 초기화 실패였다. 사용자 전역 설정을 바꾸거나 보안을 해제하지 않았다. 정상 승인 검토 옵션의 새 CLI에서 실제 `Write-Output CODEX_EXEC_OK` 명령이 종료 0으로 성공했고, 총괄의 승인 경로에서 게임 검증을 재개했다. [실행 복구 기록](../coordination/reports/R01-EXECUTION-RECOVERY.md).

```text
tools\ai-team.cmd verify codex
```

새 verify는 Codex의 지정 R01-CODEX-VERIFY 지시서만 허용하고 `--approve-for-me`의 workspace-write/정상 승인 검토를 사용한다. 다른 공급자/다른 작업 파일은 거절한다. 일반 ask의 읽기 제한은 유지한다. 실행 검증에는 검사·캐시·빌드 산출물 쓰기가 필요하므로 읽기 검토 모드와 분리한다. 자동 승인 검토가 Windows 관리자 권한이나 보안 해제를 뜻하지 않는다. 기존 VS Code 세션 설정은 바뀌지 않는다.

실제 R01 전량 검증은 총괄이 직접 이관해 Core 기존 80개+성격 6시나리오, Compile, EditMode 21/21, PlayMode 4/4, Windows Build·10초 초기화 오류 0줄을 확인했다. verify 명령으로 같은 전체 검사를 중복 실행한 것은 아니며, 실행 옵션의 최소 명령 시험과 도구 검사 20/20으로 경로를 구분해 기록한다.

빈 최종 답과 도구 거절이 있는 공급자 SUCCESS는 유효한 보고서가 아니다. 브리지가 빈 최종 답을 실패로 처리하도록 고쳤다. Claude의 넓은 검토는 제한 시간 종료, Antigravity의 넓은 검토는 필요한 도구 거절로 미수락했다. 짧은 읽기 지시로 새 한정 검토를 제출받아 총괄이 실제 코드와 대조했다. 원 실패 로그는 보존한다.

2026-11-25 [GPT] 수정 이력: 연결/읽기 검토/실행 검증의 차이, 실제 재실행 결과·검증 모드·실패 응답 처리를 추가했다. 기존 16개 검사 기록에 새 4개 회귀를 더해 현재 20/20이다. 정상 Windows 격리 구현/관리자 초기화의 공식 설명은 [Windows sandbox](https://learn.chatgpt.com/docs/windows/windows-sandbox)를 참조했다.