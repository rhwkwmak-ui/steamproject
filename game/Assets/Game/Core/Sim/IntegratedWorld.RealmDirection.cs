using System.Collections.Generic;
using LivingNation.Core;
using LivingNation.ZeldaDirector;

namespace LivingNation.Core.Sim
{
    public sealed partial class IntegratedWorld
    {
        private readonly List<int> frontierUnits = new List<int>();
        public string DirectionReport { get; private set; }
        public string TradeReport { get; private set; }
        public string HarvestForecast()
        {
            double next = double.MaxValue;
            int output = 0;
            string waiting = "식량 시설 필요";
            foreach (var building in Player.City.Buildings)
            {
                if (!building.Completed && building.Def.Id=="sun_garden")
                    waiting=building.Def.DisplayName+" 공사 "+(int)(building.BuildFraction*100)+"%";
                if (building.Completed && building.Def.Id == "sun_garden")
                {
                    double due = 12 - building.ProductionProgress;
                    if (due <= next)
                    {
                        if (due < next) output = 0;
                        next = due;
                        output += HarvestWithBlessing(Player,8);
                    }
                    continue;
                }
                var recipe = Definition.Recipe(building.Def.Id);
                if (recipe == null) continue;
                if (!building.Completed)
                {
                    waiting = building.Def.DisplayName + " 공사 " + (int)(building.BuildFraction * 100) + "%";
                    continue;
                }
                int workers = Player.Race.automaticLabor ? recipe.maximumWorkers : AssignedWorkers(Player, building.Id);
                if (workers < recipe.minimumWorkers)
                {
                    waiting = building.Def.DisplayName + " · 일꾼 " + (recipe.minimumWorkers - workers) + "명 필요";
                    continue;
                }
                double seconds = recipe.seconds - building.ProductionProgress;
                if (seconds > next) continue;
                if (seconds < next) output = 0;
                next = seconds;
                output += ProductionSystem.Yield(this, Player, building, recipe, workers);
            }
            if (output == 0) return waiting;
            var stock = Player.City.Stock;
            int space = stock.Capacity("food") - stock.Amount("food");
            if (space == 0) return "식량 창고 가득 참 · 저장고 필요";
            return "다음 수확   " + System.Math.Ceiling(next) + "초 후  +" + System.Math.Min(space, output)
                + (space < output ? " · 창고 부족" : "");
        }

        public int HarvestBonusPercent { get { return (int)System.Math.Round((HeritageYield - 1) * 100); } }

        public bool IsReserved(ReservedDuty duty)
        {
            return (director.ReservedDuties & duty) != 0;
        }

        public void ToggleReservedDuty(ReservedDuty duty)
        {
            if (!HasDirector || !System.Enum.IsDefined(typeof(ReservedDuty), duty) || duty == ReservedDuty.None) return;
            director.ReservedDuties ^= duty;
        }
        public string HeritageStudy
        {
            get
            {
                switch (Player.Race.id)
                {
                    case "elf": return "달빛 관개";
                    case "druid": return "세계수 접목";
                    case "zerg": return "영양낭 배양";
                    default: return "윤작 농법";
                }
            }
        }
        private double HeritageYield
        {
            get
            {
                switch (Player.Race.id)
                {
                    case "elf": return 1.25;
                    case "druid": return 1.30;
                    case "zerg": return 1.15;
                    default: return 1.20;
                }
            }
        }
        public CombatUnitDef NationalRecruit
        {
            get { return director.RaceTechnology >= 2 ? directorRules.FindCombatUnit(Player.Race.id + "_elite") : directorRules.FindCombatUnitForRace(Player.Race.id); }
        }
        public void SetRealmDirection(RealmDirection direction)
        {
            if (!HasDirector || !System.Enum.IsDefined(typeof(RealmDirection), direction)) return;
            director.Direction = direction;
            TradeReport = null;
            DirectionReport = direction == RealmDirection.Manual ? "자동 집행 중지" : "다음 국정 회의에서 집행합니다.";
        }
        private void GatherForCouncil(string material)
        {
            var city = Player.City;
            foreach (var worker in city.Units)
            {
                if (!worker.Def.CanGather || worker.State != UnitState.Idle || worker.CarryAmount != 0) continue;
                foreach (var node in city.Nodes)
                    if (node.Def.Id == material && node.Remaining > 0 &&
                        city.Gather(new[] { worker.Id }, node.Id).Success) return;
            }
        }

