using System;
using System.Collections.Generic;
using LivingNation.Core;
using LivingNation.Core.Sim;
using UnityEngine;

namespace LivingNation.Presentation
{
    internal enum ConstructionStage
    {
        Completed,
        WaitingForCrew,
        WorkerMoving,
        Building,
        ElfAutoBuilding,
        SelfBuilding
    }

    internal struct ConstructionInfo
    {
        public readonly ConstructionStage Stage;
        public readonly int MovingWorkers;
        public readonly int ActiveBuilders;

        public ConstructionInfo(ConstructionStage stage, int movingWorkers, int activeBuilders)
        {
            Stage = stage;
            MovingWorkers = movingWorkers;
            ActiveBuilders = activeBuilders;
        }

        public bool IsActiveWork
        {
            get
            {
                return Stage == ConstructionStage.Building
                    || Stage == ConstructionStage.ElfAutoBuilding
                    || Stage == ConstructionStage.SelfBuilding;
            }
        }
    }

    internal static class ConstructionStateView
    {
        // Stage comes from Core's GameSimulation.SiteStatus (single owner of the crew/race rules);
        // this only adds worker counts for the label and splits racial self-building into the
        // elf-magic and consumed-builder looks. Zero allocations.
        public static ConstructionInfo Inspect(GameSimulation sim, Building site)
        {
            if (site == null || site.Completed) return new ConstructionInfo(ConstructionStage.Completed, 0, 0);
            ConstructionStatus status = sim.SiteStatus(site.Id);
            int moving = 0;
            int building = 0;
            IList<Unit> units = sim.Units;
            int siteId = site.Id;
            for (int i = 0; i < units.Count; i++)
            {
                Unit unit = units[i];
                if (unit.ConstructionId != siteId) continue;
                if (unit.State == UnitState.Building) building++;
                else if (unit.State == UnitState.MovingToBuild) moving++;
            }
            switch (status)
            {
                case ConstructionStatus.SelfBuilding:
                    return new ConstructionInfo(sim.RacialRules != null && sim.RacialRules.consumeBuilder
                        ? ConstructionStage.SelfBuilding : ConstructionStage.ElfAutoBuilding, 0, 0);
                case ConstructionStatus.Constructing: return new ConstructionInfo(ConstructionStage.Building, moving, building);
                case ConstructionStatus.CrewMoving: return new ConstructionInfo(ConstructionStage.WorkerMoving, moving, 0);
                case ConstructionStatus.None: return new ConstructionInfo(ConstructionStage.Completed, 0, 0);
                default: return new ConstructionInfo(ConstructionStage.WaitingForCrew, 0, 0);
            }
        }

        public static string ShortLabel(ConstructionStage stage)
        {
            switch (stage)
            {
                case ConstructionStage.WaitingForCrew: return "인력 대기";
                case ConstructionStage.WorkerMoving: return "일꾼 이동";
                case ConstructionStage.Building: return "건설 중";
                case ConstructionStage.ElfAutoBuilding: return "엘프 자동 건설";
                case ConstructionStage.SelfBuilding: return "자가 건설 중";
                default: return "완공";
            }
        }
    }

    // Draws simulation state with placeholder isometric pixel sprites. It only reads the
    // simulation; positions are interpolated between ticks so movement stays smooth at any speed.
    internal sealed partial class PrototypeMapView : IDisposable
    {
        private readonly FieldLandscape landscape;
        private const int OverlayOrder = -29000;
        private const int BarOrder = 25000;

        private sealed class UnitView
        {
            public GameObject Root; public SpriteRenderer Body; public SpriteRenderer Ring; public SpriteRenderer Cargo;
            public SpriteRenderer ToolSwing; public SpriteRenderer HarvestSpark;
            public MeshFilter ShadowFilter; public MeshRenderer ShadowRenderer; public SpriteRenderer Crown; public int LastStep;
            public bool FacingBack;
            public Vector3 World;
        }
        private sealed class BuildingView
        {
            public SpriteRenderer Box; public MeshRenderer Mesh3D; public GameObject GateProps;
            public string FinalModel; public int LastTier; public float BaseScale;
            public SpriteRenderer Ring; public SpriteRenderer BarBack; public SpriteRenderer BarFill;
            public SpriteRenderer SiteOutline; public SpriteRenderer WorkEffect; public SpriteRenderer DustEffect;
            public SpriteRenderer GlowHalo;
            public Color BaseColor; public float BarWidth; public bool HasHearthGlow;
            public Vector3 EffectOrigin; public Vector3 DustOrigin;
        }
        private sealed class NodeView { public SpriteRenderer Sprite; public MeshRenderer Mesh3D; public float BaseScale; public SpriteRenderer Ring; public bool NearLair; }
        private readonly List<Vector3> lairPositions = new List<Vector3>();

        private readonly Transform root;
        private readonly WorldDefinition economy;
        private readonly int artRace, leaderRow;
        private readonly SpriteFactory sprites = new SpriteFactory();
        private readonly DioramaKit diorama = new DioramaKit();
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
        private readonly SpriteRenderer previewOutline;
        private readonly SpriteRenderer previewGhost;
        private readonly SpriteRenderer commandMarker;
        private readonly SpriteRenderer rallyMarker;
        private float commandMarkerUntil;
        // R03 diorama: standing sprites use the lit pixel shader (sun colour, shadow casting) when it
        // is available; ground marks (rings, tiles, contact shadows, bars) use an overlay shader that
        // ignores terrain depth, since a camera-facing quad centred on the ground half-sinks into it.
        private readonly Material standMaterial;
        private readonly Material overlayMaterial;
        // SpriteRenderers are not drawn into the light's shadow map, so static standing sprites get
        // a shadow-only mesh quad of the same shape (mesh cached per sprite).
        private readonly Dictionary<Sprite, Mesh> shadowMeshes = new Dictionary<Sprite, Mesh>();
        private readonly MaterialPropertyBlock shadowBlock = new MaterialPropertyBlock();
        private readonly Material shadowMaterial;

