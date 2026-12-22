using System;
using System.Collections.Generic;
using LivingNation.ZeldaDirector;
using UnityEngine;

namespace LivingNation.Presentation
{
    // Original procedural HD-2D pixel art sprites for R06 (Hero, 4 racial combat squads, raiders,
    // Ancient Ruin, Spirit Shrine, Flame Dragon Boss Altar, Capture Banners, and Chemistry FX).
    // Point-filtered, crisp dark outlines, 32 PPU, disposed cleanly with PrototypeMapView.
    internal sealed class DirectorPixelArt : IDisposable
    {
        private readonly List<UnityEngine.Object> owned = new List<UnityEngine.Object>();
        private readonly Dictionary<string, Sprite[]> heroFrames = new Dictionary<string, Sprite[]>();
        private readonly Dictionary<string, Sprite[]> unitFrames = new Dictionary<string, Sprite[]>();
        private readonly Dictionary<int, Sprite> landmarks = new Dictionary<int, Sprite>();
        private readonly Sprite[] banners = new Sprite[3];
        private readonly Sprite[] fireFx = new Sprite[3];
        private readonly Sprite[] waterFx = new Sprite[2];
        private readonly Sprite[] steamFx = new Sprite[2];
        private readonly Sprite[] shockFx = new Sprite[2];
        private readonly Sprite[] specCrests = new Sprite[4];
        private readonly Dictionary<string, Sprite> cargoSprites = new Dictionary<string, Sprite>();
        private readonly Sprite[] axeSwingFrames = new Sprite[2];
        private readonly Sprite[] pickSwingFrames = new Sprite[2];
        private readonly Sprite[] woodChipFrames = new Sprite[3];
        private readonly Sprite[] oreSparkFrames = new Sprite[3];
        private readonly Sprite sanctuaryFx;
        private readonly Sprite manaFx;
        public readonly Sprite ParticleDot;
        public readonly Sprite RainStreak;
        public readonly Sprite ProjectileStreak;
        public readonly Sprite ForwardBarracksSprite;
        public readonly Sprite RangedOutpostSprite;
        public readonly Sprite AttackZoneBeacon;
        public readonly Sprite WarmGlowHalo;
        public readonly Sprite PathDashDot;

        public DirectorPixelArt()
        {
            banners[0] = BuildBanner(0xa8a090, 0x70685c); // Neutral
            banners[1] = BuildBanner(0x3a82d8, 0xf6c94c); // Player royal blue & gold
            banners[2] = BuildBanner(0xc83c32, 0x421818); // Hostile crimson

            for (int f = 0; f < 3; f++) fireFx[f] = BuildFireEffect(f);
            for (int f = 0; f < 2; f++) waterFx[f] = BuildWaterEffect(f);
            for (int f = 0; f < 2; f++) steamFx[f] = BuildSteamEffect(f);
            for (int f = 0; f < 2; f++) shockFx[f] = BuildShockEffect(f);
            specCrests[1] = BuildSpecCrest(CombatSpecialization.BulwarkArmor);
            specCrests[2] = BuildSpecCrest(CombatSpecialization.DeadeyeWeapons);
            specCrests[3] = BuildSpecCrest(CombatSpecialization.SwiftVanguard);
            cargoSprites["wood"] = BuildCargoSprite("wood");
            cargoSprites["iron"] = BuildCargoSprite("iron");
            cargoSprites["gold"] = BuildCargoSprite("gold");
            cargoSprites["stone"] = BuildCargoSprite("stone");
            cargoSprites["food"] = BuildCargoSprite("food");
            for (int f = 0; f < 2; f++)
            {
                axeSwingFrames[f] = BuildToolSwingSprite(false, f);
                pickSwingFrames[f] = BuildToolSwingSprite(true, f);
            }
            for (int f = 0; f < 3; f++)
            {
                woodChipFrames[f] = BuildHarvestSparkSprite(false, f);
                oreSparkFrames[f] = BuildHarvestSparkSprite(true, f);
            }
            sanctuaryFx = BuildHaloEffect(0xffd86b, 0xfff3b8);
            manaFx = BuildHaloEffect(0x52f2d2, 0xb8fff0);
            ParticleDot = BuildSimpleParticle(3, 3, 0xfff2a6);
            RainStreak = BuildRainParticle();
            ProjectileStreak = BuildProjectileStreak();
            ForwardBarracksSprite = BuildForwardBarracks();
            RangedOutpostSprite = BuildRangedOutpost();
            AttackZoneBeacon = BuildAttackZoneBeacon();
            WarmGlowHalo = BuildWarmGlowHalo();
            PathDashDot = BuildSimpleParticle(4, 4, 0xffd24c);
        }

        public Sprite SpecializationCrest(CombatSpecialization spec)
        {
            int idx = (int)spec;
            return (idx >= 1 && idx < specCrests.Length) ? specCrests[idx] : null;
        }

        public Sprite ResourceCargo(string resourceId)
        {
            Sprite sp;
            if (!string.IsNullOrEmpty(resourceId) && cargoSprites.TryGetValue(resourceId, out sp)) return sp;
            return cargoSprites["wood"];
        }

        public Sprite HarvestToolSwing(string resourceId, int frame)
        {
            bool mining = resourceId == "iron" || resourceId == "gold" || resourceId == "stone";
            Sprite[] arr = mining ? pickSwingFrames : axeSwingFrames;
            return arr[(frame & 0x7fffffff) % arr.Length];
        }

        public Sprite HarvestSpark(string resourceId, int frame)
        {
            bool mining = resourceId == "iron" || resourceId == "gold" || resourceId == "stone";
            Sprite[] arr = mining ? oreSparkFrames : woodChipFrames;
            return arr[(frame & 0x7fffffff) % arr.Length];
        }

        public Sprite Hero(string raceId, int frame)
        {
            string key = string.IsNullOrEmpty(raceId) ? "human" : raceId;
            Sprite[] arr;
            if (!heroFrames.TryGetValue(key, out arr))
            {
                arr = new Sprite[4];
                for (int i = 0; i < 4; i++) arr[i] = BuildHeroSprite(key, i);
                heroFrames.Add(key, arr);
            }
            return arr[(frame & 0x7fffffff) % arr.Length];
        }

