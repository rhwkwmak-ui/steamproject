using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;

namespace LivingNation.ZeldaDirector
{
    public sealed class ManagedStructure
    {
        public readonly int BuildingId;
        public readonly string DisplayName;
        public readonly bool IsCapitalCastle;
        public readonly int MaxDurability;
        public readonly int GoldMaintenance;
        public int Durability { get; internal set; }

        internal ManagedStructure(int buildingId, string displayName, bool isCapitalCastle, int maxDurability, int goldMaintenance)
        {
            BuildingId = buildingId;
            DisplayName = string.IsNullOrEmpty(displayName) ? ("시설 #" + buildingId) : displayName;
            IsCapitalCastle = isCapitalCastle;
            MaxDurability = Math.Max(10, maxDurability);
            GoldMaintenance = Math.Max(0, goldMaintenance);
            Durability = MaxDurability;
        }

        public bool IsDestroyed
        {
            get { return !IsCapitalCastle && Durability <= 0; }
        }
    }

    [Serializable]
    public sealed class MinisterPolicy
    {
        public MinisterDepartment Department;
        public bool Enabled;
        public int GoldReserveFloor;
        public int FoodReserveFloor;
        public int WoodReserveFloor;
        public int UpgradeIronFloor;

        public static MinisterPolicy CreateDefault(MinisterDepartment department)
        {
            return new MinisterPolicy
            {
                Department = department,
                Enabled = false,
                GoldReserveFloor = 250,
                FoodReserveFloor = 50,
                WoodReserveFloor = 20,
                UpgradeIronFloor = 30
            };
        }
    }

    [Serializable]
    public struct MinisterReport
    {
        public MinisterDepartment Department;
        public long Tick;
        public bool Executed;
        public string Summary;

        public MinisterReport(MinisterDepartment department, long tick, bool executed, string summary)
        {
            Department = department;
            Tick = tick;
            Executed = executed;
            Summary = summary ?? "";
        }
    }

    [Serializable]
    public sealed class ManagedStructureSnapshot
    {
        public int BuildingId;
        public string DisplayName;
        public bool IsCapitalCastle;
        public int MaxDurability;
        public int GoldMaintenance;
        public int Durability;
    }

    [Serializable]
    public sealed class CivicMinisterSnapshot
    {
        public ResearchMandate Mandate;
        public double Happiness;
        public int Famine;
        public double ShortfallSeconds;
        public int EconomyResearchTier;
        public int MilitaryResearchTier;
        public int CivicResearchTier;
        public double UpkeepAccumulator;
        public double MinisterAccumulator;
        public ManagedStructureSnapshot[] Structures;
        public MinisterPolicy[] Policies;
        public MinisterReport[] LastReports;
    }

    public enum ResearchMandate { Balanced, Harvest, Welfare }

    public sealed class CivicVitalityAndMinisterSystem
    {
        private readonly DirectorRules rules;
        private readonly TacticalCommandSystem tactical;
        private readonly List<ManagedStructure> structures = new List<ManagedStructure>();
        private readonly Dictionary<int, ManagedStructure> structureById = new Dictionary<int, ManagedStructure>();
        private readonly MinisterPolicy[] policies = new MinisterPolicy[4];
        private readonly MinisterReport[] lastReports = new MinisterReport[4];

        public readonly ReadOnlyCollection<ManagedStructure> Structures;

        public int BathBonus { get; internal set; }
        internal bool Fortified;
        public double Happiness { get; private set; }
        public double HappinessTarget { get; private set; }
        public double FoodMood, HousingMood, WarMood, SanctuaryMood;
        public FamineStage CurrentFamineStage { get; private set; }
        public double ConsecutiveShortfallSeconds { get; private set; }
        public int EconomyResearchTier { get; private set; }
        public ResearchMandate Mandate { get; private set; }

        public void CycleResearchMandate()
        {
            switch (Mandate)
            {
                case ResearchMandate.Balanced: Mandate = ResearchMandate.Harvest; break;
                case ResearchMandate.Harvest: Mandate = ResearchMandate.Welfare; break;
                default: Mandate = ResearchMandate.Balanced; break;
            }
        }
        public int MilitaryResearchTier { get; private set; }
        public int CivicResearchTier { get; private set; }

