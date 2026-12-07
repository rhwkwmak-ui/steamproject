# R02-ANTIGRAVITY-CONSTRUCTION-READONLY — 범위 축소 재발송

원 지시서: coordination/tasks/R02-ANTIGRAVITY-CONSTRUCTION.md. 첫 발송(2026-11-25 11:48 UTC)은 셸 명령 도구가 헤드리스 모드에서 자동 거절되어 빈 응답으로 끝났다. 이번에는 아래 파일만 내장 파일 읽기로 읽는다.

Read-only UI review. Use only built-in file reading. Do not use Bash, PowerShell, shell/command tools, search commands, Unity, or file-writing tools. Return the full report in your final response. If a needed observation cannot be verified with file reading alone, say so.

Read these existing files directly:
C:\STAEM_MAKER\coordination\tasks\R02-ANTIGRAVITY-CONSTRUCTION.md
C:\STAEM_MAKER\game\Assets\Game\Presentation\PlayerInputController.cs
C:\STAEM_MAKER\game\Assets\Game\Presentation\PrototypeBootstrap.cs
C:\STAEM_MAKER\game\Assets\Game\Presentation\PrototypeMapView.cs
C:\STAEM_MAKER\game\Assets\Game\Core\Sim\GameSimulation.cs (PlaceBuildingAuto, HasCrew, DispatchCrews, CancelConstruction 부분만 참고)

현재 미커밋 초안은 ConfirmPlacement가 sim.PlaceBuildingAuto(def.Id, origin)을 호출하고, 결과 안내와 건물 상세에 "자동 건설 중 / 일꾼 이동 중 / 인력 대기"를 표시한다.

In Korean, report: (1) 원 지시서의 수락 기준(유닛 미선택 배치, 대기→착공, 취소) 대비 현재 Presentation 결함, (2) 현장 위 상태 표시가 지도에 실제로 있는지/없는지와 가장 작은 추가 방법, (3) 엘프(selfConstruction) 문구·비용 부족·배치 불가·취소 안내 누락. 메서드/줄 근거를 붙인다. 최대 5건, 700단어. Do not change code, claim a live Unity observation, or append WORKLOG.
