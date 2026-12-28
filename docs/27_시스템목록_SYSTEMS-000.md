# 27. 시스템 역할과 연결 — SYSTEMS-000

- 버전: 0.2 / 날짜: 2026-11-24 / 상태: 구현 경계와 후속 설계 안내
- 구조 정본: [ARCH](05_시스템아키텍처_ARCH-000.md). 게임 규칙 정본: [GDD](04_게임전체기획_GDD-000.md).

## 책임과 데이터

| 시스템 | 소유하는 것·입출력 | 현재 구현 |
|---|---|---|
| 지도·점유·배치 | 사각 칸·지형·노드·건물 ID·footprint | GridMap·GameSimulation, 건물로 일꾼 가두기 방지. 초기 PlacementWorld 회귀도 유지 |
| 시계·명령 실행 | 틱·프레임 예산·정지·배속 | SimClock, 같은 시간으로 8도시→생산→AI→시장 진행 |
| 유닛·경로·작업 | ID·위치·A*·연결 영역·상태·운반/재개·집결 | Claude Core/Sim 기반 이동·채집·건설·모집·환불·도달 가능 대체 명령 |
| 경제·노동 | 국가별 단일 Stockpile·실제 노동·생산/소비·효과 | ProductionSystem·RaceRule·FoodRecipe. 행복/출생/유지비는 후속 |
| 지도자·교역 | 성격·실제 재고·우호/신뢰/긴장·협정/대기 | IntegratedWorld 명령·LeaderDecisionSystem의 부족 요청/철회·외국 노동. 전쟁/혼인/장관/감정 확장은 후속 |
| 기업·금융 | 기초 가치/가격·유한 주식·시장 결제 자금·원가/손익·이력 | StockMarketSystem. 실제 생산/교역/위험·시드 난수·순주문·상한. 기업 현금흐름 회계는 후속 |
| 저장·콘텐츠 | ID 스냅샷·진행 중 상태·버전/해시·안전 쓰기 | CitySnapshot/WorldSnapshot + Presentation/IntegratedPersistence. 컨테이너 2/Core 1·정밀 수치 보존, 콘텐츠 변경은 거절하며 이전 미지원 |
| 표현·UI | 읽기 모델·입력→검증 명령·픽셀 그림/차트 | PrototypeBootstrap/Hud/MapView/InputController + IntegratedOverlay/Session. 정식 미술/접근성·사람 평가 미완료 |
| 전투·연구·승패·장관 | 임무·기술/예산·본성·승리 판정 | 미구현. 기존 본편 방향 보존 |
| Steam 어댑터 | 플랫폼·업적/Cloud | 미구현. 현재 저장 위치는 공유 작업 폴더, 출시용 경로 어댑터 필요 |
## 공통 연결 계약

UI·AI는 동일한 명령 경계로 요청한다. 코어가 현재 상태에서 검증하고 성공한 변경만 적용한다. 카메라/스프라이트가 자원이나 전투 판정을 소유하지 않는다. 필수 계산 순서는 명시적 호출로 보장하고, 확정된 결과 이벤트를 UI·효과음·알림에 전달한다. 전역 이벤트 버스로 실행 순서를 숨기지 않는다.

정의는 안정 ID를 가진 불변 데이터, 진행은 별도 상태다. ScriptableObject/JSON은 코어 정의로 변환해 검증하며 두 원본을 동시에 편집하지 않는다. 저장에는 GameObject·Transform 참조를 넣지 않는다. 세부 계약·저장 이전·성능 기준은 ARCH와 [테스트 계획](12_테스트계획.md)에 둔다.

## 수정 이력

2026-11-23 [GPT]: SOURCE-002 요청의 SYSTEMS 역할을 번호별 정본으로 신설. 현재 배치 골격과 향후 시스템을 구분했다.

2026-11-24 [GPT] 수정 이력: Claude 조작 기반과 SOURCE-004 통합의 실제 소유/구현 상태로 표를 갱신했다. 상세 불변식·한계는 [32](32_통합경제외교시장_PROTO-003.md), 실제 검사는 STATE를 따른다. 이전 표는 작업 전 archive에 보존했다.

## 추가 행 — 외교 (2026-11-24 [Claude])

