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
        private Rect expandedWorldBounds;
        private bool useExpandedBounds;
        private float panSpeedMultiplier = 1.35f;
        private Vector3 focusIso;     // focus point in iso picture space
        private Vector3 groundOffset; // world offset of the framed diorama (the continental map lives elsewhere)
        private float size;
        private Vector3 topFocus;
        private float topSize;
        private float heroSize;
        private float shakeIntensity;
        private float shakeDuration;
        private float shakeRemaining;
        private float shakePhase;
        private Vector3 shakeOffset;
        public PlayCameraMode Mode { get; private set; }
        public float MaxFreeMapZoom { get { return Mathf.Max(settings.maxZoom, 24f); } }
        public float PanSpeedMultiplier { get { return panSpeedMultiplier; } set { panSpeedMultiplier = Mathf.Clamp(value, 0.5f, 3.5f); } }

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
            focusIso = IsoProjection.MapToWorld(mapWidth / 2f - 1.05f, mapHeight / 2f - 1.05f);
            // HD-2D framing starts closer than the old overview (characters read at ~1/10 of the
            // screen). Done here, not in PrototypeConfig.json, so the save content hash is unchanged.
            size = Mathf.Clamp(settings.initialZoom * 0.60f, settings.minZoom, settings.maxZoom);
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
            expandedWorldBounds = bounds;
        }

        public void SetWorldCellExtents(int minCellX, int minCellY, int maxCellX, int maxCellY)
        {
            Vector3 c00 = IsoProjection.MapToWorld(minCellX, minCellY);
            Vector3 c10 = IsoProjection.MapToWorld(maxCellX, minCellY);
            Vector3 c01 = IsoProjection.MapToWorld(minCellX, maxCellY);
            Vector3 c11 = IsoProjection.MapToWorld(maxCellX, maxCellY);
            float xMin = Mathf.Min(Mathf.Min(c00.x, c10.x), Mathf.Min(c01.x, c11.x));
            float xMax = Mathf.Max(Mathf.Max(c00.x, c10.x), Mathf.Max(c01.x, c11.x));
            float yMin = Mathf.Min(Mathf.Min(c00.y, c10.y), Mathf.Min(c01.y, c11.y));
            float yMax = Mathf.Max(Mathf.Max(c00.y, c10.y), Mathf.Max(c01.y, c11.y));
            expandedWorldBounds = Rect.MinMaxRect(xMin, yMin, xMax, yMax);
            useExpandedBounds = true;
            Clamp();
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
            float zoomFactor = Mathf.Max(0.75f, size / settings.initialZoom);
            Vector2 move = direction.normalized * settings.panSpeed * panSpeedMultiplier * zoomFactor * deltaTime;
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

        public void SetZoom(float halfHeight)
        {
            float maxZoom = Mode == PlayCameraMode.TopView ? MaxFreeMapZoom : settings.maxZoom;
            size = Mathf.Clamp(halfHeight, settings.minZoom, maxZoom);
            if (Mode == PlayCameraMode.TopView) topSize = size;
            else heroSize = size;
            Clamp();
        }

        public void ZoomAt(VisualElement root, Vector2 panelPosition, float wheelDelta)
        {
            Vector3 before = PanelToWorld(root, panelPosition);
            float maxZoom = Mode == PlayCameraMode.TopView ? MaxFreeMapZoom : settings.maxZoom;
            size = Mathf.Clamp(size * Mathf.Exp(wheelDelta * 0.08f), settings.minZoom, maxZoom);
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
                Rect activeBounds = (useExpandedBounds && Mode == PlayCameraMode.TopView) ? expandedWorldBounds : bounds;
                focusIso.x = Mathf.Clamp(focusIso.x, activeBounds.xMin, activeBounds.xMax);
                focusIso.y = Mathf.Clamp(focusIso.y, activeBounds.yMin, activeBounds.yMax);
            }
            focusIso.z = 0f;
            Apply();
        }

        public void AddShake(float intensity, float duration)
        {
            if (intensity <= 0f || duration <= 0f) return;
            if (intensity >= shakeIntensity || shakeRemaining <= 0f)
            {
                shakeIntensity = Mathf.Clamp(intensity, 0.02f, 0.45f);
                shakeDuration = Mathf.Clamp(duration, 0.05f, 0.65f);
                shakeRemaining = shakeDuration;
            }
        }

        public void TickShake(float dt)
        {
            if (shakeRemaining <= 0f) return;
            shakeRemaining = Mathf.Max(0f, shakeRemaining - Mathf.Max(0f, dt));
            if (shakeRemaining <= 0f)
            {
                shakeIntensity = 0f;
                shakeOffset = Vector3.zero;
                Apply();
                return;
            }
            shakePhase += dt * 58f;
            float decay = shakeRemaining / Mathf.Max(0.01f, shakeDuration);
            float amp = shakeIntensity * decay * decay;
            Quaternion rotation = Mode == PlayCameraMode.TopView
                ? Quaternion.Euler(55f, IsoProjection.Yaw, 0f) : IsoProjection.Billboard;
            Vector3 right = rotation * Vector3.right;
            Vector3 up = rotation * Vector3.up;
            shakeOffset = right * (Mathf.Sin(shakePhase * 1.3f) * amp) + up * (Mathf.Cos(shakePhase * 1.9f) * amp * 0.7f);
            Apply();
        }

        private void Apply()
        {
            float distance = Distance;
            Vector3 focus = IsoProjection.ToGround(focusIso) + groundOffset;
            Quaternion rotation = Mode == PlayCameraMode.TopView
                ? Quaternion.Euler(55f, IsoProjection.Yaw, 0f) : IsoProjection.Billboard;
            Camera.transform.rotation = rotation;
            Camera.transform.position = focus - (rotation * Vector3.forward) * distance + shakeOffset;
            Camera.nearClipPlane = Mathf.Max(0.5f, distance * 0.25f);
            Camera.farClipPlane = distance * 3f + 60f;
            lens.FocusDistance = distance;
            stage.Follow(focus, size, distance);
        }
    }
}
