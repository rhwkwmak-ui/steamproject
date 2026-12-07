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
        public string DisplayName;
        public int FactionIndex;
        public int Tier;
        public int MaxTier;
        public int Hp;
        public int MaxHp;
        public double FieldRation;
        public double MaxRation;
        public double FoodUpkeepPerMinute;
        public int GoldUpkeepPerMinute;
        public int Attack;
        public int Defense;
        public int AttackRangeCells;
        public int Morale;
        public TacticalOrderKind Order;
        public RetreatPolicy Policy;
        public bool CanUpgrade;
        public int NextUpgradeIronCost;
        public int NextUpgradeGoldCost;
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
        public int Hp { get; internal set; }
        public double FieldRation { get; internal set; }
        public int Morale { get; internal set; }
        public TacticalOrderKind Order { get; internal set; }
        public GridCoord OrderCell { get; internal set; }
        public int OrderRadius { get; internal set; }
        public int FocusTargetId { get; internal set; }
        internal bool MinisterSupply;
        public GridCoord HomeBaseCell { get; internal set; }
        public RetreatPolicy Policy { get; internal set; }
        internal double AttackCooldown;
        internal double BurnDamageAccumulator;
        internal int RouteVersion = -1;
        internal GridCoord RouteStart, RouteGoal, NextCell;
        internal bool HasRoute;

        internal CombatUnit(int id, int factionIndex, CombatUnitDef def, GridCoord spawn, GridCoord homeBase, RetreatPolicy policy)
        {
            Id = id;
            FactionIndex = factionIndex;
            Def = def;
            X = PreviousX = spawn.X + 0.5;
            Y = PreviousY = spawn.Y + 0.5;
            Tier = 1;
            Hp = def.MaxHp;
            FieldRation = def.MaxRation;
            Morale = 80;
            Order = TacticalOrderKind.Idle;
            OrderCell = spawn;
            OrderRadius = 4;
            HomeBaseCell = homeBase;
            Policy = policy;
        }

        public GridCoord Cell
        {
            get { return new GridCoord((int)Math.Floor(X), (int)Math.Floor(Y)); }
        }

        public int EffectiveMaxHp
        {
            get { return Def.MaxHp + (Tier - 1) * 25; }
        }

        public double EffectiveMaxRation
        {
            get { return Def.MaxRation + (Tier - 1) * 8.0; }
        }

        public int EffectiveAttack
        {
            get
            {
                double moraleFactor = Morale >= 75 ? 1.10 : (Morale < 30 ? 0.80 : 1.0);
                double rationFactor = FieldRation <= 0.001 ? 0.72 : 1.0;
                int raw = Def.Attack + (Tier - 1) * 5;
                return Math.Max(1, (int)Math.Round(raw * moraleFactor * rationFactor));
            }
        }

        public int EffectiveDefense
        {
            get
            {
                int bonus = Order == TacticalOrderKind.DefendPost ? 3 : 0;
                return Def.Defense + (Tier - 1) * 2 + bonus;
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
        public GridCoord HomeBase;
        public int Policy;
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
        private readonly List<CombatUnit> units = new List<CombatUnit>();
        private readonly Dictionary<int, CombatUnit> unitById = new Dictionary<int, CombatUnit>();
        private readonly List<CaptureZoneState> zones = new List<CaptureZoneState>();
        private readonly List<int> deadIds = new List<int>();
        private int nextUnitId = 1;
        private double upkeepTimer;
        private GridMap navigationMap;
        private Pathfinder paths;
        private readonly List<Cell> pathScratch = new List<Cell>();
        private readonly Cell[] routeGoal = new Cell[1];

        internal void UseCityNavigation(GridMap map, Pathfinder pathfinder)
        {
            navigationMap = map;
            paths = pathfinder;
            foreach (CombatUnit unit in units) unit.RouteVersion = -1;
        }

        private bool CanReach(GridCoord start, GridCoord goal)
        {
            if (navigationMap == null) return true;
            Cell from = new Cell(start.X, start.Y);
            Cell to = new Cell(goal.X, goal.Y);
            return navigationMap.IsPassable(to) && (!navigationMap.IsPassable(from) ||
                navigationMap.RegionOf(from) == navigationMap.RegionOf(to));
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
            units.Add(u);
            unitById.Add(u.Id, u);
            return u;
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
            out string message)
        {
            recruited = null;
            if (ledger == null) throw new ArgumentNullException("ledger");
            CombatUnitDef def = rules.FindCombatUnitForRace(raceId);
            var costs = new List<LedgerCost>();
            if (def.RecruitFoodCost > 0) costs.Add(new LedgerCost("food", def.RecruitFoodCost));
            if (def.RecruitIronCost > 0) costs.Add(new LedgerCost("iron", def.RecruitIronCost));
            if (def.RecruitGoldCost > 0) costs.Add(new LedgerCost("gold", def.RecruitGoldCost));

            string missing;
            if (!ledger.TrySpend(costs, out missing))
            {
                message = "병사 소집 자원 부족 (" + missing + ") · 필요 식량 " + def.RecruitFoodCost + " · 철 " + def.RecruitIronCost + " · 금화 " + def.RecruitGoldCost;
                return false;
            }

            recruited = new CombatUnit(nextUnitId++, factionIndex, def, spawn, homeBase, DefaultPlayerPolicy);
            units.Add(recruited);
            unitById.Add(recruited.Id, recruited);
            message = def.DisplayName + " #" + recruited.Id + " 소집 완료 (태세: " + PolicyLabel(recruited.Policy) + ")";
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

        public int IssueCaptureZone(int factionIndex, IList<int> unitIds, GridCoord zoneCenter, int radius, List<DirectorEvent> events, long tick)
        {
            if (!chemistry.InBounds(zoneCenter)) return 0;
            int accepted = ApplyOrder(factionIndex, unitIds, TacticalOrderKind.CaptureZone, zoneCenter, Math.Max(2, radius), 0);
            if (accepted > 0 && events != null)
            {
                events.Add(new DirectorEvent(tick, DirectorEventKind.SquadOrderIssued, 0, zoneCenter, accepted,
                    "전술 명령: 구역 점령(어택땅) · " + accepted + "기 출동"));
            }
            return accepted;
        }

        public int IssueDefendPost(int factionIndex, IList<int> unitIds, GridCoord postCenter, int leashRadius, List<DirectorEvent> events, long tick)
        {
            if (!chemistry.InBounds(postCenter)) return 0;
            int accepted = ApplyOrder(factionIndex, unitIds, TacticalOrderKind.DefendPost, postCenter, Math.Max(2, leashRadius), 0);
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

        private int ApplyOrder(int factionIndex, IList<int> unitIds, TacticalOrderKind kind, GridCoord cell, int radius, int targetId)
        {
            if (unitIds == null) return 0;
            int accepted = 0;
            for (int i = 0; i < unitIds.Count; i++)
            {
                CombatUnit u = FindUnit(unitIds[i]);
                if (u == null || u.FactionIndex != factionIndex || u.Hp <= 0) continue;
                if (!CanReach(u.Cell, cell) && !(kind == TacticalOrderKind.FocusTarget &&
                    u.Cell.DistanceSquared(cell) <= u.Def.AttackRangeCells * u.Def.AttackRangeCells)) continue;
                u.Order = kind;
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
            int ironCost = canUpgrade ? u.Def.UpgradeBaseIron * u.Tier : 0;
            int goldCost = canUpgrade ? u.Def.UpgradeBaseGold * u.Tier : 0;
            card = new CombatUnitStatusCard
            {
                UnitId = u.Id,
                DisplayName = u.Def.DisplayName,
                FactionIndex = u.FactionIndex,
                Tier = u.Tier,
                MaxTier = u.Def.MaxTier,
                Hp = u.Hp,
                MaxHp = u.EffectiveMaxHp,
                FieldRation = u.FieldRation,
                MaxRation = u.EffectiveMaxRation,
                FoodUpkeepPerMinute = u.Def.FoodUpkeepPerMinute,
                GoldUpkeepPerMinute = u.Def.GoldUpkeepPerMinute,
                Attack = u.EffectiveAttack,
                Defense = u.EffectiveDefense,
                AttackRangeCells = u.Def.AttackRangeCells,
                Morale = u.Morale,
                Order = u.Order,
                Policy = u.Policy,
                CanUpgrade = canUpgrade,
                NextUpgradeIronCost = ironCost,
                NextUpgradeGoldCost = goldCost
            };
            return true;
        }

        public bool UpgradeUnit(int unitId, IResourceLedger ledger, List<DirectorEvent> events, long tick, out string message)
        {
            if (ledger == null) throw new ArgumentNullException("ledger");
            CombatUnit u = FindUnit(unitId);
            if (u == null) { message = "대상 전투 유닛을 찾을 수 없습니다."; return false; }
            if (u.Tier >= u.Def.MaxTier) { message = "이미 최고 강화 등급(" + u.Tier + "단계)입니다."; return false; }

            int ironCost = u.Def.UpgradeBaseIron * u.Tier;
            int goldCost = u.Def.UpgradeBaseGold * u.Tier;
            var costs = new List<LedgerCost>();
            if (ironCost > 0) costs.Add(new LedgerCost("iron", ironCost));
            if (goldCost > 0) costs.Add(new LedgerCost("gold", goldCost));

            string missing;
            if (!ledger.TrySpend(costs, out missing))
            {
                message = "업그레이드 자원 부족: " + missing;
                return false;
            }

            u.Tier++;
            u.Hp = Math.Min(u.EffectiveMaxHp, u.Hp + 30);
            u.FieldRation = Math.Min(u.EffectiveMaxRation, u.FieldRation + 8.0);
            u.Morale = Math.Min(100, u.Morale + 10);
            message = u.Def.DisplayName + " #" + u.Id + " 강화 완료 (★" + u.Tier + ")";
            if (events != null)
                events.Add(new DirectorEvent(tick, DirectorEventKind.UnitUpgraded, u.Id, u.Cell, u.Tier, message));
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

            for (int i = 0; i < units.Count; i++)
            {
                CombatUnit u = units[i];
                u.PreviousX = u.X;
                u.PreviousY = u.Y;
                if (u.Hp <= 0) continue;

                if (u.AttackCooldown > 0.0) u.AttackCooldown = Math.Max(0.0, u.AttackCooldown - dt);

                double rationBurn = (u.Def.FoodUpkeepPerMinute / 60.0) * dt;
                u.FieldRation = Math.Max(0.0, u.FieldRation - rationBurn);
                if (u.FieldRation <= 0.001 && payUpkeep)
                {
                    u.Morale = Math.Max(10, u.Morale - 4);
                }

                if (payUpkeep && u.FactionIndex == playerFactionIndex && playerLedger != null && u.Def.GoldUpkeepPerMinute > 0)
                {
                    int goldDue = Math.Max(1, (int)Math.Round(u.Def.GoldUpkeepPerMinute * (rules.UpkeepIntervalSeconds / 60.0)));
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

            CleanupDefeated();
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
            if (target != null)
            {
                int rangeSq = u.Def.AttackRangeCells * u.Def.AttackRangeCells;
                int distSq = u.Cell.DistanceSquared(target.Cell);

                if (u.Policy == RetreatPolicy.TacticalKite && u.Def.AttackRangeCells >= 2 && distSq <= 1)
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
            if (self.Order == TacticalOrderKind.DefendPost)
            {
                anchor = self.OrderCell;
                scanRadius = self.OrderRadius + self.Def.AttackRangeCells;
            }
            else if (self.Order == TacticalOrderKind.CaptureZone)
            {
                if (self.Cell.DistanceSquared(self.OrderCell) <= self.OrderRadius * self.OrderRadius)
                {
                    anchor = self.OrderCell;
                    scanRadius = self.OrderRadius + 3;
                }
                else
                {
                    scanRadius = Math.Max(6, self.OrderRadius + 2);
                }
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
                if (d > self.Def.AttackRangeCells * self.Def.AttackRangeCells && !CanReach(self.Cell, candidate.Cell)) continue;
                if (d < bestDist)
                {
                    bestDist = d;
                    best = candidate;
                }
            }
            return best;
        }

        private void PerformAttack(CombatUnit attacker, CombatUnit defender)
        {
            if (attacker.AttackCooldown > 0.0) return;
            attacker.AttackCooldown = 1.0;

            double accuracy = attacker.Def.AttackRangeCells > 1
                ? chemistry.GetRangedAccuracyMultiplier(defender.Cell)
                : 1.0;
            int baseDamage = Math.Max(1, attacker.EffectiveAttack - defender.EffectiveDefense);
            int finalDamage = Math.Max(1, (int)Math.Round(baseDamage * accuracy));
            defender.Hp = Math.Max(0, defender.Hp - finalDamage);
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

            double speed = u.Def.MoveSpeed * chemistry.GetMoveSpeedMultiplier(u.Cell);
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
            double step = u.Def.MoveSpeed * chemistry.GetMoveSpeedMultiplier(u.Cell) * dt;
            u.X = ClampCoord(u.X + (dx / len) * step, chemistry.Width);
            u.Y = ClampCoord(u.Y + (dy / len) * step, chemistry.Height);
        }

        private static double ClampCoord(double value, int limit)
        {
            if (value < 0.1) return 0.1;
            if (value > limit - 0.1) return limit - 0.1;
            return value;
        }

        private void CleanupDefeated()
        {
            deadIds.Clear();
            for (int i = units.Count - 1; i >= 0; i--)
            {
                if (units[i].Hp <= 0)
                {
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

                for (int i = 0; i < units.Count; i++)
                {
                    CombatUnit u = units[i];
                    if (u.Hp <= 0 || u.Order == TacticalOrderKind.Retreating) continue;
                    if (u.Cell.DistanceSquared(zone.Center) > rSq) continue;
                    if (presentFaction == -1)
                    {
                        presentFaction = u.FactionIndex;
                        countInZone = 1;
                    }
                    else if (presentFaction == u.FactionIndex)
                    {
                        countInZone++;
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

                double boost = Math.Min(2.0, 1.0 + (countInZone - 1) * 0.25);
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
                    HomeBase = u.HomeBaseCell,
                    Policy = (int)u.Policy,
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
                    Hp = Math.Min(s.Hp, def.MaxHp + (s.Tier - 1) * 25),
                    FieldRation = Math.Min(s.Ration, def.MaxRation + (s.Tier - 1) * 8.0),
                    Morale = s.Morale,
                    Order = (TacticalOrderKind)s.Order,
                    OrderCell = s.OrderCell,
                    OrderRadius = Math.Max(1, s.OrderRadius),
                    FocusTargetId = s.FocusTargetId,
                    MinisterSupply = s.MinisterSupply,
                    AttackCooldown = Math.Max(0.0, s.Cooldown),
                    BurnDamageAccumulator = s.BurnAccumulator
                };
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
