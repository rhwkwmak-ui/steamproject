using System;
using System.Collections.Generic;
using LivingNation.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace LivingNation.Presentation
{
    internal sealed class PrototypeHud : IDisposable
    {
        private readonly PanelSettings panel;
        private readonly Font font;
        private readonly Label status;
        private readonly Label preview;
        public VisualElement Root { get; private set; }
        public VisualElement WorldSurface { get; private set; }

        public PrototypeHud(GameObject host, IEnumerable<BuildingDefinition> definitions, Action<BuildingDefinition> begin, Action cancel)
        {
            panel = ScriptableObject.CreateInstance<PanelSettings>();
            panel.themeStyleSheet = Resources.Load<ThemeStyleSheet>("PrototypeTheme");
            if (panel.themeStyleSheet == null) throw new InvalidOperationException("PrototypeTheme.tss missing.");
            panel.scaleMode = PanelScaleMode.ScaleWithScreenSize;
            panel.referenceResolution = new Vector2Int(1280, 720);
            var document = host.AddComponent<UIDocument>();
            document.panelSettings = panel;
            Root = document.rootVisualElement;
            Root.style.flexGrow = 1;
            Root.pickingMode = PickingMode.Ignore;
            font = Font.CreateDynamicFontFromOSFont(new[] { "Malgun Gothic", "맑은 고딕", "Arial" }, 18);
            if (font != null) Root.style.unityFontDefinition = FontDefinition.FromFont(font);
            Root.style.fontSize = 16;
            Root.style.color = new Color(0.92f, 0.95f, 0.97f);

            // Only this full-screen sibling owns world input. HUD elements are above it,
            // so UI presses cannot bubble into world placement, panning or zoom callbacks.
            WorldSurface = new VisualElement { name = "world-input", focusable = true };
            WorldSurface.style.position = Position.Absolute;
            WorldSurface.style.left = 0; WorldSurface.style.right = 0;
            WorldSurface.style.top = 0; WorldSurface.style.bottom = 0;
            Root.Add(WorldSurface);
            var header = Box(12, true);
            header.Add(new Label("살아있는 국가 · M1 조작 실험"));
            header.Add(new Label("임시 평면 도형 · 인구/경제/저장/전투는 다음 단계"));
            var buttons = new VisualElement();
            buttons.style.flexDirection = FlexDirection.Row;
            buttons.style.flexWrap = Wrap.Wrap;
            foreach (BuildingDefinition definition in definitions)
            {
                BuildingDefinition captured = definition;
                var button = ActionButton(definition.DisplayName + " 배치", delegate { begin(captured); });
                button.style.minHeight = 32; buttons.Add(button);
            }
            buttons.Add(ActionButton("배치 취소 (Esc)", cancel));
            header.Add(buttons);
            header.Add(new Label("WASD 이동 · 휠 확대/축소 · 가운데 드래그 이동 · 빈 도구 상태에서 클릭 선택"));
            Root.Add(header);
            var footer = Box(12, false);
            status = new Label(); preview = new Label("건설 도형을 고르면 필요한 칸을 미리 표시합니다.");
            status.style.whiteSpace = WhiteSpace.Normal;
            preview.style.whiteSpace = WhiteSpace.Normal;
            footer.Add(status); footer.Add(preview); Root.Add(footer);
            Root.schedule.Execute(delegate() { WorldSurface.Focus(); });
        }
        private static Button ActionButton(string text, Action clicked)
        {
            var button = new Button(clicked) { text = text };
            // The built-in light button background needs a dark foreground;
            // inheriting the HUD's white text makes the action unreadable.
            button.style.color = new Color(0.06f, 0.08f, 0.11f);
            button.style.minHeight = 32;
            return button;
        }
        private static VisualElement Box(float inset, bool top)
        {
            var box = new VisualElement();
            box.style.position = Position.Absolute; box.style.left = inset; box.style.right = inset;
            if (top) box.style.top = inset; else box.style.bottom = inset;
            box.style.backgroundColor = new Color(0.07f, 0.1f, 0.14f, 0.96f);
            box.style.paddingLeft = 12; box.style.paddingRight = 12;
            box.style.paddingTop = 10; box.style.paddingBottom = 10;
            return box;
        }
        public void SetStatus(string text) { if (status.text != text) status.text = text; }
        public void SetPreview(string text) { if (preview.text != text) preview.text = text; }
        public void Dispose()
        {
            UnityEngine.Object.Destroy(panel);
            if (font != null) UnityEngine.Object.Destroy(font);
        }
    }
}