        public Sprite Soldier(string defId, int frame)
        {
            string key = string.IsNullOrEmpty(defId) ? "human_footman" : defId;
            Sprite[] arr;
            if (!unitFrames.TryGetValue(key, out arr))
            {
                arr = new Sprite[4];
                for (int i = 0; i < 4; i++) arr[i] = BuildSoldierSprite(key, i);
                unitFrames.Add(key, arr);
            }
            return arr[(frame & 0x7fffffff) % arr.Length];
        }

        public Sprite Landmark(LandmarkKind kind, bool cleared)
        {
            int key = ((int)kind) * 2 + (cleared ? 1 : 0);
            Sprite sp;
            if (!landmarks.TryGetValue(key, out sp))
            {
                sp = BuildLandmarkSprite(kind, cleared);
                landmarks.Add(key, sp);
            }
            return sp;
        }

        public Sprite Banner(int stateIndex)
        {
            return banners[Mathf.Clamp(stateIndex, 0, 2)];
        }

        public Sprite ChemistryEffect(CellElementFlags flags, int tickFrame)
        {
            if ((flags & CellElementFlags.Shocked) != 0) return shockFx[tickFrame % shockFx.Length];
            if ((flags & CellElementFlags.Burning) != 0) return fireFx[tickFrame % fireFx.Length];
            if ((flags & CellElementFlags.Steam) != 0) return steamFx[tickFrame % steamFx.Length];
            if ((flags & CellElementFlags.SanctuaryLit) != 0) return sanctuaryFx;
            if ((flags & CellElementFlags.Wet) != 0) return waterFx[tickFrame % waterFx.Length];
            return manaFx;
        }

        // ---- Pixel Canvas Helper (y = 0 at top) ------------------------------------------------

        private sealed class Canvas
        {
            public readonly int W;
            public readonly int H;
            public readonly Color32[] Pixels;

            public Canvas(int w, int h)
            {
                W = w;
                H = h;
                Pixels = new Color32[w * h];
            }

            public void Dot(int x, int y, int rgb, byte a = 255)
            {
                if (x < 0 || y < 0 || x >= W || y >= H) return;
                Pixels[(H - 1 - y) * W + x] = new Color32(
                    (byte)((rgb >> 16) & 0xff),
                    (byte)((rgb >> 8) & 0xff),
                    (byte)(rgb & 0xff),
                    a);
            }

            public void Rect(int x, int y, int w, int h, int rgb, byte a = 255)
            {
                for (int j = y; j < y + h; j++)
                    for (int i = x; i < x + w; i++)
                        Dot(i, j, rgb, a);
            }

            public void Oval(int cx, int cy, int rx, int ry, int rgb, byte a = 255)
            {
                if (rx <= 0 || ry <= 0) { Dot(cx, cy, rgb, a); return; }
                for (int dy = -ry; dy <= ry; dy++)
                {
                    double t = 1.0 - (dy * dy) / (double)(ry * ry);
                    int span = t > 0 ? (int)Math.Round(rx * Math.Sqrt(t)) : 0;
                    Rect(cx - span, cy + dy, span * 2 + 1, 1, rgb, a);
                }
            }

            public void Outline(int rgb)
            {
                var solid = new bool[Pixels.Length];
                for (int i = 0; i < Pixels.Length; i++) solid[i] = Pixels[i].a > 180;
                Color32 edge = new Color32(
                    (byte)((rgb >> 16) & 0xff),
                    (byte)((rgb >> 8) & 0xff),
                    (byte)(rgb & 0xff),
                    255);
                for (int y = 0; y < H; y++)
                {
                    for (int x = 0; x < W; x++)
                    {
                        int idx = y * W + x;
                        if (Pixels[idx].a > 0) continue;
                        bool touch = (x > 0 && solid[idx - 1]) || (x + 1 < W && solid[idx + 1]) ||
                                     (y > 0 && solid[idx - W]) || (y + 1 < H && solid[idx + W]);
                        if (touch) Pixels[idx] = edge;
                    }
                }
            }
        }

        private Sprite ToSprite(Canvas c, string name, float pivotY)
        {
            var tex = new Texture2D(c.W, c.H, TextureFormat.RGBA32, false)
            {
                name = name,
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp
            };
            tex.SetPixels32(c.Pixels);
            tex.Apply(false, false);
            var sp = Sprite.Create(tex, new Rect(0, 0, c.W, c.H), new Vector2(0.5f, pivotY), IsoProjection.PixelsPerUnit);
            sp.name = name;
            owned.Add(tex);
            owned.Add(sp);
            return sp;
        }

        // ---- 1. Royal Leader Hero (HD-2D Hero with crown, flowing cape, armor & gleaming sword) -

