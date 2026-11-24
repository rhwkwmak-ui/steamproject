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
    }

    internal struct BuildOption
    {
        public readonly string Id;
        public readonly string Label;
        public BuildOption(string id, string label) { Id = id; Label = label; }
    }

    // Screen UI built in code with UI Toolkit. It only displays text it is given and
    // forwards button presses as actions; it holds no game rules.
    internal sealed class PrototypeHud : IDisposable
    {
        private static readonly Color PanelColor = new Color(0.07f, 0.1f, 0.14f, 0.93f);
        private static readonly Color ButtonColor = new Color(0.84f, 0.87f, 0.9f);
        private static readonly Color ActiveColor = new Color(0.98f, 0.82f, 0.35f);
        private static readonly Color DarkText = new Color(0.06f, 0.08f, 0.11f);
        private static readonly Color MutedText = new Color(0.7f, 0.76f, 0.82f);

        private readonly PanelSettings panel;
        private readonly Font font;
        private readonly Label resourcesLabel;
        private readonly Label populationLabel;
        private readonly Label timeLabel;
        private readonly Label noticeLabel;
        private readonly Label selectionTitle;
        private readonly Label selectionDetail;
        private readonly Button pauseButton;
        private readonly Dictionary<int, Button> speedButtons = new Dictionary<int, Button>();
        private readonly Dictionary<string, Button> buildButtons = new Dictionary<string, Button>();
        private readonly Button trainButton;
        private readonly Button removeButton;
        private readonly Button cancelButton;
        private readonly Button idleButton;
        private readonly Label hoverLabel;
        private readonly VisualElement dragBox;
        private float noticeUntil;
        private bool noticeVisible;

        public VisualElement Root { get; private set; }
        public VisualElement WorldSurface { get; private set; }

        public PrototypeHud(GameObject host, IList<BuildOption> buildOptions, HudActions actions)
        {
            panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.themeStyleSheet = Resources.Load<ThemeStyleSheet>("PrototypeTheme");
            if (panel.themeStyleSheet == null) throw new InvalidOperationException("PrototypeTheme.tss missing.");
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1280, 720);
            panel.match = 0.5f;
            var document = host.AddComponent<UIDocument>();
            document.panelSettings = panel;
            Root = document.rootVisualElement;
            Root.style.flexGrow = 1;
            Root.pickingMode = PickingMode.Ignore;
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Arial" }, 18);
            if (font != null) Root.style.unityFontDefinition = FontDefinition.FromFont(font);
            Root.style.fontSize = 15;
            Root.style.color = new Color(0.93f, 0.95f, 0.97f);

            // The world surface is the only element that receives map input. Panels sit above it,
            // so clicks on UI never leak into selection, commands or camera control.
            WorldSurface = new VisualElement { name = "world-input", focusable = true };
            Stretch(WorldSurface);
            Root.Add(WorldSurface);

            // Top bar: resources, population, time, speed.
            var top = Panel();
            top.style.top = 8; top.style.left = 8; top.style.right = 8;
            top.style.flexDirection = FlexDirection.Row;
            top.style.alignItems = Align.Center;
            top.style.justifyContent = Justify.SpaceBetween;
            var stats = Row();
            resourcesLabel = Bold(new Label());
            populationLabel = Bold(new Label());
            populationLabel.style.marginLeft = 18;
            stats.Add(resourcesLabel); stats.Add(populationLabel);
            idleButton = ActionButton("유휴 일꾼 0 (.)", actions.SelectIdle, 128);
            idleButton.style.marginLeft = 14;
            stats.Add(idleButton);
            top.Add(stats);
            timeLabel = Bold(new Label());
            top.Add(timeLabel);
            var speed = Row();
            pauseButton = ActionButton("정지 (Space)", actions.TogglePause, 104);
            speed.Add(pauseButton);
            AddSpeed(speed, 1, actions); AddSpeed(speed, 2, actions); AddSpeed(speed, 5, actions);
            top.Add(speed);
            Root.Add(top);

            // Notices under the top bar.
            noticeLabel = new Label();
            noticeLabel.style.position = Position.Absolute;
            noticeLabel.style.top = 112; noticeLabel.style.left = 280; noticeLabel.style.right = 280;
            noticeLabel.style.unityTextAlign = TextAnchor.MiddleCenter;
            noticeLabel.style.paddingTop = 6; noticeLabel.style.paddingBottom = 6;
            noticeLabel.style.whiteSpace = WhiteSpace.Normal;
            noticeLabel.pickingMode = PickingMode.Ignore;
            noticeLabel.style.display = DisplayStyle.None;
            Root.Add(noticeLabel);

            // Selection panel (bottom left).
            var selectionPanel = Panel();
            selectionPanel.style.left = 8; selectionPanel.style.bottom = 8; selectionPanel.style.width = 380;
            selectionTitle = Bold(new Label());
            selectionTitle.style.fontSize = 17;
            selectionDetail = new Label();
            selectionDetail.style.whiteSpace = WhiteSpace.Normal;
            selectionDetail.style.marginTop = 4;
            selectionDetail.style.minHeight = 54;
            var selectionButtons = Row();
            selectionButtons.style.marginTop = 6;
            trainButton = ActionButton("생산", actions.TrainUnit, 180);
            removeButton = ActionButton("선택 유닛 제거 (Del)", actions.RemoveUnits, 170);
            cancelButton = ActionButton("취소 (Del)", actions.CancelSelected, 150);
            cancelButton.style.marginLeft = 4;
            cancelButton.style.display = DisplayStyle.None;
            selectionButtons.Add(trainButton); selectionButtons.Add(removeButton); selectionButtons.Add(cancelButton);
            selectionPanel.Add(selectionTitle); selectionPanel.Add(selectionDetail); selectionPanel.Add(selectionButtons);
            Root.Add(selectionPanel);

            // Build menu (bottom right).
            var buildPanel = Panel();
            buildPanel.style.right = 8; buildPanel.style.bottom = 8; buildPanel.style.width = 300;
            buildPanel.Add(Bold(new Label("건설")));
            foreach (BuildOption option in buildOptions)
            {
                string id = option.Id;
                Button button = ActionButton(option.Label, delegate { actions.BeginPlacement(id); }, 0);
                button.style.marginTop = 4;
                buildButtons[id] = button;
                buildPanel.Add(button);
            }
            Button cancel = ActionButton("배치 취소 (Esc · 우클릭)", actions.CancelPlacement, 0);
            cancel.style.marginTop = 4;
            buildPanel.Add(cancel);
            var help = new Label("좌클릭 선택 · 드래그 다중 선택 · Shift 추가 · 더블클릭 같은 유닛\n우클릭: 이동 / 채집 / 건설 돕기 / 저장 건물에 반납\n마을회관 선택 후 우클릭: 집결 지점\nWASD·방향키·가운데 드래그 이동 · 휠 확대 · H 시점\n1·2·3 배속 · T 생산 · . 유휴 일꾼 · Del 취소/제거");
            help.style.whiteSpace = WhiteSpace.Normal;
            help.style.fontSize = 12;
            help.style.color = MutedText;
            help.style.marginTop = 8;
            buildPanel.Add(help);
            Root.Add(buildPanel);

            dragBox = new VisualElement { name = "drag-box" };
            dragBox.style.position = Position.Absolute;
            dragBox.style.backgroundColor = new Color(0.55f, 0.85f, 1f, 0.15f);
            dragBox.style.borderTopWidth = 1; dragBox.style.borderBottomWidth = 1;
            dragBox.style.borderLeftWidth = 1; dragBox.style.borderRightWidth = 1;
            Color border = new Color(0.6f, 0.9f, 1f, 0.9f);
            dragBox.style.borderTopColor = border; dragBox.style.borderBottomColor = border;
            dragBox.style.borderLeftColor = border; dragBox.style.borderRightColor = border;
            dragBox.pickingMode = PickingMode.Ignore;
            dragBox.style.display = DisplayStyle.None;
            Root.Add(dragBox);

            // What a right/left click will do at the cursor (context feedback beyond colour).
            hoverLabel = new Label();
            hoverLabel.style.position = Position.Absolute;
            hoverLabel.style.fontSize = 13;
            hoverLabel.style.backgroundColor = new Color(0.05f, 0.07f, 0.1f, 0.85f);
            hoverLabel.style.paddingLeft = 6; hoverLabel.style.paddingRight = 6;
            hoverLabel.style.paddingTop = 2; hoverLabel.style.paddingBottom = 2;
            hoverLabel.style.borderTopLeftRadius = 4; hoverLabel.style.borderTopRightRadius = 4;
            hoverLabel.style.borderBottomLeftRadius = 4; hoverLabel.style.borderBottomRightRadius = 4;
            hoverLabel.pickingMode = PickingMode.Ignore;
            hoverLabel.style.display = DisplayStyle.None;
            Root.Add(hoverLabel);

            Root.schedule.Execute(delegate() { WorldSurface.Focus(); });
        }

        private void AddSpeed(VisualElement row, int speed, HudActions actions)
        {
            Button button = ActionButton(speed + "x", delegate { actions.SetSpeed(speed); }, 46);
            button.style.marginLeft = 4;
            speedButtons[speed] = button;
            row.Add(button);
        }

        private static void Stretch(VisualElement element)
        {
            element.style.position = Position.Absolute;
            element.style.left = 0; element.style.right = 0; element.style.top = 0; element.style.bottom = 0;
        }

        private static VisualElement Panel()
        {
            var box = new VisualElement();
            box.style.position = Position.Absolute;
            box.style.backgroundColor = PanelColor;
            box.style.paddingLeft = 12; box.style.paddingRight = 12;
            box.style.paddingTop = 8; box.style.paddingBottom = 8;
            box.style.borderTopLeftRadius = 6; box.style.borderTopRightRadius = 6;
            box.style.borderBottomLeftRadius = 6; box.style.borderBottomRightRadius = 6;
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

        private static Button ActionButton(string text, Action clicked, float width)
        {
            var button = new Button(clicked) { text = text };
            // Buttons never take keyboard focus: Space/number keys stay with the map controls.
            button.focusable = false;
            button.style.color = DarkText;
            button.style.backgroundColor = ButtonColor;
            button.style.minHeight = 32;
            if (width > 0) button.style.width = width;
            return button;
        }

        // ---- updates -----------------------------------------------------------------------

        public void SetTopBar(string resources, string population, string time)
        {
            SetText(resourcesLabel, resources);
            SetText(populationLabel, population);
            SetText(timeLabel, time);
        }

        public void SetSpeed(bool paused, int speed)
        {
            SetText(pauseButton, paused ? "재개 (Space)" : "정지 (Space)");
            pauseButton.style.backgroundColor = paused ? ActiveColor : ButtonColor;
            foreach (KeyValuePair<int, Button> pair in speedButtons)
                pair.Value.style.backgroundColor = !paused && pair.Key == speed ? ActiveColor : ButtonColor;
        }

        public void SetSelection(string title, string detail, string trainText, bool trainAffordable, bool showRemove)
        {
            SetText(selectionTitle, title);
            SetText(selectionDetail, detail);
            trainButton.style.display = trainText != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (trainText != null)
            {
                SetText(trainButton, trainText);
                trainButton.style.opacity = trainAffordable ? 1f : 0.55f;
            }
            removeButton.style.display = showRemove ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public void SetIdleCount(int count)
        {
            SetText(idleButton, "유휴 일꾼 " + count + " (.)");
            idleButton.style.backgroundColor = count > 0 ? ActiveColor : ButtonColor;
        }

        // null hides the cancel button.
        public void SetCancel(string text)
        {
            cancelButton.style.display = text != null ? DisplayStyle.Flex : DisplayStyle.None;
            if (text != null) SetText(cancelButton, text);
        }

        // null hides the hint; otherwise it follows the pointer (panel coordinates).
        public void SetHoverHint(string text, Vector2 pointer)
        {
            if (string.IsNullOrEmpty(text)) { hoverLabel.style.display = DisplayStyle.None; return; }
            Rect area = Root.worldBound;
            SetText(hoverLabel, text);
            hoverLabel.style.display = DisplayStyle.Flex;
            hoverLabel.style.left = pointer.x - area.xMin + 18f;
            hoverLabel.style.top = pointer.y - area.yMin + 18f;
        }

        public void SetBuildState(string id, bool affordable, bool active)
        {
            Button button;
            if (!buildButtons.TryGetValue(id, out button)) return;
            button.style.opacity = affordable ? 1f : 0.55f;
            button.style.backgroundColor = active ? ActiveColor : ButtonColor;
        }

        public void ShowNotice(string text, bool warning, float now)
        {
            if (string.IsNullOrEmpty(text)) return;
            noticeLabel.text = text;
            noticeLabel.style.display = DisplayStyle.Flex;
            noticeVisible = true;
            noticeLabel.style.backgroundColor = warning ? new Color(0.45f, 0.12f, 0.1f, 0.92f) : new Color(0.1f, 0.3f, 0.2f, 0.92f);
            noticeUntil = now + (warning ? 4f : 2.5f);
        }

        public void UpdateNotice(float now)
        {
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

        public void Dispose()
        {
            UnityEngine.Object.Destroy(panel);
            if (font != null) UnityEngine.Object.Destroy(font);
        }
    }
}
