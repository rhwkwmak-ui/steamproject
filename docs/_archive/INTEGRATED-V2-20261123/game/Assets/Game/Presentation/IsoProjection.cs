using LivingNation.Core;
using UnityEngine;

namespace LivingNation.Presentation
{
    // 2:1 isometric projection between map cells (square grid) and Unity world space.
    // One cell is a diamond 1 unit wide and 0.5 units tall (32 x 16 pixels at 32 PPU).
    // Only presentation uses this; the simulation stays a plain square grid.
    internal static class IsoProjection
    {
        public const float HalfWidth = 0.5f;
        public const float HalfHeight = 0.25f;
        public const float PixelsPerUnit = 32f;

        public static Vector3 MapToWorld(float mapX, float mapY)
        { return new Vector3((mapX - mapY) * HalfWidth, (mapX + mapY) * HalfHeight, 0f); }

        public static Vector3 CellCentre(Cell cell) { return MapToWorld(cell.X + 0.5f, cell.Y + 0.5f); }

        public static Vector2 WorldToMap(Vector3 world)
        {
            float a = world.x / HalfWidth;   // mapX - mapY
            float b = world.y / HalfHeight;  // mapX + mapY
            return new Vector2((a + b) * 0.5f, (b - a) * 0.5f);
        }

        public static Cell WorldToCell(Vector3 world)
        {
            Vector2 map = WorldToMap(world);
            return new Cell(Mathf.FloorToInt(map.x), Mathf.FloorToInt(map.y));
        }

        // Objects lower on screen (nearer the viewer) draw on top.
        public static int SortOrder(float worldY, int bias)
        { return Mathf.Clamp(10000 - Mathf.RoundToInt(worldY * 100f), -20000, 20000) + bias; }
    }
}
