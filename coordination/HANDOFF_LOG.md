# 다중 AI 이어하기 통합 인계 로그 (HANDOFF_LOG)

- 최종 갱신: 2026-12-07 KST / 작성: Antigravity (`R06-ZELDA-DIRECTOR-20261207` · `R06-HANDOFF-BACKUP-20261207`)
- 대상: 이 공유 폴더(`C:\STAEM_MAKER`)에서 이어서 작업할 모든 AI 에이전트(Claude Code, GPT/Codex, Antigravity 등) 및 개발자
- 필수 선행 열람: [AGENTS.md](../AGENTS.md) · [CLAUDE.md](../CLAUDE.md) · [WORKLOG.md](../WORKLOG.md) · [19 현재상태](../docs/19_현재상태.md) · [06 결정기록](../docs/06_결정기록_DEC-000.md)

---

## 1. 프로젝트 한눈에 보기 (2026-12-07 기준)

- **엔진·언어·파이프라인**: Unity `6000.6.10f1` (`C:\Program Files\Unity\Hub\Editor\6000.6.10f1\Editor\Unity.exe`) + C# + **URP 17.6.0** HD-2D 디오라마 파이프라인 (`D-014`, `D-016`, `D-021` 확정).
- **장르·시점**: 판타지 4종족(인간·엘프·드루이드·저그(가칭))·8지도자 실시간 국가 운영 + 주인공 현장 탐험/스킬 + 외교/국제 주식시장 통합 시뮬레이션. **옥토패스 참고 HD-2D**, **가까운 사선 주인공 추적 시점 ↔ 국가 운영 탑뷰(`[F4]`) 전환** 필수 (`D-019`).
- **최신 검증 기준선 (모두 통과 상태)**:
  - 독립 C# Core + 30분 벤치마크 (`tools\test-core.ps1 -Benchmark`): **103/103 통과** (8개국 평균 `0.0042ms/tick`, 30분 Gen0 GC `5회`)
  - 독립 참조 모듈 (`systems\ZeldaDirector\run-tests.ps1`): **60/60 통과** (`0.0031ms/tick`)
  - Unity Compile (`tools\unity-check.ps1 -Action Compile`): **통과** (경고·오류 0)
  - Unity EditMode (`tools\unity-check.ps1 -Action EditMode`): **29/29 통과**
  - Unity PlayMode (`tools\unity-check.ps1 -Action PlayMode`): **7/7 통과**
  - Windows 실행 빌드 (`tools\unity-check.ps1 -Action Build`): `builds\windows\LivingNationPrototype.exe` 생성 및 두 시점 자체 캡처(`artifacts\visual\r06-final-hero\hero-follow.png`, `artifacts\visual\r06-final-top\top-view.png`) 런타임 오류 **0건**

---

## 2. 마일스톤 누적 이력 (M1 → R06)

| 단계 / 라운드 | 담당 AI | 핵심 구현 결과 | 관련 보고서 / 정본 |
|---|---|---|---|
| **M1 ~ CORE-CONTROL** | GPT · Claude | 사각 격자 배치·채집·건설·A* 연결 영역·일꾼 가두기 방지·유한 국제 주식시장·8지도자 통합 월드 | [30 PROTO-002](../docs/30_1차프로토타입_PROTO-002.md), [32 PROTO-003](../docs/32_통합경제외교시장_PROTO-003.md) |
| **DIPLOMACY (D-018)** | Claude | 8개국 28쌍 관계망, 대외신인도, 단계적 단체 제재(경고→관세→금수), 외교·경제 전쟁, 피침국 지원 4종 | [35 DIP-001](../docs/35_외교시스템_대외신인도_DIP-001.md) |
| **FIELD-LEADERS & R01** | GPT | HD-2D 대륙 지도(`RealmAtlas`), 6가지 지도자 성격 협상(수락/역제안/거절), 저장 스키마 4 / 세계 버전 3, CLI 검증 복구 | [36 FIELD-001](../docs/36_HD2D대륙과_지도자성격_FIELD-001.md), [R01 복구](reports/R01-EXECUTION-RECOVERY.md) |
| **R02 자동 건설** | Claude · Antigravity · GPT | 유닛 미선택 건물 배치 → 유휴 일꾼 자동 배정(바쁜 채집 일꾼 미차출), 엘프 자체 마법 건설·저그 소모 건설 보존 | [R02 통합 보고](reports/R02-CONSTRUCTION-INTEGRATION.md) |
| **R03 HD-2D URP** | Claude · Antigravity | URP 17.6.0 전환, 2:1 투영을 보존한 3D 높이 지형·절벽·바위산 디오라마, 보케 피사계 심도·블룸·나무/양피지 9-slice UI | [R03 통합 보고](reports/R03-HD2D-INTEGRATION.md) |
| **R05 주인공·두 시점** | GPT | 별도 주인공(`leader-hero`) 생성·우클릭 이동·저장, 노동/해산 제외, `F4`/상단 버튼 사선 추적↔탑뷰 전환, 대륙 지도 복귀 보존 | [R05 보고](reports/R05-HERO-VIEWS.md), [39 TECH-001](../docs/39_기술도입과_실행계획_TECH-001.md) |
| **R06 젤다식 창발 월드·전술·영웅·장관** | Antigravity | ① 시간대/5기후/원소 화학 격자(화염·수분·증기·강풍·젖은 지형 연쇄 감전) ② 간접 전술(`구역 점령` 공물 요충지·`진지 방어`·`휴식·보급`), 후퇴 태세 토글, 국가 식량 연동 휴대 식량(`FieldRation`), 4종족 병종 소집·3단계 강화 ③ 주인공 스킬 4종(`Q/W/E/R`) 및 필드 랜드마크 3종(유적·성소·수분 약점 화염 드래곤 보스+성유물) ④ 시민 행복·기근 회복·`D-012` 본성 보호·4부 장관 위임 탭 ⑤ 왕관 주인공/병사/보스 도트·URP 점광원 3기·건물 가림 반투명 | [선행 감사](reports/ZELDA-DIRECTOR-AUDIT-20261125.md), [R06 통합 보고](reports/R06-ZELDA-DIRECTOR-INTEGRATION.md) |

