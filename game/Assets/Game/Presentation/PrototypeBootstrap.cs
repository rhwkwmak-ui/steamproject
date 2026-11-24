using System;
using System.Collections.Generic;
using System.Text;
using LivingNation.Core.Sim;
using UnityEngine;

namespace LivingNation.Presentation
{
    // Composition root for the first playable prototype. Wires data → simulation → view/UI/input
    // and runs the frame loop: real time → fixed ticks → events → interpolated drawing.
    // It holds no game rules; those live in LivingNation.Core.Sim.
    public sealed partial class PrototypeBootstrap : MonoBehaviour
    {
        private GameSetup setup;
        private GameSimulation sim;
        private IntegratedWorld world;
        private IntegratedOverlay overlay;
        private SimClock clock;
        private CameraRig rig;
        private PrototypeMapView view;
        private PrototypeHud hud;
        private PlayerInputController input;
        private readonly List<GameEvent> events = new List<GameEvent>();
        private readonly Dictionary<string, string> descriptions = new Dictionary<string, string>();
        private readonly StringBuilder text = new StringBuilder();
        private float nextHudRefresh;

        public IntegratedWorld World { get { return world; } }
        public GameSimulation Simulation { get { return sim; } }
        public SimClock Clock { get { return clock; } }
        public bool Ready { get; private set; }

        private void Start()
        {
            try
            {
                Initialize();
                Ready = true;
            }
            catch (Exception error)
            {
                Debug.LogError("Prototype initialization failed: " + error);
                enabled = false;
            }
        }

        private void Initialize()
        {
            setup = GameDataLoader.LoadFromResources();
            if (world == null) world = new IntegratedWorld(IntegratedPersistence.LoadDefinition(), setup.Definitions, setup.Map, 0);
            sim = world.Player.City;
            if (clock == null) clock = new SimClock(setup.Definitions.Rules.TicksPerSecond, setup.Config.rules.maxTicksPerFrame);
            rig = new CameraRig(transform, setup.Config.camera, sim.Map.Width, sim.Map.Height);
            view = new PrototypeMapView(transform, sim, setup.Config, world.Definition);

            var options = new List<BuildOption>();
            var hotkeys = new Dictionary<KeyCode, string>();
            foreach (BuildingDto building in setup.Config.buildings)
            {
                descriptions[building.id] = building.description;
                if (!building.playerBuildable || !world.CanBuild(building.id)) continue;
                BuildingDef def = setup.Definitions.FindBuilding(building.id);
                string label = def.DisplayName + " (" + GameText.Cost(setup.Definitions, def.Cost) + ")";
                KeyCode key;
                if (!string.IsNullOrEmpty(building.hotkey) && Enum.TryParse(building.hotkey, true, out key))
                {
                    hotkeys[key] = building.id;
                    label += " [" + building.hotkey.ToUpperInvariant() + "]";
                }
                options.Add(new BuildOption(building.id, label));
            }

            var actions = new HudActions();
            actions.BeginPlacement = delegate(string id) { input.BeginPlacement(id); };
            actions.CancelPlacement = delegate { input.CancelPlacement(); };
            actions.TogglePause = delegate { input.TogglePause(); };
            actions.SetSpeed = delegate(int speed) { input.SetSpeed(speed); };
            actions.TrainUnit = delegate { input.TrainSelected(); };
            actions.RemoveUnits = delegate { input.RemoveSelected(); };
            actions.SelectIdle = delegate { input.SelectNextIdle(); };
            actions.CancelSelected = delegate { input.CancelSelected(); };
            hud = new PrototypeHud(gameObject, options, actions);
            input = new PlayerInputController(sim, clock, hud, view, rig, hotkeys);
            overlay = new IntegratedOverlay(hud.Root, world, () => input.Selection.Building, () => IntegratedPersistence.Save(world, clock), LoadSession, NewSession);

            hud.ShowNotice("일꾼을 드래그로 선택한 뒤 나무를 우클릭해 채집을 시작하세요.", false, Time.unscaledTime);
            RefreshHud();
        }

