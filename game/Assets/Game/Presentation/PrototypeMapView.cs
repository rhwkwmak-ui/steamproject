using System;
using System.Collections.Generic;
using LivingNation.Core;
using LivingNation.Core.Sim;
using UnityEngine;

namespace LivingNation.Presentation
{
    // Draws simulation state with placeholder isometric pixel sprites. It only reads the
    // simulation; positions are interpolated between ticks so movement stays smooth at any speed.
    internal sealed class PrototypeMapView : IDisposable
    {
        private const int GroundOrder = -30000;
        private const int OverlayOrder = -29000;
        private const int BarOrder = 25000;

        private sealed class UnitView
        {
            public GameObject Root; public SpriteRenderer Body; public SpriteRenderer Ring; public SpriteRenderer Cargo;
            public Vector3 World;
        }
        private sealed class BuildingView
        {
            public SpriteRenderer Box; public SpriteRenderer Ring; public SpriteRenderer BarBack; public SpriteRenderer BarFill;
            public Color BaseColor; public float BarWidth;
        }
        private sealed class NodeView { public SpriteRenderer Sprite; public SpriteRenderer Ring; }

        private readonly Transform root;
        private readonly WorldDefinition economy;
        private readonly SpriteFactory sprites = new SpriteFactory();
        private readonly Dictionary<string, Color> colors = new Dictionary<string, Color>();
        private readonly Dictionary<string, int> heights = new Dictionary<string, int>();
        private readonly HashSet<string> rockShaped = new HashSet<string>();
        private readonly Dictionary<int, UnitView> unitViews = new Dictionary<int, UnitView>();
        private readonly Dictionary<int, BuildingView> buildingViews = new Dictionary<int, BuildingView>();
        private readonly Dictionary<int, NodeView> nodeViews = new Dictionary<int, NodeView>();
        private readonly HashSet<int> alive = new HashSet<int>();
        private readonly List<int> stale = new List<int>();
        private readonly List<SpriteRenderer> previewTiles = new List<SpriteRenderer>();
        private readonly List<SpriteRenderer> destinationMarkers = new List<SpriteRenderer>();
        private readonly SpriteRenderer commandMarker;
        private readonly SpriteRenderer rallyMarker;
        private float commandMarkerUntil;

        public PrototypeMapView(Transform parent, GameSimulation sim, PrototypeConfig config, WorldDefinition economy = null)
        {
            this.economy = economy;
            root = new GameObject("World").transform;
            root.SetParent(parent, false);
            ReadStyle(config);
            BuildGround(sim);
            commandMarker = CreateRenderer("CommandMarker", sprites.TileOutline, Color.white, OverlayOrder + 50);
            commandMarker.enabled = false;
            rallyMarker = CreateRenderer("RallyMarker", sprites.TileOutline, new Color(1f, 0.6f, 0.15f), OverlayOrder + 40);
            rallyMarker.enabled = false;
        }

        private void ReadStyle(PrototypeConfig config)
        {
            foreach (TerrainDto t in config.terrains) { colors[t.id] = Parse(t.color, new Color(0.4f, 0.6f, 0.35f)); heights[t.id] = t.heightPx; }
            foreach (ResourceDto r in config.resources)
            {
                colors[r.id] = Parse(r.color, Color.white);
                if (r.shape == "rock") rockShaped.Add(r.id);
            }
            foreach (UnitDto u in config.units) colors[u.id] = Parse(u.color, Color.white);
            foreach (BuildingDto b in config.buildings)
            { colors[b.id] = Parse(b.color, Color.gray); heights[b.id] = b.heightPx > 0 ? b.heightPx : 12 + 6 * b.size; }
        }

        private static Color Parse(string html, Color fallback)
        {
            Color color;
            return !string.IsNullOrEmpty(html) && ColorUtility.TryParseHtmlString(html, out color) ? color : fallback;
        }

        private Color ColorOf(string id) { Color c; return id != null && colors.TryGetValue(id, out c) ? c : Color.white; }

        private SpriteRenderer CreateRenderer(string name, Sprite sprite, Color color, int order)
        {
            var item = new GameObject(name);
            item.transform.SetParent(root, false);
            var renderer = item.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sortingOrder = order;
            return renderer;
        }