        private Sprite BuildHeroSprite(string raceId, int frame)
        {
            var c = new Canvas(26, 30);
            int bob = (frame == 1 || frame == 3) ? -1 : 0;
            int stepL = frame == 1 ? -1 : (frame == 3 ? 1 : 0);
            int stepR = -stepL;

            int capeMain = 0xc62b38, capeShade = 0x841824, armor = 0xdbe6f2, armorTrim = 0xf6c648, hair = 0x5c3c24;
            if (raceId == "elf") { capeMain = 0x2ca89a; capeShade = 0x196966; armor = 0xe8f6ec; hair = 0xf2e49c; }
            else if (raceId == "druid") { capeMain = 0x3f8f3e; capeShade = 0x245929; armor = 0xc8a46e; hair = 0xe8f2d8; }
            else if (raceId == "zerg") { capeMain = 0x8e3ab8; capeShade = 0x521d73; armor = 0xb99ad4; armorTrim = 0xff9d3b; hair = 0x3b1c4a; }

            // Flowing royal cape behind body
            c.Rect(7, 13 + bob, 12, 11, capeShade);
            c.Rect(8, 13 + bob, 9, 10, capeMain);
            if (frame == 1) c.Rect(6, 18 + bob, 2, 5, capeMain);
            if (frame == 3) c.Rect(18, 18 + bob, 2, 5, capeMain);

            // Boots
            c.Rect(9, 24 + stepL, 3, 3, 0x3d281c);
            c.Rect(14, 24 + stepR, 3, 3, 0x3d281c);

            // Royal cuirass & belt
            c.Rect(9, 14 + bob, 8, 9, armor);
            c.Rect(10, 15 + bob, 6, 4, 0xffffff);
            c.Rect(9, 20 + bob, 8, 2, armorTrim);
            c.Rect(12, 16 + bob, 2, 4, armorTrim);

            // Head & expressive pixel face
            c.Rect(9, 6 + bob, 8, 8, hair);
            c.Rect(10, 8 + bob, 6, 6, raceId == "zerg" ? 0xd5c0e8 : 0xfce0c2);
            c.Dot(11, 10 + bob, 0x1c1824);
            c.Dot(14, 10 + bob, 0x1c1824);
            c.Dot(10, 11 + bob, 0xf2a694);
            c.Dot(15, 11 + bob, 0xf2a694);

            // Golden 3-point royal crown with ruby
            c.Rect(9, 4 + bob, 8, 3, 0xffd23f);
            c.Dot(9, 3 + bob, 0xffe97d);
            c.Dot(12, 2 + bob, 0xffe97d);
            c.Dot(13, 2 + bob, 0xffe97d);
            c.Dot(16, 3 + bob, 0xffe97d);
            c.Dot(12, 5 + bob, 0xe83845);

            // Gleaming longsword (right hand) & heraldic buckler (left hand)
            c.Rect(18, 8 + bob, 2, 10, 0xe8f4ff);
            c.Dot(18, 7 + bob, 0xffffff);
            c.Rect(17, 17 + bob, 4, 2, armorTrim);
            c.Rect(6, 15 + bob, 3, 6, armorTrim);
            c.Rect(7, 16 + bob, 2, 4, capeMain);

            c.Outline(0x1b1218);
            return ToSprite(c, "Hero_" + raceId + "_" + frame, 0.08f);
        }

        // ---- 2. Racial Combat Squads & Frontier Raiders ----------------------------------------