        public bool HideCharactersInMapView { get; set; }

        public PrototypeMapView(Transform parent, GameSimulation sim, PrototypeConfig config, WorldDefinition economy = null, IntegratedWorld fullWorld = null)
        {
            this.economy = economy;
            if (fullWorld?.Director?.Hero != null)
                foreach (var site in fullWorld.Director.Hero.Landmarks)
                    if (site.Def.Kind == LivingNation.ZeldaDirector.LandmarkKind.BossLair)
                        lairPositions.Add(IsoProjection.MapToWorld(site.Cell.X+.5f,site.Cell.Y+.5f));
            artRace = CrownArt.Race(sim.RacialRules?.id);
            leaderRow = artRace * 6 + (fullWorld?.Player.Leader.gender == "f" ? 5 : 4);
            root = new GameObject("World").transform;
            root.SetParent(parent, false);
            standMaterial = SpriteMaterials.Stand();
            overlayMaterial = SpriteMaterials.Overlay();
            shadowMaterial = SpriteMaterials.Shadow();
            ReadStyle(config);
            EnsureDirectorArt();
            landscape = fullWorld != null ? BuildExpandedContinentalLandscape(sim.Map, fullWorld) : new FieldLandscape(root, sim.Map);
            StampCrags(sim.Map);
            if (fullWorld != null) InitializeNeighborRealms(fullWorld);
            previewOutline = CreateRenderer("PreviewOutline", sprites.TileOutline, Color.white, OverlayOrder + 32, true);
            previewOutline.enabled = false;
            previewGhost = CreateRenderer("PreviewGhost", sprites.Pixel, Color.white, OverlayOrder + 35);
            previewGhost.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            previewGhost.enabled = false;
            commandMarker = CreateRenderer("CommandMarker", sprites.TileOutline, Color.white, OverlayOrder + 50, true);
            commandMarker.enabled = false;
            rallyMarker = CreateRenderer("RallyMarker", sprites.TileOutline, new Color(1f, 0.6f, 0.15f), OverlayOrder + 40, true);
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

        private SpriteRenderer CreateRenderer(string name, Sprite sprite, Color color, int order, bool overlay = false)
        {
            var item = new GameObject(name);
            item.transform.SetParent(root, false);
            item.transform.localRotation = IsoProjection.Billboard;
            var renderer = item.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sortingOrder = order;
            Dress(renderer, overlay);
            return renderer;
        }

        private void Dress(SpriteRenderer renderer, bool overlay)
        {
            Material material = overlay ? overlayMaterial : standMaterial;
            if (material != null) renderer.sharedMaterial = material;
            // Transparent sprites never reach the shadow map; CastShadow adds an alpha-test stand-in.
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
        }

        private MeshFilter CastShadow(SpriteRenderer source)
        {
            if (shadowMaterial == null || source.sprite == null) return null;
            var proxy = new GameObject("ShadowCaster");
            proxy.transform.SetParent(source.transform, false);
            var filter = proxy.AddComponent<MeshFilter>();
            var renderer = proxy.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = shadowMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            renderer.receiveShadows = false;
            ShowShadow(filter, renderer, source.sprite);
            return filter;
        }

        // Points a shadow stand-in at a sprite (used again when a walking unit changes frame).
        private void ShowShadow(MeshFilter filter, MeshRenderer renderer, Sprite sprite)
        {
            Mesh mesh;
            if (!shadowMeshes.TryGetValue(sprite, out mesh)) { mesh = SpriteMesh(sprite); shadowMeshes.Add(sprite, mesh); }
            filter.sharedMesh = mesh;
            shadowBlock.Clear();
            shadowBlock.SetTexture("_MainTex", sprite.texture);
            renderer.SetPropertyBlock(shadowBlock);
        }

        private static Mesh SpriteMesh(Sprite sprite)
        {
            Vector2[] points = sprite.vertices;
            ushort[] order = sprite.triangles;
            var vertices = new Vector3[points.Length];
            var normals = new Vector3[points.Length];
            var colors = new Color[points.Length];
            for (int i = 0; i < points.Length; i++) { vertices[i] = points[i]; normals[i] = Vector3.back; colors[i] = Color.white; }
            var triangles = new int[order.Length];
            for (int i = 0; i < order.Length; i++) triangles[i] = order[i];
            var mesh = new Mesh { name = sprite.name + " shadow" };
            mesh.vertices = vertices; mesh.normals = normals; mesh.colors = colors; mesh.uv = sprite.uv; mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        // Varied trees from a stable cell hash (no per-frame randomness).
        private Sprite TreeAt(Cell cell)
        {
            if (sprites.Trees == null || sprites.Trees.Length == 0) return sprites.Tree;
            int mix = (cell.X * 19349663) ^ (cell.Y * 73856093);
            int pick = (mix ^ (mix >> 7)) & 7;
            return sprites.Trees[pick < 4 ? pick : pick & 2];
        }

        // Impassable rock cells become 3D pixel-textured snow-capped mountain peaks (R30 DioramaKit).
        // Static scenery: created once, parented to the world root, never updated.
        private void StampCrags(GridMap map)
        {
            for (int y = 0; y < map.Height; y++)
                for (int x = 0; x < map.Width; x++)
                {
                    var cell = new Cell(x, y);
                    if (map.TerrainAt(cell).Id != "rock") continue;
                    Vector3 iso = IsoProjection.CellCentre(cell);
                    int hash = (x * 73856093) ^ (y * 19349663);
                    if (diorama.Available)
                    {
                        int peakIdx = ((hash ^ (hash >> 6)) & 0x7fffffff) % 5;
                        float massif = ((x + y) & 1) == 0 ? 0.78f : 0.58f;
                        float scale = massif + 0.16f * Mathf.PerlinNoise(x * .37f, y * .41f);
                        float yaw = ((hash >> 9) & 3) * 90f;
                        diorama.Spawn(root, "Peak3D_" + x + "_" + y, "peak" + peakIdx, IsoProjection.ToGround(iso), scale, yaw, true);
                        continue;
                    }
                    var crag = CreateRenderer("Crag", CrownArt.Peak((hash ^ (hash >> 6)) & 3), Color.white, IsoProjection.SortOrder(iso.y, 0));
                    crag.flipX = false;
                    crag.transform.localPosition = IsoProjection.ToGround(iso);
                    float fallbackMassif = ((x + y) & 1) == 0 ? 0.92f : 0.64f;
                    crag.transform.localScale = Vector3.one * (fallbackMassif + 0.22f * Mathf.PerlinNoise(x * .37f, y * .41f));
                    CastShadow(crag);
                }
        }

        private void Shadow(SpriteRenderer owner,float scale)
        {
            var shadow=Child(owner.gameObject,"Contact shadow",sprites.Shadow,Color.white,Vector3.zero,new Vector3(scale,scale,1),true);
            shadow.sortingOrder=OverlayOrder-1;
        }

        // ---- per-frame sync ------------------------------------------------------------------

        public void Sync(GameSimulation sim, float alpha, SelectionState selection, float time)
        {
            float simTime = (float)(sim.ElapsedSeconds + alpha * sim.TickSeconds);
            SyncNodes(sim, selection);
            SyncBuildings(sim, selection, simTime);
            SyncUnits(sim, alpha, selection, simTime);
            SyncDestinations(sim, selection);
            SyncRally(sim, selection, time);
            if (commandMarker.enabled)
            {
                float remaining = commandMarkerUntil - time;
                if (remaining <= 0f) commandMarker.enabled = false;
                else commandMarker.transform.localScale = Vector3.one * (0.6f + 0.6f * remaining);
            }
        }

        private void SyncUnits(GameSimulation sim, float alpha, SelectionState selection, float simTime)
        {
            alive.Clear();
            IList<Unit> units = sim.Units;   // indexed loops: no enumerator allocation per frame
            int animTick = (int)Mathf.Floor(simTime * 7f);
            int walkTick = (int)Mathf.Floor(simTime * WalkFramesPerSecond);
            int swingTick = (int)Mathf.Floor(simTime * 10f);
            for (int i = 0; i < units.Count; i++)
            {
                Unit unit = units[i];
                alive.Add(unit.Id);
                UnitView view;
                if (!unitViews.TryGetValue(unit.Id, out view)) { view = CreateUnitView(sim, unit); unitViews.Add(unit.Id, view); }
                float mx = Mathf.Lerp((float)unit.PreviousX, (float)unit.X, alpha);
                float my = Mathf.Lerp((float)unit.PreviousY, (float)unit.Y, alpha);
                Vector3 world = IsoProjection.MapToWorld(mx, my);
                view.World = world;
                view.Root.transform.localPosition = IsoProjection.MapToGround(mx, my);

                if (HideCharactersInMapView)
                {
                    view.Root.SetActive(false);
                    continue;
                }
                if (!view.Root.activeSelf) view.Root.SetActive(true);

                bool walking = unit.X != unit.PreviousX || unit.Y != unit.PreviousY;
                bool gathering = unit.State == UnitState.Gathering && !unit.Def.IsLeaderHero;
                if (walking)
                {
                    double dx = unit.X - unit.PreviousX, dy = unit.Y - unit.PreviousY;
                    view.Body.flipX = dx < dy;
                    if (System.Math.Abs(dx + dy) > 0.0005) view.FacingBack = (dx + dy) > 0.0;
                    StepDust(ref view.LastStep, walkTick + unit.Id, mx, my, simTime);
                }
                Sprite frame = CrownArt.Actor(unit.Def.IsLeaderHero ? leaderRow : artRace * 6,
                    (walking ? walkTick : animTick) + unit.Id, walking, gathering || unit.State == UnitState.Building ? (swingTick + unit.Id) & 7 : -1, view.FacingBack);
                if (view.Body.sprite != frame)
                {
                    view.Body.sprite = frame;
                    if (view.ShadowFilter != null) ShowShadow(view.ShadowFilter, view.ShadowRenderer, frame);
                }

                // StarCraft SCV-style harvesting lean/swing + flying sparks/wood-chips & carried resource cargo!
                Vector2 gatherDir = new Vector2(0.18f, 0.08f);
                string gatherRes = unit.GatherResourceId ?? "wood";
                if (gathering && unit.TargetNodeId != 0)
                {
                    ResourceNode targetNode = sim.FindNode(unit.TargetNodeId);
                    if (targetNode != null)
                    {
                        gatherRes = targetNode.Def.Id;
                        Vector3 nodeIso = IsoProjection.CellCentre(targetNode.Cell);
                        Vector2 diff = new Vector2(nodeIso.x - world.x, nodeIso.y - world.y);
                        if (diff.sqrMagnitude > 0.001f) gatherDir = diff.normalized * 0.22f;
                    }
                    float chopPulse = Mathf.Sin(simTime * 16f + unit.Id * 1.7f);
                    view.Body.transform.localPosition = new Vector3(gatherDir.x * Mathf.Max(0f, chopPulse) * 0.35f, Mathf.Abs(chopPulse) * 0.04f, 0f);

                    int sFrame = (swingTick + unit.Id) & 1;
                    view.Body.flipX = gatherDir.x < 0f;
                    view.ToolSwing.enabled = false;   // the pick is part of the HD swing frames
                    view.ToolSwing.sprite = directorArt.HarvestToolSwing(gatherRes, sFrame);
                    view.ToolSwing.transform.localPosition = new Vector3(gatherDir.x * 0.85f, 0.34f + (sFrame == 0 ? 0.08f : -0.02f), 0f);

                    view.HarvestSpark.enabled = sFrame == 1;
                    if (view.HarvestSpark.enabled)
                    {
                        view.HarvestSpark.sprite = directorArt.HarvestSpark(gatherRes, (swingTick / 2 + unit.Id) % 3);
                        view.HarvestSpark.transform.localPosition = new Vector3(gatherDir.x * 1.35f, 0.32f, 0f);
                    }
                }
                else
                {
                    float idleBob = Mathf.Sin(simTime * (unit.Def.IsLeaderHero ? 2.6f : 3.2f) + unit.Id * 1.3f);
                    view.Body.transform.localPosition = new Vector3(0f, walking ? 0f : (idleBob * 0.018f), 0f);
                    view.ToolSwing.enabled = false;
                    view.HarvestSpark.enabled = false;
                }

                int order = IsoProjection.SortOrder(world.y, 0);
                view.Body.sortingOrder = order;
                view.Ring.sortingOrder = order - 1;
                view.Cargo.sortingOrder = order + 2;
                view.ToolSwing.sortingOrder = order + 2;
                view.HarvestSpark.sortingOrder = order + 3;
                if (view.Crown != null) view.Crown.sortingOrder = order + 2;
                view.Ring.enabled = selection.Units.Contains(unit.Id) || unit.Def.IsLeaderHero;

                view.Cargo.enabled = unit.CarryAmount > 0 && !unit.Def.IsLeaderHero;
                if (view.Cargo.enabled)
                {
                    view.Cargo.sprite = directorArt.ResourceCargo(unit.CarryResourceId);
                    view.Cargo.color = Color.white;
                    float haulBounce = walking ? Mathf.Abs(Mathf.Sin(simTime * 11f + unit.Id)) * 0.05f : 0f;
                    view.Cargo.transform.localPosition = new Vector3(0.16f, 0.44f + haulBounce, 0f);
                }
            }
            RemoveStale(unitViews, delegate(UnitView v) { UnityEngine.Object.Destroy(v.Root); });
        }

        private UnitView CreateUnitView(GameSimulation sim, Unit unit)
        {
            var view = new UnitView();
            view.Root = new GameObject("Unit_" + unit.Id);
            view.Root.transform.SetParent(root, false);
            view.Root.transform.localRotation = IsoProjection.Billboard;
            // The worker art is a white/ivory base; the race colour from the config tints it.
            view.Body = Child(view.Root, "Body", CrownArt.Actor(artRace*6,0), Color.white, Vector3.zero, Vector3.one, false);
            if (unit.Def.IsLeaderHero)
            {
                EnsureDirectorArt();
                view.Body.sprite = CrownArt.Actor(leaderRow, 0);
                view.Body.color = Color.white;
                view.Body.transform.localScale = Vector3.one * 1.15f;
            }
            Shadow(view.Body,.52f);
            view.ShadowFilter = CastShadow(view.Body);
            if (view.ShadowFilter != null) view.ShadowRenderer = view.ShadowFilter.GetComponent<MeshRenderer>();
            EnsureDirectorArt();
            view.Ring = Child(view.Root, "Ring", sprites.TileOutline, new Color(1f, 0.92f, 0.3f), Vector3.zero, new Vector3(0.6f, 0.6f, 1f), true);
            view.Cargo = Child(view.Root, "Cargo", directorArt.ResourceCargo("wood"), Color.white, new Vector3(0.16f, 0.44f, 0f), new Vector3(0.95f, 0.95f, 1f), false);
            view.Cargo.enabled = false;
            view.ToolSwing = Child(view.Root, "ToolSwing", directorArt.HarvestToolSwing("wood", 0), Color.white, new Vector3(0.18f, 0.36f, 0f), new Vector3(0.95f, 0.95f, 1f), false);
            view.ToolSwing.enabled = false;
            view.HarvestSpark = Child(view.Root, "HarvestSpark", directorArt.HarvestSpark("wood", 0), Color.white, new Vector3(0.24f, 0.34f, 0f), Vector3.one, true);
            view.HarvestSpark.enabled = false;
            return view;
        }

        // Children of a billboard root: local offsets are picture-space (right/up) as before.
        private SpriteRenderer Child(GameObject parent, string name, Sprite sprite, Color color, Vector3 position, Vector3 scale, bool overlay)
        {
            var item = new GameObject(name);
            item.transform.SetParent(parent.transform, false);
            item.transform.localPosition = position;
            item.transform.localScale = scale;
            var renderer = item.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            Dress(renderer, overlay);
            return renderer;
        }

        private void SyncBuildings(GameSimulation sim, SelectionState selection, float simTime)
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
                ConstructionInfo info = ConstructionStateView.Inspect(sim, building);
                if (building.Completed)
                {
                    if (view.Mesh3D != null)
                    {
                        if (building.Def.Size == 3)
                        {
                            // Keep visually evolves from Tier 3 -> 5 as the kingdom builds more structures!
                            int tier = Mathf.Clamp(3 + (buildings.Count - 1) / 4, 3, 5);
                            if (tier != view.LastTier)
                            {
                                view.LastTier = tier;
                                view.FinalModel = DioramaKit.BuildingModel(building.Def.Id, artRace, tier);
                            }
                        }
                        diorama.SwapMesh(view.Mesh3D, view.FinalModel);
                        view.Mesh3D.transform.localScale = Vector3.one * view.BaseScale;
                        diorama.SetStyle(view.Mesh3D, Color.white, 1f);
                        if (view.GateProps != null && !view.GateProps.activeSelf) view.GateProps.SetActive(true);
                    }
                    else if (building.Def.Size == 3)
                    {
                        Sprite seat = CrownArt.Building(building.Def.Id, artRace, (int)(simTime * 4));
                        if (seat != null && view.Box.sprite != seat) view.Box.sprite = seat;
                    }
                    view.Box.color = view.BaseColor;
                    view.Box.transform.localScale = Vector3.one;
                    view.SiteOutline.enabled = false;
                    view.WorkEffect.enabled = false;
                    view.DustEffect.enabled = false;
                    if (view.GlowHalo != null && view.HasHearthGlow)
                    {
                        view.GlowHalo.enabled = true;
                        float flicker = 0.88f + 0.12f * Mathf.Sin(simTime * 5.2f + building.Id * 2.1f);
                        float haloAlpha = view.Mesh3D != null ? 0.14f : 0.34f;
                        view.GlowHalo.transform.localScale = Vector3.one * (1.55f * flicker);
                        view.GlowHalo.color = new Color(1f, 0.78f, 0.42f, haloAlpha * flicker);
                    }
                }
                else
                {
                    if (view.Mesh3D != null)
                    {
                        diorama.SwapMesh(view.Mesh3D, "site");
                        view.Mesh3D.transform.localScale = new Vector3(view.BaseScale, view.BaseScale * (0.45f + 0.55f * fraction), view.BaseScale);
                        diorama.SetStyle(view.Mesh3D, info.Stage == ConstructionStage.ElfAutoBuilding ? new Color(0.75f, 1f, 0.94f) : Color.white, 0.72f + 0.28f * fraction);
                        if (view.GateProps != null && view.GateProps.activeSelf) view.GateProps.SetActive(false);
                    }
                    if (view.GlowHalo != null) view.GlowHalo.enabled = false;
                    view.Box.transform.localScale = new Vector3(1f, 0.35f + 0.65f * fraction, 1f);
                    view.SiteOutline.enabled = true;
                    if (info.Stage == ConstructionStage.WaitingForCrew)
                    {
                        Color waitTint = Color.Lerp(view.BaseColor, new Color(0.55f, 0.62f, 0.72f), 0.45f);
                        waitTint.a = 0.42f;
                        view.Box.color = waitTint;
                        view.SiteOutline.sprite = sprites.DashedOutline;
                        view.SiteOutline.color = new Color(0.78f, 0.72f, 0.54f, 0.70f);
                        view.WorkEffect.enabled = false;
                        view.DustEffect.enabled = false;
                    }
                    else if (info.Stage == ConstructionStage.WorkerMoving)
                    {
                        Color moveTint = view.BaseColor;
                        moveTint.a = 0.54f;
                        view.Box.color = moveTint;
                        view.SiteOutline.sprite = sprites.DashedOutline;
                        view.SiteOutline.color = new Color(0.54f, 0.86f, 0.98f, 0.82f);
                        view.WorkEffect.enabled = false;
                        view.DustEffect.enabled = false;
                    }
                    else if (info.Stage == ConstructionStage.Building)
                    {
                        Color workTint = view.BaseColor;
                        workTint.a = 0.68f + 0.24f * fraction;
                        view.Box.color = workTint;
                        view.SiteOutline.sprite = sprites.TileOutline;
                        view.SiteOutline.color = new Color(0.96f, 0.78f, 0.34f, 0.78f);
                        int frame = ((int)Mathf.Floor(simTime * 5f) + building.Id) % sprites.BuildWorkFrames.Length;
                        if (frame < 0) frame += sprites.BuildWorkFrames.Length;
                        view.WorkEffect.enabled = true;
                        view.WorkEffect.sprite = sprites.BuildWorkFrames[frame];
                        view.WorkEffect.color = Color.white;
                        view.WorkEffect.transform.localPosition = view.EffectOrigin + IsoProjection.Up * ((frame == 0 ? 1f : 0f) / IsoProjection.PixelsPerUnit);
                        view.DustEffect.enabled = true;
                        view.DustEffect.sprite = sprites.BuildDustFrames[frame];
                        view.DustEffect.color = Color.white;
                        view.DustEffect.transform.localPosition = view.DustOrigin;
                    }
                    else if (info.Stage == ConstructionStage.ElfAutoBuilding)
                    {
                        Color elfTint = Color.Lerp(view.BaseColor, new Color(0.68f, 0.98f, 0.88f), 0.28f);
                        elfTint.a = 0.66f + 0.28f * fraction;
                        view.Box.color = elfTint;
                        view.SiteOutline.sprite = sprites.TileOutline;
                        view.SiteOutline.color = new Color(0.42f, 0.96f, 0.82f, 0.85f);
                        int frame = ((int)Mathf.Floor(simTime * 4f) + building.Id) % sprites.MagicBuildFrames.Length;
                        if (frame < 0) frame += sprites.MagicBuildFrames.Length;
                        int second = (frame + 1) % sprites.MagicBuildFrames.Length;
                        view.WorkEffect.enabled = true;
                        view.WorkEffect.sprite = sprites.MagicBuildFrames[frame];
                        view.WorkEffect.color = new Color(0.85f, 1f, 0.94f, 0.95f);
                        view.WorkEffect.transform.localPosition = view.EffectOrigin;
                        view.DustEffect.enabled = true;
                        view.DustEffect.sprite = sprites.MagicBuildFrames[second];
                        view.DustEffect.color = new Color(0.62f, 0.95f, 0.84f, 0.80f);
                        view.DustEffect.transform.localPosition = view.DustOrigin;
                    }
                    else
                    {
                        Color selfTint = Color.Lerp(view.BaseColor, new Color(0.86f, 0.64f, 0.94f), 0.22f);
                        selfTint.a = 0.68f + 0.24f * fraction;
                        view.Box.color = selfTint;
                        view.SiteOutline.sprite = sprites.TileOutline;
                        view.SiteOutline.color = new Color(0.84f, 0.56f, 0.90f, 0.80f);
                        int frame = ((int)Mathf.Floor(simTime * 4f) + building.Id) % sprites.BuildDustFrames.Length;
                        if (frame < 0) frame += sprites.BuildDustFrames.Length;
                        view.WorkEffect.enabled = false;
                        view.DustEffect.enabled = true;
                        view.DustEffect.sprite = sprites.BuildDustFrames[frame];
                        view.DustEffect.color = new Color(0.88f, 0.68f, 0.94f, 0.88f);
                        view.DustEffect.transform.localPosition = view.DustOrigin;
                    }
                }
                view.Ring.enabled = selection.Building == building.Id;

                float bar = -1f;
                Color fill = new Color(0.45f, 0.9f, 0.45f);
                if (!building.Completed)
                {
                    if (info.IsActiveWork)
                    {
                        bar = fraction;
                        fill = info.Stage == ConstructionStage.ElfAutoBuilding ? new Color(0.42f, 0.95f, 0.80f)
                            : info.Stage == ConstructionStage.SelfBuilding ? new Color(0.78f, 0.56f, 0.92f)
                            : new Color(0.45f, 0.9f, 0.45f);
                    }
                    else if (fraction > 0.001f)
                    {
                        bar = fraction;
                        fill = info.Stage == ConstructionStage.WorkerMoving
                            ? new Color(0.52f, 0.80f, 0.92f)
                            : new Color(0.68f, 0.66f, 0.58f);
                    }
                }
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
                UnityEngine.Object.Destroy(v.Box.gameObject);
                if (v.Mesh3D != null) UnityEngine.Object.Destroy(v.Mesh3D.gameObject);
                if (v.GateProps != null) UnityEngine.Object.Destroy(v.GateProps);
                UnityEngine.Object.Destroy(v.Ring.gameObject);
                UnityEngine.Object.Destroy(v.BarBack.gameObject); UnityEngine.Object.Destroy(v.BarFill.gameObject);
                UnityEngine.Object.Destroy(v.SiteOutline.gameObject); UnityEngine.Object.Destroy(v.WorkEffect.gameObject);
                UnityEngine.Object.Destroy(v.DustEffect.gameObject);
                if (v.GlowHalo != null) UnityEngine.Object.Destroy(v.GlowHalo.gameObject);
            });
        }

