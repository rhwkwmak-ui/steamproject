using System;

namespace LivingNation.ZeldaDirector
{
    public enum DirectorViewMode
    {
        HeroCloseOblique = 0,
        StrategicTopView = 1
    }

    public struct DofLensSettings
    {
        public bool Enabled;
        public double FocusDistance;
        public double FocalLengthMm;
        public double ApertureFStop;
    }

    public sealed class CameraDirectorController
    {
        public DirectorViewMode TargetMode { get; private set; }

        public double CurrentPitchDeg { get; private set; }
        public double CurrentHalfHeight { get; private set; }
        public double CurrentFocusX { get; private set; }
        public double CurrentFocusY { get; private set; }
        public double TransitionBlend { get; private set; }

        private double pitchVelocity;
        private double zoomVelocity;
        private double focusVelX;
        private double focusVelY;
        private double blendVelocity;

        private double savedTopFocusX;
        private double savedTopFocusY;
        private double savedTopHalfHeight;
        private double savedHeroHalfHeight;

        public const double HeroDefaultPitchDeg = 30.0;
        public const double TopDefaultPitchDeg = 55.0;
        public const double DefaultFovDeg = 18.0;
        public const double SmoothTimeSeconds = 0.28;

        public CameraDirectorController(double mapCenterX, double mapCenterY)
        {
            TargetMode = DirectorViewMode.HeroCloseOblique;
            CurrentPitchDeg = HeroDefaultPitchDeg;
            savedHeroHalfHeight = 2.5;
            savedTopHalfHeight = 5.4;
            CurrentHalfHeight = savedHeroHalfHeight;
            CurrentFocusX = mapCenterX;
            CurrentFocusY = mapCenterY;
            savedTopFocusX = mapCenterX;
            savedTopFocusY = mapCenterY;
            TransitionBlend = 0.0;
        }

        public bool SwitchMode(DirectorViewMode nextMode, bool hasHeroInCurrentView, out string errorNotice)
        {
            errorNotice = null;
            if (nextMode == DirectorViewMode.HeroCloseOblique && !hasHeroInCurrentView)
            {
                errorNotice = "현재 거점에 주인공이 없어 주인공 추적 시점으로 전환할 수 없습니다.";
                return false;
            }
            if (TargetMode == nextMode) return false;

            if (TargetMode == DirectorViewMode.StrategicTopView)
            {
                savedTopFocusX = CurrentFocusX;
                savedTopFocusY = CurrentFocusY;
                savedTopHalfHeight = CurrentHalfHeight;
            }
            else
            {
                savedHeroHalfHeight = CurrentHalfHeight;
            }

            TargetMode = nextMode;
            return true;
        }

        public void Step(double unscaledDt, double heroIsoX, double heroIsoY)
        {
            if (unscaledDt <= 0.0) return;
            double dt = Math.Min(0.1, unscaledDt);

            double targetPitch = TargetMode == DirectorViewMode.StrategicTopView ? TopDefaultPitchDeg : HeroDefaultPitchDeg;
            double targetZoom = TargetMode == DirectorViewMode.StrategicTopView ? savedTopHalfHeight : savedHeroHalfHeight;
            double targetX = TargetMode == DirectorViewMode.StrategicTopView ? savedTopFocusX : heroIsoX;
            double targetY = TargetMode == DirectorViewMode.StrategicTopView ? savedTopFocusY : heroIsoY;
            double targetBlend = TargetMode == DirectorViewMode.StrategicTopView ? 1.0 : 0.0;

            CurrentPitchDeg = SmoothDamp(CurrentPitchDeg, targetPitch, ref pitchVelocity, SmoothTimeSeconds, dt);
            CurrentHalfHeight = SmoothDamp(CurrentHalfHeight, targetZoom, ref zoomVelocity, SmoothTimeSeconds, dt);
            CurrentFocusX = SmoothDamp(CurrentFocusX, targetX, ref focusVelX, SmoothTimeSeconds * 0.75, dt);
            CurrentFocusY = SmoothDamp(CurrentFocusY, targetY, ref focusVelY, SmoothTimeSeconds * 0.75, dt);
            TransitionBlend = Clamp01(SmoothDamp(TransitionBlend, targetBlend, ref blendVelocity, SmoothTimeSeconds, dt));
        }

        public DofLensSettings EvaluateAdaptiveDof()
        {
            double halfRad = (DefaultFovDeg * 0.5) * (Math.PI / 180.0);
            double distance = Math.Max(1.0, CurrentHalfHeight / Math.Tan(halfRad));
            double focal = Lerp(165.0, 65.0, TransitionBlend);
            double aperture = Lerp(2.0, 7.2, TransitionBlend);

            return new DofLensSettings
            {
                Enabled = true,
                FocusDistance = distance,
                FocalLengthMm = focal,
                ApertureFStop = aperture
            };
        }

        public static double ComputeBuildingForegroundOpacity(
            GridCoord buildingOrigin,
            int buildingSize,
            int buildingHeightPx,
            double unitCellX,
            double unitCellY)
        {
            if (buildingSize <= 0 || buildingHeightPx < 16) return 1.0;

            double bMinX = buildingOrigin.X;
            double bMaxX = buildingOrigin.X + buildingSize;
            double bMinY = buildingOrigin.Y;
            double bMaxY = buildingOrigin.Y + buildingSize;

            double bFrontDepth = bMinX + bMinY;
            double bBackDepth = bMaxX + bMaxY;
            double roofReachCells = buildingHeightPx / 16.0;
            double uDepth = unitCellX + unitCellY;

            if (uDepth <= bFrontDepth + 0.25 || uDepth > bBackDepth + roofReachCells)
                return 1.0;

            double bLateralCenter = ((bMinX + bMaxX) * 0.5) - ((bMinY + bMaxY) * 0.5);
            double uLateral = unitCellX - unitCellY;
            double halfSpan = buildingSize * 0.85;
            double lateralDist = Math.Abs(uLateral - bLateralCenter);
            if (lateralDist >= halfSpan) return 1.0;

            double penetration = 1.0 - (lateralDist / halfSpan);
            return Math.Max(0.32, 1.0 - penetration * 0.68);
        }

        public static double SmoothDamp(double current, double target, ref double currentVelocity, double smoothTime, double deltaTime)
        {
            double st = Math.Max(0.0001, smoothTime);
            double omega = 2.0 / st;
            double x = omega * deltaTime;
            double exp = 1.0 / (1.0 + x + 0.48 * x * x + 0.235 * x * x * x);
            double change = current - target;
            double temp = (currentVelocity + omega * change) * deltaTime;
            currentVelocity = (currentVelocity - omega * temp) * exp;
            return target + (change + temp) * exp;
        }

        private static double Lerp(double a, double b, double t)
        {
            return a + (b - a) * Clamp01(t);
        }

        private static double Clamp01(double v)
        {
            return v < 0.0 ? 0.0 : (v > 1.0 ? 1.0 : v);
        }
    }
}
