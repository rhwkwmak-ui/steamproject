using System;
using UnityEngine;
using UnityEngine.UIElements;

namespace LivingNation.Presentation
{
    internal sealed class DisplaySettingsModal
    {
        private const string PrefWidth = "LN_ScreenWidth";
        private const string PrefHeight = "LN_ScreenHeight";
        private const string PrefMode = "LN_ScreenMode";
        private const string PrefUiScale = "LN_UiScalePct";
        private const string PrefEdgePan = "LN_EdgePan";
        private const string PrefPanMult = "LN_CamPanMult";

        private readonly PanelSettings panelSettings;
        private readonly VisualElement backdrop;
        private readonly Label statusLabel;

        private readonly Button btnModeWindowed;
        private readonly Button btnModeBorderless;
        private readonly Button btnModeExclusive;

        private readonly Button btnRes720;
        private readonly Button btnRes900;
        private readonly Button btnRes1080;
        private readonly Button btnRes1440;
        private readonly Button btnResNative;

        private readonly Button btnScale90;
        private readonly Button btnScale100;
        private readonly Button btnScale115;
        private readonly Button btnScale130;

        private readonly Button btnEdgePan;
        private readonly Button btnSpeedNormal;
        private readonly Button btnSpeedFast;
        private readonly Button btnSpeedUltra;

        public int CurrentWidth { get; private set; }
        public int CurrentHeight { get; private set; }
        public FullScreenMode CurrentScreenMode { get; private set; }
        public int CurrentUiScalePercent { get; private set; }
        public bool EdgePanEnabled { get; private set; }
        public float CameraPanSpeedMultiplier { get; private set; }
        public bool IsOpen { get; private set; }

