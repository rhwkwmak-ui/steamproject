using LivingNation.ZeldaDirector;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LivingNation.Presentation
{
    // Lighting for the HD-2D diorama (R03 + R06 dynamic day/night, weather tint & warm point lights).
    internal sealed class DioramaStage
    {
        private readonly Light sun;
        private readonly Light castleTorch;
        private readonly Light heroLantern;
        private readonly Light dragonGlow;

        public DioramaStage(Transform parent)
        {
            var sunObject = new GameObject("Sun");
            sunObject.transform.SetParent(parent, false);
            sunObject.transform.rotation = Quaternion.Euler(32f, 162f, 0f);
            sun = sunObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.92f, 0.80f);
            sun.intensity = 1.25f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sun.shadowBias = 0.05f;
            sun.shadowNormalBias = 0.3f;

            // Warm Octopath-style point lights that illuminate 3D terrain relief & nearby sprites!
            castleTorch = CreatePointLight(parent, "CastleHearthLight", new Color(1f, 0.72f, 0.36f), 1.9f, 5.8f);
            heroLantern = CreatePointLight(parent, "HeroLanternLight", new Color(1f, 0.84f, 0.48f), 1.3f, 4.2f);
            dragonGlow = CreatePointLight(parent, "LandmarkAccentLight", new Color(1f, 0.42f, 0.18f), 1.7f, 4.8f);

            RenderSettings.sun = sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.58f, 0.66f, 0.84f);
            RenderSettings.ambientEquatorColor = new Color(0.52f, 0.54f, 0.50f);
            RenderSettings.ambientGroundColor = new Color(0.30f, 0.27f, 0.25f);
            DynamicGI.UpdateEnvironment();
        }

        private static Light CreatePointLight(Transform parent, string name, Color color, float intensity, float range)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var light = go.AddComponent<Light>();
            light.type = LightType.Point;
            light.color = color;
            light.intensity = intensity;
            light.range = range;
            light.shadows = LightShadows.None;
            return light;
        }

        public Light Sun { get { return sun; } }

        public void Follow(Vector3 focus, float halfHeight, float distance)
        {
            ShadowDistance = distance + halfHeight * 3.2f + 10f;
        }

        // Smoothly modulates directional sun, ambient sky, and warm HD-2D point lights by time of day & weather.
        public void SyncAtmosphere(
            TimeOfDayPhase phase,
            WeatherKind weather,
            Vector3 castleGround,
            Vector3 heroGround,
            bool heroSanctuaryLit,
            Vector3 bossGround,
            bool bossActive,
            float time)
        {
            Color targetSunColor = new Color(1f, 0.92f, 0.80f);
            float targetIntensity = 1.25f;
            Color targetSky = new Color(0.58f, 0.66f, 0.84f);
            float nightFactor = 0f;

            switch (phase)
            {
                case TimeOfDayPhase.Dawn:
                    targetSunColor = new Color(1f, 0.82f, 0.72f);
                    targetIntensity = 1.08f;
                    targetSky = new Color(0.56f, 0.58f, 0.78f);
                    nightFactor = 0.35f;
                    break;
                case TimeOfDayPhase.Dusk:
                    targetSunColor = new Color(1f, 0.70f, 0.46f);
                    targetIntensity = 1.02f;
                    targetSky = new Color(0.52f, 0.45f, 0.66f);
                    nightFactor = 0.55f;
                    break;
                case TimeOfDayPhase.Night:
                    targetSunColor = new Color(0.56f, 0.68f, 0.96f);
                    targetIntensity = 0.68f;
                    targetSky = new Color(0.28f, 0.34f, 0.54f);
                    nightFactor = 1.0f;
                    break;
            }

            if (weather == WeatherKind.Rain)
            {
                targetSunColor = Color.Lerp(targetSunColor, new Color(0.68f, 0.78f, 0.92f), 0.45f);
                targetIntensity *= 0.82f;
            }
            else if (weather == WeatherKind.Mist)
            {
                targetSunColor = Color.Lerp(targetSunColor, new Color(0.82f, 0.86f, 0.90f), 0.40f);
                targetIntensity *= 0.88f;
            }
            else if (weather == WeatherKind.ManaTide)
            {
                targetSky = Color.Lerp(targetSky, new Color(0.42f, 0.82f, 0.78f), 0.35f);
            }

            float dt = Mathf.Clamp01(Time.unscaledDeltaTime * 2.5f);
            sun.color = Color.Lerp(sun.color, targetSunColor, dt);
            sun.intensity = Mathf.Lerp(sun.intensity, targetIntensity, dt);
            RenderSettings.ambientSkyColor = Color.Lerp(RenderSettings.ambientSkyColor, targetSky, dt);

            float flicker = 1f + 0.08f * Mathf.Sin(time * 5.7f);
            castleTorch.transform.localPosition = castleGround + new Vector3(0f, 1.35f, 0f);
            castleTorch.intensity = (1.5f + 1.4f * nightFactor) * flicker;

            heroLantern.transform.localPosition = heroGround + new Vector3(0f, 0.95f, 0f);
            heroLantern.color = heroSanctuaryLit ? new Color(1f, 0.90f, 0.52f) : new Color(1f, 0.80f, 0.46f);
            heroLantern.range = heroSanctuaryLit ? 5.6f : 3.8f;
            heroLantern.intensity = (heroSanctuaryLit ? 2.6f : (0.95f + 1.35f * nightFactor)) * flicker;

            dragonGlow.enabled = bossActive;
            if (bossActive)
            {
                dragonGlow.transform.localPosition = bossGround + new Vector3(0f, 1.15f, 0f);
                dragonGlow.intensity = 2.1f * (1f + 0.14f * Mathf.Sin(time * 4.1f));
            }
        }

        internal static float ShadowDistance
        {
            get { var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; return pipeline != null ? pipeline.shadowDistance : QualitySettings.shadowDistance; }
            set { var pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; if (pipeline != null) pipeline.shadowDistance = value; else QualitySettings.shadowDistance = value; }
        }
    }
}
