using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using LivingNation.Core;
using LivingNation.Core.Sim;

namespace LivingNation.ZeldaDirector
{
    public struct CombatUnitStatusCard
    {
        public int UnitId;
        public string DefId;
        public string DisplayName;
        public int FactionIndex;
        public CombatUnitRole Role;
        public CombatUnitTrait Trait;
        public string TraitTitle;
        public string TraitDescription;
        public CombatSpecialization Specialization;
        public int Tier;
        public int MaxTier;
        public int Hp;
        public int MaxHp;
        public double FieldRation;
        public double MaxRation;
        public double MoveSpeed;
        public double FoodUpkeepPerMinute;
        public int GoldUpkeepPerMinute;
        public int Attack;
        public int Defense;
        public int AttackRangeCells;
        public int Morale;
        public TacticalOrderKind Order;
        public bool DirectOrder;
        public RetreatPolicy Policy;
        public bool CanUpgrade;
        public int NextUpgradeIronCost;
        public int NextUpgradeWoodCost;
        public int NextUpgradeStoneCost;
        public int NextUpgradeFoodCost;
        public int NextUpgradeGoldCost;
        public string NextUpgradeCostSummary;
        public string ActiveEffectsSummary;
    }

    public sealed class CombatUnit
    {
        public readonly int Id;
        public readonly int FactionIndex;
        public readonly CombatUnitDef Def;

        public double X { get; internal set; }
        public double Y { get; internal set; }
        public double PreviousX { get; internal set; }
        public double PreviousY { get; internal set; }
        public int Tier { get; internal set; }
        public CombatSpecialization Specialization { get; internal set; }
        public int Hp { get; internal set; }
        public double FieldRation { get; internal set; }
        public int Morale { get; internal set; }
        public TacticalOrderKind Order { get; internal set; }
        public GridCoord OrderCell { get; internal set; }
        public int OrderRadius { get; internal set; }
        public int FocusTargetId { get; internal set; }
        internal bool MinisterSupply;
        public bool DirectOrder { get; internal set; }
        public GridCoord HomeBaseCell { get; internal set; }
        public RetreatPolicy Policy { get; internal set; }
        public int LastTargetId { get; internal set; }
        public double LastShotCooldownMark { get; internal set; }
        internal int EntangledTicks;
        internal int CorrodedTicks;
        internal bool ShieldWallActive;
        public double AttackCooldown { get; internal set; }
        internal double BurnDamageAccumulator;
        internal int RouteVersion = -1;
        internal GridCoord RouteStart, RouteGoal, NextCell;
        internal bool HasRoute;
        internal double DoctrineAttackMult = 1.0;
        internal int DoctrineDefenseBonus = 0;
        internal double DoctrineMaxHpMult = 1.0;
        internal double DoctrineMoveSpeedMult = 1.0;
        internal double PassiveRegenAccum;

        internal CombatUnit(int id, int factionIndex, CombatUnitDef def, GridCoord spawn, GridCoord homeBase, RetreatPolicy policy)
        {
            Id = id;
            FactionIndex = factionIndex;
            Def = def;
            X = PreviousX = spawn.X + 0.5;
            Y = PreviousY = spawn.Y + 0.5;
            Tier = 1;
            Specialization = CombatSpecialization.None;
            Hp = def.MaxHp;
            FieldRation = def.MaxRation;
            Morale = 80;
            Order = TacticalOrderKind.Idle;
            OrderCell = spawn;
            OrderRadius = 4;
            HomeBaseCell = homeBase;
            Policy = policy;
        }

        // Dug in: the player posted this soldier here by hand and it is standing on that post.
        public bool HoldsPost
        {
            get { return DirectOrder && Order == TacticalOrderKind.DefendPost && Cell.DistanceSquared(OrderCell) <= 2; }
        }

        public GridCoord Cell
        {
            get { return new GridCoord((int)Math.Floor(X), (int)Math.Floor(Y)); }
        }

        public int EffectiveMaxHp
        {
            get
            {
                int stdTiers = Math.Min(2, Tier - 1);
                int overTiers = Math.Max(0, Tier - 3);
                int specBonus = Specialization == CombatSpecialization.BulwarkArmor ? (Tier >= 4 ? 65 : 45) : 0;
                int baseHp = Def.MaxHp + stdTiers * 25 + overTiers * 35 + specBonus;
                return Math.Max(1, (int)Math.Round(baseHp * DoctrineMaxHpMult));
            }
        }

        public double EffectiveMaxRation
        {
            get
            {
                int stdTiers = Math.Min(2, Tier - 1);
                int overTiers = Math.Max(0, Tier - 3);
                double specBonus = Specialization == CombatSpecialization.SwiftVanguard ? (Tier >= 4 ? 28.0 : 18.0) : 0.0;
                return Def.MaxRation + stdTiers * 8.0 + overTiers * 10.0 + specBonus;
            }
        }

        public int EffectiveAttackRangeCells
        {
            get
            {
                int bonus = (Specialization == CombatSpecialization.DeadeyeWeapons && Def.AttackRangeCells >= 2) ? 1 : 0;
                return Def.AttackRangeCells + bonus;
            }
        }

        public double EffectiveMoveSpeed
        {
            get
            {
                double speed = Def.MoveSpeed * DoctrineMoveSpeedMult;
                if (Def.Trait == CombatUnitTrait.WindstriderShot) speed *= 1.10;
                if (Specialization == CombatSpecialization.SwiftVanguard) speed += (Tier >= 4 ? 0.90 : 0.65);
                if (EntangledTicks > 0) speed *= 0.70;
                return speed;
            }
        }

        public double EffectiveRationBurnMultiplier
        {
            get { return Specialization == CombatSpecialization.SwiftVanguard ? 0.65 : 1.0; }
        }

        internal bool Trained;
        public int EffectiveAttack
        {
            get
            {
                double moraleFactor = Morale >= 75 ? 1.10 : (Morale < 30 ? 0.80 : 1.0);
                double rationFactor = FieldRation <= 0.001 ? 0.72 : 1.0;
                int stdTiers = Math.Min(2, Tier - 1);
                int overTiers = Math.Max(0, Tier - 3);
                int specBonus = Specialization == CombatSpecialization.DeadeyeWeapons ? (Tier >= 4 ? 11 : 7) : 0;
                int raw = Def.Attack + stdTiers * 5 + overTiers * 7 + specBonus;
                return Math.Max(1, (int)Math.Round(raw * moraleFactor * rationFactor * DoctrineAttackMult * (Trained ? 1.20 : 1.0)));
            }
        }

        public int EffectiveDefense
        {
            get
            {
                int stdTiers = Math.Min(2, Tier - 1);
                int overTiers = Math.Max(0, Tier - 3);
                int postBonus = Order == TacticalOrderKind.DefendPost ? 3 : 0;
                int traitBonus = (Def.Trait == CombatUnitTrait.ShieldWall && ShieldWallActive) ? 3 : 0;
                int specBonus = Specialization == CombatSpecialization.BulwarkArmor ? (Tier >= 4 ? 6 : 4) : 0;
                int shredPenalty = CorrodedTicks > 0 ? 3 : 0;
                return Math.Max(0, Def.Defense + stdTiers * 2 + overTiers * 3 + postBonus + traitBonus + specBonus + DoctrineDefenseBonus - shredPenalty);
            }
        }
    }

    public sealed class CaptureZoneState
    {
        public readonly int Id;
        public readonly string Name;
        public readonly GridCoord Center;
        public readonly int Radius;
        public int OwnerFaction { get; internal set; }
        public int ContestingFaction { get; internal set; }
        public double ControlProgress { get; internal set; }

        internal CaptureZoneState(int id, string name, GridCoord center, int radius, int initialOwner)
        {
            Id = id;
            Name = string.IsNullOrEmpty(name) ? ("거점 #" + id) : name;
            Center = center;
            Radius = Math.Max(1, radius);
            OwnerFaction = initialOwner;
            ContestingFaction = -1;
            ControlProgress = initialOwner >= 0 ? 100.0 : 0.0;
        }
    }

    [Serializable]
    public sealed class CombatUnitSnapshot
    {
        public int Id;
        public int Faction;
        public string DefId;
        public double X;
        public double Y;
        public double PreviousX;
        public double PreviousY;
        public int Tier;
        public int Hp;
        public double Ration;
        public int Morale;
        public int Order;
        public GridCoord OrderCell;
        public int OrderRadius;
        public int FocusTargetId;
        public bool MinisterSupply;
        public bool DirectOrder;
        public GridCoord HomeBase;
        public int Policy;
        public int Specialization;
        public int EntangledTicks;
        public int CorrodedTicks;
        public double Cooldown;
        public double BurnAccumulator;
    }

    [Serializable]
    public sealed class CaptureZoneSnapshot
    {
        public int Id;
        public string Name;
        public GridCoord Center;
        public int Radius;
        public int OwnerFaction;
        public int ContestingFaction;
        public double ControlProgress;
    }