| 시스템 | 소유하는 것·입출력 | 현재 구현 |
|---|---|---|
| 외교·대외신인도 | 국가별 신인도·전쟁 피로, 28쌍 호감/신뢰(방향)·긴장·협정·제재·전쟁·동맹 요청·외교 기록 → 검증된 외교 명령 | DiplomacyState/Engine/System/AI + Presentation/DiplomacyPanel. 외교·경제 전쟁, 단계적 단체 제재, 피침국 지원 4종, AI끼리 식량 교역. 실제 전투·혼인·지리는 후속 ([35](35_외교시스템_대외신인도_DIP-001.md)) |

위 표의 "지도자·교역" 행에서 "전쟁은 후속"은 외교·경제 전쟁까지 구현으로 갱신된다. 저장 행은 컨테이너 3/세계 2와 스키마 2 이전 지원으로 갱신된다.


## 추가 행 — 창발 월드·간접 전술·영웅 탐험·내정 장관 (2026-12-07 [Antigravity])

| 시스템 | 소유하는 것·입출력 | 현재 구현 |
|---|---|---|
| 창발 월드·기후/원소 | 시간대(새벽/낮/황혼/밤)·5종 기후·타일별 표면 원소(화염/수분/증기/상승기류/감전/마나/성역)·농장/시야/이동 배율 | `Core/Director/WorldChemistrySystem` + `DioramaStage`·`PrototypeMapView.Director`. 비 소화, 화염+수분→증기, 젖은 지형 번개 연쇄 감전, 기후별 생산 배율 반영 |
| 간접 전술·휴대 식량 | 전투 유닛·요충지 점령 진행/공물·간접 명령(`구역 점령`/`진지 방어`/`표적 집중`/`휴식·보급`)·후퇴 태세 토글·개인 휴대 식량(`FieldRation`)·3단계 업그레이드 | `Core/Director/TacticalCommandSystem` + `DirectorHudPanel`. `D-021` 확정 태세 토글(`신중 후퇴` ↔ `결사항전`) 및 국가 `Stockpile` 식량 연동 보급, 4종족 병종 소집. 도시 간 군사 원정/함락은 후속 |
| 영웅 탐험·성유물·보스 | 주인공 레벨/체력/마나/활력·원소 스킬 4종·필드 랜드마크 3종(유적/성소/화염 드래곤 보스)·전설 성유물 장착 | `Core/Director/HeroExpeditionSystem` + `DirectorPixelArt`·`DirectorHudPanel`. 비·수분 약점(`1.55x`) 보스 토벌 및 일회성 유적 보상(중복 수령 방지) |
| 시민 활력·4부 장관 | 행복도·식량 위기 4단계(`풍족`~`기근`)·본성 내구도 `>= 1` 보호(`D-012`)·경제/국방/과학/내정 4부 장관 예산 하한선 위임과 연구 단계 | `Core/Director/CivicVitalityAndMinisterSystem` + `CivicMinisterPanel`(`세계 집무실` 내 `내정 · 장관` 탭). 식량 확보 즉시 위기 완화 및 국고 하한선 미만 시 보류 사유 보고 |

위 첫 표의 "전투·연구·승패·장관: 미구현" 행은 R06 기준으로 **도시 내 간접 전술 교전·요충지 점령·영웅 스킬/보스·시민 활력·4부 장관/기초 연구 프로토타입 구현 완료**(도시 간 원정·함락 네 선택·세 승리 최종 엔딩은 후속)로 갱신된다. 저장은 컨테이너 4 / 세계 3을 유지하며 `WorldSnapshot.director`를 선택 필드로 함께 보존한다.


## 추가 갱신 — 4종족 12병종 역할·특성 및 다중 자원 특화 개조 (2026-12-08 [Antigravity])

| 시스템 | 소유하는 것·입출력 | 현재 구현 |
|---|---|---|
| 종족별 12병종·특성·특화 개조 | 병과 역할(`Melee`/`Ranged`/`Elite`)·12종 고유 패시브 특성(방진/관통/제압/회피/바람살/성운/재생/둔화/기병돌격/흡혈/부식/키틴질)·다중 자원 단계 강화(`★1~★5`)·3대 특화 개조(`BulwarkArmor`/`DeadeyeWeapons`/`SwiftVanguard`) | `Core/Director/DirectorDefinitions`·`TacticalCommandSystem` + `DirectorPixelArt`·`PrototypeMapView.Director`·`DirectorHudPanel`. `CombatUnitSnapshot`에 개조·상태 틱을 정수 필드로 직렬화해 저장 스키마 4 호환 유지 ([D-022](06_결정기록_DEC-000.md)) |