        private void BuildFoodSite(FoodRecipe recipe)
        {
            var city = Player.City;
            var def = city.Definitions.FindBuilding(recipe.building);
            var policy = director.Civic.GetPolicy(MinisterDepartment.Economy);
            foreach (var cost in def.Cost)
            {
                int floor = cost.ResourceId == "wood" ? policy.WoodReserveFloor : 0;
                if (city.Stock.Amount(cost.ResourceId) - cost.Amount >= floor) continue;
                DirectionReport = def.DisplayName + " 대기 · " + city.Definitions.FindResource(cost.ResourceId).DisplayName
                    + " " + (cost.Amount + floor - city.Stock.Amount(cost.ResourceId)) + " 부족";
                GatherForCouncil(cost.ResourceId);
                return;
            }
            var home = director.Hero.CastleCell;
            double bestBonus = -1;
            int nearest = int.MaxValue;
            Cell site = default(Cell);
            for (int y = 0; y <= city.Map.Height - def.Size; y++)
            for (int x = 0; x <= city.Map.Width - def.Size; x++)
            {
                int distance = System.Math.Abs(x - home.X) + System.Math.Abs(y - home.Y);
                var cell = new Cell(x, y);
                if (city.ValidatePlacement(def, cell) != CommandError.None) continue;
                double bonus = FoodSiteBonus(Player, cell, def.Size);
                if (bonus < bestBonus || (bonus == bestBonus && distance >= nearest)) continue;
                if (city.ValidateAutoPlacement(def, cell) != CommandError.None) continue;
                nearest = distance;
                bestBonus = bonus;
                site = cell;
            }
            if (bestBonus < 0 || !city.PlaceBuildingAuto(recipe.building, site).Success)
            {
                DirectionReport = "건설 대기 · 빈 부지와 작업자를 확인하세요.";
                return;
            }
            DirectionReport = def.DisplayName + " 건설 착수" +
                (bestBonus > 0 ? " · 입지 +" + System.Math.Round(bestBonus * 100) + "%" : "");
        }

        private void RunRealmDirection()
        {
            FoodRecipe recipe = System.Array.Find(Definition.recipes, r => r.race == Player.Race.id);
            if (recipe == null) return;
            var city = Player.City;
            bool shortage = city.Stock.Amount("food") < Definition.diplomacy.foodShortage;
            if (!IsReserved(ReservedDuty.Trade) && TickCount % 150 == 0 &&
                (shortage || director.Direction == RealmDirection.Prosperity))
                ConductFrontierTrade(shortage);
            Building farm = null;
            int farms = 0;
            foreach (var building in city.Buildings)
            {
                if (Definition.Recipe(building.Def.Id) == null) continue;
                farms++;
                if (farm == null || !farm.Completed) farm = building;
            }
            if (farm == null)
            {
                BuildFoodSite(recipe);
                return;
            }
            if (!farm.Completed) return;
            var activeRecipe = Definition.Recipe(farm.Def.Id);
            if (!Player.Race.automaticLabor)
            {
                foreach (var facility in city.Buildings)
                {
                    if (!facility.Completed) continue;
                    var production = Definition.Recipe(facility.Def.Id);
                    if (production == null || AssignedWorkers(Player, facility.Id) >= production.minimumWorkers) continue;
                    DirectionReport = facility.Def.DisplayName + " · " + AssignWorkers(facility.Id, 1);
                }
                if (shortage && AssignedWorkers(Player, farm.Id) < activeRecipe.maximumWorkers)
                    DirectionReport = "식량 긴급 증산 · " + AssignWorkers(farm.Id, 1);
            }
            bool diversify = Player.Race.diversityBonus > 0 && farms == 1 &&
                director.Direction == RealmDirection.Prosperity && !shortage;
            if (diversify && TickCount % 100 == 0)
            {
                foreach (var alternative in Definition.recipes)
                {
                    if (alternative.race != Player.Race.id || alternative.building == farm.Def.Id) continue;
                    BuildFoodSite(alternative);
                    break;
                }
            }
            if (!diversify && TickCount % 100 == 0 && AssignedWorkers(Player, farm.Id) >= activeRecipe.minimumWorkers)
            {
                string material = city.Stock.Amount("wood") < 40 ? "wood" : "iron";
                if (Player.Race.id == "druid" && city.Stock.Amount("stone") < 30 && city.Stock.Amount("wood") >= 40)
                    material = "stone";
                GatherForCouncil(material);
            }
            if (!IsReserved(ReservedDuty.Research) && TickCount % 200 == 0)
                ResearchFrontierTechnology();
            if (director.Direction == RealmDirection.Prosperity)
            {
                if (IsReserved(ReservedDuty.Hero)) return;
                var hero = city.LeaderHero;
                if (hero == null || hero.State != UnitState.Idle || director.Hero.IsRecovering) return;
                foreach (var site in director.Hero.Landmarks)
                {
                    if (site.Cleared || site.Def.Kind != LandmarkKind.AncientRuin) continue;
                    if (director.Hero.Cell.DistanceSquared(site.Cell) <= 16)
                    {
                        string msg;
                        director.Hero.InteractLandmark(site.Id, playerDirectorLedger, null, director.TickCount, out msg);
                        DirectionReport = msg;
                    }
                    else if (city.MoveUnits(new[] { hero.Id }, new Cell(site.Cell.X, site.Cell.Y)).Success)
                        DirectionReport = "탐험대가 고대 대장간으로 출발했습니다.";
                    break;
                }
                return;
            }
            if (IsReserved(ReservedDuty.Army)) return;
            if (shortage)
            {
                DirectionReport = "식량 부족 · 신규 소집과 출병 보류";
                return;
            }
            DispatchFrontierArmy();
        }

