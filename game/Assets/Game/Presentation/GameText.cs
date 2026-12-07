using System.Collections.Generic;
using System.Text;
using LivingNation.Core.Sim;

namespace LivingNation.Presentation
{
    // Korean player-facing text for core states, errors and events. Kept out of Core so
    // the simulation stays language-neutral (later: Localization package).
    internal static class GameText
    {
        public static string ResourceName(GameDefinitions defs, string resourceId)
        {
            ResourceDef def = defs.FindResource(resourceId);
            return def != null ? def.DisplayName : (resourceId ?? "자원");
        }

        public static string Cost(GameDefinitions defs, IList<ResourceAmount> cost)
        {
            if (cost == null || cost.Count == 0) return "무료";
            var text = new StringBuilder();
            for (int i = 0; i < cost.Count; i++)
            {
                if (i > 0) text.Append(" · ");
                text.Append(ResourceName(defs, cost[i].ResourceId)).Append(' ').Append(cost[i].Amount);
            }
            return text.ToString();
        }

        public static string StateText(GameDefinitions defs, Unit unit)
        {
            string gather = ResourceName(defs, unit.GatherResourceId);
            switch (unit.State)
            {
                case UnitState.Moving: return "이동 중";
                case UnitState.MovingToResource: return gather + " 채집하러 이동 중";
                case UnitState.Gathering: return gather + " 채집 중";
                case UnitState.Returning: return ResourceName(defs, unit.CarryResourceId) + " 운반 중";
                case UnitState.WaitingToDeposit: return ResourceName(defs, unit.CarryResourceId) + " 저장 공간 대기";
                case UnitState.MovingToBuild: return "건설 현장으로 이동 중";
                case UnitState.Building: return "건설 중";
                case UnitState.ProductionAssigned: return "식량 생산 배정";
                default: return "대기";
            }
        }

        public static string Error(GameDefinitions defs, CommandResult result)
        {
            switch (result.Error)
            {
                case CommandError.None: return "";
                case CommandError.NoUnits: return "명령을 수행할 수 있는 유닛이 선택되지 않았습니다.";
                case CommandError.ProtectedUnit: return "주인공은 해산할 수 없습니다.";
                case CommandError.OutOfBounds: return "지도 밖은 지정할 수 없습니다.";
                case CommandError.TargetBlocked: return "그 근처에는 설 수 있는 칸이 없습니다.";
                case CommandError.Unreachable: return "경로가 없어 도달할 수 없습니다.";
                case CommandError.NodeMissing: return "이미 고갈된 자원입니다.";
                case CommandError.UnknownDefinition: return "알 수 없는 건물입니다.";
                case CommandError.NotBuildable: return "이 건물은 직접 지을 수 없습니다.";
                case CommandError.PlacementOutOfBounds: return "건물이 지도 경계를 벗어납니다.";
                case CommandError.PlacementBlocked: return "지형·자원·다른 건물 때문에 지을 수 없는 자리입니다.";
                case CommandError.PlacementOccupiedByUnit: return "유닛이 서 있는 칸에는 지을 수 없습니다.";
                case CommandError.InsufficientResources: return ResourceName(defs, result.Detail) + " 부족 — 더 채집하세요.";
                case CommandError.BuildingMissing: return "건물이 없습니다.";
                case CommandError.AlreadyComplete: return "이미 완공된 건물입니다.";
                case CommandError.BuildingNotReady: return "건설이 끝난 뒤에 사용할 수 있습니다.";
                case CommandError.CannotTrain: return "이 건물은 유닛을 생산하지 않습니다.";
                case CommandError.PopulationFull: return "인구 한도에 도달했습니다 — 집을 지으세요.";
                case CommandError.QueueFull: return "생산 대기열이 가득 찼습니다.";
                case CommandError.PlacementTrapsUnit: return "유닛이 빠져나올 수 없게 가두는 자리입니다.";
                case CommandError.NothingQueued: return "취소할 생산 대기열이 없습니다.";
                case CommandError.NoCargo: return "운반 중인 자원이 없습니다.";
                case CommandError.NotDropOff: return "자원을 받는 건물이 아닙니다.";
                case CommandError.SelfConstruction: return "이 종족의 건물은 스스로 지어집니다 — 일꾼을 보낼 필요가 없습니다.";
                default: return "명령을 수행할 수 없습니다: " + result.Error;
            }
        }

        // Returns null for events that need no notice (e.g. routine resource changes).
        public static string Event(GameSimulation sim, GameEvent gameEvent, out bool isWarning)
        {
            isWarning = false;
            GameDefinitions defs = sim.Definitions;
            switch (gameEvent.Kind)
            {
                case GameEventKind.BuildingCompleted:
                {
                    BuildingDef def = defs.FindBuilding(gameEvent.DefinitionId);
                    string name = def != null ? def.DisplayName : "건물";
                    return name + " 완공 · 인구 한도 " + sim.PopulationCap + " · 저장 한도 " + StorageCap(sim);
                }
                case GameEventKind.UnitSpawned:
                {
                    UnitDef def = defs.FindUnit(gameEvent.DefinitionId);
                    if (def != null && def.IsLeaderHero) return "지도자가 거점에 도착했습니다.";
                    return (def != null ? def.DisplayName : "유닛") + " 생산 완료";
                }
                case GameEventKind.NodeDepleted:
                    return ResourceName(defs, gameEvent.DefinitionId) + " 자원 하나가 고갈되었습니다.";
                case GameEventKind.StorageFull:
                    isWarning = true;
                    return ResourceName(defs, gameEvent.DefinitionId) + " 저장 공간이 가득 차 일꾼이 반납을 기다립니다 — 창고를 짓거나 자원을 쓰세요.";
                case GameEventKind.BuildingCancelled:
                {
                    BuildingDef def = defs.FindBuilding(gameEvent.DefinitionId);
                    return (def != null ? def.DisplayName : "건물") + " 건설을 취소하고 비용을 돌려받았습니다." + LostText(gameEvent.Amount);
                }
                case GameEventKind.TrainingCancelled:
                {
                    UnitDef def = defs.FindUnit(gameEvent.DefinitionId);
                    return (def != null ? def.DisplayName : "유닛") + " 생산을 취소하고 비용을 돌려받았습니다." + LostText(gameEvent.Amount);
                }
                case GameEventKind.PathBlocked:
                    isWarning = true;
                    return "경로가 막혀 이동을 멈춘 유닛이 있습니다.";
                case GameEventKind.NoWorkNearby:
                    isWarning = true;
                    return "근처에 채집할 " + ResourceName(defs, gameEvent.DefinitionId) + " 자원이 없어 대기합니다.";
                case GameEventKind.NoDropOff:
                    isWarning = true;
                    return "자원을 반납할 저장 건물에 갈 수 없습니다.";
                default:
                    return null;
            }
        }

        private static string LostText(int lost)
        { return lost > 0 ? " (저장 공간이 부족해 " + lost + " 손실)" : ""; }

        public static int StorageCap(GameSimulation sim)
        {
            return sim.Stock.ResourceIds.Count > 0 ? sim.Stock.Capacity(sim.Stock.ResourceIds[0]) : 0;
        }
    }
}
