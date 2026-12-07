using LivingNation.Core;
using UnityEngine;

namespace LivingNation.Presentation
{
    // Two coordinate systems (R03 HD-2D diorama):
    //  * "iso" — the 2:1 isometric picture plane every presentation calculation uses (selection,
    //    picking, sort order, sprite offsets). One cell is a diamond 1 unit wide and 0.5 tall
    //    (32 x 16 px at 32 PPU). MapToWorld/WorldToMap/WorldToCell work in this space as before.
    //  * "diorama" — the real 3D world the camera renders: ground on the XZ plane with relief in Y.
    //    Cell (mx, my) sits at (mx·s, 0, my·s), s = 1/√2, and the camera looks along yaw 45° /
    //    pitch 30°. With that view the camera's right/up axes reproduce the iso picture exactly,
    //    so pixel art drawn for 2:1 stays valid on camera-facing billboards.
    // Only presentation uses this; the simulation stays a plain square grid.
    internal static class IsoProjection
    {
        public const float HalfWidth = 0.5f;
        public const float HalfHeight = 0.25f;
        public const float PixelsPerUnit = 32f;
        public const float Pitch = 30f;
        public const float Yaw = 45f;
        public static readonly float CellSize = 1f / Mathf.Sqrt(2f);
        public static readonly Quaternion Billboard = Quaternion.Euler(Pitch, Yaw, 0f);
        public static readonly Vector3 Forward = Billboard * Vector3.forward;
        public static readonly Vector3 Right = Billboard * Vector3.right;
        public static readonly Vector3 Up = Billboard * Vector3.up;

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

        // ---- diorama (3D) ---------------------------------------------------------------------

        public static Vector3 MapToGround(float mapX, float mapY) { return new Vector3(mapX * CellSize, 0f, mapY * CellSize); }

        public static Vector2 GroundToMap(Vector3 ground) { return new Vector2(ground.x / CellSize, ground.z / CellSize); }

        // The ground point that appears at an iso picture position.
        public static Vector3 ToGround(Vector3 iso) { Vector2 map = WorldToMap(iso); return MapToGround(map.x, map.y); }

        // Iso picture position of a ground point (inverse of ToGround).
        public static Vector3 ToIso(Vector3 ground) { Vector2 map = GroundToMap(ground); return MapToWorld(map.x, map.y); }

        // A billboard anchored on the ground under iso point 'anchor', shifted by an iso-space
        // offset (screen right/up), so floating marks keep their picture offset without sinking.
        public static Vector3 Lift(Vector3 anchor, float offsetX, float offsetY) { return ToGround(anchor) + Right * offsetX + Up * offsetY; }

        // Places a camera-facing billboard whose pivot stands on the ground under iso point 'iso'.
        public static void Stand(Transform item, Vector3 iso)
        {
            item.localPosition = ToGround(iso);
            item.localRotation = Billboard;
        }

        // Same, but keeps a picture-space offset above/beside the ground anchor.
        public static void Float(Transform item, Vector3 anchor, Vector3 iso)
        {
            item.localPosition = Lift(anchor, iso.x - anchor.x, iso.y - anchor.y);
            item.localRotation = Billboard;
        }
    }
}