## 추가 갱신 — PC 설정창·104×104 이웃 나라 광역 지도·SCV 채집 연출·문명식 건물/기술 도감·자유 맵 시점 (2026-12-21 [Antigravity])

| 시스템 | 소유하는 것·입출력 | 현재 구현 |
|---|---|---|
| PC 화면·조작 설정창 | 해상도(`1280×720`~모니터 기본)·창/보더리스/전체화면·UI 배율·카메라 이동 속도·가장자리 스크롤 설정 및 `PlayerPrefs` 보존 | `Presentation/DisplaySettingsModal` + `ProjectSettings.asset`(`resizableWindow: 1`). 상단 `[설정]` 버튼 및 `F10` 단축키 연결 |
| 104×104 이웃 나라 광역 지도 & SCV 채집 연출 | 본국 `(0..31)` 보존 + `(-36..68)` 7개 이웃 왕국 지형/국경선/하천·교량/성채·건물·일꾼 실시간 투영·클릭 외교 배너, 일꾼 채집 스윙/스파크 및 5종 화물 운반 스프라이트 | `Presentation/FieldLandscape`·`PrototypeMapView.Neighbors`·`DirectorPixelArt`·`CameraRig`·`PlayerInputController`. `Tab` 왕 시점↔자유 맵 시점 및 `M` 캐릭터 숨김 순수 맵 탐색 모드 ([D-023](06_결정기록_DEC-000.md)) |
| 문명식 건물·기술 도감 및 수동 연구 | 종족별 건설 가능 시설 일러스트·효과·비용·배치 진입(`[건물 [F2]]`) 및 5대 기술 수동 연구(`[기술 [F3]]`), `"서기 N년"` 역사 연도 표시 | `Core/Director/CivicVitalityAndMinisterSystem.TryDirectResearchBranch`·`IntegratedWorld.Director.TryResearchTechnology` + `Presentation/CivilizationCodexPanel`·`PrototypeHud`. 자동 정책 패널은 기본 비활성화 |

## 2026-12-21 [GPT] 선택형 위임과 직접 지휘

| 플레이 상황 | 게임 동작 | 연결 지점 |
| --- | --- | --- |
| 정착과 통상 | 종족별 식량 시설 건설과 일손 배정, 수확 예상량, 수급에 따른 교역, 고대 유적 탐험 | IntegratedWorld.RealmDirection, ProductionSystem, LeaderCouncil |
| 군비와 확장 | 전열·사격·정예 편성, 요충지 확보, 식량 위기 시 신규 출병 보류 | TacticalCommandSystem, CivicVitalityAndMinisterSystem |
| 직접 개입 | 국정 위임 안에서 업무별 전환, 부대 직접 지휘와 자동 편제 복귀, F2·F3 직접 조작 | PrototypeBootstrap.Frontier, DirectorHudPanel, CivilizationCodexPanel |
| 저장 | 직접 맡은 국정 업무와 부대, 정예 선행 연구 여부 보존. 기존 2단계 저장은 기존 두 혜택 유지 | DirectorWorldSnapshot, CombatUnitSnapshot |


## 추가 갱신 — 블러드식 전투 건물 자동 출격 & HD-2D 림 라이팅·글로우 (2026-12-22 [Antigravity])

| 시스템 | 소유하는 것·입출력 | 현재 구현 |
|---|---|---|
| 전투 건물 자동 출격(블러드) | 본성·전선 병영·궁병 막사의 주기적 유닛 생성, `Lv.1~3` 증축, 전역/개별 공격 구역 지정, 자동 출격 토글, 최대 병력 상한 | `Core/Director/CombatSpawnerSystem` + `Presentation/PrototypeMapView.Director`·`DirectorHudPanel`·`PrototypeBootstrap.Director`. `DirectorWorldSnapshot.Spawners` 선택 필드 직렬화 ([D-024](06_결정기록_DEC-000.md)) |
| HD-2D 림 라이팅 & 화로 글로우 | 전 건물·유닛·나무 실루엣 4-tap 림 라이팅, 청보라 그림자 틴트, 완공 건물 따뜻한 글로우 헤일로, 유닛 호흡 모션, 황동·흑요석 명령 독 | `Resources/PixelSpriteLit.shader`, `Presentation/DirectorPixelArt`·`PrototypeMapView`·`DirectorHudPanel` |