        private double upkeepAccumulator;
        private double ministerAccumulator;

        public CivicVitalityAndMinisterSystem(DirectorRules rules, TacticalCommandSystem tactical)
        {
            if (rules == null) throw new ArgumentNullException("rules");
            if (tactical == null) throw new ArgumentNullException("tactical");
            this.rules = rules;
            this.tactical = tactical;
            Structures = structures.AsReadOnly();

            Happiness = 72.0;
            CurrentFamineStage = FamineStage.Abundant;

            for (int i = 0; i < 4; i++)
            {
                MinisterDepartment dept = (MinisterDepartment)i;
                policies[i] = MinisterPolicy.CreateDefault(dept);
                lastReports[i] = new MinisterReport(dept, 0, false, "왕의 위임을 기다리는 중");
            }
        }

        public static string DepartmentLabel(MinisterDepartment dept)
        {
            switch (dept)
            {
                case MinisterDepartment.Economy: return "경제 장관";
                case MinisterDepartment.Defense: return "국방 장관";
                case MinisterDepartment.Science: return "과학 장관";
                default: return "내정 장관";
            }
        }

        public double ProductivityFactor
        {
            get
            {
                double baseFactor = Happiness >= 80.0 ? 1.12
                    : Happiness >= 55.0 ? 1.00
                    : Happiness >= 35.0 ? 0.88 : 0.74;
                if (CurrentFamineStage == FamineStage.Rationing) baseFactor *= 0.85;
                else if (CurrentFamineStage == FamineStage.Famine) baseFactor *= 0.68;
                baseFactor += EconomyResearchTier * 0.06;
                return Math.Max(0.55, Math.Min(1.45, baseFactor));
            }
        }

        public MinisterPolicy GetPolicy(MinisterDepartment department)
        {
            return policies[(int)department];
        }

        public MinisterReport GetLastReport(MinisterDepartment department)
        {
            return lastReports[(int)department];
        }

        internal void AdjustHappiness(double delta)
        {
            Happiness = Math.Max(0.0, Math.Min(100.0, Happiness + delta));
        }

        public bool ToggleMinister(MinisterDepartment department)
        {
            MinisterPolicy p = policies[(int)department];
            p.Enabled = !p.Enabled;
            return p.Enabled;
        }

        public void AdjustReserveFloor(MinisterDepartment department, int goldDelta, int foodDelta, int woodDelta = 0, int ironDelta = 0)
        {
            MinisterPolicy p = policies[(int)department];
            p.GoldReserveFloor = Math.Max(0, Math.Min(5000, p.GoldReserveFloor + goldDelta));
            p.FoodReserveFloor = Math.Max(0, Math.Min(2000, p.FoodReserveFloor + foodDelta));
            if (woodDelta != 0) p.WoodReserveFloor = Math.Max(0, Math.Min(2000, p.WoodReserveFloor + woodDelta));
            if (ironDelta != 0) p.UpgradeIronFloor = Math.Max(0, Math.Min(2000, p.UpgradeIronFloor + ironDelta));
        }

        public void ConfigureMinister(MinisterDepartment department, bool enabled, int goldFloor, int foodFloor, int woodFloor, int ironFloor)
        {
            MinisterPolicy p = policies[(int)department];
            p.Enabled = enabled;
            p.GoldReserveFloor = Math.Max(0, goldFloor);
            p.FoodReserveFloor = Math.Max(0, foodFloor);
            p.WoodReserveFloor = Math.Max(0, woodFloor);
            p.UpgradeIronFloor = Math.Max(0, ironFloor);
        }

        public ManagedStructure RegisterOrGetStructure(int buildingId, string displayName, bool isCapitalCastle, int maxDurability, int goldMaintenance)
        {
            if (buildingId <= 0) throw new ArgumentException("BuildingId must be positive.");
            ManagedStructure existing;
            if (structureById.TryGetValue(buildingId, out existing)) return existing;
            var s = new ManagedStructure(buildingId, displayName, isCapitalCastle, maxDurability, goldMaintenance);
            structures.Add(s);
            structureById.Add(buildingId, s);
            return s;
        }

