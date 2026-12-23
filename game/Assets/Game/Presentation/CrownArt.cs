using UnityEngine;

namespace LivingNation.Presentation
{
    // One shared set of immutable atlas slices. No per-agent textures or animators.
    internal static class CrownArt
    {
        private sealed class Sheet
        {
            private readonly string name;
            private readonly int width, height;
            private readonly Sprite[] frames;
            private Texture2D atlas;
            internal Sheet(string id, int w, int h, int count)
            {
                name = "Crown" + id;
                width = w;
                height = h;
                frames = new Sprite[count];
            }
            internal Sprite Get(int index, float ppu, float foot)
            {
                if (frames[index] != null) return frames[index];
                if (atlas == null) atlas = Resources.Load<Texture2D>(name);
                int cols = atlas.width / width;
                var region = new Rect(index % cols * width, atlas.height - (index / cols + 1) * height, width, height);
                Sprite slice = Sprite.Create(atlas, region, new Vector2(.5f, foot), ppu, 0, SpriteMeshType.FullRect);
                slice.name = name + index;
                frames[index] = slice;
                return slice;
            }
        }

        private static readonly Sheet Heroes = new Sheet("Heroes",48,48,180);
        internal static Sprite Hero(string id,int tick=0,bool moving=false,double cooldown=0)
        {
            int row;
            switch (id)
            {
                case "moon_archer": row=1; break;
                case "storm_sage": row=2; break;
                case "earth_titan": row=3; break;
                case "shadow_blade": row=4; break;
                case "holy_judge": row=5; break;
                case "thunder_dragoon": row=6; break;
                case "tide_keeper": row=7; break;
                case "ancient_wyrm": row=8; break;
                default: row=0; break;
            }
            int frame=moving ? 4+(tick&7) : cooldown>0 ? 12+Mathf.Clamp(7-(int)(cooldown*9),0,7) : ((tick>>2)&3);
            return Heroes.Get(row*20+frame,53,.08f);
        }
        private static readonly Sheet Figures = new Sheet("Figures",48,48,560);
        private static readonly Sheet Dragon = new Sheet("Ember",128,128,4);
        internal static Sprite Ember(int tick) => Dragon.Get(tick & 3,76,.06f);
        private static readonly Sheet Seats = new Sheet("Seats",192,192,16);
        private static readonly Sheet Homes = new Sheet("Homes",96,96,16);
        private static readonly Sheet Grove = new Sheet("Grove",64,80,4);
        private static readonly Sheet Commands = new Sheet("Commands",48,48,16);
        private static readonly Sheet Districts = new Sheet("Districts",96,96,4);
        internal static Sprite Command(int id) => Commands.Get(id,48,.5f);
        private static readonly Sheet Icons = new Sheet("Icons",32,32,12);

        internal static int Race(string id)
        {
            switch(id)
            {
                case "elf": case "elf_castle": return 1;
                case "druid": case "druid_castle": return 2;
                case "zerg": case "zerg_castle": return 3;
                default: return 0;
            }
        }
        internal static Sprite Icon(int index) => Icons.Get(index,32,.5f);
        internal static Sprite Tree(int index) => Grove.Get(index,56,.06f);
        internal static Sprite Actor(int row,int tick,bool moving = false,int attack = -1)
        {
            int frame = attack >= 0 ? 12 + Mathf.Min(7,attack) : moving ? 4 + (tick & 7) : ((tick >> 2) & 3);
            return Figures.Get(row * 20 + frame, row < 24 && row % 6 == 0 ? 62 : 53, .08f);
        }
        internal static Sprite Building(string id,int race,int tick)
        {
            switch (id)
            {
                case "town_center": case "human_castle": case "elf_castle": case "druid_castle": case "zerg_castle":
                    return Seats.Get((id == "town_center" ? race : Race(id))*4 + (tick & 3),68,.06f);
                case "guild_market": return Districts.Get(0,49,.07f);
                case "public_bath": return Districts.Get(1,49,.07f);
                case "sun_garden": return Districts.Get(2,49,.07f);
                case "study_hall": return Districts.Get(3,49,.07f);
                case "house": return Homes.Get(race*4,49,.07f);
                case "storage": return Homes.Get(race*4+1,49,.07f);
                case "human_field": return Homes.Get(2,49,.07f);
                case "human_pigs": return Homes.Get(3,49,.07f);
                case "elf_pool": return Homes.Get(6,49,.07f);
                case "elf_orchard": return Homes.Get(7,49,.07f);
                case "druid_tree": return Homes.Get(10,49,.07f);
                case "zerg_nutrient": return Homes.Get(14,49,.07f);
                default: return null;
            }
        }
    }
}