## 추가 갱신 — 성배 영웅 소환/조합 · 고난의 시기 · 영토 확장 · 자동 채집 (2026-12-22 [Antigravity])

| 시스템 | 소유하는 것·입출력 | 현재 구현 |
|---|---|---|
| 성배 영웅 소환 & 조합 | 은(`1~3★`)/금(`2~4★`)/다이아(`5★` 확정) 성배 소환, `1~5★` 등급 배율, 영웅 2명 조합(`+1★`/`-1★`), 전장 자동 방어 교전 | `Core/Director/GrailHeroSystem` + `Presentation/GrailTribulationModal`·`PrototypeMapView.Director`. `F5` 모달 연결 ([D-025](06_결정기록_DEC-000.md)) |
| 고난의 시기 웨이브 | 게임 시간 주기별 외부 몬스터 자동 습격, 스테이지 스케일링·보스(3기 주기), 격퇴 시 단계별 자원 보상 | `Core/Director/TribulationWaveSystem` + `Presentation/GrailTribulationModal`·`PrototypeMapView.Director` |
| 영토 확장 & 자동 채집 | 제한된 초기 마을(1단계 반경 10칸) → 5단계(56칸) 확장, 유휴 일꾼 자동 채집 및 건설 명령 시 자동 전환 | `Core/Director/TerritoryExpansionSystem`, `Core/Sim/GameSimulation.AutoGatherIdleWorkers` |

## 2026-12-23 [GPT] REALM-20261223 수정 이력

데모 조정값이다. 본편 밸런스는 미확정이다.

- 하단 건설·교역·기술·외교·영웅·축복·군사에서 필요한 작업만 연다. 건설은 전체/기반 시설/식량/경제·복지·학술로 분류한다. 국정 위임은 선택 사항이다.
- 일반 부대는 본성 병영 14초, 전선 병영 10초, 궁병 막사 11초마다 한 명씩 자동 출격한다. 첫 출격은 더 빠르다. 상한에 도달하면 빈자리를 기다린다. 병영 증축은 간격을 줄인다. 새 병력 등급은 1 + 군사 연구 + 훈련 교범이며 병종 상한을 따른다. 기존 병력은 유지한다.
- 훈련 교범은 금화 80으로 한 차례 연구한다. 기본 18초, 학자 또는 학술원 하나로 12초, 둘 다 있으면 9초다. 기존 즉시 기술에는 적용하지 않는다.
- 성배 영웅은 고난의 습격에서 자동으로 싸운다. 불의 성기사 흡혈, 은월 궁수 저격, 폭풍 현자 연쇄 공격, 대지 거인 도발, 어둠의 암살자 마무리, 빛의 심판관 방어 관통, 천둥 드라군 연격, 물의 사제 영웅 치유, 수호룡 화염 광역 공격. 일반 병력의 점령 전투와 별도다.
- 축복 제단은 중복 없이 세 자리다. 소환 100금, 판매 확인 후 60금 회수. 솔은 공사 속도 +50%, 미르는 교범 연구 +50%, 이슬은 식량 수확 +25%, 루아는 수용량 +5, 바위는 유지비 미납 내구 피해 절반, 홍련은 일반 병력 공격력 +20%. 집사를 팔아 인구가 초과되거나 금화 여유 공간이 부족하면 판매를 막는다.
- 4종족 공용 시설 중 상단 시장은 식량 40을 남길 수 있고 금화 공간이 있을 때 12초마다 식량 4를 금화 9로 바꾼다. 햇살 온실은 12초마다 기본 8식량을 자동 생산한다. 공중목욕탕은 최대 두 개까지 목표 행복도에 각 6을 더한다. 학술원은 연구 가속이 중첩되지 않는다.

## 2026-12-23 [GPT] JOINT-20261223 수정 이력

이 항목이 같은 날짜 REALM의 전투 분리 규칙을 대체한다. 아래 수치는 데모용이다.