        public ManagedStructure FindStructure(int buildingId)
        {
            ManagedStructure s;
            return structureById.TryGetValue(buildingId, out s) ? s : null;
        }

        public bool RepairStructure(int buildingId, IResourceLedger ledger, List<DirectorEvent> events, long tick, out string message)
        {
            if (ledger == null) throw new ArgumentNullException("ledger");
            ManagedStructure s = FindStructure(buildingId);
            if (s == null) { message = "보수할 건물이 없습니다."; return false; }
            if (s.Durability >= s.MaxDurability) { message = "이미 내구도가 최대입니다."; return false; }

            string missing;
            if (!ledger.TrySpend(new LedgerCost[] { new LedgerCost("wood", rules.RepairWoodCost) }, out missing))
            {
                message = "보수용 목재(" + rules.RepairWoodCost + ")가 부족합니다.";
                return false;
            }

            s.Durability = Math.Min(s.MaxDurability, s.Durability + 40);
            message = s.DisplayName + " 보수 완료 (내구도 " + s.Durability + "/" + s.MaxDurability + ")";
            if (events != null)
                events.Add(new DirectorEvent(tick, DirectorEventKind.BuildingRepaired, s.BuildingId, new GridCoord(0, 0), s.Durability, message));
            return true;
        }

        // Direct Civilization-style player-initiated technology research (no automatic policy required).
        public bool TryDirectResearchBranch(string branchId, int playerFactionIndex, IResourceLedger ledger, out string message)
        {
            if (ledger == null) throw new ArgumentNullException("ledger");
            if (branchId == "economy")
            {
                if (EconomyResearchTier >= 3) { message = "토목 · 생산 공학 연구가 이미 최고 단계(Lv.3)입니다."; return false; }
                int goldCost = 70 + EconomyResearchTier * 35;
                const int woodCost = 12;
                string missing;
                if (!ledger.TrySpend(new LedgerCost[] { new LedgerCost("gold", goldCost), new LedgerCost("wood", woodCost) }, out missing))
                {
                    message = "연구 자원 부족 (" + missing + ") · 필요 금화 " + goldCost + " · 목재 " + woodCost;
                    return false;
                }
                EconomyResearchTier++;
                message = "기술 연구 완료: 토목 · 생산 공학 Lv." + EconomyResearchTier + " (시설 생산 효율 +" + (EconomyResearchTier * 6) + "%)";
                return true;
            }
            if (branchId == "military")
            {
                if (MilitaryResearchTier >= 3) { message = "군수 제련 · 병기학 연구가 이미 최고 단계(Lv.3)입니다."; return false; }
                int goldCost = 75 + MilitaryResearchTier * 35;
                const int ironCost = 12;
                string missing;
                if (!ledger.TrySpend(new LedgerCost[] { new LedgerCost("gold", goldCost), new LedgerCost("iron", ironCost) }, out missing))
                {
                    message = "연구 자원 부족 (" + missing + ") · 필요 금화 " + goldCost + " · 철 " + ironCost;
                    return false;
                }
                MilitaryResearchTier++;
                tactical.BoostFriendlyMoraleNear(playerFactionIndex, new GridCoord(16, 16), 64, 15, 25);
                message = "기술 연구 완료: 군수 제련 · 병기학 Lv." + MilitaryResearchTier + " (전군 사기 +15 · 체력 정비 완료)";
                return true;
            }
            if (branchId == "civic")
            {
                if (CivicResearchTier >= 3) { message = "왕립 학술 · 시민 복지 연구가 이미 최고 단계(Lv.3)입니다."; return false; }
                int goldCost = 70 + CivicResearchTier * 35;
                const int stoneCost = 8;
                string missing;
                if (!ledger.TrySpend(new LedgerCost[] { new LedgerCost("gold", goldCost), new LedgerCost("stone", stoneCost) }, out missing))
                {
                    message = "연구 자원 부족 (" + missing + ") · 필요 금화 " + goldCost + " · 석재 " + stoneCost;
                    return false;
                }
                CivicResearchTier++;
                Happiness = Math.Min(100.0, Happiness + 10.0);
                message = "기술 연구 완료: 왕립 학술 · 시민 복지 Lv." + CivicResearchTier + " (시민 행복도 +10 상승)";
                return true;
            }
            message = "알 수 없는 기술 분야입니다.";
            return false;
        }

