using System;
using System.Collections.Generic;
using LivingNation.Core;
using UnityEngine;

namespace LivingNation.Presentation
{
    internal sealed class PrototypeMapView : IDisposable
    {
        private readonly Transform parent;
        private readonly Sprite sprite;
        private readonly List<SpriteRenderer> preview = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> selection = new List<SpriteRenderer>();
        public PrototypeMapView(Transform parent, int width, int height)
        {
            this.parent = parent;
            sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1);
            RectView("Ground", new Vector2(width / 2f, height / 2f), new Vector2(width, height), new Color(0.13f, 0.22f, 0.19f), 0);
            Color line = new Color(0.22f, 0.33f, 0.28f);
            for (int x = 0; x <= width; x++) RectView("GridX", new Vector2(x, height / 2f), new Vector2(0.025f, height), line, 1);
            for (int y = 0; y <= height; y++) RectView("GridY", new Vector2(width / 2f, y), new Vector2(width, 0.025f), line, 1);
        }
        private SpriteRenderer RectView(string name, Vector2 center, Vector2 size, Color color, int order)
        {
            var item = new GameObject(name);
            item.transform.SetParent(parent, false);
            item.transform.localPosition = new Vector3(center.x, center.y, 0);
            item.transform.localScale = new Vector3(size.x, size.y, 1);
            var renderer = item.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite; renderer.color = color; renderer.sortingOrder = order;
            return renderer;
        }
        public void AddBuilding(PlacedBuilding building)
        {
            foreach (Cell offset in building.Definition.Footprint)
                RectView("Building_" + building.Id, new Vector2(building.Origin.X + offset.X + 0.5f, building.Origin.Y + offset.Y + 0.5f),
                    new Vector2(0.91f, 0.91f), new Color(0.24f, 0.67f, 0.69f), 10);
        }
        private void Overlay(List<SpriteRenderer> list, BuildingDefinition definition, Cell origin, Color color, int order)
        {
            while (list.Count < definition.Footprint.Count)
                list.Add(RectView("Overlay", Vector2.zero, new Vector2(0.95f, 0.95f), color, order));
            for (int i = 0; i < list.Count; i++)
            {
                list[i].enabled = i < definition.Footprint.Count;
                if (!list[i].enabled) continue;
                Cell offset = definition.Footprint[i];
                list[i].transform.localPosition = new Vector3(origin.X + offset.X + 0.5f, origin.Y + offset.Y + 0.5f, 0);
                list[i].color = color;
            }
        }
        public void Preview(BuildingDefinition definition, Cell origin, bool valid)
        { Overlay(preview, definition, origin, valid ? new Color(0.35f, 0.9f, 0.55f, 0.55f) : new Color(1f, 0.35f, 0.3f, 0.6f), 20); }
        public void HidePreview() { foreach (SpriteRenderer item in preview) item.enabled = false; }
        public void Select(PlacedBuilding building)
        {
            foreach (SpriteRenderer item in selection) item.enabled = false;
            if (building != null) Overlay(selection, building.Definition, building.Origin, new Color(1f, 0.9f, 0.3f, 0.4f), 30);
        }
        public void Dispose() { UnityEngine.Object.Destroy(sprite); }
    }
}