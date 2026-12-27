using System;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace Mistline.Editor
{
    public static class MistlineBuild
    {
        const string ScenePath = "Assets/Mistline/Scenes/RainPass.unity";

        static void ConfigureShaders()
        {
            var graphics = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/GraphicsSettings.asset")[0]);
            var shaders = graphics.FindProperty("m_AlwaysIncludedShaders");
            foreach (var guid in AssetDatabase.FindAssets("t:Shader", new[]{"Assets/Mistline"}))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".shader")) continue;
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
                if (!shader) throw new BuildFailedException("Could not import "+path);
                bool listed=false;
                for(int i=0;i<shaders.arraySize;++i)
                    if(shaders.GetArrayElementAtIndex(i).objectReferenceValue==shader)listed=true;
                if(!listed)
                {
                    int i=shaders.arraySize;
                    shaders.InsertArrayElementAtIndex(i);
                    shaders.GetArrayElementAtIndex(i).objectReferenceValue=shader;
                }
                foreach(var message in ShaderUtil.GetShaderMessages(shader))
                    Debug.Log("Mistline shader "+path+"("+message.line+"): "+message.severity+" "+message.message);
                if(ShaderUtil.ShaderHasError(shader))throw new BuildFailedException("Shader import errors in "+path);
            }
            // Dynamic draw calls have no serialized materials for the variant stripper to discover.
            var instancing = graphics.FindProperty("m_InstancingStripping");
            if(instancing!=null)instancing.intValue=2; // KeepAll
            graphics.ApplyModifiedPropertiesWithoutUndo();
        }
        static void EnsureScene()
        {
            if (!File.Exists(ScenePath))
            {
                if(!AssetDatabase.IsValidFolder("Assets/Mistline/Scenes"))AssetDatabase.CreateFolder("Assets/Mistline","Scenes");
                var old=SceneManager.GetActiveScene();
                bool initial=SceneManager.sceneCount<=1 && string.IsNullOrEmpty(old.path);
                if(initial&&old.isDirty&&!Application.isBatchMode)
                    throw new BuildFailedException("Save or close your current scene first.");
                var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,initial?NewSceneMode.Single:NewSceneMode.Additive);
                SceneManager.SetActiveScene(scene);
                var go=new GameObject("Main Camera"){tag="MainCamera"};
                var cam=go.AddComponent<Camera>();
                go.AddComponent<AudioListener>();
                cam.clearFlags=CameraClearFlags.SolidColor;
                cam.backgroundColor=new Color(.035f,.054f,.063f);
                var game=new GameObject("Mistline  /  雾岭峠");
                game.AddComponent<MistlineGame>();
                if(!EditorSceneManager.SaveScene(scene,ScenePath))throw new BuildFailedException("Unable to save "+ScenePath);
                if(old.IsValid())SceneManager.SetActiveScene(old);
                if(!initial)EditorSceneManager.CloseScene(scene,true);
            }
            EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(ScenePath,true)};
        }
        [MenuItem("Mistline/Open Rain Pass")]
        public static void OpenStage()
        {
            EnsureScene();
            if(EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())EditorSceneManager.OpenScene(ScenePath);
        }
        [MenuItem("Mistline/Configure Project")]
        public static void Configure()
        {
            PlayerSettings.companyName="Mistline";
            PlayerSettings.productName="Mistline";
            PlayerSettings.bundleVersion="1.2.0";
            PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Standalone,"studio.mistline.pass");
            PlayerSettings.SetScriptingBackend(NamedBuildTarget.Standalone,ScriptingImplementation.Mono2x);
            PlayerSettings.colorSpace=ColorSpace.Linear;
            PlayerSettings.defaultScreenWidth=1344;
            PlayerSettings.defaultScreenHeight=756;
            PlayerSettings.defaultIsNativeResolution=false;
            PlayerSettings.fullScreenMode=FullScreenMode.Windowed;
            PlayerSettings.resizableWindow=true;
            PlayerSettings.runInBackground=false;
            PlayerSettings.allowFullscreenSwitch=true;
            PlayerSettings.SplashScreen.show=false;
            PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.StandaloneOSX,false);
            PlayerSettings.SetGraphicsAPIs(BuildTarget.StandaloneOSX,new[]{GraphicsDeviceType.Metal});
            PlayerSettings.macRetinaSupport=false;
            var mark=AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Mistline/Identity/Mistline.png");
            if(mark)
            {
                var target=NamedBuildTarget.Unknown;
                var sizes=PlayerSettings.GetIconSizes(target,IconKind.Any);
                if(sizes.Length>0)PlayerSettings.SetIcons(target,Enumerable.Repeat(mark,sizes.Length).ToArray(),IconKind.Any);
            }
            EnsureScene();
            ConfigureShaders();
            AssetDatabase.SaveAssets();
        }
        [MenuItem("Mistline/Build macOS Game")]
        public static void Build()
        {
            BuildDesktop(BuildTarget.StandaloneOSX,"Mistline.app");
        }
        [MenuItem("Mistline/Build Windows Game (x64)")]
        public static void BuildWindows()
        {
            BuildDesktop(BuildTarget.StandaloneWindows64,Path.Combine("Windows","Mistline.exe"));
        }
        static void BuildDesktop(BuildTarget target,string relativeOutput)
        {
            if(!BuildPipeline.IsBuildTargetSupported(BuildTargetGroup.Standalone,target))
                throw new BuildFailedException($"Install the {target} Mono build support module for Unity {Application.unityVersion}.");
            if(target==BuildTarget.StandaloneWindows64)
            {
                // Keep a single, widely supported graphics API for the built-in renderer.
                PlayerSettings.SetUseDefaultGraphicsAPIs(target,false);
                PlayerSettings.SetGraphicsAPIs(target,new[]{GraphicsDeviceType.Direct3D11});
            }
            Configure();
            string root=Path.GetFullPath(Path.Combine(Application.dataPath,".."));
            string output=Path.Combine(root,"Builds",relativeOutput);
            Directory.CreateDirectory(Path.GetDirectoryName(output));
            var options=new BuildPlayerOptions {
                scenes = new[]{ScenePath}, locationPathName=output,
                target=target, options=BuildOptions.StrictMode|BuildOptions.CompressWithLz4
            };
            var report=BuildPipeline.BuildPlayer(options);
            var result=report.summary;
            Debug.Log($"Mistline | {result.result} | {result.totalSize:N0} bytes | {result.totalTime} | {result.totalErrors} errors, {result.totalWarnings} warnings.");
            if(result.result!=BuildResult.Succeeded)throw new BuildFailedException("Player build failed");
        }
    }
}
