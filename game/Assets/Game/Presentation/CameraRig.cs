using UnityEngine;
using UnityEngine.UIElements;

namespace LivingNation.Presentation
{
    // Orthographic camera over the isometric map: keyboard/drag pan, zoom toward the cursor,
    // and clamping so the map stays in view. Converts between UI panel and world positions.
    internal sealed class CameraRig
    {
        public readonly Camera Camera;
        private readonly CameraDto settings;
        private readonly Rect bounds;

        public CameraRig(Transform parent, CameraDto settings, int mapWidth, int mapHeight)
        {
            this.settings = settings;
            var cameraObject = new GameObject("MapCamera");
            cameraObject.transform.SetParent(parent, false);
            Camera = cameraObject.AddComponent<Camera>();
            Camera.orthographic = true;
            Camera.orthographicSize = settings.initialZoom;
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = new Color(0.06f, 0.08f, 0.11f);
            Camera.nearClipPlane = 0.1f;
            Camera.farClipPlane = 100f;
            Vector3 centre = IsoProjection.MapToWorld(mapWidth / 2f, mapHeight / 2f);
            cameraObject.transform.position = new Vector3(centre.x, centre.y, -10f);
            bounds = Rect.MinMaxRect(-mapHeight * IsoProjection.HalfWidth, 0f,
                mapWidth * IsoProjection.HalfWidth, (mapWidth + mapHeight) * IsoProjection.HalfHeight);
        }

        public Vector3 PanelToWorld(VisualElement root, Vector2 panelPosition)
        {
            Rect area = root.worldBound;
            if (area.width <= 0 || area.height <= 0) return Camera.transform.position;
            float x = (panelPosition.x - area.xMin) / area.width;
            float y = 1f - (panelPosition.y - area.yMin) / area.height;
            Vector3 world = Camera.ViewportToWorldPoint(new Vector3(x, y, 10f));
            world.z = 0f;
            return world;
        }

        public Vector2 WorldToPanel(VisualElement root, Vector3 world)
        {
            Rect area = root.worldBound;
            Vector3 viewport = Camera.WorldToViewportPoint(world);
            return new Vector2(area.xMin + viewport.x * area.width, area.yMin + (1f - viewport.y) * area.height);
        }

        public void Pan(Vector2 direction, float deltaTime)
        {
            if (direction.sqrMagnitude < 0.0001f) return;
            float zoomFactor = Camera.orthographicSize / settings.initialZoom;
            Vector2 move = direction.normalized * settings.panSpeed * zoomFactor * deltaTime;
            Camera.transform.position += new Vector3(move.x, move.y, 0f);
            Clamp();
        }

        public void MoveBy(Vector3 worldDelta)
        {
            Camera.transform.position += new Vector3(worldDelta.x, worldDelta.y, 0f);
            Clamp();
        }

        public void CenterOn(Vector3 world)
        {
            Camera.transform.position = new Vector3(world.x, world.y, -10f);
            Clamp();
        }

        public void ZoomAt(VisualElement root, Vector2 panelPosition, float wheelDelta)
        {
            Vector3 before = PanelToWorld(root, panelPosition);
            Camera.orthographicSize = Mathf.Clamp(Camera.orthographicSize * Mathf.Exp(wheelDelta * 0.08f),
                settings.minZoom, settings.maxZoom);
            Vector3 after = PanelToWorld(root, panelPosition);
            MoveBy(before - after);
        }

        private void Clamp()
        {
            Vector3 position = Camera.transform.position;
            position.x = Mathf.Clamp(position.x, bounds.xMin, bounds.xMax);
            position.y = Mathf.Clamp(position.y, bounds.yMin, bounds.yMax);
            position.z = -10f;
            Camera.transform.position = position;
        }
    }
}
