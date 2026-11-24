using System;
using System.Collections.Generic;

namespace LivingNation.Core.Sim
{
    // Square-grid world data: terrain plus occupancy by buildings and resource nodes.
    // Units do not occupy cells; they only read passability.
    //
    // Connectivity: units step in 8 directions, but a diagonal step needs both orthogonal
    // neighbours free (see Pathfinder). So two passable cells are mutually reachable exactly
    // when they are 4-connected. Region ids answer "is there any path?" in O(1) and are
    // recomputed lazily, once per occupancy change.
    public sealed class GridMap
    {
        private readonly TerrainDef[] terrain;
        private readonly int[] buildingIds;
        private readonly int[] nodeIds;
        private readonly int[] regions;       // 0 = blocked, otherwise 4-connected component id
        private readonly int[] floodQueue;
        private readonly int[] floodStamp;
        private readonly int[] targetStamp;
        private int regionsVersion = -1;
        private int flood;

        public readonly int Width;
        public readonly int Height;

        // Increases whenever passability changes (building placed/removed, node added/depleted).
        public int Version { get; private set; }

        public GridMap(int width, int height, TerrainDef[] terrain)
        {
            if (width <= 0 || height <= 0) throw new ArgumentException("Map size must be positive.");
            if (terrain == null || terrain.Length != width * height) throw new ArgumentException("Terrain array size mismatch.");
            for (int i = 0; i < terrain.Length; i++)
                if (terrain[i] == null) throw new ArgumentException("Terrain cell " + i + " is null.");
            Width = width;
            Height = height;
            this.terrain = (TerrainDef[])terrain.Clone();
            int cells = width * height;
            buildingIds = new int[cells];
            nodeIds = new int[cells];
            regions = new int[cells];
            floodQueue = new int[cells];
            floodStamp = new int[cells];
            targetStamp = new int[cells];
        }

        public bool InBounds(Cell cell)
        { return cell.X >= 0 && cell.Y >= 0 && cell.X < Width && cell.Y < Height; }

        private int Index(Cell cell) { return cell.Y * Width + cell.X; }

        public TerrainDef TerrainAt(Cell cell) { return InBounds(cell) ? terrain[Index(cell)] : null; }
        public int BuildingAt(Cell cell) { return InBounds(cell) ? buildingIds[Index(cell)] : 0; }
        public int NodeAt(Cell cell) { return InBounds(cell) ? nodeIds[Index(cell)] : 0; }

        // Walkable: inside the map, passable terrain, no building and no resource node.
        public bool IsPassable(Cell cell)
        {
            if (!InBounds(cell)) return false;
            return PassableAt(Index(cell));
        }

        private bool PassableAt(int index)
        { return terrain[index].Passable && buildingIds[index] == 0 && nodeIds[index] == 0; }

        internal void SetBuilding(Cell cell, int buildingId) { buildingIds[Index(cell)] = buildingId; Version++; }
        internal void SetNode(Cell cell, int nodeId) { nodeIds[Index(cell)] = nodeId; Version++; }

        // ---- connectivity ----------------------------------------------------------------

        // Component id of a passable cell, or 0 when the cell is blocked/outside.
        public int RegionOf(Cell cell)
        {
            if (!InBounds(cell)) return 0;
            EnsureRegions();
            return regions[Index(cell)];
        }

        public bool SameRegion(Cell a, Cell b)
        {
            int region = RegionOf(a);
            return region != 0 && region == RegionOf(b);
        }

        private void EnsureRegions()
        {
            if (regionsVersion == Version) return;
            Array.Clear(regions, 0, regions.Length);
            int next = 0;
            for (int start = 0; start < regions.Length; start++)
            {
                if (regions[start] != 0 || !PassableAt(start)) continue;
                next++;
                regions[start] = next;
                int head = 0, tail = 0;
                floodQueue[tail++] = start;
                while (head < tail)
                {
                    int current = floodQueue[head++];
                    int x = current % Width;
                    if (x > 0 && regions[current - 1] == 0 && PassableAt(current - 1)) { regions[current - 1] = next; floodQueue[tail++] = current - 1; }
                    if (x < Width - 1 && regions[current + 1] == 0 && PassableAt(current + 1)) { regions[current + 1] = next; floodQueue[tail++] = current + 1; }
                    if (current >= Width && regions[current - Width] == 0 && PassableAt(current - Width)) { regions[current - Width] = next; floodQueue[tail++] = current - Width; }
                    if (current + Width < regions.Length && regions[current + Width] == 0 && PassableAt(current + Width)) { regions[current + Width] = next; floodQueue[tail++] = current + Width; }
                }
            }
            regionsVersion = Version;
        }