        private void Update()
        {
            if (!Ready) return;
            float now = Time.unscaledTime;
            int ticks = clock.Advance(Time.unscaledDeltaTime);
            for (int i = 0; i < ticks; i++) world.Tick();

            events.Clear();
            sim.DrainEvents(events);
            foreach (GameEvent gameEvent in events)
            {
                bool warning;
                string message = GameText.Event(sim, gameEvent, out warning);
                if (message != null) hud.ShowNotice(message, warning, now);
            }

            if (overlay.IsOpen) input.OnFocusLost(); else input.Update(Time.unscaledDeltaTime);
            view.Sync(sim, clock.Alpha, input.Selection, now);
            hud.UpdateNotice(now);
            if (now >= nextHudRefresh)
            {
                RefreshHud();
                overlay.Refresh();
                nextHudRefresh = now + 0.1f;
            }
        }

        private void RefreshHud()
        {
            GameDefinitions defs = sim.Definitions;
            text.Length = 0;
            foreach (ResourceDef resource in defs.Resources)
            {
                if (text.Length > 0) text.Append("    ");
                text.Append(resource.DisplayName).Append(' ').Append(sim.Stock.Amount(resource.Id));
            }
            string resources = text.ToString();
            string population = "인구 " + sim.PopulationUsed + "/" + sim.PopulationCap;
            int minute = sim.MinuteOfDay;
            string time = sim.Day + "일차 " + (minute / 60).ToString("00") + ":" + (minute % 60).ToString("00")
                + (clock.Paused ? " · 일시정지" : " · " + clock.Speed + "배속");
            hud.SetTopBar(resources, population, time);
            hud.SetSpeed(clock.Paused, clock.Speed);
            hud.SetIdleCount(input.IdleWorkerCount());
            hud.SetCancel(null);   // RefreshSelection shows it for a cancellable building
            RefreshSelection(defs);
            foreach (BuildingDef def in defs.Buildings)
            {
                if (!def.PlayerBuildable) continue;
                string lacking;
                hud.SetBuildState(def.Id, sim.Stock.CanAfford(def.Cost, out lacking), input.PlacementId == def.Id);
            }
        }

