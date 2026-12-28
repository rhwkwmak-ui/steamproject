using System;
using System.Collections.Generic;
using LivingNation.Core;
using LivingNation.Core.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace LivingNation.Presentation
{
    internal sealed partial class PrototypeMapView
    {
        public const int WorldMinCell = -36;
        public const int WorldMaxCell = 68;
        public const int WorldSpanCells = WorldMaxCell - WorldMinCell; // 104 x 104 seamless continent

        private static readonly string[] NeighborCapitalNames =
        {
            "회백성", "남풍항", "녹음성", "서리첨탑", "이끼정원", "새벽수림", "적사성", "동녘보루"
        };

        // 7 surrounding 32x32 neighbor kingdom sectors around the player's (0..31, 0..31) homeland
        // separated by 4-cell border rivers, bridges, and dashed golden Voronoi national borders.
        private static readonly Cell[] NeighborSectorOffsets =
        {
            new Cell(-36, 0),
            new Cell(36, 0),
            new Cell(0, -36),
            new Cell(0, 36),
            new Cell(-36, -36),
            new Cell(36, -36),
            new Cell(36, 36)
        };

        private sealed class NeighborBuildingEntry
        {
            public SpriteRenderer Renderer;
            public MeshRenderer Mesh3D;
        }

        private sealed class NeighborWorkerEntry
        {
            public GameObject Root;
            public SpriteRenderer Body;
            public SpriteRenderer Cargo;
        }

        private sealed class NeighborKingdomSector
        {
            public int NationIndex;
            public Cell OriginOffset;
            public Cell CapitalWorldCell;
            public GameObject SectorRoot;
            public readonly Dictionary<int, NeighborBuildingEntry> Buildings = new Dictionary<int, NeighborBuildingEntry>();
            public readonly Dictionary<int, NeighborWorkerEntry> Workers = new Dictionary<int, NeighborWorkerEntry>();
            public Button FloatingBanner;
        }

        private readonly List<NeighborKingdomSector> neighborSectors = new List<NeighborKingdomSector>();
        private readonly HashSet<int> neighborAliveScratch = new HashSet<int>();
        private VisualElement neighborBannerLayer;

        private FieldLandscape BuildExpandedContinentalLandscape(GridMap playerMap, IntegratedWorld fullWorld)
        {
            var sectorByOffset = new Dictionary<long, GridMap>();
            var capitals = new List<Cell>(8);
            capitals.Add(new Cell(15, 15)); // Player capital center

            int slot = 0;
            for (int n = 0; n < fullWorld.Nations.Count && slot < NeighborSectorOffsets.Length; n++)
            {
                if (n == fullWorld.PlayerIndex) continue;
                Cell off = NeighborSectorOffsets[slot++];
                sectorByOffset[PackSectorKey(off.X, off.Y)] = fullWorld.Nations[n].City.Map;
                capitals.Add(new Cell(off.X + 15, off.Y + 15));
            }

            return new FieldLandscape(
                root,
                WorldSpanCells,
                WorldSpanCells,
                WorldMinCell,
                WorldMinCell,
                (lx, ly) => SampleContinentalTerrain(playerMap, sectorByOffset, WorldMinCell + lx, WorldMinCell + ly),
                capitals.ToArray());
        }

        private static long PackSectorKey(int ox, int oy)
        {
            return ((long)ox << 32) ^ (uint)oy;
        }

        private static string SampleContinentalTerrain(GridMap playerMap, Dictionary<long, GridMap> neighborMaps, int wx, int wy)
        {
            // 1) Player homeland (exact 0..31 x 0..31)
            if (wx >= 0 && wx < playerMap.Width && wy >= 0 && wy < playerMap.Height)
                return playerMap.TerrainAt(new Cell(wx, wy)).Id;

            // 2) Neighboring kingdom 32x32 sectors
            for (int i = 0; i < NeighborSectorOffsets.Length; i++)
            {
                Cell off = NeighborSectorOffsets[i];
                if (wx >= off.X && wx < off.X + 32 && wy >= off.Y && wy < off.Y + 32)
                {
                    GridMap nmap;
                    if (neighborMaps.TryGetValue(PackSectorKey(off.X, off.Y), out nmap))
                    {
                        string tid = nmap.TerrainAt(new Cell(wx - off.X, wy - off.Y)).Id;
                        // Turn outer ocean edges facing inland borders into passable borderlands
                        if (tid == "sea" && wx > WorldMinCell + 6 && wx < WorldMaxCell - 6 && wy > WorldMinCell + 6 && wy < WorldMaxCell - 6)
                            return "grass";
                        return tid;
                    }
                }
            }

            // 3) Outer continental coastline rim
            if (wx <= WorldMinCell + 2 || wx >= WorldMaxCell - 3 || wy <= WorldMinCell + 2 || wy >= WorldMaxCell - 3)
                return "sea";

            // 4) 4-cell borderlands between kingdoms: scenic border rivers with land bridges/fords & mountain passes!
            bool inVerticalCorridor = (wx >= -4 && wx < 0) || (wx >= 32 && wx < 36);
            bool inHorizontalCorridor = (wy >= -4 && wy < 0) || (wy >= 32 && wy < 36);

            // Wide stone-ford highway bridges at center of each border (13..18)
            bool onBridgeX = ((wy % 36 + 36) % 36) >= 13 && ((wy % 36 + 36) % 36) <= 18;
            bool onBridgeY = ((wx % 36 + 36) % 36) >= 13 && ((wx % 36 + 36) % 36) <= 18;

            if (inVerticalCorridor && !onBridgeX && (wx == -2 || wx == 33))
                return "water";
            if (inHorizontalCorridor && !onBridgeY && (wy == -2 || wy == 33))
                return "water";

            float nVal = Mathf.PerlinNoise((wx + 80) * 0.19f, (wy + 80) * 0.19f);
            if (!onBridgeX && !onBridgeY && nVal > 0.77f) return "rock";
            if (nVal < 0.24f) return "desert";
            return "grass";
        }

        private void InitializeNeighborRealms(IntegratedWorld fullWorld)
        {
            var container = new GameObject("NeighborRealms").transform;
            container.SetParent(root, false);

            // R30 Elden Ring x Octopath 3D stone bridges across the 4 homeland border river crossings!
            if (diorama.Available)
            {
                diorama.Spawn(container, "BorderBridge_West", "stone_bridge", IsoProjection.MapToGround(-2f, 15.5f), 1.35f, 0f, true);
                diorama.Spawn(container, "BorderBridge_East", "stone_bridge", IsoProjection.MapToGround(33.5f, 15.5f), 1.35f, 0f, true);
                diorama.Spawn(container, "BorderBridge_South", "stone_bridge", IsoProjection.MapToGround(15.5f, -2f), 1.35f, 90f, true);
                diorama.Spawn(container, "BorderBridge_North", "stone_bridge", IsoProjection.MapToGround(15.5f, 33.5f), 1.35f, 90f, true);
            }

            // Borderland trees & bridge markers along corridors
            int slot = 0;
            for (int n = 0; n < fullWorld.Nations.Count && slot < NeighborSectorOffsets.Length; n++)
            {
                if (n == fullWorld.PlayerIndex) continue;
                Cell off = NeighborSectorOffsets[slot++];
                var sec = new NeighborKingdomSector
                {
                    NationIndex = n,
                    OriginOffset = off,
                    CapitalWorldCell = new Cell(off.X + 15, off.Y + 15),
                    SectorRoot = new GameObject("Neighbor_" + fullWorld.Nations[n].Leader.id)
                };
                sec.SectorRoot.transform.SetParent(container, false);

                // Stamp curated scenic trees, rocks, and resource nodes from that neighbor's real city
                GameSimulation nSim = fullWorld.Nations[n].City;
                IList<ResourceNode> nNodes = nSim.Nodes;
                for (int i = 0; i < nNodes.Count; i += 2) // stride 2 keeps draw calls light while looking lush!
                {
                    ResourceNode node = nNodes[i];
                    Cell wc = new Cell(off.X + node.Cell.X, off.Y + node.Cell.Y);
                    Vector3 iso = IsoProjection.CellCentre(wc);
                    bool isRock = rockShaped.Contains(node.Def.Id);
                    if (diorama.Available)
                    {
                        string nm = isRock ? DioramaKit.RockModel(node.Def.Id, wc.X, wc.Y) : DioramaKit.TreeModel(wc.X, wc.Y, CrownArt.Race(fullWorld.Nations[n].Race.id));
                        diorama.Spawn(sec.SectorRoot.transform, "NNode3D_" + node.Id, nm, IsoProjection.ToGround(iso), isRock ? 0.95f : 0.88f, ((wc.X * 13 + wc.Y * 7) & 3) * 90f, true);
                        continue;
                    }
                    Sprite sp = isRock ? sprites.Rock : TreeAt(wc);
                    SpriteRenderer sr = CreateSectorRenderer(sec.SectorRoot.transform, "NNode_" + node.Id, sp,
                        isRock ? ColorOf(node.Def.Id) : Color.white, IsoProjection.SortOrder(iso.y, 0), false);
                    sr.transform.localPosition = IsoProjection.ToGround(iso);
                    Shadow(sr, 0.88f);
                }

                // Stamp royal heraldic banners at the neighbor's border bridge & castle gate
                Vector3 gateIso = IsoProjection.CellCentre(new Cell(off.X + 15, off.Y + 12));
                SpriteRenderer flag = CreateSectorRenderer(sec.SectorRoot.transform, "KingdomBanner", directorArt.Banner(0),
                    Color.white, IsoProjection.SortOrder(gateIso.y, 2), false);
                flag.transform.localPosition = IsoProjection.ToGround(gateIso);

                neighborSectors.Add(sec);
            }
        }

        private SpriteRenderer CreateSectorRenderer(Transform parent, string name, Sprite sprite, Color color, int order, bool overlay)
        {
            var item = new GameObject(name);
            item.transform.SetParent(parent, false);
            item.transform.localRotation = IsoProjection.Billboard;
            var renderer = item.AddComponent<SpriteRenderer>();
            renderer.sprite = sprite;
            renderer.color = color;
            renderer.sortingOrder = order;
            Dress(renderer, overlay);
            return renderer;
        }

        public void AttachNeighborBanners(VisualElement hudRoot, IntegratedWorld fullWorld, Action<int> onVisitNation)
        {
            if (hudRoot == null || neighborBannerLayer != null) return;
            neighborBannerLayer = new VisualElement { name = "neighbor-banners-layer" };
            neighborBannerLayer.style.position = Position.Absolute;
            neighborBannerLayer.style.left = 0;
            neighborBannerLayer.style.right = 0;
            neighborBannerLayer.style.top = 0;
            neighborBannerLayer.style.bottom = 0;
            neighborBannerLayer.pickingMode = PickingMode.Ignore;

            // Insert right above world-input so modals/HUD panels always sit on top of neighbor tags!
            VisualElement worldInput = hudRoot.Q("world-input");
            int idx = worldInput != null ? hudRoot.IndexOf(worldInput) + 1 : 0;
            hudRoot.Insert(idx, neighborBannerLayer);

            for (int i = 0; i < neighborSectors.Count; i++)
            {
                NeighborKingdomSector sec = neighborSectors[i];
                int targetNation = sec.NationIndex;
                var btn = new Button(() =>
                {
                    if (onVisitNation != null) onVisitNation(targetNation);
                })
                {
                    name = "neighbor-banner-" + targetNation
                };
                btn.focusable = false;
                btn.style.position = Position.Absolute;
                btn.style.minHeight = 26;
                btn.style.paddingLeft = 10;
                btn.style.paddingRight = 10;
                btn.style.paddingTop = 3;
                btn.style.paddingBottom = 3;
                btn.style.fontSize = 12;
                btn.style.unityFontStyleAndWeight = FontStyle.Bold;
                btn.style.backgroundColor = new Color(0.08f, 0.14f, 0.17f, 0.92f);
                btn.style.color = new Color(0.99f, 0.92f, 0.72f);
                btn.style.borderTopWidth = 1;
                btn.style.borderBottomWidth = 2;
                btn.style.borderLeftWidth = 1;
                btn.style.borderRightWidth = 1;
                Color trim = RaceBannerTrim(fullWorld.Nations[targetNation].Race.id);
                btn.style.borderTopColor = trim;
                btn.style.borderBottomColor = trim;
                btn.style.borderLeftColor = trim;
                btn.style.borderRightColor = trim;
                btn.style.display = DisplayStyle.None;
                btn.tooltip = "클릭하면 이 이웃 나라 지도자와 즉시 외교 · 교역을 엽니다.";
                sec.FloatingBanner = btn;
                neighborBannerLayer.Add(btn);
            }
        }

        private static Color RaceBannerTrim(string raceId)
        {
            switch (raceId)
            {
                case "elf": return new Color(0.42f, 0.92f, 0.88f);
                case "druid": return new Color(0.46f, 0.88f, 0.42f);
                case "zerg": return new Color(0.82f, 0.46f, 0.92f);
                default: return new Color(0.96f, 0.78f, 0.36f);
            }
        }

        private void SyncNeighborRealms(IntegratedWorld fullWorld, float alpha, float simTime)
        {
            if (fullWorld == null || neighborSectors.Count == 0) return;
            int animTick = (int)Mathf.Floor(simTime * 7f);

            for (int s = 0; s < neighborSectors.Count; s++)
            {
                NeighborKingdomSector sec = neighborSectors[s];
                NationState nation = fullWorld.Nations[sec.NationIndex];
                GameSimulation nSim = nation.City;

                // 1) Sync Neighbor Buildings (live castle + AI farms/houses!)
                neighborAliveScratch.Clear();
                IList<Building> bList = nSim.Buildings;
                for (int i = 0; i < bList.Count; i++)
                {
                    Building b = bList[i];
                    neighborAliveScratch.Add(b.Id);
                    NeighborBuildingEntry entry;
                    if (!sec.Buildings.TryGetValue(b.Id, out entry))
                    {
                        int sz = b.Def.Size;
                        int hPx;
                        if (!heights.TryGetValue(b.Def.Id, out hPx)) hPx = 12 + 6 * sz;
                        Vector3 corner = IsoProjection.MapToWorld(sec.OriginOffset.X + b.Origin.X, sec.OriginOffset.Y + b.Origin.Y);
                        Vector3 centre = IsoProjection.MapToWorld(sec.OriginOffset.X + b.Origin.X + sz * 0.5f, sec.OriginOffset.Y + b.Origin.Y + sz * 0.5f);
                        int raceIdx = CrownArt.Race(nation.Race.id);
                        MeshRenderer mr = null;
                        if (diorama.Available)
                        {
                            string nbModel = DioramaKit.BuildingModel(b.Def.Id, raceIdx, 3);
                            if (nbModel != null)
                                mr = diorama.Spawn(sec.SectorRoot.transform, "NBuilding3D_" + b.Id, nbModel, IsoProjection.ToGround(centre), DioramaKit.BuildingScale(b.Def.Id, sz), 0f, true);
                        }
                        SpriteRenderer sr = null;
                        if (mr == null)
                        {
                            sr = CreateSectorRenderer(
                                sec.SectorRoot.transform,
                                "NBuilding_" + b.Id,
                                CrownArt.Building(b.Def.Id, raceIdx, 0) ?? sprites.Structure(b.Def.Id, sz, hPx),
                                Color.white,
                                IsoProjection.SortOrder(centre.y, 0),
                                false);
                            sr.transform.localPosition = IsoProjection.ToGround(corner);
                            Shadow(sr, sz * 0.78f);
                            CastShadow(sr);
                        }
                        entry = new NeighborBuildingEntry { Renderer = sr, Mesh3D = mr };
                        sec.Buildings.Add(b.Id, entry);
                    }
                    if (entry.Renderer != null)
                    {
                        if (b.Completed && b.Def.Size == 3)
                        {
                            Sprite seat = CrownArt.Building(b.Def.Id, CrownArt.Race(nation.Race.id), (int)(simTime * 4) + s);
                            if (seat != null && entry.Renderer.sprite != seat) entry.Renderer.sprite = seat;
                        }
                        entry.Renderer.color = b.Completed ? Color.white : new Color(1f, 1f, 1f, 0.55f);
                    }
                    else if (entry.Mesh3D != null)
                    {
                        diorama.SetStyle(entry.Mesh3D, Color.white, b.Completed ? 1f : 0.55f);
                    }
                }
                stale.Clear();
                foreach (var kv in sec.Buildings)
                    if (!neighborAliveScratch.Contains(kv.Key)) stale.Add(kv.Key);
                for (int i = 0; i < stale.Count; i++)
                {
                    NeighborBuildingEntry dead = sec.Buildings[stale[i]];
                    if (dead.Renderer != null) UnityEngine.Object.Destroy(dead.Renderer.gameObject);
                    if (dead.Mesh3D != null) UnityEngine.Object.Destroy(dead.Mesh3D.gameObject);
                    sec.Buildings.Remove(stale[i]);
                }

                // 2) Sync Neighbor Workers (up to 5 active workers with cargo bundles!)
                neighborAliveScratch.Clear();
                IList<Unit> uList = nSim.Units;
                int maxShown = Math.Min(5, uList.Count);
                for (int i = 0; i < maxShown; i++)
                {
                    Unit u = uList[i];
                    neighborAliveScratch.Add(u.Id);
                    NeighborWorkerEntry wEntry;
                    if (!sec.Workers.TryGetValue(u.Id, out wEntry))
                    {
                        var go = new GameObject("NWorker_" + u.Id);
                        go.transform.SetParent(sec.SectorRoot.transform, false);
                        go.transform.localRotation = IsoProjection.Billboard;
                        SpriteRenderer body = Child(go, "Body", CrownArt.Actor(CrownArt.Race(nation.Race.id)*6,0), Color.white, Vector3.zero, Vector3.one, false);
                        Shadow(body, 0.5f);
                        SpriteRenderer cargo = Child(go, "Cargo", directorArt.ResourceCargo("wood"), Color.white, new Vector3(0.16f, 0.44f, 0f), new Vector3(0.92f, 0.92f, 1f), false);
                        cargo.enabled = false;
                        wEntry = new NeighborWorkerEntry { Root = go, Body = body, Cargo = cargo };
                        sec.Workers.Add(u.Id, wEntry);
                    }

                    if (HideCharactersInMapView)
                    {
                        wEntry.Root.SetActive(false);
                        continue;
                    }
                    if (!wEntry.Root.activeSelf) wEntry.Root.SetActive(true);

                    float wx = sec.OriginOffset.X + Mathf.Lerp((float)u.PreviousX, (float)u.X, alpha);
                    float wy = sec.OriginOffset.Y + Mathf.Lerp((float)u.PreviousY, (float)u.Y, alpha);
                    Vector3 iso = IsoProjection.MapToWorld(wx, wy);
                    wEntry.Root.transform.localPosition = IsoProjection.MapToGround(wx, wy);
                    bool walking = u.X != u.PreviousX || u.Y != u.PreviousY || u.State == UnitState.Gathering;
                    int row = CrownArt.Race(nation.Race.id) * 6 + (u.Def.IsLeaderHero ? (nation.Leader.gender == "f" ? 5 : 4) : 0);
                    wEntry.Body.sprite = CrownArt.Actor(row,animTick + u.Id,walking);
                    if (walking) wEntry.Body.flipX = u.X - u.PreviousX < u.Y - u.PreviousY;
                    int ord = IsoProjection.SortOrder(iso.y, 0);
                    wEntry.Body.sortingOrder = ord;
                    wEntry.Cargo.sortingOrder = ord + 2;
                    wEntry.Cargo.enabled = u.CarryAmount > 0;
                    if (wEntry.Cargo.enabled)
                        wEntry.Cargo.sprite = directorArt.ResourceCargo(u.CarryResourceId);
                }
                stale.Clear();
                foreach (var kv in sec.Workers)
                    if (!neighborAliveScratch.Contains(kv.Key)) stale.Add(kv.Key);
                for (int i = 0; i < stale.Count; i++)
                {
                    UnityEngine.Object.Destroy(sec.Workers[stale[i]].Root);
                    sec.Workers.Remove(stale[i]);
                }
            }
        }

        public void SyncNeighborBanners(VisualElement hudRoot, CameraRig rig, IntegratedWorld fullWorld, bool hideModals)
        {
            if (neighborBannerLayer == null || hudRoot == null || rig == null || fullWorld == null) return;
            neighborBannerLayer.style.display = hideModals ? DisplayStyle.None : DisplayStyle.Flex;
            if (hideModals) return;

            Rect area = hudRoot.worldBound;
            if (area.width <= 1f || area.height <= 1f) return;

            for (int i = 0; i < neighborSectors.Count; i++)
            {
                NeighborKingdomSector sec = neighborSectors[i];
                if (sec.FloatingBanner == null) continue;

                Vector3 castleGround = IsoProjection.MapToGround(sec.CapitalWorldCell.X + 0.5f, sec.CapitalWorldCell.Y + 0.5f) + Vector3.up * 1.6f;
                Vector3 vp = rig.Camera.WorldToViewportPoint(castleGround);
                bool insideTopHud = vp.y > 0.80f;
                bool insideBottomDock = vp.y < 0.25f && vp.x > 0.22f && vp.x < 0.84f;
                if (vp.z <= 0f || vp.x < 0.04f || vp.x > 0.96f || vp.y < 0.06f || insideTopHud || insideBottomDock)
                {
                    sec.FloatingBanner.style.display = DisplayStyle.None;
                    continue;
                }

                NationState nation = fullWorld.Nations[sec.NationIndex];
                string capName = sec.NationIndex < NeighborCapitalNames.Length ? NeighborCapitalNames[sec.NationIndex] : "변경 왕국";
                string relState = "중립";
                if (fullWorld.Diplomacy != null)
                {
                    if (fullWorld.Diplomacy.WarBetween(fullWorld.PlayerIndex, sec.NationIndex) != null) relState = "전쟁중";
                    else if (fullWorld.Diplomacy.Allied(fullWorld.PlayerIndex, sec.NationIndex)) relState = "동맹";
                    else
                    {
                        var pair = fullWorld.Diplomacy.Pair(fullWorld.PlayerIndex, sec.NationIndex);
                        if (pair != null && pair.Has(TreatyFlags.Trade)) relState = "교역협정";
                        else if (fullWorld.Diplomacy.Pact(fullWorld.PlayerIndex, sec.NationIndex)) relState = "불가침";
                        else if (fullWorld.Diplomacy.Opinion(sec.NationIndex, fullWorld.PlayerIndex) >= 20) relState = "우호";
                    }
                }

                string caption = "⚑ " + nation.Race.name + " · " + capName + " (" + relState + " · 외교)";
                if (sec.FloatingBanner.text != caption) sec.FloatingBanner.text = caption;
                sec.FloatingBanner.style.display = DisplayStyle.Flex;
                float px = area.xMin + vp.x * area.width - 92f;
                float py = area.yMin + (1f - vp.y) * area.height - 16f;
                sec.FloatingBanner.style.left = px;
                sec.FloatingBanner.style.top = py;
            }
        }

        public bool TryPickNeighborNation(Vector3 isoWorld, out int nationIndex)
        {
            Cell clicked = IsoProjection.WorldToCell(isoWorld);
            for (int i = 0; i < neighborSectors.Count; i++)
            {
                NeighborKingdomSector sec = neighborSectors[i];
                if (clicked.X >= sec.OriginOffset.X && clicked.X < sec.OriginOffset.X + 32 &&
                    clicked.Y >= sec.OriginOffset.Y && clicked.Y < sec.OriginOffset.Y + 32)
                {
                    // Clicking near the neighbor's capital castle (within 5 cells of center) opens diplomacy directly!
                    int dx = clicked.X - sec.CapitalWorldCell.X;
                    int dy = clicked.Y - sec.CapitalWorldCell.Y;
                    if (dx * dx + dy * dy <= 25)
                    {
                        nationIndex = sec.NationIndex;
                        return true;
                    }
                }
            }
            nationIndex = -1;
            return false;
        }
    }
}
