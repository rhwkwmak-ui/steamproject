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
        ZoneTributeReceived = 20,
        UnitSpecialized = 21,
        RaceTechUnlocked = 22,
        CombatWaveSpawned = 23,
        CombatZoneUpdated = 24,
        SpawnerConstructed = 25,
        HeroSummoned = 26,
        HeroFused = 27,
        TribulationStarted = 28,
        TribulationCleared = 29,
        TerritoryExpanded = 30,
        WarFrontOpened = 31,
        WarFrontClosed = 32,
        CampaignVictory = 33,
        MilestoneCompleted = 34,
        BoonOffered = 35,
        BoonSelected = 36,
        DiplomaticIncidentArrived = 37,
        DiplomaticIncidentResolved = 38,
        TribulationLost = 39
    }

    public enum CombatUnitRole
    {
        Melee = 0,
        Ranged = 1,
        Elite = 2
    }

    public enum CombatUnitTrait
    {
        None = 0,
        ShieldWall = 1,
        ArmorPiercingBolt = 2,
        GunpowderVolley = 3,
        ArcaneParry = 4,
        WindstriderShot = 5,
        StarlightArc = 6,
        VerdantRegen = 7,
        EntanglingThorns = 8,
        PackCharge = 9,
        FrenzyLeech = 10,
        CorrosiveSpines = 11,
        ChitinCarapace = 12
    }

    public enum CombatSpecialization
    {
        None = 0,
        BulwarkArmor = 1,
        DeadeyeWeapons = 2,
        SwiftVanguard = 3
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
        public readonly CombatUnitRole Role;
        public readonly CombatUnitTrait Trait;
        public readonly string TraitTitle;
        public readonly string TraitDescription;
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
        public readonly int RecruitWoodCost;
        public readonly int RecruitGoldCost;
        public readonly int UpgradeBaseIron;
        public readonly int UpgradeBaseWood;
        public readonly int UpgradeBaseStone;
        public readonly int UpgradeBaseFood;
        public readonly int UpgradeBaseGold;
        public readonly int MaxTier;

        public CombatUnitDef(string id, string displayName, string raceId, int maxHp, int attack, int defense,
            int attackRangeCells, double moveSpeed, double maxRation, double foodUpkeepPerMinute,
            int goldUpkeepPerMinute, int recruitFoodCost, int recruitIronCost, int recruitGoldCost,
            int upgradeBaseIron, int upgradeBaseGold, int maxTier)
            : this(
                id,
                displayName,
                raceId,
                attackRangeCells >= 2 ? CombatUnitRole.Ranged : CombatUnitRole.Melee,
                CombatUnitTrait.None,
                "기본 전술",
                "표준 제식 훈련을 받은 정규 병력",
                maxHp,
                attack,
                defense,
                attackRangeCells,
                moveSpeed,
                maxRation,
                foodUpkeepPerMinute,
                goldUpkeepPerMinute,
                recruitFoodCost,
                recruitIronCost,
                0,
                recruitGoldCost,
                upgradeBaseIron,
                0,
                0,
                0,
                upgradeBaseGold,
                maxTier)
        {
        }

        public CombatUnitDef(
            string id,
            string displayName,
            string raceId,
            CombatUnitRole role,
            CombatUnitTrait trait,
            string traitTitle,
            string traitDescription,
            int maxHp,
            int attack,
            int defense,
            int attackRangeCells,
            double moveSpeed,
            double maxRation,
            double foodUpkeepPerMinute,
            int goldUpkeepPerMinute,
            int recruitFoodCost,
            int recruitIronCost,
            int recruitWoodCost,
            int recruitGoldCost,
            int upgradeBaseIron,
            int upgradeBaseWood,
            int upgradeBaseStone,
            int upgradeBaseFood,
            int upgradeBaseGold,
            int maxTier)
        {
            if (string.IsNullOrEmpty(id)) throw new ArgumentException("CombatUnitDef id is required.");
            if (maxHp <= 0 || attack <= 0 || defense < 0 || attackRangeCells < 1)
                throw new ArgumentException("Invalid combat stats for " + id);
            if (!DirectorValidation.IsFinitePositive(moveSpeed) || !DirectorValidation.IsFinitePositive(maxRation))
                throw new ArgumentException("MoveSpeed and MaxRation must be positive for " + id);
            if (foodUpkeepPerMinute < 0 || double.IsNaN(foodUpkeepPerMinute) || double.IsInfinity(foodUpkeepPerMinute))
                throw new ArgumentException("Invalid food upkeep for " + id);
            if (goldUpkeepPerMinute < 0 || recruitFoodCost < 0 || recruitIronCost < 0 || recruitWoodCost < 0 || recruitGoldCost < 0 ||
                upgradeBaseIron < 0 || upgradeBaseWood < 0 || upgradeBaseStone < 0 || upgradeBaseFood < 0 || upgradeBaseGold < 0 ||
                maxTier < 1 || maxTier > 5)
                throw new ArgumentException("Invalid upgrade/upkeep/recruit bounds for " + id);

            Id = id;
            DisplayName = string.IsNullOrEmpty(displayName) ? id : displayName;
            RaceId = raceId ?? "human";
            Role = role;
            Trait = trait;
            TraitTitle = string.IsNullOrEmpty(traitTitle) ? "기본 전술" : traitTitle;
            TraitDescription = string.IsNullOrEmpty(traitDescription) ? "" : traitDescription;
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
            RecruitWoodCost = recruitWoodCost;
            RecruitGoldCost = recruitGoldCost;
            UpgradeBaseIron = upgradeBaseIron;
            UpgradeBaseWood = upgradeBaseWood;
            UpgradeBaseStone = upgradeBaseStone;
            UpgradeBaseFood = upgradeBaseFood;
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
            CombatUnitDef byMelee = FindCombatUnitByRole(raceId, CombatUnitRole.Melee);
            if (byMelee != null) return byMelee;
            CombatUnitDef v;
            if (raceId != null && unitByRace.TryGetValue(raceId, out v)) return v;
            return CombatUnits[0];
        }

        public CombatUnitDef FindCombatUnitByRole(string raceId, CombatUnitRole role)
        {
            if (string.IsNullOrEmpty(raceId)) return CombatUnits[0];
            for (int i = 0; i < CombatUnits.Count; i++)
            {
                CombatUnitDef u = CombatUnits[i];
                if (u.RaceId == raceId && u.Role == role) return u;
            }
            CombatUnitDef fallback;
            return unitByRace.TryGetValue(raceId, out fallback) ? fallback : CombatUnits[0];
        }

        public void GetCombatUnitsForRace(string raceId, List<CombatUnitDef> into)
        {
            if (into == null) return;
            into.Clear();
            if (string.IsNullOrEmpty(raceId)) return;
            for (int i = 0; i < CombatUnits.Count; i++)
            {
                if (CombatUnits[i].RaceId == raceId)
                    into.Add(CombatUnits[i]);
            }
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

        // User Decision #4 & R07: 4 races ("human", "elf", "druid", provisional "zerg") x 3 distinct roles (Melee / Ranged / Elite).
        public static DirectorRules CreateDefaultExperimental()
        {
            var units = new CombatUnitDef[]
            {
                // ---- HUMAN (인간: 방진 보병 + 철갑 석궁 + 화약 화승총 정예) ----
                new CombatUnitDef(
                    "human_footman", "왕국 보병", "human",
                    CombatUnitRole.Melee, CombatUnitTrait.ShieldWall,
                    "방진 결속", "2칸 내 아군과 동반 시 방어 +3 및 원거리 피격 -20%",
                    130, 17, 5, 1, 2.4, 30.0, 2.0, 1,
                    15, 10, 0, 25,
                    14, 0, 4, 0, 38, 5),
                new CombatUnitDef(
                    "human_crossbow", "석궁 사수", "human",
                    CombatUnitRole.Ranged, CombatUnitTrait.ArmorPiercingBolt,
                    "철갑 볼트", "중장갑 적의 방어력 50% 관통 사격",
                    95, 21, 3, 4, 2.3, 26.0, 1.8, 1,
                    14, 8, 8, 30,
                    11, 8, 0, 0, 42, 5),
                new CombatUnitDef(
                    "human_elite", "왕립 화승총병", "human",
                    CombatUnitRole.Elite, CombatUnitTrait.GunpowderVolley,
                    "화약 제압사격", "명중 시 적 사기 -4 제압 및 근접 전열 상대 +25% 화력",
                    108, 29, 4, 5, 2.2, 30.0, 2.0, 2,
                    18, 18, 6, 45,
                    16, 6, 4, 0, 48, 5),

                // ---- ELF (엘프: 은빛 검방패 근접 + 바람 장궁 원거리 + 별빛 비전 정예) ----
                new CombatUnitDef(
                    "elf_warden", "은빛 파수병", "elf",
                    CombatUnitRole.Melee, CombatUnitTrait.ArcaneParry,
                    "비전 회피", "근접 피격 피해 -20% 흘리기 및 마나·성역 지형 공격속도 +20%",
                    118, 18, 5, 1, 2.7, 26.0, 1.4, 1,
                    10, 10, 0, 30,
                    12, 4, 4, 0, 44, 5),
                new CombatUnitDef(
                    "elf_ranger", "정령 궁수", "elf",
                    CombatUnitRole.Ranged, CombatUnitTrait.WindstriderShot,
                    "바람살 사격", "기후 명중 저하 면역 · 이동 +10% · 근접 접근 시 자동 반보 사격",
                    95, 21, 3, 4, 2.9, 24.0, 1.5, 2,
                    12, 8, 8, 35,
                    10, 8, 0, 0, 48, 5),
                new CombatUnitDef(
                    "elf_elite", "별빛 술사", "elf",
                    CombatUnitRole.Elite, CombatUnitTrait.StarlightArc,
                    "성운 공명", "적 방어력 60% 무시 비전 타격 · 젖은/감전 지형 적 +30% 피해",
                    88, 34, 3, 6, 2.5, 24.0, 1.2, 3,
                    14, 12, 8, 65,
                    12, 8, 6, 0, 58, 5),

                // ---- DRUID (드루이드: 재생 고목 수호병 + 구속 가시 투척수 + 대원거리 달늑대 기병) ----
                new CombatUnitDef(
                    "druid_guardian", "숲의 수호수", "druid",
                    CombatUnitRole.Melee, CombatUnitTrait.VerdantRegen,
                    "대지의 재생", "비·젖은 지형·진지 방어 중 초당 체력 자동 재생",
                    160, 18, 6, 1, 2.5, 35.0, 2.4, 1,
                    18, 8, 6, 20,
                    12, 8, 6, 4, 34, 5),
                new CombatUnitDef(
                    "druid_thornweaver", "가시덩굴 투척수", "druid",
                    CombatUnitRole.Ranged, CombatUnitTrait.EntanglingThorns,
                    "뿌리 올가미", "명중 시 2.5초간 적 이동 속도 30% 둔화 저지",
                    104, 19, 3, 4, 2.6, 30.0, 2.0, 1,
                    15, 5, 10, 24,
                    8, 10, 0, 4, 36, 5),
                new CombatUnitDef(
                    "druid_elite", "달늑대 기수", "druid",
                    CombatUnitRole.Elite, CombatUnitTrait.PackCharge,
                    "맹수 돌격", "쾌속 기동 기병 · 원거리 병종 타격 시 +35% 추격 피해",
                    142, 24, 4, 1, 4.3, 45.0, 2.2, 1,
                    24, 10, 8, 32,
                    14, 8, 0, 8, 42, 5),

                // ---- ZERG 가칭 (저그: 흡혈 근접 갈퀴충 + 부식 원거리 추적체 + 중장갑 갑각 파쇄체) ----
                new CombatUnitDef(
                    "zerg_ravager", "군체 갈퀴충", "zerg",
                    CombatUnitRole.Melee, CombatUnitTrait.FrenzyLeech,
                    "포식 광란", "근접 타격 피해량의 25%만큼 자신의 체력 즉시 흡수 회복",
                    116, 20, 3, 1, 3.3, 28.0, 2.2, 0,
                    16, 5, 0, 14,
                    8, 0, 4, 10, 28, 5),
                new CombatUnitDef(
                    "zerg_stalker", "군체 추적체", "zerg",
                    CombatUnitRole.Ranged, CombatUnitTrait.CorrosiveSpines,
                    "산성 부식", "원거리 가시 명중 시 3초간 적 방어력 -3 부식 약화",
                    98, 19, 2, 3, 3.1, 25.0, 2.0, 0,
                    14, 6, 0, 16,
                    9, 0, 4, 10, 30, 5),
                new CombatUnitDef(
                    "zerg_elite", "갑각 파쇄체", "zerg",
                    CombatUnitRole.Elite, CombatUnitTrait.ChitinCarapace,
                    "경화 키틴질", "모든 피격 피해 고정 -3 경감 · 근접 전열 상대 +25% 분쇄 피해",
                    190, 26, 8, 1, 2.5, 24.0, 3.5, 1,
                    24, 12, 0, 26,
                    14, 0, 8, 12, 36, 5),

                // ---- HOSTILE FRONTIER RAIDERS ----
                new CombatUnitDef(
                    "raider_hostile", "야생 약탈병", "neutral",
                    CombatUnitRole.Melee, CombatUnitTrait.None,
                    "약탈 습격", "변경 요충지를 점거한 호전적 무장 약탈자",
                    85, 12, 2, 1, 2.2, 40.0, 0.0, 0,
                    0, 0, 0, 0,
                    10, 0, 0, 0, 20, 3),
                new CombatUnitDef(
                    "raider_bowman", "약탈 석궁병", "neutral",
                    CombatUnitRole.Ranged, CombatUnitTrait.None,
                    "매복 사격", "봉화대 고지에서 원거리 화살을 퍼붓는 약탈 사수",
                    72, 13, 1, 3, 2.3, 40.0, 0.0, 0,
                    0, 0, 0, 0,
                    10, 4, 0, 0, 20, 3)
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