        private void BuildGround(GameSimulation sim)
        {
            GridMap map = sim.Map;
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    var cell = new Cell(x, y);
                    TerrainDef terrain = map.TerrainAt(cell);
                    Color color = ColorOf(terrain.Id);
                    if ((x + y) % 2 == 1) color = Color.Lerp(color, Color.black, 0.05f);
                    SpriteRenderer tile = CreateRenderer("Tile", sprites.Tile, color, GroundOrder);
                    tile.transform.localPosition = IsoProjection.CellCentre(cell);
                    int height;
                    if (heights.TryGetValue(terrain.Id, out height) && height > 0)
                    {
                        SpriteRenderer block = CreateRenderer("Block", sprites.Box(1, height), color,
                            IsoProjection.SortOrder(IsoProjection.CellCentre(cell).y, 0));
                        block.transform.localPosition = IsoProjection.MapToWorld(x, y);
                    }
                }
        }

        // ---- per-frame sync ------------------------------------------------------------------

        public void Sync(GameSimulation sim, float alpha, SelectionState selection, float time)
        {
            SyncNodes(sim, selection);
            SyncBuildings(sim, selection);
            SyncUnits(sim, alpha, selection);
            SyncDestinations(sim, selection);
            SyncRally(sim, selection, time);
            if (commandMarker.enabled)
            {
                float remaining = commandMarkerUntil - time;
                if (remaining <= 0f) commandMarker.enabled = false;
                else commandMarker.transform.localScale = Vector3.one * (0.6f + 0.6f * remaining);
            }
        }

        private void SyncUnits(GameSimulation sim, float alpha, SelectionState selection)
        {
            alive.Clear();
            IList<Unit> units = sim.Units;   // indexed loops: no enumerator allocation per frame
            for (int i = 0; i < units.Count; i++)
            {
                Unit unit = units[i];
                alive.Add(unit.Id);
                UnitView view;
                if (!unitViews.TryGetValue(unit.Id, out view)) { view = CreateUnitView(unit); unitViews.Add(unit.Id, view); }
                float mx = Mathf.Lerp((float)unit.PreviousX, (float)unit.X, alpha);
                float my = Mathf.Lerp((float)unit.PreviousY, (float)unit.Y, alpha);
                Vector3 world = IsoProjection.MapToWorld(mx, my);
                view.World = world;
                view.Root.transform.localPosition = world;
                int order = IsoProjection.SortOrder(world.y, 0);
                view.Body.sortingOrder = order;
                view.Ring.sortingOrder = order - 1;
                view.Cargo.sortingOrder = order + 1;
                view.Ring.enabled = selection.Units.Contains(unit.Id);
                view.Cargo.enabled = unit.CarryAmount > 0;
                if (view.Cargo.enabled) view.Cargo.color = ColorOf(unit.CarryResourceId);
            }
            RemoveStale(unitViews, delegate(UnitView v) { UnityEngine.Object.Destroy(v.Root); });
        }

        private UnitView CreateUnitView(Unit unit)
        {
            var view = new UnitView();
            view.Root = new GameObject("Unit_" + unit.Id);
            view.Root.transform.SetParent(root, false);
            view.Body = Child(view.Root, "Body", sprites.Unit, ColorOf(unit.Def.Id), Vector3.zero, Vector3.one);
            view.Ring = Child(view.Root, "Ring", sprites.TileOutline, new Color(1f, 0.92f, 0.3f), Vector3.zero, new Vector3(0.6f, 0.6f, 1f));
            view.Cargo = Child(view.Root, "Cargo", sprites.Pixel, Color.white, new Vector3(0.1f, 0.5f, 0f), new Vector3(4f, 4f, 1f));
            return view;
        }

        private static SpriteRenderer Child(GameObject parent, string name, Sprite sprite, Color color, Vector3 position, Vector3 scale)
        {
            var item = new GameObject(name);
            item.transform.SetParent(parent.transform, false);
            item.transform.localPosition = position;
            item.transform.localScale = scale;
            var renderer = item.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            return renderer;
        }

