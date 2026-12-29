using System;
using System.Collections.Generic;

namespace LivingNation.Core.Sim
{
    // Progress of one foreign realm. stage: 0 hamlet, 1 village, 2 town, 3 city, 4 great city.
    [Serializable] public sealed class NeighborLife { public int stage, hungry, lost; public string plan; }

    // Foreign realms grow with the player's own commands and costs: they gather wood, raise homes and
    // food sites, train citizens, stall during wars and lose people to hunger or exhausting wars.
    // One nation plans every PlanTicks, in turn, so the cost never lands on a single tick.
    internal static class NeighborGrowth
    {
        internal const int PlanTicks = 100;
        internal const int MinimumPeople = 3;
        private static readonly int[] StageSize = { 0, 6, 10, 14, 20 };
        private static readonly string[] StageNames = { "작은 정착지", "마을", "읍", "도시", "대도시" };
        internal const int TopStage = 4;

        internal static string StageName(int stage) { return StageNames[Math.Max(0, Math.Min(TopStage, stage))]; }
        internal static int StageOf(int people)
        { int s = 0; for (int i = 1; i < StageSize.Length; i++) if (people >= StageSize[i]) s = i; return s; }

        // Experimental size goals by ruling style; not a confirmed balance rule.
        internal static int Goal(IntegratedWorld w, int n)
        {
            // A settled realm still gains one household every four days, so the map keeps shifting.
            int later = Math.Min(8, w.DayOf(w.TickCount) / 4);
            if (!w.HasCouncil) return 12 + later;
            return later + StyleGoal(w.StyleOf(n));
        }
        private static int StyleGoal(CourtStyle style)
        {
            switch (style)
            {
                case CourtStyle.Sejong: return 16;
                case CourtStyle.Medici: return 15;
                case CourtStyle.LiuBei: return 14;
                case CourtStyle.Bismarck: return 13;
                case CourtStyle.CaoCao: return 13;
                default: return 11;
            }
        }

        internal static void Plan(IntegratedWorld w, int n, NeighborLife life)
        {
            var nation = w.Nations[n]; var city = nation.City; var stock = city.Stock;
            Happening(w, n);
            if (Shrink(w, n, life)) return;
            PutToWork(city);
            if (w.Diplomacy.ActiveWars(n) > 0) { life.plan = "전쟁을 치르느라 성장을 멈춤"; return; }
            if (w.Rebuilding(n)) { life.plan = "전쟁의 피해를 복구하는 중"; return; }
            foreach (var b in city.Buildings) if (!b.Completed) { life.plan = b.Def.DisplayName + " 짓는 중"; return; }

            int people = city.PopulationUsed, farms = 0;
            foreach (var b in city.Buildings) if (w.Definition.Recipe(b.Def.Id) != null) farms++;
            if (farms == 0 || (farms == 1 && people >= 10))
            {
                string site = null;
                foreach (var r in w.Definition.recipes)
                    if (r.race == nation.Race.id && (site == null || !Has(city, r.building))) site = r.building;
                life.plan = Build(city, nation.Race, site) ? "식량 시설을 늘리는 중" : "식량 시설을 지을 목재를 모으는 중";
                return;
            }
            if (people >= Goal(w, n)) { life.plan = "안정된 살림을 꾸리는 중"; return; }
            if (people + 1 > city.PopulationCap)
            {
                life.plan = Build(city, nation.Race, "house") ? "새 집을 짓는 중" : "집 지을 목재를 모으는 중";
                return;
            }
            if (stock.Amount("food") < w.Definition.diplomacy.foodShortage * 2) { life.plan = "식량을 비축하는 중"; return; }
            foreach (var b in city.Buildings)
            {
                if (!b.Completed || b.Def.TrainsUnitId == null || b.QueuedUnits > 0) continue;
                life.plan = city.TrainUnit(b.Id).Success ? "새 주민을 맞이하는 중" : "새 주민을 맞을 목재를 모으는 중";
                return;
            }
        }

        // Hunger in consecutive plans or an exhausting war drives one citizen away.
        private static bool Shrink(IntegratedWorld w, int n, NeighborLife life)
        {
            var city = w.Nations[n].City;
            life.hungry = city.Stock.Amount("food") == 0 ? Math.Min(100, life.hungry + 1) : 0;
            bool worn = w.Diplomacy.ActiveWars(n) > 0 && w.Diplomacy.Weariness(n) >= w.Definition.diplomacy.peaceWeariness;
            if ((life.hungry < 2 && !worn) || city.PopulationUsed <= MinimumPeople) return false;
            if (!Leave(city)) return false;
            life.lost++; life.hungry = 0;
            life.plan = worn ? "전쟁을 피해 주민이 떠나는 중" : "굶주림을 피해 주민이 떠나는 중";
            w.RecordDeparture(n, worn);
            return true;
        }