        public DisplaySettingsModal(VisualElement root, PanelSettings settings)
        {
            panelSettings = settings;
            CurrentWidth = PlayerPrefs.GetInt(PrefWidth, Mathf.Max(1280, Screen.width));
            CurrentHeight = PlayerPrefs.GetInt(PrefHeight, Mathf.Max(720, Screen.height));
            CurrentScreenMode = (FullScreenMode)PlayerPrefs.GetInt(PrefMode, (int)FullScreenMode.Windowed);
            CurrentUiScalePercent = PlayerPrefs.GetInt(PrefUiScale, 100);
            EdgePanEnabled = PlayerPrefs.GetInt(PrefEdgePan, 0) == 1;
            CameraPanSpeedMultiplier = PlayerPrefs.GetFloat(PrefPanMult, 1.35f);

            backdrop = new VisualElement { name = "settings-modal", focusable = true };
            backdrop.style.position = Position.Absolute;
            backdrop.style.left = 0;
            backdrop.style.right = 0;
            backdrop.style.top = 0;
            backdrop.style.bottom = 0;
            backdrop.style.backgroundColor = new Color(0.03f, 0.05f, 0.07f, 0.78f);
            backdrop.style.alignItems = Align.Center;
            backdrop.style.justifyContent = Justify.Center;
            backdrop.style.display = DisplayStyle.None;
            backdrop.RegisterCallback<KeyDownEvent>(e =>
            {
                if (e.keyCode == KeyCode.Escape)
                {
                    Close();
                    e.StopPropagation();
                }
            });

            var window = new VisualElement { name = "settings-window" };
            window.style.width = 680;
            window.style.maxWidth = Length.Percent(92);
            window.style.backgroundColor = new Color(0.08f, 0.13f, 0.16f, 0.98f);
            window.style.borderTopWidth = 2;
            window.style.borderBottomWidth = 2;
            window.style.borderLeftWidth = 2;
            window.style.borderRightWidth = 2;
            Color goldBorder = new Color(0.78f, 0.65f, 0.40f);
            window.style.borderTopColor = goldBorder;
            window.style.borderBottomColor = goldBorder;
            window.style.borderLeftColor = goldBorder;
            window.style.borderRightColor = goldBorder;
            window.style.paddingLeft = 22;
            window.style.paddingRight = 22;
            window.style.paddingTop = 16;
            window.style.paddingBottom = 18;

            var header = Row();
            header.style.justifyContent = Justify.SpaceBetween;
            var title = new Label("화면 · 조작 환경 설정");
            title.style.fontSize = 20;
            title.style.unityFontStyleAndWeight = FontStyle.Bold;
            title.style.color = new Color(0.98f, 0.92f, 0.74f);
            var closeBtn = MakeButton("닫기 (Esc)", "settings-close", Close);
            header.Add(title);
            header.Add(closeBtn);
            window.Add(header);

            statusLabel = new Label { name = "settings-status-label" };
            statusLabel.style.fontSize = 13;
            statusLabel.style.color = new Color(0.76f, 0.88f, 0.84f);
            statusLabel.style.marginTop = 6;
            statusLabel.style.marginBottom = 8;
            statusLabel.style.whiteSpace = WhiteSpace.Normal;
            window.Add(statusLabel);

            // 1. Display Mode
            window.Add(SectionTitle("1. 화면 표시 방식 (창 모드에서는 마우스로 창 모서리를 끌어 자유롭게 크기 조절 가능)"));
            var modeRow = Row();
            btnModeWindowed = MakeButton("창 모드 (자유 크기 조절)", "mode-windowed", () => ApplyDisplay(CurrentWidth, CurrentHeight, FullScreenMode.Windowed));
            btnModeBorderless = MakeButton("전체 창 모드 (테두리 없음)", "mode-borderless", () => ApplyDisplay(CurrentWidth, CurrentHeight, FullScreenMode.FullScreenWindow));
            btnModeExclusive = MakeButton("전용 전체 화면", "mode-exclusive", () => ApplyDisplay(CurrentWidth, CurrentHeight, FullScreenMode.ExclusiveFullScreen));
            modeRow.Add(btnModeWindowed);
            modeRow.Add(btnModeBorderless);
            modeRow.Add(btnModeExclusive);
            window.Add(modeRow);

            // 2. Resolution Presets
            window.Add(SectionTitle("2. 해상도 즉시 변경"));
            var resRow = Row();
            btnRes720 = MakeButton("1280 × 720 (HD)", "res-1280x720", () => ApplyDisplay(1280, 720, CurrentScreenMode));
            btnRes900 = MakeButton("1600 × 900 (HD+)", "res-1600x900", () => ApplyDisplay(1600, 900, CurrentScreenMode));
            btnRes1080 = MakeButton("1920 × 1080 (FHD)", "res-1920x1080", () => ApplyDisplay(1920, 1080, CurrentScreenMode));
            btnRes1440 = MakeButton("2560 × 1440 (QHD)", "res-2560x1440", () => ApplyDisplay(2560, 1440, CurrentScreenMode));
            btnResNative = MakeButton("모니터 최대 해상도", "res-native", () =>
            {
                int nw = Display.main != null && Display.main.systemWidth >= 1024 ? Display.main.systemWidth : Screen.currentResolution.width;
                int nh = Display.main != null && Display.main.systemHeight >= 600 ? Display.main.systemHeight : Screen.currentResolution.height;
                ApplyDisplay(Mathf.Max(1280, nw), Mathf.Max(720, nh), CurrentScreenMode);
            });
            resRow.Add(btnRes720);
            resRow.Add(btnRes900);
            resRow.Add(btnRes1080);
            resRow.Add(btnRes1440);
            resRow.Add(btnResNative);
            window.Add(resRow);

            // 3. UI Scale
            window.Add(SectionTitle("3. 인터페이스(UI · 글자) 크기 배율"));
            var scaleRow = Row();
            btnScale90 = MakeButton("작게 (90%)", "ui-scale-90", () => ApplyUiScale(90, true));
            btnScale100 = MakeButton("표준 (100%)", "ui-scale-100", () => ApplyUiScale(100, true));
            btnScale115 = MakeButton("크게 (115%)", "ui-scale-115", () => ApplyUiScale(115, true));
            btnScale130 = MakeButton("매우 크게 (130%)", "ui-scale-130", () => ApplyUiScale(130, true));
            scaleRow.Add(btnScale90);
            scaleRow.Add(btnScale100);
            scaleRow.Add(btnScale115);
            scaleRow.Add(btnScale130);
            window.Add(scaleRow);

            // 4. Camera Pan Feel
            window.Add(SectionTitle("4. 자유 맵 시점 카메라 이동 설정"));
            var camRow = Row();
            btnEdgePan = MakeButton("화면 끝 마우스 스크롤: 꺼짐", "toggle-edge-pan", () =>
            {
                EdgePanEnabled = !EdgePanEnabled;
                PlayerPrefs.SetInt(PrefEdgePan, EdgePanEnabled ? 1 : 0);
                PlayerPrefs.Save();
                RefreshVisualState();
            });
            btnSpeedNormal = MakeButton("이동 속도: 보통", "cam-speed-1", () => SetPanSpeed(1.0f));
            btnSpeedFast = MakeButton("이동 속도: 빠름", "cam-speed-2", () => SetPanSpeed(1.45f));
            btnSpeedUltra = MakeButton("이동 속도: 매우 빠름", "cam-speed-3", () => SetPanSpeed(2.10f));
            camRow.Add(btnEdgePan);
            camRow.Add(btnSpeedNormal);
            camRow.Add(btnSpeedFast);
            camRow.Add(btnSpeedUltra);
            window.Add(camRow);

            backdrop.Add(window);
            root.Add(backdrop);

            bool isAutomatedCapture = Array.IndexOf(Environment.GetCommandLineArgs(), "-captureOut") >= 0;
            if (!Application.isEditor && !isAutomatedCapture)
            {
                ApplyUiScale(CurrentUiScalePercent, false);
                if (PlayerPrefs.HasKey(PrefWidth) && PlayerPrefs.HasKey(PrefHeight))
                    Screen.SetResolution(CurrentWidth, CurrentHeight, CurrentScreenMode);
            }
            else
            {
                CurrentUiScalePercent = 100;
            }

            RefreshVisualState();
        }