        private Sprite BuildSoldierSprite(string defId, int frame)
        {
            var c = new Canvas(24, 24);
            int bob = (frame == 1 || frame == 3) ? -1 : 0;
            int stepL = frame == 1 ? -1 : (frame == 3 ? 1 : 0);

            if (defId == "human_crossbow")
            {
                // Human Crossbowman: burgundy brigandine, steel kettle-hood, heavy horizontal crossbow + bolt
                c.Rect(9, 19 + stepL, 2, 3, 0x38281e);
                c.Rect(13, 19 - stepL, 2, 3, 0x38281e);
                c.Rect(8, 11 + bob, 8, 8, 0x7e2e36);
                c.Rect(9, 12 + bob, 6, 4, 0xb89668);
                c.Rect(8, 5 + bob, 8, 5, 0x5c6876);
                c.Rect(10, 3 + bob, 3, 2, 0xf2c64b);
                c.Rect(10, 8 + bob, 4, 3, 0xfce0c2);
                c.Dot(11, 9 + bob, 0x1c1c26);
                c.Dot(13, 9 + bob, 0x1c1c26);
                // Quiver on back + horizontal wood/steel crossbow
                c.Rect(6, 9 + bob, 2, 6, 0x6e482a);
                c.Rect(13, 12 + bob, 8, 2, 0x7c502d);
                c.Rect(18, 9 + bob, 2, 8, 0xd4e2f0);
                c.Rect(19, 12 + bob, 4, 1, 0xfff2a6);
            }
            else if (defId == "human_elite")
            {
                // Royal Matchlock Musketeer: navy coat, gold epaulets, bicorne plume, long musket barrel + bayonet
                c.Rect(9, 19 + stepL, 2, 3, 0x262022);
                c.Rect(13, 19 - stepL, 2, 3, 0x262022);
                c.Rect(8, 11 + bob, 8, 8, 0x1f3f7a);
                c.Rect(10, 12 + bob, 4, 6, 0xf4ecd8);
                c.Rect(7, 11 + bob, 2, 2, 0xf6c94c);
                c.Rect(15, 11 + bob, 2, 2, 0xf6c94c);
                c.Rect(7, 5 + bob, 10, 4, 0x243046);
                c.Rect(10, 3 + bob, 4, 2, 0xe84238);
                c.Rect(10, 8 + bob, 4, 3, 0xfce0c2);
                c.Dot(11, 9 + bob, 0x1c1c26);
                c.Dot(13, 9 + bob, 0x1c1c26);
                c.Rect(11, 13 + bob, 11, 2, 0x465260);
                c.Rect(10, 14 + bob, 6, 2, 0x88542f);
                c.Rect(21, 12 + bob, 2, 1, 0xe8f4ff);
            }
            else if (defId == "elf_warden")
            {
                // Elf Silver Warden (Melee): silver-cyan mail, crescent helm, slender silver shield & twin glaive
                c.Rect(9, 19 + stepL, 2, 3, 0x3b4856);
                c.Rect(13, 19 - stepL, 2, 3, 0x3b4856);
                c.Rect(8, 11 + bob, 8, 8, 0x3b8ea5);
                c.Rect(9, 12 + bob, 6, 5, 0xe4f4fa);
                c.Rect(8, 5 + bob, 8, 5, 0xd8ecf6);
                c.Rect(11, 2 + bob, 2, 3, 0x7cf6ff);
                c.Rect(10, 8 + bob, 4, 3, 0xfce0c2);
                c.Dot(11, 9 + bob, 0x182832);
                c.Dot(13, 9 + bob, 0x182832);
                // Slender elven shield + silver glaive
                c.Rect(5, 11 + bob, 3, 8, 0xe8f8ff);
                c.Rect(6, 12 + bob, 1, 6, 0x42d8e8);
                c.Rect(17, 4 + bob, 1, 15, 0xd8b86a);
                c.Rect(17, 2 + bob, 2, 5, 0x9ff9fd);
            }
            else if (defId == "elf_ranger")
            {
                c.Rect(9, 19 + stepL, 2, 3, 0x3b2a1a);
                c.Rect(13, 19 - stepL, 2, 3, 0x3b2a1a);
                c.Rect(8, 11 + bob, 8, 8, 0x2d7d5e);
                c.Rect(10, 12 + bob, 4, 6, 0x56b88a);
                c.Rect(8, 5 + bob, 8, 6, 0x25694e);
                c.Rect(10, 7 + bob, 4, 4, 0xfce0c2);
                c.Dot(11, 8 + bob, 0x182026);
                c.Dot(13, 8 + bob, 0x182026);
                // Curved silver bow & glowing cyan spirit arrow
                c.Rect(17, 7 + bob, 1, 10, 0xd8e8f2);
                c.Dot(16, 6 + bob, 0xd8e8f2);
                c.Dot(16, 17 + bob, 0xd8e8f2);
                c.Rect(15, 11 + bob, 6, 1, 0x66fff0);
            }
            else if (defId == "elf_elite")
            {
                // Elf Starlight Arcanist: indigo-gold astral robe, floating crown, radiant starlight staff
                c.Rect(9, 19 + stepL, 2, 3, 0x2d2446);
                c.Rect(13, 19 - stepL, 2, 3, 0x2d2446);
                c.Rect(7, 11 + bob, 10, 9, 0x3a3276);
                c.Rect(10, 12 + bob, 4, 7, 0xf6d878);
                c.Rect(8, 5 + bob, 8, 5, 0xf6e29a);
                c.Dot(10, 3 + bob, 0x8cfaff);
                c.Dot(13, 3 + bob, 0x8cfaff);
                c.Rect(10, 8 + bob, 4, 3, 0xfce0c2);
                c.Dot(11, 9 + bob, 0x32d8ff);
                c.Dot(13, 9 + bob, 0x32d8ff);
                c.Rect(18, 5 + bob, 1, 15, 0xe7bc65);
                c.Rect(17, 2 + bob, 3, 4, 0x9ff9fd);
                c.Dot(18, 3 + bob, 0xffffff);
            }
            else if (defId == "druid_guardian")
            {
                c.Rect(8, 19 + stepL, 3, 3, 0x42301f);
                c.Rect(13, 19 - stepL, 3, 3, 0x42301f);
                c.Rect(7, 10 + bob, 10, 9, 0x6b4c2f);
                c.Rect(9, 11 + bob, 6, 7, 0x4f8f3c);
                c.Rect(8, 5 + bob, 8, 6, 0x7c5a38);
                // Stag antlers + living oak shield
                c.Rect(6, 2 + bob, 2, 4, 0xdfd2b2);
                c.Rect(16, 2 + bob, 2, 4, 0xdfd2b2);
                c.Dot(10, 8 + bob, 0xffd24c);
                c.Dot(13, 8 + bob, 0xffd24c);
                c.Rect(4, 11 + bob, 3, 7, 0x3b6e2c);
                c.Rect(17, 9 + bob, 2, 10, 0x8b623c);
            }
            else if (defId == "druid_thornweaver")
            {
                // Druid Thornweaver (Ranged): autumn-leaf hood, vine bow launching glowing emerald thorn-pod
                c.Rect(9, 19 + stepL, 2, 3, 0x42301f);
                c.Rect(13, 19 - stepL, 2, 3, 0x42301f);
                c.Rect(8, 11 + bob, 8, 8, 0x4e7c32);
                c.Rect(9, 12 + bob, 6, 5, 0xc87d32);
                c.Rect(8, 5 + bob, 8, 5, 0x3b6428);
                c.Dot(7, 4 + bob, 0xc8a86e);
                c.Dot(16, 4 + bob, 0xc8a86e);
                c.Rect(10, 8 + bob, 4, 3, 0xf6d8b8);
                c.Dot(11, 9 + bob, 0x1e261a);
                c.Dot(13, 9 + bob, 0x1e261a);
                // Living vine arc + glowing green thorn seed
                c.Rect(17, 7 + bob, 2, 10, 0x6ba83e);
                c.Rect(19, 10 + bob, 3, 3, 0x62ff8a);
            }
            else if (defId == "druid_elite")
            {
                // Druid Moonwolf Rider: silver wolf mount body + druid lancer atop
                c.Rect(5, 19 + stepL, 3, 3, 0x687680);
                c.Rect(15, 19 - stepL, 3, 3, 0x687680);
                c.Rect(4, 14 + bob, 14, 5, 0x98a8b2);
                c.Rect(16, 12 + bob, 5, 4, 0xc4d4dc);
                c.Dot(19, 13 + bob, 0x52f6ff); // Wolf eye
                // Rider torso & lunar spear
                c.Rect(8, 7 + bob, 6, 7, 0x3d7834);
                c.Rect(9, 4 + bob, 4, 4, 0xf6d8b8);
                c.Rect(7, 10 + bob, 15, 1, 0xd8c088);
                c.Rect(20, 9 + bob, 3, 3, 0x8efaff);
            }
            else if (defId == "zerg_ravager")
            {
                // Zerg Ravager (Melee): predatory crimson-purple runner with twin bone-scythe blades
                c.Rect(7, 18 + stepL, 3, 4, 0x561d46);
                c.Rect(14, 18 - stepL, 3, 4, 0x561d46);
                c.Oval(12, 14 + bob, 5, 4, 0x8f295a);
                c.Oval(12, 9 + bob, 4, 3, 0xb8386e);
                c.Dot(10, 9 + bob, 0xffe042);
                c.Dot(14, 9 + bob, 0xffe042);
                // Twin sweeping bone-scythes
                c.Rect(3, 8 + bob, 3, 8, 0xf4e4c8);
                c.Rect(18, 8 + bob, 3, 8, 0xf4e4c8);
                c.Dot(2, 14 + bob, 0xff7846);
                c.Dot(21, 14 + bob, 0xff7846);
            }
            else if (defId == "zerg_stalker")
            {
                // Zerg Acid Stalker (Ranged): bio-stalker with glowing toxic-green dorsal acid spines
                c.Rect(7, 18 + stepL, 3, 4, 0x3f2458);
                c.Rect(14, 18 - stepL, 3, 4, 0x3f2458);
                c.Oval(12, 13 + bob, 5, 5, 0x6c389c);
                c.Oval(12, 8 + bob, 4, 3, 0x8b4ec2);
                c.Dot(10, 8 + bob, 0x7aff42);
                c.Dot(14, 8 + bob, 0x7aff42);
                // Glowing acid dorsal spines & launcher
                c.Rect(8, 3 + bob, 2, 4, 0x72ff4c);
                c.Rect(12, 2 + bob, 2, 5, 0x72ff4c);
                c.Rect(16, 4 + bob, 2, 4, 0x72ff4c);
                c.Rect(17, 11 + bob, 4, 3, 0x9eff58);
            }
            else if (defId == "zerg_elite")
            {
                // Zerg Carapace Crusher (Elite): massive armored obsidian-magenta juggernaut with siege claws
                c.Rect(6, 18 + stepL, 4, 4, 0x341838);
                c.Rect(14, 18 - stepL, 4, 4, 0x341838);
                c.Oval(12, 12 + bob, 7, 6, 0x5c2454);
                c.Oval(12, 10 + bob, 5, 4, 0xa8447e);
                c.Rect(9, 3 + bob, 2, 4, 0xf2c278);
                c.Rect(13, 3 + bob, 2, 4, 0xf2c278);
                c.Dot(10, 9 + bob, 0xff5238);
                c.Dot(14, 9 + bob, 0xff5238);
                c.Rect(2, 9 + bob, 4, 8, 0xd06898);
                c.Rect(18, 9 + bob, 4, 8, 0xd06898);
            }
            else if (defId == "raider_bowman")
            {
                c.Rect(9, 19 + stepL, 2, 3, 0x261c1c);
                c.Rect(13, 19 - stepL, 2, 3, 0x261c1c);
                c.Rect(8, 11 + bob, 8, 8, 0x523a32);
                c.Rect(9, 12 + bob, 6, 3, 0xb8382c);
                c.Rect(8, 5 + bob, 8, 6, 0x362a28);
                c.Rect(10, 8 + bob, 4, 3, 0xd8a88a);
                c.Dot(11, 8 + bob, 0xff3b30);
                c.Dot(13, 8 + bob, 0xff3b30);
                c.Rect(17, 7 + bob, 1, 10, 0x9c6e44);
                c.Rect(15, 11 + bob, 5, 1, 0xff884d);
            }
            else if (defId == "raider_hostile")
            {
                c.Rect(9, 19 + stepL, 2, 3, 0x261c1c);
                c.Rect(13, 19 - stepL, 2, 3, 0x261c1c);
                c.Rect(8, 11 + bob, 8, 8, 0x4a3b3b);
                c.Rect(9, 12 + bob, 6, 3, 0xa82828);
                c.Rect(8, 5 + bob, 8, 6, 0x3b3840);
                c.Dot(7, 4 + bob, 0xd8cfc0);
                c.Dot(16, 4 + bob, 0xd8cfc0);
                c.Rect(10, 8 + bob, 4, 3, 0xd8a88a);
                c.Dot(11, 8 + bob, 0xff3b30);
                c.Dot(13, 8 + bob, 0xff3b30);
                // Heavy iron battleaxe
                c.Rect(17, 7 + bob, 1, 11, 0x6e4e32);
                c.Rect(16, 7 + bob, 4, 4, 0xb8c0c8);
            }
            else // human_footman
            {
                c.Rect(9, 19 + stepL, 2, 3, 0x38281e);
                c.Rect(13, 19 - stepL, 2, 3, 0x38281e);
                c.Rect(8, 11 + bob, 8, 8, 0x3264a8);
                c.Rect(9, 12 + bob, 6, 5, 0xc8d4e0);
                // Steel helm + plume
                c.Rect(8, 5 + bob, 8, 5, 0xb8c6d4);
                c.Rect(10, 3 + bob, 4, 2, 0xd84038);
                c.Rect(10, 8 + bob, 4, 3, 0xfce0c2);
                c.Dot(11, 9 + bob, 0x1c1c26);
                c.Dot(13, 9 + bob, 0x1c1c26);
                // Kite shield & upright spear
                c.Rect(5, 12 + bob, 3, 7, 0xf2c64b);
                c.Rect(6, 13 + bob, 2, 5, 0x2c5aa0);
                c.Rect(17, 4 + bob, 1, 15, 0x7c5836);
                c.Rect(17, 2 + bob, 2, 3, 0xe8f2fa);
            }

            c.Outline(0x181216);
            return ToSprite(c, "Soldier_" + defId + "_" + frame, 0.08f);
        }