    [Serializable]
    public sealed class TacticalSnapshot
    {
        public int NextUnitId;
        public int DefaultPlayerPolicy;
        public double UpkeepTimer;
        public CombatUnitSnapshot[] Units;
        public CaptureZoneSnapshot[] Zones;
    }

    public sealed class TacticalCommandSystem
    {
        private readonly DirectorRules rules;
        private readonly WorldChemistrySystem chemistry;
        internal int MapWidth { get { return chemistry.Width; } }
        internal int MapHeight { get { return chemistry.Height; } }
        private readonly List<CombatUnit> units = new List<CombatUnit>();
        private int trainedFaction = -1;
        internal void SetTrainingBonus(int faction, bool enabled)
        {
            trainedFaction = enabled ? faction : -1;
            foreach (var unit in units) unit.Trained = unit.FactionIndex == trainedFaction;
        }
        private readonly Dictionary<int, CombatUnit> unitById = new Dictionary<int, CombatUnit>();
        private readonly List<CaptureZoneState> zones = new List<CaptureZoneState>();
        private readonly List<int> deadIds = new List<int>();
        private int nextUnitId = 1;
        private double upkeepTimer;
        private GridMap navigationMap;
        private Pathfinder paths;
        private readonly List<Cell> pathScratch = new List<Cell>();
        private readonly Cell[] routeGoal = new Cell[1];
        internal KingdomProgressionSystem Progression;
        internal string PlayerRaceId = "human";

        public void BoostFactionMoraleAndHealth(int factionIndex, int moraleDelta, bool healToFull)
        {
            for (int i = 0; i < units.Count; i++)
            {
                CombatUnit u = units[i];
                if (u.FactionIndex != factionIndex || u.Hp <= 0) continue;
                u.Morale = Math.Max(10, Math.Min(100, u.Morale + moraleDelta));
                if (healToFull) u.Hp = u.EffectiveMaxHp;
            }
        }

        // Restore() clamps health before the doctrine bonus is known, and the first tick then grants the
        // bonus as fresh health. Re-apply both here so a wounded soldier loads exactly as wounded as saved.
        internal void ResumeDoctrine(int faction, string raceId, KingdomProgressionSystem progression, TacticalSnapshot save)
        {
            foreach (CombatUnitSnapshot s in save.Units)
            {
                CombatUnit u = FindUnit(s.Id);
                if (u == null || u.FactionIndex != faction) continue;
                u.DoctrineAttackMult = progression.UnitAttackMultiplier(raceId, u.Def.Role);
                u.DoctrineDefenseBonus = progression.UnitDefenseBonus(raceId);
                u.DoctrineMaxHpMult = progression.UnitMaxHpMultiplier(raceId);
                u.DoctrineMoveSpeedMult = progression.UnitMoveSpeedMultiplier(raceId);
                u.Hp = Math.Min(s.Hp, u.EffectiveMaxHp);
            }
        }

        internal void UseCityNavigation(GridMap map, Pathfinder pathfinder)
        {
            navigationMap = map;
            paths = pathfinder;
            foreach (CombatUnit unit in units) unit.RouteVersion = -1;
        }

        internal bool CanReach(GridCoord start, GridCoord goal)
        {
            if (navigationMap == null) return true;
            Cell from = new Cell(start.X, start.Y);
            Cell to = new Cell(goal.X, goal.Y);
            return navigationMap.IsPassable(to) && (!navigationMap.IsPassable(from) ||
                navigationMap.RegionOf(from) == navigationMap.RegionOf(to));
        }

        internal GridCoord FindNearestPassableCell(GridCoord preferred, GridCoord reference)
        {
            int px = Math.Max(0, Math.Min(chemistry.Width - 1, preferred.X));
            int py = Math.Max(0, Math.Min(chemistry.Height - 1, preferred.Y));
            GridCoord clamped = new GridCoord(px, py);
            if (navigationMap == null) return clamped;

            int targetRegion = 0;
            for (int r = 0; r <= 5 && targetRegion == 0; r++)
            {
                for (int dy = -r; dy <= r && targetRegion == 0; dy++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        Cell rc = new Cell(reference.X + dx, reference.Y + dy);
                        if (navigationMap.IsPassable(rc))
                        {
                            targetRegion = navigationMap.RegionOf(rc);
                            if (targetRegion != 0) break;
                        }
                    }
                }
            }

            int maxRadius = Math.Max(chemistry.Width, chemistry.Height);
            GridCoord firstPassable = clamped;
            bool hasPassable = false;
            for (int r = 0; r < maxRadius; r++)
            {
                for (int dy = -r; dy <= r; dy++)
                {
                    for (int dx = -r; dx <= r; dx++)
                    {
                        if (Math.Abs(dx) != r && Math.Abs(dy) != r) continue;
                        int cx = px + dx;
                        int cy = py + dy;
                        if (cx < 0 || cy < 0 || cx >= chemistry.Width || cy >= chemistry.Height) continue;
                        Cell c = new Cell(cx, cy);
                        if (!navigationMap.IsPassable(c)) continue;
                        if (!hasPassable) { firstPassable = new GridCoord(cx, cy); hasPassable = true; }
                        if (targetRegion == 0 || navigationMap.RegionOf(c) == targetRegion)
                            return new GridCoord(cx, cy);
                    }
                }
            }
            return firstPassable;
        }

        public RetreatPolicy DefaultPlayerPolicy { get; private set; }
        public readonly ReadOnlyCollection<CombatUnit> Units;
        public readonly ReadOnlyCollection<CaptureZoneState> Zones;

        public TacticalCommandSystem(DirectorRules rules, WorldChemistrySystem chemistry)
        {
            if (rules == null) throw new ArgumentNullException("rules");
            if (chemistry == null) throw new ArgumentNullException("chemistry");
            this.rules = rules;
            this.chemistry = chemistry;
            DefaultPlayerPolicy = RetreatPolicy.CautiousRetreat;
            Units = units.AsReadOnly();
            Zones = zones.AsReadOnly();
        }

        public static string OrderLabel(TacticalOrderKind order)
        {
            switch (order)
            {
                case TacticalOrderKind.CaptureZone: return "구역 점령 (어택땅)";
                case TacticalOrderKind.DefendPost: return "진지 방어";
                case TacticalOrderKind.FocusTarget: return "표적 집중 공격";
                case TacticalOrderKind.RestAndSupply: return "휴식 · 보급 정비";
                case TacticalOrderKind.Retreating: return "자율 본성 후퇴";
                default: return "경계 대기";
            }
        }

        public static string PolicyLabel(RetreatPolicy policy)
        {
            switch (policy)
            {
                case RetreatPolicy.HoldToLast: return "결사항전";
                case RetreatPolicy.TacticalKite: return "거리유지";
                default: return "신중 후퇴";
            }
        }

        public static string RoleLabel(CombatUnitRole role)
        {
            switch (role)
            {
                case CombatUnitRole.Ranged: return "원거리 화력";
                case CombatUnitRole.Elite: return "종족 정예";
                default: return "근거리 전열";
            }
        }

        public static string SpecializationLabel(CombatSpecialization spec)
        {
            switch (spec)
            {
                case CombatSpecialization.BulwarkArmor: return "중장갑 방벽 개조";
                case CombatSpecialization.DeadeyeWeapons: return "화력·관통 개조";
                case CombatSpecialization.SwiftVanguard: return "기동·군량 개조";
                default: return "기본 편제";
            }
        }

        public static string SpecializationShortLabel(CombatSpecialization spec)
        {
            switch (spec)
            {
                case CombatSpecialization.BulwarkArmor: return "방벽";
                case CombatSpecialization.DeadeyeWeapons: return "화력";
                case CombatSpecialization.SwiftVanguard: return "기동";
                default: return "";
            }
        }

        public static void BuildSpecializationCosts(CombatSpecialization spec, List<LedgerCost> into)
        {
            if (into == null) return;
            into.Clear();
            switch (spec)
            {
                case CombatSpecialization.BulwarkArmor:
                    into.Add(new LedgerCost("iron", 18));
                    into.Add(new LedgerCost("stone", 10));
                    into.Add(new LedgerCost("gold", 35));
                    break;
                case CombatSpecialization.DeadeyeWeapons:
                    into.Add(new LedgerCost("iron", 16));
                    into.Add(new LedgerCost("wood", 14));
                    into.Add(new LedgerCost("gold", 40));
                    break;
                case CombatSpecialization.SwiftVanguard:
                    into.Add(new LedgerCost("food", 22));
                    into.Add(new LedgerCost("wood", 12));
                    into.Add(new LedgerCost("gold", 30));
                    break;
            }
        }

        public static string FormatCostList(IList<LedgerCost> costs)
        {
            if (costs == null || costs.Count == 0) return "무료";
            var parts = new List<string>(costs.Count);
            for (int i = 0; i < costs.Count; i++)
            {
                if (costs[i].Amount <= 0) continue;
                parts.Add(KoreanResourceName(costs[i].ResourceId) + " " + costs[i].Amount);
            }
            return parts.Count > 0 ? string.Join("·", parts.ToArray()) : "무료";
        }

