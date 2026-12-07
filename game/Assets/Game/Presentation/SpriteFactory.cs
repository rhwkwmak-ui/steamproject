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
        private readonly Dictionary<string, Sprite> structures = new Dictionary<string, Sprite>();
        private readonly Dictionary<int, Sprite> boxes = new Dictionary<int, Sprite>();
        private readonly Sprite[] crags;

        public readonly Sprite Tile;
        public readonly Sprite TileOutline;
        public readonly Sprite Unit;
        public readonly Sprite[] UnitWalk;
        public readonly Sprite Tree;
        public readonly Sprite GoldTree;
        public readonly Sprite[] Trees;
        public readonly Sprite Shadow;
        public readonly Sprite Ruin;
        public readonly Sprite Rock;
        public readonly Sprite Pixel;
        public readonly Sprite DashedOutline;
        public readonly Sprite BlockedTile;
        public readonly Sprite[] BuildWorkFrames;
        public readonly Sprite[] BuildDustFrames;
        public readonly Sprite[] MagicBuildFrames;

        public SpriteFactory()
        {
            Tile = Make(32, 16, TilePixel, new Vector2(0.5f, 0.5f));
            TileOutline = Make(32, 16, OutlinePixel, new Vector2(0.5f, 0.5f));
            DashedOutline = Make(32, 16, DashedOutlinePixel, new Vector2(0.5f, 0.5f));
            BlockedTile = Make(32, 16, BlockedTilePixel, new Vector2(0.5f, 0.5f));
            UnitWalk = new[]
            {
                Own(FieldPixelArt.Worker(0)),
                Own(FieldPixelArt.Worker(1)),
                Own(FieldPixelArt.Worker(2)),
                Own(FieldPixelArt.Worker(3))
            };
            Unit = UnitWalk[0];
            Trees = new[]
            {
                Own(FieldPixelArt.Tree(0)),
                Own(FieldPixelArt.Tree(1)),
                Own(FieldPixelArt.Tree(2)),
                Own(FieldPixelArt.Tree(3))
            };
            Tree = Trees[0];
            GoldTree = Trees[1];
            Ruin = Own(FieldPixelArt.RuinedArch());
            Shadow = Make(32, 12, delegate(int x, int y, int w, int h)
            {
                float radius = Sq((x - 15.5f) / 14.5f) + Sq((y - 5.5f) / 5.2f);
                if (radius > 1f) return new Color32(0, 0, 0, 0);
                byte alpha = radius < 0.36f ? (byte)112 : radius < 0.68f ? (byte)68 : (byte)32;
                return new Color32(24, 38, 36, alpha);
            }, new Vector2(.32f, .5f));
            Rock = Own(FieldPixelArt.Rock());
            crags = new[]
            {
                Own(FieldPixelArt.Crag(0)),
                Own(FieldPixelArt.Crag(1)),
                Own(FieldPixelArt.Crag(2))
            };
            Pixel = Make(1, 1, delegate { return new Color32(255, 255, 255, 255); }, new Vector2(0f, 0.5f));
            BuildWorkFrames = new[]
            {
                MakePattern(BuildWorkPattern(0), new Vector2(0.5f, 0.15f)),
                MakePattern(BuildWorkPattern(1), new Vector2(0.5f, 0.15f)),
                MakePattern(BuildWorkPattern(2), new Vector2(0.5f, 0.15f))
            };
            BuildDustFrames = new[]
            {
                MakePattern(BuildDustPattern(0), new Vector2(0.5f, 0.2f)),
                MakePattern(BuildDustPattern(1), new Vector2(0.5f, 0.2f)),
                MakePattern(BuildDustPattern(2), new Vector2(0.5f, 0.2f))
            };
            MagicBuildFrames = new[]
            {
                MakePattern(MagicBuildPattern(0), new Vector2(0.5f, 0.15f)),
                MakePattern(MagicBuildPattern(1), new Vector2(0.5f, 0.15f)),
                MakePattern(MagicBuildPattern(2), new Vector2(0.5f, 0.15f))
            };
        }

        private Sprite Own(Sprite sprite)
        {
            owned.Add(sprite.texture);
            owned.Add(sprite);
            return sprite;
        }

        public Sprite Crag(int variant)
        {
            int index = variant % crags.Length;
            return crags[index < 0 ? index + crags.Length : index];
        }

        // Seamless 128x16 terrain tileset (8 horizontal 16x16 tiles). Caller owns and disposes the texture.
        public static Texture2D GroundAtlas()
        {
            return FieldPixelArt.GroundAtlas();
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
                if (dTop <= 1f) return dTop > 0.92f ? new Color32(54, 46, 48, 255) : Grey(px < cx ? 255 : 236);
                float edge = Mathf.Abs(px - cx) / rx;
                float lower = ry * edge;              // lower outline of the base diamond
                float upper = heightPx + ry * edge;   // lower outline of the top diamond
                if (edge <= 1f && py >= lower && py <= upper)
                {
                    if (edge > 0.94f || py - lower < 1.1f) return new Color32(54, 46, 48, 255);
                    return Grey(px < cx ? 216 : 162);
                }
                return new Color32(0, 0, 0, 0);
            }, new Vector2(0.5f, 0f));
            boxes.Add(key, sprite);
            return sprite;
        }

        // Code-generated HD-2D pixel buildings; cached once per building definition.
        public Sprite Structure(string id, int size, int height)
        {
            Sprite result;
            if (structures.TryGetValue(id, out result)) return result;
            if(id.EndsWith("_castle",StringComparison.Ordinal) || id=="town_center")
            {
                result=Own(FieldPixelArt.Keep(id,size));
                structures.Add(id,result);
                return result;
            }
            if (id == "house" || id == "storage" || id.Contains("field") || id.Contains("pigs") ||
                id.Contains("pool") || id.Contains("orchard") || id.Contains("tree") || id.Contains("nutrient"))
            {
                result = Own(FieldPixelArt.Building(id, size, height));
                structures.Add(id, result);
                return result;
            }
            result = Box(size, height);
            structures.Add(id, result);
            return result;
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

        private static Color32 DashedOutlinePixel(int x, int y, int w, int h)
        {
            float d = Diamond(x, y, w, h);
            if (d > 1f || d <= 0.74f) return new Color32(0, 0, 0, 0);
            return (Mathf.Abs(x - w / 2) % 5) < 3 ? Grey(255) : new Color32(0, 0, 0, 0);
        }

        private static Color32 BlockedTilePixel(int x, int y, int w, int h)
        {
            float d = Diamond(x, y, w, h);
            if (d > 1f) return new Color32(0, 0, 0, 0);
            if (d > 0.80f) return Grey(255);
            float ax = Mathf.Abs(x + 0.5f - w * 0.5f);
            float ay = Mathf.Abs(y + 0.5f - h * 0.5f);
            if (Mathf.Abs(ax - 2f * ay) < 1.3f) return Grey(248);
            return new Color32(255, 255, 255, 118);
        }

        private Sprite MakePattern(string[] rows, Vector2 pivot)
        {
            int height = rows.Length;
            int width = rows[0].Length;
            return Make(width, height, delegate(int x, int y, int w, int h)
            {
                char c = rows[h - 1 - y][x];
                return PatternColor(c);
            }, pivot);
        }

        private static Color32 PatternColor(char c)
        {
            switch (c)
            {
                case 'k': return new Color32(44, 38, 34, 255);
                case 'w': return new Color32(168, 118, 68, 255);
                case 'W': return new Color32(210, 162, 102, 255);
                case 's': return new Color32(148, 162, 174, 255);
                case 'S': return new Color32(224, 234, 240, 255);
                case 'y': return new Color32(255, 224, 128, 255);
                case 'Y': return new Color32(255, 248, 210, 255);
                case 'd': return new Color32(216, 206, 184, 190);
                case 'D': return new Color32(242, 236, 220, 225);
                case 'm': return new Color32(156, 242, 214, 195);
                case 'M': return new Color32(226, 255, 244, 255);
                default: return new Color32(0, 0, 0, 0);
            }
        }

        private static string[] BuildWorkPattern(int frame)
        {
            if (frame == 0) return new[]
            {
                "...kkk........",
                "..kSSSk.......",
                "..ksssk.......",
                "...kWkk.......",
                "....kwk.......",
                ".....kwk......",
                "......kwk.....",
                ".......kwk....",
                "........kwk...",
                ".........kk...",
                "..............",
                "..............",
                "..............",
                ".............."
            };
            if (frame == 1) return new[]
            {
                ".......kkk....",
                "......kSSSk...",
                "......ksssk...",
                ".....y.kWk....",
                ".......kwk....",
                ".......kwk....",
                ".......kwk....",
                ".......kwk....",
                ".......kwk....",
                ".......kk.....",
                "..............",
                "..............",
                "..............",
                ".............."
            };
            return new[]
            {
                "..............",
                ".........Y....",
                ".......y...y..",
                ".........kk...",
                "........kSSk..",
                "....kkkkkssk..",
                "...kWWwwwssk..",
                "....kkkkksk...",
                ".........y.Y..",
                "........y.....",
                "..............",
                "..............",
                "..............",
                ".............."
            };
        }

        private static string[] BuildDustPattern(int frame)
        {
            if (frame == 0) return new[]
            {
                "..............",
                "..............",
                "..............",
                "..............",
                "..............",
                "...dd.........",
                "..dDDd....dd..",
                "...dd....dDDd.",
                "..........dd..",
                ".............."
            };
            if (frame == 1) return new[]
            {
                "..............",
                "..............",
                "......y.......",
                "..dd......dd..",
                ".dDDd....dDDd.",
                "..dd..d...dd..",
                ".....dDd......",
                "......d.......",
                "..............",
                ".............."
            };
            return new[]
            {
                "....y.........",
                ".d.......d....",
                "..d.....dDd...",
                ".........d....",
                "......d.......",
                ".....d.d......",
                "..............",
                "..............",
                "..............",
                ".............."
            };
        }

        private static string[] MagicBuildPattern(int frame)
        {
            if (frame == 0) return new[]
            {
                "..............",
                "..........m...",
                ".........mMm..",
                "..........m...",
                "..............",
                "..............",
                "....m.........",
                "...mMm........",
                "....m.........",
                "..............",
                ".........m....",
                "..............",
                "...m..........",
                "..............",
                "..............",
                ".............."
            };
            if (frame == 1) return new[]
            {
                "..............",
                "..............",
                "......m.......",
                "......m.......",
                "....mmMmm.....",
                "......m.......",
                "......m.......",
                "..............",
                "..m...........",
                "..............",
                "..........m...",
                ".........mMm..",
                "..........m...",
                "..............",
                "..............",
                ".............."
            };
            return new[]
            {
                "...m..........",
                "..mMm.........",
                "...m..........",
                "..............",
                ".........m....",
                "........mMm...",
                ".........m....",
                "..............",
                ".....m........",
                "....mMm.......",
                ".....m........",
                "..............",
                "..............",
                "..............",
                "..............",
                ".............."
            };
        }

        // Small 12x12 pixel icon for HUD build buttons; caller owns and disposes the texture.
        public static Texture2D CreateBuildIcon(string id, Color tint)
        {
            const int size = 12;
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            texture.filterMode = FilterMode.Point;
            texture.wrapMode = TextureWrapMode.Clamp;
            texture.name = "BuildIcon_" + id;
            Color dark = Color.Lerp(tint, new Color(0.18f, 0.12f, 0.08f), 0.52f);
            Color light = Color.Lerp(tint, new Color(1f, 0.98f, 0.90f), 0.42f);
            Color outline = new Color(0.20f, 0.13f, 0.09f, 1f);
            Color accent = new Color(1f, 0.88f, 0.46f, 1f);
            var pixels = new Color[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    Color c = Color.clear;
                    if (id == "house")
                    {
                        int roof = 10 - y;
                        if (y >= 6 && y <= 10 && Mathf.Abs(x - 5.5f) <= roof + 0.5f) c = y == 10 || Mathf.Abs(x - 5.5f) > roof - 0.5f ? outline : (x < 6 ? light : tint);
                        else if (y >= 1 && y <= 6 && x >= 2 && x <= 9) c = (x == 2 || x == 9 || y == 1) ? outline : (x >= 5 && x <= 6 && y >= 2 && y <= 4) ? accent : new Color(0.96f, 0.92f, 0.82f);
                    }
                    else if (id == "storage")
                    {
                        if (y >= 1 && y <= 9 && x >= 1 && x <= 10)
                            c = (x == 1 || x == 10 || y == 1 || y == 9) ? outline : (y == 5 || x == 5 || x == 6) ? dark : (y >= 7 && x < 7 ? light : tint);
                    }
                    else if (id.Contains("field"))
                    {
                        if (y >= 2 && y <= 9 && x >= 1 && x <= 10)
                            c = (x == 1 || x == 10 || y == 2 || y == 9) ? outline : ((y % 2 == 0) ? accent : tint);
                    }
                    else if (id.Contains("pigs"))
                    {
                        float d = Sq((x - 5.5f) / 4.4f) + Sq((y - 5.0f) / 3.8f);
                        if (d <= 1f) c = d > 0.72f ? outline : (y == 6 && (x == 4 || x == 7)) ? outline : (y == 4 && x >= 5 && x <= 6) ? dark : (x < 6 && y > 5 ? light : tint);
                        else if (y == 9 && (x == 3 || x == 8)) c = outline;
                    }
                    else if (id.Contains("pool"))
                    {
                        float d = Sq((x - 5.5f) / 4.8f) + Sq((y - 5.5f) / 3.8f);
                        if (d <= 1f) c = d > 0.72f ? outline : (x == 4 && y == 6 ? Color.white : (x < 6 && y > 5 ? light : tint));
                    }
                    else if (id.Contains("tree") || id.Contains("orchard"))
                    {
                        float d = Sq((x - 5.5f) / 4.3f) + Sq((y - 7.4f) / 3.5f);
                        if (y >= 1 && y <= 4 && x >= 5 && x <= 6) c = (x == 5 ? new Color(0.62f, 0.42f, 0.24f) : dark);
                        else if (d <= 1f) c = d > 0.76f ? outline : ((x == 4 && y == 7) || (x == 7 && y == 6) ? accent : (y > 8 && x < 7 ? light : tint));
                    }
                    else if (id.Contains("nutrient"))
                    {
                        float d = Sq((x - 5.5f) / 4.6f) + Sq((y - 5.0f) / 3.8f);
                        if (d <= 1f) c = d > 0.76f ? outline : ((x + y) % 4 == 0 ? light : tint);
                    }
                    else
                    {
                        if (y >= 2 && y <= 9 && x >= 2 && x <= 9)
                            c = (x == 2 || x == 9 || y == 2 || y == 9) ? outline : (y >= 7 ? light : tint);
                    }
                    pixels[y * size + x] = c;
                }
            }
            texture.SetPixels(pixels);
            texture.Apply(false, false);
            return texture;
        }

        // Small 12x12 pixel icon for HUD top-bar resources; caller owns and disposes the texture.
        public static Texture2D CreateResourceIcon(string id)
        {
            string[] rows;
            if (id == "wood")
            {
                rows = new[]
                {
                    "............",
                    "....kkkk....",
                    "...kWWwwk...",
                    "..kWccWwwk..",
                    ".kWWccWwwkk.",
                    ".kwwWWwwwck.",
                    ".kwwWWwwcck.",
                    "..kwwwwcck..",
                    "..kwwwwwk...",
                    "...kkkkk....",
                    "............",
                    "............"
                };
            }
            else if (id == "stone")
            {
                rows = new[]
                {
                    "............",
                    "....kkkk....",
                    "...kSSssk...",
                    "..kSSSsssk..",
                    ".kSSssggssk.",
                    ".kSssgggssk.",
                    ".kssssddssk.",
                    ".kssddddssk.",
                    "..kddddddk..",
                    "...kkkkkk...",
                    "............",
                    "............"
                };
            }
            else if (id == "food")
            {
                rows = new[]
                {
                    "......kk....",
                    ".....kggk...",
                    "....kGgk....",
                    "..kkkwwkkk..",
                    ".kRRrrrrrrk.",
                    ".kRRYrrrrrk.",
                    ".kRRrrrrrrk.",
                    ".krrrrrrddk.",
                    "..krrrrddk..",
                    "...kkrrkk...",
                    ".....kk.....",
                    "............"
                };
            }
            else if (id == "iron")
            {
                rows = new[]
                {
                    "............",
                    "............",
                    "....kkkkkk..",
                    "...kIIIIIIk.",
                    "..kIIiiiIik.",
                    ".kIIiiiiidk.",
                    ".kIiiiiiddk.",
                    ".kiiiiidddk.",
                    "..kddddddk..",
                    "...kkkkkk...",
                    "............",
                    "............"
                };
            }
            else if (id == "gold")
            {
                rows = new[]
                {
                    "............",
                    "...kkkkkk...",
                    "..kYYYYyyk..",
                    ".kYYyyYYyyk.",
                    ".kYyyYyyyok.",
                    ".kYyyYyyyok.",
                    ".kYyyyyyyok.",
                    ".kyyyyyoook.",
                    "..kooooook..",
                    "...kkkkkk...",
                    "............",
                    "............"
                };
            }
            else
            {
                rows = new[]
                {
                    "............",
                    "...kkkkkk...",
                    "..kYYYYyyk..",
                    ".kYYyyyyyyk.",
                    ".kYyyyyyook.",
                    ".kyyyyyoook.",
                    "..kooooook..",
                    "...kkkkkk...",
                    "............",
                    "............",
                    "............",
                    "............"
                };
            }
            return TextureFromIconPattern("ResIcon_" + id, rows);
        }

        // Small 12x12 pixel UI icons (pop, clock, atlas, politics, menu); caller owns and disposes the texture.
        public static Texture2D CreateUiIcon(string id)
        {
            string[] rows;
            if (id == "pop")
            {
                rows = new[]
                {
                    "....kkkk....",
                    "...kcccdk...",
                    "...kckckk...",
                    "...kcccck...",
                    "....kkkk....",
                    "..kkBBBBkk..",
                    ".kBBbbbbbbk.",
                    ".kBbbbbbbdk.",
                    ".kbbbbbbddk.",
                    "..kbbkkbbk..",
                    "..kkk..kkk..",
                    "............"
                };
            }
            else if (id == "clock")
            {
                rows = new[]
                {
                    "...kkkkkk...",
                    "..kYYYYyyk..",
                    ".kYccccccyk.",
                    ".kYcckcccyk.",
                    ".kYcckcccyk.",
                    ".kYcckkccyk.",
                    ".kYccccccyk.",
                    ".kyccccoook.",
                    "..kooooook..",
                    "...kkkkkk...",
                    "............",
                    "............"
                };
            }
            else if (id == "atlas")
            {
                rows = new[]
                {
                    "..kkkkkkkk..",
                    ".kccBBBccck.",
                    ".kcBBGGGBck.",
                    ".kcBGGGGBck.",
                    ".kcBBGGBBck.",
                    ".kcBGBBGGck.",
                    ".kcBBBBBcck.",
                    ".kccBBBBcck.",
                    ".kcccccccck.",
                    "..kkkkkkkk..",
                    "............",
                    "............"
                };
            }
            else if (id == "politics")
            {
                rows = new[]
                {
                    "............",
                    ".k...kk...k.",
                    ".kY.kYYk.Yk.",
                    ".kYYkYYkYYk.",
                    ".kYRYGYRYok.",
                    ".kYYYYYYYok.",
                    ".kYyyyyyyok.",
                    ".kRyyyyyRok.",
                    ".koooooooOk.",
                    "..kkkkkkkk..",
                    "............",
                    "............"
                };
            }
            else
            {
                rows = new[]
                {
                    "............",
                    ".kkkkkkkkkk.",
                    ".kYYYYYYYYk.",
                    ".kkkkkkkkkk.",
                    "............",
                    ".kkkkkkkkkk.",
                    ".kYYYYYYYYk.",
                    ".kkkkkkkkkk.",
                    "............",
                    ".kkkkkkkkkk.",
                    ".kYYYYYYYYk.",
                    ".kkkkkkkkkk."
                };
            }
            return TextureFromIconPattern("UiIcon_" + id, rows);
        }

        private static Texture2D TextureFromIconPattern(string name, string[] rows)
        {
            int h = rows.Length, w = rows[0].Length;
            var tex = new Texture2D(w, h, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            var pixels = new Color32[w * h];
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                    pixels[y * w + x] = IconPalette(rows[h - 1 - y][x]);
            tex.SetPixels32(pixels);
            tex.Apply(false, false);
            return tex;
        }

        private static Color32 IconPalette(char c)
        {
            switch (c)
            {
                case 'k': return new Color32(42, 30, 22, 255);
                case 'W': return new Color32(204, 146, 86, 255);
                case 'w': return new Color32(146, 94, 52, 255);
                case 'c': return new Color32(246, 232, 198, 255);
                case 'S': return new Color32(226, 228, 232, 255);
                case 's': return new Color32(168, 174, 184, 255);
                case 'd': return new Color32(104, 110, 122, 255);
                case 'G': return new Color32(146, 224, 102, 255);
                case 'g': return new Color32(84, 168, 72, 255);
                case 'R': return new Color32(246, 118, 96, 255);
                case 'r': return new Color32(214, 66, 56, 255);
                case 'I': return new Color32(208, 228, 244, 255);
                case 'i': return new Color32(128, 164, 194, 255);
                case 'Y': return new Color32(255, 240, 134, 255);
                case 'y': return new Color32(242, 196, 68, 255);
                case 'o': return new Color32(196, 134, 38, 255);
                case 'O': return new Color32(154, 98, 28, 255);
                case 'B': return new Color32(118, 196, 226, 255);
                case 'b': return new Color32(78, 148, 186, 255);
                default: return new Color32(0, 0, 0, 0);
            }
        }

        private static float Sq(float value) { return value * value; }

        public void Dispose()
        {
            foreach (UnityEngine.Object item in owned)
                if (item != null) UnityEngine.Object.Destroy(item);
            owned.Clear();
            boxes.Clear();
            structures.Clear();
        }
    }
}
