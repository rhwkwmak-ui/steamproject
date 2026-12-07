using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace LivingNation.ZeldaDirector
{
    [Serializable]
    public struct GridCoord : IEquatable<GridCoord>
    {
        public int X;
        public int Y;

        public GridCoord(int x, int y)
        {
            X = x;
            Y = y;
        }

        public bool Equals(GridCoord other)
        {
            return X == other.X && Y == other.Y;
        }

        public override bool Equals(object obj)
        {
            return obj is GridCoord && Equals((GridCoord)obj);
        }

        public override int GetHashCode()
        {
            return (X * 397) ^ Y;
        }

        public int DistanceSquared(GridCoord other)
        {
            int dx = X - other.X;
            int dy = Y - other.Y;
            return dx * dx + dy * dy;
        }

        public int ManhattanDistance(GridCoord other)
        {
            return Math.Abs(X - other.X) + Math.Abs(Y - other.Y);
        }

        public override string ToString()
        {
            return "(" + X + ", " + Y + ")";
        }
    }

    public sealed class DeterministicRng
    {
        public uint State { get; private set; }

        public DeterministicRng(uint seed)
        {
            State = seed == 0u ? 0x6D2B79F5u : seed;
        }

        public uint NextUInt()
        {
            uint x = State;
            x ^= x << 13;
            x ^= x >> 17;
            x ^= x << 5;
            State = x == 0u ? 1u : x;
            return State;
        }

        public int NextInt(int minInclusive, int maxExclusive)
        {
            if (maxExclusive <= minInclusive) return minInclusive;
            uint span = (uint)(maxExclusive - minInclusive);
            return minInclusive + (int)(NextUInt() % span);
        }

        public double NextDouble()
        {
            return (NextUInt() & 0x00FFFFFFu) / (double)0x01000000u;
        }

        public void Restore(uint state)
        {
            if (state == 0u) throw new ArgumentException("RNG state must be non-zero.");
            State = state;
        }
    }

    public struct LedgerCost
    {
        public readonly string ResourceId;
        public readonly int Amount;

        public LedgerCost(string resourceId, int amount)
        {
            if (string.IsNullOrEmpty(resourceId)) throw new ArgumentException("Resource id is required.");
            if (amount < 0) throw new ArgumentException("Cost amount must not be negative.");
            ResourceId = resourceId;
            Amount = amount;
        }
    }

    public interface IResourceLedger
    {
        int Amount(string resourceId);
        int Capacity(string resourceId);
        bool CanAfford(IList<LedgerCost> costs, out string missingResourceId);
        bool TrySpend(IList<LedgerCost> costs, out string missingResourceId);
        int Deposit(string resourceId, int amount);
    }

    public sealed class InMemoryResourceLedger : IResourceLedger
    {
        private readonly Dictionary<string, int> amounts = new Dictionary<string, int>();
        private readonly Dictionary<string, int> capacities = new Dictionary<string, int>();

        public void ConfigureResource(string id, int startAmount, int capacity)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Resource id is required.");
            if (capacity < 0 || startAmount < 0 || startAmount > capacity)
                throw new ArgumentException("Invalid resource bounds for " + id);
            capacities[id] = capacity;
            amounts[id] = startAmount;
        }

        public int Amount(string resourceId)
        {
            int v;
            return resourceId != null && amounts.TryGetValue(resourceId, out v) ? v : 0;
        }

        public int Capacity(string resourceId)
        {
            int v;
            return resourceId != null && capacities.TryGetValue(resourceId, out v) ? v : 0;
        }

        public bool CanAfford(IList<LedgerCost> costs, out string missingResourceId)
        {
            missingResourceId = null;
            if (costs == null) return true;
            for (int i = 0; i < costs.Count; i++)
            {
                LedgerCost c = costs[i];
                if (!amounts.ContainsKey(c.ResourceId) || amounts[c.ResourceId] < c.Amount)
                {
                    missingResourceId = c.ResourceId;
                    return false;
                }
            }
            return true;
        }

        public bool TrySpend(IList<LedgerCost> costs, out string missingResourceId)
        {
            if (!CanAfford(costs, out missingResourceId)) return false;
            if (costs == null) return true;
            for (int i = 0; i < costs.Count; i++)
            {
                if (costs[i].Amount > 0)
                    amounts[costs[i].ResourceId] -= costs[i].Amount;
            }
            return true;
        }

        public int Deposit(string resourceId, int amount)
        {
            if (amount <= 0 || resourceId == null || !amounts.ContainsKey(resourceId)) return 0;
            int space = Math.Max(0, capacities[resourceId] - amounts[resourceId]);
            int accepted = Math.Min(space, amount);
            amounts[resourceId] += accepted;
            return accepted;
        }
    }

    public enum TimeOfDayPhase
    {
        Dawn = 0,
        Day = 1,
        Dusk = 2,
        Night = 3
    }

    public enum WeatherKind
    {
        Clear = 0,
        Rain = 1,
        DryWind = 2,
        Mist = 3,
        ManaTide = 4
    }

    [Flags]
    public enum CellElementFlags
    {
        None = 0,
        Wet = 1,
        Burning = 2,
        Steam = 4,
        Shocked = 8,
        ManaCharged = 16,
        SanctuaryLit = 32
    }

    public enum ElementStimulus
    {
        Fire = 0,
        Water = 1,
        Wind = 2,
        Lightning = 3,
        Mana = 4,
        SanctuaryLight = 5
    }

    public enum TacticalOrderKind
    {
        Idle = 0,
        CaptureZone = 1,
        DefendPost = 2,
        FocusTarget = 3,
        RestAndSupply = 4,
        Retreating = 5
    }

    // User Decision #1 (2026-12-07): Toggleable squad stance (CautiousRetreat <-> HoldToLast, plus ranged TacticalKite).
    public enum RetreatPolicy
    {
        HoldToLast = 0,
        CautiousRetreat = 1,
        TacticalKite = 2
    }

    public enum HeroSkillKind
    {
        RallyBanner = 0,
        TempestSlash = 1,
        RainPrayer = 2,
        ThunderSeal = 3
    }

    public enum LandmarkKind
    {
        AncientRuin = 0,
        SpiritShrine = 1,
        BossLair = 2
    }

    public enum FamineStage
    {
        Abundant = 0,
        Watch = 1,
        Rationing = 2,
        Famine = 3
    }

    public enum MinisterDepartment
    {
        Economy = 0,
        Defense = 1,
        Science = 2,
        Civic = 3
    }

    public enum DirectorEventKind
    {
        WeatherChanged = 0,
        ElementReaction = 1,
        SquadOrderIssued = 2,
        ZoneCaptured = 3,
        SquadAutoRetreated = 4,
        UnitUpgraded = 5,
        UnitResupplied = 6,
        UnitDefeated = 7,
        HeroSkillCast = 8,
        HeroLevelUp = 9,
        LandmarkDiscovered = 10,
        LandmarkCleared = 11,
        BossDefeated = 12,
        HeroRetreated = 13,
        FamineStageChanged = 14,
        BuildingDamagedByNeglect = 15,
        BuildingRepaired = 16,
        MinisterActionExecuted = 17,
        MinisterActionBlocked = 18,
        UnitRecruited = 19,
        ZoneTributeReceived = 20
    }

    [Serializable]
    public struct DirectorEvent
    {
        public long Tick;
        public DirectorEventKind Kind;
        public int EntityId;
        public GridCoord Cell;
        public int Value;
        public string Message;

        public DirectorEvent(long tick, DirectorEventKind kind, int entityId, GridCoord cell, int value, string message)
        {
            Tick = tick;
            Kind = kind;
            EntityId = entityId;
            Cell = cell;
            Value = value;
            Message = message ?? "";
        }
    }

    public sealed class CombatUnitDef
    {
        public readonly string Id;
        public readonly string DisplayName;
        public readonly string RaceId;
        public readonly int MaxHp;
        public readonly int Attack;
        public readonly int Defense;
        public readonly int AttackRangeCells;
        public readonly double MoveSpeed;
        public readonly double MaxRation;
        public readonly double FoodUpkeepPerMinute;
        public readonly int GoldUpkeepPerMinute;
        public readonly int RecruitFoodCost;
        public readonly int RecruitIronCost;
        public readonly int RecruitGoldCost;
        public readonly int UpgradeBaseIron;
        public readonly int UpgradeBaseGold;
        public readonly int MaxTier;

        public CombatUnitDef(string id, string displayName, string raceId, int maxHp, int attack, int defense,
            int attackRangeCells, double moveSpeed, double maxRation, double foodUpkeepPerMinute,
            int goldUpkeepPerMinute, int recruitFoodCost, int recruitIronCost, int recruitGoldCost,
            int upgradeBaseIron, int upgradeBaseGold, int maxTier)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("CombatUnitDef id is required.");
            if (maxHp <= 0 || attack <= 0 || defense < 0 || attackRangeCells < 1)
                throw new ArgumentException("Invalid combat stats for " + id);
            if (!DirectorValidation.IsFinitePositive(moveSpeed) || !DirectorValidation.IsFinitePositive(maxRation))
                throw new ArgumentException("MoveSpeed and MaxRation must be positive for " + id);
            if (foodUpkeepPerMinute < 0 || double.IsNaN(foodUpkeepPerMinute) || double.IsInfinity(foodUpkeepPerMinute))
                throw new ArgumentException("Invalid food upkeep for " + id);
            if (goldUpkeepPerMinute < 0 || recruitFoodCost < 0 || recruitIronCost < 0 || recruitGoldCost < 0 ||
                upgradeBaseIron < 0 || upgradeBaseGold < 0 || maxTier < 1 || maxTier > 5)
                throw new ArgumentException("Invalid upgrade/upkeep/recruit bounds for " + id);

            Id = id;
            DisplayName = string.IsNullOrEmpty(displayName) ? id : displayName;
            RaceId = raceId ?? "human";
            MaxHp = maxHp;
            Attack = attack;
            Defense = defense;
            AttackRangeCells = attackRangeCells;
            MoveSpeed = moveSpeed;
            MaxRation = maxRation;
            FoodUpkeepPerMinute = foodUpkeepPerMinute;
            GoldUpkeepPerMinute = goldUpkeepPerMinute;
            RecruitFoodCost = recruitFoodCost;
            RecruitIronCost = recruitIronCost;
            RecruitGoldCost = recruitGoldCost;
            UpgradeBaseIron = upgradeBaseIron;
            UpgradeBaseGold = upgradeBaseGold;
            MaxTier = maxTier;
        }
    }

    public sealed class HeroRelicDef
    {
        public readonly string Id;
        public readonly string DisplayName;
        public readonly int BonusAttack;
        public readonly int BonusDefense;
        public readonly int AuraMoraleBonus;
        public readonly double ManaRegenBonus;

        public HeroRelicDef(string id, string displayName, int bonusAttack, int bonusDefense, int auraMoraleBonus, double manaRegenBonus)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Relic id is required.");
            if (bonusAttack < 0 || bonusDefense < 0 || auraMoraleBonus < 0 || manaRegenBonus < 0 || double.IsNaN(manaRegenBonus))
                throw new ArgumentException("Invalid relic bonuses for " + id);
            Id = id;
            DisplayName = string.IsNullOrEmpty(displayName) ? id : displayName;
            BonusAttack = bonusAttack;
            BonusDefense = bonusDefense;
            AuraMoraleBonus = auraMoraleBonus;
            ManaRegenBonus = manaRegenBonus;
        }
    }

    public sealed class LandmarkDef
    {
        public readonly string Id;
        public readonly string DisplayName;
        public readonly LandmarkKind Kind;
        public readonly int GuardianMaxHp;
        public readonly int GuardianAttack;
        public readonly ElementStimulus Weakness;
        public readonly int GoldReward;
        public readonly int IronReward;
        public readonly string RelicRewardId;

        public LandmarkDef(string id, string displayName, LandmarkKind kind, int guardianMaxHp, int guardianAttack,
            ElementStimulus weakness, int goldReward, int ironReward, string relicRewardId)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("Landmark id is required.");
            if (kind == LandmarkKind.BossLair && (guardianMaxHp <= 0 || guardianAttack <= 0))
                throw new ArgumentException("BossLair requires positive guardian stats: " + id);
            if (goldReward < 0 || ironReward < 0)
                throw new ArgumentException("Rewards must not be negative: " + id);
            Id = id;
            DisplayName = string.IsNullOrEmpty(displayName) ? id : displayName;
            Kind = kind;
            GuardianMaxHp = Math.Max(0, guardianMaxHp);
            GuardianAttack = Math.Max(0, guardianAttack);
            Weakness = weakness;
            GoldReward = goldReward;
            IronReward = ironReward;
            RelicRewardId = string.IsNullOrEmpty(relicRewardId) ? null : relicRewardId;
        }
    }

    public sealed class DirectorRules
    {
        public readonly double WeatherMinSeconds;
        public readonly double WeatherMaxSeconds;
        public readonly int MaxShockChainCells;
        public readonly double CaptureSecondsRequired;
        public readonly double UpkeepIntervalSeconds;
        public readonly double MinisterIntervalSeconds;
        public readonly int FoodWatchThreshold;
        public readonly int RepairWoodCost;
        public readonly int BaseResearchGoldCost;

        public readonly ReadOnlyCollection<CombatUnitDef> CombatUnits;
        public readonly ReadOnlyCollection<HeroRelicDef> Relics;
        public readonly ReadOnlyCollection<LandmarkDef> Landmarks;

        private readonly Dictionary<string, CombatUnitDef> unitById = new Dictionary<string, CombatUnitDef>();
        private readonly Dictionary<string, CombatUnitDef> unitByRace = new Dictionary<string, CombatUnitDef>();
        private readonly Dictionary<string, HeroRelicDef> relicById = new Dictionary<string, HeroRelicDef>();
        private readonly Dictionary<string, LandmarkDef> landmarkById = new Dictionary<string, LandmarkDef>();

        public DirectorRules(
            double weatherMinSeconds,
            double weatherMaxSeconds,
            int maxShockChainCells,
            double captureSecondsRequired,
            double upkeepIntervalSeconds,
            double ministerIntervalSeconds,
            int foodWatchThreshold,
            int repairWoodCost,
            int baseResearchGoldCost,
            IEnumerable<CombatUnitDef> combatUnits,
            IEnumerable<HeroRelicDef> relics,
            IEnumerable<LandmarkDef> landmarks)
        {
            if (!DirectorValidation.IsFinitePositive(weatherMinSeconds) || weatherMaxSeconds < weatherMinSeconds)
                throw new ArgumentException("Invalid weather duration bounds.");
            if (maxShockChainCells < 1 || maxShockChainCells > 64)
                throw new ArgumentException("Invalid shock chain cap.");
            if (!DirectorValidation.IsFinitePositive(captureSecondsRequired) ||
                !DirectorValidation.IsFinitePositive(upkeepIntervalSeconds) ||
                !DirectorValidation.IsFinitePositive(ministerIntervalSeconds))
                throw new ArgumentException("Intervals must be positive.");
            if (foodWatchThreshold < 1 || repairWoodCost < 1 || baseResearchGoldCost < 1)
                throw new ArgumentException("Thresholds and costs must be positive.");

            WeatherMinSeconds = weatherMinSeconds;
            WeatherMaxSeconds = weatherMaxSeconds;
            MaxShockChainCells = maxShockChainCells;
            CaptureSecondsRequired = captureSecondsRequired;
            UpkeepIntervalSeconds = upkeepIntervalSeconds;
            MinisterIntervalSeconds = ministerIntervalSeconds;
            FoodWatchThreshold = foodWatchThreshold;
            RepairWoodCost = repairWoodCost;
            BaseResearchGoldCost = baseResearchGoldCost;

            var uList = new List<CombatUnitDef>();
            if (combatUnits != null)
            {
                foreach (CombatUnitDef u in combatUnits)
                {
                    if (u == null || unitById.ContainsKey(u.Id)) throw new ArgumentException("Invalid or duplicate CombatUnitDef.");
                    unitById.Add(u.Id, u);
                    if (!unitByRace.ContainsKey(u.RaceId)) unitByRace.Add(u.RaceId, u);
                    uList.Add(u);
                }
            }
            if (uList.Count == 0) throw new ArgumentException("At least one CombatUnitDef is required.");
            CombatUnits = uList.AsReadOnly();

            var rList = new List<HeroRelicDef>();
            if (relics != null)
            {
                foreach (HeroRelicDef r in relics)
                {
                    if (r == null || relicById.ContainsKey(r.Id)) throw new ArgumentException("Invalid or duplicate HeroRelicDef.");
                    relicById.Add(r.Id, r);
                    rList.Add(r);
                }
            }
            Relics = rList.AsReadOnly();

            var lList = new List<LandmarkDef>();
            if (landmarks != null)
            {
                foreach (LandmarkDef l in landmarks)
                {
                    if (l == null || landmarkById.ContainsKey(l.Id)) throw new ArgumentException("Invalid or duplicate LandmarkDef.");
                    if (l.RelicRewardId != null && !relicById.ContainsKey(l.RelicRewardId))
                        throw new ArgumentException("Landmark references unknown relic: " + l.RelicRewardId);
                    landmarkById.Add(l.Id, l);
                    lList.Add(l);
                }
            }
            Landmarks = lList.AsReadOnly();
        }

        public CombatUnitDef FindCombatUnit(string id)
        {
            CombatUnitDef v;
            return id != null && unitById.TryGetValue(id, out v) ? v : null;
        }

        public CombatUnitDef FindCombatUnitForRace(string raceId)
        {
            CombatUnitDef v;
            if (raceId != null && unitByRace.TryGetValue(raceId, out v)) return v;
            return CombatUnits[0];
        }

        public HeroRelicDef FindRelic(string id)
        {
            HeroRelicDef v;
            return id != null && relicById.TryGetValue(id, out v) ? v : null;
        }

        public LandmarkDef FindLandmark(string id)
        {
            LandmarkDef v;
            return id != null && landmarkById.TryGetValue(id, out v) ? v : null;
        }

        // User Decision #4: Provisional race ID "zerg" ("저그" 가칭) preserved.
        public static DirectorRules CreateDefaultExperimental()
        {
            var units = new CombatUnitDef[]
            {
                new CombatUnitDef("human_footman", "왕국 보병", "human", 125, 17, 5, 1, 2.4, 30.0, 2.0, 1, 15, 10, 25, 15, 40, 3),
                new CombatUnitDef("elf_ranger", "정령 궁수", "elf", 95, 21, 3, 4, 2.8, 24.0, 1.5, 2, 12, 8, 35, 12, 50, 3),
                new CombatUnitDef("druid_guardian", "숲의 수호수", "druid", 155, 18, 6, 1, 2.6, 35.0, 2.5, 1, 18, 8, 20, 14, 35, 3),
                new CombatUnitDef("zerg_stalker", "군체 추적체", "zerg", 100, 19, 2, 2, 3.2, 25.0, 2.0, 0, 14, 6, 15, 10, 30, 3),
                new CombatUnitDef("raider_hostile", "야생 약탈병", "neutral", 85, 12, 2, 1, 2.2, 40.0, 0.0, 0, 0, 0, 0, 10, 20, 3)
            };

            var relics = new HeroRelicDef[]
            {
                new HeroRelicDef("relic_sunblade", "홍련의 성검", 14, 4, 10, 0.5),
                new HeroRelicDef("relic_stormharp", "청풍의 하프", 8, 3, 15, 1.8),
                new HeroRelicDef("relic_worldseed", "세계수의 씨앗", 6, 8, 12, 1.2)
            };

            var landmarks = new LandmarkDef[]
            {
                new LandmarkDef("ruin_ancient_forge", "고대 대장간 유적", LandmarkKind.AncientRuin, 0, 0, ElementStimulus.Mana, 85, 35, null),
                new LandmarkDef("shrine_wind_crest", "바람마루 정령 성소", LandmarkKind.SpiritShrine, 0, 0, ElementStimulus.Wind, 40, 0, "relic_stormharp"),
                new LandmarkDef("boss_ember_dragon", "화염 드래곤의 제단", LandmarkKind.BossLair, 360, 20, ElementStimulus.Water, 240, 60, "relic_sunblade")
            };

            return new DirectorRules(
                45.0,
                90.0,
                16,
                6.0,
                10.0,
                8.0,
                40,
                8,
                80,
                units,
                relics,
                landmarks);
        }
    }

    internal static class DirectorValidation
    {
        internal static bool IsFinite(double v)
        {
            return !double.IsNaN(v) && !double.IsInfinity(v);
        }

        internal static bool IsFiniteNonNegative(double v)
        {
            return !double.IsNaN(v) && !double.IsInfinity(v) && v >= 0.0;
        }

        internal static bool IsFinitePositive(double v)
        {
            return !double.IsNaN(v) && !double.IsInfinity(v) && v > 0.0;
        }
    }
}
