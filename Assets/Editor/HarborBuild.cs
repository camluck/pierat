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
    const string GameName = "Rivet Rats";

    static HarborBuild()
    {
        if (AssetDatabase.IsAssetImportWorkerProcess() || Application.isBatchMode) return;
        EditorApplication.delayCall += () => {
            if (!EditorApplication.isPlayingOrWillChangePlaymode && string.IsNullOrEmpty(SceneManager.GetActiveScene().path))
                EditorSceneManager.playModeStartScene = AssetDatabase.LoadAssetAtPath<SceneAsset>(Harbor);
        };
    }

    public static void Prepare()
    {
        if(!File.Exists(Harbor)) throw new FileNotFoundException("Missing Rivet Rats scene",Harbor);
    }

    [MenuItem("Rivet Rats/Build Mac %#j")]
    public static void BuildMac() => Build(BuildTarget.StandaloneOSX, "Builds/RivetRats.app");

    // Run the standalone smoke suite on the actual Metal player. The input
    // harness is opt-in so normal Build Mac and Build Web stay interactive.
    [MenuItem("Rivet Rats/Test Mac and capture frames")]
    public static void TestMac()
    {
        BuildMac();
        string app = Path.GetFullPath("Builds/RivetRats.app");
        string output = Path.GetFullPath("Builds/Rivet-Trials");
        Directory.CreateDirectory(output);
        var start = new System.Diagnostics.ProcessStartInfo {
            FileName = Path.Combine(app, "Contents/MacOS/" + GameName),
            Arguments = "-batchmode -noaudio -rivet-test -screen-width 1440 -screen-height 810 " +
                "-trial-output \"" + output + "\" -logFile \"" + Path.Combine(output,"player.log") + "\"",
            UseShellExecute = false
        };
        using (var player = System.Diagnostics.Process.Start(start)) {
            if (!player.WaitForExit(300000))
                throw new BuildFailedException("Standalone test timed out. Inspect " + output);
            if (player.ExitCode != 0 || !File.Exists(Path.Combine(output, "RivetTrial.txt")))
                throw new BuildFailedException("Standalone tests failed. Inspect " + output);
        }
        Debug.Log("Tested Mac player and captured frames in " + output);
    }

    [MenuItem("Rivet Rats/Build Windows")]
    public static void BuildWindows() => Build(BuildTarget.StandaloneWindows64, "Builds/Windows/RivetRats.exe");

    [MenuItem("Rivet Rats/Build Web")]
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
        var named=NamedBuildTarget.Standalone;
        bool native=target!=BuildTarget.WebGL;
        var title=PlayerSettings.productName;
        string previous=native?PlayerSettings.GetApplicationIdentifier(named):null;
        BuildReport report;
        try
        {
            PlayerSettings.productName=GameName;
            if(native)PlayerSettings.SetApplicationIdentifier(named,"games.saltwaterarcade.rivetrats");
            report=BuildPipeline.BuildPlayer(opts);
        }
        finally
        {
            PlayerSettings.productName=title;
            if(native)PlayerSettings.SetApplicationIdentifier(named,previous);
        }
        if (report == null || report.summary.result != BuildResult.Succeeded)
            throw new BuildFailedException("Rivet Rats build failed for " + target + ". Check the build log.");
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