        private BuildingView CreateBuildingView(Building building)
        {
            int size = building.Def.Size;
            int height;
            if (!heights.TryGetValue(building.Def.Id, out height)) height = 12 + 6 * size;
            var view = new BuildingView();
            // R03/R30: 3D DioramaKit pixel-textured architecture on exact square-grid footprint; falls back to 2D sprite if absent.
            view.BaseColor = Color.white;
            Vector3 corner = IsoProjection.MapToWorld(building.Origin.X, building.Origin.Y);
            Vector3 centre = IsoProjection.MapToWorld(building.Origin.X + size / 2f, building.Origin.Y + size / 2f);
            view.Box = CreateRenderer("Building_" + building.Id, CrownArt.Building(building.Def.Id, artRace, 0) ?? sprites.Structure(building.Def.Id, size, height), view.BaseColor, IsoProjection.SortOrder(centre.y, 0));
            view.Box.transform.localPosition = IsoProjection.ToGround(corner);
            string model3D = diorama.Available ? DioramaKit.BuildingModel(building.Def.Id, artRace, 3) : null;
            if (model3D != null)
            {
                view.FinalModel = model3D;
                view.LastTier = 3;
                view.BaseScale = DioramaKit.BuildingScale(building.Def.Id, size);
                Vector3 groundCenter = IsoProjection.ToGround(centre);
                view.Mesh3D = diorama.Spawn(root, "Building3D_" + building.Id, building.Completed ? model3D : "site", groundCenter, view.BaseScale, 0f, true);
                if (view.Mesh3D != null)
                {
                    view.Box.enabled = false;
                    // Elden Ring x Octopath warm glowing braziers flanking the capital keep gate!
                    if (size >= 3)
                    {
                        view.GateProps = new GameObject("KeepGateBraziers_" + building.Id);
                        view.GateProps.transform.SetParent(root, false);
                        view.GateProps.transform.localPosition = groundCenter;
                        diorama.Spawn(view.GateProps.transform, "BrazierL", "brazier", new Vector3(-0.68f, 0f, -1.20f), 0.78f, 0f, true);
                        diorama.Spawn(view.GateProps.transform, "BrazierR", "brazier", new Vector3(0.68f, 0f, -1.20f), 0.78f, 0f, true);
                        view.GateProps.SetActive(building.Completed);
                    }
                }
            }
            if (view.Mesh3D == null)
            {
                Shadow(view.Box, size * .8f);
                CastShadow(view.Box);
            }
            view.Ring = CreateRenderer("BuildingRing", sprites.TileOutline, new Color(1f, 0.92f, 0.3f), OverlayOrder + 10, true);
            view.Ring.transform.localPosition = IsoProjection.ToGround(centre);
            view.Ring.transform.localScale = new Vector3(size, size, 1f);
            view.BarWidth = 0.7f * size;
            float top = corner.y + (16f * size + height) / IsoProjection.PixelsPerUnit + 0.12f;
            Vector3 bar = new Vector3(corner.x - view.BarWidth / 2f, top, 0f);
            view.BarBack = CreateRenderer("BarBack", sprites.Pixel, new Color(0f, 0f, 0f, 0.7f), BarOrder, true);
            IsoProjection.Float(view.BarBack.transform, corner, bar);
            view.BarBack.transform.localScale = new Vector3(view.BarWidth * IsoProjection.PixelsPerUnit, 5f, 1f);
            view.BarFill = CreateRenderer("BarFill", sprites.Pixel, Color.green, BarOrder + 1, true);
            IsoProjection.Float(view.BarFill.transform, corner, bar);
            view.SiteOutline = CreateRenderer("SiteOutline", sprites.DashedOutline, Color.white, OverlayOrder + 8, true);
            view.SiteOutline.transform.localPosition = IsoProjection.ToGround(centre);
            view.SiteOutline.transform.localScale = new Vector3(size, size, 1f);
            view.SiteOutline.enabled = false;
            // Effect anchors are stored as diorama positions (ground under the corner + picture offset).
            view.EffectOrigin = IsoProjection.Lift(corner, centre.x + 0.16f * size - corner.x, (6f * size + height * 0.45f) / IsoProjection.PixelsPerUnit);
            view.DustOrigin = IsoProjection.Lift(corner, centre.x - 0.14f * size - corner.x, (5f * size) / IsoProjection.PixelsPerUnit);
            view.WorkEffect = CreateRenderer("SiteWork", sprites.BuildWorkFrames[0], Color.white, IsoProjection.SortOrder(centre.y, 12));
            view.WorkEffect.transform.localPosition = view.EffectOrigin;
            view.WorkEffect.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            view.WorkEffect.enabled = false;
            view.DustEffect = CreateRenderer("SiteDust", sprites.BuildDustFrames[0], Color.white, IsoProjection.SortOrder(centre.y, 11));
            view.DustEffect.transform.localPosition = view.DustOrigin;
            view.DustEffect.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            view.DustEffect.enabled = false;

            string bid = building.Def.Id;
            view.HasHearthGlow = bid.EndsWith("_castle", StringComparison.Ordinal) || bid == "town_center" || bid == "house" || bid == "storage";
            if (view.HasHearthGlow)
            {
                EnsureDirectorArt();
                view.GlowHalo = CreateRenderer("HearthGlow", directorArt.WarmGlowHalo, new Color(1f, 0.78f, 0.42f, 0.34f), IsoProjection.SortOrder(centre.y, 20), true);
                view.GlowHalo.transform.localPosition = IsoProjection.Lift(corner, centre.x - corner.x, (6f * size + height * 0.25f) / IsoProjection.PixelsPerUnit);
                view.GlowHalo.transform.localScale = Vector3.one * (size >= 3 ? 2.6f : 1.5f);
                view.GlowHalo.enabled = building.Completed;
            }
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
                    bool stone=rockShaped.Contains(node.Def.Id);
                    Sprite shape = stone ? sprites.Rock : TreeAt(node.Cell);
                    // Shorter foreground saplings preserve the resource and its pickable cell.
                    if (!stone)
                        foreach (var lair in lairPositions)
                            if (Mathf.Abs(centre.x - lair.x) < 1.3f && centre.y < lair.y && centre.y > lair.y - 1.4f)
                                view.NearLair = true;
                    view.Sprite = CreateRenderer("Node_" + node.Id, shape, stone?ColorOf(node.Def.Id):Color.white,
                        IsoProjection.SortOrder(centre.y, 0));
                    view.Sprite.transform.localPosition = IsoProjection.ToGround(centre);
                    if (diorama.Available)
                    {
                        string nModel = stone
                            ? DioramaKit.RockModel(node.Def.Id, node.Cell.X, node.Cell.Y)
                            : DioramaKit.TreeModel(node.Cell.X, node.Cell.Y, artRace);
                        float yaw = (((node.Cell.X * 17 + node.Cell.Y * 31) & 3)) * 90f;
                        view.BaseScale = stone ? 0.98f : (view.NearLair ? 0.42f : 0.86f + 0.04f * (node.Id % 5));
                        view.Mesh3D = diorama.Spawn(root, "Node3D_" + node.Id, nModel, IsoProjection.ToGround(centre), view.BaseScale, yaw, true);
                        if (view.Mesh3D != null) view.Sprite.enabled = false;
                    }
                    if (view.Mesh3D == null)
                    {
                        Shadow(view.Sprite, .93f);
                        CastShadow(view.Sprite);
                    }
                    view.Ring = CreateRenderer("NodeRing", sprites.TileOutline, new Color(1f, 0.92f, 0.3f), OverlayOrder + 10, true);
                    view.Ring.transform.localPosition = IsoProjection.ToGround(centre);
                    nodeViews.Add(node.Id, view);
                }
                float remaining = node.Initial > 0 ? (float)node.Remaining / node.Initial : 0f;
                if (view.Mesh3D != null)
                    view.Mesh3D.transform.localScale = Vector3.one * (0.58f + 0.42f * remaining) * view.BaseScale;
                else
                    view.Sprite.transform.localScale = Vector3.one * (0.6f + 0.4f * remaining) * (view.NearLair ? .36f : .89f + .035f * (node.Id % 6));
                view.Ring.enabled = selection.Node == node.Id;
            }
            RemoveStale(nodeViews, delegate(NodeView v)
            {
                UnityEngine.Object.Destroy(v.Sprite.gameObject);
                if (v.Mesh3D != null) UnityEngine.Object.Destroy(v.Mesh3D.gameObject);
                UnityEngine.Object.Destroy(v.Ring.gameObject);
            });
        }

        private void SyncDestinations(GameSimulation sim, SelectionState selection)
        {
            int used = 0;
            foreach (int id in selection.Units)
            {
                Unit unit = sim.FindUnit(id);
                if (unit == null || !unit.HasPath) continue;
                if (used == destinationMarkers.Count)
                    destinationMarkers.Add(CreateRenderer("Destination", sprites.TileOutline, new Color(0.5f, 1f, 0.6f, 0.8f), OverlayOrder + 20, true));
                SpriteRenderer marker = destinationMarkers[used++];
                marker.enabled = true;
                marker.transform.localPosition = IsoProjection.ToGround(IsoProjection.CellCentre(unit.PathEnd));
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
            rallyMarker.transform.localPosition = IsoProjection.ToGround(IsoProjection.CellCentre(building.RallyCell));
            rallyMarker.transform.localScale = Vector3.one * (0.8f + 0.12f * Mathf.Sin(time * 5f));
        }

        private void RemoveStale<T>(Dictionary<int, T> views, Action<T> destroy)
        {
            stale.Clear();
            foreach (KeyValuePair<int, T> pair in views) if (!alive.Contains(pair.Key)) stale.Add(pair.Key);
            foreach (int id in stale) { destroy(views[id]); views.Remove(id); }
        }

        // ---- overlays and picking -------------------------------------------------------------

        public void ShowPreview(BuildingDef def, Cell origin, bool valid, GameSimulation sim)
        {
            int size = def.Size;
            int needed = size * size;
            while (previewTiles.Count < needed) previewTiles.Add(CreateRenderer("Preview", sprites.Tile, Color.white, OverlayOrder + 30, true));
            for (int i = 0; i < previewTiles.Count; i++)
            {
                SpriteRenderer tile = previewTiles[i];
                tile.enabled = i < needed;
                if (!tile.enabled) continue;
                Cell cell = new Cell(origin.X + i % size, origin.Y + i / size);
                tile.transform.localPosition = IsoProjection.ToGround(IsoProjection.CellCentre(cell));
                if (valid)
                {
                    tile.sprite = sprites.Tile;
                    tile.color = new Color(0.30f, 0.92f, 0.52f, 0.38f);
                }
                else
                {
                    bool cellBlocked = !sim.Map.IsPassable(cell) || HasUnitAt(sim, cell);
                    tile.sprite = sprites.BlockedTile;
                    tile.color = cellBlocked ? new Color(1f, 0.25f, 0.22f, 0.78f) : new Color(0.95f, 0.42f, 0.28f, 0.44f);
                }
            }
            Vector3 centre = IsoProjection.MapToWorld(origin.X + size / 2f, origin.Y + size / 2f);
            previewOutline.enabled = true;
            previewOutline.sprite = valid ? sprites.TileOutline : sprites.DashedOutline;
            previewOutline.color = valid ? new Color(0.45f, 1f, 0.65f, 0.95f) : new Color(1f, 0.30f, 0.25f, 0.98f);
            previewOutline.transform.localPosition = IsoProjection.ToGround(centre);
            previewOutline.transform.localScale = new Vector3(size, size, 1f);

            int height;
            if (!heights.TryGetValue(def.Id, out height)) height = 12 + 6 * size;
            previewGhost.enabled = true;
            previewGhost.sprite = CrownArt.Building(def.Id, artRace, 0) ?? sprites.Structure(def.Id, size, height);
            previewGhost.transform.localPosition = IsoProjection.MapToGround(origin.X, origin.Y);
            previewGhost.sortingOrder = IsoProjection.SortOrder(centre.y, 6);
            Color baseTint = Color.white;
            Color ghost = valid ? Color.Lerp(baseTint, new Color(0.75f, 1f, 0.82f), 0.32f) : Color.Lerp(baseTint, new Color(1f, 0.35f, 0.32f), 0.62f);
            ghost.a = valid ? 0.64f : 0.44f;
            previewGhost.color = ghost;
        }

        private static bool HasUnitAt(GameSimulation sim, Cell cell)
        {
            IList<Unit> units = sim.Units;
            for (int i = 0; i < units.Count; i++) if (units[i].Cell.Equals(cell)) return true;
            return false;
        }

        public void HidePreview()
        {
            for (int i = 0; i < previewTiles.Count; i++) previewTiles[i].enabled = false;
            previewOutline.enabled = false;
            previewGhost.enabled = false;
        }

        public void FlashCommand(Cell cell, bool success, float time)
        {
            commandMarker.enabled = true;
            commandMarker.color = success ? new Color(0.5f, 1f, 0.6f) : new Color(1f, 0.35f, 0.3f);
            commandMarker.transform.localPosition = IsoProjection.ToGround(IsoProjection.CellCentre(cell));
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
            landscape.Dispose();
            if (root != null) UnityEngine.Object.Destroy(root.gameObject);
            sprites.Dispose();
            diorama.Dispose();
            if (directorArt != null) directorArt.Dispose();
            foreach (Mesh mesh in shadowMeshes.Values) UnityEngine.Object.Destroy(mesh);
            if (standMaterial != null) UnityEngine.Object.Destroy(standMaterial);
            if (overlayMaterial != null) UnityEngine.Object.Destroy(overlayMaterial);
            if (shadowMaterial != null) UnityEngine.Object.Destroy(shadowMaterial);
        }
    }
}