        public void Open()
        {
            IsOpen = true;
            backdrop.style.display = DisplayStyle.Flex;
            RefreshVisualState();
            backdrop.Focus();
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            backdrop.style.display = DisplayStyle.None;
        }

        public void Toggle()
        {
            if (IsOpen) Close();
            else Open();
        }

        public void ApplyDisplay(int width, int height, FullScreenMode mode)
        {
            CurrentWidth = Mathf.Clamp(width, 960, 7680);
            CurrentHeight = Mathf.Clamp(height, 540, 4320);
            CurrentScreenMode = mode;

            bool isAutomatedCapture = Array.IndexOf(Environment.GetCommandLineArgs(), "-captureOut") >= 0;
            if (!isAutomatedCapture)
                Screen.SetResolution(CurrentWidth, CurrentHeight, CurrentScreenMode);

            PlayerPrefs.SetInt(PrefWidth, CurrentWidth);
            PlayerPrefs.SetInt(PrefHeight, CurrentHeight);
            PlayerPrefs.SetInt(PrefMode, (int)CurrentScreenMode);
            PlayerPrefs.Save();
            RefreshVisualState();
        }

        public void ApplyUiScale(int percent, bool persist)
        {
            CurrentUiScalePercent = Mathf.Clamp(percent, 80, 150);
            if (panelSettings != null)
            {
                float factor = 100f / CurrentUiScalePercent;
                panelSettings.referenceResolution = new Vector2Int(
                    Mathf.RoundToInt(1280f * factor),
                    Mathf.RoundToInt(720f * factor));
            }
            if (persist)
            {
                PlayerPrefs.SetInt(PrefUiScale, CurrentUiScalePercent);
                PlayerPrefs.Save();
            }
            RefreshVisualState();
        }

        private void SetPanSpeed(float mult)
        {
            CameraPanSpeedMultiplier = mult;
            PlayerPrefs.SetFloat(PrefPanMult, mult);
            PlayerPrefs.Save();
            RefreshVisualState();
        }