        private void ResearchFrontierTechnology()
        {
            bool harvest = !director.HarvestResearched;
            if (!harvest && director.RaceTechnology >= 2) return;
            var stock = Player.City.Stock;
            var science = director.Civic.GetPolicy(MinisterDepartment.Science);
            var defense = director.Civic.GetPolicy(MinisterDepartment.Defense);
            int cost = harvest ? HarvestGoldCost : EliteUnlockGoldCost;
            if (stock.Amount("gold") - cost < science.GoldReserveFloor ||
                (harvest && stock.Amount("food") - HarvestFoodCost < System.Math.Max(science.FoodReserveFloor, defense.FoodReserveFloor)) ||
                (!harvest && stock.Amount("iron") - EliteUnlockIronCost < System.Math.Max(science.UpgradeIronFloor, defense.UpgradeIronFloor)))
            {
                DirectionReport = "연구 대기 · 비축분 보호";
                return;
            }
            string message;
            TryResearchTechnology(harvest ? "heritage" : "elite", out message);
            DirectionReport = message;
        }

        private void DispatchFrontierArmy()
        {
            var army = director.Tactical;
            army.CollectFactionUnitIds(PlayerIndex, frontierUnits);
            int melee = 0, ranged = 0, elite = 0;
            foreach (int id in frontierUnits)
            {
                var role = army.FindUnit(id).Def.Role;
                if (role == CombatUnitRole.Melee) melee++;
                else if (role == CombatUnitRole.Ranged) ranged++;
                else elite++;
            }

            // Maintain a screen and a firing line before spending the last slot on a specialist.
            int target = director.RaceTechnology >= 2 ? 5 : 4;
            if (frontierUnits.Count < target)
            {
                CombatUnitRole role;
                if (melee == 0) role = CombatUnitRole.Melee;
                else if (ranged == 0) role = CombatUnitRole.Ranged;
                else if (director.RaceTechnology >= 2 && elite == 0) role = CombatUnitRole.Elite;
                else if (Player.Race.id == "elf") role = CombatUnitRole.Ranged;
                else if (Player.Race.id == "zerg") role = CombatUnitRole.Melee;
                else role = melee <= ranged ? CombatUnitRole.Melee : CombatUnitRole.Ranged;
                RecruitFrontierUnit(role);
            }

            foreach (var zone in army.Zones)
            {
                if (zone.OwnerFaction == PlayerIndex) continue;
                frontierUnits.RemoveAll(id => {
                    var unit = army.FindUnit(id);
                    if (unit.DirectOrder) return true;
                    if (unit.Order == TacticalOrderKind.RestAndSupply)
                        return unit.Hp < unit.EffectiveMaxHp || unit.FieldRation < unit.EffectiveMaxRation * 0.75;
                    if (unit.Order == TacticalOrderKind.CaptureZone)
                        return unit.OrderCell.Equals(zone.Center);
                    return unit.Order != TacticalOrderKind.Idle && unit.Order != TacticalOrderKind.DefendPost;
                });
                int sent = army.IssueCaptureZone(PlayerIndex, frontierUnits, zone.Center, zone.Radius, null, director.TickCount, true);
                if (sent > 0) DirectionReport = zone.Name + " · " + sent + "기 출동";
                break;
            }
        }

