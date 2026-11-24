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

        private bool hasPointer;
        private Vector2 pointer;
        private bool leftDown;
        private bool dragging;
        private bool dragAdditive;
        private Vector2 dragStart;
        private int leftPointerId = -1;
        private bool panning;
        private int panPointerId = -1;
        private Vector3 panAnchor;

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
            if (!panning)
            {
                Vector2 direction = Vector2.zero;
                if (held.Contains(KeyCode.W) || held.Contains(KeyCode.UpArrow)) direction.y += 1f;
                if (held.Contains(KeyCode.S) || held.Contains(KeyCode.DownArrow)) direction.y -= 1f;
                if (held.Contains(KeyCode.D) || held.Contains(KeyCode.RightArrow)) direction.x += 1f;
                if (held.Contains(KeyCode.A) || held.Contains(KeyCode.LeftArrow)) direction.x -= 1f;
                rig.Pan(direction, deltaTime);
            }
            DropMissingSelection();
            RefreshPreview();
        }

        private void DropMissingSelection()
        {
            missing.Clear();
            foreach (int id in Selection.Units) if (sim.FindUnit(id) == null) missing.Add(id);
            foreach (int id in missing) Selection.Units.Remove(id);
            if (Selection.Building != 0 && sim.FindBuilding(Selection.Building) == null) Selection.Building = 0;
            if (Selection.Node != 0 && sim.FindNode(Selection.Node) == null) Selection.Node = 0;
        }

        private void RefreshPreview()
        {
            BuildingDef def = sim.Definitions.FindBuilding(PlacementId);
            if (def == null || !hasPointer) { view.HidePreview(); return; }
            Cell origin = PlacementOrigin(def);
            string lacking;
            bool valid = sim.ValidatePlacement(def, origin) == CommandError.None && sim.Stock.CanAfford(def.Cost, out lacking);
            view.ShowPreview(def.Size, origin, valid);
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
            if (e.button == 2)
            {
                panning = true;
                panPointerId = e.pointerId;
                panAnchor = rig.PanelToWorld(hud.Root, pointer);
                hud.WorldSurface.CapturePointer(e.pointerId);
            }
            else if (e.button == 1)
            {
                if (PlacementId != null) CancelPlacement();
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
            if (leftDown)
            {
                if (!dragging && Vector2.Distance(dragStart, pointer) > DragThreshold) dragging = true;
                if (dragging) hud.ShowDragBox(dragStart, pointer);
            }
        }

        private void OnPointerUp(PointerUpEvent e)
        {
            Remember(e.position);
            if (e.button == 2 && panning)
            {
                panning = false;
                if (hud.WorldSurface.HasPointerCapture(panPointerId)) hud.WorldSurface.ReleasePointer(panPointerId);
                panPointerId = -1;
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
            leftDown = false;
            dragging = false;
            panning = false;
            leftPointerId = -1;
            panPointerId = -1;
            hud.HideDragBox();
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
            int unitId = view.PickUnit(world);
            if (unitId != 0)
            {
                if (!additive) Selection.Clear();
                Selection.Building = 0;
                Selection.Node = 0;
                if (additive && Selection.Units.Contains(unitId)) Selection.Units.Remove(unitId);
                else Selection.Units.Add(unitId);
                return;
            }
            int buildingId = BuildingUnder(world);
            if (buildingId != 0) { Selection.Clear(); Selection.Building = buildingId; return; }
            int nodeId = NodeUnder(world);
            if (nodeId != 0) { Selection.Clear(); Selection.Node = nodeId; return; }
            if (!additive) Selection.Clear();
        }

        private void BoxSelect(Vector2 a, Vector2 b, bool additive)
        {
            Rect area = Rect.MinMaxRect(Mathf.Min(a.x, b.x), Mathf.Min(a.y, b.y), Mathf.Max(a.x, b.x), Mathf.Max(a.y, b.y));
            if (!additive) Selection.Clear();
            Selection.Building = 0;
            Selection.Node = 0;
            foreach (Unit unit in sim.Units)
            {
                Vector3 world;
                if (!view.TryGetUnitWorld(unit.Id, out world)) continue;
                if (area.Contains(rig.WorldToPanel(hud.Root, world))) Selection.Units.Add(unit.Id);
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

        // ---- commands ------------------------------------------------------------------------

        private void IssueContextCommand()
        {
            if (Selection.Units.Count == 0)
            {
                Notify("명령할 일꾼을 먼저 선택하세요 (좌클릭 또는 드래그).", true);
                return;
            }
            Vector3 world = rig.PanelToWorld(hud.Root, pointer);
            Cell cell = IsoProjection.WorldToCell(world);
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
            CommandResult move = sim.MoveUnits(selected, cell);
            view.FlashCommand(cell, move.Success, Now);
            if (!move.Success) Notify(GameText.Error(sim.Definitions, move), true);
        }

        public void BeginPlacement(string buildingId)
        {
            BuildingDef def = sim.Definitions.FindBuilding(buildingId);
            if (def == null || !def.PlayerBuildable) return;
            PlacementId = def.Id;
            Notify(def.DisplayName + " 배치 · 좌클릭 확정 · Shift+클릭 연속 · 우클릭/Esc 취소", false);
        }

        public void CancelPlacement()
        {
            if (PlacementId == null) return;
            PlacementId = null;
            view.HidePreview();
            Notify("배치를 취소했습니다.", false);
        }

        private void ConfirmPlacement(bool keepPlacing)
        {
            BuildingDef def = sim.Definitions.FindBuilding(PlacementId);
            if (def == null) { PlacementId = null; return; }
            Cell origin = PlacementOrigin(def);
            ids.Clear();
            foreach (int id in Selection.Units)
            {
                Unit unit = sim.FindUnit(id);
                if (unit != null && unit.Def.CanBuild) ids.Add(id);
            }
            ids.Sort();
            CommandResult result = sim.PlaceBuilding(def.Id, origin, ids);
            view.FlashCommand(origin, result.Success, Now);
            if (!result.Success) { Notify(GameText.Error(sim.Definitions, result), true); return; }
            string builders = ids.Count > 0 ? " · 일꾼 " + ids.Count + "명 이동" : " — 일꾼을 선택하고 현장을 우클릭해 건설하세요";
            Notify(def.DisplayName + " 건설 시작 (" + GameText.Cost(sim.Definitions, def.Cost) + " 사용)" + builders, false);
            if (!keepPlacing) { PlacementId = null; view.HidePreview(); }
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
            switch (key)
            {
                case KeyCode.Escape:
                    if (PlacementId != null) CancelPlacement();
                    else Selection.Clear();
                    break;
                case KeyCode.Space: if (first) TogglePause(); break;
                case KeyCode.Alpha1: case KeyCode.Keypad1: if (first) SetSpeed(1); break;
                case KeyCode.Alpha2: case KeyCode.Keypad2: if (first) SetSpeed(2); break;
                case KeyCode.Alpha3: case KeyCode.Keypad3: if (first) SetSpeed(4); break;
                case KeyCode.T: if (first) TrainSelected(); break;
                case KeyCode.Delete: if (first) RemoveSelected(); break;
                default:
                    string buildingId;
                    if (first && buildHotkeys.TryGetValue(key, out buildingId)) BeginPlacement(buildingId);
                    break;
            }
            e.StopPropagation();
        }
    }
}
