using System.Collections.Generic;
using LivingNation.Core;
using LivingNation.ZeldaDirector;

namespace LivingNation.Core.Sim
{
    public sealed partial class IntegratedWorld
    {
        private readonly List<int> frontierUnits = new List<int>();
        public string DirectionReport { get; private set; }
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
            DirectionReport = direction == RealmDirection.Manual ? "자동 집행 중지" : "다음 국정 회의에서 집행합니다.";
        }
        private void RunRealmDirection()
        {
            FoodRecipe recipe = System.Array.Find(Definition.recipes, r => r.race == Player.Race.id);
            if (recipe == null) return;
            var city = Player.City;
            Building farm = null;
            foreach (var b in city.Buildings)
                if (Definition.Recipe(b.Def.Id) != null) { farm = b; break; }
            if (farm == null)
            {
                GridCoord home = director.Hero.CastleCell;
                var def = city.Definitions.FindBuilding(recipe.building);
                string missing;
                if (!city.Stock.CanAfford(def.Cost, out missing)) { DirectionReport = "식량 시설 건설 대기 · " + missing; return; }
                for (int radius = 1; radius < System.Math.Max(city.Map.Width, city.Map.Height); radius++)
                for (int y = -radius; y <= radius; y++)
                for (int x = -radius; x <= radius; x++)
                {
                    if (System.Math.Max(System.Math.Abs(x), System.Math.Abs(y)) != radius) continue;
                    var cell = new Cell(home.X + x, home.Y + y);
                    if (!city.PlaceBuildingAuto(recipe.building, cell).Success) continue;
                    DirectionReport = def.DisplayName + " 건설 착수";
                    return;
                }
                DirectionReport = "건설 대기 · 빈 부지와 작업자를 확인하세요.";
                return;
            }
            if (!farm.Completed) { DirectionReport = farm.Def.DisplayName + " 건설 중"; return; }
            var activeRecipe = Definition.Recipe(farm.Def.Id);
            if (!Player.Race.automaticLabor && AssignedWorkers(Player, farm.Id) < activeRecipe.minimumWorkers)
                DirectionReport = AssignWorkers(farm.Id, 1);
            if (TickCount % 100 == 0 && AssignedWorkers(Player, farm.Id) >= activeRecipe.minimumWorkers)
            {
                string material = city.Stock.Amount("wood") < 40 ? "wood" : "iron";
                foreach (var worker in city.Units)
                {
                    if (!worker.Def.CanGather || worker.State != UnitState.Idle || worker.CarryAmount != 0) continue;
                    foreach (var node in city.Nodes)
                        if (node.Def.Id == material && node.Remaining > 0 && city.Gather(new[] { worker.Id }, node.Id).Success) break;
                    break;
                }
            }
            if (TickCount % 200 == 0 && director.RaceTechnology < 2)
            {
                int price = director.RaceTechnology == 0 ? 80 : 140;
                int floor = director.Civic.GetPolicy(MinisterDepartment.Science).GoldReserveFloor;
                string missing;
                if (city.Stock.Amount("gold") - price >= floor &&
                    city.Stock.TrySpend(new[] { new ResourceAmount("gold", price) }, out missing))
                {
                    director.RaceTechnology++;
                    DirectionReport = director.RaceTechnology == 1 ? HeritageStudy + " 연구 완료" : NationalRecruit.DisplayName + " 소집 해금";
                    return;
                }
            }
            if (director.Direction == RealmDirection.Prosperity)
            {
                if (TickCount % 150 == 0) { ConductFrontierTrade(); return; }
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
            director.Tactical.CollectFactionUnitIds(PlayerIndex, frontierUnits);
            var recruit = NationalRecruit;
            var policy = director.Civic.GetPolicy(MinisterDepartment.Defense);
            int targetStrength = director.RaceTechnology >= 2 ? 5 : 4;
            if (frontierUnits.Count < targetStrength && city.Stock.Amount("gold") - recruit.RecruitGoldCost >= policy.GoldReserveFloor &&
                city.Stock.Amount("iron") - recruit.RecruitIronCost >= policy.UpgradeIronFloor &&
                city.Stock.Amount("food") - recruit.RecruitFoodCost >= policy.FoodReserveFloor)
            {
                CombatUnit unit;
                string msg;
                GridCoord spawn = FindSpawnNearCastle();
                if (director.Tactical.RecruitPlayerCombatUnit(PlayerIndex, Player.Race.id, spawn, spawn, playerDirectorLedger,
                    null, director.TickCount, out unit, out msg, director.RaceTechnology >= 2))
                { frontierUnits.Add(unit.Id); DirectionReport = msg; }
            }
            foreach (var zone in director.Tactical.Zones)
            {
                if (zone.OwnerFaction == PlayerIndex) continue;
                frontierUnits.RemoveAll(id => {
                    var u = director.Tactical.FindUnit(id);
                    return u.Order != TacticalOrderKind.Idle && u.Order != TacticalOrderKind.DefendPost &&
                        !(u.Order == TacticalOrderKind.CaptureZone && !u.OrderCell.Equals(zone.Center));
                });
                if (frontierUnits.Count > 0 && director.Tactical.IssueCaptureZone(PlayerIndex, frontierUnits, zone.Center, zone.Radius, null, director.TickCount) > 0)
                    DirectionReport = zone.Name + " 확보 작전";
                break;
            }
        }
        private void ConductFrontierTrade()
        {
            if (Relationships.Count == 0) return;
            var partner = Relationships[(int)((TickCount / 150 - 1) % Relationships.Count)];
            string reason;
            if (!partner.TradeTreaty)
            {
                NegotiateTreaty(partner.Other, true, out reason);
            }
            else
            {
                bool buyIron = Player.Race.id == "elf";
                bool buyFood = Player.Race.id == "zerg";
                string give = buyIron ? "gold" : buyFood ? "iron" : "food";
                int amount = buyIron ? 12 : buyFood ? 4 : 20;
                var policy = director.Civic.GetPolicy(MinisterDepartment.Defense);
                int floor = buyIron ? policy.GoldReserveFloor : buyFood ? policy.UpgradeIronFloor : policy.FoodReserveFloor;
                if (Player.City.Stock.Amount(give) - amount < floor) { DirectionReport = "교역 보류 · 국가 비축분 보호"; return; }
                bool druid = Player.Race.id == "druid";
                Trade(partner.Other, give, amount, buyIron ? "iron" : buyFood ? "food" : druid ? "stone" : "gold",
                    buyIron ? 3 : buyFood ? 15 : druid ? 10 : 9, out reason);
            }
            DirectionReport = Nation(partner.Other).Leader.name + " · " + reason;
        }
    }
}
