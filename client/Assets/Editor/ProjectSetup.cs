using System.IO;
using System.Linq;
using Game.App;
using UnityEditor;
using UnityEditor.Build;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Game.Editor
{
    /// <summary>
    /// The project settings Unity's documented calls reach, in one place that can run again and again. Run it once in the first real Unity
    /// (menu Game, or -executeMethod Game.Editor.ProjectSetup.Apply) and commit what it writes.
    /// </summary>
    public static class ProjectSetup
    {
        private const string Folder = "Assets/Settings";
        private const string RendererPath = Folder + "/Renderer2D.asset";
        private const string PipelinePath = Folder + "/Pipeline.asset";

        [MenuItem("Game/Apply project settings")]
        public static void Apply()
        {
            EditorSettings.serializationMode = SerializationMode.ForceText;

            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.defaultInterfaceOrientation = UIOrientation.Portrait;
            PlayerSettings.iOS.targetOSVersionString = "16.0";
            PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel29;
            // What Google Play asks of new apps since 31 August 2026: https://developer.android.com/google/play/requirements/target-sdk
            PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevel36;
            PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
            // Unity asks for the internet by itself only when it finds network classes it knows, and ours comes from a plug-in.
            PlayerSettings.Android.forceInternetPermission = true;
            foreach (var target in new[] { NamedBuildTarget.iOS, NamedBuildTarget.Android })
            {
                PlayerSettings.SetScriptingBackend(target, ScriptingImplementation.IL2CPP);
                PlayerSettings.SetApiCompatibilityLevel(target, ApiCompatibilityLevel.NET_Standard);
            }

            EditorBuildSettings.scenes = SceneNames.All.Select(n => new EditorBuildSettingsScene($"Assets/Scenes/{n}.unity", true)).ToArray();
            UsePipeline();
            AssetDatabase.SaveAssets();
            foreach (var line in PicturesThere.ImportAgain()) Debug.Log("project setup: pictures: " + line);
            Debug.Log("project setup: ok");
        }

        /// <summary>URP with the 2D renderer, as in Unity's "Universal 2D" template.</summary>
        private static void UsePipeline()
        {
            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline == null)
            {
                Directory.CreateDirectory(Folder);
                var renderer = ScriptableObject.CreateInstance<Renderer2DData>();
                AssetDatabase.CreateAsset(renderer, RendererPath);
                ResourceReloader.ReloadAllNullIn(renderer, UniversalRenderPipelineAsset.packagePath);
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, PipelinePath);
            }
            GraphicsSettings.defaultRenderPipeline = pipeline;
        }
    }
}
