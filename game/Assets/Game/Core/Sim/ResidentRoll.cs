using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace LivingNation.Core.Sim
{
    public enum ResidentTrait { Diligent, Warm, Curious, Anxious, Brave, Talkative }

    // A citizen of the player's realm. The Unit owns position and work; this owns who they are.
    // Mood and memory describe the resident only: they never change production or happiness.
    [Serializable] public sealed class Resident
    {
        public int unit, trait, mood, friend, memory;
        public int gathered, built, farmed;   // observed work, in simulated seconds
        public long arrived, left;            // left: 0 while living here
        public string name, fate;
        public ResidentTrait Trait { get { return (ResidentTrait)trait; } }
        public bool Gone { get { return left > 0; } }
    }

    public sealed class ResidentRoll
    {
        private const int DepartedLimit = 24;
        private static readonly string[] Human = { "가온", "나래", "다솔", "마루", "보람", "새벽", "아람", "여울", "이든", "한결", "해솔", "도담", "라온", "미르", "소담", "슬기" };
        private static readonly string[] Elf = { "실비엔", "아엘린", "루메아", "에리온", "티아렐", "네리스", "오르웬", "피리엘", "셀리온", "이스렌", "라엘", "미렐" };
        private static readonly string[] Druid = { "도토리", "이끼", "솔방울", "고사리", "갈대", "버들", "머루", "칡", "다래", "느릅", "참나무", "안개" };
        private static readonly string[] Hive = { "자그", "키르", "오즈", "베크", "스크리", "타르크", "즈릭", "누르", "크세", "브락", "이그", "츠카" };
        private static readonly string[] TraitNames = { "부지런함", "다정함", "호기심 많음", "걱정 많음", "씩씩함", "수다스러움" };
        private readonly List<Resident> all = new List<Resident>();
        private readonly Dictionary<int, Resident> living = new Dictionary<int, Resident>();
        private readonly HashSet<int> present = new HashSet<int>();
        public readonly ReadOnlyCollection<Resident> All;
        public int LivingCount { get { return living.Count; } }

        internal ResidentRoll() { All = all.AsReadOnly(); }

        public Resident Find(int unitId) { Resident r; return living.TryGetValue(unitId, out r) ? r : null; }
        public static string TraitName(ResidentTrait trait) { return TraitNames[(int)trait]; }

        private static uint Mix(int seed, int id)
        {
            uint h = unchecked((uint)seed * 2654435761u ^ (uint)id * 2246822519u);
            h ^= h >> 15; h = unchecked(h * 3266489917u); return h ^ (h >> 13);
        }

        private string FreshName(string race, uint roll)
        {
            string[] pool = race == "elf" ? Elf : race == "druid" ? Druid : race == "zerg" ? Hive : Human;
            for (int round = 1; ; round++)
                for (int i = 0; i < pool.Length; i++)
                {
                    string name = pool[(int)((roll + (uint)i) % (uint)pool.Length)] + (round == 1 ? "" : " " + round + "세");
                    bool taken = false;
                    foreach (var r in all) if (r.name == name) { taken = true; break; }
                    if (!taken) return name;
                }
        }

        // Called once per simulated second.
        internal void Observe(NationState nation, int seed, long tick, double happiness, List<Resident> arrivals, List<Resident> departures)
        {
            present.Clear();
            foreach (var unit in nation.City.Units)
            {
                if (unit.Def.IsLeaderHero) continue;
                present.Add(unit.Id);
                Resident r;
                if (!living.TryGetValue(unit.Id, out r))
                {
                    uint roll = Mix(seed, unit.Id);
                    r = new Resident { unit = unit.Id, name = FreshName(nation.Race.id, roll >> 8), trait = (int)(roll % 6), mood = 60, arrived = tick, fate = "" };
                    if (living.Count > 0)
                    {
                        int pick = (int)((roll >> 4) % (uint)living.Count);
                        foreach (var other in all) if (!other.Gone && pick-- == 0) { r.friend = other.unit; if (other.friend == 0) other.friend = r.unit; break; }
                    }
                    all.Add(r); living.Add(r.unit, r); arrivals.Add(r);
                }
                if (unit.State == UnitState.Building) r.built++;
                else if (unit.State == UnitState.ProductionAssigned) r.farmed++;
                else if (unit.State == UnitState.Gathering || unit.State == UnitState.Returning || unit.State == UnitState.MovingToResource) r.gathered++;
                int target = (int)Math.Round(happiness) + (r.Trait == ResidentTrait.Warm ? 6 : r.Trait == ResidentTrait.Anxious ? -10 : r.Trait == ResidentTrait.Brave ? 3 : 0);
                if (r.friend != 0 && !living.ContainsKey(r.friend)) target -= 8;
                target = Math.Max(0, Math.Min(100, target));
                if (r.mood < target) r.mood++; else if (r.mood > target) r.mood--;
            }
            for (int i = 0; i < all.Count; i++)
            {
                var r = all[i];
                if (r.Gone || present.Contains(r.unit)) continue;
                r.left = Math.Max(1, tick); living.Remove(r.unit); departures.Add(r);
            }
            int gone = 0;
            for (int i = all.Count - 1; i >= 0; i--) if (all[i].Gone && ++gone > DepartedLimit) all.RemoveAt(i);
        }

        internal void Remember(int entry) { foreach (var r in living.Values) r.memory = entry; }

        internal Resident[] Capture()
        {
            var copy = new Resident[all.Count];
            for (int i = 0; i < copy.Length; i++) copy[i] = Copy(all[i]);
            return copy;
        }

        internal void Restore(Resident[] saved, GameSimulation city, long tick)
        {
            if (saved == null || saved.Length > 20000) throw new ArgumentException("Invalid residents.");
            all.Clear(); living.Clear();
            foreach (var s in saved)
            {
                if (s == null || s.unit < 1 || string.IsNullOrEmpty(s.name) || s.name.Length > 64 || s.trait < 0 || s.trait >= TraitNames.Length || s.mood < 0 || s.mood > 100 ||
                    s.friend < 0 || s.memory < 0 || s.gathered < 0 || s.built < 0 || s.farmed < 0 || s.arrived < 0 || s.arrived > tick || s.left < 0 || s.left > Math.Max(1, tick))
                    throw new ArgumentException("Invalid resident.");
                var r = Copy(s); all.Add(r);
                if (r.Gone) continue;
                if (living.ContainsKey(r.unit)) throw new ArgumentException("Duplicate resident.");
                living.Add(r.unit, r);
            }
        }

        private static Resident Copy(Resident r)
        {
            return new Resident { unit = r.unit, trait = r.trait, mood = r.mood, friend = r.friend, memory = r.memory, gathered = r.gathered, built = r.built, farmed = r.farmed, arrived = r.arrived, left = r.left, name = r.name, fate = r.fate ?? "" };
        }
    }
}