---

## 3. 사용자 확정 규칙 vs 프로토타입 실험값 vs 미정 항목

### 3.1 사용자 확정 규칙 (임의 변경 금지)
- **기반**: Windows PC / Steam 상업 출시 목표, Unity `6000.6.10f1` + C#, 논리 사각 격자(`D-014`~`D-017`).
- **세계·종족**: 4종족(인간·엘프(무일꾼 마법 운영)·드루이드·`zerg`/"저그" **가칭 유지** `D-021`) × 남녀 지도자 2명 = 주요 8개국 (`D-008`, `D-017`, `D-021`).
- **승패·길이**: 정복·문화·경제 3종 승리(`D-005`), **본성 함락만 패배**(추가 거점 함락은 패배 아님, 한 판 목표 3~6시간 `D-012`).
- **시점·미술**: 옥토패스 참고 HD-2D, 주인공 사선 추적 ↔ 국가 운영 탑뷰 전환 필수(`D-019`), **URP 17.6.0 현행 적용**(`D-021`).
- **전투 태세·식량(`D-021`)**:
  - 부대 자율 후퇴는 **`[신중 후퇴 (체력 25% 이하 본성 귀환)]` ↔ `[결사항전 (명령 고수)]` 토글**(국가 기본 태세 + 개별 유닛 토글)로 제공.
  - 전투 병사는 **개인 휴대 식량(`FieldRation`)**을 보유·소모하며, `휴식·보급` 시 국가 단일 식량 재고(`Stockpile`의 `food`)에서 차감 보충.

### 3.2 프로토타입 실험값 (밸런스 튜닝 가능)
- 카메라 각도(사선 30° / 탑뷰 55°), 줌, 주인공·병사 이동 속도, 스킬 마나/쿨타임, 원소 반응 지속 시간, 화염 드래곤 수분 약점 배율(`1.55x`), 요충지 공물 주기, 4부 장관 실행 주기·비용.

### 3.3 아직 남아 있는 본편 미정/후속 과제
- 도시 밖 대륙 간 실제 병력 원정·수송선/보급 마차 연결 방식 및 적 성 함락 시 4가지 처분(`D-010`: 점령/괴뢰/약탈/파괴) 실전 연결.
- 지도자 간 정략결혼·포로·배신 동기 세부 규칙.
- 정복·문화·경제 3종 승리의 최종 달성 수식과 캠페인 엔딩 화면.
- 출시 전 제4종족(`zerg`/"저그")의 최종 고유 명칭 확정 및 상업 출시용 원화·음향·Steamworks SDK 연동.

---

## 4. 코드 아키텍처 및 폴더 소유 지도