        private Sprite BuildSpecCrest(CombatSpecialization spec)
        {
            var c = new Canvas(10, 10);
            if (spec == CombatSpecialization.BulwarkArmor)
            {
                // Azure-silver fortress shield emblem
                c.Rect(2, 2, 6, 5, 0x3e92eb);
                c.Rect(3, 7, 4, 2, 0x3e92eb);
                c.Rect(3, 3, 4, 3, 0xdcf4ff);
            }
            else if (spec == CombatSpecialization.DeadeyeWeapons)
            {
                // Crimson-gold sharp crosshair / lancehead emblem
                c.Rect(4, 1, 2, 8, 0xff4636);
                c.Rect(1, 4, 8, 2, 0xff4636);
                c.Rect(3, 3, 4, 4, 0xffdf58);
            }
            else
            {
                // Emerald-gold swift wing chevron emblem
                c.Rect(2, 5, 6, 3, 0x2ce68a);
                c.Rect(4, 2, 4, 3, 0x2ce68a);
                c.Rect(3, 4, 4, 2, 0xffe86e);
            }
            c.Outline(0x161218);
            return ToSprite(c, "SpecCrest_" + spec, 0.5f);
        }

        private Sprite BuildProjectileStreak()
        {
            var c = new Canvas(8, 3);
            c.Rect(0, 1, 6, 1, 0xffe478);
            c.Rect(5, 0, 3, 3, 0xffffff);
            return ToSprite(c, "ProjectileStreak", 0.5f);
        }

