using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UIElements;

/// <summary>
/// Pictures without a window.   tools/u.sh &lt;owner&gt; Shot.Take -out build/shots/x.png [-w 1600] [-h 900] [-t 2,8,20] [-method Class.Method] [-each Class.Method] [-tier 2] [-noui]
///   -t       game seconds at which a picture is taken (x_02.0.png, ... when there are several). Time runs in even steps of 1/30 s, however slow the machine is
///   -method  static method called once, after the first frame (cheat a state, move the camera); -each is called every frame with or without a float (seconds)
/// Runs the real Main scene in play mode, camera and UI put together as the player sees them. Everything written with Debug.Log("NLS ...") shows up on the console.
/// Shot.Stage / Shot.Snap are for your own edit-mode pictures of one thing.
/// </summary>
public static class Shot
{
    /// <summary>The shot server (ShotServer.cs) passes the switches of each request in NLS_ARGS; otherwise they come from the command line.</summary>
    public static string[] Args => Environment.GetEnvironmentVariable("NLS_ARGS") is string s && s.Length > 0 ? s.Split('\x1f') : Environment.GetCommandLineArgs();
    public static string Arg(string n, string d = null) { var a = Args; int i = Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : d; }
    public static bool Flag(string n) => Array.IndexOf(Args, n) >= 0;
    static float F(string s) => float.Parse(s, System.Globalization.CultureInfo.InvariantCulture);
    /// <summary>Relative paths count from the project root (the folder with tools/), not from the copy of the Unity project.</summary>
    public static string Full(string p) => Path.IsPathRooted(p) ? p : Path.Combine(Environment.GetEnvironmentVariable("NLS_ROOT") ?? Path.GetFullPath(Application.dataPath + "/../.."), p);

    static float[] at; static int next, errors; static string file; static int w, h; static MethodInfo once, each; static double wall; static bool ui; static readonly HashSet<string> said = new();

    static void End(int code) { if (ShotServer.On) { EditorApplication.update -= Step; ShotServer.Done(code); } else EditorApplication.Exit(code); }
    public static void Take()
    {
        if (Arg("-tier") is string q) { QualitySettings.SetQualityLevel(int.Parse(q)); Environment.SetEnvironmentVariable("NLS_TIER", q); } else Environment.SetEnvironmentVariable("NLS_TIER", null);
        EditorSceneManager.OpenScene("Assets/Scenes/Main.unity"); EditorSettings.enterPlayModeOptionsEnabled = !ShotServer.On; EditorSettings.enterPlayModeOptions = ShotServer.On ? EnterPlayModeOptions.None : EnterPlayModeOptions.DisableDomainReload | EnterPlayModeOptions.DisableSceneReload; Watching = false;
        if (!ShotServer.On) Watch(); EditorApplication.EnterPlaymode();
    }
    /// <summary>Reads the switches and starts looking at every frame. The server calls it again after the domain reload of entering play mode.</summary>
    public static bool Watching;
    public static void Watch()
    {
        Watching = true; lastFrame = -1; frames = errors = 0; began = false; panels.Clear(); said.Clear(); Application.logMessageReceived -= Log; EditorApplication.update -= Step;   // the editor may keep statics from the last request
        at = Arg("-t", "3").Split(',').Select(F).OrderBy(x => x).ToArray(); next = 0; file = Full(Arg("-out", "build/shots/shot.png")); w = int.Parse(Arg("-w", "1600")); h = int.Parse(Arg("-h", "900")); once = Find(Arg("-method")); each = Find(Arg("-each")); ui = !Flag("-noui");
        Application.logMessageReceived += Log; wall = EditorApplication.timeSinceStartup; EditorApplication.update += Step;
    }
    static MethodInfo Find(string n) { if (string.IsNullOrEmpty(n)) return null; var m = U.Method(n); if (m == null) Debug.LogError("SHOT no static method " + n); return m; }
    static void Log(string m, string stack, LogType t) { if (t == LogType.Log || t == LogType.Warning) return; errors++; string k = m.Split('\n')[0]; if (said.Count < 30 && said.Add(k)) Debug.Log("SHOT error: " + k + "  " + string.Join(" < ", stack.Split('\n').Where(l => l.Contains(" (at ") || l.Contains(":")).Take(3).Select(l => l.Trim()))); }

