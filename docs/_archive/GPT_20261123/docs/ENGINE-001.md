# ENGINE-001 — Unity와 Godot 검토

- 상태: Unity+C# 사용자 선택 확정 / 버전: 0.2
- 조사일: 2026-11-23 / 대상: Windows PC·Steam, 장기 실시간 국가 시뮬레이션
- 연결: [ARCH-000](../ARCH-000.md), [PLAN-000](../PLAN-000.md), [DEC-000](../DEC-000.md)

## 1. 추천과 판단 범위

**첫 후보는 Unity + C#을 추천한다.** 복잡한 국가 UI, 2D와 3D 표현 선택의 여지, 향후 시뮬레이션 최적화 경로를 한 환경에서 시험하기 좋다는 프로젝트 관점의 판단이다. 엔진만으로 높은 AI 품질이나 대규모 성능이 보장되지는 않는다. 현재 벤치마크나 이 프로젝트의 엔진별 제작 속도 실험은 없다.

**비용 예측 가능성과 오픈소스를 우선하면 Godot .NET + C#도 적합한 대안이다.** 처음부터 수많은 엔진별 기능에 의존하지 않는 시뮬레이션 코어를 제안한다. 다만 양쪽을 동시에 구현하거나 완전한 엔진 교체 가능성을 보장하는 공통 프레임워크는 만들지 않는다.

2026-11-23 사용자가 Unity+C#을 선택했다(D-014). 아래 비교는 선택 근거로 보존한다. 초기 기술 버전은 6000.3.29f1, M1 UI는 UI Toolkit이다. 에디터는 아직 설치하지 않았다는 사용자 확인을 받았으며 소스 작성과 실제 Unity 검증을 구분한다. [설치/실행 안내](../game/README.md)를 따른다.

## 2. 기준별 비교

| 기준 | Unity | Godot | 이 프로젝트에서의 의미 |
|---|---|---|---|
| 실시간 대규모 시뮬레이션 | C# 코어를 분리하고 필요한 부분에 Jobs 등 적용 가능 | C# 코어와 노드 표현 분리, 필요한 부분에 스레드 사용 가능 | 인구를 전부 개별 오브젝트로 만들지 않는 집계 모델부터 검증. 규모 미정이므로 수용량 순위를 단정하지 않음 |
| 2.5D 픽셀아트 | 타일·스프라이트·2D 애니메이션과 3D 조합 검토 가능 | 전용 2D 렌더러·타일·애니메이션과 3D 조합 검토 가능 | 등각 2D와 3D 지형+스프라이트 중 먼저 작은 화면 비교. 어느 쪽도 생성 이미지의 격자·정렬 문제를 자동 해결하지 않음 |
| AI 코딩·개발 효율 | C# 텍스트 코드·데이터·테스트 중심 작업, 에디터 직렬화 파일 충돌 관리 필요 | C# 또는 GDScript 선택 가능, 장면/리소스 변경도 검토 필요 | C#은 양 후보 공통안. AI 정확도 우열은 미측정. 선택 버전 API와 실제 빌드로 확인 |
| 데이터 중심 | JSON 같은 외부 정의 → 검증 → 코어 모델, 필요시 ScriptableObject 편집 경로 | JSON 같은 외부 정의 → 검증 → 코어 모델, 필요시 Resource 편집 경로 | 초기에는 한 원본만 유지. 외부 JSON과 에디터 자산을 따로 손편집하며 이중 관리하지 않음 |
| UI | UI Toolkit의 UXML/USS/C#·이벤트, 다른 UI 방식도 존재 | Control·Container·앵커·테마·포커스 체계 | 자원 표시·건설 패널·툴팁·한국어·배율을 작은 시제품으로 검토. 최종 UI 방식 미정 |
| 최적화 | Jobs 등의 도구 경로를 검토할 수 있음 | 스레드 사용 가능하나 엔진 API의 스레드 안전성 확인 필요 | 먼저 단일 스레드 처리 순서와 측정. ECS·Jobs·멀티스레드를 초기 필수로 넣지 않음 |
| 라이선스·비용 | 자격에 따른 Personal 무료, 성장 시 유료 플랜 비용 관리 | MIT, 엔진 사용료·로열티 없음, 고지 의무 있음 | 외부 플러그인·에셋·AI 도구·배포 비용은 양쪽 별도 |
| Steam | Windows 빌드와 Steamworks 연동 단계가 필요 | Windows 내보내기와 Steamworks 연동 단계가 필요 | Steam 출시는 양쪽 가능. Steam 기능은 필요한 바인딩의 버전·라이선스 확인 후 추가 |
| 장기 유지보수 | 엔진/패키지 버전 고정, 지원 종료와 업그레이드 회귀 검사 | 엔진/.NET/확장 버전 고정, 호환성과 업그레이드 회귀 검사 | 장기 개발 동안 영구 버전 고정은 곤란. 안정 구간에서 별도 브랜치로 갱신 검증 |

