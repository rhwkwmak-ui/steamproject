using UnityEngine;
using UnityEngine.UIElements;

namespace LivingNation.Presentation
{
    public enum PlayCameraMode { HeroFollow, TopView }
    // HD-2D diorama camera (R03): a narrow-angle perspective camera at the fixed isometric view
    // (yaw 45°, pitch 30°) looking at a focus point on the ground. Pan/zoom/clamp and every
    // public conversion stay in the iso picture space (IsoProjection), so input and selection code
    // keep working; "zoom" is the visible half-height at the focus point, like the old
    // orthographic size, and is turned into a camera distance.
    internal sealed class CameraRig
    {
        public const float FieldOfView = 18f;

        public readonly Camera Camera;
        private readonly CameraDto settings;
        private readonly FieldLens lens;
        private readonly DioramaStage stage;
        private Rect bounds;
        private Vector3 focusIso;     // focus point in iso picture space
        private Vector3 groundOffset; // world offset of the framed diorama (the continental map lives elsewhere)
        private float size;
        private Vector3 topFocus;
        private float topSize;
        private float heroSize;
        public PlayCameraMode Mode { get; private set; }

        public CameraRig(Transform parent, CameraDto settings, int mapWidth, int mapHeight)
        {
            this.settings = settings;
            var cameraObject = new GameObject("MapCamera");
            cameraObject.transform.SetParent(parent, false);
            Camera = cameraObject.AddComponent<Camera>();
            lens = cameraObject.AddComponent<FieldLens>();
            Camera.orthographic = false;
            Camera.fieldOfView = FieldOfView;
            Camera.allowHDR = true;
            Camera.depthTextureMode |= DepthTextureMode.Depth;
            Camera.clearFlags = CameraClearFlags.SolidColor;
            Camera.backgroundColor = new Color(0.70f, 0.82f, 0.90f);
            Camera.transparencySortMode = TransparencySortMode.Orthographic;
            stage = new DioramaStage(parent);
            SetBounds(mapWidth, mapHeight);
            focusIso = IsoProjection.MapToWorld(mapWidth / 2f, mapHeight / 2f);
            // HD-2D framing starts closer than the old overview (characters read at ~1/10 of the
            // screen). Done here, not in PrototypeConfig.json, so the save content hash is unchanged.
            size = Mathf.Clamp(settings.initialZoom * 0.6f, settings.minZoom, settings.maxZoom);
            Mode = PlayCameraMode.TopView;
            lens.Overview = true;
            topFocus = focusIso;
            topSize = size;
            heroSize = Mathf.Max(settings.minZoom, 2.2f);
            Apply();
        }

        public float Size { get { return size; } }
        public Vector3 FocusIso { get { return focusIso; } }
        public DioramaStage Stage { get { return stage; } }
        public float Distance { get { return size / Mathf.Tan(FieldOfView * 0.5f * Mathf.Deg2Rad); } }

        public void SetMode(PlayCameraMode mode)
        {
            if (Mode == mode) return;
            if (Mode == PlayCameraMode.TopView) { topFocus = focusIso; topSize = size; }
            else heroSize = size;
            Mode = mode;
            if (mode == PlayCameraMode.TopView) { focusIso = topFocus; size = topSize; }
            else size = heroSize;
            lens.Overview = mode == PlayCameraMode.TopView;
            Clamp();
        }

        private void SetBounds(int mapWidth, int mapHeight)
        {
            bounds = Rect.MinMaxRect(-mapHeight * IsoProjection.HalfWidth, 0f,
                mapWidth * IsoProjection.HalfWidth, (mapWidth + mapHeight) * IsoProjection.HalfHeight);
        }

