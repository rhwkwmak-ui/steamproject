using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace LivingNation.Presentation
{
    internal sealed class HudActions
    {
        public Action<string> BeginPlacement;
        public Action CancelPlacement;
        public Action TogglePause;
        public Action<int> SetSpeed;
        public Action TrainUnit;
        public Action RemoveUnits;
        public Action SelectIdle;
        public Action CancelSelected;
        public Action OpenSettings;
    }

    internal struct BuildOption
    {
        public readonly string Id;
        public readonly string Name;
        public readonly string Hotkey;
        public readonly string Cost;
        public readonly Color Swatch;

        public BuildOption(string id, string name, string hotkey, string cost, Color swatch)
        {
            Id = id;
            Name = name;
            Hotkey = hotkey;
            Cost = cost;
            Swatch = swatch;
        }
    }

    // Screen UI built in code with UI Toolkit. It only displays text it is given and
    // forwards button presses as actions; it holds no game rules.
    internal sealed class PrototypeHud : IDisposable
    {
        private sealed class BuildButtonEntry
        {
            public Button Button;
            public string Name;
            public string Cost;
            public bool Affordable = true;
            public bool Active;
        }

        private sealed class ResourceSlot
        {
            public VisualElement Container;
            public Label ValueLabel;
            public int LastAmount = int.MinValue;
        }

        private static readonly Color InkText = new Color(0.17f, 0.11f, 0.07f);
        private static readonly Color SubtleInk = new Color(0.36f, 0.25f, 0.16f);
        private static readonly Color CreamText = new Color(0.99f, 0.96f, 0.88f);
        private static readonly Color WarmGold = new Color(0.96f, 0.78f, 0.32f);
        private static readonly Color ActiveColor = new Color(0.98f, 0.82f, 0.35f);
        private static readonly string[] DefaultResourceOrder = { "wood", "stone", "food", "iron", "gold" };

        private readonly PanelSettings panel;
        private readonly Font font;
        private readonly bool ownsFont;
        private readonly List<Texture2D> ownedTextures = new List<Texture2D>();
        private readonly Texture2D texPanel;
        private readonly Texture2D texTopBar;
        private readonly Texture2D texBtnNormal;
        private readonly Texture2D texBtnActive;
        private readonly Texture2D texBtnBig;
        private readonly Texture2D texBuildCard;
        private readonly Texture2D texBuildCardActive;
        private readonly Texture2D texTooltip;
        private readonly Texture2D texTooltipWarn;
        private readonly VisualElement resourceRow;
        private readonly Dictionary<string, ResourceSlot> resourceSlots = new Dictionary<string, ResourceSlot>();
        private readonly Label resourcesLabel;
        private readonly Label populationLabel;
        private readonly Label timeLabel;
        private readonly Label noticeLabel;
        private readonly VisualElement selectionPanel;
        private readonly Label selectionTitle;
        private readonly Label selectionBadge;
        private readonly Label selectionDetail;
        private readonly VisualElement selectionButtons;
        private readonly VisualElement foodLaborRow;
        private readonly Button pauseButton;
        private readonly Dictionary<int, Button> speedButtons = new Dictionary<int, Button>();
        private readonly Dictionary<string, BuildButtonEntry> buildButtons = new Dictionary<string, BuildButtonEntry>();
        private readonly Label buildModeBadge;
        private readonly Label buildInfoLabel;
        private readonly Button cancelPlacementButton;
        private readonly Button trainButton;
        private readonly Button removeButton;
        private readonly Button cancelButton;
        private readonly Button idleButton;
        private readonly Button menuButton;
        private readonly VisualElement menuPopup;
        private readonly VisualElement menuStatusSlot;
        private readonly VisualElement menuSaveRow;
        private readonly VisualElement menuDevBox;
        private readonly VisualElement realmActionsBar;
        private readonly Label hoverLabel;
        private readonly VisualElement dragBox;
        private Label integratedStatusLabel;
        private string lastDiplomaticHeadline;
        private string hoveredBuildId;
        private string activeBuildId;
        private bool hasTrain;
        private bool hasRemove;
        private bool hasCancel;
        private bool hasFoodLabor;
        private bool menuOpen;
        private bool usingResourceIcons;
        private float noticeUntil;
        private bool noticeVisible;

        public VisualElement Root { get; private set; }
        public VisualElement WorldSurface { get; private set; }
        public PanelSettings Settings { get { return panel; } }

        public PrototypeHud(GameObject host, IList<BuildOption> buildOptions, HudActions actions)
        {
            panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.themeStyleSheet = Resources.Load<ThemeStyleSheet>("PrototypeTheme");
            if (panel.themeStyleSheet == null) throw new InvalidOperationException("PrototypeTheme.tss missing.");
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1280, 720);
            // Preserve the full 1280 x 720 logical canvas, even on 4:3 or ultrawide displays.
            panel.screenMatchMode = PanelScreenMatchMode.Expand;
            var document = host.AddComponent<UIDocument>();
            document.panelSettings = panel;
            Root = document.rootVisualElement;
            Root.style.flexGrow = 1;
            Root.styleSheets.Add(Resources.Load<StyleSheet>("CrownSkin"));
            Root.pickingMode = PickingMode.Ignore;
            // Storybook serif bundled with the game (Noto Serif CJK KR subset, SIL OFL 1.1).
            font = Resources.Load<Font>("RealmSerif");
            if (font == null)
            {
                font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Arial" }, 18);
                ownsFont = true;
            }
            if (font != null) Root.style.unityFontDefinition = FontDefinition.FromFont(font);
            Root.style.fontSize = 15;
            Root.style.color = InkText;

            // R30 Elden Ring x Octopath Obsidian Slate & Antique Gold 9-slice UI frames (ART-002).
            texPanel = OwnTex(CreateNineSlicePanel("PanelParchment", 0x0b0c12, 0xd4ad5e, 0x7c5d2c, 0x3b2c18, 0x262b3d, 0xefe3c6, 0xf5d684));
            texTopBar = OwnTex(CreateNineSlicePanel("PanelTopWood", 0x0a0b12, 0xd9b364, 0x705428, 0x282d3e, 0x10121c, 0x121520, 0xf5d684));
            texBtnNormal = OwnTex(CreateNineSliceButton("BtnTwilight", 0x0b0c12, 0xb89248, 0x1e2232, 0x121520));
            texBtnActive = OwnTex(CreateNineSliceButton("BtnGold", 0x2c1b0a, 0xfff2b8, 0xdcb052, 0x8f6620));
            texBtnBig = OwnTex(CreateNineSlicePanel("BtnRealm", 0x0d0e16, 0xd4ad5e, 0x80602e, 0x3a2b18, 0xcab07a, 0xf4e8cc, 0xf5d684));
            texBuildCard = OwnTex(CreateNineSliceButton("BuildCard", 0x1d1a16, 0xf7e6be, 0xe8d9b8, 0xa88f64));
            texBuildCardActive = OwnTex(CreateNineSliceButton("BuildCardActive", 0x3a240b, 0xfff6c4, 0xebb84e, 0x9c6e1e));
            texTooltip = OwnTex(CreateNineSliceButton("TooltipWood", 0x0a0b12, 0xb89248, 0x161924, 0x0f1119));
            texTooltipWarn = OwnTex(CreateNineSliceButton("TooltipWarn", 0x220a0a, 0xd86854, 0x481616, 0x2c0d0d));

            // The world surface is the only element that receives map input. Panels sit above it,
            // so clicks on UI never leak into selection, commands or camera control.
            WorldSurface = new VisualElement { name = "world-input", focusable = true };
            Stretch(WorldSurface);
            Root.Add(WorldSurface);

            // Top bar: 12px pixel resource icons + numbers, population, date/time, compact speed controls, menu button.
            var top = FramePanel(texTopBar, 5);
            ApplyNineSlice(top, Resources.Load<Texture2D>("CrownFrame"),21);
            top.style.backgroundColor = new Color(.058f,.064f,.098f,.95f);
            top.style.borderBottomWidth = 2;
            top.style.borderBottomColor = new Color(.78f,.63f,.32f);
            top.name = "top-bar";
            top.style.top = 8; top.style.left = 8; top.style.right = 8;
            top.style.flexDirection = FlexDirection.Row;
            top.style.alignItems = Align.Center;
            top.style.justifyContent = Justify.SpaceBetween;
            top.style.paddingTop = 6; top.style.paddingBottom = 6;
            top.style.paddingLeft = 17; top.style.paddingRight = 17;

            var stats = Row();
            resourceRow = Row();
            for (int i = 0; i < DefaultResourceOrder.Length; i++) EnsureResourceSlot(DefaultResourceOrder[i], DefaultResourceOrder[i]);
            stats.Add(resourceRow);
            resourcesLabel = Bold(new Label());
            resourcesLabel.style.color = CreamText;
            resourcesLabel.style.display = DisplayStyle.None;
            stats.Add(resourcesLabel);

            var popBox = Row();
            popBox.style.marginLeft = 14;
            popBox.Add(StockIcon(5,"pop"));
            populationLabel = Bold(new Label());
            populationLabel.style.color = CreamText;
            populationLabel.style.fontSize = 14;
            popBox.Add(populationLabel);
            stats.Add(popBox);

            idleButton = ActionButton("유휴 일꾼 0 (.)", actions.SelectIdle, 122);
            idleButton.style.marginLeft = 12;
            idleButton.style.minHeight = 28;
            idleButton.style.fontSize = 13;
            stats.Add(idleButton);
            top.Add(stats);

            var rightGroup = Row();
            var timeBox = Row();
            timeBox.style.marginRight = 10;
            timeBox.Add(StockIcon(6,"clock"));
            timeLabel = Bold(new Label());
            timeLabel.style.color = CreamText;
            timeLabel.style.fontSize = 14;
            timeBox.Add(timeLabel);
            rightGroup.Add(timeBox);

            var speed = Row();
            pauseButton = ActionButton("정지", actions.TogglePause, 56);
            pauseButton.tooltip = "일시정지 / 재개 (Space)";
            pauseButton.style.minHeight = 28;
            pauseButton.style.fontSize = 13;
            speed.Add(pauseButton);
            AddSpeed(speed, 1, actions); AddSpeed(speed, 2, actions); AddSpeed(speed, 5, actions);
            rightGroup.Add(speed);

            Button settingsButton = ActionButton("설정", delegate
            {
                SetMenuOpen(false);
                if (actions.OpenSettings != null) actions.OpenSettings();
            }, 58);
            settingsButton.name = "settings-button";
            settingsButton.tooltip = "해상도 · 창 모드 · UI 크기 · 카메라 속도 설정 (F10)";
            settingsButton.style.marginLeft = 8;
            settingsButton.style.minHeight = 28;
            settingsButton.style.fontSize = 13;
            rightGroup.Add(settingsButton);

            menuButton = ActionButton("메뉴", ToggleMenu, 66);
            menuButton.name = "menu-button";
            menuButton.style.marginLeft = 6;
            menuButton.style.minHeight = 28;
            menuButton.style.fontSize = 13;
            menuButton.style.paddingLeft = 22;
            menuButton.style.unityTextAlign = TextAnchor.MiddleLeft;
            var menuIcon = PixelIcon(OwnTex(SpriteFactory.CreateUiIcon("menu")), 12, 0);
            menuIcon.style.position = Position.Absolute; menuIcon.style.left = 7; menuIcon.style.top = 8;
            menuButton.Add(menuIcon);
            rightGroup.Add(menuButton);
            top.Add(rightGroup);
            Root.Add(top);

            // Prominent pixel icon buttons for Continent Atlas & Politics (populated in AttachIntegratedControls).
            realmActionsBar = Row();
            realmActionsBar.name = "realm-actions-bar";
            realmActionsBar.style.position = Position.Absolute;
            realmActionsBar.style.left = 10;
            realmActionsBar.style.right = 10;
            realmActionsBar.style.flexWrap = Wrap.Wrap;
            realmActionsBar.style.top = 58;
            realmActionsBar.pickingMode = PickingMode.Ignore;
            Root.Add(realmActionsBar);

            // Collapsible Menu popup (save/load & dev experiment controls live here).
            menuPopup = FramePanel(texPanel, 5);
            menuPopup.name = "game-menu-popup";
            menuPopup.style.top = 56;
            menuPopup.style.right = 10;
            menuPopup.style.width = 276;
            menuPopup.style.display = DisplayStyle.None;
            var menuHeader = Row();
            menuHeader.style.justifyContent = Justify.SpaceBetween;
            var menuTitle = Bold(new Label("게임 메뉴"));
            menuTitle.style.fontSize = 15; menuTitle.style.color = InkText;
            var menuClose = ActionButton("닫기", delegate { SetMenuOpen(false); }, 52);
            menuClose.style.minHeight = 24; menuClose.style.fontSize = 12;
            menuHeader.Add(menuTitle); menuHeader.Add(menuClose);
            menuPopup.Add(menuHeader);
            menuStatusSlot = new VisualElement();
            menuStatusSlot.style.marginTop = 6;
            menuPopup.Add(menuStatusSlot);
            menuSaveRow = Row();
            menuSaveRow.style.marginTop = 8;
            menuPopup.Add(menuSaveRow);
            Button menuSettingsBtn = ActionButton("화면 · 해상도 설정 (F10)", delegate
            {
                SetMenuOpen(false);
                if (actions.OpenSettings != null) actions.OpenSettings();
            }, 0);
            menuSettingsBtn.name = "menu-open-settings";
            menuSettingsBtn.style.minHeight = 30;
            menuSettingsBtn.style.marginTop = 6;
            menuPopup.Add(menuSettingsBtn);
            var devHeader = Bold(new Label("지도자를 골라 다시 시작"));
            devHeader.style.fontSize = 12; devHeader.style.color = SubtleInk;
            devHeader.style.marginTop = 10; devHeader.style.marginBottom = 4;
            menuPopup.Add(devHeader);
            menuDevBox = new VisualElement();
            menuPopup.Add(menuDevBox);
            Root.Add(menuPopup);

            // Notices under the top bar & realm actions row so buttons are never covered.
            noticeLabel = new Label();
            noticeLabel.style.position = Position.Absolute;
            noticeLabel.style.top = 104; noticeLabel.style.left = 340; noticeLabel.style.right = 340;
            noticeLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            noticeLabel.style.paddingTop = 6; noticeLabel.style.paddingBottom = 6;
            noticeLabel.style.paddingLeft = 12; noticeLabel.style.paddingRight = 12;
            noticeLabel.style.color = CreamText;
            noticeLabel.style.fontSize = 14;
            noticeLabel.style.whiteSpace = WhiteSpace.Normal;
            noticeLabel.pickingMode = PickingMode.Ignore;
            noticeLabel.style.display = DisplayStyle.None;
            ApplyNineSlice(noticeLabel, texTooltip, 4);
            Root.Add(noticeLabel);

            // Selection panel (bottom left, hidden until an entity or construction site is selected).
            var selectionHost = new VisualElement { name = "selection-host" };
            selectionHost.style.position = Position.Absolute;
            selectionHost.style.left = 8; selectionHost.style.bottom = 8;
            selectionHost.pickingMode = PickingMode.Ignore;
            selectionPanel = FramePanel(texPanel, 5);
            selectionPanel.name = "selection-panel";
            selectionPanel.style.position = Position.Relative;
            selectionPanel.style.width = 336;
            selectionPanel.style.display = DisplayStyle.None;
            var selectionHeader = Row();
            selectionHeader.style.justifyContent = Justify.SpaceBetween;
            selectionTitle = Bold(new Label());
            selectionTitle.style.fontSize = 15;
            selectionTitle.style.color = InkText;
            selectionTitle.style.flexShrink = 1;
            selectionBadge = Bold(new Label());
            selectionBadge.style.fontSize = 12;
            selectionBadge.style.color = InkText;
            selectionBadge.style.paddingLeft = 6; selectionBadge.style.paddingRight = 6;
            selectionBadge.style.paddingTop = 2; selectionBadge.style.paddingBottom = 2;
            selectionBadge.style.borderTopLeftRadius = 3; selectionBadge.style.borderTopRightRadius = 3;
            selectionBadge.style.borderBottomLeftRadius = 3; selectionBadge.style.borderBottomRightRadius = 3;
            selectionBadge.style.display = DisplayStyle.None;
            selectionHeader.Add(selectionTitle); selectionHeader.Add(selectionBadge);
            selectionDetail = new Label();
            selectionDetail.style.whiteSpace = WhiteSpace.Normal;
            selectionDetail.style.fontSize = 13;
            selectionDetail.style.color = SubtleInk;
            selectionDetail.style.marginTop = 4;
            selectionButtons = Row();
            selectionButtons.style.marginTop = 6;
            selectionButtons.style.flexWrap = Wrap.Wrap;
            selectionButtons.style.display = DisplayStyle.None;
            trainButton = ActionButton("생산", actions.TrainUnit, 168);
            removeButton = ActionButton("선택 유닛 제거 (Del)", actions.RemoveUnits, 156);
            cancelButton = ActionButton("취소 (Del)", actions.CancelSelected, 132);
            cancelButton.style.marginLeft = 4;
            cancelButton.style.display = DisplayStyle.None;
            foodLaborRow = Row();
            foodLaborRow.name = "food-labor-controls";
            foodLaborRow.style.marginLeft = 4;
            foodLaborRow.style.display = DisplayStyle.None;
            selectionButtons.Add(trainButton); selectionButtons.Add(removeButton); selectionButtons.Add(cancelButton);
            selectionButtons.Add(foodLaborRow);
            selectionPanel.Add(selectionHeader); selectionPanel.Add(selectionDetail); selectionPanel.Add(selectionButtons);
            selectionHost.Add(selectionPanel);
            Root.Add(selectionHost);

            // Compact build menu (bottom right); cost & cancel appear only on hover or active placement.
            var buildPanel = FramePanel(texPanel, 5);
            buildPanel.name = "build-panel";
            buildPanel.style.right = 8; buildPanel.style.bottom = 8; buildPanel.style.width = 228;
            var buildHeader = Row();
            buildHeader.style.justifyContent = Justify.SpaceBetween;
            var buildBody = new VisualElement();
            buildBody.style.display = DisplayStyle.None;
            Button buildTitle = null;
            buildTitle = ActionButton("건설 목록 열기  ▴", () =>
            {
                bool open = buildBody.style.display.value == DisplayStyle.None;
                buildBody.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
                buildTitle.text = open ? "건설 목록 접기  ▾" : "건설 목록 열기  ▴";
            }, 0);
            buildTitle.name = "build-drawer-toggle";
            buildTitle.style.flexGrow = 1;
            buildTitle.style.fontSize = 16; buildTitle.style.color = InkText;
            buildHeader.Add(buildTitle);
            buildModeBadge = Bold(new Label("배치 중"));
            buildModeBadge.style.fontSize = 12;
            buildModeBadge.style.color = InkText;
            buildModeBadge.style.backgroundColor = WarmGold;
            buildModeBadge.style.paddingLeft = 6; buildModeBadge.style.paddingRight = 6;
            buildModeBadge.style.paddingTop = 1; buildModeBadge.style.paddingBottom = 1;
            buildModeBadge.style.borderTopLeftRadius = 3; buildModeBadge.style.borderTopRightRadius = 3;
            buildModeBadge.style.borderBottomLeftRadius = 3; buildModeBadge.style.borderBottomRightRadius = 3;
            buildModeBadge.style.display = DisplayStyle.None;
            buildHeader.Add(buildModeBadge);
            buildPanel.Add(buildHeader);
            buildPanel.Add(buildBody);
            foreach (BuildOption option in buildOptions)
            {
                string id = option.Id;
                Button button = ActionButton("", delegate { actions.BeginPlacement(id); }, 0);
                ApplyNineSlice(button, texBuildCard, 4);
                button.name = "build-" + id;
                button.style.minHeight = 34;
                button.style.marginTop = 5;
                button.style.paddingLeft = 8; button.style.paddingRight = 8;
                button.style.flexDirection = FlexDirection.Row;
                button.style.alignItems = Align.Center;
                button.style.justifyContent = Justify.SpaceBetween;
                var left = Row();
                left.pickingMode = PickingMode.Ignore;
                Texture2D iconTex = SpriteFactory.CreateBuildIcon(id, option.Swatch);
                ownedTextures.Add(iconTex);
                var iconFrame = new VisualElement();
                iconFrame.style.width = 22; iconFrame.style.height = 22; iconFrame.style.marginRight = 8;
                iconFrame.style.alignItems = Align.Center; iconFrame.style.justifyContent = Justify.Center;
                iconFrame.style.backgroundColor = new Color(0.24f, 0.16f, 0.10f, 0.90f);
                iconFrame.pickingMode = PickingMode.Ignore;
                var icon = new VisualElement();
                icon.style.width = 16; icon.style.height = 16;
                icon.style.backgroundImage = new StyleBackground(iconTex);
                icon.pickingMode = PickingMode.Ignore;
                iconFrame.Add(icon);
                var nameLabel = Bold(new Label(option.Name));
                nameLabel.style.fontSize = 14; nameLabel.style.color = InkText;
                nameLabel.pickingMode = PickingMode.Ignore;
                left.Add(iconFrame); left.Add(nameLabel);
                button.Add(left);
                if (!string.IsNullOrEmpty(option.Hotkey))
                {
                    var keyLabel = new Label("[" + option.Hotkey + "]");
                    keyLabel.style.fontSize = 12; keyLabel.style.color = SubtleInk;
                    keyLabel.pickingMode = PickingMode.Ignore;
                    button.Add(keyLabel);
                }
                button.RegisterCallback<PointerEnterEvent>(delegate { hoveredBuildId = id; RefreshBuildInfo(); });
                button.RegisterCallback<PointerLeaveEvent>(delegate { if (hoveredBuildId == id) { hoveredBuildId = null; RefreshBuildInfo(); } });
                buildButtons[id] = new BuildButtonEntry { Button = button, Name = option.Name, Cost = option.Cost };
                buildBody.Add(button);
            }
            buildInfoLabel = new Label();
            buildInfoLabel.style.whiteSpace = WhiteSpace.Normal;
            buildInfoLabel.style.fontSize = 12;
            buildInfoLabel.style.color = CreamText;
            buildInfoLabel.style.marginTop = 6;
            buildInfoLabel.style.paddingLeft = 8; buildInfoLabel.style.paddingRight = 8;
            buildInfoLabel.style.paddingTop = 5; buildInfoLabel.style.paddingBottom = 5;
            buildInfoLabel.style.display = DisplayStyle.None;
            ApplyNineSlice(buildInfoLabel, texTooltip, 4);
            buildPanel.Add(buildInfoLabel);
            cancelPlacementButton = ActionButton("배치 취소 (Esc · 우클릭)", actions.CancelPlacement, 0);
            cancelPlacementButton.style.minHeight = 28;
            cancelPlacementButton.style.marginTop = 4;
            cancelPlacementButton.style.display = DisplayStyle.None;
            buildPanel.Add(cancelPlacementButton);
            var help = new Label("건물 선택 → 위치 클릭 · 자동 건설");
            help.style.fontSize = 12;
            help.style.color = SubtleInk;
            help.style.marginTop = 6;
            buildBody.Add(help);
            Root.Add(buildPanel);

            dragBox = new VisualElement { name = "drag-box" };
            dragBox.style.position = Position.Absolute;
            dragBox.style.backgroundColor = new Color(1f, 0.90f, 0.48f, 0.16f);
            dragBox.style.borderTopWidth = 2; dragBox.style.borderBottomWidth = 2;
            dragBox.style.borderLeftWidth = 2; dragBox.style.borderRightWidth = 2;
            Color border = new Color(1f, 0.86f, 0.38f, 0.92f);
            dragBox.style.borderTopColor = border; dragBox.style.borderBottomColor = border;
            dragBox.style.borderLeftColor = border; dragBox.style.borderRightColor = border;
            dragBox.pickingMode = PickingMode.Ignore;
            dragBox.style.display = DisplayStyle.None;
            Root.Add(dragBox);

            // What a right/left click will do at the cursor (context feedback beyond colour).
            hoverLabel = new Label();
            hoverLabel.style.position = Position.Absolute;
            hoverLabel.style.fontSize = 13;
            hoverLabel.style.color = CreamText;
            hoverLabel.style.paddingLeft = 8; hoverLabel.style.paddingRight = 8;
            hoverLabel.style.paddingTop = 4; hoverLabel.style.paddingBottom = 4;
            hoverLabel.pickingMode = PickingMode.Ignore;
            hoverLabel.style.display = DisplayStyle.None;
            ApplyNineSlice(hoverLabel, texTooltip, 4);
            Root.Add(hoverLabel);

            Root.schedule.Execute(delegate() { WorldSurface.Focus(); });
        }

        // Re-houses controls created by IntegratedOverlay and RealmAtlas into the pixel HUD:
        // - "대륙 지도" (open-atlas) & "정치 · 국제경제" become large pixel-icon buttons.
        // - "배정 +1" & "회수 -1" move into the selection panel (shown only for food buildings).
        // - Save/Load, Race dropdown & "새 실험" move under the collapsible "메뉴" popup.
        // Preserves every original VisualElement instance, name, text and callback for PlayMode tests.
        public void AttachIntegratedControls()
        {
            VisualElement toolbar = Root.Q("integrated-toolbar");
            if (toolbar == null) return;
            var children = new List<VisualElement>();
            foreach (VisualElement child in toolbar.Children()) children.Add(child);

            for (int i = 0; i < children.Count; i++)
            {
                VisualElement child = children[i];
                var btn = child as Button;
                if (btn != null)
                {
                    if (btn.name == "open-atlas")
                    {
                        StyleRealmButton(btn, OwnTex(SpriteFactory.CreateUiIcon("atlas")));
                        btn.clicked += delegate { SetMenuOpen(false); };
                        realmActionsBar.Insert(0, btn);
                        continue;
                    }
                    if (btn.text == "정치 · 국제경제")
                    {
                        StyleRealmButton(btn, OwnTex(SpriteFactory.CreateUiIcon("politics")));
                        btn.style.marginLeft = 8;
                        btn.clicked += delegate { SetMenuOpen(false); };
                        realmActionsBar.Add(btn);
                        continue;
                    }
                    if (btn.text == "배정 +1" || btn.text == "회수 -1")
                    {
                        StyleSmallButton(btn, false);
                        btn.style.minHeight = 28;
                        btn.style.minWidth = 74;
                        btn.style.marginLeft = 4;
                        btn.clicked += ForwardLaborNotice;
                        foodLaborRow.Add(btn);
                        continue;
                    }
                    if (btn.text == "저장" || btn.text == "불러오기")
                    {
                        StyleSmallButton(btn, false);
                        btn.style.flexGrow = 1;
                        btn.style.minHeight = 30;
                        btn.style.marginRight = btn.text == "저장" ? 6 : 0;
                        btn.clicked += delegate
                        {
                            if (btn.text == "불러오기") SetMenuOpen(false);
                        };
                        menuSaveRow.Add(btn);
                        continue;
                    }
                    if (btn.text == "새 게임" || btn.text == "게임 종료")
                    {
                        StyleSmallButton(btn, false);
                        btn.style.minHeight = 30;
                        btn.style.marginTop = 6;
                        btn.clicked += delegate { SetMenuOpen(false); };
                        menuDevBox.Add(btn);
                        continue;
                    }
                }
                var dropdown = child as DropdownField;
                if (dropdown != null)
                {
                    dropdown.style.width = StyleKeyword.Auto;
                    dropdown.style.marginLeft = 0; dropdown.style.marginRight = 0;
                    menuDevBox.Insert(0, dropdown);
                    continue;
                }
                var label = child as Label;
                if (label != null)
                {
                    if (label.text == "외교 결정 대기")
                    {
                        label.style.marginLeft = 8;
                        label.style.paddingLeft = 8; label.style.paddingRight = 8;
                        label.style.paddingTop = 4; label.style.paddingBottom = 4;
                        label.style.color = InkText;
                        label.style.unityFontStyleAndWeight = FontStyle.Bold;
                        ApplyNineSlice(label, texBtnActive, 4);
                        realmActionsBar.Add(label);
                    }
                    else
                    {
                        integratedStatusLabel = label;
                        label.style.color = SubtleInk;
                        label.style.fontSize = 13;
                        label.style.whiteSpace = WhiteSpace.Normal;
                        menuStatusSlot.Add(label);
                    }
                }
            }
            toolbar.style.display = DisplayStyle.None;
        }

        private void ForwardLaborNotice()
        {
            if (integratedStatusLabel != null && !string.IsNullOrEmpty(integratedStatusLabel.text))
                ShowNotice(integratedStatusLabel.text, false, Time.unscaledTime);
        }

        public void AttachViewToggle(Button button)
        {
            StyleSmallButton(button, false);
            button.style.width = 155;
            button.style.minWidth = 155;
            button.style.flexShrink = 0;
            button.style.height = 38;
            button.style.marginLeft = 8;
            button.style.fontSize = 14;
            realmActionsBar.Add(button);
        }

        public void AttachRealmBarButton(Button button, int minWidth = 112, int insertIndex = -1)
        {
            StyleSmallButton(button, false);
            button.style.minWidth = minWidth;
            button.style.flexShrink = 0;
            button.style.height = 38;
            button.style.marginLeft = 6;
            button.style.paddingLeft = 12;
            button.style.paddingRight = 12;
            button.style.fontSize = 14;
            if (insertIndex >= 0 && insertIndex <= realmActionsBar.childCount)
                realmActionsBar.Insert(insertIndex, button);
            else
                realmActionsBar.Add(button);
        }

        private void ToggleMenu() { SetMenuOpen(!menuOpen); }

        internal void SetMenuOpen(bool open)
        {
            menuOpen = open;
            menuPopup.style.display = open ? DisplayStyle.Flex : DisplayStyle.None;
            StyleSmallButton(menuButton, open);
        }

        private void AddSpeed(VisualElement row, int speed, HudActions actions)
        {
            Button button = ActionButton(speed + "x", delegate { actions.SetSpeed(speed); }, 38);
            button.style.minHeight = 28;
            button.style.fontSize = 13;
            button.style.marginLeft = 3;
            speedButtons[speed] = button;
            row.Add(button);
        }

        private static void Stretch(VisualElement element)
        {
            element.style.position = Position.Absolute;
            element.style.left = 0; element.style.right = 0; element.style.top = 0; element.style.bottom = 0;
        }

        private VisualElement FramePanel(Texture2D frame, int slice)
        {
            var box = new VisualElement();
            box.style.position = Position.Absolute;
            ApplyNineSlice(box, frame, slice);
            box.style.paddingLeft = 12; box.style.paddingRight = 12;
            box.style.paddingTop = 8; box.style.paddingBottom = 8;
            return box;
        }

        private static VisualElement Row()
        {
            var row = new VisualElement();
            row.style.flexDirection = FlexDirection.Row;
            row.style.alignItems = Align.Center;
            return row;
        }

        private static Label Bold(Label label)
        {
            label.style.unityFontStyleAndWeight = FontStyle.Bold;
            return label;
        }

        private Button ActionButton(string text, Action clicked, float width)
        {
            var button = new Button(clicked) { text = text };
            // Buttons never take keyboard focus: Space/number keys stay with the map controls.
            button.focusable = false;
            StyleSmallButton(button, false);
            button.style.minHeight = 30;
            if (width > 0) button.style.width = width;
            return button;
        }

        private void StyleSmallButton(Button button, bool active)
        {
            button.style.color = active ? InkText : CreamText;
            button.style.unityFontStyleAndWeight = FontStyle.Bold;
            ApplyNineSlice(button, active ? texBtnActive : texBtnNormal, 4);
        }

        private void StyleRealmButton(Button button, Texture2D iconTex)
        {
            button.style.backgroundImage = StyleKeyword.None;
            button.style.backgroundColor = new Color(.14f,.125f,.25f,.97f);
            button.style.color = new Color(.96f,.93f,.83f);
            button.style.borderBottomWidth = 2;
            button.style.borderBottomColor = new Color(.62f,.53f,.35f);
            button.style.fontSize = 16;
            button.style.unityFontStyleAndWeight = FontStyle.Bold;
            button.style.height = 38;
            button.style.minHeight = 38;
            button.style.width = button.name == "open-atlas" ? 140 : 190;
            button.style.flexShrink = 0;
            button.style.whiteSpace = WhiteSpace.NoWrap;
            button.style.paddingLeft = 34;
            button.style.paddingRight = 14;
            button.style.marginTop = 0; button.style.marginBottom = 0;
            button.style.unityTextAlign = TextAnchor.MiddleLeft;
            var icon = PixelIcon(iconTex, 20, 0);
            icon.style.position = Position.Absolute;
            icon.style.left = 9;
            icon.style.top = 9;
            button.Add(icon);
        }

        private VisualElement StockIcon(int index, string id)
        {
            if (index < 0) return PixelIcon(OwnTex(SpriteFactory.CreateResourceIcon(id)),18,4);
            var icon = new Image { sprite = CrownArt.Icon(index), pickingMode = PickingMode.Ignore };
            icon.style.width = 22;
            icon.style.height = 22;
            icon.style.marginRight = 3;
            return icon;
        }

        private static VisualElement PixelIcon(Texture2D tex, int size, int marginRight)
        {
            var img = new VisualElement();
            img.style.width = size;
            img.style.height = size;
            if (marginRight > 0) img.style.marginRight = marginRight;
            img.style.backgroundImage = new StyleBackground(tex);
            img.pickingMode = PickingMode.Ignore;
            return img;
        }

        internal static void ApplyNineSlice(VisualElement element, Texture2D tex, int slice)
        {
            element.style.backgroundColor = Color.clear;
            element.style.backgroundImage = new StyleBackground(tex);
            element.style.unitySliceLeft = slice;
            element.style.unitySliceTop = slice;
            element.style.unitySliceRight = slice;
            element.style.unitySliceBottom = slice;
            element.style.borderTopWidth = 0; element.style.borderBottomWidth = 0;
            element.style.borderLeftWidth = 0; element.style.borderRightWidth = 0;
            element.style.borderTopLeftRadius = 0; element.style.borderTopRightRadius = 0;
            element.style.borderBottomLeftRadius = 0; element.style.borderBottomRightRadius = 0;
        }

        private Texture2D OwnTex(Texture2D tex)
        {
            ownedTextures.Add(tex);
            return tex;
        }

        internal Action OpenEconomy;
        private ResourceSlot EnsureResourceSlot(string id, string tooltip)
        {
            ResourceSlot slot;
            if (resourceSlots.TryGetValue(id, out slot)) return slot;
            var box = Row();
            box.name="stock-"+id;
            box.RegisterCallback<ClickEvent>(e=>{if(e.button<=0){ OpenEconomy?.Invoke(); e.StopPropagation(); }});
            box.style.marginRight = 12;
            box.tooltip = tooltip;
            box.Add(StockIcon(Array.IndexOf(DefaultResourceOrder,id), id));
            var def = id == "wood" ? "목재" : id == "stone" ? "석재" : id == "food" ? "식량" : id == "iron" ? "철" : "금화";
            var caption = new Label(def);
            caption.style.color = new Color(.82f,.88f,.83f);
            caption.style.fontSize = 14;
            box.Add(caption);
            var value = Bold(new Label("0"));
            value.style.color = CreamText;
            value.style.fontSize = 17;
            box.Add(value);
            resourceRow.Add(box);
            slot = new ResourceSlot { Container = box, ValueLabel = value };
            resourceSlots[id] = slot;
            return slot;
        }

        // ---- updates -----------------------------------------------------------------------

        public void SetResourceValue(string id, string displayName, int amount)
        {
            usingResourceIcons = true;
            resourceRow.style.display = DisplayStyle.Flex;
            resourcesLabel.style.display = DisplayStyle.None;
            ResourceSlot slot = EnsureResourceSlot(id, displayName);
            if (!string.IsNullOrEmpty(displayName)) slot.Container.tooltip = displayName+" · 클릭하여 자원 수지와 장관 보고 보기";
            if (slot.LastAmount != amount)
            {
                slot.LastAmount = amount;
                slot.ValueLabel.text = amount.ToString();
            }
        }

        public void SetTopBar(string resources, string population, string time)
        {
            if (!usingResourceIcons)
            {
                resourceRow.style.display = DisplayStyle.None;
                resourcesLabel.style.display = DisplayStyle.Flex;
                SetText(resourcesLabel, resources);
            }
            SetText(populationLabel, population);
            SetText(timeLabel, time);
        }

        public void SetSpeed(bool paused, int speed)
        {
            SetText(pauseButton, paused ? "재개" : "정지");
            StyleSmallButton(pauseButton, paused);
            foreach (KeyValuePair<int, Button> pair in speedButtons)
                StyleSmallButton(pair.Value, !paused && pair.Key == speed);
        }

        public void SetSelection(string title, string badgeText, Color badgeColor, string detail, string trainText, bool trainAffordable, bool showRemove)
        {
            if (string.IsNullOrEmpty(title))
            {
                selectionPanel.style.display = DisplayStyle.None;
                return;
            }
            selectionPanel.style.display = DisplayStyle.Flex;
            SetText(selectionTitle, title);
            bool hasBadge = !string.IsNullOrEmpty(badgeText);
            selectionBadge.style.display = hasBadge ? DisplayStyle.Flex : DisplayStyle.None;
            if (hasBadge)
            {
                SetText(selectionBadge, badgeText);
                selectionBadge.style.backgroundColor = badgeColor;
            }
            SetText(selectionDetail, detail ?? "");
            hasTrain = trainText != null;
            hasRemove = showRemove;
            trainButton.style.display = hasTrain ? DisplayStyle.Flex : DisplayStyle.None;
            if (hasTrain)
            {
                SetText(trainButton, trainText);
                trainButton.style.opacity = trainAffordable ? 1f : 0.55f;
            }
            removeButton.style.display = hasRemove ? DisplayStyle.Flex : DisplayStyle.None;
            RefreshSelectionButtons();
        }

        public void SetIdleCount(int count)
        {
            SetText(idleButton, "유휴 일꾼 " + count + " (.)");
            StyleSmallButton(idleButton, count > 0);
        }

        // null hides the cancel button.
        public void SetCancel(string text)
        {
            hasCancel = text != null;
            cancelButton.style.display = hasCancel ? DisplayStyle.Flex : DisplayStyle.None;
            if (hasCancel) SetText(cancelButton, text);
            RefreshSelectionButtons();
        }

        public void SetFoodLaborVisible(bool visible)
        {
            hasFoodLabor = visible && foodLaborRow.childCount > 0;
            foodLaborRow.style.display = hasFoodLabor ? DisplayStyle.Flex : DisplayStyle.None;
            RefreshSelectionButtons();
        }

        private void RefreshSelectionButtons()
        {
            selectionButtons.style.display = (hasTrain || hasRemove || hasCancel || hasFoodLabor) ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // null hides the hint; otherwise it follows the pointer (panel coordinates).
        public void SetHoverHint(string text, Vector2 pointer, bool warning = false)
        {
            if (string.IsNullOrEmpty(text)) { hoverLabel.style.display = DisplayStyle.None; return; }
            Rect area = Root.worldBound;
            SetText(hoverLabel, text);
            hoverLabel.style.display = DisplayStyle.Flex;
            ApplyNineSlice(hoverLabel, warning ? texTooltipWarn : texTooltip, 4);
            float x = pointer.x - area.xMin + 18f;
            float y = pointer.y - area.yMin + 18f;
            if (area.width > 0f) x = Mathf.Clamp(x, 8f, Mathf.Max(8f, area.width - 250f));
            if (area.height > 0f) y = Mathf.Clamp(y, 8f, Mathf.Max(8f, area.height - 38f));
            hoverLabel.style.left = x;
            hoverLabel.style.top = y;
        }

        public void SetBuildState(string id, bool affordable, bool active)
        {
            BuildButtonEntry entry;
            if (!buildButtons.TryGetValue(id, out entry)) return;
            entry.Affordable = affordable;
            entry.Active = active;
            if (active) activeBuildId = id;
            else if (activeBuildId == id) activeBuildId = null;
            entry.Button.style.opacity = affordable ? 1f : 0.55f;
            ApplyNineSlice(entry.Button, active ? texBuildCardActive : texBuildCard, 4);
            RefreshBuildInfo();
        }

        public void SetPlacementActive(string id)
        {
            activeBuildId = id;
            foreach (KeyValuePair<string, BuildButtonEntry> pair in buildButtons)
            {
                pair.Value.Active = pair.Key == id;
                ApplyNineSlice(pair.Value.Button, pair.Value.Active ? texBuildCardActive : texBuildCard, 4);
            }
            RefreshBuildInfo();
        }

        private void RefreshBuildInfo()
        {
            bool placing = !string.IsNullOrEmpty(activeBuildId);
            buildModeBadge.style.display = placing ? DisplayStyle.Flex : DisplayStyle.None;
            cancelPlacementButton.style.display = placing ? DisplayStyle.Flex : DisplayStyle.None;
            string shownId = !string.IsNullOrEmpty(hoveredBuildId) ? hoveredBuildId : activeBuildId;
            BuildButtonEntry entry;
            if (string.IsNullOrEmpty(shownId) || !buildButtons.TryGetValue(shownId, out entry))
            {
                buildInfoLabel.style.display = DisplayStyle.None;
                return;
            }
            buildInfoLabel.style.display = DisplayStyle.Flex;
            ApplyNineSlice(buildInfoLabel, entry.Affordable ? texTooltip : texTooltipWarn, 4);
            SetText(buildInfoLabel, entry.Name + " · " + entry.Cost + (entry.Affordable ? "" : " (부족)"));
        }

        public void ShowNotice(string text, bool warning, float now)
        {
            if (string.IsNullOrEmpty(text)) return;
            noticeLabel.text = text;
            noticeLabel.style.display = DisplayStyle.Flex;
            noticeVisible = true;
            ApplyNineSlice(noticeLabel, warning ? texTooltipWarn : texTooltip, 4);
            noticeUntil = now + (warning ? 4f : 2.5f);
        }

        public void UpdateNotice(float now)
        {
            if (integratedStatusLabel != null && integratedStatusLabel.text != lastDiplomaticHeadline
                && integratedStatusLabel.text.StartsWith("외교 · ", StringComparison.Ordinal))
            {
                lastDiplomaticHeadline = integratedStatusLabel.text;
                ShowNotice(lastDiplomaticHeadline, false, now);
            }
            if (!noticeVisible || now <= noticeUntil) return;
            noticeVisible = false;
            noticeLabel.style.display = DisplayStyle.None;
        }

        public void ShowDragBox(Vector2 a, Vector2 b)
        {
            Rect area = Root.worldBound;
            dragBox.style.display = DisplayStyle.Flex;
            dragBox.style.left = Mathf.Min(a.x, b.x) - area.xMin;
            dragBox.style.top = Mathf.Min(a.y, b.y) - area.yMin;
            dragBox.style.width = Mathf.Abs(a.x - b.x);
            dragBox.style.height = Mathf.Abs(a.y - b.y);
        }

        public void HideDragBox() { dragBox.style.display = DisplayStyle.None; }

        private static void SetText(TextElement element, string text)
        { if (element.text != text) element.text = text; }

        // Code-generated 16x16 9-slice wood & parchment panel texture (Point filter, slice = 5).
        private static Texture2D CreateNineSlicePanel(string name, int outline, int woodLight, int woodMid, int woodDark, int innerRim, int fill, int rivet)
        {
            const int s = 16;
            var pixels = new Color32[s * s];
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    int ty = s - 1 - y; // top-down y
                    bool corner = (x == 0 || x == s - 1) && (ty == 0 || ty == s - 1);
                    if (corner) { pixels[y * s + x] = new Color32(0, 0, 0, 0); continue; }
                    int c;
                    if (x == 0 || x == s - 1 || ty == 0 || ty == s - 1) c = outline;
                    else if ((x == 1 || x == s - 2) && (ty == 1 || ty == s - 2)) c = outline;
                    else if ((x == 2 || x == s - 3) && (ty == 2 || ty == s - 3)) c = rivet;
                    else if (x == 1 || ty == 1) c = woodLight;
                    else if (x == s - 2 || ty == s - 2) c = woodDark;
                    else if (x == 2 || ty == 2 || x == s - 3 || ty == s - 3) c = woodMid;
                    else if (x == 3 || ty == 3 || x == s - 4 || ty == s - 4) c = innerRim;
                    else c = fill;
                    pixels[y * s + x] = Rgb(c);
                }
            }
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
            { name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        // Code-generated 12x12 9-slice pixel button/tooltip texture (Point filter, slice = 4).
        private static Texture2D CreateNineSliceButton(string name, int outline, int bevelLight, int fill, int bevelDark)
        {
            const int s = 12;
            var pixels = new Color32[s * s];
            for (int y = 0; y < s; y++)
            {
                for (int x = 0; x < s; x++)
                {
                    int ty = s - 1 - y;
                    bool corner = (x == 0 || x == s - 1) && (ty == 0 || ty == s - 1);
                    if (corner) { pixels[y * s + x] = new Color32(0, 0, 0, 0); continue; }
                    int c;
                    if (x == 0 || x == s - 1 || ty == 0 || ty == s - 1) c = outline;
                    else if ((x == 1 || x == s - 2) && (ty == 1 || ty == s - 2)) c = outline;
                    else if (x == 1 || ty == 1) c = bevelLight;
                    else if (x == s - 2 || ty == s - 2) c = bevelDark;
                    else c = fill;
                    pixels[y * s + x] = Rgb(c);
                }
            }
            var tex = new Texture2D(s, s, TextureFormat.RGBA32, false)
            { name = name, filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Color32 Rgb(int hex)
        { return new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255); }

        public void Dispose()
        {
            for (int i = 0; i < ownedTextures.Count; i++) if (ownedTextures[i] != null) UnityEngine.Object.Destroy(ownedTextures[i]);
            ownedTextures.Clear();
            UnityEngine.Object.Destroy(panel);
            if (ownsFont && font != null) UnityEngine.Object.Destroy(font);   // the bundled font is a shared asset
        }
    }
}