        private void RecruitFrontierUnit(CombatUnitRole role)
        {
            var recruit = directorRules.FindCombatUnitByRole(Player.Race.id, role);
            var policy = director.Civic.GetPolicy(MinisterDepartment.Defense);
            var stock = Player.City.Stock;
            if (stock.Amount("gold") - recruit.RecruitGoldCost < policy.GoldReserveFloor ||
                stock.Amount("iron") - recruit.RecruitIronCost < policy.UpgradeIronFloor ||
                stock.Amount("food") - recruit.RecruitFoodCost < policy.FoodReserveFloor ||
                (recruit.RecruitWoodCost > 0 && stock.Amount("wood") - recruit.RecruitWoodCost < policy.WoodReserveFloor))
            {
                DirectionReport = recruit.DisplayName + " 대기 · 군수 비축분 보호";
                return;
            }
            var spawn = FindSpawnNearCastle();
            CombatUnit unit;
            string message;
            if (director.Tactical.RecruitPlayerCombatUnitByRole(PlayerIndex, Player.Race.id, role, spawn, spawn,
                playerDirectorLedger, null, director.TickCount, out unit, out message))
                frontierUnits.Add(unit.Id);
            DirectionReport = message;
        }

        private void ConductFrontierTrade(bool shortage)
        {
            if (Relationships.Count == 0) return;
            var stock = Player.City.Stock;
            var policy = director.Civic.GetPolicy(MinisterDepartment.Economy);
            var defense = director.Civic.GetPolicy(MinisterDepartment.Defense);
            string give = "food", take = "gold";
            int amount = 20, count = 9;
            if (shortage) { give = "gold"; amount = 18; take = "food"; count = 20; }
            else if (Player.Race.id == "elf") { give = "gold"; amount = 12; take = "iron"; count = 3; }
            else if (Player.Race.id == "zerg") { give = "iron"; amount = 4; take = "food"; count = 15; }
            else if (Player.Race.id == "druid") { take = "stone"; count = 10; }

            int floor = give == "gold" ? System.Math.Max(policy.GoldReserveFloor, defense.GoldReserveFloor) :
                give == "iron" ? System.Math.Max(policy.UpgradeIronFloor, defense.UpgradeIronFloor) :
                System.Math.Max(Definition.diplomacy.foodShortage, System.Math.Max(policy.FoodReserveFloor, defense.FoodReserveFloor));
            if (stock.Amount(give) - amount < floor || stock.Capacity(take) - stock.Amount(take) < count)
            {
                TradeReport = "교역 대기 · 비축량 또는 창고 한도";
                return;
            }

            DiplomaticRelationship best = null, treaty = null;
            int bestScore = int.MinValue, treatyScore = int.MinValue;
            string reason;
            foreach (var relation in Relationships)
            {
                int other = relation.OtherIndex;
                if (DiplomacyEngine.TradeBlocked(this, PlayerIndex, other, out reason)) continue;
                var partner = Nations[other].City.Stock;
                if (partner.Amount(take) < count || partner.Capacity(give) - partner.Amount(give) < amount) continue;
                if (take == "food" && partner.Amount("food") - count < Definition.diplomacy.foodShortage) continue;
                int score = relation.Trust + relation.Friendship - relation.Tension;
                if (give == "food" && relation.PendingFoodRequest) score += 100;
                if (relation.TradeTreaty) score += 30;
                if (!relation.TradeTreaty && !shortage)
                {
                    if (score > treatyScore && TickCount - relation.LastTreatyChange >= Definition.treatyCooldownTicks &&
                        DiplomacyEngine.Evaluate(this, other, PlayerIndex, TreatyKind.Trade, out reason))
                    { treaty = relation; treatyScore = score; }
                    continue;
                }
                if (HasCouncil && AssessOffer(PlayerIndex, other, give, amount, take, count).Decision != OfferDecision.Accept) continue;
                if (score > bestScore) { best = relation; bestScore = score; }
            }

            if (treaty != null && (best == null || TickCount % 600 == 0))
            {
                bool signed = NegotiateTreaty(treaty.Other, true, out reason);
                TradeReport = NationLabel(treaty.OtherIndex) + " · " + (signed ? "무역협정 체결" : reason);
                return;
            }
            if (best == null)
            {
                TradeReport = shortage ? "긴급 수입 대기 · 식량을 내줄 나라 없음" : "교역 대기 · 협정과 거래 조건 확인 중";
                return;
            }
            bool traded = Trade(best.Other, give, amount, take, count, out reason);
            TradeReport = NationLabel(best.OtherIndex) + " · " + (traded ?
                Player.City.Definitions.FindResource(give).DisplayName + " " + amount + " → " +
                Player.City.Definitions.FindResource(take).DisplayName + " " + count : reason);
        }
    }
}