        // StarCraft SCV-style visible hauled resource bundles (timber logs, blue iron mineral crystal, gold nugget, stone block, grain sheaf).
        private Sprite BuildCargoSprite(string kind)
        {
            var c = new Canvas(14, 14);
            if (kind == "wood")
            {
                // Two bundled timber logs with rope strap & bright golden cut-rings
                c.Rect(2, 7, 9, 4, 0x754a28);
                c.Rect(3, 4, 9, 4, 0x8f5c34);
                c.Rect(10, 7, 2, 4, 0xe8c488);
                c.Rect(11, 4, 2, 4, 0xf4d69c);
                c.Rect(6, 4, 2, 7, 0xd8b45c); // rope tie
            }
            else if (kind == "iron")
            {
                // SCV-style gleaming sky-blue & silver mineral shard cluster!
                c.Rect(4, 5, 6, 6, 0x3a9ad9);
                c.Rect(5, 2, 3, 8, 0x62d4ff);
                c.Rect(2, 6, 3, 5, 0x4eb8f0);
                c.Rect(8, 4, 3, 6, 0x8cf0ff);
                c.Dot(6, 3, 0xffffff);
                c.Dot(9, 5, 0xffffff);
            }
            else if (kind == "gold")
            {
                // Sparkling golden ore nugget cluster
                c.Oval(7, 8, 4, 3, 0xd8961e);
                c.Rect(4, 4, 6, 5, 0xffcf40);
                c.Rect(5, 3, 3, 3, 0xfff08a);
                c.Dot(6, 3, 0xffffff);
                c.Dot(9, 6, 0xffffff);
            }
            else if (kind == "stone")
            {
                // Dressed granite quarry stone block
                c.Rect(3, 5, 8, 6, 0x8c929a);
                c.Rect(3, 4, 8, 3, 0xc2c8d0);
                c.Rect(4, 5, 5, 2, 0xe2e6ec);
            }
            else // food
            {
                // Golden harvest grain sheaf & red apple crate
                c.Rect(3, 7, 8, 4, 0x8c5a32);
                c.Rect(4, 4, 6, 4, 0xf2c84b);
                c.Dot(5, 5, 0xe83b30);
                c.Dot(8, 5, 0xe83b30);
            }
            c.Outline(0x181216);
            return ToSprite(c, "Cargo_" + kind, 0.5f);
        }

        private Sprite BuildToolSwingSprite(bool pickaxe, int frame)
        {
            var c = new Canvas(14, 14);
            if (frame == 0)
            {
                // Raised overhead strike pose
                c.Rect(4, 5, 2, 7, 0x7c5230);
                if (pickaxe)
                {
                    c.Rect(2, 2, 7, 2, 0xd4e4f4);
                    c.Dot(9, 3, 0xffffff);
                }
                else
                {
                    c.Rect(5, 2, 4, 4, 0xdce8f2);
                    c.Dot(8, 3, 0xffffff);
                }
            }
            else
            {
                // Downward impact arc + motion streak
                c.Rect(5, 7, 6, 2, 0x7c5230);
                c.Rect(9, 6, 4, 4, pickaxe ? 0x82e8ff : 0xe8f4ff);
                c.Dot(7, 3, 0xffffff);
                c.Dot(9, 4, 0xfff2a6);
            }
            c.Outline(0x181216);
            return ToSprite(c, (pickaxe ? "PickSwing_" : "AxeSwing_") + frame, 0.5f);
        }

        private Sprite BuildHarvestSparkSprite(bool oreSpark, int frame)
        {
            var c = new Canvas(14, 14);
            int spread = frame + 1;
            if (oreSpark)
            {
                // SCV mineral welding / mining spark burst!
                c.Rect(6, 6, 2, 2, 0xffffff);
                c.Dot(6 - spread * 2, 6 - spread, 0x66f2ff);
                c.Dot(7 + spread * 2, 5 - spread, 0xffe46b);
                c.Dot(5 - spread, 7 + spread, 0xffe46b);
                c.Dot(8 + spread, 8 + spread, 0x66f2ff);
            }
            else
            {
                // Flying wood chips & leaf splinters
                c.Rect(5 - spread, 5 - spread, 2, 2, 0xd8a868);
                c.Rect(8 + spread, 4 - spread / 2, 2, 1, 0xc48c4c);
                c.Dot(7 + spread, 8 + spread, 0x62c852);
                c.Dot(4 - spread, 8, 0xe8c488);
            }
            return ToSprite(c, (oreSpark ? "OreSpark_" : "WoodChip_") + frame, 0.5f);
        }

        // ---- 3. Field Landmarks (Ancient Ruin, Spirit Shrine, Flame Dragon Boss Altar) ---------

        private Sprite BuildLandmarkSprite(LandmarkKind kind, bool cleared)
        {
            if (kind == LandmarkKind.AncientRuin)
            {
                var c = new Canvas(44, 42);
                c.Oval(22, 34, 18, 6, 0x5b6358);
                c.Oval(22, 33, 15, 5, 0x8b897a);
                // Twin broken dwarven pillars & runic anvil
                c.Rect(9, 14, 7, 19, 0x9b9889);
                c.Rect(10, 14, 3, 19, 0xc4c0ae);
                c.Rect(28, 18, 7, 15, 0x8c897a);
                c.Rect(29, 18, 3, 15, 0xb8b4a2);
                c.Rect(17, 25, 10, 7, 0x4c525c);
                c.Rect(15, 23, 14, 3, 0x727c8a);
                int runeColor = cleared ? 0xf6c94c : 0x52f2e8;
                c.Rect(20, 26, 4, 3, runeColor);
                c.Dot(12, 20, runeColor);
                c.Dot(31, 23, runeColor);
                c.Outline(0x22201d);
                return ToSprite(c, "Landmark_Ruin_" + cleared, 0.12f);
            }

            if (kind == LandmarkKind.SpiritShrine)
            {
                var c = new Canvas(42, 46);
                c.Oval(21, 38, 16, 5, 0x628070);
                c.Rect(11, 31, 20, 6, 0xd8dfd6);
                c.Rect(14, 16, 14, 16, 0xeef5ec);
                c.Rect(12, 13, 18, 4, 0x428a7c);
                c.Rect(15, 10, 12, 3, 0x66b8a6);
                // Sacred spirit flame inside shrine alcove
                c.Rect(18, 21, 6, 9, 0x2c4240);
                int flame = cleared ? 0xffe066 : 0x5effe8;
                c.Oval(21, 25, 3, 4, flame);
                c.Dot(21, 23, 0xffffff);
                c.Outline(0x1f2b28);
                return ToSprite(c, "Landmark_Shrine_" + cleared, 0.12f);
            }

            // BossLair: Flame Dragon Altar!
            var b = new Canvas(56, 54);
            b.Oval(28, 44, 23, 7, 0x3b2322);
            b.Oval(28, 42, 19, 5, cleared ? 0x8a7c5c : 0x5e2822);

            if (cleared)
            {
                // Golden Dragon-Slayer Victory Monument
                b.Rect(22, 20, 12, 22, 0xd8c89e);
                b.Rect(25, 10, 6, 12, 0xffd658);
                b.Rect(21, 14, 14, 3, 0xffe88a);
                b.Outline(0x241c14);
                return ToSprite(b, "Landmark_DragonCleared", 0.12f);
            }

            // Molten magma cracks on altar
            b.Rect(18, 41, 20, 2, 0xff7b24);
            // Menacing Pixel Flame Dragon perched atop the obsidian altar!
            // Spread crimson wings
            b.Rect(6, 14, 14, 14, 0x8f1d24);
            b.Rect(8, 16, 10, 10, 0xc9342b);
            b.Rect(36, 14, 14, 14, 0x8f1d24);
            b.Rect(38, 16, 10, 10, 0xc9342b);
            // Dragon torso & glowing magma belly
            b.Oval(28, 28, 8, 11, 0xa82424);
            b.Oval(28, 29, 5, 8, 0xff9e38);
            b.Oval(28, 29, 3, 5, 0xffe270);
            // Horned dragon head & blazing eyes
            b.Rect(23, 11, 10, 8, 0xb82828);
            b.Rect(21, 8, 3, 4, 0xe8d8b0);
            b.Rect(32, 8, 3, 4, 0xe8d8b0);
            b.Rect(25, 14, 2, 2, 0xfff066);
            b.Rect(29, 14, 2, 2, 0xfff066);
            b.Outline(0x1c0d10);
            return ToSprite(b, "Landmark_FlameDragon", 0.12f);
        }