- `game/Assets/Game/Core/Sim/` — Unity 참조가 전혀 없는 순수 C# 결정론 시뮬레이션 (`GameSimulation`, `IntegratedWorld`, `IntegratedWorld.Diplomacy`, `IntegratedWorld.Director`, `LeaderCouncil`, `LeaderHero`, `StockMarketSystem`, `WorldSnapshot`).
- `game/Assets/Game/Core/Director/` — R06 통합 디렉터 코어 (`DirectorDefinitions`, `WorldChemistrySystem`, `TacticalCommandSystem`, `HeroExpeditionSystem`, `CivicVitalityAndMinisterSystem`, `CameraDirectorMath`, `DirectorWorldCoordinator`).
- `game/Assets/Game/Presentation/` — URP HD-2D 디오라마·스프라이트·입력·UI Toolkit (`PrototypeBootstrap` + `.Hero` + `.Director`, `PrototypeMapView` + `.Director`, `DioramaStage`, `DirectorPixelArt`, `DirectorHudPanel`, `CivicMinisterPanel`, `IntegratedOverlay`, `DiplomacyPanel`, `RealmAtlas`, `IntegratedPersistence`).
- `game/Assets/Game/Resources/` — 데이터 정의 및 URP 셰이더 (`PrototypeConfig.json`, `IntegratedWorld.json`, `HighlandMap.json`, `Diplomacy.json`, `HighlandField.shader`, `PixelSpriteLit.shader`, `SpriteShadow.shader`, `OverlaySprite.shader`).
- `tests/Core/` — 독립 C# 고속 회귀 및 30분 벤치마크 (`ControlTests`, `WorldTests`, `DiplomacyTests`, `CourtTests`, `DirectorCoreTests`, `WorldBench`).
- `game/Assets/Game/Tests/` — Unity `EditMode` (29개) 및 `PlayMode` (7개) 자동 통합 검사.
- `tools/` — 협업 잠금(`coordination.ps1`), 코어 검사(`test-core.ps1`), Unity 배치 검사(`unity-check.ps1`), 자체 플레이어 캡처(`capture-player.ps1`), 문서 무결성(`check_workspace.ps1`), Git/GitHub 백업(`backup-github.ps1`).

---

## 5. 다음 AI가 절대 깨뜨리면 안 되는 회귀 계약 (Critical Invariants)

1. **`WORKLOG.md` 수정·삭제 절대 금지**: `WORKLOG.md`는 항상 파일 맨 끝에 Append만 수행한다. 기존 줄을 고치거나 덮어쓰지 않는다.
2. **문서 링크 규칙 (`tools\check_workspace.ps1`)**: 루트·`docs/`·`game/` 안의 `.md` 파일에서는 반드시 문서 위치 기준 **상대 경로**(`../artifacts/...`, `06_결정기록_DEC-000.md`)만 사용한다(`file:///` 절대 경로를 문서 안에 쓰면 `check_workspace.ps1` 링크 검사에서 실패함). 또한 `AGENTS.md`와 `CLAUDE.md`의 2행 이후 본문은 반드시 **100% 동일**하게 유지한다.
3. **저장 호환성 & `double` 비트 보존 (`IntegratedPersistence.cs`)**:
   - `Resources/*.json` 4개 파일(`PrototypeConfig.json`, `IntegratedWorld.json`, `HighlandMap.json`, `Diplomacy.json`)의 바이트가 바뀌면 `ContentHash`가 달라져 기존 저장 파일 로드가 거절된다. 불가피한 스키마 변경 시 반드시 버전 상향과 마이그레이션 경로를 함께 작성한다.
   - `WorldSnapshot` 안에 새로 추가하는 모든 `double` 필드는 `IntegratedPersistence.PreserveNumbers`에 등록해 IEEE-754 `Int64` 비트로 보존해야 저장 전후 시뮬레이션 미래가 100% 일치한다.
4. **기존 PlayMode / Core 테스트 계약 보존**:
   - `BootstrapSmokeTests`: 호스트 하위 `Camera` 컴포넌트 개수는 정확히 `1`개여야 한다.
   - `HeroViewTests`: `sim.Units` 안의 비주인공 유닛은 유휴 일꾼 `3`기여야 하므로, 전투 병사(`CombatUnit`)는 `sim.Units`에 섞지 않고 `world.Director.Tactical.Units`에서 독립 관리한다. 또한 `CameraRig.SetMode`는 1프레임 내 회전 변경과 대륙 지도(`RealmAtlas`) 닫기 후 정확한 회전 복원(`< 0.01°`)을 보장해야 한다.
   - `ControlTests` (24개): 채집 중인 바쁜 일꾼은 자동 건설 현장으로 차출하지 않으며(`WorkerBehavior.cs`), 현장 등록 순서 대기열 계약을 유지한다.
5. **잠금 및 단일 Unity 실행 규칙**:
   - 작업 전 `tools\coordination.ps1 -Action Status`로 다른 AI 점유 여부를 확인하고 `Claim` 후 작업, 종료 시 반드시 `Release`한다. 문서와 Git 인덱스를 함께 다룰 때는 반드시 `shared-docs` → `git-index` 순서로 잠금을 획득한다.
   - 같은 `game/` 프로젝트에 Unity 배치 프로세스(`unity-check.ps1`)를 **절대 동시 실행하지 말고 순차 실행**한다.