        private static string KoreanResourceName(string id)
        {
            switch (id)
            {
                case "food": return "식량";
                case "iron": return "철";
                case "wood": return "목재";
                case "stone": return "석재";
                case "gold": return "금";
                default: return id;
            }
        }

        public static void BuildNextTierUpgradeCosts(CombatUnit u, List<LedgerCost> into,
            out int iron, out int wood, out int stone, out int food, out int gold)
        {
            iron = wood = stone = food = gold = 0;
            if (into != null) into.Clear();
            if (u == null || u.Tier >= u.Def.MaxTier) return;

            int t = u.Tier;
            bool overcharge = t >= 3; // Tier 3->4 and 4->5 pour extra national surplus!
            iron = u.Def.UpgradeBaseIron * t;
            gold = u.Def.UpgradeBaseGold * t;
            wood = u.Def.UpgradeBaseWood * t;
            food = u.Def.UpgradeBaseFood * t;
            stone = t >= 2 ? u.Def.UpgradeBaseStone * (t - 1) : 0;

            if (overcharge)
            {
                int step = t - 2; // 1 for Tier 3->4, 2 for Tier 4->5
                if (u.Def.Role == CombatUnitRole.Ranged) wood += 8 * step;
                else if (u.Def.RaceId == "zerg") food += 12 * step;
                else stone += 8 * step;
            }

            if (into != null)
            {
                if (iron > 0) into.Add(new LedgerCost("iron", iron));
                if (wood > 0) into.Add(new LedgerCost("wood", wood));
                if (stone > 0) into.Add(new LedgerCost("stone", stone));
                if (food > 0) into.Add(new LedgerCost("food", food));
                if (gold > 0) into.Add(new LedgerCost("gold", gold));
            }
        }

        public CombatUnit FindUnit(int id)
        {
            CombatUnit u;
            return unitById.TryGetValue(id, out u) ? u : null;
        }

        public CaptureZoneState AddCaptureZone(string name, GridCoord center, int radius, int initialOwner)
        {
            if (!chemistry.InBounds(center)) throw new ArgumentException("Capture zone out of bounds.");
            var z = new CaptureZoneState(zones.Count + 1, name, center, radius, initialOwner);
            zones.Add(z);
            return z;
        }

        public CombatUnit SpawnCombatUnit(int factionIndex, string defId, GridCoord spawn, GridCoord homeBase)
        {
            CombatUnitDef def = rules.FindCombatUnit(defId);
            if (def == null) throw new ArgumentException("Unknown CombatUnitDef: " + defId);
            if (!chemistry.InBounds(spawn) || !chemistry.InBounds(homeBase))
                throw new ArgumentException("Spawn or homeBase out of bounds.");
            RetreatPolicy policy = factionIndex >= 0 ? DefaultPlayerPolicy : RetreatPolicy.HoldToLast;
            var u = new CombatUnit(nextUnitId++, factionIndex, def, spawn, homeBase, policy);
            u.Trained = u.FactionIndex == trainedFaction;
            units.Add(u);
            unitById.Add(u.Id, u);
            return u;
        }

        internal bool RemoveUnit(int id)
        {
            CombatUnit u;
            if (!unitById.TryGetValue(id, out u)) return false;
            unitById.Remove(id);
            units.Remove(u);
            return true;
        }

        public bool RecruitPlayerCombatUnit(
            int factionIndex,
            string raceId,
            GridCoord spawn,
            GridCoord homeBase,
            IResourceLedger ledger,
            List<DirectorEvent> events,
            long tick,
            out CombatUnit recruited,
            out string message,
            bool specialist = false)
        {
            return RecruitPlayerCombatUnitByRole(
                factionIndex,
                raceId,
                specialist ? CombatUnitRole.Elite : CombatUnitRole.Melee,
                spawn,
                homeBase,
                ledger,
                events,
                tick,
                out recruited,
                out message);
        }

        public bool RecruitPlayerCombatUnitByRole(
            int factionIndex,
            string raceId,
            CombatUnitRole role,
            GridCoord spawn,
            GridCoord homeBase,
            IResourceLedger ledger,
            List<DirectorEvent> events,
            long tick,
            out CombatUnit recruited,
            out string message)
        {
            recruited = null;
            if (ledger == null) throw new ArgumentNullException("ledger");
            CombatUnitDef def = role == CombatUnitRole.Elite
                ? rules.FindCombatUnit(raceId + "_elite")
                : rules.FindCombatUnitByRole(raceId, role);
            if (def == null) { message = "소집할 병종이 없습니다."; return false; }

            var costs = new List<LedgerCost>(4);
            if (def.RecruitFoodCost > 0) costs.Add(new LedgerCost("food", def.RecruitFoodCost));
            if (def.RecruitIronCost > 0) costs.Add(new LedgerCost("iron", def.RecruitIronCost));
            if (def.RecruitWoodCost > 0) costs.Add(new LedgerCost("wood", def.RecruitWoodCost));
            if (def.RecruitGoldCost > 0) costs.Add(new LedgerCost("gold", def.RecruitGoldCost));

            string missing;
            if (!ledger.TrySpend(costs, out missing))
            {
                message = def.DisplayName + " 소집 자원 부족 (" + KoreanResourceName(missing) + ") · 필요 " + FormatCostList(costs);
                return false;
            }

            recruited = new CombatUnit(nextUnitId++, factionIndex, def, spawn, homeBase, DefaultPlayerPolicy);
            recruited.Trained = recruited.FactionIndex == trainedFaction;
            units.Add(recruited);
            unitById.Add(recruited.Id, recruited);
            message = "[" + RoleLabel(def.Role) + "] " + def.DisplayName + " #" + recruited.Id + " 소집 완료 · 특성: " + def.TraitTitle;
            if (events != null)
                events.Add(new DirectorEvent(tick, DirectorEventKind.UnitRecruited, recruited.Id, spawn, 1, message));
            return true;
        }

        // User Decision #1: Toggle faction default stance AND optionally apply to existing player soldiers.
        public RetreatPolicy ToggleDefaultPlayerStance(int playerFactionIndex, bool applyToAllOwned)
        {
            DefaultPlayerPolicy = DefaultPlayerPolicy == RetreatPolicy.CautiousRetreat
                ? RetreatPolicy.HoldToLast
                : RetreatPolicy.CautiousRetreat;
            if (applyToAllOwned)
            {
                for (int i = 0; i < units.Count; i++)
                {
                    if (units[i].FactionIndex == playerFactionIndex)
                        units[i].Policy = DefaultPlayerPolicy;
                }
            }
            return DefaultPlayerPolicy;
        }

        // User Decision #1: Toggle stance on an individual combat unit card.
        public bool SetDirectControl(int factionIndex, int unitId, bool direct)
        {
            CombatUnit unit = FindUnit(unitId);
            if (unit == null || unit.Hp <= 0 || unit.FactionIndex != factionIndex) return false;
            unit.DirectOrder = direct;
            return true;
        }

        public bool ToggleUnitStance(int unitId, out RetreatPolicy updated)
        {
            CombatUnit u = FindUnit(unitId);
            if (u == null)
            {
                updated = DefaultPlayerPolicy;
                return false;
            }
            u.Policy = u.Policy == RetreatPolicy.CautiousRetreat
                ? RetreatPolicy.HoldToLast
                : RetreatPolicy.CautiousRetreat;
            updated = u.Policy;
            return true;
        }

        public void CollectFactionUnitIds(int factionIndex, List<int> into)
        {
            if (into == null) return;
            into.Clear();
            for (int i = 0; i < units.Count; i++)
            {
                if (units[i].FactionIndex == factionIndex && units[i].Hp > 0)
                    into.Add(units[i].Id);
            }
        }

        public int IssueCaptureZone(int factionIndex, IList<int> unitIds, GridCoord zoneCenter, int radius, List<DirectorEvent> events, long tick, bool delegated = false)
        {
            if (!chemistry.InBounds(zoneCenter)) return 0;
            int accepted = ApplyOrder(factionIndex, unitIds, TacticalOrderKind.CaptureZone, zoneCenter, Math.Max(2, radius), 0, delegated);
            if (accepted > 0 && events != null)
            {
                events.Add(new DirectorEvent(tick, DirectorEventKind.SquadOrderIssued, 0, zoneCenter, accepted,
                    "전술 명령: 구역 점령(어택땅) · " + accepted + "기 출동"));
            }
            return accepted;
        }

        public int IssueDefendPost(int factionIndex, IList<int> unitIds, GridCoord postCenter, int leashRadius, List<DirectorEvent> events, long tick, bool delegated = false)
        {
            if (!chemistry.InBounds(postCenter)) return 0;
            int accepted = ApplyOrder(factionIndex, unitIds, TacticalOrderKind.DefendPost, postCenter, Math.Max(2, leashRadius), 0, delegated);
            if (accepted > 0 && events != null)
            {
                events.Add(new DirectorEvent(tick, DirectorEventKind.SquadOrderIssued, 0, postCenter, accepted,
                    "전술 명령: 진지 방어 · " + accepted + "기 배치"));
            }
            return accepted;
        }