        // ---- 4. Capture Banners & Chemistry Tile Effects ---------------------------------------

        private Sprite BuildBanner(int clothColor, int trimColor)
        {
            var c = new Canvas(20, 34);
            c.Oval(10, 30, 5, 2, 0x4c443c);
            c.Rect(9, 4, 2, 27, 0xd8c8a8);
            c.Dot(9, 3, 0xffd858);
            c.Dot(10, 3, 0xffd858);
            c.Rect(11, 6, 8, 11, clothColor);
            c.Rect(11, 6, 8, 2, trimColor);
            c.Rect(11, 15, 8, 2, trimColor);
            c.Rect(13, 9, 4, 4, trimColor);
            c.Outline(0x1c1612);
            return ToSprite(c, "CaptureBanner_" + clothColor, 0.08f);
        }

        private Sprite BuildFireEffect(int frame)
        {
            var c = new Canvas(22, 22);
            int shift = frame == 1 ? -1 : (frame == 2 ? 1 : 0);
            c.Oval(11 + shift, 14, 6, 5, 0xe8481d, 225);
            c.Oval(11, 15, 4, 4, 0xff9e2c, 240);
            c.Oval(11 - shift, 16, 2, 3, 0xfff280, 255);
            c.Dot(8 + shift, 8, 0xffb838, 220);
            c.Dot(14 + shift, 7, 0xff6820, 210);
            return ToSprite(c, "Fx_Fire_" + frame, 0.15f);
        }

        private Sprite BuildWaterEffect(int frame)
        {
            var c = new Canvas(28, 14);
            c.Oval(14, 7, frame == 0 ? 11 : 12, 4, 0x3b9eff, 130);
            c.Oval(14, 7, 7, 2, 0x9ce2ff, 160);
            return ToSprite(c, "Fx_Wet_" + frame, 0.5f);
        }

        private Sprite BuildSteamEffect(int frame)
        {
            var c = new Canvas(24, 24);
            int lift = frame * 2;
            c.Oval(10, 14 - lift, 6, 4, 0xdceeff, 145);
            c.Oval(15, 10 - lift, 5, 4, 0xf2f9ff, 130);
            return ToSprite(c, "Fx_Steam_" + frame, 0.15f);
        }

        private Sprite BuildShockEffect(int frame)
        {
            var c = new Canvas(20, 26);
            int x = frame == 0 ? 9 : 11;
            c.Rect(x, 3, 2, 7, 0x7affff);
            c.Rect(x - 2, 9, 4, 3, 0xfff466);
            c.Rect(x + 1, 11, 2, 7, 0x7affff);
            c.Rect(x - 1, 17, 3, 6, 0xfff466);
            c.Outline(0x1a4868);
            return ToSprite(c, "Fx_Shock_" + frame, 0.12f);
        }

        private Sprite BuildHaloEffect(int outerRgb, int innerRgb)
        {
            var c = new Canvas(32, 16);
            c.Oval(16, 8, 14, 6, outerRgb, 115);
            c.Oval(16, 8, 9, 4, innerRgb, 145);
            return ToSprite(c, "Fx_Halo_" + outerRgb, 0.5f);
        }

        private Sprite BuildSimpleParticle(int w, int h, int rgb)
        {
            var c = new Canvas(w, h);
            c.Rect(0, 0, w, h, rgb, 230);
            return ToSprite(c, "Fx_Mote", 0.5f);
        }

        private Sprite BuildRainParticle()
        {
            var c = new Canvas(3, 10);
            c.Dot(2, 0, 0xb8e4ff, 180);
            c.Rect(1, 1, 1, 6, 0x9ad4ff, 210);
            c.Rect(0, 7, 1, 3, 0xdcf4ff, 230);
            return ToSprite(c, "Fx_RainStreak", 0.5f);
        }