        // Ray from the panel position to the ground (y = 0 of the framed diorama), returned in iso space.
        public Vector3 PanelToWorld(VisualElement root, Vector2 panelPosition)
        {
            Rect area = root.worldBound;
            if (area.width <= 0 || area.height <= 0) return focusIso;
            float x = (panelPosition.x - area.xMin) / area.width;
            float y = 1f - (panelPosition.y - area.yMin) / area.height;
            Ray ray = Camera.ViewportPointToRay(new Vector3(x, y, 0f));
            if (ray.direction.y > -1e-4f) return focusIso;
            float t = (groundOffset.y - ray.origin.y) / ray.direction.y;
            Vector3 iso = IsoProjection.ToIso(ray.origin + ray.direction * t - groundOffset);
            iso.z = 0f;
            return iso;
        }

        public Vector2 WorldToPanel(VisualElement root, Vector3 iso)
        {
            Rect area = root.worldBound;
            Vector3 viewport = Camera.WorldToViewportPoint(IsoProjection.ToGround(iso) + groundOffset);
            return new Vector2(area.xMin + viewport.x * area.width, area.yMin + (1f - viewport.y) * area.height);
        }

        public void Pan(Vector2 direction, float deltaTime)
        {
            if (Mode == PlayCameraMode.HeroFollow) return;
            if (direction.sqrMagnitude < 0.0001f) return;
            float zoomFactor = size / settings.initialZoom;
            Vector2 move = direction.normalized * settings.panSpeed * zoomFactor * deltaTime;
            focusIso += new Vector3(move.x, move.y, 0f);
            Clamp();
        }

        public void MoveBy(Vector3 isoDelta)
        {
            if (Mode == PlayCameraMode.HeroFollow) return;
            focusIso += new Vector3(isoDelta.x, isoDelta.y, 0f);
            Clamp();
        }

        public void CenterOn(Vector3 iso)
        {
            focusIso = new Vector3(iso.x, iso.y, 0f);
            Clamp();
        }

        public void ZoomAt(VisualElement root, Vector2 panelPosition, float wheelDelta)
        {
            Vector3 before = PanelToWorld(root, panelPosition);
            size = Mathf.Clamp(size * Mathf.Exp(wheelDelta * 0.08f), settings.minZoom, settings.maxZoom);
            Apply();
            Vector3 after = PanelToWorld(root, panelPosition);
            MoveBy(before - after);
        }

        // Frames another diorama (the continental atlas) without the city clamp; Restore returns.
        public void Frame(Vector3 worldOffset, Vector3 iso, float halfHeight)
        {
            groundOffset = worldOffset;
            focusIso = new Vector3(iso.x, iso.y, 0f);
            size = halfHeight;
            if (lens != null) lens.Overview = true;
            Apply();
        }

        public void Restore(Vector3 iso, float halfHeight)
        {
            groundOffset = Vector3.zero;
            focusIso = iso;
            size = halfHeight;
            if (lens != null) lens.Overview = Mode == PlayCameraMode.TopView;
            Clamp();
        }

        private void Clamp()
        {
            if (groundOffset == Vector3.zero)
            {
                focusIso.x = Mathf.Clamp(focusIso.x, bounds.xMin, bounds.xMax);
                focusIso.y = Mathf.Clamp(focusIso.y, bounds.yMin, bounds.yMax);
            }
            focusIso.z = 0f;
            Apply();
        }

        private void Apply()
        {
            float distance = Distance;
            Vector3 focus = IsoProjection.ToGround(focusIso) + groundOffset;
            Quaternion rotation = Mode == PlayCameraMode.TopView
                ? Quaternion.Euler(55f, IsoProjection.Yaw, 0f) : IsoProjection.Billboard;
            Camera.transform.rotation = rotation;
            Camera.transform.position = focus - (rotation * Vector3.forward) * distance;
            Camera.nearClipPlane = Mathf.Max(0.5f, distance * 0.25f);
            Camera.farClipPlane = distance * 3f + 60f;
            lens.FocusDistance = distance;
            stage.Follow(focus, size, distance);
        }
    }
}