---

## 6. 다음 AI를 위한 추천 작업 시작 명령어

```powershell
# 1. 협업 잠금 상태 및 문서 무결성 확인
& .\tools\coordination.ps1 -Action Status
& .\tools\check_workspace.ps1

# 2. 독립 Core 103개 테스트 + 30분 벤치마크 (약 3초)
& .\tools\test-core.ps1 -Benchmark

# 3. Unity 순차 검증 (Compile -> EditMode -> PlayMode -> Build)
& .\tools\unity-check.ps1 -Action Compile
& .\tools\unity-check.ps1 -Action EditMode
& .\tools\unity-check.ps1 -Action PlayMode
& .\tools\unity-check.ps1 -Action Build

# 4. 두 시점 자체 화면 캡처
& .\tools\capture-player.ps1 -OutDir 'artifacts\visual\check-hero' -Name 'hero-follow' -Seconds 5
& .\tools\capture-player.ps1 -OutDir 'artifacts\visual\check-top' -Name 'top-view' -Seconds 5 -Extra @('-topView')
```

---

## 7. 다음 우선순위 백로그 (Next Steps)

1. **[P1] 대륙 8개국 군사 원정·수송 및 적 성 함락 4선택(`D-010`) 연결**: 도시 내부 전술 부대와 보급품을 대륙 지도(`RealmAtlas`) 경유 원정/방어에 연결하고, 적 거점 함락 시 점령·괴뢰화·약탈·파괴 선택과 외교 신인도(`D-018`) 파장을 통합.
2. **[P2] 정복·문화·경제 3종 승리 판정 및 캠페인 진행 HUD**: `D-005`/`D-012` 기준 3종 승리 진행률 트래커, 본성 함락 패배 처리, 엔딩/통계 화면 구현.
3. **[P3] 외교 심화(정략결혼·포로·동맹 배신 동기) 및 상업 출시 준비**: 지도자 관계 사건 심화, 제4종족 정식 고유 명칭 확정 반영, 사운드/최종 원화 교체 및 Steamworks 어댑터 분리 연결.


---

## 8. 2026-12-08 업데이트 (R07 — 4종족 12병종 고유 특성 & 다중 자원 특화 개조 + GitHub/Drive 백업)

- **인계 및 통합**: 사용자 확인(`D-022`)에 따라 직전 `GPT (CASUALRULE)` 작업분(`IntegratedWorld.RealmDirection.cs`, `RoyalCouncil.uss`, 왕국 집무실 국정 방침 카드)을 보존 통합하고, 그 위에 **4종족 × 3병종(근거리 전열·원거리 화력·종족 고유 정예 = 12병종 + 적성 약탈병 2종)**, **12종 문명식 고유 전술 특성**, **다중 자원(철·목재·석재·식량·금화) 투입 `★1→★5` 한계돌파 강화 및 3대 특화 개조 분기(`중장갑 방벽` / `화력·관통` / `기동·군량`)**, 14종 개별 도트·휘장·원거리 투사체 궤적·탑뷰 3병종 소집/수동 정예 해금 UI를 완성했다.
- **최신 통과 기준선**: Core **107/107** (`0.0041ms/tick`), Unity Compile, EditMode **45/45**, PlayMode **8/8**, Windows Build, 두 시점 자체 화면 캡처 오류 **0건** ([R07 통합 보고](reports/R07-RACIAL-UNITS-UPGRADES.md)).
- **백업 체계**: GitHub 원격(`origin` → `https://github.com/rhwkwmak-ui/steamproject.git` `main`) 푸시 및 로컬 `tools/hooks/post-commit`을 통한 Google Drive(`STAEM_MAKER/commits`) 자동 번들 백업이 연결되어 있다.


---

## 9. 2026-12-21 업데이트 (R08 — PC 해상도 설정창 · 104×104 이웃 나라 광역 맵 · 서기 연도 · SCV 채집 모션 · 문명식 건물/기술 UI · 자유 맵 시점)