    static int lastFrame = -1, frames; static RenderTexture shot, over; static readonly List<PanelSettings> panels = new(); static bool began;
    static void Step()
    {
        if (EditorApplication.timeSinceStartup - wall > float.Parse(Arg("-limit", "240"))) { Debug.Log($"SHOT gave up after {EditorApplication.timeSinceStartup - wall:0} s: playing {EditorApplication.isPlaying}, frame {Time.frameCount}"); End(4); return; }
        if (!EditorApplication.isPlaying) return; EditorApplication.QueuePlayerLoopUpdate(); if (Time.frameCount == lastFrame) return; lastFrame = Time.frameCount; Time.captureDeltaTime = 1f / 30;
        try
        {
            if (!began) { began = true; shot = new RenderTexture(w, h, 32, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); over = new RenderTexture(w, h, 32, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); shot.Create(); over.Create(); }
            if (++frames == 2 && once != null) once.Invoke(null, null); float t = frames / 30f;
            if (each != null) each.Invoke(null, each.GetParameters().Length == 1 ? new object[] { t } : null);
            if (ui) foreach (var d in UnityEngine.Object.FindObjectsByType<UIDocument>(FindObjectsInactive.Include)) if (d.panelSettings && !panels.Contains(d.panelSettings)) { panels.Add(d.panelSettings); d.panelSettings.targetTexture = over; d.panelSettings.clearColor = true; d.panelSettings.colorClearValue = Color.clear; }
            var cam = Main(); if (cam && cam.aspect != (float)w / h) cam.aspect = (float)w / h;
            // The last frames before a picture are drawn for real, so anything that builds up over frames (mirror, history, eased exposure) has done so.
            if (next < at.Length && t >= at[next] - .3f && cam) Draw(cam, shot);
            if (next < at.Length && t >= at[next])
            {
                if (!cam) { Debug.LogError("SHOT no camera"); End(5); return; }
                string f = at.Length == 1 ? file : Path.Combine(Path.GetDirectoryName(file), Path.GetFileNameWithoutExtension(file) + "_" + at[next].ToString("00.0", System.Globalization.CultureInfo.InvariantCulture) + Path.GetExtension(file)); Save(f); next++;
            }
            if (next >= at.Length) { Debug.Log($"SHOT ok, {errors} errors, {frames} frames in {EditorApplication.timeSinceStartup - wall:0} s"); EditorApplication.update -= Step; End(errors > 0 && Flag("-strict") ? 6 : 0); }
        }
        catch (Exception e) { Debug.Log("SHOT failed: " + (e.InnerException ?? e)); End(5); }
    }
    static Camera Main() { var c = Camera.main; if (c && c.isActiveAndEnabled) return c; foreach (var x in Camera.allCameras) if (!x.targetTexture) return x; return null; }