        private void SyncBuildings(GameSimulation sim, SelectionState selection)
        {
            alive.Clear();
            IList<Building> buildings = sim.Buildings;
            for (int i = 0; i < buildings.Count; i++)
            {
                Building building = buildings[i];
                alive.Add(building.Id);
                BuildingView view;
                if (!buildingViews.TryGetValue(building.Id, out view)) { view = CreateBuildingView(building); buildingViews.Add(building.Id, view); }
                float fraction = (float)building.BuildFraction;
                if (building.Completed)
                {
                    view.Box.color = view.BaseColor;
                    view.Box.transform.localScale = Vector3.one;
                }
                else
                {
                    Color ghost = view.BaseColor;
                    ghost.a = 0.55f;
                    view.Box.color = ghost;
                    view.Box.transform.localScale = new Vector3(1f, 0.35f + 0.65f * fraction, 1f);
                }
                view.Ring.enabled = selection.Building == building.Id;

                float bar = -1f;
                Color fill = new Color(0.45f, 0.9f, 0.45f);
                if (!building.Completed) bar = fraction;
                else if (building.QueuedUnits > 0)
                {
                    UnitDef trained = sim.Definitions.FindUnit(building.Def.TrainsUnitId);
                    bar = trained != null ? (float)(building.TrainProgress / trained.TrainSeconds) : 0f;
                    fill = new Color(0.45f, 0.75f, 1f);
                }
                if (building.Completed && building.QueuedUnits == 0 && economy != null)
                {
                    FoodRecipe recipe = economy.Recipe(building.Def.Id);
                    if (recipe != null) bar = (float)(building.ProductionProgress / recipe.seconds);
                }
                view.BarBack.enabled = bar >= 0f;
                view.BarFill.enabled = bar >= 0f;
                if (bar >= 0f)
                {
                    view.BarFill.color = fill;
                    view.BarFill.transform.localScale = new Vector3(view.BarWidth * Mathf.Clamp01(bar) * IsoProjection.PixelsPerUnit, 3f, 1f);
                }
            }
            RemoveStale(buildingViews, delegate(BuildingView v)
            {
                UnityEngine.Object.Destroy(v.Box.gameObject); UnityEngine.Object.Destroy(v.Ring.gameObject);
                UnityEngine.Object.Destroy(v.BarBack.gameObject); UnityEngine.Object.Destroy(v.BarFill.gameObject);
            });
        }

        private BuildingView CreateBuildingView(Building building)
        {
            int size = building.Def.Size;
            int height;
            if (!heights.TryGetValue(building.Def.Id, out height)) height = 12 + 6 * size;
            var view = new BuildingView();
            view.BaseColor = ColorOf(building.Def.Id);
            Vector3 corner = IsoProjection.MapToWorld(building.Origin.X, building.Origin.Y);
            Vector3 centre = IsoProjection.MapToWorld(building.Origin.X + size / 2f, building.Origin.Y + size / 2f);
            view.Box = CreateRenderer("Building_" + building.Id, sprites.Structure(building.Def.Id, size, height), view.BaseColor, IsoProjection.SortOrder(centre.y, 0));
            view.Box.transform.localPosition = corner;
            view.Ring = CreateRenderer("BuildingRing", sprites.TileOutline, new Color(1f, 0.92f, 0.3f), OverlayOrder + 10);
            view.Ring.transform.localPosition = centre;
            view.Ring.transform.localScale = new Vector3(size, size, 1f);
            view.BarWidth = 0.7f * size;
            float top = corner.y + (16f * size + height) / IsoProjection.PixelsPerUnit + 0.12f;
            view.BarBack = CreateRenderer("BarBack", sprites.Pixel, new Color(0f, 0f, 0f, 0.7f), BarOrder);
            view.BarBack.transform.localPosition = new Vector3(corner.x - view.BarWidth / 2f, top, 0f);
            view.BarBack.transform.localScale = new Vector3(view.BarWidth * IsoProjection.PixelsPerUnit, 5f, 1f);
            view.BarFill = CreateRenderer("BarFill", sprites.Pixel, Color.green, BarOrder + 1);
            view.BarFill.transform.localPosition = new Vector3(corner.x - view.BarWidth / 2f, top, 0f);
            return view;
        }

        private void SyncNodes(GameSimulation sim, SelectionState selection)
        {
            alive.Clear();
            IList<ResourceNode> nodes = sim.Nodes;
            for (int i = 0; i < nodes.Count; i++)
            {
                ResourceNode node = nodes[i];
                alive.Add(node.Id);
                NodeView view;
                if (!nodeViews.TryGetValue(node.Id, out view))
                {
                    view = new NodeView();
                    Vector3 centre = IsoProjection.CellCentre(node.Cell);
                    Sprite shape = rockShaped.Contains(node.Def.Id) ? sprites.Rock : sprites.Tree;
                    view.Sprite = CreateRenderer("Node_" + node.Id, shape, ColorOf(node.Def.Id),
                        IsoProjection.SortOrder(centre.y, 0));
                    view.Sprite.transform.localPosition = centre;
                    view.Ring = CreateRenderer("NodeRing", sprites.TileOutline, new Color(1f, 0.92f, 0.3f), OverlayOrder + 10);
                    view.Ring.transform.localPosition = centre;
                    nodeViews.Add(node.Id, view);
                }
                float remaining = node.Initial > 0 ? (float)node.Remaining / node.Initial : 0f;
                view.Sprite.transform.localScale = Vector3.one * (0.6f + 0.4f * remaining);
                view.Ring.enabled = selection.Node == node.Id;
            }
            RemoveStale(nodeViews, delegate(NodeView v)
            { UnityEngine.Object.Destroy(v.Sprite.gameObject); UnityEngine.Object.Destroy(v.Ring.gameObject); });
        }

