# 총괄 접수 — claude R01 한정 검토

원 작업 전체를 완료한 보고서가 아니라 범위를 줄인 읽기 검토 결과다. 원 응답: C:\STAEM_MAKER\artifacts\ai-team\2026-11-25T11-22-05-245Z-claude-19df6278\response.md. 총괄 확인과 제한은 아래에 추가한다.

# R01-CLAUDE-SAVE-READONLY 보고

이번 검토는 지정된 두 파일만 읽는 방식으로 진행했습니다. 명령, 테스트, 파일 수정은 하지 않았습니다.

**정상으로 확인한 부분**
- **스키마 분기:** `Schema=4`(IntegratedPersistence.cs:18)입니다. 스키마는 2–4만 허용하고 `world.version==schema-1` 조건을 요구합니다(56·58). 이는 `SaveVersion=3`과 Restore의 허용 범위 1–3(WorldSnapshot.cs:15·25)과 맞습니다. v1 이관과 v2 이상 복원(35), v<3일 때 의회 배정(47–48)도 일치합니다.
- **해시:** `ContentHash(schema)`(28–35)는 구 스키마에서도 기존 P+I(+D) 연결 순서를 유지합니다.
- **실패 시 현재 진행:** Decode는 새 세계만 만듭니다(62). Save는 분리된 복사본으로 검증한 뒤 원자적으로 기록합니다(105–111). 따라서 실패해도 실행 중인 세계는 바뀌지 않습니다.

**확정 결함: 0건.** 코드에서 확인된 위험은 2건이며, 실제 영향은 아직 확인하지 못했습니다.

1. **구 스키마 저장의 지도 미검증:** `if(schema>=4)`(32) 때문에 스키마 2/3 해시에는 HighlandMap이 들어가지 않습니다. 그런데 Decode는 현재 `setup.Map`으로 복원하고(62), `IntegratedWorld.Restore`(WorldSnapshot.cs:23–49)에는 지도 일치 검사가 없습니다. 스키마 3 시절 지도가 지금과 달랐다면 구 저장이 다른 지형 위에 그대로 수락됩니다.
2. **실패 예외 형식 불일치:** 헤더 검증 실패는 `InvalidDataException`과 "현재 진행은 유지됩니다" 메시지를 던집니다(56·58). 반면 본문 검증 실패는 영어 메시지의 `ArgumentException`입니다(WorldSnapshot.cs:25·30·32·33·38·39·42·43·47). 리소스가 없으면 `ContentHash`에서 NullReferenceException이 납니다(30–33). 호출부가 `InvalidDataException`만 잡는다면 손상된 저장을 처리하지 못합니다.

**확인하지 못한 증거**
- 호출부(IntegratedSession 등)가 어떤 예외를 잡는지 확인하지 못했습니다. 열람 범위 밖입니다.
- `GameSimulation.Restore`, `DiplomacySave.Restore`, `RestoreCouncil` 내부의 검증을 보지 못했습니다. Council/Diplomacy 스냅샷의 double 값이 `PreserveNumbers`(73–104)의 비트 보존에서 빠지는지도 미확인입니다.
- `PreserveNumbers`의 수치 순서는 스키마를 구분하지 않습니다(66행 주석). 이 순서가 스키마 2/3 당시와 같은지는 Git 이력을 보지 않아 모릅니다.
- HighlandMap이 언제 도입됐는지, 실제 구 저장 샘플 파일, 테스트 실행 결과 모두 없습니다.

**후속 조치 제안 (미실행)**
- 호출부의 예외 처리 범위를 확인합니다.
- 스키마 2/3 저장 샘플로 회귀 테스트를 추가합니다.

## 총괄 후속 확인

확정 결함 0건이라는 한정 결론으로 접수한다. 도시 지도 교체 위험은 CitySnapshot.cs:59에서 save.rows로 MapDef를 복원하고 WorldSnapshot.cs:31에서 저장 도시로 교체하는 것을 추가 확인해 현재로서는 확인된 결함으로 채택하지 않는다. 예외가 UI 밖으로 빠질 가능성도 IntegratedOverlay.cs:106의 catch(Exception)에서 오류 문구를 표시함을 확인했다. 더 자세한 오류 문구/기존 저장 fixture는 별도 개선 후보이며 전체 저장/경제 안전성을 보장한 검토가 아니다.
