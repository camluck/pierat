using System;
using System.IO;
using Regatta;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Explicit, in-editor smoke test. Only an armed trial may start or stop Play.
[InitializeOnLoad]
public static class SeaTrials
{
    const string Menu = "Vector/Legacy baseline trials %#k";
    const string Harbor = "Assets/Harbor.unity";
    const string Key = "Regatta.SeaTrials.";
    static readonly string[] Frames = { "title", "grid", "pickup", "ramp", "delivery", "dodge" };
    static string folder;
    static RaceDirector game;
    static bool running, finished, jumped, dodged;
    static int frame, nextShot, sample, maxPies, errors, warnings;
    static float previousDelta, launchHeight, rampZ, deliveryAt, turnAt, jumpAt, dodgeAt, titleAt;
    static double deadline;

    static SeaTrials()
    {
        if (AssetDatabase.IsAssetImportWorkerProcess()) return;
        EditorApplication.playModeStateChanged += StateChanged;
        folder = SessionState.GetString(Key + "folder", "");
        if (!string.IsNullOrEmpty(folder))
        {
            errors = SessionState.GetInt(Key + "errors", 0);
            warnings = SessionState.GetInt(Key + "warnings", 0);
            Application.logMessageReceived += RecordLog;
        }
    }

    [MenuItem(Menu, true)]
    static bool Available() => string.IsNullOrEmpty(folder) && !EditorApplication.isPlayingOrWillChangePlaymode
        && !EditorApplication.isCompiling && !EditorApplication.isUpdating && !BuildPipeline.isBuildingPlayer;

    [MenuItem(Menu)]
    public static void Run()
    {
        if (!Available()) return;
        var scene = SceneManager.GetActiveScene();
        var harbor = AssetDatabase.LoadAssetAtPath<SceneAsset>(Harbor);
        var previous = EditorSceneManager.playModeStartScene;
        if (!harbor || SceneManager.sceneCount != 1 || scene.isDirty ||
            (!string.IsNullOrEmpty(scene.path) && scene.path != Harbor) ||
            (previous && previous != harbor) || PrefabStageUtility.GetCurrentPrefabStage() != null)
        {
            Debug.LogWarning("Sea trials need a clean Harbor scene or an untouched default scene and no other Play start scene.");
            return;
        }
        string path = Path.Combine(Application.dataPath, "..", "Builds", "Trials",
            DateTime.UtcNow.ToString("yyyyMMdd-HHmmss-fff"));
        path = Directory.CreateDirectory(path).FullName;
        File.WriteAllText(Path.Combine(path, "report.txt"), "Archived handling trials | Harbor | UTC "
            + DateTime.UtcNow.ToString("u") + Environment.NewLine);
        folder = path;
        errors = warnings = 0;
        SessionState.SetString(Key + "folder", folder);
        SessionState.SetBool(Key + "restoreNull", !previous);
        Application.logMessageReceived += RecordLog;
        EditorSceneManager.playModeStartScene = harbor;
        EditorApplication.isPlaying = true;
    }

    static void StateChanged(PlayModeStateChange state)
    {
        if (string.IsNullOrEmpty(folder)) return;
        if (state == PlayModeStateChange.EnteredPlayMode)
        {
            previousDelta = Time.captureDeltaTime;
            // Keep the camera frames and input pulses evenly spaced even on a slow GPU.
            Time.captureFramerate = 60;
            running = true;
            game = null;
            finished = jumped = dodged = false;
            frame = -1;
            nextShot = sample = maxPies = 0;
            launchHeight = 0;
            jumpAt = dodgeAt = deliveryAt = turnAt = -1;
            titleAt = Time.unscaledTime + .65f;
            deadline = EditorApplication.timeSinceStartup + 150;
            EditorApplication.update += Tick;
        }
        else if (state == PlayModeStateChange.ExitingPlayMode)
        {
            EditorApplication.update -= Tick;
            if (running) Time.captureDeltaTime = previousDelta;
            if (game) game.testDrive = false;
            running = false;
            if (!finished) Write("INCOMPLETE | Play mode interrupted.");
        }
        else if (state == PlayModeStateChange.EnteredEditMode)
        {
            Application.logMessageReceived -= RecordLog;
            if (SessionState.GetBool(Key + "restoreNull", false) && EditorSceneManager.playModeStartScene &&
                AssetDatabase.GetAssetPath(EditorSceneManager.playModeStartScene) == Harbor)
                EditorSceneManager.playModeStartScene = null;
            var path = folder;
            folder = null;
            SessionState.EraseString(Key + "folder");
            SessionState.EraseBool(Key + "restoreNull");
            SessionState.EraseInt(Key + "warnings");
            SessionState.EraseInt(Key + "errors");
            Debug.Log("Sea trials report at " + Path.Combine(path, "report.txt"));
        }
    }

