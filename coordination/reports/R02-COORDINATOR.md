# R02 총괄 통합 검토

## 확인된 실행

- 초안 Core 81개와 지도자 6개 시나리오 통과. 별도 조사에서 작업 중인 일꾼의 채집 유지, 배정 없는 현장 취소 및 원비용 반환, 도달 불가 현장 뒤의 도달 가능한 현장 진행, 엘프 무인 배치와 소모형 일꾼 소모·비용 차감을 확인했다.
- Antigravity의 20:56 구현 패치를 접수했다. 5개 Presentation 파일의 실제 변경을 확인했다. Claude 통합 세션에서 Cell의 동등 비교 컴파일 오류를 수정했고, 21:07 두 번째 Unity Compile이 통과했다.
- 총괄의 20:59 EditMode 시도는 에디터의 로컬 Package Manager IPC 연결 전에 중단됐다. Claude가 Unity 잠금으로 진행하는 실행과 구별한다.

## 수정이 필요한 경계

총괄 검사에서 소모형 종족의 자동 배치에 지도 바깥의 극단 좌표가 들어오면 750ms 안에 반환하지 않는 문제를 재현했다. 좌표 검증 전에 접근 가능한 일꾼을 검색하며, 발판 둘레 계산에서 좌표가 넘친다. 자동 배치와 UI 미리보기에서 범위 확인을 일꾼 검색보다 앞에 두거나, 자원·유닛에 접근하기 전에 둘레 좌표 자체를 안전하게 범위 제한한다. 같은 명령이 지도 범위 오류로 반환되고 비용과 일꾼이 유지되는지 다시 검사한다.

- [Core 동작 검사](../../artifacts/r02-coordinator/construction-audit.log)
- [좌표 회귀 재현](../../artifacts/r02-coordinator/invalid-origin-audit.log)
- [UI 패치](../../artifacts/r02-coordinator/antigravity.patch)
- [통합 Compile](../../artifacts/unity/20261125-210749-f2fdd231-Compile/summary.json)

## 후속 검증

- 통합 시점 PlayMode 4/4 통과. 기존 지도·외교·시장·초기 구동을 검사하는 스위트의 결과다. 건설 미리보기와 효과의 사람 플레이 증거는 별도다.
- 좌표 문제의 후보 수정은 GridMap.CollectRing의 둘레를 long 연산으로 계산하고 실제 지도 경계로 제한한다. 작업 트리와 분리해 넓은 좌표 회귀 및 조작 20개 통과를 확인했다. 게임 소스 반영 상태와 구별한다.
- [PlayMode](../../artifacts/unity/20261125-210809-92fba42d-PlayMode/summary.json)
- [좌표 수정 후보 검증](../../artifacts/r02-coordinator/safe-ring-audit.log)

전체 Core 검사와 지도자 6개 시나리오도 작업 트리에서 분리한 좌표 수정 후보로 실행해 통과했다. 적용 전 해당 파일의 소유 상태를 확인하고 현재 코드와 자동 배치 경로를 재대조한다.

- [적용 검사까지 마친 좌표 수정 후보](../../artifacts/r02-coordinator/safe-grid-ring.patch)
- [수정 후보 전체 Core 결과](../../artifacts/r02-coordinator/safe-ring-full-core.log)

## 시스템 패치 통합 후 재검증

- Claude CLI의 구현 응답과 작업 트리 반영을 확인했다. 접근 불가 신규 현장은 비용 차감 전에 거절하고, 접수한 뒤 접근 경로를 잃은 현장은 다른 대기 현장을 막지 않는 R02 프로토타입 동작이다.
- 현행 코드에서 좌표 검증이 일꾼 검색보다 앞선다. 동일 재현이 범위 오류로 정상 반환하고 비용과 일꾼이 보존되는 것을 별도로 확인했다. 별도 GridMap 수정 후보는 적용할 필요가 없다.
- 현행 Core 89개 통과에 조작 24개가 포함된다. 지도자 시나리오 6개도 통과했다.
- [현행 Core 전체 결과](../../artifacts/r02-coordinator/current-full-core.log)
- [현행 범위 밖 재검사](../../artifacts/r02-coordinator/current-bounds-audit.log)