        public int IssueFocusTarget(int factionIndex, IList<int> unitIds, int targetEnemyId, List<DirectorEvent> events, long tick)
        {
            CombatUnit target = FindUnit(targetEnemyId);
            if (target == null || target.FactionIndex == factionIndex) return 0;
            int accepted = ApplyOrder(factionIndex, unitIds, TacticalOrderKind.FocusTarget, target.Cell, 6, targetEnemyId);
            if (accepted > 0 && events != null)
            {
                events.Add(new DirectorEvent(tick, DirectorEventKind.SquadOrderIssued, targetEnemyId, target.Cell, accepted,
                    "전술 명령: 핵심 표적 집중 타격 · " + accepted + "기"));
            }
            return accepted;
        }

        public int IssueRestAndSupply(int factionIndex, IList<int> unitIds, GridCoord supplyPoint, List<DirectorEvent> events, long tick)
        {
            if (!chemistry.InBounds(supplyPoint)) return 0;
            int accepted = ApplyOrder(factionIndex, unitIds, TacticalOrderKind.RestAndSupply, supplyPoint, 2, 0);
            if (accepted > 0 && events != null)
            {
                events.Add(new DirectorEvent(tick, DirectorEventKind.SquadOrderIssued, 0, supplyPoint, accepted,
                    "전술 명령: 휴식 및 휴대 식량 재보급 · " + accepted + "기"));
            }
            return accepted;
        }

        public int SetRetreatPolicy(int factionIndex, IList<int> unitIds, RetreatPolicy policy)
        {
            if (unitIds == null) return 0;
            int count = 0;
            for (int i = 0; i < unitIds.Count; i++)
            {
                CombatUnit u = FindUnit(unitIds[i]);
                if (u == null || u.FactionIndex != factionIndex) continue;
                u.Policy = policy;
                count++;
            }
            return count;
        }

        private int ApplyOrder(int factionIndex, IList<int> unitIds, TacticalOrderKind kind, GridCoord cell, int radius, int targetId, bool delegated = false)
        {
            if (unitIds == null) return 0;
            int accepted = 0;
            for (int i = 0; i < unitIds.Count; i++)
            {
                CombatUnit u = FindUnit(unitIds[i]);
                if (u == null || u.FactionIndex != factionIndex || u.Hp <= 0) continue;
                if (!CanReach(u.Cell, cell) && !(kind == TacticalOrderKind.FocusTarget &&
                    u.Cell.DistanceSquared(cell) <= u.EffectiveAttackRangeCells * u.EffectiveAttackRangeCells)) continue;
                u.Order = kind;
                u.DirectOrder = !delegated;
                u.MinisterSupply = false;
                u.OrderCell = cell;
                u.OrderRadius = radius;
                u.FocusTargetId = targetId;
                accepted++;
            }
            return accepted;
        }

        public bool TryInspectUnit(int unitId, out CombatUnitStatusCard card)
        {
            CombatUnit u = FindUnit(unitId);
            if (u == null)
            {
                card = default(CombatUnitStatusCard);
                return false;
            }
            bool canUpgrade = u.Tier < u.Def.MaxTier;
            int ironCost, woodCost, stoneCost, foodCost, goldCost;
            var costList = new List<LedgerCost>(5);
            BuildNextTierUpgradeCosts(u, costList, out ironCost, out woodCost, out stoneCost, out foodCost, out goldCost);

            var activeEffects = new List<string>(3);
            if (u.ShieldWallActive && u.Def.Trait == CombatUnitTrait.ShieldWall) activeEffects.Add("방진 결속 발동(+방어3)");
            if (u.EntangledTicks > 0) activeEffects.Add("뿌리 구속(이동-30%)");
            if (u.CorrodedTicks > 0) activeEffects.Add("산성 부식(방어-3)");

            card = new CombatUnitStatusCard
            {
                UnitId = u.Id,
                DefId = u.Def.Id,
                DisplayName = u.Def.DisplayName,
                FactionIndex = u.FactionIndex,
                Role = u.Def.Role,
                Trait = u.Def.Trait,
                TraitTitle = u.Def.TraitTitle,
                TraitDescription = u.Def.TraitDescription,
                Specialization = u.Specialization,
                Tier = u.Tier,
                MaxTier = u.Def.MaxTier,
                Hp = u.Hp,
                MaxHp = u.EffectiveMaxHp,
                FieldRation = u.FieldRation,
                MaxRation = u.EffectiveMaxRation,
                MoveSpeed = u.EffectiveMoveSpeed,
                FoodUpkeepPerMinute = u.Def.FoodUpkeepPerMinute * u.EffectiveRationBurnMultiplier,
                GoldUpkeepPerMinute = u.Def.GoldUpkeepPerMinute,
                Attack = u.EffectiveAttack,
                Defense = u.EffectiveDefense,
                AttackRangeCells = u.EffectiveAttackRangeCells,
                Morale = u.Morale,
                Order = u.Order,
                DirectOrder = u.DirectOrder,
                Policy = u.Policy,
                CanUpgrade = canUpgrade,
                NextUpgradeIronCost = ironCost,
                NextUpgradeWoodCost = woodCost,
                NextUpgradeStoneCost = stoneCost,
                NextUpgradeFoodCost = foodCost,
                NextUpgradeGoldCost = goldCost,
                NextUpgradeCostSummary = canUpgrade ? FormatCostList(costList) : "",
                ActiveEffectsSummary = activeEffects.Count > 0 ? string.Join(" · ", activeEffects.ToArray()) : ""
            };
            return true;
        }

        public bool UpgradeUnit(int unitId, IResourceLedger ledger, List<DirectorEvent> events, long tick, out string message)
        {
            if (ledger == null) throw new ArgumentNullException("ledger");
            CombatUnit u = FindUnit(unitId);
            if (u == null) { message = "대상 전투 유닛을 찾을 수 없습니다."; return false; }
            if (u.Tier >= u.Def.MaxTier) { message = "이미 최고 한계돌파 등급(★" + u.Tier + ")입니다."; return false; }

            int ironCost, woodCost, stoneCost, foodCost, goldCost;
            var costs = new List<LedgerCost>(5);
            BuildNextTierUpgradeCosts(u, costs, out ironCost, out woodCost, out stoneCost, out foodCost, out goldCost);

            string missing;
            if (!ledger.TrySpend(costs, out missing))
            {
                message = "강화 자원 부족 (" + KoreanResourceName(missing) + ") · 필요 " + FormatCostList(costs);
                return false;
            }

            int prevMaxHp = u.EffectiveMaxHp;
            u.Tier++;
            int hpDelta = Math.Max(30, u.EffectiveMaxHp - prevMaxHp);
            u.Hp = Math.Min(u.EffectiveMaxHp, u.Hp + hpDelta);
            u.FieldRation = Math.Min(u.EffectiveMaxRation, u.FieldRation + 10.0);
            u.Morale = Math.Min(100, u.Morale + 10);
            string tag = u.Tier >= 4 ? "한계돌파 강화" : "장비 강화";
            message = u.Def.DisplayName + " #" + u.Id + " " + tag + " 완료 (★" + u.Tier + ")";
            if (events != null)
                events.Add(new DirectorEvent(tick, DirectorEventKind.UnitUpgraded, u.Id, u.Cell, u.Tier, message));
            return true;
        }

        public bool SpecializeUnit(int unitId, CombatSpecialization spec, IResourceLedger ledger, List<DirectorEvent> events, long tick, out string message)
        {
            if (ledger == null) throw new ArgumentNullException("ledger");
            if (spec == CombatSpecialization.None || !Enum.IsDefined(typeof(CombatSpecialization), spec))
            {
                message = "유효한 특화 개조 항목을 선택하세요.";
                return false;
            }
            CombatUnit u = FindUnit(unitId);
            if (u == null) { message = "대상 전투 유닛을 찾을 수 없습니다."; return false; }
            if (u.Specialization == spec)
            {
                message = "이미 [" + SpecializationLabel(spec) + "] 편제가 적용되어 있습니다.";
                return false;
            }

            var costs = new List<LedgerCost>(3);
            BuildSpecializationCosts(spec, costs);
            string missing;
            if (!ledger.TrySpend(costs, out missing))
            {
                message = SpecializationLabel(spec) + " 자원 부족 (" + KoreanResourceName(missing) + ") · 필요 " + FormatCostList(costs);
                return false;
            }

            int oldMaxHp = u.EffectiveMaxHp;
            double oldMaxRation = u.EffectiveMaxRation;
            u.Specialization = spec;
            int hpGain = Math.Max(0, u.EffectiveMaxHp - oldMaxHp);
            double rationGain = Math.Max(0.0, u.EffectiveMaxRation - oldMaxRation);
            u.Hp = Math.Min(u.EffectiveMaxHp, Math.Max(1, u.Hp + hpGain));
            u.FieldRation = Math.Min(u.EffectiveMaxRation, u.FieldRation + rationGain);
            u.Morale = Math.Min(100, u.Morale + 12);

            message = u.Def.DisplayName + " #" + u.Id + " [" + SpecializationLabel(spec) + "] 완료!";
            if (events != null)
                events.Add(new DirectorEvent(tick, DirectorEventKind.UnitSpecialized, u.Id, u.Cell, (int)spec, message));
            return true;
        }