    static void Write(string line) => File.AppendAllText(Path.Combine(folder, "report.txt"), line + Environment.NewLine);

    static void RecordLog(string text, string stack, LogType kind)
    {
        if (kind == LogType.Log || string.IsNullOrEmpty(folder)) return;
        if (kind == LogType.Warning) SessionState.SetInt(Key + "warnings", ++warnings);
        else SessionState.SetInt(Key + "errors", ++errors);
        Write(kind + " | " + text + (kind == LogType.Warning ? "" : "\n" + stack.TrimEnd()));
    }

    static string Image(int i) => Path.Combine(folder, Frames[i] + ".png");
    static void Capture()
    {
        ScreenCapture.CaptureScreenshot(Image(nextShot), 1);
        Write(FormattableString.Invariant($"frame {Frames[nextShot++]} | t={game.time:F3} | {Screen.width}x{Screen.height}"));
    }

    static bool ImagesReady()
    {
        for (int i = 0; i < Frames.Length; ++i)
            if (!File.Exists(Image(i)) || new FileInfo(Image(i)).Length < 32) return false;
        return true;
    }

    static void Stop(string reason)
    {
        if (!running || finished) return;
        finished = true;
        EditorApplication.update -= Tick;
        try
        {
            if (game && game.boats != null)
                foreach (var b in game.boats)
                    if (b) Write(FormattableString.Invariant($"P{b.id + 1} score={b.score} cargo={b.cargo} hp={b.hp} hits={b.hits} sunk={b.sunk} p={b.p:F2}"));
            bool pass = reason == null && errors == 0 && game && game.boats.Length == 4 &&
                maxPies > 0 && launchHeight > .5f && game.boats[0].score > 0 && jumped && dodged && ImagesReady();
            Write(FormattableString.Invariant($"max cargo={maxPies} ramp height={launchHeight:F2} jump={jumped} dodge={dodged} PNG requests={nextShot}/6 warnings={warnings} errors={errors}"));
            Write(pass ? "PASS" : "FAIL | " + (reason ?? "Check telemetry and console events above."));
        }
        finally { EditorApplication.isPlaying = false; }
    }

    static void Tick()
    {
        if (!running || finished || !EditorApplication.isPlaying) return;
        try
        {
            if (EditorApplication.timeSinceStartup > deadline) { Stop("Trial timed out."); return; }
            if (EditorApplication.isPaused || frame == Time.frameCount) return;
            frame = Time.frameCount;
            Step();
        }
        catch (Exception e) { Stop(e.ToString()); }
    }

