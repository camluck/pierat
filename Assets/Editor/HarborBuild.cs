using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// The delayed callback only creates missing bootstrap assets. Building is
// always explicit, via the menu or -executeMethod HarborBuild.BuildMac.
[InitializeOnLoad]
public static class HarborBuild
{
    const string Harbor = "Assets/Harbor.unity";
    const string HandlingAsset = "Assets/Handling.asset";
    const string IconPath = "Assets/Resources/Ink/rat.png";

    static HarborBuild()
    {
        if (AssetDatabase.IsAssetImportWorkerProcess()) return;
        EditorApplication.delayCall += FirstImport;
        EditorApplication.playModeStateChanged += OnPlayChange;
    }

    static void FirstImport()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || BuildPipeline.isBuildingPlayer) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += FirstImport;
            return;
        }
        if (!File.Exists(Harbor)) Prepare();
        SelectStartScene();
    }

    // A newly opened game project can be sitting on its default untitled
    // scene. Play should work there without changing the user's open scene.
    static void SelectStartScene()
    {
        if (Application.isBatchMode) return;
        string path = SceneManager.GetActiveScene().path;
        var harbor = AssetDatabase.LoadAssetAtPath<SceneAsset>(Harbor);
        var current = EditorSceneManager.playModeStartScene;
        if (current != null && current != harbor) return;
        EditorSceneManager.playModeStartScene = string.IsNullOrEmpty(path) || path == Harbor ? harbor : null;
    }

    static void OnPlayChange(PlayModeStateChange state)
    {
        if (state == PlayModeStateChange.ExitingEditMode) SelectStartScene();
    }

    public static void Prepare()
    {
        bool first = !File.Exists(Harbor);
        if (first)
        {
            var tuning = AssetDatabase.LoadAssetAtPath<Regatta.Handling>(HandlingAsset);
            if (tuning == null)
            {
                if (File.Exists(HandlingAsset))
                    throw new InvalidOperationException("Could not load existing handling profile. Import it before creating Harbor.");
                tuning = ScriptableObject.CreateInstance<Regatta.Handling>();
                AssetDatabase.CreateAsset(tuning, HandlingAsset);
                AssetDatabase.SaveAssetIfDirty(tuning);
            }
            // Generate in an additive scene to preserve the user's open scene
            // and any unsaved work. The scene contains no template camera/light.
            Scene prior = SceneManager.GetActiveScene();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
            try
            {
                SceneManager.SetActiveScene(scene);
                var go = new GameObject("Pie Rat");
                var director = go.AddComponent<Regatta.RaceDirector>();
                director.tune = tuning;
                EditorUtility.SetDirty(director);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene, Harbor))
                    throw new IOException("Could not write " + Harbor);
            }
            finally
            {
                if (prior.IsValid() && prior.isLoaded)
                {
                    SceneManager.SetActiveScene(prior);
                    EditorSceneManager.CloseScene(scene,true);
                }
            }
            try { SetDefaultIcon(); }
            catch (ArgumentException e) { Debug.LogWarning("Could not set the optional app icon: " + e.Message); }
        }
        var scenes = EditorBuildSettings.scenes;
        int harborIndex = Array.FindIndex(scenes, entry => entry.path == Harbor);
        if (harborIndex < 0)
        {
            var updated = new EditorBuildSettingsScene[scenes.Length+1];
            updated[0] = new EditorBuildSettingsScene(Harbor,true);
            Array.Copy(scenes,0,updated,1,scenes.Length);
            EditorBuildSettings.scenes = updated;
        }
        else if (!scenes[harborIndex].enabled)
        {
            scenes[harborIndex].enabled=true;
            EditorBuildSettings.scenes=scenes;
        }
        if (first) Debug.Log("Pie Rat is ready. Press Play or open Assets/Harbor.unity.");
    }

    static void SetDefaultIcon()
    {
        Texture2D icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
        if (!icon) return;
        var target = NamedBuildTarget.Unknown;
        int[] sizes = PlayerSettings.GetIconSizes(target, IconKind.Any);
        if (sizes == null || sizes.Length == 0) return;
        var icons = new Texture2D[sizes.Length];
        for (int i=0; i<icons.Length; ++i) icons[i] = icon;
        PlayerSettings.SetIcons(target, icons, IconKind.Any);
    }

    [MenuItem("Pie Rat/Build Mac %#j")]
    public static void BuildMac() => Build(BuildTarget.StandaloneOSX, "Builds/PieRat-Broadside.app");

    // Run the standalone smoke suite on the actual Metal player. The input
    // harness is opt-in so normal Build Mac and Build Web stay interactive.
    [MenuItem("Pie Rat/Test Mac and capture frames")]
    public static void TestMac()
    {
        BuildMac();
        string app = Path.GetFullPath("Builds/PieRat-Broadside.app");
        string output = Path.GetFullPath("Builds/Broadside-Trials");
        Directory.CreateDirectory(output);
        var start = new System.Diagnostics.ProcessStartInfo {
            FileName = Path.Combine(app, "Contents/MacOS/" + PlayerSettings.productName),
            Arguments = "-batchmode -noaudio -broadside-test -broadside-capture -screen-width 1440 -screen-height 810 " +
                "-trial-output \"" + output + "\" -logFile \"" + Path.Combine(output,"player.log") + "\"",
            UseShellExecute = false
        };
        using (var player = System.Diagnostics.Process.Start(start)) {
            if (!player.WaitForExit(120000))
                throw new BuildFailedException("Standalone test timed out. Inspect " + output);
            if (player.ExitCode != 0 || !File.Exists(Path.Combine(output, "BroadsideTrial.txt")))
                throw new BuildFailedException("Standalone tests failed. Inspect " + output);
        }
        Debug.Log("Tested Mac player and captured frames in " + output);
    }

    [MenuItem("Pie Rat/Build Windows")]
    public static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, "Builds/Windows/PieRat.exe");

    [MenuItem("Pie Rat/Build Web")]
    public static void BuildWeb()
    {
        // A static host such as Pages cannot set Content-Encoding for Unity's
        // files. The loader can decode the compressed payload in the browser.
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        PlayerSettings.WebGL.threadsSupport = false;
        PlayerSettings.WebGL.initialMemorySize = 192;
        PlayerSettings.WebGL.template = "PROJECT:Surge";
        PlayerSettings.WebGL.nameFilesAsHashes = true;
        PlayerSettings.SetUseDefaultGraphicsAPIs(BuildTarget.WebGL, false);
        PlayerSettings.SetGraphicsAPIs(BuildTarget.WebGL, new[] { UnityEngine.Rendering.GraphicsDeviceType.OpenGLES3 });
        Build(BuildTarget.WebGL, "Builds/Web");
        File.WriteAllText("Builds/Web/.nojekyll", "");
    }

    static void Build(BuildTarget target, string path)
    {
        if (!BuildPipeline.IsBuildTargetSupported(BuildPipeline.GetBuildTargetGroup(target), target))
            throw new BuildFailedException("The Unity installation is missing build support for " + target);
        Prepare();
        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        Directory.CreateDirectory(Path.GetDirectoryName(path));
        var opts = new BuildPlayerOptions
        {
            locationPathName = path,
            scenes = new[] { Harbor },
            target = target,
            options = BuildOptions.None
        };
        BuildReport report = BuildPipeline.BuildPlayer(opts);
        if (report == null || report.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException("Pie Rat build failed for " + target + ". Check the build log.");
        Debug.Log("Built " + report.summary.outputPath + " (" + report.summary.totalSize + " bytes).");
    }
}

// These are menu paintings and small HUD icons, not packed 2D sprites.
internal sealed class HarborArtImporter : AssetPostprocessor
{
    void OnPreprocessTexture()
    {
        const string root = "Assets/Resources/";
        bool title = assetPath == root + "Title.png";
        bool ink = assetPath.StartsWith(root+"Ink/", StringComparison.Ordinal) &&
                   assetPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase);
        if (!title && !ink && assetPath != root+"Cay.png" && assetPath != root+"Tub.png") return;
        var t=(TextureImporter)assetImporter;
        t.textureType=TextureImporterType.Default;
        t.textureShape=TextureImporterShape.Texture2D;
        t.sRGBTexture=true;
        t.alphaSource=TextureImporterAlphaSource.FromInput;
        t.alphaIsTransparency=ink;
        t.mipmapEnabled=false;
        t.wrapMode=TextureWrapMode.Clamp;
        t.filterMode=FilterMode.Bilinear;
        t.npotScale=TextureImporterNPOTScale.None;
        t.maxTextureSize=title ? 4096 : 2048;
        t.textureCompression=TextureImporterCompression.Uncompressed;
        t.crunchedCompression=false;
    }
}