- **사용자 피드백 6대 항목 반영 ([D-023](../docs/06_결정기록_DEC-000.md))**:
  1. **PC 창 크기 조절 & 설정창 (`DisplaySettingsModal.cs`, `ProjectSettings.asset`)**: `resizableWindow: 1` 활성화 및 상단 `[설정]`(`F10`) 모달에서 해상도(`1280×720`~모니터 기본)·창/보더리스/전체화면·UI 배율·카메라 이동 속도·가장자리 스크롤 설정 지원.
  2. **104×104 이웃 나라 광역 대륙 (`FieldLandscape.cs`, `PrototypeMapView.Neighbors.cs`)**: 기존 저장 해시(`Resources/*.json`)와 본국 `(0..31, 0..31)` 좌표를 보존한 채 `(-36..68, -36..68)` 격자로 디오라마를 확장하여 7개 이웃 왕국 성채·건물·실시간 일꾼·보로노이 국경선·국경 하천/석조 다리·클릭 외교 배너를 한 월드에 연결.
  3. **문명식 연도 표시 (`PrototypeHud.cs`)**: 상단 시간을 `"서기 N년"`으로 단순화.
  4. **스타크래프트 SCV식 일꾼 채집·운반 애니메이션 (`DirectorPixelArt.cs`, `PrototypeMapView.cs`)**: 자원 채집 중 곡괭이/도끼 스윙 + 미네랄 스파크/나무 파편 이펙트 및 복귀 시 5종 자원별 픽셀 화물(통나무·철 미네랄·금광석·석재·곡물) 운반 연출.
  5. **정책 자동 기능 비노출 & 문명식 `[건물 [F2]]` / `[기술 [F3]]` 도감 (`CivilizationCodexPanel.cs`, `IntegratedWorld.Director.cs`)**: 자동 정책 패널을 숨기고 픽셀 일러스트·효과·비용·원클릭 건설 배치/수동 기술 연구(`TryResearchTechnology`) 카드를 구현.
  6. **왕 추적 ↔ 캐릭터 없는 자유 맵 이동 시점 (`CameraRig.cs`, `PlayerInputController.cs`, `PrototypeBootstrap.Hero.cs`)**: 기본 왕 추적 시점, `Tab`(`F4`/상단 버튼) 즉시 자유 맵 전환(우클릭 드래그·WASD·광역 줌 `24f`), `M`(`캐릭터 없이 맵만 보기`) 순수 맵 탐색 모드(캐릭터 숨김 + 좌클릭 드래그 맵 이동) 제공.
- **최신 통과 기준선**: Core **108/108** (`0.0048ms/tick`), Unity Compile, EditMode **45/45**, PlayMode **8/8**, Windows Build, 3시점 자체 화면 캡처(`hero-follow.png` / `top-view.png` / `wide-neighbors.png`) 런타임 오류 **0건** ([R08 통합 보고](reports/R08-CIV-UX-NEIGHBORS.md)).

## 2026-12-21 [GPT] R09-COUNCIL-20261221
- D-024 적용. 직접 운영이 기본이며 위임 중에도 분야별 직접 선택과 부대 직접 명령을 보존한다. 저장 호환과 종족별 운영 회귀 테스트를 유지할 것.
- 코어 108개와 Unity 61개 통과. 압축 배포본 실행 결과는 docs/19_현재상태.md 참조. 다음은 장기 식량 수지, 국경 원정, ICU 줄바꿈 점검.


---

## 10. 2026-12-22 업데이트 (R09 — HD-2D 그래픽·UI 아트 고도화 & 블러드식 전투 건물 자동 출격 시스템)

- **구현 완료 ([D-024](../docs/06_결정기록_DEC-000.md))**:
  1. **HD-2D 그래픽 & UI 아트 업그레이드**: `PixelSpriteLit.shader` 4-tap 림 라이팅·청보라 그림자 틴트·수직 깊이 그라데이션, 완공 건물 화로 글로우 헤일로, 유닛 호흡 아이들 모션, 황동·흑요석 장식형 명령 독.
  2. **스타크래프트 유즈맵 '블러드' 전투 건물 시스템 (`CombatSpawnerSystem.cs`)**: 본성 병영·전선 병영·궁병 막사에서 주기적으로 병력을 자동 생성(Lv.1~3 증축, 상한 16기)해 사용자가 지정한 공격 구역(`[N]`) 표적 비콘으로 어택땅 집결·교전. 출격 게이지 바·흐르는 점선 진격로·병영 클릭 선택 연동.
- **검증 상태**: Core **109/109 통과** (`0.0040 ms/tick`, 30분 Gen0 `4회`). Unity 배치 `Compile`은 **Unity Hub 라이선스 토큰 만료(종료 코드 198)**로 차단되어 라이선스 갱신 후 `Compile` → `EditMode` → `PlayMode` → `Build` → 3시점 캡처 실행이 필요하다 ([R09 통합 보고](reports/R09-HD2D-BLOOD-SPAWNERS.md)).


---

## 11. 2026-12-22 업데이트 (R10 — 주인공 기본 제거 · 마린키우기식 영토 확장 · 성배 영웅 소환/조합 · 일꾼 자동 채집 · 고난의 시기)

