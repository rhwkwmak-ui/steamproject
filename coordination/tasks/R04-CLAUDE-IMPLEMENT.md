# R04 (R03 재분할) HD-2D 후처리 스택 · Claude 렌더링 엔지니어

R03-CLAUDE-IMPLEMENT는 900초 안에 끝나지 않았다(세 산출물). 이번에는 **후처리 하나만** 만든다. 도트 스프라이트 셰이더와 대기 연출은 총괄이 직접 맡는다.

## 시간 규칙
- 아래 3개 파일만 읽는다: `game/Assets/Game/Presentation/FieldLens.cs`, `game/Assets/Game/Resources/FieldLens.shader`, `game/Assets/Game/Presentation/CameraRig.cs`. 다른 파일·문서는 탐색하지 않는다.
- 두 파일을 **처음부터 새로 쓴 전체 내용**으로 답한다(기존 줄 대조 diff 대신 `--- a/경로` / `+++ b/경로` / `@@ -1,N +1,M @@` 한 hunk로 전체 교체). 10분 안에 끝낸다.

## 전제 (이미 구현됨)
CameraRig: 원근 카메라, FOV 18°, yaw 45° / pitch 30°, `allowHDR=true`, `depthTextureMode |= Depth`. 매 프레임 `lens.FocusDistance = 카메라~초점점 거리`(world 단위, 약 30~150)를 설정한다. 대륙 지도는 `Overview=true`와 큰 FocusDistance를 쓴다. 지형은 불투명(깊이 기록), 스프라이트는 투명 큐(깊이 미기록). 화면은 밝은 봄빛 캐주얼 판타지 디오라마.

## 만들 것
`FieldLens.cs` (MonoBehaviour, Built-in `OnRenderImage`), 공개 API 유지·추가:
`internal bool Overview; internal float FocusDistance; internal float FocusRange = 6f; internal float Strength = 1f;`

`FieldLens.shader` (`Shader "LivingNation/Field Lens"`, 여러 Pass):
1. **틸트시프트 피사계 심도**: `_CameraDepthTexture` → `LinearEyeDepth`. CoC = saturate((|depth − FocusDistance| − FocusRange) / (FocusDistance·0.6)). 반해상도에서 분리 가우시안(가로·세로 2패스, 9~13탭). 원본과 CoC로 섞는다. 화면 위쪽 원경이 가장 흐리고 가까운 아래쪽도 약간. Overview일 때 0.35배.
2. **빛 번짐**: 밝기 임계(약 0.85, 부드러운 knee) → 1/2·1/4·1/8 다운샘플 → 업샘플 합성, 세기 약 0.35.
3. **합성 패스**: 블룸 더하기 → 색보정(밝고 따뜻하게: 노출 약 1.05, 채도 1.12, 그림자 쪽 약한 청보라, 하이라이트 크림색, 부드러운 S 곡선, 0~1 안에서 하이라이트가 하얗게 날리지 않게 간단한 톤매핑) → 공기 원근(깊이 클수록 연하늘 (0.78,0.86,0.93)로 최대 25%) → 약한 비네트(0.12).
- `RenderTexture.GetTemporary/ReleaseTemporary`만 쓴다. 매 프레임 new 금지. 셰이더 미지원 시 `Graphics.Blit(source,destination)`.
- D3D11에서 컴파일되는 CG(`UnityCG.cginc`, `vert_img`). 키워드 없음. Built-in 파이프라인. 외부 에셋 금지.

## 산출물
두 파일의 전체 교체 diff, 그리고 끝에 3줄 이내 연결 메모. 실행하지 않은 것은 통과로 쓰지 않는다.
