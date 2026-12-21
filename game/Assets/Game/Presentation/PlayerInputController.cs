using System.Collections.Generic;
using LivingNation.Core;
using LivingNation.Core.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace LivingNation.Presentation
{
    internal sealed class SelectionState
    {
        public readonly HashSet<int> Units = new HashSet<int>();
        public int Building;
        public int Node;
        public void Clear() { Units.Clear(); Building = 0; Node = 0; }
    }

    // Turns mouse/keyboard input on the world surface into selection changes, camera moves
    // and simulation commands. Every game change goes through GameSimulation's command methods.
    internal sealed class PlayerInputController
    {
        private const float DragThreshold = 6f;
        private const float DoubleClickSeconds = 0.35f;

        private readonly GameSimulation sim;
        private readonly SimClock clock;
        private readonly PrototypeHud hud;
        private readonly PrototypeMapView view;
        private readonly CameraRig rig;
        private readonly Dictionary<KeyCode, string> buildHotkeys;
        private readonly HashSet<KeyCode> held = new HashSet<KeyCode>();
        private readonly List<int> ids = new List<int>();
        private readonly List<int> missing = new List<int>();

        public readonly SelectionState Selection = new SelectionState();
        public string PlacementId { get; private set; }
        public bool EdgePanEnabled { get; set; }
        public bool MapOnlyPanMode { get; set; }
        public System.Action ToggleView;
        public System.Func<Vector3, bool, bool> OnWorldLeftClickExtra;
        public System.Func<Vector3, bool> OnWorldRightClickExtra;
        public System.Func<KeyCode, bool> OnKeyPressExtra;
        public System.Func<bool> OnCancelExtra;

        private bool hasPointer;
        private Vector2 pointer;
        private bool leftDown;
        private bool dragging;
        private bool dragAdditive;
        private Vector2 dragStart;
        private int leftPointerId = -1;
        private bool rightDown;
        private bool rightPanning;
        private Vector2 rightStart;
        private int rightPointerId = -1;
        private bool panning;
        private int panPointerId = -1;
        private Vector3 panAnchor;
        private float lastClickTime = -10f;
        private int lastClickUnit;
        private int idleCursor;

        public PlayerInputController(GameSimulation sim, SimClock clock, PrototypeHud hud, PrototypeMapView view, CameraRig rig,
            Dictionary<KeyCode, string> buildHotkeys)
        {
            this.sim = sim;
            this.clock = clock;
            this.hud = hud;
            this.view = view;
            this.rig = rig;
            this.buildHotkeys = buildHotkeys;
            VisualElement surface = hud.WorldSurface;
            surface.RegisterCallback<PointerDownEvent>(OnPointerDown);
            surface.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            surface.RegisterCallback<PointerUpEvent>(OnPointerUp);
            surface.RegisterCallback<PointerLeaveEvent>(delegate(PointerLeaveEvent e) { if (!leftDown && !panning) hasPointer = false; });
            surface.RegisterCallback<PointerCaptureOutEvent>(delegate(PointerCaptureOutEvent e) { ResetPointerGestures(); });
            surface.RegisterCallback<WheelEvent>(OnWheel);
            hud.Root.RegisterCallback<KeyDownEvent>(OnKeyDown);
            hud.Root.RegisterCallback<KeyUpEvent>(delegate(KeyUpEvent e) { held.Remove(e.keyCode); });
            hud.Root.RegisterCallback<FocusOutEvent>(delegate(FocusOutEvent e) { held.Clear(); });
        }

        private float Now { get { return Time.unscaledTime; } }
        private void Notify(string text, bool warning) { hud.ShowNotice(text, warning, Now); }

        // ---- per frame ---------------------------------------------------------------------

        public void Update(float deltaTime)
        {
            if (!panning && !rightPanning)
            {
                Vector2 direction = Vector2.zero;
                if (held.Contains(KeyCode.W) || held.Contains(KeyCode.UpArrow)) direction.y += 1f;
                if (held.Contains(KeyCode.S) || held.Contains(KeyCode.DownArrow)) direction.y -= 1f;
                if (held.Contains(KeyCode.D) || held.Contains(KeyCode.RightArrow)) direction.x += 1f;
                if (held.Contains(KeyCode.A) || held.Contains(KeyCode.LeftArrow)) direction.x -= 1f;

                if (EdgePanEnabled && hasPointer && !leftDown && rig.Mode == PlayCameraMode.TopView)
                {
                    Rect area = hud.Root.worldBound;
                    const float margin = 20f;
                    if (area.width > 100f && area.height > 100f)
                    {
                        if (pointer.x <= area.xMin + margin) direction.x -= 1f;
                        else if (pointer.x >= area.xMax - margin) direction.x += 1f;
                        if (pointer.y <= area.yMin + margin) direction.y += 1f;
                        else if (pointer.y >= area.yMax - margin) direction.y -= 1f;
                    }
                }
                rig.Pan(direction, deltaTime);
            }
            DropMissingSelection();
            bool hintWarning;
            string hint = RefreshPreview(out hintWarning);
            if (PlacementId == null) hint = ContextHint();
            hud.SetHoverHint(hasPointer && !dragging && !panning && !rightPanning ? hint : null, pointer, hintWarning);
        }

        public int IdleWorkerCount()
        {
            int count = 0;
            IList<Unit> units = sim.Units;
            for (int i = 0; i < units.Count; i++)
                if (units[i].State == UnitState.Idle && units[i].Def.CanGather) count++;
            return count;
        }

        private void DropMissingSelection()
        {
            missing.Clear();
            foreach (int id in Selection.Units) if (sim.FindUnit(id) == null) missing.Add(id);
            foreach (int id in missing) Selection.Units.Remove(id);
            if (Selection.Building != 0 && sim.FindBuilding(Selection.Building) == null) Selection.Building = 0;
            if (Selection.Node != 0 && sim.FindNode(Selection.Node) == null) Selection.Node = 0;
        }

        // Updates the placement preview; returns the reason text shown next to the cursor.
        private string RefreshPreview(out bool warning)
        {
            warning = false;
            BuildingDef def = sim.Definitions.FindBuilding(PlacementId);
            if (def == null || !hasPointer) { view.HidePreview(); return null; }
            Cell origin = PlacementOrigin(def);
            // Same checks PlaceBuildingAuto makes before spending (footprint, race, spare worker for
            // consuming races, builder reachability), so a green preview never fails on click.
            CommandError error = sim.ValidateAutoPlacement(def, origin);
            string lacking;
            bool affordable = sim.Stock.CanAfford(def.Cost, out lacking);
            bool valid = error == CommandError.None && affordable;
            view.ShowPreview(def, origin, valid, sim);
            if (error != CommandError.None)
            {
                warning = true;
                return PlacementError(error);
            }
            if (!affordable)
            {
                warning = true;
                return GameText.ResourceName(sim.Definitions, lacking) + " 부족 · " + GameText.Cost(sim.Definitions, def.Cost);
            }
            return "좌클릭 배치 · " + GameText.Cost(sim.Definitions, def.Cost);
        }

        // Placement-specific wording for the automatic-construction refusals.
        private string PlacementError(CommandError error)
        {
            if (error == CommandError.Unreachable) return "일꾼이 갈 수 없는 자리입니다.";
            if (error == CommandError.NoUnits && sim.RacialRules != null && sim.RacialRules.consumeBuilder) return "건설에 투입할 대기 일꾼이 없습니다.";
            return GameText.Error(sim.Definitions, CommandResult.Fail(error, null));
        }

        // What a right-click would do at the cursor for the current selection (null = plain move).
        private string ContextHint()
        {
            if (!hasPointer) return null;
            if (rig.Mode == PlayCameraMode.HeroFollow) return "우클릭: 왕 이동 · Tab: 자유 맵 시점";
            if (MapOnlyPanMode) return "드래그 / WASD: 지도·이웃나라 자유 탐색 · M: 캐릭터 표시 · Tab: 왕 시점";
            Vector3 world = rig.PanelToWorld(hud.Root, pointer);
            if (Selection.Units.Count == 0)
            {
                Building selected = sim.FindBuilding(Selection.Building);
                return selected != null && selected.Completed && selected.Def.TrainsUnitId != null ? "우클릭: 집결 지점 지정" : null;
            }
            ResourceNode node = sim.FindNode(NodeUnder(world));
            if (node != null) return "우클릭: " + node.Def.DisplayName + " 채집 (남은 " + node.Remaining + ")";
            Building building = sim.FindBuilding(BuildingUnder(world));
            if (building == null) return null;
            if (!building.Completed) return null;
            if (building.Def.IsDropOff && AnySelectedCarrying()) return "우클릭: 자원 반납";
            return null;
        }

        private bool AnySelectedCarrying()
        {
            foreach (int id in Selection.Units)
            {
                Unit unit = sim.FindUnit(id);
                if (unit != null && unit.CarryAmount > 0) return true;
            }
            return false;
        }

        private Cell PlacementOrigin(BuildingDef def)
        {
            Cell cell = IsoProjection.WorldToCell(rig.PanelToWorld(hud.Root, pointer));
            int offset = (def.Size - 1) / 2;
            return new Cell(cell.X - offset, cell.Y - offset);
        }

        public void OnFocusLost()
        {
            held.Clear();
            ResetPointerGestures();
            hasPointer = false;
        }

        // ---- pointer -------------------------------------------------------------------------

        private void Remember(Vector3 position) { pointer = new Vector2(position.x, position.y); hasPointer = true; }

        private void OnPointerDown(PointerDownEvent e)
        {
            Remember(e.position);
            hud.WorldSurface.Focus();
            if (e.button == 2 || (e.button == 0 && MapOnlyPanMode && PlacementId == null && rig.Mode == PlayCameraMode.TopView))
            {
                panning = true;
                panPointerId = e.pointerId;
                panAnchor = rig.PanelToWorld(hud.Root, pointer);
                hud.WorldSurface.CapturePointer(e.pointerId);
            }
            else if (e.button == 1)
            {
                if (PlacementId != null) CancelPlacement();
                else if (rig.Mode == PlayCameraMode.TopView)
                {
                    rightDown = true;
                    rightPanning = false;
                    rightStart = pointer;
                    rightPointerId = e.pointerId;
                    panAnchor = rig.PanelToWorld(hud.Root, pointer);
                    hud.WorldSurface.CapturePointer(e.pointerId);
                }
                else IssueContextCommand();
            }
            else if (e.button == 0)
            {
                if (PlacementId != null) ConfirmPlacement(e.shiftKey);
                else
                {
                    leftDown = true;
                    dragging = false;
                    dragAdditive = e.shiftKey;
                    dragStart = pointer;
                    leftPointerId = e.pointerId;
                    hud.WorldSurface.CapturePointer(e.pointerId);
                }
            }
            e.StopPropagation();
        }

        private void OnPointerMove(PointerMoveEvent e)
        {
            Remember(e.position);
            if (panning)
            {
                Vector3 current = rig.PanelToWorld(hud.Root, pointer);
                rig.MoveBy(panAnchor - current);
                panAnchor = rig.PanelToWorld(hud.Root, pointer);
            }
            if (rightDown)
            {
                if (!rightPanning && Vector2.Distance(rightStart, pointer) > DragThreshold)
                {
                    rightPanning = true;
                    panAnchor = rig.PanelToWorld(hud.Root, pointer);
                }
                if (rightPanning)
                {
                    Vector3 current = rig.PanelToWorld(hud.Root, pointer);
                    rig.MoveBy(panAnchor - current);
                    panAnchor = rig.PanelToWorld(hud.Root, pointer);
                }
            }
            if (leftDown)
            {
                if (!dragging && Vector2.Distance(dragStart, pointer) > DragThreshold) dragging = true;
                if (dragging) hud.ShowDragBox(dragStart, pointer);
            }
        }

        private void OnPointerUp(PointerUpEvent e)
        {
            Remember(e.position);
            if ((e.button == 2 || e.button == 0) && panning && e.pointerId == panPointerId)
            {
                panning = false;
                if (hud.WorldSurface.HasPointerCapture(panPointerId)) hud.WorldSurface.ReleasePointer(panPointerId);
                panPointerId = -1;
            }
            else if (e.button == 1 && rightDown)
            {
                bool wasPanning = rightPanning;
                rightDown = false;
                rightPanning = false;
                if (hud.WorldSurface.HasPointerCapture(rightPointerId)) hud.WorldSurface.ReleasePointer(rightPointerId);
                rightPointerId = -1;
                if (!wasPanning) IssueContextCommand();
            }
            else if (e.button == 0 && leftDown)
            {
                leftDown = false;
                if (hud.WorldSurface.HasPointerCapture(leftPointerId)) hud.WorldSurface.ReleasePointer(leftPointerId);
                leftPointerId = -1;
                if (dragging)
                {
                    dragging = false;
                    hud.HideDragBox();
                    BoxSelect(dragStart, pointer, dragAdditive);
                }
                else ClickSelect(e.shiftKey);
            }
            e.StopPropagation();
        }

        private void ResetPointerGestures()
        {
            int previousLeft = leftPointerId, previousPan = panPointerId, previousRight = rightPointerId;
            leftDown = false;
            dragging = false;
            panning = false;
            rightDown = false;
            rightPanning = false;
            leftPointerId = -1;
            panPointerId = -1;
            rightPointerId = -1;
            hud.HideDragBox();
            if (previousLeft >= 0 && hud.WorldSurface.HasPointerCapture(previousLeft)) hud.WorldSurface.ReleasePointer(previousLeft);
            if (previousPan >= 0 && hud.WorldSurface.HasPointerCapture(previousPan)) hud.WorldSurface.ReleasePointer(previousPan);
            if (previousRight >= 0 && hud.WorldSurface.HasPointerCapture(previousRight)) hud.WorldSurface.ReleasePointer(previousRight);
        }

        private void OnWheel(WheelEvent e)
        {
            Remember(e.mousePosition);
            rig.ZoomAt(hud.Root, pointer, e.delta.y);
            e.StopPropagation();
        }

        // ---- selection -----------------------------------------------------------------------

        private void ClickSelect(bool additive)
        {
            Vector3 world = rig.PanelToWorld(hud.Root, pointer);
            if (OnWorldLeftClickExtra != null && OnWorldLeftClickExtra(world, additive)) return;
            int unitId = view.PickUnit(world);
            if (unitId != 0)
            {
                bool doubleClick = !additive && unitId == lastClickUnit && Now - lastClickTime <= DoubleClickSeconds;
                lastClickUnit = unitId;
                lastClickTime = Now;
                if (doubleClick) { SelectSameTypeOnScreen(unitId); return; }
                if (!additive) Selection.Clear();
                Selection.Building = 0;
                Selection.Node = 0;
                if (additive && Selection.Units.Contains(unitId)) Selection.Units.Remove(unitId);
                else Selection.Units.Add(unitId);
                return;
            }
            lastClickUnit = 0;
            int buildingId = BuildingUnder(world);
            if (buildingId != 0) { Selection.Clear(); Selection.Building = buildingId; return; }
            int nodeId = NodeUnder(world);
            if (nodeId != 0) { Selection.Clear(); Selection.Node = nodeId; return; }
            if (!additive) Selection.Clear();
        }

        // Double-click: every unit of the same kind that is currently visible.
        private void SelectSameTypeOnScreen(int unitId)
        {
            Unit clicked = sim.FindUnit(unitId);
            if (clicked == null) return;
            Selection.Clear();
            Rect area = hud.Root.worldBound;
            IList<Unit> units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                Unit unit = units[i];
                Vector3 world;
                if (unit.Def != clicked.Def || !view.TryGetUnitWorld(unit.Id, out world)) continue;
                if (area.Contains(rig.WorldToPanel(hud.Root, world))) Selection.Units.Add(unit.Id);
            }
            Notify(clicked.Def.DisplayName + " " + Selection.Units.Count + "명 선택 (화면 안)", false);
        }

        private void BoxSelect(Vector2 a, Vector2 b, bool additive)
        {
            Rect area = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            if (!additive) Selection.Clear();
            Selection.Building = 0;
            Selection.Node = 0;
            IList<Unit> units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                Vector3 world;
                if (!view.TryGetUnitWorld(units[i].Id, out world)) continue;
                if (area.Contains(rig.WorldToPanel(hud.Root, world))) Selection.Units.Add(units[i].Id);
            }
        }

        // Buildings and trees are drawn taller than their footprint, so a click on the upper part
        // of a sprite is also checked against the cells just below it on screen.
        private int BuildingUnder(Vector3 world)
        {
            for (int step = 0; step <= 4; step++)
            {
                int id = sim.Map.BuildingAt(IsoProjection.WorldToCell(world - new Vector3(0f, step * 0.25f, 0f)));
                if (id != 0) return id;
            }
            return 0;
        }

        private int NodeUnder(Vector3 world)
        {
            for (int step = 0; step <= 2; step++)
            {
                int id = sim.Map.NodeAt(IsoProjection.WorldToCell(world - new Vector3(0f, step * 0.25f, 0f)));
                if (id != 0) return id;
            }
            return 0;
        }

        private List<int> SelectedIds()
        {
            ids.Clear();
            foreach (int id in Selection.Units) ids.Add(id);
            ids.Sort();
            return ids;
        }

        // Cycles through idle workers (Period key / top bar button) and centres the camera on one.
        public void SelectNextIdle()
        {
            Unit first = null, next = null;
            int total = 0, position = 0;
            IList<Unit> units = sim.Units;
            for (int i = 0; i < units.Count; i++)
            {
                Unit unit = units[i];
                if (unit.State != UnitState.Idle || !unit.Def.CanGather) continue;
                total++;
                if (first == null) first = unit;
                if (next == null && unit.Id > idleCursor) { next = unit; position = total; }
            }
            if (total == 0) { Notify("놀고 있는 일꾼이 없습니다.", false); return; }
            if (next == null) { next = first; position = 1; }
            idleCursor = next.Id;
            Selection.Clear();
            Selection.Units.Add(next.Id);
            Vector3 world;
            if (view.TryGetUnitWorld(next.Id, out world)) rig.CenterOn(world);
            Notify("놀고 있는 일꾼 " + position + "/" + total, false);
        }

        // H: centre on the selection; with nothing selected, select and centre on the main building.
        public void FocusSelection()
        {
            Vector3 sum = Vector3.zero;
            int count = 0;
            foreach (int id in Selection.Units)
            {
                Vector3 world;
                if (view.TryGetUnitWorld(id, out world)) { sum += world; count++; }
            }
            if (count > 0) { rig.CenterOn(sum / count); return; }
            Building building = sim.FindBuilding(Selection.Building);
            if (building == null)
            {
                IList<Building> buildings = sim.Buildings;
                for (int i = 0; i < buildings.Count && building == null; i++)
                    if (buildings[i].Completed && buildings[i].Def.TrainsUnitId != null) building = buildings[i];
                if (building == null) return;
                Selection.Clear();
                Selection.Building = building.Id;
            }
            float half = building.Def.Size / 2f;
            rig.CenterOn(IsoProjection.MapToWorld(building.Origin.X + half, building.Origin.Y + half));
        }

        // ---- commands ------------------------------------------------------------------------

        private void IssueContextCommand()
        {
            Vector3 world = rig.PanelToWorld(hud.Root, pointer);
            if (OnWorldRightClickExtra != null && OnWorldRightClickExtra(world)) return;
            Cell cell = IsoProjection.WorldToCell(world);
            if (rig.Mode == PlayCameraMode.HeroFollow)
            {
                Unit hero = sim.LeaderHero;
                if (hero == null) return;
                CommandResult result = sim.MoveUnits(new[] { hero.Id }, cell);
                view.FlashCommand(cell, result.Success, Now);
                if (!result.Success) Notify(GameText.Error(sim.Definitions, result), true);
                return;
            }
            if (Selection.Units.Count == 0)
            {
                Building trainer = sim.FindBuilding(Selection.Building);
                if (trainer != null && trainer.Def.TrainsUnitId != null) { SetRally(trainer, world, cell); return; }
                return;
            }
            List<int> selected = SelectedIds();

            int nodeId = NodeUnder(world);
            if (nodeId != 0)
            {
                ResourceNode node = sim.FindNode(nodeId);
                CommandResult result = sim.Gather(selected, nodeId);
                view.FlashCommand(node.Cell, result.Success, Now);
                if (result.Success) Notify(node.Def.DisplayName + " 채집 지시 · " + result.Value + "명", false);
                else Notify(GameText.Error(sim.Definitions, result), true);
                return;
            }
            int buildingId = BuildingUnder(world);
            Building building = sim.FindBuilding(buildingId);
            if (building != null && !building.Completed)
            {
                CommandResult result = sim.AssignBuilders(selected, buildingId);
                view.FlashCommand(building.Origin, result.Success, Now);
                if (result.Success) Notify(building.Def.DisplayName + " 건설 지시 · " + result.Value + "명", false);
                else Notify(GameText.Error(sim.Definitions, result), true);
                return;
            }
            if (building != null && building.Def.IsDropOff)
            {
                CommandResult result = sim.ReturnCargo(selected, buildingId);
                if (result.Success || result.Error != CommandError.NoCargo)
                {
                    view.FlashCommand(building.Origin, result.Success, Now);
                    if (result.Success) Notify("자원 반납 지시 · " + result.Value + "명 (반납 후 하던 일 계속)", false);
                    else Notify(GameText.Error(sim.Definitions, result), true);
                    return;
                }
            }
            CommandResult move = sim.MoveUnits(selected, cell);
            view.FlashCommand(cell, move.Success, Now);
            if (!move.Success) Notify(GameText.Error(sim.Definitions, move), true);
        }

        private void SetRally(Building trainer, Vector3 world, Cell cell)
        {
            ResourceNode node = sim.FindNode(NodeUnder(world));
            Cell target = node != null ? node.Cell : cell;
            CommandResult result = sim.SetRallyPoint(trainer.Id, target);
            view.FlashCommand(target, result.Success, Now);
            if (!result.Success) Notify(GameText.Error(sim.Definitions, result), true);
            else if (!trainer.HasRally) Notify("집결 지점을 해제했습니다.", false);
            else if (node != null) Notify("집결 지점: " + node.Def.DisplayName + " — 새 일꾼이 바로 채집합니다.", false);
            else Notify("집결 지점을 지정했습니다.", false);
        }

        public void BeginPlacement(string buildingId)
        {
            BuildingDef def = sim.Definitions.FindBuilding(buildingId);
            if (def == null || !def.PlayerBuildable) return;
            if (PlacementId == def.Id) { CancelPlacement(); return; }
            PlacementId = def.Id;
            hud.SetPlacementActive(PlacementId);
        }

        public void CancelPlacement()
        {
            if (PlacementId == null) return;
            PlacementId = null;
            view.HidePreview();
            hud.SetPlacementActive(null);
        }

        private void ConfirmPlacement(bool keepPlacing)
        {
            BuildingDef def = sim.Definitions.FindBuilding(PlacementId);
            if (def == null) { PlacementId = null; hud.SetPlacementActive(null); return; }
            Cell origin = PlacementOrigin(def);
            CommandResult result = sim.PlaceBuildingAuto(def.Id, origin);
            view.FlashCommand(origin, result.Success, Now);
            if (!result.Success)
            {
                Notify(result.Error == CommandError.InsufficientResources ? GameText.Error(sim.Definitions, result) : PlacementError(result.Error), true);
                return;
            }
            Building site = sim.FindBuilding(result.Value);
            ConstructionInfo info = ConstructionStateView.Inspect(sim, site);
            Notify(def.DisplayName + " · " + ConstructionStateView.ShortLabel(info.Stage), false);
            if (!keepPlacing) { PlacementId = null; view.HidePreview(); hud.SetPlacementActive(null); }
        }

        public void TrainSelected()
        {
            Building trainer = sim.FindBuilding(Selection.Building);
            if (trainer == null || trainer.Def.TrainsUnitId == null)
            {
                trainer = null;
                foreach (Building building in sim.Buildings)
                    if (building.Completed && building.Def.TrainsUnitId != null) { trainer = building; break; }
            }
            if (trainer == null) { Notify("유닛을 생산할 수 있는 건물이 없습니다.", true); return; }
            CommandResult result = sim.TrainUnit(trainer.Id);
            if (!result.Success) { Notify(GameText.Error(sim.Definitions, result), true); return; }
            UnitDef unit = sim.Definitions.FindUnit(trainer.Def.TrainsUnitId);
            Notify(unit.DisplayName + " 생산 대기열 추가 (" + result.Value + "/" + sim.Definitions.Rules.MaxTrainQueue + ")", false);
        }

        // Cancels the selected building's unfinished construction, or its last queued unit.
        // The refund notice comes from the simulation event.
        public void CancelSelected()
        {
            Building building = sim.FindBuilding(Selection.Building);
            if (building == null) { Notify("취소할 건물을 먼저 선택하세요.", true); return; }
            CommandResult result;
            if (!building.Completed) result = sim.CancelConstruction(building.Id);
            else if (building.QueuedUnits > 0) result = sim.CancelTraining(building.Id);
            else { Notify("취소할 건설이나 생산이 없습니다.", true); return; }
            if (!result.Success) Notify(GameText.Error(sim.Definitions, result), true);
        }

        public void RemoveSelected()
        {
            List<int> selected = SelectedIds();
            if (selected.Count == 0) { Notify("제거할 유닛을 먼저 선택하세요.", true); return; }
            int removed = 0;
            foreach (int id in selected) if (sim.RemoveUnit(id).Success) removed++;
            Selection.Units.Clear();
            Notify("유닛 " + removed + "명을 제거했습니다 (인구 " + sim.PopulationUsed + "/" + sim.PopulationCap + ").", false);
        }

        public void TogglePause()
        {
            clock.TogglePause();
            Notify(clock.Paused ? "일시정지 — 명령은 계속 내릴 수 있습니다." : "재개 · " + clock.Speed + "배속", false);
        }

        public void SetSpeed(int speed)
        {
            clock.SetSpeed(speed);
            Notify(speed + "배속", false);
        }

        // ---- keyboard ------------------------------------------------------------------------

        private void OnKeyDown(KeyDownEvent e)
        {
            KeyCode key = e.keyCode;
            if (key == KeyCode.None) return;
            bool first = held.Add(key);
            if (first && key != KeyCode.Escape && OnKeyPressExtra != null && OnKeyPressExtra(key))
            {
                e.StopPropagation();
                return;
            }
            switch (key)
            {
                case KeyCode.Escape:
                    if (PlacementId != null) CancelPlacement();
                    else if (OnCancelExtra != null && OnCancelExtra()) { }
                    else Selection.Clear();
                    break;
                case KeyCode.Space: if (first) TogglePause(); break;
                case KeyCode.Tab:
                case KeyCode.F4: if (first && ToggleView != null) ToggleView(); break;
                case KeyCode.Alpha1: case KeyCode.Keypad1: if (first) SetSpeed(1); break;
                case KeyCode.Alpha2: case KeyCode.Keypad2: if (first) SetSpeed(2); break;
                case KeyCode.Alpha3: case KeyCode.Keypad3: if (first) SetSpeed(5); break;
                case KeyCode.T: if (first) TrainSelected(); break;
                case KeyCode.Period: case KeyCode.KeypadPeriod: if (first) SelectNextIdle(); break;
                case KeyCode.H: if (first) FocusSelection(); break;
                case KeyCode.Delete:
                    if (!first) break;
                    if (Selection.Units.Count == 0 && Selection.Building != 0) CancelSelected();
                    else RemoveSelected();
                    break;
                default:
                    string buildingId;
                    if (first && buildHotkeys.TryGetValue(key, out buildingId)) BeginPlacement(buildingId);
                    break;
            }
            e.StopPropagation();
        }
    }
}
