using System;
using System.Collections.Generic;

namespace LivingNation.Core.Sim
{
    // Square-grid world data: terrain plus occupancy by buildings and resource nodes.
    // Units do not occupy cells; they only read passability.
    public sealed class GridMap
    {
        private readonly TerrainDef[] terrain;
        private readonly int[] buildingIds;
        private readonly int[] nodeIds;

        public readonly int Width;
        public readonly int Height;

        public GridMap(int width, int height, TerrainDef[] terrain)
        {
            if (width <= 0 || height <= 0) throw new ArgumentException("Map size must be positive.");
            if (terrain == null || terrain.Length != width * height) throw new ArgumentException("Terrain array size mismatch.");
            for (int i = 0; i < terrain.Length; i++)
                if (terrain[i] == null) throw new ArgumentException("Terrain cell " + i + " is null.");
            Width = width;
            Height = height;
            this.terrain = (TerrainDef[])terrain.Clone();
            buildingIds = new int[width * height];
            nodeIds = new int[width * height];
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
            int index = Index(cell);
            return terrain[index].Passable && buildingIds[index] == 0 && nodeIds[index] == 0;
        }

        internal void SetBuilding(Cell cell, int buildingId) { buildingIds[Index(cell)] = buildingId; }
        internal void SetNode(Cell cell, int nodeId) { nodeIds[Index(cell)] = nodeId; }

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
