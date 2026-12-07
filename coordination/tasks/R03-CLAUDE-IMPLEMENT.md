# R03 HD-2D 렌더링 · Claude 렌더링 엔지니어

총괄: Claude Code (2026-11-25). 사용자 원문: "그래픽 디자인이 너무 처참한데 2.5d hd 방식으로 내가 말해놨었는데 개선해봐". 기준 문서: docs/31_통합시스템확장_SOURCE-004.txt 15장(귀엽고 밝은 캐주얼 판타지, 2.5D 픽셀, 사선 탑다운), docs/10_그래픽_스타일.md 끝 절(HD-2D, 넓게 읽는 지도, 필드 공간감). 현재 화면: artifacts/visual/before-r03/city.png (Read로 볼 수 있다).

## 총괄 진단
지형이 흐릿한 얼룩, 산은 회색 피라미드, 그림자·깊이·빛 번짐이 없어 평평하다. 현재 FieldLens는 4탭 블러+약한 비네트뿐이다.

## 총괄이 동시에 만드는 구조 (이 계약을 전제로 작성)
- 세계는 실제 3D 디오라마가 된다. 지면은 XZ 평면, 셀 (mx,my) → world (mx·s, h, my·s), s=1/√2. 높이 h는 지형 메시(절벽·산지)에만 있다.
- 카메라: **원근**, yaw 45°, pitch 30°, 좁은 화각(약 20°), 지면 위 초점점을 바라본다. 줌은 거리 변경. `Camera.allowHDR=true`, `depthTextureMode |= Depth`. 총괄 CameraRig가 매 프레임 `FieldLens.FocusDistance`(카메라~초점점 거리, world 단위)를 설정한다.
- 지면·산지는 불투명 메시(깊이 기록). 해(Directional Light, soft shadows)는 총괄이 만든다.
- 건물·유닛·나무·바위는 SpriteRenderer이며 카메라를 향해 선 빌보드다. 정렬은 기존처럼 sortingOrder(화가 알고리즘)로 하고, 투명 큐에서 지형 깊이에 대해 ZTest만 한다.

## 담당 파일 (이 파일들만)
1. **신규 `game/Assets/Game/Resources/PixelSpriteLit.shader`** — `Shader "LivingNation/Pixel Sprite Lit"`. SpriteRenderer용(`_MainTex`, 정점 색 = renderer.color, `[PerRendererData]`). 
   - 기본 패스: Queue Transparent, Blend SrcAlpha OneMinusSrcAlpha, ZWrite Off, ZTest LEqual, Cull Off. 주 방향광 색·강도 + 주변광(ShadeSH9 또는 unity_AmbientSky). 빌보드 방향에 따라 밝기가 튀지 않게 법선은 위쪽과 카메라 쪽을 섞은 고정값으로 쓴다. 도트 경계가 뭉개지지 않게 점 필터 텍스처를 그대로 샘플한다. 가벼운 테두리 빛(rim)은 선택.
   - **ShadowCaster 패스**: `_Cutoff`(기본 0.5) 알파 클립. 스프라이트가 지형에 그림자를 드리운다(받지는 않아도 된다).
   - `_Tint`, `_Emission`(0~1, 마법 효과용) 프로퍼티는 선택.
2. **`game/Assets/Game/Presentation/FieldLens.cs` + `game/Assets/Game/Resources/FieldLens.shader` 재작성** — Built-in `OnRenderImage` 후처리 스택. 공개 API: `internal bool Overview`(기존 유지, 대륙 지도에서 true), `internal float FocusDistance`, `internal float FocusRange`(기본 6), `internal float Strength`(0~1, 기본 1).
   - 깊이 기반 **틸트시프트 피사계 심도**: `_CameraDepthTexture` 선형 깊이와 FocusDistance 차이로 CoC 계산. 반해상도 분리 가우시안(또는 원형 디스크) 블러. 화면 위·아래 원경이 부드럽게 흐려지는 미니어처 느낌. Overview에서는 약하게.
   - **빛 번짐(bloom)**: 밝기 임계 + 3~4단 다운/업샘플.
   - **색보정**: 밝고 따뜻한 캐주얼 판타지. 채도 약간↑, 그림자 쪽 청보라 기운, 하이라이트 따뜻하게, 부드러운 대비 곡선, 비네트 약하게. 과도하게 어둡게 하지 않는다.
   - **공기 원근**: 깊이에 따라 연한 하늘색 안개를 섞는다.
   - RenderTexture는 `RenderTexture.GetTemporary/ReleaseTemporary`로 쓰고 매 프레임 new 하지 않는다. 1280×720에서 가벼워야 한다. 셰이더 미지원 시 기존처럼 그대로 Blit.
3. **신규 `game/Assets/Game/Presentation/DioramaAtmosphere.cs`** — `internal sealed class DioramaAtmosphere : IDisposable`, 생성자 `(Transform root, Camera camera, Bounds mapBounds)`. 
   - 하늘: 카메라 clear 색 대신 위아래 그라데이션(연하늘→수평선 크림색) 배경. 메시나 카메라 뒤 큰 쿼드 중 택1.
   - 떠다니는 꽃가루/빛 입자: 코드로 만든 2~3px 도트 텍스처의 ParticleSystem 하나, 지도 범위 안, 느리게 떠오름. 매 프레임 할당 없음.
   - `void Update(float time)`(필요 시), `Dispose()`에서 만든 객체/머티리얼/텍스처 해제.

## 금지·조건
- 위 파일 외(Core, PrototypeMapView, CameraRig, IsoProjection, FieldLandscape, SpriteFactory, HUD) 수정 금지. 필요한 연결은 보고서에 "총괄 연결 메모"로 적는다.
- Unity 6000.6.10f1, **Built-in 렌더 파이프라인**(URP 아님), C# 9. 외부 에셋·패키지 금지. 특정 기존 게임의 화면을 모방하지 않는 독자 연출.
- 셰이더는 Windows D3D11에서 컴파일되어야 한다. 키워드는 최소화.

## 산출물
현재 파일에 적용 가능한 unified diff(신규 파일은 `--- /dev/null` / `+++ b/경로`). 끝에 총괄 연결 메모(CameraRig에서 설정할 값, 권장 Light 설정, Material 생성 방법)와 실행 화면에서 확인할 항목. 직접 실행하지 않은 것은 통과로 쓰지 않는다.