- **구현 완료 ([D-025](../docs/06_결정기록_DEC-000.md))**:
  1. **주인공 기본 추적 제거**: `PrototypeBootstrap.Hero.cs`에서 기본 시작 시점을 `TopView`(마을 중심)로 변경.
  2. **성배 영웅 소환 & 조합 (`GrailHeroSystem.cs`, `GrailTribulationModal.cs`)**: 은성배(`1~3★`), 금성배(`2~4★`), 다이아 성배(`5★` 확정) 뽑기 및 영웅 2명 조합(성공 `+1★` / 실패 `-1★`).
  3. **고난의 시기 (`TribulationWaveSystem.cs`)**: 주기적(45s/40s) 외부 몬스터 습격, 3기마다 보스 출현, 격퇴 시 대량 자원 보상.
  4. **마린키우기식 영토 확장 (`TerritoryExpansionSystem.cs`)**: 1단계(반경 10칸) → 5단계(56칸) 개방.
  5. **일꾼 기본 자동 자원 채집 (`GameSimulation.AutoGatherIdleWorkers`)**: `IntegratedWorld.StartDirector`에서 자동 활성화(기존 `ControlTests 24/24` 계약 유지).
- **최신 통과 기준선**: Core **110/110** (`0.0036 ms/tick`, 30분 Gen0 `4회`). Unity 배치 검증/빌드는 Unity Hub 라이선스 갱신 후 실행 필요 ([R10 통합 보고](reports/R10-GRAIL-TRIBULATION-TERRITORY.md)).

## 2026-12-22 [GPT] ART-20261222
- 4종족 본성·지도자·전투/일꾼·전장·지도·HUD에 공용 시트 반영. 도트 원본 수정은 tools/illuminate.mjs 기준. 10 ART22와 19의 검증 표, coordination/reports/ART22 참조.
- 탑뷰 시작과 기존 주인공 추적 전환 모두 유지. 110+60+8 검사 통과. 후속은 대규모 전투와 방향별 동작, 시설별 생산 연출, 나머지 화면 통일.

## 2026-12-23 [GPT] REALM-20261223
- 19 및 27의 REALM-20261223 참조. Unity 6000.6.10f1 기준 Core 110, EditMode 67, PlayMode 9 통과. 캡처 재현은 -realmPanel patron -previewPatrons 또는 -realmPanel grail -previewHeroes 또는 -realmPanel build -previewDistricts 사용. 기본 플레이에 자동 구매 없음.
- 저장 호환용 기존 정의 지문을 유지한다. Districts.json과 Crown 시트는 tools/illuminate.mjs 및 GameDataLoader와 맞출 것. 다음은 전투 통합과 장기 검증.

## 2026-12-23 [GPT] JOINT-20261223
- 19·27의 JOINT 항목과 coordination/reports/Joint23 참조. 회귀 기준 110+75+10. 새 게임의 자동 병력은 위임 명령을 사용한다. 기존 저장의 직접 명령 표시는 보존한다. 편성 화면은 -realmPanel grail -previewHeroes, 습격 예시는 여기에 -previewRaid를 추가해 10초 캡처.
- 이전 자동 습격의 40초 고정 간격과 지수 성장은 폐기했다. 엘프·드루이드 장기 수비 임계값과 지형 이동을 다음 작업에서 확인한다.

## 2026-12-23 [GPT] STAGE1-20261223
- [단계별 구현 계획](../docs/40_데모점검과_단계별구현계획.md)과 19·27의 STAGE1을 확인한다. 1단계 자동 출격 저장 상태, 습격 예고와 피해 집계 회귀를 유지한다. 후속은 2단계 경제·위임이다.
- 장기 실험과 캡처는 coordination/reports/Stage1이다. 습격 격퇴 화면 재현은 -realmPanel grail -previewHeroes -previewRaid -previewReport로 첫 방어를 모의 진행한다. 플레이 시작 시 자동 지급하는 기능은 없다.


## 2026-12-23 [Antigravity] STAGE2-20261223 인계 완료
- 중단된 `GPT-Stage`의 미커밋 변경(`KingdomLedger.cs` 등)을 보존 인계하고 `PrototypeBootstrap.Economy.cs` 3탭(`자원 수지` / `시설 가동` / `장관 보고`) UI를 완성했다.
- 최신 통과 기준선: Core **110/110** (`0.0038ms/tick`), Unity Compile, EditMode **76/76**, PlayMode **11/11**, Windows Build 통과.
- 다음 작업은 [40 단계별 계획](../docs/40_데모점검과_단계별구현계획.md)의 **3단계(전장과 종족 성장: 영웅·몬스터 지형 경로, 혼잡 완화, 역할별 표식과 기술 진화 미리보기)**다.


