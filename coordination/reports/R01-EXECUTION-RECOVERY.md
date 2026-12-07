# R01 실행 재개·PowerShell 차단 진단

2026-11-25 [GPT] / EXEC-DIAG-20261125

## 원인과 경계

기존 R01-CODEX-VERIFY 보고서의 오류는 PowerShell 스크립트 실행 정책이 아니다. PowerShell 시작 전에 Codex의 Windows 샌드박스가 `managed networking requires the elevated Windows sandbox backend`로 실패했다. 읽기 확인한 사용자 설정은 `windows.sandbox = "unelevated"`였다. 새 CLI 연결 성공과 이 세션의 명령 실행 가능 여부는 별개다.

저장 설정을 변경하지 않고 한 명령에 elevated 백엔드를 지정한 진단에서는 `.sandbox-bin` ACL/도움 프로세스 잠금 오류(SetNamedSecurityInfoW, 오류 5)가 추가로 나타났다. 이 경로를 전역 복구 완료라고 쓰지 않는다. 관리자 승인 초기화·네트워크/보안 설정 변경은 하지 않았다.

반면 정상 승인 검토 옵션 `codex exec --approve-for-me`를 사용한 제한된 새 CLI 작업은 명령 도구로 `Write-Output CODEX_EXEC_OK`를 실행해 종료 코드 0·실제 출력을 돌려줬다. 공급자 보고에서도 sandboxed execution 성공·추가 elevation 요청 없음이 확인됐다. 보안 우회 옵션은 쓰지 않았다. 이미 열려 있는 다른 Codex 세션의 실행 설정이 자동 변경된 것은 아니다.

## 실제 재실행

총괄의 사용 가능한 승인 실행 경로에서 R01 실행 검증을 이어받았다.

| 검사 | 결과 | 증거 |
|---|---|---|
| Core | 기존 80개 검사 + CourtTests 6개 성격 시나리오 통과, 전체 실행 종료 0 | tools/test-core.ps1 실제 실행, artifacts/core-tests의 새 실행 파일 |
| Compile | 통과 | artifacts/unity/20261125-201527-a5277338-Compile/summary.json |
| EditMode | 21/21 | artifacts/unity/20261125-201746-54ea63fc-EditMode/results.xml |
| PlayMode | 4/4 | artifacts/unity/20261125-201912-4c179b44-PlayMode/results.xml |
| Windows Build | 통과 | artifacts/unity/20261125-202148-617cb100-Build/summary.json |
| 플레이어 | 최신 빌드 10초 구동·초기화 오류 줄 0 | artifacts/team-r01/execution-recovery-20261125/player-result.json·Player.log |

실행 요약: artifacts/team-r01/execution-recovery-20261125/summary.json. 사용한 전용 Unity/플레이어만 정상 종료하거나 정해진 관찰 뒤 종료했다. 사람의 조작·최종 가독성·재미·성능을 통과했다고 해석하지 않는다.

## 연결 도구 수정

`tools/ai-team.cmd verify codex`를 추가했다. 지정된 R01-CODEX-VERIFY만 대상으로 workspace-write와 정상 automatic approval review를 사용한다. 일반 `ask`는 계속 읽기 검토다. 작업별 쓰기·명령 권한을 혼동하지 않는다. 소스/설정/사용자 저장 수정, 보안 해제·다른 사람의 프로세스 종료는 지시하지 않는다. verify의 전체 R01 재실행을 중복 수행하지는 않았으며, 실제 PowerShell 최소 명령과 본문의 총괄 검증·브리지 검사 20/20을 근거로 구분한다.

Antigravity 초기 넓은 검토는 공급자가 SUCCESS를 반환했지만 최종 답이 비어 있고 명령 도구가 거절돼 있었다. 이 응답을 유효한 검토로 수락하지 않았다. 비어 있는 성공 응답을 실패로 처리하는 회귀 검사를 추가했다. 짧은 파일 읽기 전용 지시로 다시 제출받았다.

Claude의 첫 전체 검토는 240초 제한으로 종료됐으며 보고서를 받지 못했다. 범위를 두 저장 파일로 줄인 검토는 정상 답을 제출했다. 연결 성공과 전체 검토 완료를 혼동하지 않는다.

## 다음 작업

- 최신 실행 기준선은 확보했다. 기존 차단 기록은 삭제하지 않는다.
- 간접 건설 요구의 UI/코어 격차는 확인됐지만 자동 인력 배정 정책은 구현 전에 정리해야 한다.
- 기존 대화 세션의 Windows 백엔드 초기화 문제 자체는 별도 상태로 남긴다. 작업 실행은 검증된 정상 승인 경로로 진행한다.