        // Marks the cells 4-connected to the seeds through passable cells while treating the
        // square footprint (blockOrigin, blockSize) as already blocked. When targets are given,
        // stops as soon as all of them are reached. Returns the number of distinct targets
        // reached. WasFlooded() reads the marks until the next flood.
        internal int FloodAvoiding(IList<Cell> seeds, Cell blockOrigin, int blockSize, IList<Cell> targets)
        {
            flood++;
            int targetCount = 0;
            if (targets != null)
                for (int i = 0; i < targets.Count; i++)
                {
                    Cell target = targets[i];
                    if (!InBounds(target) || Inside(target, blockOrigin, blockSize)) continue;
                    int index = Index(target);
                    if (targetStamp[index] == flood) continue;
                    targetStamp[index] = flood;
                    targetCount++;
                }

            int head = 0, tail = 0, reached = 0;
            for (int i = 0; i < seeds.Count; i++)
            {
                Cell seed = seeds[i];
                if (!IsPassable(seed) || Inside(seed, blockOrigin, blockSize)) continue;
                int index = Index(seed);
                if (floodStamp[index] == flood) continue;
                floodStamp[index] = flood;
                floodQueue[tail++] = index;
                if (targetStamp[index] == flood && ++reached == targetCount && targets != null) return reached;
            }
            int bx0 = blockOrigin.X, by0 = blockOrigin.Y, bx1 = blockOrigin.X + blockSize, by1 = blockOrigin.Y + blockSize;
            while (head < tail)
            {
                int current = floodQueue[head++];
                int cx = current % Width, cy = current / Width;
                for (int d = 0; d < 4; d++)
                {
                    int nx = cx + (d == 0 ? -1 : d == 1 ? 1 : 0);
                    int ny = cy + (d == 2 ? -1 : d == 3 ? 1 : 0);
                    if (nx < 0 || ny < 0 || nx >= Width || ny >= Height) continue;
                    if (nx >= bx0 && nx < bx1 && ny >= by0 && ny < by1) continue;
                    int next = ny * Width + nx;
                    if (floodStamp[next] == flood || !PassableAt(next)) continue;
                    floodStamp[next] = flood;
                    floodQueue[tail++] = next;
                    if (targetStamp[next] == flood && ++reached == targetCount && targets != null) return reached;
                }
            }
            return reached;
        }

        internal bool WasFlooded(Cell cell) { return InBounds(cell) && floodStamp[Index(cell)] == flood; }

        private static bool Inside(Cell cell, Cell origin, int size)
        { return cell.X >= origin.X && cell.X < origin.X + size && cell.Y >= origin.Y && cell.Y < origin.Y + size; }

        // ---- footprints ------------------------------------------------------------------

        // Cells surrounding a square footprint (8-neighbourhood ring), clipped to the map.
        public void CollectRing(Cell origin, int size, List<Cell> into)
        {
            into.Clear();
            for (int y = origin.Y - 1; y <= origin.Y + size; y++)
                for (int x = origin.X - 1; x <= origin.X + size; x++)
                {
                    bool inside = x >= origin.X && x < origin.X + size && y >= origin.Y && y < origin.Y + size;
                    var cell = new Cell(x, y);
                    if (!inside && InBounds(cell)) into.Add(cell);
                }
        }

        public static bool IsAdjacentToFootprint(Cell cell, Cell origin, int size)
        {
            bool inside = cell.X >= origin.X && cell.X < origin.X + size && cell.Y >= origin.Y && cell.Y < origin.Y + size;
            return !inside && cell.X >= origin.X - 1 && cell.X <= origin.X + size && cell.Y >= origin.Y - 1 && cell.Y <= origin.Y + size;
        }
    }
}