        // Once a day a foreign realm may have a stroke of luck or a setback of its own. The roll depends only
        // on seed, realm and day: no saved state, and it never touches the player's random streams or stock.
        private static void Happening(IntegratedWorld w, int n)
        {
            int day = w.DayOf(w.TickCount);
            if (day < 3 || day == w.DayOf(w.TickCount - PlanTicks * w.Nations.Count)) return;
            uint roll = unchecked((uint)w.LifeSeed * 2654435761u ^ (uint)(n + 1) * 2246822519u ^ (uint)day * 3266489917u);
            roll ^= roll >> 15; roll = unchecked(roll * 2246822519u); roll ^= roll >> 13;
            if (roll % 100 >= 20) return;
            var city = w.Nations[n].City; var stock = city.Stock; string name = w.NationLabel(n);
            switch ((roll >> 8) % 5)
            {
                case 0:
                    stock.Deposit("food", 80);
                    w.RecordHappening(n, "NeighborHarvest", name + "에 풍년이 들었습니다. 곳간이 넉넉해졌습니다."); return;
                case 1:
                    stock.Deposit("iron", 60);
                    w.RecordHappening(n, "NeighborOre", name + "의 산에서 새 철맥이 발견되었습니다. 군비가 늘고 있습니다."); return;
                case 2:
                    for (int other = 0; other < w.Nations.Count; other++) if (other != n) DiplomacyEngine.Opinion(w, other, n, 2);
                    w.RecordHappening(n, "NeighborFestival", name + "에서 큰 축제가 열렸습니다. 여러 나라의 손님이 다녀갔습니다."); return;
                case 3:
                    int food = stock.Amount("food") / 2; string missing;
                    if (food < 20 || !stock.TrySpend(new[] { new ResourceAmount("food", food) }, out missing)) return;
                    w.RecordHappening(n, "NeighborDrought", name + "에 가뭄이 들어 곳간의 절반이 비었습니다."); return;
                default:
                    if (city.PopulationUsed < 8 || !Leave(city) || !Leave(city)) return;
                    w.RecordHappening(n, "NeighborPlague", name + "에 돌림병이 돌아 주민이 줄었습니다."); return;
            }
        }

        private static bool Leave(GameSimulation city)
        {
            Unit leaver = null;
            foreach (var u in city.Units) if (!u.Def.IsLeaderHero && u.ProductionBuildingId == 0) leaver = u;
            return leaver != null && city.RemoveUnit(leaver.Id).Success;
        }

        private static bool Has(GameSimulation city, string id)
        { foreach (var b in city.Buildings) if (b.Def.Id == id) return true; return false; }

        private static void PutToWork(GameSimulation city)
        {
            int wood = 0;
            foreach (var u in city.Units) if (u.GatherResourceId == "wood") wood++;
            // Keep some trees standing: enough stock means no more felling.
            if (wood >= 3 || city.Stock.Amount("wood") >= 300) return;
            foreach (var u in city.Units)
            {
                if (u.Def.IsLeaderHero || !u.Def.CanGather || u.State != UnitState.Idle || u.CarryAmount != 0) continue;
                city.SendToGather(u, "wood");
                return;
            }
        }

        private static bool Build(GameSimulation city, RaceRule race, string id)
        {
            var def = city.Definitions.FindBuilding(id); string missing;
            if (def == null || city.Buildings.Count == 0 || !city.Stock.CanAfford(def.Cost, out missing)) return false;
            if (!race.selfConstruction || race.consumeBuilder) city.FreeBuilder();
            var seat = city.Buildings[0].Origin;
            for (int radius = 3; radius < city.Map.Width; radius++)
                for (int y = seat.Y - radius; y <= seat.Y + radius; y++)
                    for (int x = seat.X - radius; x <= seat.X + radius; x++)
                    {
                        if (Math.Abs(x - seat.X) != radius && Math.Abs(y - seat.Y) != radius) continue;
                        var cell = new Cell(x, y);
                        if (city.ValidateAutoPlacement(def, cell) == CommandError.None) return city.PlaceBuildingAuto(id, cell).Success;
                    }
            return false;
        }
    }

    public sealed partial class GameSimulation
    {
        internal bool SendToGather(Unit unit, string resource)
        {
            unit.ClearTask();
            unit.GatherResourceId = resource;
            if (behavior.GoToNearestNode(unit, resource, unit.Cell, Map.Width)) return true;
            unit.ClearTask(); WorkerBehavior.SetIdle(unit);
            return false;
        }

        // Construction only drafts idle workers; foreign realms release one empty-handed gatherer for it.
        internal void FreeBuilder()
        {
            Unit pick = null;
            foreach (Unit u in units)
            {
                if (!u.Def.CanBuild || u.CarryAmount != 0 || u.ProductionBuildingId != 0) continue;
                if (u.State == UnitState.Idle) return;
                if (u.State == UnitState.Gathering || u.State == UnitState.MovingToResource) pick = u;
            }
            if (pick != null) { pick.ClearTask(); WorkerBehavior.SetIdle(pick); }
        }

        // Nobody displays a foreign city's notifications; without this they would pile up for hours.
        internal void DiscardEvents() { events.Clear(); }
    }
}