        private void SyncDestinations(GameSimulation sim, SelectionState selection)
        {
            int used = 0;
            foreach (int id in selection.Units)
            {
                Unit unit = sim.FindUnit(id);
                if (unit == null || !unit.HasPath) continue;
                if (used == destinationMarkers.Count)
                    destinationMarkers.Add(CreateRenderer("Destination", sprites.TileOutline, new Color(0.5f, 1f, 0.6f, 0.8f), OverlayOrder + 20));
                SpriteRenderer marker = destinationMarkers[used++];
                marker.enabled = true;
                marker.transform.localPosition = IsoProjection.CellCentre(unit.PathEnd);
                marker.transform.localScale = new Vector3(0.7f, 0.7f, 1f);
            }
            for (int i = used; i < destinationMarkers.Count; i++) destinationMarkers[i].enabled = false;
        }

        // Rally point of the selected production building (pulsing orange outline).
        private void SyncRally(GameSimulation sim, SelectionState selection, float time)
        {
            Building building = sim.FindBuilding(selection.Building);
            rallyMarker.enabled = building != null && building.HasRally;
            if (!rallyMarker.enabled) return;
            rallyMarker.transform.localPosition = IsoProjection.CellCentre(building.RallyCell);
            rallyMarker.transform.localScale = Vector3.one * (0.8f + 0.12f * Mathf.Sin(time * 5f));
        }

        private void RemoveStale<T>(Dictionary<int, T> views, Action<T> destroy)
        {
            stale.Clear();
            foreach (KeyValuePair<int, T> pair in views) if (!alive.Contains(pair.Key)) stale.Add(pair.Key);
            foreach (int id in stale) { destroy(views[id]); views.Remove(id); }
        }

        // ---- overlays and picking -------------------------------------------------------------

        public void ShowPreview(int size, Cell origin, bool valid)
        {
            Color color = valid ? new Color(0.35f, 0.95f, 0.5f, 0.55f) : new Color(1f, 0.3f, 0.25f, 0.6f);
            int needed = size * size;
            while (previewTiles.Count < needed) previewTiles.Add(CreateRenderer("Preview", sprites.Tile, color, OverlayOrder + 30));
            for (int i = 0; i < previewTiles.Count; i++)
            {
                SpriteRenderer tile = previewTiles[i];
                tile.enabled = i < needed;
                if (!tile.enabled) continue;
                tile.color = color;
                tile.transform.localPosition = IsoProjection.CellCentre(new Cell(origin.X + i % size, origin.Y + i / size));
            }
        }

        public void HidePreview() { foreach (SpriteRenderer tile in previewTiles) tile.enabled = false; }

        public void FlashCommand(Cell cell, bool success, float time)
        {
            commandMarker.enabled = true;
            commandMarker.color = success ? new Color(0.5f, 1f, 0.6f) : new Color(1f, 0.35f, 0.3f);
            commandMarker.transform.localPosition = IsoProjection.CellCentre(cell);
            commandMarkerUntil = time + 0.6f;
        }

        // Unit nearest to a world point (sprite body is above the feet), or 0.
        public int PickUnit(Vector3 world)
        {
            int best = 0;
            float bestDistance = 0.32f;
            foreach (KeyValuePair<int, UnitView> pair in unitViews)
            {
                Vector3 body = pair.Value.World + new Vector3(0f, 0.25f, 0f);
                float distance = Vector2.Distance(new Vector2(body.x, body.y), new Vector2(world.x, world.y));
                if (distance < bestDistance) { bestDistance = distance; best = pair.Key; }
            }
            return best;
        }

        public bool TryGetUnitWorld(int id, out Vector3 world)
        {
            UnitView view;
            if (unitViews.TryGetValue(id, out view)) { world = view.World + new Vector3(0f, 0.2f, 0f); return true; }
            world = Vector3.zero;
            return false;
        }

        public void Dispose()
        {
            if (root != null) UnityEngine.Object.Destroy(root.gameObject);
            sprites.Dispose();
        }
    }
}
