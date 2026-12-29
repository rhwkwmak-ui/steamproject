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
        private RealmAtlas atlas;
        private DisplaySettingsModal settingsModal;
        private CivilizationCodexPanel codexPanel;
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
        internal bool IsAnyModalOpen
        {
            get
            {
                return VictoryOpen || ProgressionModalOpen || CommandOpen || (grailModal != null && grailModal.IsOpen) || (overlay != null && overlay.IsOpen)
                    || (atlas != null && atlas.IsOpen)
                    || (settingsModal != null && settingsModal.IsOpen)
                    || (codexPanel != null && codexPanel.IsOpen);
            }
        }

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
            if (world == null)
            {
                string[] args = Environment.GetCommandLineArgs();
                int pos = Array.IndexOf(args, "-artSeat");
                int seat = 0;
                if (Array.IndexOf(args,"-capture") >= 0 && pos >= 0 && pos+1 < args.Length)
                    int.TryParse(args[pos+1], out seat);
                world = FoundWorld(Mathf.Clamp(seat,0,7));
            }
            sim = world.Player.City;
            PrepareCampaign(world);
            if (clock == null) clock = new SimClock(setup.Definitions.Rules.TicksPerSecond, setup.Config.rules.maxTicksPerFrame);
            rig = new CameraRig(transform, setup.Config.camera, sim.Map.Width, sim.Map.Height);
            rig.SetWorldCellExtents(PrototypeMapView.WorldMinCell, PrototypeMapView.WorldMinCell, PrototypeMapView.WorldMaxCell, PrototypeMapView.WorldMaxCell);
            string[] captureArgs = Environment.GetCommandLineArgs();
            if (Array.IndexOf(captureArgs, "-capture") >= 0)
            {
                if (Array.IndexOf(captureArgs, "-artBenchmark") >= 0)
                    rig.CenterOn(IsoProjection.MapToWorld(sim.Map.Width / 2f, sim.Map.Height / 2f));
                if (Array.IndexOf(captureArgs, "-emberArt") >= 0)
                    foreach (var site in world.Director.Hero.Landmarks)
                        if (site.Def.Id == "boss_ember_dragon")
                            rig.CenterOn(IsoProjection.MapToWorld(site.Cell.X + .5f, site.Cell.Y + .5f));
            }
            view = new PrototypeMapView(transform, sim, setup.Config, world.Definition, world);

            var options = new List<BuildOption>();
            var hotkeys = new Dictionary<KeyCode, string>();
            foreach (BuildingDto building in setup.Config.buildings)
            {
                descriptions[building.id] = building.description;
                if (!building.playerBuildable || !world.CanBuild(building.id)) continue;
                BuildingDef def = setup.Definitions.FindBuilding(building.id);
                string cost = GameText.Cost(setup.Definitions, def.Cost);
                string hotkey = "";
                KeyCode key;
                if (!string.IsNullOrEmpty(building.hotkey) && Enum.TryParse(building.hotkey, true, out key))
                {
                    hotkeys[key] = building.id;
                    hotkey = building.hotkey.ToUpperInvariant();
                }
                Color swatch;
                if (string.IsNullOrEmpty(building.color) || !ColorUtility.TryParseHtmlString(building.color, out swatch))
                    swatch = new Color(0.65f, 0.72f, 0.78f);
                options.Add(new BuildOption(building.id, def.DisplayName, hotkey, cost, swatch));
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
            actions.OpenSettings = delegate { if (settingsModal != null) settingsModal.Toggle(); };
            hud = new PrototypeHud(gameObject, options, actions);
            input = new PlayerInputController(sim, clock, hud, view, rig, hotkeys);
            overlay = new IntegratedOverlay(hud.Root, world, () => input.Selection.Building, SaveFromMenu, LoadSession, NewSession);
            atlas = new RealmAtlas(transform,hud.Root,rig.Camera,world,overlay.Audience);
            hud.AttachIntegratedControls();
            view.AttachNeighborBanners(hud.Root, world, overlay.Audience);
            settingsModal = new DisplaySettingsModal(hud.Root, hud.Settings);
            codexPanel = new CivilizationCodexPanel(hud.Root, world, setup.Config, BeginPlacementFromCodex,
                (msg, warn) => hud.ShowNotice(msg, warn, Time.unscaledTime));

            var buildingsBtn = new UnityEngine.UIElements.Button(() => ToggleCodex("buildings"))
            {
                text = "건물 [F2]",
                name = "open-buildings-tab",
                tooltip = "문명 건물 도감 및 건설 배치 창을 엽니다 (단축키 F2)"
            };
            var techBtn = new UnityEngine.UIElements.Button(() => ToggleCodex("tech"))
            {
                text = "기술 [F3]",
                name = "open-tech-tab",
                tooltip = "문명 기술 연구 창을 엽니다 (단축키 F3)"
            };
            hud.AttachRealmBarButton(buildingsBtn, 102, 2);
            hud.AttachRealmBarButton(techBtn, 102, 3);

            InitializeHeroView();
            InitializeDirectorPresentation();
            InitializeFrontierChapter();
            InitializeCommands();
            InitializeChronicle();

            RefreshHud();
        }

        public void ToggleCodex(string tab)
        {
            if (codexPanel == null || (atlas != null && atlas.IsOpen) || (overlay != null && overlay.IsOpen)) return;
            if (settingsModal != null && settingsModal.IsOpen) settingsModal.Close();
            hud.SetMenuOpen(false);
            codexPanel.Toggle(tab);
        }

        private void BeginPlacementFromCodex(string buildingId)
        {
            if (ViewMode == PlayCameraMode.HeroFollow)
                SetPlayView(PlayCameraMode.TopView);
            if (IsCharacterFreeMapOnly)
                SetCharacterFreeMapOnly(false);
            input.BeginPlacement(buildingId);
            hud.ShowNotice("건설할 빈 땅을 좌클릭해 배치하세요 (우클릭 또는 Esc로 취소).", false, Time.unscaledTime);
        }

        private void Update()
        {
            if (!Ready) return;
            float now = Time.unscaledTime;
            int ticks = clock.Advance(Time.unscaledDeltaTime);
            for (int i = 0; i < ticks; i++) world.Tick();
            if(world.HasDirector && world.Director.Tribulation.Fallen)
            {
                clock.SetPaused(true);
                ShowFallen();
                return;
            }
            if (world.HasDirector && world.Director.Victory != null
                && world.Director.Victory.Achieved != LivingNation.ZeldaDirector.CampaignVictoryKind.None
                && !world.Director.Victory.VictoryAcknowledged && !VictoryOpen)
            {
                clock.SetPaused(true);
                ShowVictoryEnding();
            }

            events.Clear();
            sim.DrainEvents(events);
            foreach (GameEvent gameEvent in events)
            {
                bool warning;
                string message = GameText.Event(sim, gameEvent, out warning);
                if (message != null) hud.ShowNotice(message, warning, now);
            }

            if (settingsModal != null)
            {
                rig.PanSpeedMultiplier = settingsModal.CameraPanSpeedMultiplier;
                input.EdgePanEnabled = settingsModal.EdgePanEnabled;
            }
            if (IsAnyModalOpen) input.OnFocusLost(); else input.Update(Time.unscaledDeltaTime);
            view.Sync(sim, clock.Alpha, input.Selection, now);
            UpdateHeroView();
            UpdateCommands();
            UpdateDirectorPresentation(now);
            UpdateChronicle(now);
            hud.UpdateNotice(now);
            if (now >= nextHudRefresh)
            {
                RefreshHud();
                overlay.Refresh();
                if (codexPanel != null) codexPanel.RefreshIfOpen();
                nextHudRefresh = now + 0.1f;
            }
        }

        private void RefreshHud()
        {
            RefreshFrontierChapter();
            GameDefinitions defs = sim.Definitions;
            text.Length = 0;
            foreach (ResourceDef resource in defs.Resources)
            {
                int amount = sim.Stock.Amount(resource.Id);
                hud.SetResourceValue(resource.Id, resource.DisplayName, amount);
                if (text.Length > 0) text.Append("    ");
                text.Append(resource.DisplayName).Append(' ').Append(amount);
            }
            string resources = text.ToString();
            string population = "인구 " + sim.PopulationUsed + "/" + sim.PopulationCap;
            string time = FormatCivilizationYear(sim);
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
            hud.SetFoodLaborVisible(false);
            if (selection.Units.Count > 0)
            {
                if (selection.Units.Count == 1)
                {
                    Unit unit = null;
                    foreach (int id in selection.Units) unit = sim.FindUnit(id);
                    if (unit != null)
                    {
                        if (unit.Def.IsLeaderHero)
                        {
                            hud.SetSelection(world.Player.Leader.name + " · 주인공", "국가 지도자", new Color(1f, .8f, .25f),
                                "상태: " + GameText.StateText(defs, unit) + "\n주인공 시점에서 우클릭으로 이동\nF4: 주인공 시점 / 탑뷰 전환",
                                null, false, false);
                            return;
                        }
                        string carry = unit.CarryAmount > 0
                            ? GameText.ResourceName(defs, unit.CarryResourceId) + " " + unit.CarryAmount + "/" + unit.Def.CarryCapacity
                            : "없음";
                        Resident resident = world.HasLife ? world.Residents.Find(unit.Id) : null;
                        hud.SetSelection(resident == null ? unit.Def.DisplayName + " #" + unit.Id : resident.name + " · " + unit.Def.DisplayName, null, Color.clear,
                            (resident == null ? "" : ResidentRoll.TraitName(resident.Trait) + " · 기분 " + MoodWord(resident.mood) + "\n\"" + world.ResidentThought(unit.Id) + "\"\n") + "상태: " + GameText.StateText(defs, unit) + "\n운반: " + carry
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
                hud.SetSelection("유닛 " + selection.Units.Count + "명 선택", null, Color.clear, text.ToString(), null, false, true);
                return;
            }

            Building building = sim.FindBuilding(selection.Building);
            if (building != null)
            {
                BuildingDef def = building.Def;
                string description;
                descriptions.TryGetValue(def.Id, out description);
                text.Length = 0;
                string badgeText = null;
                Color badgeColor = Color.clear;
                if (!building.Completed)
                {
                    ConstructionInfo info = ConstructionStateView.Inspect(sim, building);
                    int percent = Mathf.FloorToInt((float)building.BuildFraction * 100f);
                    badgeText = ConstructionStateView.ShortLabel(info.Stage);
                    badgeColor = StageBadgeColor(info.Stage);
                    if (!string.IsNullOrEmpty(description)) text.Append(description).Append('\n');
                    text.Append("진행 ").Append(percent).Append("% · ");
                    if (info.Stage == ConstructionStage.WaitingForCrew) text.Append("여유 일꾼이 생기면 자동 배정됩니다.");
                    else if (info.Stage == ConstructionStage.WorkerMoving) text.Append("일꾼 ").Append(info.MovingWorkers).Append("명 이동 중");
                    else if (info.Stage == ConstructionStage.Building)
                    {
                        text.Append("일꾼 ").Append(info.ActiveBuilders).Append("명 작업 중");
                        if (info.MovingWorkers > 0) text.Append(" (이동 ").Append(info.MovingWorkers).Append("명)");
                    }
                    else if (info.Stage == ConstructionStage.ElfAutoBuilding) text.Append("정령 마법으로 자동 건설 중");
                    else text.Append("자가 건설 진행 중");
                }
                else if (building.QueuedUnits > 0)
                {
                    text.Append(description ?? "");
                    badgeText = "생산 중";
                    badgeColor = new Color(0.55f, 0.80f, 0.98f);
                    UnitDef trained = defs.FindUnit(def.TrainsUnitId);
                    int percent = trained != null ? Mathf.FloorToInt((float)(building.TrainProgress / trained.TrainSeconds) * 100f) : 0;
                    text.Append("\n생산 대기열 ").Append(building.QueuedUnits).Append(" · 진행 ").Append(percent).Append('%');
                }
                else text.Append(description ?? "");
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
                hud.SetSelection(def.DisplayName, badgeText, badgeColor, text.ToString(), trainText, trainOk, false);
                hud.SetCancel(!building.Completed ? "건설 취소 (Del)" : building.QueuedUnits > 0 ? "생산 취소 (Del)" : null);
                hud.SetFoodLaborVisible(recipe != null && building.Completed);
                return;
            }

            ResourceNode node = sim.FindNode(selection.Node);
            if (node != null)
            {
                hud.SetSelection(node.Def.DisplayName + " 자원", null, Color.clear,
                    "남은 양 " + node.Remaining + "/" + node.Initial, null, false, false);
                return;
            }

            hud.SetSelection(null, null, Color.clear, null, null, false, false);
        }

        private static Color StageBadgeColor(ConstructionStage stage)
        {
            switch (stage)
            {
                case ConstructionStage.WaitingForCrew: return new Color(0.86f, 0.78f, 0.56f);
                case ConstructionStage.WorkerMoving: return new Color(0.58f, 0.86f, 0.96f);
                case ConstructionStage.Building: return new Color(0.56f, 0.90f, 0.56f);
                case ConstructionStage.ElfAutoBuilding: return new Color(0.48f, 0.94f, 0.80f);
                case ConstructionStage.SelfBuilding: return new Color(0.82f, 0.62f, 0.92f);
                default: return new Color(0.84f, 0.87f, 0.9f);
            }
        }

        private void OnApplicationFocus(bool focused)
        {
            if (!focused && input != null) input.OnFocusLost();
        }

        public static string FormatCivilizationYear(GameSimulation sim)
        {
            int year = 1 + (sim != null ? (int)Math.Floor(sim.ElapsedSeconds / 10.0) : 0);
            return "서기 " + year + "년";
        }

        private void OnDestroy()
        {
            DisposeDirectorPresentation();
            if (codexPanel != null) codexPanel.Dispose();
            if (atlas != null) atlas.Dispose();
            if (overlay != null) overlay.Dispose();
            if (hud != null) hud.Dispose();
            if (view != null) { view.DisposeLife(); view.Dispose(); }
        }
    }
}