- 영웅 창(F5)에서 부대 동행과 본성 사수를 바꾼다. 동행 중에는 근처 출격 병력을 따라가며 적 전투 유닛을 공격한다. 사수 중에는 본성 인근에서 교전한다. 영웅의 기존 특성과 병사 치유를 적용한다. 중상 시 영웅은 본성에서 12초 회복한다.
- 습격 시 성배 영웅은 본성에 가장 가까운 위협을 막는다. 자동 출격 부대는 귀환 후 요격하고 평시에는 원래 작전을 재개한다. 수동 이동 명령은 덮어쓰지 않으며 집중 공격·후퇴·보급을 우선한다. 비행 여부와 관계없이 영웅과 몬스터의 이동은 현재 직선 이동이다.
- 몬스터가 본성까지 접근하면 수비병이나 영웅과 맞서고, 막는 유닛이 없으면 2초마다 본성에 피해를 준다. 석공은 미납 피해와 공성 피해를 낮춘다. 본성은 반경 5칸을 자동 사격한다. F5에서 목재로 내구도 40을 수리한다. 함락 시 시뮬레이션은 정지하고 재시작 및 저장 불러오기를 제공한다. 내부 내구도 하한은 1로 유지하고 함락 상태를 별도로 저장한다.
- 첫 자동 습격은 45초에 발생한다. 이후 격퇴 시 휴식은 180초에서 시작해 30초씩 늘어나 최대 360초다. 고난 즉시 시작은 별도로 가능하다. 28% 복리 체력·공격 상승을 완만한 증가식으로 조정했다. 단계·회복 시간·영웅 명령·공격 대기시간·함락 여부를 저장한다.

## 2026-12-23 [GPT] STAGE1-20261223 수정 이력
- 상단 습격 버튼에서 평시 예상 시간과 본성 내구도, 전투 중 생존한 적의 수를 확인한다. 해당 버튼과 F5는 같은 창에서 보스와 예정 규모, 실시간 피해, 직전 격퇴 피해를 보여준다.
- 피해는 수리로 상쇄되기 전의 본성 타격 누계로 집계한다. 진행 중·직전 피해 및 보고 유무는 TribulationSnapshot에 저장한다. 자동 출격 기본값은 새 게임에서만 켠다. 세부 기준은 40 문서에 기록했다.


## 추가 갱신 — 2단계 장기 경제 장부·시설 가동·장관 보고 UI (2026-12-23 [Antigravity])

| 시스템 | 소유하는 것·입출력 | 현재 구현 |
|---|---|---|
| 왕국 경제 장부 & 보고창 | 최근 60초 자원 유입/지출·분당 순증감·식량 예상 고갈·예정 군사/건물 유지비·민심 4요인 분해·시설 중단/보류 사유·장관 위임 보고 | `Core/Sim/KingdomLedger`·`Stockpile`·`WorldSnapshot` + `Presentation/PrototypeBootstrap.Economy`·`PrototypeHud` (상단 자원 슬롯 클릭 진입) |


## 추가 갱신 — 3단계 전장 지형 경로·혼잡 완화·진화 미리보기 (2026-12-23 [Antigravity])

| 시스템 | 소유하는 것·입출력 | 현재 구현 |
|---|---|---|
| 전장 지형 경로 & 혼잡 완화 | 성배 영웅·고난 몬스터의 A* 지형 우회, 막힌 다리 대기/재개통 복귀, 도달 가능한 외곽 스폰 탐색, 몬스터 간 겹침 분리 | `Core/Director/TerrainNavigator`·`GrailHeroSystem`·`TribulationWaveSystem` + `Core/Sim/IntegratedWorld.Director` |
| 병력 구분 & 진화 미리보기 | 신규 병력 vs 정예·진화 병력 구분 및 다음 `★` 단계 체력·공격·방어 증가량 미리보기 | `Presentation/DirectorHudPanel` |


## 추가 갱신 — 4단계 국가 간 전쟁 단일 전선 연결 (2026-12-23 [Antigravity])

| 시스템 | 소유하는 것·입출력 | 현재 구현 |
|---|---|---|
| 국가 전쟁 전선 & 휴전 귀환 | 외교 전쟁 적국 1곳 전선 개설, 중립/동맹 오인 공격 차단(`CanNationAttack`), 중복 스폰·이중 손실 방지, 전선 보급비, 휴전 시 적 정리 및 아군 본성 귀환 | `Core/Director/NationWarFrontSystem`·`TacticalCommandSystem` + `Core/Sim/IntegratedWorld.Director` + `Presentation/PrototypeBootstrap.Economy` (`WarFrontSnapshot` 선택 필드) |