    public static void Draw(Camera c, RenderTexture rt)
    {
        var rq = new RenderPipeline.StandardRequest { destination = rt }; if (RenderPipeline.SupportsRenderRequest(c, rq)) RenderPipeline.SubmitRenderRequest(c, rq); else { var o = c.targetTexture; c.targetTexture = rt; c.Render(); c.targetTexture = o; }
    }
    static Color32[] Read(RenderTexture rt) { var o = RenderTexture.active; RenderTexture.active = rt; var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false); t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); t.Apply(); RenderTexture.active = o; var p = t.GetPixels32(); UnityEngine.Object.DestroyImmediate(t); return p; }
    static void Save(string f)
    {
        var a = Read(shot); if (panels.Count > 0)
        {   // the UI texture holds premultiplied colour: put it over the picture in linear light, as the screen does
            var b = Read(over); var lin = new float[256]; for (int i = 0; i < 256; i++) lin[i] = Mathf.GammaToLinearSpace(i / 255f);
            for (int i = 0; i < a.Length; i++) { var u = b[i]; if (u.a == 0 && u.r == 0 && u.g == 0 && u.b == 0) continue; float k = 1 - u.a / 255f; byte M(byte x, byte y) => (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.LinearToGammaSpace(lin[x] * k + lin[y]) * 255), 0, 255); a[i] = new Color32(M(a[i].r, u.r), M(a[i].g, u.g), M(a[i].b, u.b), 255); }
        }
        Write(f, a, w, h);
    }
    static void Write(string f, Color32[] a, int w, int h) { for (int i = 0; i < a.Length; i++) a[i].a = 255; var t = new Texture2D(w, h, TextureFormat.RGBA32, false); t.SetPixels32(a); Directory.CreateDirectory(Path.GetDirectoryName(f)); File.WriteAllBytes(f, f.EndsWith("jpg") ? t.EncodeToJPG(92) : t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t); double m = 0; for (int i = 0; i < a.Length; i += 97) m += a[i].r + a[i].g + a[i].b; Debug.Log($"SHOT {f}  average {m / (a.Length / 97 + 1) / 3:0}"); }

    // ---------------------------------------------------------------- for pictures of one thing, in edit mode
    /// <summary>An empty scene with a sun and a camera, ready for your own objects.</summary>
    public static Camera Stage(Vector3 from, Vector3 look, float fov = 35, Vector3? sun = null)
    {
        EditorSceneManager.NewScene(NewSceneSetup.EmptyScene); QualitySettings.SetQualityLevel(int.Parse(Arg("-tier", "2"))); RenderSettings.skybox = null; RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.ambientLight = new Color(.35f, .4f, .5f);
        var l = new GameObject("Sun").AddComponent<Light>(); l.type = LightType.Directional; l.shadows = LightShadows.Soft; l.intensity = 1.6f; l.color = new Color(1, .93f, .82f); l.transform.rotation = Quaternion.LookRotation(-(sun ?? new Vector3(.5f, .75f, .35f)).normalized); RenderSettings.sun = l;
        var c = new GameObject("Cam") { tag = "MainCamera" }.AddComponent<Camera>(); c.nearClipPlane = .1f; c.farClipPlane = 900; c.fieldOfView = fov; c.allowHDR = true; c.clearFlags = CameraClearFlags.SolidColor; c.backgroundColor = new Color(.42f, .55f, .68f); c.transform.SetPositionAndRotation(from, Quaternion.LookRotation(look - from)); return c;
    }
    public static void Snap(Camera c, string f, int w = 1600, int h = 900) { var rt = new RenderTexture(w, h, 32, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB); c.aspect = (float)w / h; for (int i = 0; i < 2; i++) Draw(c, rt); Write(Full(f), Read(rt), w, h); rt.Release(); }
}

/// <summary>The way in for tools/u.sh: refreshes what Setup keeps, runs one static method, and turns exceptions into an exit code. A method that starts play mode ends the editor itself.</summary>
public static class U
{
    public static MethodInfo Method(string n)
    {
        int i = n.LastIndexOf('.'); if (i < 0) return null; string c = n.Substring(0, i), m = n.Substring(i + 1); const BindingFlags B = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;
        foreach (var a in AppDomain.CurrentDomain.GetAssemblies()) { var t = a.GetType(c) ?? a.GetType("NLS." + c); var r = t?.GetMethod(m, B); if (r != null) return r; } return null;
    }
    public static void Run()
    {
        int code = 0; try
        {
            if (Pack.Land()) AssetDatabase.Refresh(); if (Shot.Flag("-setup") || !File.Exists("Assets/Scenes/Main.unity") || !GraphicsSettings.defaultRenderPipeline) Setup.Run(); else Setup.Refs();
            string n = Shot.Arg("-call"); if (!string.IsNullOrEmpty(n)) { var m = Method(n); if (m == null) { Debug.Log("NLS no static method " + n); code = 2; } else { m.Invoke(null, null); Debug.Log("NLS ran " + n); } }
        }
        catch (Exception e) { Debug.Log("NLS failed: " + (e.InnerException ?? e)); code = 1; }
        if (EditorApplication.isPlayingOrWillChangePlaymode && code == 0) return; EditorApplication.Exit(code);
    }
}
