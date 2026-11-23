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
        private const string ScenePath = "Assets/Game/Scenes/Prototype.unity";
        [MenuItem("Living Nation/Open Prototype")]
        public static void OpenPrototype()
        {
            if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
                EditorSceneManager.OpenScene(ScenePath);
        }
        [MenuItem("Living Nation/Build Windows Prototype")]
        public static void BuildWindows()
        {
            if (Application.unityVersion != "6000.3.29f1")
                throw new InvalidOperationException("Expected Unity 6000.3.29f1; actual " + Application.unityVersion);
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
            Debug.Log("Prototype Windows build succeeded: " + output);
        }
    }
}