        private void RefreshVisualState()
        {
            string modeText = CurrentScreenMode == FullScreenMode.Windowed ? "창 모드"
                : CurrentScreenMode == FullScreenMode.FullScreenWindow ? "전체 창 모드"
                : "전용 전체 화면";
            statusLabel.text = "현재 설정: " + CurrentWidth + " × " + CurrentHeight + " · " + modeText
                + " · UI 배율 " + CurrentUiScalePercent + "% (단축키 F10: 설정 열기/닫기)";

            StyleChoice(btnModeWindowed, CurrentScreenMode == FullScreenMode.Windowed);
            StyleChoice(btnModeBorderless, CurrentScreenMode == FullScreenMode.FullScreenWindow);
            StyleChoice(btnModeExclusive, CurrentScreenMode == FullScreenMode.ExclusiveFullScreen);

            StyleChoice(btnRes720, CurrentWidth == 1280 && CurrentHeight == 720);
            StyleChoice(btnRes900, CurrentWidth == 1600 && CurrentHeight == 900);
            StyleChoice(btnRes1080, CurrentWidth == 1920 && CurrentHeight == 1080);
            StyleChoice(btnRes1440, CurrentWidth == 2560 && CurrentHeight == 1440);
            StyleChoice(btnResNative, CurrentWidth != 1280 && CurrentWidth != 1600 && CurrentWidth != 1920 && CurrentWidth != 2560);

            StyleChoice(btnScale90, CurrentUiScalePercent == 90);
            StyleChoice(btnScale100, CurrentUiScalePercent == 100);
            StyleChoice(btnScale115, CurrentUiScalePercent == 115);
            StyleChoice(btnScale130, CurrentUiScalePercent == 130);

            btnEdgePan.text = EdgePanEnabled ? "화면 끝 마우스 스크롤: 켜짐" : "화면 끝 마우스 스크롤: 꺼짐";
            StyleChoice(btnEdgePan, EdgePanEnabled);
            StyleChoice(btnSpeedNormal, Mathf.Abs(CameraPanSpeedMultiplier - 1.0f) < 0.1f);
            StyleChoice(btnSpeedFast, Mathf.Abs(CameraPanSpeedMultiplier - 1.45f) < 0.1f);
            StyleChoice(btnSpeedUltra, CameraPanSpeedMultiplier > 1.8f);
        }

        private static Label SectionTitle(string caption)
        {
            var l = new Label(caption);
            l.style.fontSize = 14;
            l.style.unityFontStyleAndWeight = FontStyle.Bold;
            l.style.color = new Color(0.95f, 0.85f, 0.60f);
            l.style.marginTop = 10;
            l.style.marginBottom = 4;
            l.style.whiteSpace = WhiteSpace.Normal;
            return l;
        }

        private static VisualElement Row()
        {
            var r = new VisualElement();
            r.style.flexDirection = FlexDirection.Row;
            r.style.flexWrap = Wrap.Wrap;
            r.style.alignItems = Align.Center;
            return r;
        }

        private static Button MakeButton(string text, string name, Action onClick)
        {
            var b = new Button(onClick) { text = text, name = name };
            b.style.minHeight = 32;
            b.style.marginRight = 6;
            b.style.marginTop = 4;
            b.style.paddingLeft = 10;
            b.style.paddingRight = 10;
            b.style.fontSize = 13;
            b.style.unityFontStyleAndWeight = FontStyle.Bold;
            StyleChoice(b, false);
            return b;
        }

        private static void StyleChoice(Button b, bool active)
        {
            b.style.backgroundColor = active ? new Color(0.93f, 0.79f, 0.45f) : new Color(0.16f, 0.25f, 0.28f);
            b.style.color = active ? new Color(0.14f, 0.10f, 0.06f) : new Color(0.96f, 0.94f, 0.87f);
            b.style.borderBottomWidth = 2;
            b.style.borderBottomColor = active ? new Color(1f, 0.92f, 0.68f) : new Color(0.36f, 0.48f, 0.50f);
        }
    }
}
