# 외교·대외신인도 작업 범위 — DIPLOMACY-20261124-Claude

Claude-diplomacy가 simulation-core·shared-docs 잠금을 가지고 작업한다 (2026-11-24 시작).

- 신규: game/Assets/Game/Core/Sim/DiplomacyDefinitions.cs, DiplomacyState.cs, DiplomacyEngine.cs, DiplomacyAI.cs, IntegratedWorld.Diplomacy.cs, DiplomacySnapshot.cs, Resources/Diplomacy.json, Presentation/DiplomacyPanel.cs, 테스트(tests/Core/DiplomacyTests.cs·DiplomacyFixture.cs·WorldBench.cs, EditMode/PlayMode 외교 검사), docs/35
- 연결 수정: IntegratedWorld.cs(관계 파사드·거래·시장 위험), WorldDefinitions.cs(diplomacy 필드), WorldSnapshot.cs(버전 2·v1 이전), IntegratedPersistence.cs(저장 스키마 3·콘텐츠 해시), IntegratedOverlay.cs(외교 탭을 패널로 위임), tests/Core/WorldTests.cs(픽스처에 외교 규칙 추가), tools/test-core.ps1
- 사용자 결정(2026-11-24): 외교·경제 전쟁 / 8개국 전체 관계망+AI 선제 전쟁 / 피침국 지원 4종 모두(대외신인도·호감도로 결정) / 단계적 제재
- 다른 담당은 위 파일을 동시에 수정하지 말아 주세요. 종료 시 WORKLOG 기록 후 잠금 해제.

## 2026-11-24 완료
구현·Core 80/80·Unity Compile/EditMode(18+보류1)/PlayMode 3/Build·플레이어 구동 확인. 상세 docs/35, WORKLOG. 잠금 해제함.
