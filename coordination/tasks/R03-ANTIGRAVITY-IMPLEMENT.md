# R03 HD-2D 도트 원화·픽셀 UI · Antigravity 수석 아트 디렉터

총괄: Claude Code (2026-11-25). 사용자 원문: "그래픽 디자인이 너무 처참한데 2.5d hd 방식으로 내가 말해놨었는데 개선해봐". 기준: docs/31_통합시스템확장_SOURCE-004.txt 15장(귀엽고 밝은 캐주얼 판타지, 아기자기한 건물, 귀여운 일꾼, 종족별 확실한 색과 실루엣, 부드러운 자연, 가벼운 애니메이션, 어둡거나 사실적인 분위기 지양), docs/10_그래픽_스타일.md 끝 절. 현재 화면: artifacts/visual/before-r03/city.png, 좋은 기준작: artifacts/field-leaders/capitals.png(수도 도트, 유지).

## 총괄 진단
- 일꾼이 너무 작고 표정·실루엣이 없다. 바위는 회색 타원 더미, 나무는 크기·색이 단조롭다. 지형은 무늬 없는 얼룩이다.
- HUD는 개발 도구처럼 버튼이 나열된다: 상단 숫자 줄, 배정+1/회수-1, 저장/불러오기, 종족 드롭다운, 새 실험. 건설 패널은 흰 상자.

## 동시 진행 구조 (전제)
총괄이 세계를 3D 디오라마(원근 사선 카메라, yaw 45°/pitch 30°, 현재와 같은 2:1 시점)로 바꾼다. 스프라이트는 카메라를 향해 선 빌보드로 그려지고 해(좌상단 뒤쪽)의 그림자를 지형에 드리운다. 후처리(초점 흐림·빛 번짐·색보정)는 Claude가 만든다. 따라서 **2:1 시점으로 그린 도트는 그대로 유효**하다. 광원은 좌상단으로 통일한다.

## 담당 파일 (이 파일들만)
`game/Assets/Game/Presentation/SpriteFactory.cs`, `FieldPixelArt.cs`, `PrototypeHud.cs`, `PrototypeBootstrap.cs`(HUD 연결 부분만).

### 1. 도트 원화 (SpriteFactory / FieldPixelArt)
- **기존 public 멤버·시그니처·피벗·픽셀 단위(32 PPU, 셀 마름모 32×16px)를 유지**한다. 다른 파일이 그대로 쓴다. 새 멤버 추가는 가능.
- `Unit`: 귀여운 일꾼. 약 16×22px, 큰 머리, 1px 어두운 외곽선, 흰 바탕(종족 색은 renderer.color로 곱해진다), 눈 2점. 추가로 `public readonly Sprite[] UnitWalk`(2~4프레임 걷기/살짝 튀는 동작).
- `Tree`/`GoldTree`: 둥글고 풍성한 수관, 하이라이트·그림자 3단 이상. `public readonly Sprite[] Trees`(3종 이상 크기·색 변형) 추가. `Tree`는 그중 하나를 가리킨다.
- `Rock`: 회색 타원 대신 이끼 낀 돌무더기 도트.
- `Shadow`: 부드러운 도트 타원(반투명).
- 신규 `public Sprite Crag(int variant)`: 0~2 변형, 바위산 도트(폭 약 40px, 높이 36~56px, 위가 밝고 아래가 어두운 층, 눈이나 풀 약간). 지형의 "rock" 칸에 빌보드로 세운다.
- 신규 `public static Texture2D GroundAtlas()`: 지형 타일셋. **128×16px, 16×16 타일 8개 가로 배열, Point 필터, 이음새 없이 반복 가능**: 0 풀A, 1 풀B, 2 꽃 핀 풀, 3 흙길, 4 모래A, 5 모래B(물결 무늬), 6 절벽 옆면(흙·돌 층), 7 바위 윗면. 밝고 채도 있는 봄빛 팔레트.
- `Structure(id,…)`의 건물(집·창고·종족 식량 시설): 같은 팔레트와 광원으로 다듬는다. 수도(_castle)는 capitals.png 수준을 유지·정리한다.
- 모든 그림은 코드로 생성한다(기존 방식). 외부 이미지 금지. 텍스처·스프라이트는 생성자에서 한 번만 만들고 Dispose에서 해제한다.

### 2. 픽셀 UI (PrototypeHud / PrototypeBootstrap)
- 따뜻한 나무·양피지 톤의 도트 테두리 패널. 코드로 만든 9-slice 테두리 텍스처를 UI Toolkit `backgroundImage` + `unitySliceLeft/Top/Right/Bottom`으로 쓴다. 한국어 가독성 우선(기본 폰트 유지, 글자 크기는 줄이지 않는다).
- 상단 바: 자원마다 12px 도트 아이콘 + 숫자, 인구, 날짜·시각, 속도 버튼(일시정지/1x/2x/5x)을 작게 묶는다.
- **개발용·부가 조작 정리**: 저장/불러오기, 종족 선택 드롭다운, 새 실험은 `메뉴` 버튼 하나 아래 팝업으로 옮긴다. 배정 +1/회수 -1은 식량 시설을 선택했을 때만 선택 패널에 보인다. 대륙 지도·정치 버튼은 큰 도트 아이콘 버튼으로 남긴다.
- 건설 패널: R02의 아이콘 카드 형태를 유지하며 도트 테두리 카드로 꾸민다.
- **기존 UI 요소 이름(name)과 HudActions 콜백, 공개 메서드 시그니처를 유지**한다. PlayMode 검사가 `world-input`, `open-atlas`, `politics-modal`, `diplomacy-panel`, `realm-atlas`, `capital-*`를 쓴다.

## 금지·조건
- 위 파일 외 수정 금지. 특히 PrototypeMapView·CameraRig·IsoProjection·FieldLandscape·FieldLens·Core는 다른 담당이 동시에 고친다. 필요한 연결은 "총괄 연결 메모"로 적는다.
- Unity 6000.6.10f1, Built-in, UI Toolkit, C# 9. 외부 에셋·폰트·패키지 금지. 특정 기존 게임의 그림을 모방하지 않는 독자 디자인.
- 매 프레임 텍스처·스프라이트·VisualElement를 새로 만들지 않는다.

## 산출물
현재 파일에 적용 가능한 unified diff. 끝에 총괄 연결 메모(새 멤버 사용법, GroundAtlas 타일 순서 확인)와 실행 화면 확인 항목. 실행하지 않은 것은 통과로 쓰지 않는다.
