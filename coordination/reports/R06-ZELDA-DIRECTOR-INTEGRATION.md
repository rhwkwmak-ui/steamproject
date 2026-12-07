# R06 — 젤다식 창발 월드·간접 전술·영웅 탐험·내정 장관 통합 및 HD-2D 고도화 보고서

- 날짜: 2026-12-07 KST / 담당: Antigravity (사용자 총괄디렉터 위임) / 작업 ID: `R06-ZELDA-DIRECTOR-20261207`
- 선행 점검 보고서: [ZELDA-DIRECTOR-AUDIT-20261125.md](ZELDA-DIRECTOR-AUDIT-20261125.md)

## 1. 사용자 직접 결정 반영 (D-021)

1. **부대 자율 후퇴 규칙 (`D-009` 해소)**: `[신중 후퇴 (체력 25% 이하 시 본성 귀환)]` ↔ `[결사항전 (명령 고수)]` 양방향 **토글**을 국가 기본 태세와 개별 병사 상태 카드 모두에 구현했다.
2. **전투 유닛 식량 스탯 (`SOURCE-005`)**: 병사가 개인 **휴대 식량(`FieldRation`)**을 보유해 시간당 소모하며, 고갈 시 탈진(이동·공격력 저하)되고 `휴식·보급` 명령 시 국가 단일 재고(`Stockpile`의 `food`)에서 차감 보충되도록 연결했다.
3. **URP 17.6.0 파이프라인 (`R03` 보류 항목 해소)**: 사용자 결정(`일단 적용해봐`)에 따라 URP 17.6.0 디오라마 파이프라인을 정식 적용 유지하고, 시간대(새벽/낮/황혼/밤)·5종 기후 조명 전환과 본성 화톳불·주인공 랜턴·랜드마크 3종 점광원(Point Light)을 추가했다.
4. **제4종족 명칭**: `zerg` / `"저그"` **가칭 유지**를 확정 반영하고, 4종족 고유 전투 병종(`왕국 보병` / `은빛 파수꾼` / `가시나무 수호자` / `갑각 돌격체(가칭)`)을 모두 구현했다.

## 2. 라이브 통합 시스템 구성

- **Core (`game/Assets/Game/Core/Director/` & `Core/Sim/IntegratedWorld.Director.cs`)**:
  - `WorldChemistrySystem`: 새벽/낮/황혼/밤 주기, 맑음/비/안개/강풍/뇌우 기후, 화염·수분·증기·상승기류·젖은 지형 연쇄 감전·마나 공명·성역 빛의 격자 상호작용 및 농장 수확·시야·속도·명중 배율 연결.
  - `TacticalCommandSystem`: `구역 점령(어택땅)`(요충지 반경 내 이탈 방지 및 주기적 철·금화 공물), `진지 방어`, `표적 집중`, `휴식·보급`(국가 식량 원장 연동), 종족별 병사 소집, 3단계 장비 업그레이드, 기본/개별 후퇴 태세 토글, `SOURCE-005` 유닛 상태 카드 조회.
  - `HeroExpeditionSystem`: 원소 화학 연계 영웅 스킬 4종(`왕의 깃발 [Q]` / `돌풍 베기 [W]` / `청우의 기도 [E]` / `뇌광 각인 [R]`), 호기심 랜드마크 3종(`고대 대장간 유적` / `바람마루 정령 성소` / `화염 드래곤의 제단` — 비·수분 약점 `1.55x` 피해 및 전설 성유물 보상).
  - `CivicVitalityAndMinisterSystem`: 행복도 관성, 식량 위기 4단계(`풍족 → 주의 → 배급제 → 기근`)와 식량 확보 즉시 회복 경로, `D-012` 본성 내구도 최소 1 보호, 국고 하한(`ReserveFloor`)을 존중하는 경제·국방·과학·내정 4부 장관 자동 위임 및 보류 사유 보고.
  - `CameraDirectorMath` & `DirectorWorldCoordinator`: 건물 뒤 유닛 가림 반투명 컷아웃 수식 및 결정론적 스냅샷(`WorldSnapshot.director` + IEEE-754 `double` 비트 완벽 보존, 기존 `Resources/*.json` 콘텐츠 해시 무변경).
