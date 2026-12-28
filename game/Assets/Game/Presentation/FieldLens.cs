using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LivingNation.Presentation
{
    // HD-2D lens (R03, URP): a global post-processing volume owned by the map camera.
    // Bokeh depth of field focused on the camera's ground focus point gives the miniature
    // tilt-shift look (far ground and near foreground soften), with bloom for warm light sources,
    // neutral tonemapping, a warm-highlight / cool-shadow grade and a soft vignette.
    // API kept from the Built-in version: Overview (continental atlas) and FocusDistance.
    [RequireComponent(typeof(Camera))]
    internal sealed class FieldLens : MonoBehaviour
    {
        internal bool Overview;
        internal bool Playfield; // village view: gentle tilt-shift that keeps units readable
        internal float FocusDistance = 40f;
        internal float FocusRange = 6f;
        internal float Strength = 1f;

        private VolumeProfile profile;
        private Volume volume;
        private DepthOfField depth;

        private void Awake()
        {
            var cameraData = GetComponent<Camera>().GetUniversalAdditionalCameraData();
            cameraData.renderPostProcessing = true;
            cameraData.requiresDepthTexture = true;
            cameraData.antialiasing = AntialiasingMode.None;   // keep pixel edges crisp

            profile = ScriptableObject.CreateInstance<VolumeProfile>();
            depth = profile.Add<DepthOfField>(true);
            depth.mode.Override(DepthOfFieldMode.Bokeh);
            depth.bladeCount.Override(6);
            depth.bladeCurvature.Override(1f);

            var bloom = profile.Add<Bloom>(true);
            bloom.threshold.Override(0.86f);
            bloom.intensity.Override(0.68f);
            bloom.scatter.Override(0.68f);
            bloom.tint.Override(new Color(1f, 0.90f, 0.72f));

            var tone = profile.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);

            var adjust = profile.Add<ColorAdjustments>(true);
            adjust.postExposure.Override(0.08f);
            adjust.contrast.Override(16f);
            adjust.saturation.Override(10f);
            adjust.colorFilter.Override(new Color(1f, 0.97f, 0.92f));

            var tones = profile.Add<ShadowsMidtonesHighlights>(true);
            tones.shadows.Override(new Vector4(0.90f, 0.92f, 1.09f, -0.02f));
            tones.highlights.Override(new Vector4(1.06f, 1.01f, 0.93f, 0.02f));

            var vignette = profile.Add<Vignette>(true);
            vignette.intensity.Override(0.24f);
            vignette.smoothness.Override(0.55f);
            vignette.color.Override(new Color(0.07f, 0.06f, 0.12f));

            volume = gameObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.priority = 10f;
            volume.sharedProfile = profile;
        }

        private void LateUpdate()
        {
            if (depth == null) return;
            // Physical bokeh: longer focal length / wider aperture = stronger miniature blur.
            float strength = Mathf.Clamp01(Strength) * (Overview ? 0.45f : 1f);
            depth.active = !Overview && Strength > 0f;
            depth.focusDistance.value = Mathf.Max(1f, FocusDistance);
            if (Playfield)
            {
                // R30 50-deg quarter-view: subtle edge tilt-shift keeps the entire village & battlefield crisp.
                depth.focalLength.value = 145f;
                depth.aperture.value = 4.2f;
                return;
            }
            depth.focalLength.value = Mathf.Lerp(80f, 300f, strength);
            depth.aperture.value = Mathf.Lerp(8f, 1.1f, strength);
        }

        private void OnDestroy()
        {
            if (profile != null) Destroy(profile);
        }
    }
}