        // HD-2D Fortified Blood Barracks (48x46): stone masonry, timber beams, crimson pitched roof,
        // iron portcullis archway, glowing braziers, and fluttering war banner.
        private Sprite BuildForwardBarracks()
        {
            var c = new Canvas(48, 46);
            // Grounded stone plinth foundation
            c.Rect(4, 34, 40, 8, 0x524c48);
            c.Rect(5, 33, 38, 2, 0x8b8278);

            // Main masonry walls (lit left, cool-shaded right)
            c.Rect(6, 18, 36, 17, 0x8c8478);
            c.Rect(7, 18, 21, 17, 0xc8bfa8);
            c.Rect(7, 18, 3, 17, 0xe2d8c0);
            // Timber cross-bracing
            c.Rect(6, 22, 36, 2, 0x4e321e);
            c.Rect(12, 18, 2, 17, 0x4e321e);
            c.Rect(34, 18, 2, 17, 0x4e321e);

            // Stone block highlights
            for (int y = 24; y < 34; y += 3)
                for (int x = 9 + (y % 2) * 3; x < 39; x += 6)
                    c.Rect(x, y, 2, 1, x < 28 ? 0xb4aa94 : 0x726b62);

            // Arched iron portcullis gate
            c.Rect(19, 25, 10, 10, 0x261c1a);
            c.Rect(20, 24, 8, 1, 0x3b2c26);
            for (int gx = 21; gx <= 27; gx += 2) c.Rect(gx, 25, 1, 10, 0x626c78);
            c.Rect(20, 29, 8, 1, 0x626c78);
            // Warm interior torchlight peeking behind gate
            c.Rect(22, 26, 4, 3, 0xf29f3d, 150);

            // Twin flanking fire braziers
            c.Rect(14, 30, 3, 4, 0x3c3430);
            c.Rect(14, 27, 3, 3, 0xff922b);
            c.Dot(15, 28, 0xfff08a);
            c.Rect(31, 30, 3, 4, 0x3c3430);
            c.Rect(31, 27, 3, 3, 0xff922b);
            c.Dot(32, 28, 0xfff08a);

            // Pitched crimson-and-brass battle roof
            for (int row = 0; row < 10; row++)
            {
                int left = 4 + row;
                int right = 44 - row;
                c.Rect(left, 17 - row, right - left, 1, row < 3 ? 0x6e1f24 : 0x9e2d2d);
                c.Rect(left, 17 - row, Math.Max(1, (right - left) / 2), 1, row == 9 ? 0xf6c94c : 0xc44138);
            }
            c.Rect(13, 7, 22, 2, 0xf6c94c); // Brass ridge beam

            // Battle banner pole & fluttering pennant
            c.Rect(23, 0, 2, 8, 0x422a1a);
            c.Rect(25, 1, 9, 4, 0xd83a32);
            c.Rect(27, 2, 4, 2, 0xf6c94c);
            c.Dot(34, 2, 0xd83a32);

            c.Outline(0x1b1216);
            return ToSprite(c, "Blood_ForwardBarracks", 0.08f);
        }

        // HD-2D Ranged Outpost Tower (44x50): stone base, elevated timber archer deck, azure roof, lantern.
        private Sprite BuildRangedOutpost()
        {
            var c = new Canvas(44, 50);
            // Foundation plinth
            c.Rect(9, 38, 26, 7, 0x524e4a);
            c.Rect(10, 37, 24, 2, 0x8d887f);

            // Tapered stone & timber shaft
            c.Rect(13, 20, 18, 19, 0x7b7870);
            c.Rect(14, 20, 10, 19, 0xbab4a4);
            c.Rect(14, 20, 2, 19, 0xdad2be);
            // Arrow slits
            c.Rect(19, 25, 2, 5, 0x241e1a);
            c.Rect(25, 25, 2, 5, 0x241e1a);
            // Warm ground doorway
            c.Rect(19, 32, 6, 7, 0x3b2618);
            c.Rect(20, 33, 4, 3, 0xffc15a, 185);

            // Elevated archer battlements deck
            c.Rect(7, 16, 30, 5, 0x624024);
            c.Rect(8, 15, 28, 2, 0x8c6038);
            for (int bx = 8; bx <= 34; bx += 5) c.Rect(bx, 12, 3, 4, 0x78502e);

            // Hanging golden watchtower lantern
            c.Rect(33, 18, 2, 4, 0x30241c);
            c.Rect(32, 22, 4, 4, 0xffb84d);
            c.Dot(33, 23, 0xfff8b8);

            // Pitched azure slate watchtower roof
            for (int row = 0; row < 8; row++)
            {
                int left = 10 + row;
                int right = 34 - row;
                c.Rect(left, 11 - row, right - left, 1, 0x2b5078);
                c.Rect(left, 11 - row, Math.Max(1, (right - left) / 2), 1, 0x457cb0);
            }
            c.Rect(17, 3, 10, 1, 0xf6c94c);

            // Fluttering azure pennant
            c.Rect(21, 0, 2, 4, 0x3a281a);
            c.Rect(23, 0, 8, 3, 0x3a82d8);
            c.Dot(26, 1, 0xfff08a);

            c.Outline(0x16141d);
            return ToSprite(c, "Blood_RangedOutpost", 0.08f);
        }

        // Ornate golden-crimson crossed-swords rally target emblem (32x32)
        private Sprite BuildAttackZoneBeacon()
        {
            var c = new Canvas(32, 32);
            c.Oval(16, 16, 12, 12, 0xc8322c, 160);
            c.Oval(16, 16, 9, 9, 0xf6c94c, 220);
            c.Oval(16, 16, 6, 6, 0x2a1414, 210);
            // Crossed golden blades
            for (int i = -6; i <= 6; i++)
            {
                c.Dot(16 + i, 16 + i, 0xfff2c2);
                c.Dot(16 + i, 16 - i, 0xfff2c2);
            }
            c.Dot(16, 16, 0xff5a3c);
            c.Outline(0x281010);
            return ToSprite(c, "Blood_AttackBeacon", 0.5f);
        }

        // Soft warm amber radial glow for HD-2D building hearths, windows & braziers.
        private Sprite BuildWarmGlowHalo()
        {
            var c = new Canvas(24, 24);
            for (int y = 0; y < 24; y++)
            {
                for (int x = 0; x < 24; x++)
                {
                    float dx = (x - 11.5f) / 11.5f;
                    float dy = (y - 11.5f) / 11.5f;
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    if (d >= 1f) continue;
                    float falloff = (1f - d) * (1f - d);
                    byte a = (byte)Mathf.RoundToInt(falloff * 140f);
                    c.Dot(x, y, d < 0.35f ? 0xfff0aa : 0xffa838, a);
                }
            }
            return ToSprite(c, "Fx_WarmGlowHalo", 0.5f);
        }

        public void Dispose()
        {
            for (int i = 0; i < owned.Count; i++)
            {
                if (owned[i] != null) UnityEngine.Object.Destroy(owned[i]);
            }
            owned.Clear();
        }
    }
}