## 2026-12-23 [Antigravity] STAGE3-20261223 완료
- 공용 `TerrainNavigator.cs`를 신설해 성배 영웅·고난 몬스터의 지형 우회, 도달 가능 외곽 스폰 탐색(`FindReachableBorderSpawn`), 몬스터 간 혼잡 완화(`ApplyPairSeparation`), 병력 구분 및 다음 `★` 진화 미리보기 UI를 구현했다.
- 최신 통과 기준선: Core **111/111** (`0.0038ms/tick`), Unity Compile, EditMode **76/76**, PlayMode **11/11**, Windows Build 통과.
- 다음 작업은 [40 단계별 계획](../docs/40_데모점검과_단계별구현계획.md)의 **4단계(국가 간 전쟁 연결)**다.


## 2026-12-23 [Antigravity] STAGE4-20261223 완료
- `NationWarFrontSystem.cs`를 신설해 외교 전쟁과 전장 전선 개설, 중립·동맹 오인 공격 차단, 중복 스폰·이중 전사 집계 방지, 주기적 보급비, 휴전 시 적병 정리·아군 본성 귀환을 연결했다.
- 최신 통과 기준선: Core **112/112** (`0.0039ms/tick`), Unity Compile, EditMode **76/76**, PlayMode **11/11**, Windows Build 통과.
- 다음 작업은 [40 단계별 계획](../docs/40_데모점검과_단계별구현계획.md)의 **5단계(지도자의 기억과 정복·문화·경제 승리 진행도/엔딩)**다.


## 2026-12-23 [Antigravity] STAGE5-20261223 완료
- `VictoryProgressSystem.cs`를 신설해 정복·문화·경제 3종 승리 진행도(프로토타입 실험 기준)·본성 함락 전용 패배 규칙 검증·외교 기억 요약(`LeaderMemorySummary`)을 경제/장관 보고창에 연결했다.
- 최신 통과 기준선: Core **113/113** (`0.0043ms/tick`), Unity Compile, EditMode **76/76**, PlayMode **11/11**, Windows Build 통과.
- 다음 작업은 [40 단계별 계획](../docs/40_데모점검과_단계별구현계획.md)의 **6단계(출시 후보 검증: 장기 완주·구버전 이전·해상도/입력·무안내 플레이·Steam 연동 점검)**다.


## 2026-12-23 [Antigravity] STAGE6-REVIEW-20261223 완료 — 2~5단계 종합 리뷰 및 결함 보완
- `TerrainNavigator`의 `Pathfinder` 첫 경유 칸(`routeScratch[0]`) 인덱싱 오류·본성 연결 구역(`RegionOf`) 외곽 스폰·`3×3` 본성 공성 사거리(`dist <= 2.95`)를 수정해 4종족 `SiegeEndurance` 장기 방어(21~24차 진행)를 복구했다.
- `WarFront`/`Victory` 이벤트 버퍼 직결 및 틱당 배열/리스트 GC 제거, 전선 통행 가능 칸 스폰 보정, 전쟁 중 아군 전사자 집계·직렬화(`CountedDeadUnitIds`), 영웅 평시 귀환 지형 우회·겹침 분리, 캠페인 승리 엔딩 헌장 모달(`ShowVictoryEnding`), 장관 위임 즉시 토글 버튼, 외교/교역소 지도자 기억 표시를 완성했다.
- 최신 통과 기준선: Core **114/114** (`0.0038ms/tick`, 30분 Gen0 `4회`), Unity [Compile](../artifacts/unity/20261223-225930-51ac2d8f-Compile/summary.json), [EditMode 76/76](../artifacts/unity/20261223-225949-e4f19b2d-EditMode/summary.json), [PlayMode 12/12](../artifacts/unity/20261223-230014-fc6d6ef0-PlayMode/summary.json), [Windows Build](../artifacts/unity/20261223-230037-c1791da1-Build/summary.json), 실행 캡처 [main.png](../artifacts/visual/review-polish-final/main.png) 및 누락된 신규 스크립트 `.meta` 10종 Git 추적 반영 완료.
- 다음 작업은 사람의 실제 3~6시간 완주 플레이 밸런스 점검, 외부 구버전 저장본 이전 대조, Steam 출시 연동 검증이다.

## 2026-12-28 [GPT] QA-20261228
- 19 및 [41 실행 검증](../docs/41_출시후보_실행검증.md) 참조. 구버전 입력을 직접 저장해 덮어쓰지 말 것. PrepareCampaign은 플레이 세션 경계에서만 호출한다. QA 재현 도구는 tools/check-release-screens.ps1 및 tools/test-demo-package.ps1이다. PlayMode의 경제 탭 버튼 동일성·포커스 회귀를 유지한다.


