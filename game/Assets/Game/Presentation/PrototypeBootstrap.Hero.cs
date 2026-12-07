using LivingNation.Core.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace LivingNation.Presentation
{
    public sealed partial class PrototypeBootstrap
    {
        private Button viewToggle;
        private Label viewHelp;
        public PlayCameraMode ViewMode { get { return rig == null ? PlayCameraMode.TopView : rig.Mode; } }

        private void InitializeHeroView()
        {
            viewToggle = new Button(TogglePlayView) { name = "toggle-play-view" };
            hud.AttachViewToggle(viewToggle);
            viewHelp = new Label { name = "play-view-help" };
            viewHelp.style.position = Position.Absolute;
            viewHelp.style.bottom = 12;
            viewHelp.style.left = Length.Percent(34);
            viewHelp.style.backgroundColor = new Color(.08f, .1f, .14f, .9f);
            viewHelp.style.color = new Color(1f, .91f, .65f);
            viewHelp.style.paddingLeft = 10;
            viewHelp.style.paddingRight = 10;
            viewHelp.pickingMode = PickingMode.Ignore;
            hud.Root.Add(viewHelp);
            input.ToggleView = TogglePlayView;
            SetPlayView(PlayCameraMode.HeroFollow);
            // A finite capture option used by visual QA, never changes the simulation.
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-topView") >= 0)
                SetPlayView(PlayCameraMode.TopView);
        }

        public void TogglePlayView()
        {
            SetPlayView(ViewMode == PlayCameraMode.HeroFollow ? PlayCameraMode.TopView : PlayCameraMode.HeroFollow);
        }

        public void SetPlayView(PlayCameraMode mode)
        {
            if (rig == null || (atlas != null && atlas.IsOpen) || (overlay != null && overlay.IsOpen)) return;
            if (mode == PlayCameraMode.HeroFollow && sim.LeaderHero == null)
            { hud.ShowNotice("현재 거점에서 주인공을 찾을 수 없습니다.", true, Time.unscaledTime); return; }
            input.OnFocusLost();
            input.CancelPlacement();
            rig.SetMode(mode);
            if (viewToggle != null) viewToggle.text = mode == PlayCameraMode.HeroFollow ? "탑뷰로 전환 [F4]" : "주인공 보기 [F4]";
            if (viewHelp != null) viewHelp.text = mode == PlayCameraMode.HeroFollow
                ? "주인공 시점 · 우클릭 이동 · F4 탑뷰" : "탑뷰 · WASD 화면 이동 · F4 주인공";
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
