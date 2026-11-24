using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace LivingNation.Editor
{
    public static class PrototypeBuild
    {
        [Serializable]
        private sealed class BuildReceipt
        {
            public string editor;
            public string result;
            public string finishedUtc;
        }
        private const string ScenePath = "Assets/Game/Scenes/Prototype.unity";
        // Batch entry point. The marker is emitted only after asset/scene validation.
        public static void ValidateProject()
        {
            if (Application.unityVersion != "6000.6.10f1")
                throw new InvalidOperationException("Unexpected Editor version: " + Application.unityVersion);
            string sceneError = null;
            Application.LogCallback onLog = (message, stack, type) => {
                if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
                    sceneError = message;
            };
            UnityEngine.SceneManagement.Scene scene;
            Application.logMessageReceived += onLog;
            try { scene = EditorSceneManager.OpenScene(ScenePath); }
            finally { Application.logMessageReceived -= onLog; }
            if (sceneError != null) throw new InvalidOperationException("Scene validation error: " + sceneError);
            int bootstraps = 0;
            foreach (GameObject root in scene.GetRootGameObjects())
                bootstraps += root.GetComponentsInChildren<LivingNation.Presentation.PrototypeBootstrap>(true).Length;
            if (bootstraps != 1) throw new InvalidOperationException("Expected exactly one PrototypeBootstrap.");
            if (Resources.Load<TextAsset>("PrototypeConfig") == null)
                throw new InvalidOperationException("PrototypeConfig missing.");
            // Parses the data and builds the start state; throws with a clear message if invalid.
            LivingNation.Presentation.GameDataLoader.LoadFromResources();
            Debug.Log("LIVING_NATION_VALIDATION_PASSED");
        }
        [MenuItem("Living Nation/Open Prototype")]
        public static void OpenPrototype()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }
        [MenuItem("Living Nation/Build Windows Prototype")]
        public static void BuildWindows()
        {
            if (Application.unityVersion != "6000.6.10f1")
                throw new InvalidOperationException("Expected Unity 6000.6.10f1; actual " + Application.unityVersion);
            if (!File.Exists(ScenePath)) throw new FileNotFoundException("Prototype scene missing", ScenePath);
            string projectRoot = Directory.GetParent(Application.dataPath).FullName;
            string output = Path.GetFullPath(Path.Combine(projectRoot, "../builds/windows/LivingNationPrototype.exe"));
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            PlayerSettings.companyName = "LivingNationPrototype";
            PlayerSettings.productName = "Living Nation Prototype";
            PlayerSettings.defaultScreenWidth = 1280;
            PlayerSettings.defaultScreenHeight = 720;
            PlayerSettings.fullScreenMode = FullScreenMode.Windowed;
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone, ScriptingImplementation.Mono2x);
            BuildReport report = BuildPipeline.BuildPlayer(new BuildPlayerOptions {
                scenes = new[] { ScenePath },
                locationPathName = output,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.Development
            });
            if (report.summary.result != BuildResult.Succeeded)
                throw new InvalidOperationException("Windows build failed: " + report.summary.result);
            // Incremental builds may reuse the unchanged engine executable.
            // Record this successful BuildReport rather than relying on its timestamp.
            File.WriteAllText(Path.Combine(Path.GetDirectoryName(output), "build-receipt.json"),
                JsonUtility.ToJson(new BuildReceipt {
                    editor = Application.unityVersion,
                    result = report.summary.result.ToString(),
                    finishedUtc = DateTime.UtcNow.ToString("o")
                }, true));
            Debug.Log("Prototype Windows build succeeded: " + output);
        }
    }
}