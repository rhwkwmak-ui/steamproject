# R05 — 별도 주인공과 HD-2D 두 시점 구현

2026-11-25 [GPT] / 사용자: 옥토패스 참고 HD-2D·가까운 사선 주인공 추적↔탑뷰, 기술 선제 도입/총괄디렉터 위임

## 실제 연결한 기능

- Claude R03의 URP 17.6.0·디오라마·조명·그림자·Volume을 유지한다. 별도 엔진이나 카메라 패키지는 추가하지 않았다.
- 플레이어 도시에서 `leader-hero`라는 별도 주인공 Unit을 하나 생성한다. 주민 일꾼을 카메라 선택으로 주인공으로 바꾸지 않는다. 기존 인구/자원·일꾼 ID를 보존하고 빈 통행 칸에 생성한다.
- 우클릭으로 이동한다. 기존 고정 틱·A*·이동 보간·안정 ID·스냅샷을 재사용한다. 이동 중 저장/불러오기 후 같은 경로와 상태로 이어진다. 노동/건설 자동 배정·생산/해산에서 제외하고 저장 속 주인공 중복을 거절한다.
- 시작은 가까운 사선 추적이다. **F4 또는 화면의 시점 버튼**으로 탑뷰와 왕복한다. 탑뷰는 WASD/휠·건설 자동 배정을 유지하고 피사계 심도를 끈다. 전환은 미확정 배치/드래그를 정리하며 시간·진행 중 현장·명령·주인공 위치를 바꾸지 않는다.
- 대륙 지도에서 돌아올 때 원래 카메라 회전·위치·렌즈 상태를 복원한다.
- 주인공은 임시 보라색 도트 인물·금색 표식으로 구별한다. 버튼이 숨겨진 기존 toolbar에 들어가던 문제와 지도/외교 버튼의 폭·글자 겹침을 실제 캡처에서 발견해 고쳤다.

## 실제 검증

| 단계 | 결과 | 증거 |
|---|---|---|
| 독립 Core | 기존 89개 검사 + 6개 지도자 성격 시나리오 통과 | artifacts/r05-hero-views/core.log. 기존 총 95 표기와 같은 구성 |
| Unity Compile | 통과 | artifacts/unity/20261125-222341-e7b0794f-Compile |
| 최종 EditMode | **28/28** | artifacts/unity/20261125-222842-f91fa26f-EditMode |
| 최종 PlayMode | **6/6** | artifacts/unity/20261125-223738-73d7b0df-PlayMode |
| 최종 Windows Build | 통과 | artifacts/unity/20261125-223840-08e4d3ed-Build, builds/windows/build-receipt.json |
| 실제 플레이어 캡처 | 두 시점 PNG 생성·월드 검은 화면 검사 통과, GPT 이미지 확인 | artifacts/visual/r05-final-hero, artifacts/visual/r05-final-top |

새 EditMode 4개는 주인공 유일성·일꾼/자원 보존·해산 제한, 이동 중 정확한 저장 왕복과 후속 진행, 주인공 없는 이전 도시 복원, 서로 다른 ID의 주인공 중복 거절을 검사한다. 새 PlayMode 2개는 실제 UI 우클릭→주인공만 이동→카메라 추적, 모드 왕복→대륙 복귀→회전/시간/위치 보존을 검사한다. 마지막 화면 수정 후에는 버튼의 실제 부모와 표시 폭도 확인했다.

## 화면과 캡처 보완

[주인공 사선 추적](../../artifacts/visual/r05-final-hero/hero-follow.png), [탑뷰](../../artifacts/visual/r05-final-top/top-view.png).

처음 숨긴 플레이어에서 화면 버퍼 캡처가 실패했다(`artifacts/visual/r05-hero/Player.log`). 1차 렌더 텍스처 방식도 UI만 나오고 월드가 검어 수락하지 않았다(`r05-offscreen-hero`, `r05-offscreen-top`). 최종 방식은 URP의 명시적 SingleCameraRequest로 게임 카메라를 렌더하고 UI Toolkit의 별도 렌더 텍스처를 합성한다. 최종 world/ui 원본도 같은 폴더에 보존한다. 다른 창/데스크톱을 읽지 않는다. 도구는 검은 월드 캡처를 거절한다. 초기 실패 기록을 지우지 않았다.

캡처 기능은 `-capture`가 있을 때만 켜지고 평상시 게임에 추가 렌더 텍스처를 생성하지 않는다. 새 입력/구도는 기존 R03 위에 통합했으며 비교 캡처를 정식 미술 승인으로 쓰지 않는다.

## 파일 범위

- Core: 신규 `Sim/LeaderHero.cs`; 수정 SimDefinitions·GameSimulation·SimEvents·IntegratedWorld·CitySnapshot. 새 .meta는 Unity 생성.
- Presentation: 신규 `PrototypeBootstrap.Hero.cs`; GameDataLoader·CameraRig·PrototypeBootstrap·PlayerInputController·PrototypeMapView·PrototypeHud·GameText·RealmAtlas·FieldLens·LaunchCapture 수정.
- 검사: 신규 EditMode/LeaderHeroTests·PlayMode/HeroViewTests와 .meta.
- 도구: tools/capture-player.ps1 (숨긴 실행·검은 월드 검사).
- 문서: docs/39, 03·05·06·09·10·19·의존성/AI 장부, game/README·AGENTS·CLAUDE·작업판·이 보고·WORKLOG. 앞선 ART-VIEW 작업은 별도 WORKLOG 항목.

## 남은 범위

주인공의 레벨·장비·직접 전투·마법·보스, 부대 전투 AI, 본편 시민/행복·유지비·연구·장관·수송 교역·혼인/포로·승패·Steam은 후속이다. 이번 이동 속도·인구 비용·각도·줌·F4·즉시 전환은 프로토타입 선택이다. 종족/성별별 정식 주인공 원화·애니메이션과 가림 연출은 미완성이다. 프레임 비용·대규모 부하·사람 조작/가독성·최종 미술 평가는 미검증이다.

본성 함락만 패배라는 기존 방향을 바꾸지 않았다. 주인공 해산 제한은 사망/부활·패배 규칙을 확정하는 기능이 아니다. 저장 컨테이너 4/세계 3과 기존 콘텐츠 해시를 유지했다. 이전 저장에는 주인공이 없을 수 있어 화면 구성 시 하나만 추가한다.

## 다음 구현

[39 TECH](../../docs/39_기술도입과_실행계획_TECH-001.md)의 부대 점령/방어/휴식→교전/체력/유지비→주인공 성장 연결 순서로 진행한다. 다른 담당의 잠금과 변경을 보존한다. 이번 라운드에서 다른 CLI에 새 작업을 발송하거나 Git 커밋/푸시·구매·보안 해제를 수행하지 않았다.