표의 기능 근거: [Unity 2D 기능](https://docs.unity.com/en-us/engine/6000.3/manual/packages-list/feature-sets/2dfeature), [Unity Jobs](https://docs.unity.com/en-us/engine/6000.0/manual/scripting/programming-distribute-work-threads/job-system), [Unity UI Toolkit](https://docs.unity.com/en-us/engine/6000.0/manual/uitoolkits/uielements), [Godot 2D](https://docs.godotengine.org/en/stable/tutorials/2d/index.html), [Godot UI](https://docs.godotengine.org/en/stable/tutorials/ui/index.html), [Godot 스레드 안전성](https://docs.godotengine.org/en/stable/tutorials/performance/thread_safe_apis.html). 문서 버전이 다른 경우 선택한 에디터에 맞는 문서로 다시 확인한다.

## 3. 비용과 버전 확인

Unity 공식 2026 가격 안내는 Personal의 수익·투자금 기준을 USD 200,000까지로 설명하며, 기준 초과 시 Pro가 필요하다. Pro 표시 가격은 좌석당 연 선결제 USD 2,310 또는 월 결제 USD 210이다. 실제 자격 계산·계약·세금·지역 가격은 계약 시 최신 조건을 확인한다. 이 사용자의 무료 자격을 확인한 것은 아니다. Runtime Fee는 취소되었다. [Unity 공식 가격·조건 안내](https://unity.com/products/pricing-updates)

Unity 버전 후보는 **6.3 LTS의 검증된 패치**다. 공식 지원 안내는 6.3 LTS를 2027년 12월까지 지원한다고 명시한다. 공식적으로 신규/중기 프로젝트에는 Update 릴리스도 권장한다. 여기서 LTS를 우선 제안하는 것은 초기 문서·재현 환경을 고정하기 위한 자체 판단이다. 새로운 Update 기능이 실제로 필요하면 비교 후 바꾼다. 초기 프로젝트 버전은 6000.3.29f1으로 고정했다. 공식 릴리스 존재를 확인했으나 이 PC의 설치/실행 검증은 아직이다. [해당 공식 릴리스](https://unity.com/releases/editor/whats-new/6000.3.29f1) [Unity 지원 정책](https://unity.com/releases/unity-6/support)

Godot는 MIT로 상업·비공개 게임 개발이 가능하며 배포 시 엔진 저작권과 라이선스 고지가 필요하다. 게임 자체를 MIT로 공개할 의무는 없다. 별도 에셋·확장·내장 의존성의 조건은 각각 확인한다. [Godot 공식 라이선스](https://godotengine.org/license/)

Godot를 선택하면 **지원되는 안정 4.x .NET 에디터 + 해당 버전의 .NET SDK**를 맞춘다. C# 개발에는 .NET 에디터와 별도 SDK가 필요하다. 정확한 버전 조합은 설치 전에 고정한다. [Godot C# 문서](https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/c_sharp_basics.html)

## 4. Steam 준비

Godot는 Windows 내보내기를 제공한다. Steamworks 공식 표는 Unity와 Godot 모두에 서드파티 연동 경로를 안내한다. Windows 실행 파일 생성, 상점 등록, 빌드 업로드, 업적·클라우드 같은 Steam API 연동은 서로 다른 작업이다. 엔진 선택만으로 이들이 완료되지는 않는다. [Godot Windows 내보내기](https://docs.godotengine.org/en/stable/tutorials/export/exporting_for_windows.html), [Steamworks API 안내](https://partner.steamgames.com/doc/sdk/api)

생성형 AI 콘텐츠의 최신 공개 요구는 [ASSET-001](ASSET-001.md)에 기록한다. 국가/유닛 판단 AI는 생성형 콘텐츠 서비스 도입과 별개다. 이 프로젝트는 실행 중 LLM 서비스나 유료 온라인 서버를 채택하지 않았다.

## 5. 선택 후 첫 확인

1. 엔진·언어와 버전, 렌더링 경로, 기본 UI 방식을 짧게 기록한다.
2. 임시 도형으로 지도·카메라·UI 클릭 차단·배치 취소를 구현한다.
3. 엔진 밖 코어 계산을 테스트하고 Windows 빌드를 실제 실행한다.
4. 같은 수치의 부하 장면에서 틱·프레임·메모리를 기록한다. 결과가 나쁠 때 원인과 대안을 비교한다.

현재 엔진 선택은 완료되었다. 다음은 Unity 설치/활성화와 M1의 실제 import·컴파일·조작 검증이다. 최종 미술 시점·밸런스는 별도 미정으로 유지한다.