        public void BoostFriendlyMoraleNear(int factionIndex, GridCoord center, int radius, int moraleDelta, int healHp)
        {
            int rSq = radius * radius;
            for (int i = 0; i < units.Count; i++)
            {
                CombatUnit u = units[i];
                if (u.FactionIndex != factionIndex || u.Hp <= 0) continue;
                if (u.Cell.DistanceSquared(center) > rSq) continue;
                u.Morale = Math.Min(100, u.Morale + moraleDelta);
                if (healHp > 0) u.Hp = Math.Min(u.EffectiveMaxHp, u.Hp + healHp);
            }
        }

        public int DamageHostilesNear(int friendlyFaction, GridCoord center, int radius, int rawDamage, List<DirectorEvent> events, long tick)
        {
            int hits = 0;
            int rSq = radius * radius;
            for (int i = 0; i < units.Count; i++)
            {
                CombatUnit u = units[i];
                if (u.FactionIndex == friendlyFaction || u.Hp <= 0) continue;
                if (u.Cell.DistanceSquared(center) > rSq) continue;
                int dealt = Math.Max(1, rawDamage - u.EffectiveDefense / 2);
                u.Hp = Math.Max(0, u.Hp - dealt);
                hits++;
                if (u.Hp == 0 && events != null)
                {
                    events.Add(new DirectorEvent(tick, DirectorEventKind.UnitDefeated, u.Id, u.Cell, dealt,
                        u.Def.DisplayName + " 격파"));
                }
            }
            CleanupDefeated();
            return hits;
        }

        public void Update(double dt, int playerFactionIndex, IResourceLedger playerLedger, List<DirectorEvent> events, long tick, MinisterPolicy defensePolicy = null)
        {
            if (dt <= 0.0) return;

            upkeepTimer += dt;
            bool payUpkeep = false;
            if (upkeepTimer >= rules.UpkeepIntervalSeconds)
            {
                upkeepTimer -= rules.UpkeepIntervalSeconds;
                payUpkeep = true;
            }

            // Refresh formation traits (Human ShieldWall) before combat resolution.
            for (int i = 0; i < units.Count; i++)
            {
                CombatUnit u = units[i];
                if (u.Hp <= 0 || u.Def.Trait != CombatUnitTrait.ShieldWall)
                {
                    u.ShieldWallActive = false;
                    continue;
                }
                bool allyNear = false;
                for (int j = 0; j < units.Count; j++)
                {
                    if (i == j || units[j].Hp <= 0 || units[j].FactionIndex != u.FactionIndex) continue;
                    if (u.Cell.DistanceSquared(units[j].Cell) <= 4) { allyNear = true; break; }
                }
                u.ShieldWallActive = allyNear;
            }

            for (int i = 0; i < units.Count; i++)
            {
                CombatUnit u = units[i];
                u.PreviousX = u.X;
                u.PreviousY = u.Y;
                if (u.Hp <= 0) continue;

                // Refresh racial doctrine, apex tech, and relic boon multipliers for player forces.
                if (Progression != null && u.FactionIndex == playerFactionIndex)
                {
                    int prevMax = u.EffectiveMaxHp;
                    u.DoctrineAttackMult = Progression.UnitAttackMultiplier(PlayerRaceId, u.Def.Role);
                    u.DoctrineDefenseBonus = Progression.UnitDefenseBonus(PlayerRaceId);
                    u.DoctrineMaxHpMult = Progression.UnitMaxHpMultiplier(PlayerRaceId);
                    u.DoctrineMoveSpeedMult = Progression.UnitMoveSpeedMultiplier(PlayerRaceId);
                    int nextMax = u.EffectiveMaxHp;
                    if (nextMax > prevMax) u.Hp = Math.Min(nextMax, u.Hp + (nextMax - prevMax));
                    double regenRate = Progression.PassiveUnitRegenPerSecond + (PlayerRaceId == "druid" ? Progression.RacialApexTier * 1.2 : 0.0);
                    if (regenRate > 0.0 && u.Hp < nextMax)
                    {
                        u.PassiveRegenAccum += regenRate * dt;
                        int gain = (int)u.PassiveRegenAccum;
                        if (gain > 0)
                        {
                            u.PassiveRegenAccum -= gain;
                            u.Hp = Math.Min(nextMax, u.Hp + gain);
                        }
                    }
                }
                else
                {
                    u.DoctrineAttackMult = 1.0;
                    u.DoctrineDefenseBonus = 0;
                    u.DoctrineMaxHpMult = 1.0;
                    u.DoctrineMoveSpeedMult = 1.0;
                }

                if (u.AttackCooldown > 0.0) u.AttackCooldown = Math.Max(0.0, u.AttackCooldown - dt);
                if (u.EntangledTicks > 0) u.EntangledTicks--;
                if (u.CorrodedTicks > 0) u.CorrodedTicks--;
                if (u.Specialization == CombatSpecialization.BulwarkArmor && u.Morale < 55) u.Morale = 55;

                double rationBurn = (u.Def.FoodUpkeepPerMinute * u.EffectiveRationBurnMultiplier / 60.0) * dt;
                u.FieldRation = Math.Max(0.0, u.FieldRation - rationBurn);
                if (u.FieldRation <= 0.001 && payUpkeep)
                {
                    int floor = u.Specialization == CombatSpecialization.BulwarkArmor ? 55 : 10;
                    u.Morale = Math.Max(floor, u.Morale - 4);
                }

                // Druid VerdantRegen trait: natural regeneration on Wet tiles, Rain, or DefendPost!
                if (u.Def.Trait == CombatUnitTrait.VerdantRegen && u.Hp < u.EffectiveMaxHp && tick % 10 == 0)
                {
                    bool wet = (chemistry.FlagsAt(u.Cell) & CellElementFlags.Wet) != 0 || chemistry.CurrentWeather == WeatherKind.Rain;
                    if (wet || u.Order == TacticalOrderKind.DefendPost)
                        u.Hp = Math.Min(u.EffectiveMaxHp, u.Hp + (wet ? 4 : 2));
                }

                if (payUpkeep && u.FactionIndex == playerFactionIndex && playerLedger != null && u.Def.GoldUpkeepPerMinute > 0)
                {
                    int goldDue = UpkeepGold(u);
                    string missing;
                    if (!playerLedger.TrySpend(new LedgerCost[] { new LedgerCost("gold", goldDue) }, out missing))
                    {
                        u.Morale = Math.Max(15, u.Morale - 5);
                    }
                }

                ApplyChemistryOnUnit(u, dt, payUpkeep);
                if (u.Hp <= 0)
                {
                    if (events != null)
                        events.Add(new DirectorEvent(tick, DirectorEventKind.UnitDefeated, u.Id, u.Cell, 0, u.Def.DisplayName + " 전사"));
                    continue;
                }

                if (u.Policy == RetreatPolicy.CautiousRetreat &&
                    u.Order != TacticalOrderKind.Retreating &&
                    u.Order != TacticalOrderKind.RestAndSupply &&
                    u.Hp * 4 <= u.EffectiveMaxHp)
                {
                    u.Order = TacticalOrderKind.Retreating;
                    u.OrderCell = u.HomeBaseCell;
                    if (events != null)
                    {
                        events.Add(new DirectorEvent(tick, DirectorEventKind.SquadAutoRetreated, u.Id, u.Cell, u.Hp,
                            u.Def.DisplayName + " #" + u.Id + " 중상으로 본성 자율 후퇴"));
                    }
                }

                ExecuteAutonomousOrder(u, dt, playerFactionIndex, playerLedger, events, tick, defensePolicy);
            }

            CleanupDefeated(playerFactionIndex);
            UpdateCaptureZones(dt, playerFactionIndex, playerLedger, payUpkeep, events, tick);
        }

        private void ApplyChemistryOnUnit(CombatUnit u, double dt, bool periodicPulse)
        {
            CellElementFlags f = chemistry.FlagsAt(u.Cell);
            if ((f & CellElementFlags.Burning) != 0)
            {
                u.BurnDamageAccumulator += 4.5 * dt;
                int burnDmg = (int)u.BurnDamageAccumulator;
                if (burnDmg > 0)
                {
                    u.BurnDamageAccumulator -= burnDmg;
                    u.Hp = Math.Max(0, u.Hp - burnDmg);
                }
            }
            if (periodicPulse && (f & CellElementFlags.Shocked) != 0)
            {
                u.Hp = Math.Max(0, u.Hp - 8);
                u.AttackCooldown = Math.Max(u.AttackCooldown, 0.8);
            }
            if (periodicPulse && (f & CellElementFlags.SanctuaryLit) != 0)
            {
                u.Morale = Math.Min(100, u.Morale + 3);
            }
        }