        public void Update(
            double dt,
            int playerFactionIndex,
            int populationUsed,
            int populationCap,
            int warFatigue,
            bool hasSanctuaryBlessing,
            IResourceLedger ledger,
            List<DirectorEvent> events,
            long tick)
        {
            if (dt <= 0.0 || ledger == null) return;

            int foodStock = ledger.Amount("food");
            UpdateFamineState(dt, foodStock, populationUsed, events, tick);
            UpdateHappiness(dt, foodStock, populationUsed, populationCap, warFatigue, hasSanctuaryBlessing);

            upkeepAccumulator += dt;
            if (upkeepAccumulator >= rules.UpkeepIntervalSeconds)
            {
                upkeepAccumulator -= rules.UpkeepIntervalSeconds;
                ProcessStructureUpkeep(ledger, events, tick);
            }

            ministerAccumulator += dt;
            if (ministerAccumulator >= rules.MinisterIntervalSeconds)
            {
                ministerAccumulator -= rules.MinisterIntervalSeconds;
                RunMinisters(playerFactionIndex, ledger, events, tick);
            }
        }

        private void UpdateFamineState(double dt, int foodStock, int populationUsed, List<DirectorEvent> events, long tick)
        {
            FamineStage before = CurrentFamineStage;

            if (populationUsed > 0 && foodStock == 0)
            {
                ConsecutiveShortfallSeconds += dt;
                if (ConsecutiveShortfallSeconds >= 20.0) CurrentFamineStage = FamineStage.Famine;
                else if (ConsecutiveShortfallSeconds >= 8.0) CurrentFamineStage = FamineStage.Rationing;
                else CurrentFamineStage = FamineStage.Watch;
            }
            else if (foodStock < rules.FoodWatchThreshold)
            {
                ConsecutiveShortfallSeconds = Math.Max(0.0, ConsecutiveShortfallSeconds - dt * 1.5);
                CurrentFamineStage = ConsecutiveShortfallSeconds >= 8.0 ? FamineStage.Rationing : FamineStage.Watch;
            }
            else
            {
                ConsecutiveShortfallSeconds = Math.Max(0.0, ConsecutiveShortfallSeconds - dt * 3.0);
                CurrentFamineStage = ConsecutiveShortfallSeconds > 1.0 ? FamineStage.Watch : FamineStage.Abundant;
            }

            if (CurrentFamineStage != before && events != null)
            {
                events.Add(new DirectorEvent(tick, DirectorEventKind.FamineStageChanged, 0, new GridCoord(0, 0), (int)CurrentFamineStage,
                    "식량 수급 단계 전환: " + FamineLabel(CurrentFamineStage)));
            }
        }

        public static string FamineShortLabel(FamineStage stage)
        {
            switch (stage)
            {
                case FamineStage.Watch: return "식량 주의";
                case FamineStage.Rationing: return "배급제";
                case FamineStage.Famine: return "기근 위기";
                default: return "식량 안정";
            }
        }

        public static string FamineLabel(FamineStage stage)
        {
            switch (stage)
            {
                case FamineStage.Watch: return "식량 주의 (비축분 감소)";
                case FamineStage.Rationing: return "비상 배급제 (생산 효율 감소 · 수입/농사 권장)";
                case FamineStage.Famine: return "기근 위기 (행복 급락 · 식량 확보 시 즉시 회복 시작)";
                default: return "식량 안정";
            }
        }

        private void UpdateHappiness(double dt, int foodStock, int popUsed, int popCap, int warFatigue, bool hasSanctuaryBlessing)
        {
            double target = 65.0 + CivicResearchTier * 5.0 + BathBonus;
            double basis=target;
            if (foodStock >= rules.FoodWatchThreshold * 2) target += 12.0;
            else if (CurrentFamineStage == FamineStage.Watch) target -= 6.0;
            else if (CurrentFamineStage == FamineStage.Rationing) target -= 18.0;
            else if (CurrentFamineStage == FamineStage.Famine) target -= 34.0;

            FoodMood=target-basis;
            basis=target;
            if (popCap > 0 && popUsed < popCap) target += 5.0;
            else if (popCap > 0 && popUsed >= popCap) target -= 6.0;

            HousingMood=target-basis;
            WarMood=-Math.Min(25.0,warFatigue*0.35);
            SanctuaryMood=hasSanctuaryBlessing?8:0;
            target+=WarMood+SanctuaryMood;

            target = Math.Max(5.0, Math.Min(100.0, target));
            HappinessTarget=target;
            double blend = Math.Min(1.0, dt * 0.12);
            Happiness += (target - Happiness) * blend;
        }