        private void RefreshSelection(GameDefinitions defs)
        {
            SelectionState selection = input.Selection;
            if (selection.Units.Count > 0)
            {
                if (selection.Units.Count == 1)
                {
                    Unit unit = null;
                    foreach (int id in selection.Units) unit = sim.FindUnit(id);
                    if (unit != null)
                    {
                        string carry = unit.CarryAmount > 0
                            ? GameText.ResourceName(defs, unit.CarryResourceId) + " " + unit.CarryAmount + "/" + unit.Def.CarryCapacity
                            : "없음";
                        hud.SetSelection(unit.Def.DisplayName + " #" + unit.Id,
                            "상태: " + GameText.StateText(defs, unit) + "\n운반: " + carry
                            + "\n이동 " + unit.Def.MoveSpeed + "칸/초 · 채집 " + unit.Def.GatherPerSecond + "/초 · 건설 " + unit.Def.BuildPerSecond + "/초",
                            null, false, true);
                        return;
                    }
                }
                var counts = new Dictionary<string, int>();
                foreach (int id in selection.Units)
                {
                    Unit unit = sim.FindUnit(id);
                    if (unit == null) continue;
                    string state = GameText.StateText(defs, unit);
                    int count;
                    counts.TryGetValue(state, out count);
                    counts[state] = count + 1;
                }
                text.Length = 0;
                foreach (KeyValuePair<string, int> pair in counts)
                {
                    if (text.Length > 0) text.Append('\n');
                    text.Append(pair.Key).Append(' ').Append(pair.Value).Append("명");
                }
                hud.SetSelection("유닛 " + selection.Units.Count + "명 선택", text.ToString(), null, false, true);
                return;
            }

            Building building = sim.FindBuilding(selection.Building);
            if (building != null)
            {
                BuildingDef def = building.Def;
                string description;
                descriptions.TryGetValue(def.Id, out description);
                text.Length = 0;
                text.Append(description ?? "");
                if (!building.Completed)
                    text.Append("\n건설 진행 ").Append(Mathf.FloorToInt((float)building.BuildFraction * 100f))
                        .Append("% · 일꾼을 선택하고 우클릭하면 건설을 돕습니다.");
                else if (building.QueuedUnits > 0)
                {
                    UnitDef trained = defs.FindUnit(def.TrainsUnitId);
                    int percent = trained != null ? Mathf.FloorToInt((float)(building.TrainProgress / trained.TrainSeconds) * 100f) : 0;
                    text.Append("\n생산 대기열 ").Append(building.QueuedUnits).Append(" · 진행 ").Append(percent).Append('%');
                }
                FoodRecipe recipe = world.Definition.Recipe(def.Id);
                if (recipe != null && building.Completed)
                {
                    int workers = world.AssignedWorkers(world.Player, building.Id);
                    text.Append("\n식량 생산 ").Append(Mathf.FloorToInt((float)(building.ProductionProgress / recipe.seconds) * 100)).Append("% · 주기 ").Append(recipe.seconds).Append("초");
                    text.Append(world.Player.Race.automaticLabor ? " · 마법 자동 운영" : " · 배정 " + workers + "/" + recipe.maximumWorkers + " (최소 " + recipe.minimumWorkers + ")");
                    text.Append("\n기본 생산 ").Append(recipe.output).Append(" · 환경/종족 배율 ").Append(world.ProductionMultiplier(world.Player, building).ToString("0.00")).Append(" · 누적 식량 ").Append(building.FoodProduced);
                }
                string trainText = null;
                bool trainOk = false;
                UnitDef unitDef = defs.FindUnit(def.TrainsUnitId);
                if (building.Completed && unitDef != null)
                {
                    string lacking;
                    trainText = unitDef.DisplayName + " 생산 (" + GameText.Cost(defs, unitDef.Cost) + ") [T]";
                    trainOk = sim.Stock.CanAfford(unitDef.Cost, out lacking) && sim.PopulationUsed + unitDef.PopulationCost <= sim.PopulationCap;
                }
                if (building.Completed && def.TrainsUnitId != null)
                {
                    if (!building.HasRally) text.Append("\n우클릭: 집결 지점 지정");
                    else if (building.RallyResourceId != null) text.Append("\n집결: ").Append(GameText.ResourceName(defs, building.RallyResourceId)).Append(" 채집 · 우클릭으로 변경");
                    else text.Append("\n집결 지점 있음 · 건물 위 우클릭으로 해제");
                }
                string title = def.DisplayName + (building.Completed ? "" : " (건설 중)");
                hud.SetSelection(title, text.ToString(), trainText, trainOk, false);
                hud.SetCancel(!building.Completed ? "건설 취소 (Del)" : building.QueuedUnits > 0 ? "생산 취소 (Del)" : null);
                return;
            }

            ResourceNode node = sim.FindNode(selection.Node);
            if (node != null)
            {
                hud.SetSelection(node.Def.DisplayName + " 자원",
                    "남은 양 " + node.Remaining + "/" + node.Initial + "\n일꾼을 선택하고 이 자원을 우클릭하면 채집합니다.", null, false, false);
                return;
            }

            hud.SetSelection("선택 없음",
                "일꾼을 클릭하거나 드래그해 선택하세요.\n자원을 우클릭하면 채집, 빈 땅을 우클릭하면 이동합니다.", null, false, false);
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused && input != null) input.OnFocusLost();
        }

        private void OnDestroy()
        {
            if (overlay != null) overlay.Dispose();
            if (hud != null) hud.Dispose();
            if (view != null) view.Dispose();
        }
    }
}