## 2026-12-28 [Antigravity] FUN-UPDATE-20261228 완료 — 5대 재미·완성도 고도화
- `Core/Director/KingdomProgressionSystem.cs`를 신설(선택 직렬화 `DirectorWorldSnapshot.Progression`으로 기존 저장 호환 및 `Resources/*.json` 해시 무변경 유지)해 초반 5장 성장 마일스톤, 4종족 고유 건물 시너지 및 정점 기술(`racial_apex` Lv.1~2), 지도자 성격별 6종 외교 사건, 4차+ 습격 변이 5종, 보스/승리 3지선다 고대 유물 축복 6종, 반복 플레이 캠페인 서약 4종을 구현했다.
- `PrototypeMapView.Vfx.cs`, `CameraRig.cs`, `PrototypeBootstrap.Progression.cs`로 스킬/영웅 충격파 버스트 풀, 감쇠 카메라 히트 셰이크, 피격 반동, 풀링 플로팅 데미지 팝업, 우측 상단 접이식 성장 목표 카드(`top: 104px`, 상단 바 비간섭 확인), 왕실 외교 사절 모달, 유물 축복 선택 모달을 연결했다.
- 최신 통과 기준선: Core **115/115** (`0.0036ms/tick`, 30분 Gen0 `4회`), Unity [Compile](../artifacts/unity/20261228-204207-5732c29b-Compile/summary.json), [EditMode 77/77](../artifacts/unity/20261228-204310-6bd7f885-EditMode/summary.json), [PlayMode 13/13](../artifacts/unity/20261228-204704-fb90a463-PlayMode/summary.json), [Windows Build](../artifacts/unity/20261228-204735-18a089bb-Build/summary.json), 라이브 캡처 [main.png](../artifacts/visual/fun-update-20261228/main.png).
- 다음 추천 작업: 전투 효과음/BGM 오디오 피드백 연동, 4종족 장기 밸런스 사람 실플레이 테스트, Steam 앱 연동 및 에셋 장부 최종 대조.


## 2026-12-28 [Antigravity] R30 완료 — 50° 쿼터뷰 3D 디오라마 전면 리메이크 및 다중 AI 아트 품질 시스템(ART-002)
- Claude R28/R29 미연결 자산(`diorama-kit.mjs`, `actors.mjs`)을 통합 확장(엘든링풍 5종 모델 추가 → 총 68종 3D 모델)하고 `DioramaKit.cs` + `DioramaSolid.shader`로 Unity URP 17.6.0 월드에 완전 연결했다.
- `CameraRig.cs` 기본 시점을 `Yaw 45° · Pitch 50°(47°~52°) · 줌 3.2~11.5`로 변경하고, `HighlandField.shader` 석판 광장/십자 도로, `CrownArt.cs` 앞/뒤 20프레임 JRPG 스프라이트 전환, 흑요석 슬레이트 & 고풍 황금 UI 리메이크를 적용했다.
- 다중 AI 공통 품질 시스템([45 ART-002](../docs/45_HD2D_아트품질_시스템표준_ART-002.md), 기준 컨셉아트 `docs/art/concept-references/`, `node tools/art-pipeline.mjs`, `tools/check-art-quality.ps1`)을 구축하고 `AGENTS.md`/`CLAUDE.md`에 동일 연결했다.
- 최신 통과 기준선: `check-art-quality.ps1` 통과, Core **116/116** (`0.0036ms/tick`), Unity Compile, EditMode **84/84**, PlayMode **14/14**, Windows Build 및 1280×720 라이브 캡처([main.png](../artifacts/visual/r30-final/main.png)·[ember.png](../artifacts/visual/r30-final/ember.png)) 육안 검수 완료.
- **다음 AI 작업 주의**: 시각 에셋 수정 시 반드시 `node tools/art-pipeline.mjs`로 일괄 생성 후 `tools/check-art-quality.ps1`을 통과하고 실제 Windows 캡처를 육안 대조할 것.


## 2026-12-29 [Claude] AUDIO-20261229
- 소리를 바꿀 때는 WAV를 직접 고치지 말고 tools/soundsmith.mjs를 고친 뒤 `node tools/soundsmith.mjs game/Assets/Game/Resources/Sound`로 다시 만든다. 재생 연결은 PrototypeBootstrap.Audio.cs에 있고 이벤트를 읽기만 한다.
- 기준선: Core 8묶음, EditMode 84/84, PlayMode 15/15, Windows 빌드 통과. 상세와 미검증 범위는 WORKLOG 참조.

## 2026-12-30 [Claude] FIRST-RAID-20261230
- 1차 습격 규칙은 TribulationWaveSystem.AssaultActive로만 켜진다. 2차 이후는 기존 규칙이다. 수치를 바꾸면 tests/Core/FirstRaidTests.cs가 무조작 패배와 배치 승리를 다시 확인한다.
- tests/Core/RealMapFixture.cs로 Unity 없이 실제 지도와 데이터의 전투를 몇 초 안에 측정할 수 있다. 상세와 미검증 범위는 WORKLOG 참조.