        private void ProcessStructureUpkeep(IResourceLedger ledger, List<DirectorEvent> events, long tick)
        {
            for (int i = 0; i < structures.Count; i++)
            {
                ManagedStructure s = structures[i];
                if (s.GoldMaintenance <= 0 || s.IsDestroyed) continue;

                string missing;
                if (!ledger.TrySpend(new LedgerCost[] { new LedgerCost("gold", s.GoldMaintenance) }, out missing))
                {
                    int minAllowed = s.IsCapitalCastle ? 1 : 0;
                    int nextDurability = Math.Max(minAllowed, s.Durability - (Fortified ? 6 : 12));
                    if (nextDurability != s.Durability)
                    {
                        s.Durability = nextDurability;
                        if (events != null)
                        {
                            events.Add(new DirectorEvent(tick, DirectorEventKind.BuildingDamagedByNeglect, s.BuildingId, new GridCoord(0, 0), s.Durability,
                                s.DisplayName + " 유지비 미납으로 내구도 저하 (" + s.Durability + "/" + s.MaxDurability + ")"));
                        }
                    }
                }
            }
        }

        private void RunMinisters(int playerFactionIndex, IResourceLedger ledger, List<DirectorEvent> events, long tick)
        {
            RunEconomyMinister(ledger, events, tick);
            RunDefenseMinister(playerFactionIndex, ledger, events, tick);
            RunScienceMinister(ledger, events, tick);
            RunCivicMinister(ledger, events, tick);
        }

        private void RunEconomyMinister(IResourceLedger ledger, List<DirectorEvent> events, long tick)
        {
            MinisterPolicy p = policies[(int)MinisterDepartment.Economy];
            if (!p.Enabled)
            {
                RecordReport(MinisterDepartment.Economy, tick, false, "경제 장관 위임 비활성");
                return;
            }

            for (int i = 0; i < structures.Count; i++)
            {
                ManagedStructure s = structures[i];
                if (s.Durability >= s.MaxDurability) continue;
                int woodAvailable = ledger.Amount("wood");
                if (woodAvailable - rules.RepairWoodCost < p.WoodReserveFloor)
                {
                    string holdMsg = "목재 보존선(" + p.WoodReserveFloor + ") 유지를 위해 " + s.DisplayName + " 자동 보수 보류";
                    RecordReport(MinisterDepartment.Economy, tick, false, holdMsg);
                    if (events != null)
                        events.Add(new DirectorEvent(tick, DirectorEventKind.MinisterActionBlocked, s.BuildingId, new GridCoord(0, 0), woodAvailable, holdMsg));
                    return;
                }
                string msg;
                if (RepairStructure(s.BuildingId, ledger, events, tick, out msg))
                {
                    string done = "경제 장관: " + msg;
                    RecordReport(MinisterDepartment.Economy, tick, true, done);
                    if (events != null)
                        events.Add(new DirectorEvent(tick, DirectorEventKind.MinisterActionExecuted, s.BuildingId, new GridCoord(0, 0), s.Durability, done));
                    return;
                }
            }

            RecordReport(MinisterDepartment.Economy, tick, false, "모든 시설 내구도 양호 · 생산 감시 중");
        }