        private void ExecuteAutonomousOrder(CombatUnit u, double dt, int playerFactionIndex, IResourceLedger playerLedger, List<DirectorEvent> events, long tick, MinisterPolicy defensePolicy)
        {
            if (u.Order == TacticalOrderKind.Retreating)
            {
                if (MoveTowards(u, u.HomeBaseCell, dt))
                {
                    u.Order = TacticalOrderKind.RestAndSupply;
                    u.OrderCell = u.HomeBaseCell;
                }
                return;
            }

            if (u.Order == TacticalOrderKind.RestAndSupply)
            {
                if (!MoveTowards(u, u.OrderCell, dt)) return;

                bool lit = (chemistry.FlagsAt(u.Cell) & CellElementFlags.SanctuaryLit) != 0;
                int healRate = lit ? 8 : 5;
                if (u.Hp < u.EffectiveMaxHp && tick % 10 == 0)
                {
                    u.Hp = Math.Min(u.EffectiveMaxHp, u.Hp + healRate);
                }
                u.Morale = Math.Min(100, u.Morale + 1);

                double deficit = u.EffectiveMaxRation - u.FieldRation;
                if (deficit >= 5.0)
                {
                    if (u.FactionIndex == playerFactionIndex && playerLedger != null)
                    {
                        int foodNeeded = Math.Max(1, (int)Math.Ceiling(deficit / 5.0));
                        if (u.MinisterSupply && (defensePolicy == null || !defensePolicy.Enabled)) return;
                        int floor = u.MinisterSupply ? defensePolicy.FoodReserveFloor : 0;
                        int foodDrawn = Math.Min(foodNeeded, playerLedger.Amount("food") - floor);
                        if (foodDrawn <= 0) return;
                        string missing;
                        if (playerLedger.TrySpend(new LedgerCost[] { new LedgerCost("food", foodDrawn) }, out missing))
                        {
                            u.FieldRation = Math.Min(u.EffectiveMaxRation, u.FieldRation + foodDrawn * 5.0);
                            if (events != null)
                            {
                                events.Add(new DirectorEvent(tick, DirectorEventKind.UnitResupplied, u.Id, u.Cell, foodDrawn,
                                    u.Def.DisplayName + " #" + u.Id + " 휴대 식량 보충 · 국가 식량 " + foodDrawn + " 사용"));
                            }
                        }
                    }
                    else if (u.FactionIndex != playerFactionIndex)
                    {
                        u.FieldRation = u.EffectiveMaxRation;
                    }
                }
                return;
            }

            CombatUnit target = SelectTargetForOrder(u);
            if(u.FactionIndex==playerFactionIndex && Raid!=null && Raid.IsWaveActive && u.Order!=TacticalOrderKind.FocusTarget)
            {
                var m=Raid.FindNearestMonster(u.X,u.Y);
                if(m!=null)
                {
                    double dx=m.X-u.X,dy=m.Y-u.Y;
                    double reach=u.EffectiveAttackRangeCells+.6;
                    if(dx*dx+dy*dy<=reach*reach)
                    {
                        if(u.AttackCooldown<=0)
                        {
                            m.Hp-=Math.Max(1,(int)Math.Round((u.EffectiveAttack-m.Defense)*Raid.StrikeMultiplier(u)));
                            u.AttackCooldown=1;
                            u.LastShotCooldownMark=1;
                            u.LastTargetId=0;
                        }
                        return;
                    }
                    // Keep direct orders intact. Resume the original march once the raid ends.
                    if(!u.DirectOrder)
                    {
                        var goal=new GridCoord((int)m.X,(int)m.Y);
                        if(goal.DistanceSquared(KeepCell)<=49 && CanReach(u.Cell,goal))
                            MoveTowards(u,goal,dt);
                        else if(u.Cell.DistanceSquared(KeepCell)>12)
                        {
                            var rally=new GridCoord(KeepCell.X+(u.Id%3)-1,KeepCell.Y+2);
                            if(chemistry.InBounds(rally) && CanReach(u.Cell,rally)) MoveTowards(u,rally,dt);
                            else MoveTowards(u,u.HomeBaseCell,dt);
                        }
                        return;
                    }
                }
            }
            if(u.FactionIndex!=playerFactionIndex && Allies!=null && u.Order!=TacticalOrderKind.FocusTarget)
            {
                GrailHeroUnit best=null;
                double radius=u.EffectiveAttackRangeCells+.6;
                double score=target==null?double.MaxValue:u.Cell.DistanceSquared(target.Cell);
                for(int j=0;j<Allies.Heroes.Count;j++)
                {
                    var h=Allies.Heroes[j];
                    double dx=h.X-u.X,dy=h.Y-u.Y,dist=dx*dx+dy*dy;
                    if(h.Recovery>0 || dist>radius*radius) continue;
                    if(h.ArchetypeId=="earth_titan") dist-=9;
                    if(dist<score){best=h;score=dist;}
                }
                if(best!=null)
                {
                    if(u.AttackCooldown<=0)
                    {
                        best.Wound(u.EffectiveAttack);
                        u.AttackCooldown=1; u.LastShotCooldownMark=1; u.LastTargetId=0;
                    }
                    return;
                }
            }
            if (target != null)
            {
                int effRange = u.EffectiveAttackRangeCells;
                int rangeSq = effRange * effRange;
                int distSq = u.Cell.DistanceSquared(target.Cell);

                bool autoWindKite = u.Def.Trait == CombatUnitTrait.WindstriderShot
                    && u.Policy != RetreatPolicy.HoldToLast
                    && u.AttackCooldown > 0.35
                    && target.EffectiveAttackRangeCells == 1;

                if ((u.Policy == RetreatPolicy.TacticalKite || autoWindKite) && effRange >= 2 && distSq <= 1)
                {
                    StepAwayFrom(u, target.Cell, dt);
                    return;
                }

                if (distSq <= rangeSq)
                {
                    PerformAttack(u, target);
                }
                else
                {
                    MoveTowards(u, target.Cell, dt);
                }
                return;
            }

            if (u.Order == TacticalOrderKind.CaptureZone || u.Order == TacticalOrderKind.DefendPost)
            {
                MoveTowards(u, u.OrderCell, dt);
            }
        }

        private CombatUnit SelectTargetForOrder(CombatUnit self)
        {
            if (self.Order == TacticalOrderKind.FocusTarget && self.FocusTargetId != 0)
            {
                CombatUnit focused = FindUnit(self.FocusTargetId);
                if (focused != null && focused.Hp > 0 && focused.FactionIndex != self.FactionIndex)
                    return focused;
                self.Order = TacticalOrderKind.CaptureZone;
            }

            int scanRadius = 6;
            GridCoord anchor = self.Cell;
            int selfRange = self.EffectiveAttackRangeCells;
            if (self.Order == TacticalOrderKind.DefendPost)
            {
                anchor = self.OrderCell;
                scanRadius = self.OrderRadius + selfRange;
            }
            else if (self.Order == TacticalOrderKind.CaptureZone)
            {
                if (self.Cell.DistanceSquared(self.OrderCell) <= self.OrderRadius * self.OrderRadius)
                {
                    anchor = self.OrderCell;
                    scanRadius = Math.Max(self.OrderRadius + 3, selfRange + 1);
                }
                else
                {
                    scanRadius = Math.Max(6, Math.Max(self.OrderRadius + 2, selfRange + 1));
                }
            }
            else
            {
                scanRadius = Math.Max(6, selfRange + 1);
            }

            int maxDistSq = scanRadius * scanRadius;
            CombatUnit best = null;
            int bestDist = int.MaxValue;
            for (int i = 0; i < units.Count; i++)
            {
                CombatUnit candidate = units[i];
                if (candidate.FactionIndex == self.FactionIndex || candidate.Hp <= 0) continue;
                if (anchor.DistanceSquared(candidate.Cell) > maxDistSq) continue;
                int d = self.Cell.DistanceSquared(candidate.Cell);
                if (d > selfRange * selfRange && !CanReach(self.Cell, candidate.Cell)) continue;
                if (d < bestDist)
                {
                    bestDist = d;
                    best = candidate;
                }
            }
            return best;
        }

        internal GrailHeroSystem Allies;
        internal TribulationWaveSystem Raid;
        internal NationWarFrontSystem ActiveWarFront;
        internal GridCoord KeepCell;

        internal int UpkeepGold(CombatUnit u)
        {
            return u.Def.GoldUpkeepPerMinute<=0 ? 0 :
                Math.Max(1,(int)Math.Round(u.Def.GoldUpkeepPerMinute*(rules.UpkeepIntervalSeconds/60.0)));
        }