## 추가 갱신 — 5단계 3종 승리 진행도 & 지도자 기억 요약 (2026-12-23 [Antigravity])

| 시스템 | 소유하는 것·입출력 | 현재 구현 |
|---|---|---|
| 캠페인 승리 진행도(프로토타입) | 정복/문화/경제 3종 승리 진행도(%)·세부 조건·달성 이벤트 및 본성 함락 전용 패배 불변식 | `Core/Director/VictoryProgressSystem` + `Core/Sim/IntegratedWorld.Director` + `Presentation/PrototypeBootstrap.Economy` (`VictorySnapshot` 선택 필드) |
| 지도자 기억 요약 | 배신·파기 경계·전쟁·동맹·불가침·교역 협정·불신·재건·제재 기억의 한국어 요약 표시 | `Core/Sim/IntegratedWorld.LeaderMemorySummary` + `Presentation/PrototypeBootstrap.Economy`·`DiplomacyPanel`·`PrototypeBootstrap.Commands` |


## 추가 갱신 — 종합 코드 리뷰 보완·승리 헌장 엔딩·장관 즉시 위임 조작 (2026-12-23 [Antigravity])

| 시스템 | 소유하는 것·입출력 | 현재 구현 |
|---|---|---|
| 캠페인 승리 엔딩 헌장 & 장관 즉시 위임 | 승리 달성 시 연대기 에필로그·통계·계속 통치/새 왕국 시작 모달(`campaign-victory-modal`), 장관별 위임 ON/OFF 및 방침 즉시 전환 | `Presentation/PrototypeBootstrap.Economy`·`PrototypeBootstrap` |
| 지형 경로 코너 우회 & 전선 안전 보강 | `Pathfinder` 첫 경유 칸(`routeScratch[0]`) 정렬, 본성 연결 구역(`RegionOf`) 외곽 스폰, `3×3` 본성 외곽 공성 판정, 전선 통행 가능 칸 보정 및 아군 전사 ID 직렬화 | `Core/Director/TerrainNavigator`·`TribulationWaveSystem`·`NationWarFrontSystem`·`TacticalCommandSystem`·`GrailHeroSystem` |


## 추가 갱신 — 5대 재미·완성도 고도화 (2026-12-28 [Antigravity])

| 시스템 | 소유하는 것·입출력 | 현재 구현 |
|---|---|---|
| 초반 5장 마일스톤 & 성장 안내 | 실제 성취 기반 5단계 목표·보상, 우측 상단 접이식 성장 카드·바로 실행 버튼 | `Core/Director/KingdomProgressionSystem` + `Presentation/PrototypeBootstrap.Progression` (`DirectorWorldSnapshot.Progression` 선택 필드) |
| 종족 고유 교리 & 정점 기술 | 4종족 건물 시너지(`RacialSynergyCount`) 및 전용 정점 기술(`racial_apex` Lv.1~2), 전투/출격/재생/포병 실시간 배율 | `Core/Director/KingdomProgressionSystem`·`TacticalCommandSystem`·`CombatSpawnerSystem` + `Core/Sim/IntegratedWorld.Director` + `Presentation/CivilizationCodexPanel` |
| 전투 스킬 VFX & 타격감 | 스킬 4종·성배 영웅 9종 충격파/광선 버스트 풀, 카메라 히트 셰이크, 피격 스쿼시 반동, 풀링 플로팅 데미지 팝업 | `Presentation/PrototypeMapView.Vfx`·`PrototypeMapView.Director`·`CameraRig`·`PrototypeBootstrap.Progression` |
| 왕실 외교 사건(지도자 성격) | 6종 성격별 외교 사건·3지선다 선택지 및 실제 외교 수치/자원/사기 반영 | `Core/Director/KingdomProgressionSystem` + `Core/Sim/IntegratedWorld.Director` + `Presentation/PrototypeBootstrap.Progression` |
| 후반 변이·유물 축복·캠페인 서약 | 4차+ 습격 변이 5종, 보스/승리 3지선다 유물 축복 6종(중첩), 반복 플레이 서약 4종 | `Core/Director/KingdomProgressionSystem`·`TribulationWaveSystem` + `Presentation/GrailTribulationModal`·`PrototypeBootstrap.Economy`·`IntegratedSession` |