        private void RunDefenseMinister(int playerFactionIndex, IResourceLedger ledger, List<DirectorEvent> events, long tick)
        {
            MinisterPolicy p = policies[(int)MinisterDepartment.Defense];
            if (!p.Enabled)
            {
                RecordReport(MinisterDepartment.Defense, tick, false, "국방 장관 위임 비활성");
                return;
            }

            IList<CombatUnit> units = tactical.Units;
            string supplyHold = null;
            for (int i = 0; i < units.Count; i++)
            {
                CombatUnit u = units[i];
                if (u.FactionIndex != playerFactionIndex || u.Hp <= 0) continue;

                if ((u.FieldRation <= 3.0 || u.Hp * 2 < u.EffectiveMaxHp) &&
                    u.Order != TacticalOrderKind.RestAndSupply &&
                    u.Order != TacticalOrderKind.Retreating)
                {
                    if (u.DirectOrder)
                    {
                        supplyHold = tactical.CanReach(u.Cell, u.HomeBaseCell)
                            ? u.Def.DisplayName + " · 직접 명령 유지, 보급 필요"
                            : u.Def.DisplayName + " · 귀환 경로 없음, 직접 명령 유지";
                        continue;
                    }
                    if (ledger.Amount("food") > p.FoodReserveFloor)
                    {
                        if (tactical.IssueRestAndSupply(playerFactionIndex, new int[] { u.Id }, u.HomeBaseCell, events, tick) == 0)
                        {
                            supplyHold = u.Def.DisplayName + " #" + u.Id + " 보급 보류 · 귀환 경로 없음";
                            continue;
                        }
                        u.MinisterSupply = true;
                        u.DirectOrder = false;
                        string supplyMsg = "국방 장관: " + u.Def.DisplayName + " #" + u.Id + " 보급·휴식 귀환 지시";
                        RecordReport(MinisterDepartment.Defense, tick, true, supplyMsg);
                        if (events != null)
                            events.Add(new DirectorEvent(tick, DirectorEventKind.MinisterActionExecuted, u.Id, u.HomeBaseCell, u.Hp, supplyMsg));
                        return;
                    }
                    supplyHold = "식량 보존선 " + p.FoodReserveFloor + " 유지 · 보급 보류";
                }

                if (u.Tier < u.Def.MaxTier)
                {
                    int ironCost, woodCost, stoneCost, foodCost, goldCost;
                    TacticalCommandSystem.BuildNextTierUpgradeCosts(u, null, out ironCost, out woodCost,
                        out stoneCost, out foodCost, out goldCost);
                    if (ledger.Amount("iron") - ironCost >= p.UpgradeIronFloor &&
                        (woodCost == 0 || ledger.Amount("wood") - woodCost >= p.WoodReserveFloor) &&
                        (foodCost == 0 || ledger.Amount("food") - foodCost >= p.FoodReserveFloor) &&
                        ledger.Amount("stone") >= stoneCost &&
                        ledger.Amount("gold") - goldCost >= p.GoldReserveFloor)
                    {
                        string upMsg;
                        if (tactical.UpgradeUnit(u.Id, ledger, events, tick, out upMsg))
                        {
                            string report = "국방 장관: 잉여 군수품으로 " + upMsg;
                            RecordReport(MinisterDepartment.Defense, tick, true, report);
                            if (events != null)
                                events.Add(new DirectorEvent(tick, DirectorEventKind.MinisterActionExecuted, u.Id, u.Cell, u.Tier, report));
                            return;
                        }
                    }
                }
            }

            RecordReport(MinisterDepartment.Defense, tick, false, supplyHold ?? "전선 병력 보급·장비 기준 충족 대기");
        }

