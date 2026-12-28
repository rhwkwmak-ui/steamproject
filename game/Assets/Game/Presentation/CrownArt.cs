using UnityEngine;

namespace LivingNation.Presentation
{
    // One shared set of immutable atlas slices. No per-agent textures or animators.
    // R30: Living units use crisp hand-plotted front+back JRPG sprites (RealmActors, RealmHeroes,
    // RealmDragon) while retaining full Crown* fallback and HUD/command icon sheets.
    internal static class CrownArt
    {
        private sealed class Sheet
        {
            private readonly string name;
            private readonly int width, height;
            private readonly Sprite[] frames;
            private Texture2D atlas;
            private bool loaded;
            private readonly int dots;
            internal Sheet(string resourceName, int w, int h, int count, int density = 2)
            {
                name = resourceName;
                dots = density;
                width = w * density;
                height = h * density;
                frames = new Sprite[count];
            }
            internal bool Available
            {
                get
                {
                    if (!loaded) { atlas = Resources.Load<Texture2D>(name); loaded = true; }
                    return atlas != null;
                }
            }
            internal Sprite Get(int index, float ppu, float foot)
            {
                if (index < 0 || index >= frames.Length) return null;
                if (frames[index] != null) return frames[index];
                if (!Available) return null;
                int cols = atlas.width / width;
                if (cols <= 0) return null;
                int y = atlas.height - (index / cols + 1) * height;
                if (y < 0 || (index % cols) * width + width > atlas.width) return null;
                var region = new Rect(index % cols * width, y, width, height);
                Sprite slice = Sprite.Create(atlas, region, new Vector2(.5f, foot), ppu * dots, 0, SpriteMeshType.FullRect);
                slice.name = name + index;
                frames[index] = slice;
                return slice;
            }
        }

        // R30 detailed dark-fantasy JRPG front+back sheets (48x64, 20 frames per row, front/back row pairs)
        private static readonly Sheet JrpgActors = new Sheet("RealmActors", 48, 64, 1120, 1);
        private static readonly Sheet JrpgHeroes = new Sheet("RealmHeroes", 48, 64, 360, 1);
        private static readonly Sheet JrpgDragon = new Sheet("RealmDragon", 160, 128, 4, 1);

        // Legacy Crown sheets (HUD icons, commands, fallback sprites, and EditMode atlas grid)
        private static readonly Sheet Heroes = new Sheet("CrownHeroes", 48, 48, 180);
        private static readonly Sheet Figures = new Sheet("CrownFigures", 48, 48, 560);
        private static readonly Sheet Dragon = new Sheet("CrownEmber", 128, 128, 4);
        private static readonly Sheet Seats = new Sheet("CrownSeats", 192, 192, 16);
        private static readonly Sheet Homes = new Sheet("CrownHomes", 96, 96, 16);
        private static readonly Sheet Grove = new Sheet("CrownGrove", 64, 80, 4);
        private static readonly Sheet Commands = new Sheet("CrownCommands", 48, 48, 16);
        private static readonly Sheet Districts = new Sheet("CrownDistricts", 96, 96, 4);
        private static readonly Sheet Peaks = new Sheet("CrownPeaks", 144, 152, 4, 1);
        // Dream-magic effects: 0-2 arrows, 3 orb, 4-7 petals, 8 rune ring, 9 light column, 10 mote, 11 dust.
        private static readonly Sheet Mystics = new Sheet("CrownMystic", 64, 64, 12, 1);
        private static readonly Sheet Icons = new Sheet("CrownIcons", 32, 32, 12);

        internal static Sprite Hero(string id, int tick = 0, bool moving = false, int attack = -1, bool back = false)
        {
            int row;
            switch (id)
            {
                case "moon_archer": row = 1; break;
                case "storm_sage": row = 2; break;
                case "earth_titan": row = 3; break;
                case "shadow_blade": row = 4; break;
                case "holy_judge": row = 5; break;
                case "thunder_dragoon": row = 6; break;
                case "tide_keeper": row = 7; break;
                case "ancient_wyrm": row = 8; break;
                default: row = 0; break;
            }
            int frame = attack >= 0 ? 12 + Mathf.Min(7, attack) : moving ? 4 + (tick & 7) : ((tick >> 2) & 3);
            if (JrpgHeroes.Available)
            {
                Sprite jrpg = JrpgHeroes.Get((row * 2 + (back ? 1 : 0)) * 20 + frame, 50f, .08f);
                if (jrpg != null) return jrpg;
            }
            return Heroes.Get(row * 20 + frame, 53, .08f);
        }

        internal static Sprite Ember(int tick)
        {
            if (JrpgDragon.Available)
            {
                Sprite jrpg = JrpgDragon.Get(tick & 3, 66f, .06f);
                if (jrpg != null) return jrpg;
            }
            return Dragon.Get(tick & 3, 76, .06f);
        }

        internal static Sprite Command(int id) => Commands.Get(id, 48, .5f);
        internal static Sprite Peak(int index) => Peaks.Get(index & 3, 76, .09f);
        internal static Sprite Mystic(int index) => Mystics.Get(index, 64, index == 9 ? .03f : .5f);
        internal static Sprite Icon(int index) => Icons.Get(index, 32, .5f);
        internal static Sprite Tree(int index) => Grove.Get(index, 56, .06f);

        internal static int Race(string id)
        {
            switch (id)
            {
                case "elf": case "elf_castle": return 1;
                case "druid": case "druid_castle": return 2;
                case "zerg": case "zerg_castle": return 3;
                default: return 0;
            }
        }

        internal static Sprite Actor(int row, int tick, bool moving = false, int attack = -1, bool back = false)
        {
            int frame = attack >= 0 ? 12 + Mathf.Min(7, attack) : moving ? 4 + (tick & 7) : ((tick >> 2) & 3);
            if (JrpgActors.Available && row >= 0 && row < 28)
            {
                float ppu = (row < 24 && row % 6 == 0) ? 56f : 50f;
                Sprite jrpg = JrpgActors.Get((row * 2 + (back ? 1 : 0)) * 20 + frame, ppu, .08f);
                if (jrpg != null) return jrpg;
            }
            return Figures.Get(row * 20 + frame, row < 24 && row % 6 == 0 ? 62 : 53, .08f);
        }

        internal static Sprite Building(string id, int race, int tick)
        {
            switch (id)
            {
                case "town_center": case "human_castle": case "elf_castle": case "druid_castle": case "zerg_castle":
                    return Seats.Get((id == "town_center" ? race : Race(id)) * 4 + (tick & 3), 68, .06f);
                case "guild_market": return Districts.Get(0, 49, .07f);
                case "public_bath": return Districts.Get(1, 49, .07f);
                case "sun_garden": return Districts.Get(2, 49, .07f);
                case "study_hall": return Districts.Get(3, 49, .07f);
                case "house": return Homes.Get(race * 4, 49, .07f);
                case "storage": return Homes.Get(race * 4 + 1, 49, .07f);
                case "human_field": return Homes.Get(2, 49, .07f);
                case "human_pigs": return Homes.Get(3, 49, .07f);
                case "elf_pool": return Homes.Get(6, 49, .07f);
                case "elf_orchard": return Homes.Get(7, 49, .07f);
                case "druid_tree": return Homes.Get(10, 49, .07f);
                case "zerg_nutrient": return Homes.Get(14, 49, .07f);
                default: return null;
            }
        }
    }
}
