using System;
using System.Collections.Generic;
using UnityEngine;

namespace LivingNation.Presentation
{
    // Placeholder pixel sprites generated at runtime (white/grey, tinted per definition colour).
    // Replacing them with authored pixel art later only touches this class and the map view.
    internal sealed class SpriteFactory : IDisposable
    {
        private delegate Color32 PixelRule(int x, int y, int width, int height);

        private readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        private readonly Dictionary<int, Sprite> boxes = new Dictionary<int, Sprite>();

        public readonly Sprite Tile;
        public readonly Sprite TileOutline;
        public readonly Sprite Unit;
        public readonly Sprite Tree;
        public readonly Sprite Rock;
        public readonly Sprite Pixel;

        public SpriteFactory()
        {
            Tile = Make(32, 16, TilePixel, new Vector2(0.5f, 0.5f));
            TileOutline = Make(32, 16, OutlinePixel, new Vector2(0.5f, 0.5f));
            Unit = Make(12, 18, UnitPixel, new Vector2(0.5f, 0.06f));
            Tree = Make(16, 26, TreePixel, new Vector2(0.5f, 0.12f));
            Rock = Make(18, 13, RockPixel, new Vector2(0.5f, 0.25f));
            Pixel = Make(1, 1, delegate { return new Color32(255, 255, 255, 255); }, new Vector2(0f, 0.5f));
        }

        // Isometric block covering a size x size footprint, pivot at the footprint's lowest corner.
        public Sprite Box(int size, int heightPx)
        {
            int key = size * 1000 + heightPx;
            Sprite sprite;
            if (boxes.TryGetValue(key, out sprite)) return sprite;
            int width = 32 * size;
            int diamond = 16 * size;
            sprite = Make(width, diamond + heightPx, delegate(int x, int y, int w, int h)
            {
                float cx = w / 2f;
                float rx = w / 2f;
                float ry = diamond / 2f;
                float px = x + 0.5f;
                float py = y + 0.5f;
                float dTop = Mathf.Abs(px - cx) / rx + Mathf.Abs(py - (ry + heightPx)) / ry;
                if (dTop <= 1f) return Grey(dTop > 0.9f ? 228 : 255);
                float edge = Mathf.Abs(px - cx) / rx;
                float lower = ry * edge;              // lower outline of the base diamond
                float upper = heightPx + ry * edge;   // lower outline of the top diamond
                if (edge <= 1f && py >= lower && py <= upper) return Grey(px < cx ? 150 : 196);
                return new Color32(0, 0, 0, 0);
            }, new Vector2(0.5f, 0f));
            boxes.Add(key, sprite);
            return sprite;
        }

        private Sprite Make(int width, int height, PixelRule rule, Vector2 pivot)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.name = "Generated";
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                    pixels[y * width + x] = rule(x, y, width, height);
            texture.SetPixels32(pixels);
            texture.Apply(false, false);
            Sprite sprite = Sprite.Create(texture, new Rect(0, 0, width, height), pivot, IsoProjection.PixelsPerUnit);
            owned.Add(texture);
            owned.Add(sprite);
            return sprite;
        }

        private static Color32 Grey(int value)
        {
            byte v = (byte)Mathf.Clamp(value, 0, 255);
            return new Color32(v, v, v, 255);
        }

        private static float Diamond(int x, int y, int w, int h)
        { return Mathf.Abs(x + 0.5f - w / 2f) / (w / 2f) + Mathf.Abs(y + 0.5f - h / 2f) / (h / 2f); }

        private static Color32 TilePixel(int x, int y, int w, int h)
        {
            float d = Diamond(x, y, w, h);
            if (d > 1f) return new Color32(0, 0, 0, 0);
            return Grey(d > 0.88f ? 214 : 255);
        }

        private static Color32 OutlinePixel(int x, int y, int w, int h)
        {
            float d = Diamond(x, y, w, h);
            return d <= 1f && d > 0.76f ? Grey(255) : new Color32(0, 0, 0, 0);
        }

        private static Color32 UnitPixel(int x, int y, int w, int h)
        {
            float px = x + 0.5f, py = y + 0.5f;
            float body = Sq((px - 6f) / 4.6f) + Sq((py - 6.5f) / 5.6f);
            float head = Sq((px - 6f) / 3.2f) + Sq((py - 14f) / 3.2f);
            if (head <= 1f) return Grey(head > 0.7f ? 205 : 255);
            if (body <= 1f) return Grey(body > 0.75f ? 150 : 200);
            return new Color32(0, 0, 0, 0);
        }

        private static Color32 TreePixel(int x, int y, int w, int h)
        {
            float px = x + 0.5f, py = y + 0.5f;
            if (px >= 6.5f && px <= 9.5f && py <= 7f) return Grey(95);
            float t = (py - 5f) / 20f; // canopy: triangle from y 5 to 25
            if (t < 0f || t > 1f) return new Color32(0, 0, 0, 0);
            float halfWidth = 7.5f * (1f - t);
            if (Mathf.Abs(px - 8f) > halfWidth) return new Color32(0, 0, 0, 0);
            return Grey(px < 8f ? 205 : 255);
        }

        private static Color32 RockPixel(int x, int y, int w, int h)
        {
            float px = x + 0.5f, py = y + 0.5f;
            float d = Sq((px - 9f) / 8.5f) + Sq((py - 6f) / 5.6f);
            if (d > 1f) return new Color32(0, 0, 0, 0);
            return Grey(py > 7f ? 255 : py > 4f ? 210 : 165);
        }

        private static float Sq(float value) { return value * value; }

        public void Dispose()
        {
            foreach (UnityEngine.Object item in owned)
                if (item != null) UnityEngine.Object.Destroy(item);
            owned.Clear();
            boxes.Clear();
        }
    }
}
