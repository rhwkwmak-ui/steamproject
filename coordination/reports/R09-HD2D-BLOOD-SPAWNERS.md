# R09 통합 보고 — HD-2D 그래픽·UI 아트 고도화 및 스타크래프트 블러드식 전투 건물 자동 출격 시스템

- **작업 ID**: `R09-HD2D-BLOOD-20261222`
- **담당**: `[Antigravity]`
- **관련 결정**: [D-024](../../docs/06_결정기록_DEC-000.md)
- **상태**: Core 구현 및 **109/109 통과** 완료 · Presentation/Shader/UI 구현 완료 · **Unity 배치 검증은 Unity Hub 라이선스 토큰 만료(종료 코드 198)로 대기 중**

---

## 1. 구현 완료 내역

### A. HD-2D 그래픽 및 UI 아트 완성도 향상 (건물·유닛 공통)
1. **`PixelSpriteLit.shader` HD-2D 조명 업그레이드**:
   - 모든 건물·나무·주인공·일꾼·병사 스프라이트에 적용되는 **4-tap 실루엣 림 라이팅(`_RimStrength`)**을 추가해 지형 대비 입체감을 강화.
   - 그림자 영역에 탁한 회색 대신 **차분한 청보라빛 바운스 틴트(`shadeTint`)**를 적용하고, 상단 지붕/머리 쪽이 살짝 더 밝은 **수직 깊이 그라데이션(`heightBoost`)**을 반영.
2. **건물·유닛 디테일 및 살아 있는 모션 (`PrototypeMapView.cs`, `DirectorPixelArt.cs`)**:
   - 완공된 성·집·창고에 **따뜻하게 일렁이는 HD-2D 화로/창문 글로우 헤일로(`WarmGlowHalo`)**를 추가.
   - 정지해 있는 왕과 일꾼에 미세한 **호흡 아이들 바운스(`idleBob`)**를 부여해 화면이 살아 숨 쉬도록 개선.
   - 신규 HD-2D 픽셀 아트 추가: **전선 병영(`ForwardBarracksSprite`, 48×46 석조·붉은 기와·철창·쌍 화로·깃발)**, **궁병 막사(`RangedOutpostSprite`, 44×50 망루·푸른 지붕·등불)**, **공격 구역 표적 비콘(`AttackZoneBeacon`, 32×32)**, **점선 진격로 도트(`PathDashDot`)**.
3. **황동·흑요석 장식형 UI 프레임 (`DirectorHudPanel.cs`)**:
   - 하단 전술/영웅 명령 독에 베벨 황동-금색 테두리(`brassGold`), 둥근 모서리, 깊은 흑요석 배경, 구분선(`bloodSpawnerRow`)을 적용해 판타지 HD-2D 아트 톤으로 통일.

### B. 스타크래프트 유즈맵 '블러드(Blood)' 방식 전투 건물 자동 출격 & 공격 구역 시스템
1. **Core 시뮬레이션 (`Core/Director/CombatSpawnerSystem.cs`)**:
   - **전투 건물 종류**: 본성 병영(`CastleKeep`, 게임 시작 시 서북 광맥 요충지 대상으로 자동 배치), 전선 병영(`ForwardBarracks`, 목재 60·석재 30·금 80, 10초 주기 근접 출격), 궁병 막사(`RangedOutpost`, 목재 70·석재 25·금 95, 11초 주기 원거리 출격).
   - **주기적 유닛 생성 & 안전 상한**: 건물마다 `IntervalSeconds`, `CooldownRemaining`, `Progress01`, `AutoSpawnEnabled`, `UpgradeLevel`(Lv.1~3, Lv.2 주기 단축 / Lv.3 1회 2기 동시 출격) 보유. `MaxAutoFriendlyUnits = 16`, `MaxSpawnersPerFaction = 8` 상한으로 프레임 저하 방지.
   - **공격 구역 지정(어택땅 집결)**: `GlobalAttackZoneCell` 및 개별 병영별 `AttackZoneCell` 지원. 유닛 생성 즉시 해당 구역으로 `IssueCaptureZone`(어택땅 이동) 명령 자동 부여.
   - **저장 호환**: `DirectorWorldSnapshot.Spawners`를 선택(nullable) 필드로 직렬화해 기존 저장(`Resources/*.json` 해시 포함)과 100% 호환 유지.
2. **전장 시각화 & 조작 UI (`PrototypeMapView.Director.cs`, `DirectorHudPanel.cs`, `PrototypeBootstrap.Director.cs`)**:
   - 병영/본성 상단에 실시간 **출격 게이지 바** 표시 (병종별 색상: 근접 붉은색 / 원거리 하늘색 / 정예 황금색).
   - 각 병영에서 지정된 공격 구역까지 **흐르는 점선 진격로**와 목표 지점에 맥동하는 **황금·진홍 표적 비콘 + 점선 링** 렌더링.
   - 탑뷰 하단 독에 **`[공격 구역 지정 [N]]`**, **`[전선 병영 건설]`**, **`[궁병 막사 건설]`**, **`[자동 출격: 켜짐/정지]`** 버튼과 실시간 다음 출격 카운트다운 표시.

---

## 2. 검증 결과 및 남은 차단 사항

| 항목 | 결과 | 근거 |
|---|---|---|
| Core 독립 C# + 30분 벤치마크 | **109/109 통과** (디렉터 **14/14**, 평균 `0.0040 ms/tick`, 30분 Gen0 **`4회`**) | `tools/test-core.ps1 -Benchmark` |
| Unity 배치 컴파일 (`Compile`) | **차단 (종료 코드 198)** — `No valid Unity Editor license found. Please activate your license.` | [Editor.log](../../artifacts/unity/20261222-190039-ef67e8aa-Compile/Editor.log) |
| Unity `EditMode` / `PlayMode` / `Build` / 캡처 | 라이선스 갱신 후 실행 대기 | 미실행 |

> **다음 조치**: Unity Hub에서 계정 로그인/라이선스를 갱신한 뒤 `tools/unity-check.ps1` (`Compile` → `EditMode` → `PlayMode` → `Build`)와 3시점 화면 캡처를 순차 실행하면 R09 검증이 완료됩니다.
