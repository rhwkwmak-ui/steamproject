using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace LivingNation.Editor
{
    // R03 HD-2D: one-time project switch from the Built-in pipeline to URP (Unity's first-party
    // Universal Render Pipeline 17.6, built into Editor 6000.6). Creates the pipeline asset and a
    // Forward renderer, enables soft main-light shadows, depth texture and HDR for the post volume,
    // and uses linear colour. Run: Unity -batchmode -projectPath game -executeMethod LivingNation.Editor.UrpSetup.Apply -quit
    public static class UrpSetup
    {
        private const string Folder = "Assets/Game/Rendering";

        public static void Apply()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/Game", "Rendering");
            string rendererPath = Folder + "/DioramaRenderer.asset";
            string pipelinePath = Folder + "/DioramaPipeline.asset";

            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, rendererPath);
            }
            // A renderer created from script has no post-processing resources; without them URP
            // silently skips the whole post stack (depth of field, bloom, grading).
            renderer.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(
                "Packages/com.unity.render-pipelines.universal/Runtime/Data/PostProcessData.asset");
            if (renderer.postProcessData == null) Debug.LogWarning("[UrpSetup] PostProcessData not found");
            var rendererSettings = new SerializedObject(renderer);
            Set(rendererSettings, "m_RenderingMode", 0);            // Forward
            Set(rendererSettings, "m_DepthPrimingMode", 0);
            rendererSettings.ApplyModifiedPropertiesWithoutUndo();

            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(pipelinePath);
            if (pipeline == null)
            {
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, pipelinePath);
            }
            var settings = new SerializedObject(pipeline);
            Set(settings, "m_RequireDepthTexture", true);
            Set(settings, "m_RequireOpaqueTexture", false);
            Set(settings, "m_SupportsHDR", true);
            Set(settings, "m_MSAA", 1);
            Set(settings, "m_MainLightRenderingMode", 1);           // per pixel
            Set(settings, "m_MainLightShadowsSupported", true);
            Set(settings, "m_MainLightShadowmapResolution", 4096);
            Set(settings, "m_AdditionalLightsRenderingMode", 1);    // per pixel (torches, glow)
            Set(settings, "m_AdditionalLightsPerObjectLimit", 4);
            Set(settings, "m_ShadowDistance", 140f);
            Set(settings, "m_ShadowCascadeCount", 2);
            Set(settings, "m_SoftShadowsSupported", true);
            Set(settings, "m_ColorGradingMode", 1);                 // HDR grading
            settings.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);
            EditorUtility.SetDirty(renderer);

            GraphicsSettings.defaultRenderPipeline = pipeline;
            int current = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = null;              // every level uses the default asset
            }
            QualitySettings.SetQualityLevel(current, false);
            PlayerSettings.colorSpace = ColorSpace.Linear;
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[UrpSetup] pipeline=" + AssetDatabase.GetAssetPath(GraphicsSettings.defaultRenderPipeline) + " colorSpace=" + PlayerSettings.colorSpace);
        }

        private static void Set(SerializedObject target, string name, object value)
        {
            SerializedProperty property = target.FindProperty(name);
            if (property == null) { Debug.LogWarning("[UrpSetup] missing setting " + name); return; }
            if (value is bool b) property.boolValue = b;
            else if (value is int i) property.intValue = i;   // enum fields take the underlying value
            else if (value is float f) property.floatValue = f;
        }
    }
}
