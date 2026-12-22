using LivingNation.Core.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace LivingNation.Presentation
{
    public sealed partial class PrototypeBootstrap
    {
        private Button viewToggle;
        private Button mapOnlyToggle;
        private Label viewHelp;
        public PlayCameraMode ViewMode { get { return rig == null ? PlayCameraMode.TopView : rig.Mode; } }
        public bool IsCharacterFreeMapOnly { get { return view != null && view.HideCharactersInMapView; } }

        private void InitializeHeroView()
        {
            viewToggle = new Button(TogglePlayView) { name = "toggle-play-view" };
            viewToggle.tooltip = "평소 왕을 따라가는 시점과 맵만 자유롭게 이동하는 시점을 전환합니다 (Tab 또는 F4)";
            hud.AttachViewToggle(viewToggle);

            mapOnlyToggle = new Button(ToggleCharacterFreeMapOnly) { name = "toggle-map-only-clean" };
            mapOnlyToggle.tooltip = "자유 맵 시점에서 캐릭터를 숨기고 순수하게 지형·건물·이웃 나라 맵만 탐색합니다 (단축키 M)";
            hud.AttachRealmBarButton(mapOnlyToggle, 116);

            viewHelp = new Label { name = "play-view-help" };
            viewHelp.style.position = Position.Absolute;
            viewHelp.style.bottom = 10;
            viewHelp.style.left = Length.Percent(28);
            viewHelp.style.backgroundColor = new Color(.08f, .1f, .14f, .92f);
            viewHelp.style.color = new Color(1f, .91f, .65f);
            viewHelp.style.paddingLeft = 12;
            viewHelp.style.paddingRight = 12;
            viewHelp.style.paddingTop = 2;
            viewHelp.style.paddingBottom = 2;
            viewHelp.style.fontSize = 13;
            viewHelp.pickingMode = PickingMode.Ignore;
            hud.Root.Add(viewHelp);

            input.ToggleView = TogglePlayView;
            // R10 pivot: hero/king follow is removed as default; start directly in clean village TopView.
            SetPlayView(PlayCameraMode.TopView);

            // A finite capture option used by visual QA, never changes the simulation.
            string[] args = System.Environment.GetCommandLineArgs();
            if (System.Array.IndexOf(args, "-topView") >= 0)
                SetPlayView(PlayCameraMode.TopView);
            if (System.Array.IndexOf(args, "-wideNeighbors") >= 0)
            {
                SetPlayView(PlayCameraMode.TopView);
                rig.SetZoom(20.5f);
                rig.CenterOn(IsoProjection.MapToWorld(20f, 16f));
            }
        }

        public void TogglePlayView()
        {
            SetPlayView(ViewMode == PlayCameraMode.HeroFollow ? PlayCameraMode.TopView : PlayCameraMode.HeroFollow);
        }

        public void ToggleCharacterFreeMapOnly()
        {
            if (view == null || input == null) return;
            if (ViewMode != PlayCameraMode.TopView)
                SetPlayView(PlayCameraMode.TopView);

            SetCharacterFreeMapOnly(!view.HideCharactersInMapView);
            hud.ShowNotice(
                view.HideCharactersInMapView
                    ? "순수 맵 탐색 모드: 캐릭터를 숨기고 마우스 드래그 · WASD로 지도와 이웃 나라만 둘러봅니다."
                    : "유닛 표시 복원: 지도에 왕 · 일꾼 · 병사를 다시 표시합니다.",
                false,
                Time.unscaledTime);
        }

        public void SetCharacterFreeMapOnly(bool hideCharacters)
        {
            if (view == null || input == null) return;
            view.HideCharactersInMapView = hideCharacters;
            input.MapOnlyPanMode = hideCharacters;
            if (hideCharacters)
            {
                input.Selection.Clear();
                view.SelectedCombatUnitId = 0;
                view.SelectedSquadIds.Clear();
            }
            RefreshMapOnlyToggleCaption();
        }

        private void RefreshMapOnlyToggleCaption()
        {
            if (mapOnlyToggle == null) return;
            bool isTop = ViewMode == PlayCameraMode.TopView;
            mapOnlyToggle.style.display = isTop ? DisplayStyle.Flex : DisplayStyle.None;
            bool hidden = view != null && view.HideCharactersInMapView;
            mapOnlyToggle.text = hidden ? "인물 표시 [M]" : "인물 숨김 [M]";
        }

        public void SetPlayView(PlayCameraMode mode)
        {
            if (rig == null || (atlas != null && atlas.IsOpen) || (overlay != null && overlay.IsOpen)) return;
            if (mode == PlayCameraMode.HeroFollow && sim.LeaderHero == null)
            {
                hud.ShowNotice("현재 거점에서 왕(주인공)을 찾을 수 없습니다.", true, Time.unscaledTime);
                return;
            }
            input.OnFocusLost();
            input.CancelPlacement();
            if (mode == PlayCameraMode.HeroFollow && view != null && view.HideCharactersInMapView)
            {
                view.HideCharactersInMapView = false;
                input.MapOnlyPanMode = false;
            }
            rig.SetMode(mode);
            if (viewToggle != null)
                viewToggle.text = mode == PlayCameraMode.HeroFollow ? "자유 맵 시점 [Tab]" : "왕 시점 복귀 [Tab]";
            if (viewHelp != null)
                viewHelp.text = mode == PlayCameraMode.HeroFollow
                    ? "왕 추적 시점 · 우클릭: 왕 이동 · Tab: 자유 맵 이동 시점"
                    : "자유 맵 시점 · 우클릭 드래그/WASD: 맵 이동 · 휠: 이웃나라 줌아웃 · M: 캐릭터 숨김 · Tab: 왕 시점";
            RefreshMapOnlyToggleCaption();
            UpdateHeroView();
        }

        private void UpdateHeroView()
        {
            if (rig.Mode != PlayCameraMode.HeroFollow || atlas.IsOpen || overlay.IsOpen) return;
            Unit hero = sim.LeaderHero;
            if (hero == null) { SetPlayView(PlayCameraMode.TopView); return; }
            Vector3 focus;
            if (view.TryGetUnitWorld(hero.Id, out focus)) rig.CenterOn(focus);
            else rig.CenterOn(IsoProjection.MapToWorld((float)hero.X, (float)hero.Y));
        }
    }
}