        private void RunScienceMinister(IResourceLedger ledger, List<DirectorEvent> events, long tick)
        {
            MinisterPolicy p = policies[(int)MinisterDepartment.Science];
            if (!p.Enabled)
            {
                RecordReport(MinisterDepartment.Science, tick, false, "과학 장관 위임 비활성");
                return;
            }

            int totalTier = EconomyResearchTier + MilitaryResearchTier + CivicResearchTier;
            if (totalTier >= 9)
            {
                RecordReport(MinisterDepartment.Science, tick, false, "모든 기초 국가 연구 완료");
                return;
            }

            int cost = rules.BaseResearchGoldCost + totalTier * 35;
            int gold = ledger.Amount("gold");
            if (gold - cost < p.GoldReserveFloor)
            {
                RecordReport(MinisterDepartment.Science, tick, false,
                    "금화 보존선(" + p.GoldReserveFloor + ") 유지를 위해 연구 투자 보류 (필요 " + cost + ")");
                return;
            }

            string missing;
            if (!ledger.TrySpend(new LedgerCost[] { new LedgerCost("gold", cost) }, out missing)) return;

            string subject;
            bool harvestFirst = Mandate == ResearchMandate.Harvest && EconomyResearchTier < 3;
            bool welfareFirst = Mandate == ResearchMandate.Welfare && CivicResearchTier < 3;
            if (harvestFirst || (!welfareFirst && EconomyResearchTier <= MilitaryResearchTier && EconomyResearchTier <= CivicResearchTier && EconomyResearchTier < 3))
            {
                EconomyResearchTier++;
                subject = "윤작·수리 개량 Lv." + EconomyResearchTier;
            }
            else if (!welfareFirst && MilitaryResearchTier <= CivicResearchTier && MilitaryResearchTier < 3)
            {
                MilitaryResearchTier++;
                subject = "군수 제련 개량 Lv." + MilitaryResearchTier;
            }
            else
            {
                CivicResearchTier++;
                subject = "왕립 학술·복지 Lv." + CivicResearchTier;
            }

            string done = "과학 장관: " + subject + " 연구 완료 (금화 -" + cost + ")";
            RecordReport(MinisterDepartment.Science, tick, true, done);
            if (events != null)
                events.Add(new DirectorEvent(tick, DirectorEventKind.MinisterActionExecuted, totalTier + 1, new GridCoord(0, 0), cost, done));
        }

        private void RunCivicMinister(IResourceLedger ledger, List<DirectorEvent> events, long tick)
        {
            MinisterPolicy p = policies[(int)MinisterDepartment.Civic];
            if (!p.Enabled)
            {
                RecordReport(MinisterDepartment.Civic, tick, false, "내정 장관 위임 비활성");
                return;
            }

            if (Happiness >= 55.0)
            {
                RecordReport(MinisterDepartment.Civic, tick, false, "민심 안정 (" + Math.Round(Happiness) + "점)");
                return;
            }

            const int reliefFood = 15;
            const int reliefGold = 30;
            if (ledger.Amount("food") - reliefFood < p.FoodReserveFloor ||
                ledger.Amount("gold") - reliefGold < p.GoldReserveFloor)
            {
                RecordReport(MinisterDepartment.Civic, tick, false, "비축선 보호를 위해 민생 구휼 보류");
                return;
            }

            string missing;
            if (ledger.TrySpend(new LedgerCost[] { new LedgerCost("food", reliefFood), new LedgerCost("gold", reliefGold) }, out missing))
            {
                Happiness = Math.Min(100.0, Happiness + 12.0);
                string done = "내정 장관: 민생 구휼 집행 · 행복도 상승 (" + Math.Round(Happiness) + "점)";
                RecordReport(MinisterDepartment.Civic, tick, true, done);
                if (events != null)
                    events.Add(new DirectorEvent(tick, DirectorEventKind.MinisterActionExecuted, 0, new GridCoord(0, 0), (int)Math.Round(Happiness), done));
            }
        }

        private void RecordReport(MinisterDepartment dept, long tick, bool executed, string summary)
        {
            lastReports[(int)dept] = new MinisterReport(dept, tick, executed, summary);
        }

        public CivicMinisterSnapshot Capture()
        {
            var sArr = new ManagedStructureSnapshot[structures.Count];
            for (int i = 0; i < structures.Count; i++)
            {
                ManagedStructure s = structures[i];
                sArr[i] = new ManagedStructureSnapshot
                {
                    BuildingId = s.BuildingId,
                    DisplayName = s.DisplayName,
                    IsCapitalCastle = s.IsCapitalCastle,
                    MaxDurability = s.MaxDurability,
                    GoldMaintenance = s.GoldMaintenance,
                    Durability = s.Durability
                };
            }

            var pArr = new MinisterPolicy[4];
            for (int i = 0; i < 4; i++)
            {
                MinisterPolicy p = policies[i];
                pArr[i] = new MinisterPolicy
                {
                    Department = p.Department,
                    Enabled = p.Enabled,
                    GoldReserveFloor = p.GoldReserveFloor,
                    FoodReserveFloor = p.FoodReserveFloor,
                    WoodReserveFloor = p.WoodReserveFloor,
                    UpgradeIronFloor = p.UpgradeIronFloor
                };
            }

            return new CivicMinisterSnapshot
            {
                Happiness = Happiness,
                Famine = (int)CurrentFamineStage,
                ShortfallSeconds = ConsecutiveShortfallSeconds,
                EconomyResearchTier = EconomyResearchTier,
                Mandate = Mandate,
                MilitaryResearchTier = MilitaryResearchTier,
                CivicResearchTier = CivicResearchTier,
                UpkeepAccumulator = upkeepAccumulator,
                MinisterAccumulator = ministerAccumulator,
                Structures = sArr,
                Policies = pArr,
                LastReports = (MinisterReport[])lastReports.Clone()
            };
        }