        private void PerformAttack(CombatUnit attacker, CombatUnit defender)
        {
            if (attacker.AttackCooldown > 0.0) return;

            double reload = 1.0;
            if (attacker.Specialization == CombatSpecialization.DeadeyeWeapons) reload *= 0.88;
            if (attacker.Def.Trait == CombatUnitTrait.ArcaneParry)
            {
                CellElementFlags af = chemistry.FlagsAt(attacker.Cell);
                if ((af & (CellElementFlags.ManaCharged | CellElementFlags.SanctuaryLit)) != 0) reload *= 0.80;
            }
            attacker.AttackCooldown = reload;
            attacker.LastTargetId = defender.Id;
            attacker.LastShotCooldownMark = reload;

            bool isRangedAttack = attacker.EffectiveAttackRangeCells > 1;
            double accuracy = isRangedAttack
                ? chemistry.GetRangedAccuracyMultiplier(defender.Cell)
                : 1.0;
            if (attacker.Def.Trait == CombatUnitTrait.WindstriderShot && accuracy < 1.0)
                accuracy = 1.0;

            // Armor penetration from Civilization-style unit traits & Deadeye melee weapon mod!
            double pierceFraction = 0.0;
            if (attacker.Def.Trait == CombatUnitTrait.ArmorPiercingBolt) pierceFraction = Math.Max(pierceFraction, 0.50);
            if (attacker.Def.Trait == CombatUnitTrait.StarlightArc) pierceFraction = Math.Max(pierceFraction, 0.60);
            if (attacker.Specialization == CombatSpecialization.DeadeyeWeapons && !isRangedAttack)
                pierceFraction = Math.Max(pierceFraction, 0.35);

            int effectiveArmor = (int)Math.Round(defender.EffectiveDefense * (1.0 - pierceFraction));
            double dmg = Math.Max(1, attacker.EffectiveAttack - effectiveArmor) * accuracy;

            // Offensive racial counter traits
            if (attacker.Def.Trait == CombatUnitTrait.PackCharge && defender.EffectiveAttackRangeCells >= 2)
                dmg *= 1.35; // Cavalry charge crushes ranged units!
            if (attacker.Def.Trait == CombatUnitTrait.GunpowderVolley && defender.EffectiveAttackRangeCells == 1)
                dmg *= 1.25; // Matchlock volley punishes slow melee formations!
            if (attacker.Def.Trait == CombatUnitTrait.ChitinCarapace && defender.EffectiveAttackRangeCells == 1)
                dmg *= 1.25; // Siege crusher mauls frontline melee!
            if (attacker.Def.Trait == CombatUnitTrait.StarlightArc)
            {
                CellElementFlags df = chemistry.FlagsAt(defender.Cell);
                if ((df & (CellElementFlags.Wet | CellElementFlags.Shocked)) != 0) dmg *= 1.30;
            }

            // Defensive racial traits & Bulwark specialization
            if (isRangedAttack)
            {
                if (defender.Def.Trait == CombatUnitTrait.ShieldWall && defender.ShieldWallActive) dmg *= 0.80;
                if (defender.Specialization == CombatSpecialization.BulwarkArmor) dmg *= 0.75;
            }
            else
            {
                if (defender.Def.Trait == CombatUnitTrait.ArcaneParry) dmg *= 0.80;
            }

            int finalDamage = Math.Max(1, (int)Math.Round(dmg));
            if (defender.Def.Trait == CombatUnitTrait.ChitinCarapace)
                finalDamage = Math.Max(1, finalDamage - 3);

            defender.Hp = Math.Max(0, defender.Hp - finalDamage);

            // On-hit status / leech traits
            if (attacker.Def.Trait == CombatUnitTrait.GunpowderVolley && defender.Hp > 0)
            {
                int floor = defender.Specialization == CombatSpecialization.BulwarkArmor ? 55 : 20;
                defender.Morale = Math.Max(floor, defender.Morale - 4);
            }
            if (attacker.Def.Trait == CombatUnitTrait.EntanglingThorns && defender.Hp > 0)
                defender.EntangledTicks = Math.Max(defender.EntangledTicks, 25);
            if (attacker.Def.Trait == CombatUnitTrait.CorrosiveSpines && defender.Hp > 0)
                defender.CorrodedTicks = Math.Max(defender.CorrodedTicks, 30);
            if (attacker.Def.Trait == CombatUnitTrait.FrenzyLeech && attacker.Hp > 0)
                attacker.Hp = Math.Min(attacker.EffectiveMaxHp, attacker.Hp + Math.Max(2, finalDamage / 4));
        }

        private bool MoveTowards(CombatUnit u, GridCoord goal, double dt)
        {
            GridCoord waypoint = goal;
            if (navigationMap != null && !u.Cell.Equals(goal))
            {
                if (u.RouteVersion != navigationMap.Version || !u.RouteStart.Equals(u.Cell) || !u.RouteGoal.Equals(goal))
                {
                    u.RouteStart = u.Cell;
                    u.RouteGoal = goal;
                    u.RouteVersion = navigationMap.Version;
                    routeGoal[0] = new Cell(goal.X, goal.Y);
                    u.HasRoute = paths.FindPath(new Cell(u.Cell.X, u.Cell.Y), routeGoal, pathScratch);
                    if (u.HasRoute) u.NextCell = new GridCoord(pathScratch[0].X, pathScratch[0].Y);
                }
                if (!u.HasRoute) return false;
                waypoint = u.NextCell;
            }
            double gx = waypoint.X + 0.5;
            double gy = waypoint.Y + 0.5;
            double dx = gx - u.X;
            double dy = gy - u.Y;
            double dist = Math.Sqrt(dx * dx + dy * dy);
            if (dist <= 0.15)
            {
                u.X = gx;
                u.Y = gy;
                return waypoint.Equals(goal);
            }

            double speed = u.EffectiveMoveSpeed * chemistry.GetMoveSpeedMultiplier(u.Cell);
            if (u.FieldRation <= 0.001) speed *= 0.82;
            double step = speed * dt;
            if (step >= dist)
            {
                u.X = gx;
                u.Y = gy;
                return waypoint.Equals(goal);
            }
            u.X = ClampCoord(u.X + (dx / dist) * step, chemistry.Width);
            u.Y = ClampCoord(u.Y + (dy / dist) * step, chemistry.Height);
            return false;
        }

        private void StepAwayFrom(CombatUnit u, GridCoord threat, double dt)
        {
            if (navigationMap != null)
            {
                GridCoord current = u.Cell;
                GridCoord best = current;
                int distance = current.DistanceSquared(threat);
                for (int y = -1; y <= 1; y++)
                for (int x = -1; x <= 1; x++)
                {
                    GridCoord next = new GridCoord(current.X + x, current.Y + y);
                    int candidate = next.DistanceSquared(threat);
                    if (candidate <= distance || !navigationMap.IsPassable(new Cell(next.X, next.Y))) continue;
                    if (x != 0 && y != 0 && (!navigationMap.IsPassable(new Cell(current.X, next.Y)) ||
                        !navigationMap.IsPassable(new Cell(next.X, current.Y)))) continue;
                    best = next;
                    distance = candidate;
                }
                if (!best.Equals(current)) MoveTowards(u, best, dt);
                return;
            }
            double dx = u.X - (threat.X + 0.5);
            double dy = u.Y - (threat.Y + 0.5);
            if (Math.Abs(dx) < 0.01 && Math.Abs(dy) < 0.01) dx = 1.0;
            double len = Math.Sqrt(dx * dx + dy * dy);
            double step = u.EffectiveMoveSpeed * chemistry.GetMoveSpeedMultiplier(u.Cell) * dt;
            u.X = ClampCoord(u.X + (dx / len) * step, chemistry.Width);
            u.Y = ClampCoord(u.Y + (dy / len) * step, chemistry.Height);
        }

        private static double ClampCoord(double value, int limit)
        {
            if (value < 0.1) return 0.1;
            if (value > limit - 0.1) return limit - 0.1;
            return value;
        }

        private void CleanupDefeated(int playerFactionIndex = 0)
        {
            deadIds.Clear();
            for (int i = units.Count - 1; i >= 0; i--)
            {
                if (units[i].Hp <= 0)
                {
                    if (ActiveWarFront != null && units[i].FactionIndex == playerFactionIndex)
                        ActiveWarFront.RecordPlayerCasualtyOnce(units[i].Id);
                    deadIds.Add(units[i].Id);
                    units.RemoveAt(i);
                }
            }
            for (int i = 0; i < deadIds.Count; i++)
                unitById.Remove(deadIds[i]);
        }