    static void Step()
    {
        if (SceneManager.GetActiveScene().path != Harbor) { Stop("Expected Harbor."); return; }
        if (nextShot == 0)
        {
            if (Time.unscaledTime < titleAt) return;
            game = UnityEngine.Object.FindAnyObjectByType<RaceDirector>();
            if (!game || game.page != Page.Home) { Stop("Missing title or RaceDirector."); return; }
            Capture();
            titleAt = Time.unscaledTime + .2f;
            return;
        }
        if (nextShot == 1 && game.page == Page.Home)
        {
            if (Time.unscaledTime < titleAt || !File.Exists(Image(0))) return;
            game.testDrive = true;
            game.testInput = new Helm { gas = 1 };
            game.StartGame();
            // Use the opening lane's actual collider. The course spacing has
            // changed, but the hull length, ramp deck and jump timing haven't.
            rampZ = float.NaN;
            foreach (Transform part in game.course.root)
                if (part.name == "Launch" && part.position.z < 0 && Mathf.Abs(part.position.x) < 1)
                {
                    rampZ = part.position.z;
                    break;
                }
            if (float.IsNaN(rampZ)) { Stop("Missing launch ramp on the opening lane."); return; }
            Write(FormattableString.Invariant($"opening lane z | pie={Course.pies[0].z:F2} ramp={rampZ:F2} fish={game.goal.z:F2}"));
            Write("t(s) x y z m/s heading(deg) wet cargo score hp fuel canDodge");
            return;
        }
        if (game.page == Page.Grid)
        {
            if (nextShot == 1 && game.countdown <= 2.35f) Capture();
            return;
        }
        if (game.page != Page.Run) { Stop("Unexpected page " + game.page); return; }
        var player = game.boats[0];
        float t = game.time;
        var p = player.p;
        if (float.IsNaN(p.sqrMagnitude) || float.IsInfinity(p.sqrMagnitude) ||
            float.IsNaN(player.speed) || float.IsInfinity(player.speed))
        { Stop("Non-finite player state."); return; }
        if (t + .0001f >= sample * .1f)
        {
            ++sample;
            float heading = Mathf.Atan2(player.f.x, player.f.z) * Mathf.Rad2Deg;
            Write(FormattableString.Invariant($"{t:F3} {p.x:F2} {p.y:F2} {p.z:F2} {player.speed:F2} {heading:F1} {player.wet} {player.cargo} {player.score} {player.hp} {player.fuel:F0} {player.canDodge}"));
        }

        maxPies = Mathf.Max(maxPies, player.cargo);
        if (p.z > rampZ - 4 && p.z < rampZ + 15 && turnAt < 0) launchHeight = Mathf.Max(launchHeight, p.y);
        if (deliveryAt < 0 && player.score > 0) deliveryAt = t;
        // If an event fails, retain the frame at its deadline for diagnosis.
        if (nextShot == 2 && ((player.cargo > 0 && p.z >= Course.pies[0].z + 2) || t >= 2.65f)) Capture();
        else if (nextShot == 3 && (p.z >= rampZ + 4 || t >= 5.7f)) Capture();
        else if (nextShot == 4 && ((deliveryAt >= 0 && t >= deliveryAt + .1f) || t >= 7.8f)) Capture();

        // Keep full throttle past the expected 6.7 s bank. Allow a little
        // extra time if another boat knocked us off the opening line.
        if (t >= 7 && nextShot >= 5 && turnAt < 0) turnAt = t;
        if (turnAt >= 0 && jumpAt < 0)
        {
            game.testInput.turn = -1;
            if ((player.f.z < -.86f || t >= turnAt + 1.65f) && player.wet)
            {
                game.testInput.turn = 0;
                game.testInput.jump = true;
                jumpAt = t;
            }
        }
        if (jumpAt >= 0 && dodgeAt < 0 && !player.wet && player.canDodge)
        {
            jumped = true;
            if (t >= jumpAt + .22f)
            {
                game.testInput.jump = true;
                dodgeAt = t;
            }
        }
        if (dodgeAt >= 0 && !player.wet && !player.canDodge) dodged = true;
        if (nextShot == 5 && turnAt >= 0 && ((dodged && t >= dodgeAt + .17f) || t >= turnAt + 2.85f)) Capture();
        if (turnAt >= 0 && t >= turnAt + 3.25f && ImagesReady()) Stop(null);
        else if (t >= 13) Stop("Missing PNG output.");
    }
}