        public void Restore(CivicMinisterSnapshot save)
        {
            if (save == null ||
                !DirectorValidation.IsFinite(save.Happiness) || save.Happiness < 0.0 || save.Happiness > 100.0 ||
                !Enum.IsDefined(typeof(FamineStage), save.Famine) ||
                !DirectorValidation.IsFiniteNonNegative(save.ShortfallSeconds) ||
                !Enum.IsDefined(typeof(ResearchMandate), save.Mandate) ||
                save.EconomyResearchTier < 0 || save.EconomyResearchTier > 3 ||
                save.MilitaryResearchTier < 0 || save.MilitaryResearchTier > 3 ||
                save.CivicResearchTier < 0 || save.CivicResearchTier > 3 ||
                !DirectorValidation.IsFiniteNonNegative(save.UpkeepAccumulator) ||
                !DirectorValidation.IsFiniteNonNegative(save.MinisterAccumulator) ||
                save.Structures == null || save.Policies == null || save.Policies.Length != 4 ||
                save.LastReports == null || save.LastReports.Length != 4)
            {
                throw new ArgumentException("Invalid civic/minister snapshot.");
            }

            structures.Clear();
            structureById.Clear();
            for (int i = 0; i < save.Structures.Length; i++)
            {
                ManagedStructureSnapshot s = save.Structures[i];
                if (s == null || s.BuildingId <= 0 || structureById.ContainsKey(s.BuildingId) ||
                    s.MaxDurability < 10 || s.Durability < (s.IsCapitalCastle ? 1 : 0) || s.Durability > s.MaxDurability ||
                    s.GoldMaintenance < 0)
                {
                    throw new ArgumentException("Invalid saved managed structure.");
                }
                var m = new ManagedStructure(s.BuildingId, s.DisplayName, s.IsCapitalCastle, s.MaxDurability, s.GoldMaintenance)
                {
                    Durability = s.Durability
                };
                structures.Add(m);
                structureById.Add(m.BuildingId, m);
            }

            for (int i = 0; i < 4; i++)
            {
                MinisterPolicy p = save.Policies[i];
                if (p == null || (int)p.Department != i ||
                    p.GoldReserveFloor < 0 || p.FoodReserveFloor < 0 || p.WoodReserveFloor < 0 || p.UpgradeIronFloor < 0)
                    throw new ArgumentException("Invalid saved minister policy.");
                policies[i] = new MinisterPolicy
                {
                    Department = p.Department,
                    Enabled = p.Enabled,
                    GoldReserveFloor = p.GoldReserveFloor,
                    FoodReserveFloor = p.FoodReserveFloor,
                    WoodReserveFloor = p.WoodReserveFloor,
                    UpgradeIronFloor = p.UpgradeIronFloor
                };
                lastReports[i] = save.LastReports[i];
            }

            Happiness = save.Happiness;
            CurrentFamineStage = (FamineStage)save.Famine;
            ConsecutiveShortfallSeconds = save.ShortfallSeconds;
            EconomyResearchTier = save.EconomyResearchTier;
            Mandate = save.Mandate;
            MilitaryResearchTier = save.MilitaryResearchTier;
            CivicResearchTier = save.CivicResearchTier;
            upkeepAccumulator = save.UpkeepAccumulator;
            ministerAccumulator = save.MinisterAccumulator;
        }
    }
}
