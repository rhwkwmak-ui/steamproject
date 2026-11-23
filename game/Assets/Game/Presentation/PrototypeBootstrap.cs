using System;
using System.Collections.Generic;
using LivingNation.Core;
using UnityEngine;
using UnityEngine.UIElements;

namespace LivingNation.Presentation
{
    [Serializable] public sealed class CellData { public int x; public int y; }
    [Serializable] public sealed class BuildingData
    { public string id; public string name; public CellData[] footprint; }
    [Serializable] public sealed class PrototypeConfig
    {
        public int width; public int height;
        public float moveSpeed; public float initialZoom; public float minimumZoom; public float maximumZoom;
        public BuildingData[] buildings;
    }

    // M1 composition root: temporary flat view, no population/economy/saving yet.
    public sealed class PrototypeBootstrap : MonoBehaviour
    {
        private PlacementWorld world;
        private PlacementTool tool;
        private PrototypeConfig config;
        private PrototypeHud hud;
        private PrototypeMapView view;
        private Camera mapCamera;
        private readonly HashSet<KeyCode> heldKeys = new HashSet<KeyCode>();
        private readonly List<BuildingDefinition> definitions = new List<BuildingDefinition>();
        private bool panning;
        private int panPointerId = -1;
        private bool hasPointer;
        private Vector2 pointerPosition;
        private Vector3 panAnchor;

        private void Start()
        {
            try { Initialize(); }
            catch (Exception error)
            {
                Debug.LogError("Prototype initialization failed: " + error);
                enabled = false;
            }
        }

        private void Initialize()
        {
            TextAsset data = Resources.Load<TextAsset>("PrototypeConfig");
            if (data == null) throw new InvalidOperationException("Resources/PrototypeConfig.json is missing.");
            config = JsonUtility.FromJson<PrototypeConfig>(data.text);
            ValidateConfig();
            world = new PlacementWorld(config.width, config.height);
            tool = new PlacementTool(world);
            var ids = new HashSet<string>();
            foreach (BuildingData building in config.buildings)
            {
                if (building == null || building.footprint == null) throw new InvalidOperationException("Building footprint missing.");
                var cells = new List<Cell>();
                foreach (CellData cell in building.footprint)
                {
                    if (cell == null) throw new InvalidOperationException("Null footprint cell: " + building.id);
                    cells.Add(new Cell(cell.x, cell.y));
                }
                var definition = new BuildingDefinition(building.id, building.name, cells);
                if (!ids.Add(definition.Id)) throw new InvalidOperationException("Duplicate building id: " + definition.Id);
                definitions.Add(definition);
            }
            var cameraObject = new GameObject("MapCamera");
            cameraObject.transform.SetParent(transform, false);
            mapCamera = cameraObject.AddComponent<Camera>();
            mapCamera.orthographic = true;
            mapCamera.orthographicSize = config.initialZoom;
            mapCamera.clearFlags = CameraClearFlags.SolidColor;
            mapCamera.backgroundColor = new Color(0.06f, 0.08f, 0.11f);
            mapCamera.transform.position = new Vector3(world.Width / 2f, world.Height / 2f, -10);
            view = new PrototypeMapView(transform, world.Width, world.Height);
            hud = new PrototypeHud(gameObject, definitions, BeginPlacement, CancelPlacement);
            hud.WorldSurface.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            hud.WorldSurface.RegisterCallback<PointerDownEvent>(OnPointerDown);
            hud.WorldSurface.RegisterCallback<PointerUpEvent>(OnPointerUp);
            hud.WorldSurface.RegisterCallback<PointerLeaveEvent>(delegate { if (!panning) { hasPointer = false; view.HidePreview(); } });
            hud.WorldSurface.RegisterCallback<PointerCaptureOutEvent>(delegate { panning = false; panPointerId = -1; });
            hud.WorldSurface.RegisterCallback<WheelEvent>(OnWheel);
            hud.Root.RegisterCallback<KeyDownEvent>(OnKeyDown);
            hud.Root.RegisterCallback<KeyUpEvent>(delegate(KeyUpEvent e) { heldKeys.Remove(e.keyCode); });
            hud.Root.RegisterCallback<FocusOutEvent>(delegate { heldKeys.Clear(); });
            hud.SetStatus("건설 도형을 선택하거나 지도에서 건물을 선택하세요.");
        }