- **Presentation (`game/Assets/Game/Presentation/`)**:
  - `DirectorPixelArt`: 왕관·망토·검 주인공 4프레임, 4종족 병사 + 침략자 4프레임, 유적·성소·화염 드래곤 제단·점령 봉화대 깃발·원소/기후 입자의 절차 도트 생성 및 `Dispose` 해제.
  - `DioramaStage` & `PrototypeMapView.Director`: 시간대·날씨 광원 색온도 보간, URP 점광원 3기, 병사 체력/휴대 식량 이중 게이지, 드래곤 보스 체력/수분 약점 게이지, 전경 건물 반투명 처리.
  - `DirectorHudPanel` & `CivicMinisterPanel`: 상단 기후·민심 배지, 시점별 하단 전술/영웅 커맨드 독, 좌하단 병사 상태·업그레이드·태세 카드, `세계 집무실` 내 `내정 · 장관` 탭.
  - **시각 검수 후 즉시 교정한 UI/배치 결함**: 1차 캡처 검수에서 과학 장관 연구 완료 토스트(`top: 60`)가 상단 버튼 막대를 가리던 현상을 `top: 104`로 분리하고, 초기 호위병 2기가 본성 중앙 좌표로 모여 지붕 위에 겹치던 현상을 본성 정문 좌우 호위 진지(`guardSpot1`, `guardSpot2`)로 정돈해 재검증했다.

## 3. 실행 검증 증거

| 구분 | 결과 | 증거 경로 |
|---|---|---|
| Core 독립 C# + 30분 벤치마크 | **103/103 통과** (기존 95 + Director 8), 8개국 틱 평균 `0.0042ms`, Gen0 `5회` | `tools/test-core.ps1 -Benchmark` |
| 독립 참조 러너 | **60/60 통과**, 18,000틱 평균 `0.0031ms` | `artifacts/zelda-director/summary.json` |
| Unity Compile (`6000.6.10f1`) | **통과** (경고/오류 0) | `artifacts/unity/20261207-211330-c509c57a-Compile/summary.json` |
| Unity EditMode | **29/29 통과** (스냅샷 결정론·원소·태세·식량 통합 검사 포함) | `artifacts/unity/20261207-211348-63c739ea-EditMode/summary.json` |
| Unity PlayMode | **7/7 통과** (F4 시점별 커맨드 독·병사 소집·태세 토글·내정 장관 탭 포함) | `artifacts/unity/20261207-211413-12d0ddd6-PlayMode/summary.json` |
| Windows Build | **통과** (`builds/windows/LivingNationPrototype.exe`) | `artifacts/unity/20261207-211444-4ed26425-Build/summary.json` |
| 자체 화면 캡처 (주인공 / 탑뷰) | 두 시점 PNG 직접 육안 검수 완료, `Player.log` 런타임 오류 **0건** | `artifacts/visual/r06-final-hero/hero-follow.png`, `artifacts/visual/r06-final-top/top-view.png` |

## 4. 검증 경계 (미실행·후속 구분)

- 위 수치(스킬 마나·쿨타임, 병종 공방·식량 소모율, 보스 체력·수분 약점 `1.55x`, 장관 주기·비용)는 조정 가능한 **프로토타입 실험값**이며 본편 최종 밸런스 확정이 아니다.
- **미검증**: 사람의 실제 장시간 플레이 조작감·전투 재미 평가, 3~6시간 한 판 캠페인 템포, 대규모 병력 교전 시 GPU/CPU 프레임 시간, 상업 출시용 최종 원화·음향 자산.