        private void UpdateCaptureZones(double dt, int playerFactionIndex, IResourceLedger playerLedger, bool payUpkeep, List<DirectorEvent> events, long tick)
        {
            double rate = (100.0 / rules.CaptureSecondsRequired) * dt;
            for (int z = 0; z < zones.Count; z++)
            {
                CaptureZoneState zone = zones[z];

                // Strategic mining/toll tribute for captured frontier zones (solves C-05 iron/gold field loop!).
                if (payUpkeep && zone.OwnerFaction == playerFactionIndex && playerLedger != null)
                {
                    int ironGain = playerLedger.Deposit("iron", 3);
                    int goldGain = playerLedger.Deposit("gold", 10);
                    if ((ironGain > 0 || goldGain > 0) && events != null)
                    {
                        events.Add(new DirectorEvent(tick, DirectorEventKind.ZoneTributeReceived, zone.Id, zone.Center, goldGain,
                            zone.Name + " 확보 수익: 철 +" + ironGain + " · 금화 +" + goldGain));
                    }
                }

                int rSq = zone.Radius * zone.Radius;
                int presentFaction = -1;
                bool contested = false;
                int countInZone = 0;
                int swiftUnitsInZone = 0;

                for (int i = 0; i < units.Count; i++)
                {
                    CombatUnit u = units[i];
                    if (u.Hp <= 0 || u.Order == TacticalOrderKind.Retreating) continue;
                    if (u.Cell.DistanceSquared(zone.Center) > rSq) continue;
                    if (presentFaction == -1)
                    {
                        presentFaction = u.FactionIndex;
                        countInZone = 1;
                        if (u.Specialization == CombatSpecialization.SwiftVanguard) swiftUnitsInZone++;
                    }
                    else if (presentFaction == u.FactionIndex)
                    {
                        countInZone++;
                        if (u.Specialization == CombatSpecialization.SwiftVanguard) swiftUnitsInZone++;
                    }
                    else
                    {
                        contested = true;
                        break;
                    }
                }

                if (contested || presentFaction == -1) continue;
                if (zone.OwnerFaction == presentFaction)
                {
                    zone.ControlProgress = Math.Min(100.0, zone.ControlProgress + rate);
                    zone.ContestingFaction = -1;
                    continue;
                }

                double boost = Math.Min(2.4, 1.0 + (countInZone - 1) * 0.25 + swiftUnitsInZone * 0.35);
                if (zone.OwnerFaction >= 0)
                {
                    zone.ControlProgress = Math.Max(0.0, zone.ControlProgress - rate * boost);
                    if (zone.ControlProgress <= 0.0) zone.OwnerFaction = -1;
                }
                else
                {
                    if (zone.ContestingFaction != presentFaction)
                    {
                        zone.ContestingFaction = presentFaction;
                        zone.ControlProgress = 0.0;
                    }
                    zone.ControlProgress = Math.Min(100.0, zone.ControlProgress + rate * boost);
                    if (zone.ControlProgress >= 100.0)
                    {
                        zone.OwnerFaction = presentFaction;
                        zone.ContestingFaction = -1;
                        if (events != null)
                        {
                            events.Add(new DirectorEvent(tick, DirectorEventKind.ZoneCaptured, zone.Id, zone.Center, presentFaction,
                                "전략 거점 점령 완료: " + zone.Name));
                        }
                    }
                }
            }
        }

        public TacticalSnapshot Capture()
        {
            var uSave = new CombatUnitSnapshot[units.Count];
            for (int i = 0; i < units.Count; i++)
            {
                CombatUnit u = units[i];
                uSave[i] = new CombatUnitSnapshot
                {
                    Id = u.Id,
                    Faction = u.FactionIndex,
                    DefId = u.Def.Id,
                    X = u.X,
                    Y = u.Y,
                    PreviousX = u.PreviousX,
                    PreviousY = u.PreviousY,
                    Tier = u.Tier,
                    Hp = u.Hp,
                    Ration = u.FieldRation,
                    Morale = u.Morale,
                    Order = (int)u.Order,
                    OrderCell = u.OrderCell,
                    OrderRadius = u.OrderRadius,
                    FocusTargetId = u.FocusTargetId,
                    MinisterSupply = u.MinisterSupply,
                    DirectOrder = u.DirectOrder,
                    HomeBase = u.HomeBaseCell,
                    Policy = (int)u.Policy,
                    Specialization = (int)u.Specialization,
                    EntangledTicks = u.EntangledTicks,
                    CorrodedTicks = u.CorrodedTicks,
                    Cooldown = u.AttackCooldown,
                    BurnAccumulator = u.BurnDamageAccumulator
                };
            }

            var zSave = new CaptureZoneSnapshot[zones.Count];
            for (int i = 0; i < zones.Count; i++)
            {
                CaptureZoneState z = zones[i];
                zSave[i] = new CaptureZoneSnapshot
                {
                    Id = z.Id,
                    Name = z.Name,
                    Center = z.Center,
                    Radius = z.Radius,
                    OwnerFaction = z.OwnerFaction,
                    ContestingFaction = z.ContestingFaction,
                    ControlProgress = z.ControlProgress
                };
            }

            return new TacticalSnapshot
            {
                NextUnitId = nextUnitId,
                DefaultPlayerPolicy = (int)DefaultPlayerPolicy,
                UpkeepTimer = upkeepTimer,
                Units = uSave,
                Zones = zSave
            };
        }

        public void Restore(TacticalSnapshot save)
        {
            if (save == null || save.NextUnitId < 1 ||
                !Enum.IsDefined(typeof(RetreatPolicy), save.DefaultPlayerPolicy) ||
                !DirectorValidation.IsFiniteNonNegative(save.UpkeepTimer) ||
                save.Units == null || save.Zones == null)
                throw new ArgumentException("Invalid tactical snapshot.");

            units.Clear();
            unitById.Clear();
            zones.Clear();

            int maxId = 0;
            for (int i = 0; i < save.Units.Length; i++)
            {
                CombatUnitSnapshot s = save.Units[i];
                CombatUnitDef def = s == null ? null : rules.FindCombatUnit(s.DefId);
                if (def == null || s.Id < 1 || unitById.ContainsKey(s.Id) ||
                    !DirectorValidation.IsFinite(s.X) || !DirectorValidation.IsFinite(s.Y) ||
                    !DirectorValidation.IsFinite(s.PreviousX) || !DirectorValidation.IsFinite(s.PreviousY) ||
                    s.X < 0 || s.X > chemistry.Width || s.Y < 0 || s.Y > chemistry.Height ||
                    s.Tier < 1 || s.Tier > def.MaxTier || s.Hp < 1 ||
                    !DirectorValidation.IsFiniteNonNegative(s.Ration) ||
                    !DirectorValidation.IsFiniteNonNegative(s.BurnAccumulator) ||
                    s.Morale < 0 || s.Morale > 100 ||
                    !Enum.IsDefined(typeof(TacticalOrderKind), s.Order) ||
                    !Enum.IsDefined(typeof(RetreatPolicy), s.Policy) ||
                    !Enum.IsDefined(typeof(CombatSpecialization), s.Specialization) ||
                    !chemistry.InBounds(s.HomeBase))
                {
                    throw new ArgumentException("Invalid saved combat unit.");
                }

                var u = new CombatUnit(s.Id, s.Faction, def, s.HomeBase, s.HomeBase, (RetreatPolicy)s.Policy)
                {
                    X = s.X,
                    Y = s.Y,
                    PreviousX = s.PreviousX,
                    PreviousY = s.PreviousY,
                    Tier = s.Tier,
                    Specialization = (CombatSpecialization)s.Specialization,
                    Morale = s.Morale,
                    Order = (TacticalOrderKind)s.Order,
                    OrderCell = s.OrderCell,
                    OrderRadius = Math.Max(1, s.OrderRadius),
                    FocusTargetId = s.FocusTargetId,
                    MinisterSupply = s.MinisterSupply,
                    DirectOrder = s.DirectOrder,
                    EntangledTicks = Math.Max(0, s.EntangledTicks),
                    CorrodedTicks = Math.Max(0, s.CorrodedTicks),
                    AttackCooldown = Math.Max(0.0, s.Cooldown),
                    BurnDamageAccumulator = s.BurnAccumulator
                };
                u.Hp = Math.Min(s.Hp, u.EffectiveMaxHp);
                u.FieldRation = Math.Min(s.Ration, u.EffectiveMaxRation);
                u.Trained = u.FactionIndex == trainedFaction;
            units.Add(u);
                unitById.Add(u.Id, u);
                if (u.Id > maxId) maxId = u.Id;
            }

            if (save.NextUnitId <= maxId)
                throw new ArgumentException("Saved NextUnitId must exceed max combat unit id.");

            for (int i = 0; i < save.Zones.Length; i++)
            {
                CaptureZoneSnapshot z = save.Zones[i];
                if (z == null || !chemistry.InBounds(z.Center) || z.Radius < 1 ||
                    !DirectorValidation.IsFiniteNonNegative(z.ControlProgress) || z.ControlProgress > 100.0)
                    throw new ArgumentException("Invalid saved capture zone.");
                var state = new CaptureZoneState(z.Id, z.Name, z.Center, z.Radius, z.OwnerFaction)
                {
                    ContestingFaction = z.ContestingFaction,
                    ControlProgress = z.ControlProgress
                };
                zones.Add(state);
            }

            DefaultPlayerPolicy = (RetreatPolicy)save.DefaultPlayerPolicy;
            nextUnitId = save.NextUnitId;
            upkeepTimer = save.UpkeepTimer;
        }
    }
}