        private void ValidateConfig()
        {
            if (config == null || config.width <= 0 || config.height <= 0 || config.width > 256 || config.height > 256)
                throw new InvalidOperationException("M1 map dimensions must be 1..256. This is a prototype guard, not a game limit.");
            if (!PositiveFinite(config.moveSpeed) || !PositiveFinite(config.minimumZoom) ||
                !PositiveFinite(config.initialZoom) || !PositiveFinite(config.maximumZoom) ||
                config.minimumZoom > config.initialZoom || config.initialZoom > config.maximumZoom)
                throw new InvalidOperationException("Camera settings are invalid.");
            if (config.buildings == null || config.buildings.Length == 0)
                throw new InvalidOperationException("No prototype building definitions.");
        }
        private static bool PositiveFinite(float value)
        { return value > 0 && !float.IsNaN(value) && !float.IsInfinity(value); }

        private void BeginPlacement(BuildingDefinition definition)
        {
            tool.Begin(definition);
            hud.SetPreview("지도에서 배치 위치를 고르세요.");
            hud.SetStatus(definition.DisplayName + " 배치 중 · Esc 또는 지도 우클릭으로 취소");
            RefreshPreview();
        }
        private void CancelPlacement()
        {
            tool.Cancel(); view.HidePreview();
            hud.SetPreview("선택 모드 · 건물을 누르면 선택합니다.");
            hud.SetStatus("배치 취소 · 미리보기는 건물을 생성하지 않습니다.");
        }
        private void OnKeyDown(KeyDownEvent e)
        {
            if (e.target is TextField) return;
            if (e.keyCode == KeyCode.Escape) { CancelPlacement(); e.StopPropagation(); }
            else if (e.keyCode == KeyCode.W || e.keyCode == KeyCode.A || e.keyCode == KeyCode.S || e.keyCode == KeyCode.D)
            { heldKeys.Add(e.keyCode); e.StopPropagation(); }
        }
        private Vector3 PointerWorld(Vector2 panelPosition)
        {
            Rect bounds = hud.Root.worldBound;
            if (bounds.width <= 0 || bounds.height <= 0) return Vector3.zero;
            float x = (panelPosition.x - bounds.xMin) / bounds.width;
            float y = 1f - (panelPosition.y - bounds.yMin) / bounds.height;
            return mapCamera.ViewportToWorldPoint(new Vector3(x, y, 10));
        }
        private Cell PointerCell()
        { Vector3 point = PointerWorld(pointerPosition); return new Cell(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y)); }
        private void RememberPointer(Vector3 position)
        { pointerPosition = new Vector2(position.x, position.y); hasPointer = true; }
        private void OnPointerMove(PointerMoveEvent e)
        {
            RememberPointer(e.position);
            if (panning)
            {
                mapCamera.transform.position += panAnchor - PointerWorld(pointerPosition);
                ClampCamera();
                panAnchor = PointerWorld(pointerPosition);
            }
            RefreshPreview();
        }
        private void OnPointerDown(PointerDownEvent e)
        {
            RememberPointer(e.position); hud.WorldSurface.Focus();
            if (e.button == 2)
            {
                panning = true; panPointerId = e.pointerId; panAnchor = PointerWorld(pointerPosition);
                hud.WorldSurface.CapturePointer(e.pointerId);
            }
            else if (e.button == 1) CancelPlacement();
            else if (e.button == 0)
            {
                Cell cell = PointerCell();
                if (tool.Active != null)
                {
                    PlacedBuilding placed;
                    PlacementFailure result = tool.Confirm(cell, out placed);
                    if (result == PlacementFailure.None)
                    { view.AddBuilding(placed); hud.SetStatus(placed.Definition.DisplayName + " 배치 완료 · 총 " + world.Buildings.Count + "개"); }
                    else hud.SetStatus("배치 불가: " + FailureText(result));
                }
                else
                {
                    PlacedBuilding selected = world.Find(cell);
                    view.Select(selected);
                    hud.SetStatus(selected == null ? "빈 칸: " + cell : "선택: " + selected.Definition.DisplayName + " #" + selected.Id);
                }
            }
            RefreshPreview(); e.StopPropagation();
        }
        private void OnPointerUp(PointerUpEvent e)
        {
            if (e.button != 2) return;
            panning = false; panPointerId = -1;
            hud.WorldSurface.ReleasePointer(e.pointerId);
        }
        private void OnWheel(WheelEvent e)
        {
            RememberPointer(e.mousePosition);
            Vector3 before = PointerWorld(pointerPosition);
            mapCamera.orthographicSize = Mathf.Clamp(mapCamera.orthographicSize * Mathf.Exp(e.delta.y * 0.04f), config.minimumZoom, config.maximumZoom);
            mapCamera.transform.position += before - PointerWorld(pointerPosition);
            ClampCamera(); RefreshPreview(); e.StopPropagation();
        }
        private void Update()
        {
            if (hud == null || mapCamera == null) return;
            float x = (heldKeys.Contains(KeyCode.D) ? 1 : 0) - (heldKeys.Contains(KeyCode.A) ? 1 : 0);
            float y = (heldKeys.Contains(KeyCode.W) ? 1 : 0) - (heldKeys.Contains(KeyCode.S) ? 1 : 0);
            Vector3 move = new Vector3(x, y, 0).normalized * config.moveSpeed * Time.unscaledDeltaTime;
            if (!panning) mapCamera.transform.position += move;
            ClampCamera();
            RefreshPreview();
        }
        private void ClampCamera()
        {
            float halfHeight = mapCamera.orthographicSize;
            float halfWidth = halfHeight * mapCamera.aspect;
            Vector3 position = mapCamera.transform.position;
            position.x = 2 * halfWidth >= world.Width ? world.Width / 2f : Mathf.Clamp(position.x, halfWidth, world.Width - halfWidth);
            position.y = 2 * halfHeight >= world.Height ? world.Height / 2f : Mathf.Clamp(position.y, halfHeight, world.Height - halfHeight);
            mapCamera.transform.position = position;
        }
        private void RefreshPreview()
        {
            if (hud == null || !hasPointer || tool.Active == null) { if (view != null) view.HidePreview(); return; }
            Cell cell = PointerCell();
            PlacementFailure result = world.Validate(tool.Active, cell);
            view.Preview(tool.Active, cell, result == PlacementFailure.None);
            hud.SetPreview("칸 " + cell + " · " + FailureText(result));
        }
        private static string FailureText(PlacementFailure failure)
        {
            switch (failure)
            {
                case PlacementFailure.None: return "배치 가능";
                case PlacementFailure.OutsideMap: return "지도의 경계를 벗어남";
                case PlacementFailure.Occupied: return "필요한 칸에 건물이 있음";
                default: return "건설 도형을 선택하세요";
            }
        }
        private void OnApplicationFocus(bool focused)
        {
            if (focused) return;
            heldKeys.Clear(); panning = false; hasPointer = false;
            if (hud != null && panPointerId >= 0) hud.WorldSurface.ReleasePointer(panPointerId);
            panPointerId = -1;
            if (view != null) view.HidePreview();
        }
        private void OnDestroy()
        { if (hud != null) hud.Dispose(); if (view != null) view.Dispose(); }
    }
}