// Switches for tests, captures and films. Does nothing in a normal game.
// Command line:  -act 3 -shot name@6 -shot other@12 -out dir -tier 2 -hud 0 -lab 7 off -size 1920x1080 -state file -do "hold 1 9 -4; wait 1.6; release; wait 2; shot lava" -pilot 8 -seed 5 -fresh -nosave -stay -fps 30
// Page address:  ?act=3&tier=1&hud=0&pilot=8&do=hold 1 9 -4;wait 2;release      Page script:  nls.cmd("give 1e6")  or  unityInstance.SendMessage("Main", "Cmd", "stats"), answer in window.nlsStats
using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Scripting;
using UnityEngine.UIElements;

namespace NLS
{
    [Preserve]
    public sealed class Dev : MonoBehaviour, IView
    {
        public static Dev I;
        public static bool Fresh, NoSave, Shooting, HudOff, NumsOff; public static int Seed, Tier = -1; public static float PilotSpeed; public static string SaveSlot = "", Out = ".";
        static readonly List<string> args = new(); static readonly List<(float at, string name)> shots = new(); static string script; static bool stay; static int maxFps;
        static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        static float F(string s, float d = 0) => float.TryParse(s, NumberStyles.Float, Inv, out var v) ? v : d;
        static double D(string s, double d = 0) => double.TryParse(s, NumberStyles.Float, Inv, out var v) ? v : d;
        static string Arg(string k) { int i = args.IndexOf("-" + k); return i < 0 ? null : i + 1 < args.Count && !(args[i + 1].StartsWith("-") && !float.TryParse(args[i + 1], NumberStyles.Float, Inv, out _)) ? args[i + 1] : ""; }
        static bool Has(string k) => args.Contains("-" + k);

        /// <summary>First thing Main does, before the save is read.</summary>
        public static void ReadSwitches()
        {
            args.Clear(); shots.Clear(); Fresh = NoSave = Shooting = HudOff = NumsOff = stay = false; Seed = 0; Tier = -1; PilotSpeed = 0; SaveSlot = ""; script = null; Main.BeforeTick = null; Out = Application.platform == RuntimePlatform.WebGLPlayer ? "" : ".";
            try
            {
                if (Application.platform == RuntimePlatform.WebGLPlayer) { string u = Application.absoluteURL ?? ""; int q = u.IndexOf('?'); if (q >= 0) foreach (var kv in u.Substring(q + 1).Split('#')[0].Split('&')) { int e = kv.IndexOf('='); args.Add("-" + (e < 0 ? kv : kv.Substring(0, e)).ToLowerInvariant()); if (e >= 0) args.Add(Uri.UnescapeDataString(kv.Substring(e + 1).Replace('+', ' '))); } }
                else if (!Application.isMobilePlatform) args.AddRange(Application.isEditor && Environment.GetEnvironmentVariable("NLS_ARGS") is string sent && sent.Length > 0 ? sent.Split('\x1f') : Environment.GetCommandLineArgs());
                if (Has("tier")) Tier = Mathf.Clamp((int)F(Arg("tier")), 0, 3); if (Has("seed")) Seed = (int)F(Arg("seed")); Fresh = Has("fresh"); NoSave = Has("nosave"); stay = Has("stay"); script = Arg("do"); if (script == "") script = null; HudOff = Arg("hud") == "0"; if (Has("out")) Out = Arg("out");
                if (Has("pilot")) { PilotSpeed = Mathf.Clamp(F(Arg("pilot"), 8), .25f, 60); Fresh = !Has("act") && !Has("state") && !Has("resume"); }
                for (int i = 0; i + 1 < args.Count; i++) if (args[i] == "-shot") foreach (var s in args[i + 1].Split(',')) { var p = s.Split('@'); shots.Add((p.Length > 1 ? F(p[1]) : 4, p[0])); }
                shots.Sort((a, b) => a.at.CompareTo(b.at)); Shooting = shots.Count > 0 || Has("fps"); maxFps = (int)F(Arg("fps") ?? "0"); Time.captureFramerate = maxFps;
                // Tests must never touch the player's own island.
                if (Shooting || script != null || PilotSpeed > 0 || Has("act") || Has("state") || Has("slot")) SaveSlot = Has("slot") ? Arg("slot") : "dev"; if ((Shooting || Application.isEditor && Application.isBatchMode) && !Has("slot")) NoSave = true;
                if (Has("size")) { var p = Arg("size").Split('x'); if (p.Length == 2) Screen.SetResolution((int)F(p[0]), (int)F(p[1]), false); }
            }
            catch (Exception e) { Main.Oops("switches", e); }
        }
        public static Game StartState()
        {
            string f = Arg("state"); if (!string.IsNullOrEmpty(f)) { if (!File.Exists(f)) { Debug.LogWarning("DEV no file " + f); return null; } return Store.Parse(File.ReadAllBytes(f)); }
            string a = Arg("act"); return string.IsNullOrEmpty(a) ? null : Mature((int)F(a, 1), F(Arg("ripe"), .7f));
        }

        void Awake() { I = this; }
        /// <summary>The editor honours Quit and would end play mode before its picture is taken.</summary>
        static void Leave() { if (!Application.isEditor) Application.Quit(Main.Errors > 0 ? 3 : 0); }
        public void Begin(Game g)
        {
            for (int i = 0; i < args.Count; i++) if (args[i] == "-lab" && i + 1 < args.Count) foreach (var k in args[i + 1].Split(',')) Lab.Set((int)F(k), i + 2 < args.Count && args[i + 2] == "on");
            if (script != null) StartCoroutine(Play(script));
        }
        public void OnQuality(int tier) { } public void OnReset(Game g) { } public void OnEvents(Game g, List<Ev> evs) { }
        int shot; bool snapping; float ms = 16; bool hid;
        public void Frame(Game g, float dt, float alpha)
        {
            ms = Mathf.Lerp(ms, Time.unscaledDeltaTime * 1000, .05f); if (HudOff != hid || HudOff && Time.frameCount % 30 == 5) Hud(!HudOff);
            if (snapping || shot >= shots.Count) return;
            if (Main.RealTime >= shots[shot].at) StartCoroutine(Snap(shots[shot++].name, shot >= shots.Count && !stay && script == null));
        }
        void Hud(bool on) { hid = !on; foreach (var d in FindObjectsByType<UIDocument>(FindObjectsSortMode.None)) if (d.rootVisualElement != null) d.rootVisualElement.style.display = on ? DisplayStyle.Flex : DisplayStyle.None; }

        IEnumerator Snap(string file, bool last)
        {
            snapping = true; yield return new WaitForEndOfFrame(); var t = ScreenCapture.CaptureScreenshotAsTexture();
            try
            {
                if (Application.platform == RuntimePlatform.WebGLPlayer) Report("shot", "{\"name\":\"" + file + "\",\"w\":" + t.width + ",\"h\":" + t.height + "}");
                else { if (!file.Contains(".")) file += ".png"; var p = Path.Combine(Out, file); Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(p))); File.WriteAllBytes(p, file.EndsWith("jpg") ? t.EncodeToJPG(92) : t.EncodeToPNG()); Debug.Log($"SHOT {file} {t.width}x{t.height} t {Main.RealTime:0.0} errors {Main.Errors}"); }
            }
            catch (Exception e) { Main.Oops("shot", e); }
            Destroy(t); snapping = false; if (last && !Application.isEditor) { Debug.Log("DEV done, errors " + Main.Errors + " " + Main.LastError); yield return null; Leave(); }
        }

        /// <summary>film name seconds [&amp;]   every frame as a picture, for trailers. Use it with -fps 30: then a slow machine films at full speed. With &amp; the script goes on while the camera runs.</summary>
        IEnumerator Film(string name, float seconds, string side)
        {
            if (side == "&") { StartCoroutine(Film(name, seconds, "")); yield break; }
            Directory.CreateDirectory(Path.Combine(Out, name)); int n = Mathf.RoundToInt(seconds * (Time.captureDeltaTime > 0 ? 1 / Time.captureDeltaTime : 30)); var end = new WaitForEndOfFrame();
            for (int i = 0; i < n; i++) { yield return end; var t = ScreenCapture.CaptureScreenshotAsTexture(); File.WriteAllBytes(Path.Combine(Out, name, i.ToString("0000") + ".jpg"), t.EncodeToJPG(96)); Destroy(t); }
            Debug.Log($"FILM {name} {n} frames errors {Main.Errors}");
        }

        IEnumerator Play(string s)
        {
            yield return null; foreach (var raw in s.Split(';'))
            {
                var a = raw.Trim(); if (a == "") continue; var w = a.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (w[0] == "wait") { for (float e = Main.RealTime + F(w.Length > 1 ? w[1] : "1"); Main.RealTime < e;) yield return null; }
                else if (w[0] == "until") { float e = Main.RealTime + 600; while (Main.RealTime < e && !(w[1] == "band" ? Main.G.Pressure >= Main.G.Band0 + .03f : w[1] == "calm" ? !Main.G.Erupting : w[1] == "act" ? Main.G.Act >= (int)F(w[2]) : Main.G.Phase.ToString().ToLowerInvariant() == w[1])) yield return null; }
                else if (w[0] == "shot") yield return Snap(w.Length > 1 ? w[1] : "shot", false);
                else if (w[0] == "film") yield return Film(w.Length > 1 ? w[1] : "film", w.Length > 2 ? F(w[2], 5) : 5, w.Length > 3 ? w[3] : "");
                else { try { Run(a); } catch (Exception e) { Main.Oops("do " + a, e); } yield return null; }
            }
            if (!stay && shot >= shots.Count && Application.platform != RuntimePlatform.WebGLPlayer) { Debug.Log("DEV done, errors " + Main.Errors + " " + Main.LastError); Leave(); }
        }

        /// <summary>One command. The page and the command line both come here.</summary>
        public static void Run(string line)
        {
            var w = line.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries); if (w.Length == 0) return; string A(int i) => i < w.Length ? w[i] : ""; var g = Main.G; string said = null;
            switch (w[0].ToLowerInvariant())
            {
                case "act": SaveSlot = "dev"; Main.Adopt(Mature((int)F(A(1), 1), F(A(2), .7f))); break;
                case "speed": Main.Speed = Mathf.Clamp(F(A(1), 1), 0, 100); Main.Pace(); break;
                case "give": g.Offerings += D(A(1), 1000); break;
                case "buy": if (A(1) == "all") { for (int n = 0; n < 400; n++) { bool any = false; foreach (var u in Data.Ups) if (g.State(u.Id) == UpState.Open) { g.Offerings = Math.Max(g.Offerings, g.CostOf(u.Id) * 1.01); any |= g.Buy(u.Id); } if (!any) break; } } else said = g.Buy(A(1)) ? "bought" : "no: " + g.State(A(1)); break;
                case "time": g.Day = Mathf.Repeat(F(A(1), .5f), 1); break;
                case "rain": g.Rain = Mathf.Clamp01(F(A(1), 1)); break;
                case "hold": Hand.Fake = true; Hand.FakeHand = new PlayerHand { Hold = A(1) != "0", Aim = true, X = F(A(2)), Z = F(A(3)) }; break;
                case "aim": Hand.Fake = true; Hand.FakeHand.Aim = true; Hand.FakeHand.X = F(A(1)); Hand.FakeHand.Z = F(A(2)); break;
                case "release": Hand.FakeHand.Hold = false; break;
                case "hand": Hand.Fake = false; Hand.FakeHand = default; break;
                case "save": Main.SaveNow("cmd"); said = "saved " + Store.SavedAt.ToString("o") + " " + Store.Problem; break;
                case "load": { var l = Store.Load(out _); if (l != null) Main.Adopt(l); said = l != null ? "loaded" + (Store.Recovered ? " from a backup" : "") : "nothing to load"; break; }
                case "spoil": Store.Spoil(A(1)); break;
                case "export": said = Main.Export(); break;
                case "import": said = Main.Import(line.Substring(line.IndexOf(' ') + 1)) ?? "ok"; break;
                case "reset": Main.Reset(); break;
                case "away": Main.Away = g.Offline(D(A(1), 3600)); break;
                case "sleep": g.Sleep(); break;
                case "ready": foreach (var q in g.Goals()) q.Done = true; break;                                           // every goal of this act met: you may sleep
                case "depth": Inner(g, "deepUp", 4000 - F(A(1), 120)); Inner(g, "rise", 0f); break;                         // metres of water left, act 5
                case "ending": if (g.Act == 5) typeof(Game).GetMethod("StartEnding", Own)?.Invoke(g, null); break;
                case "credits": g.Phase = Phase.Credits; g.SceneT = F(A(1)); break;
                case "memory": g.ChooseMemory((int)F(A(1))); break;
                case "skip": g.SkipScene(); break;
                case "stay": g.StayAwake((int)F(A(1), 1)); break;
                case "vent": said = g.PlaceVent(F(A(1)), F(A(2))) ? "ok" : "no"; break;
                case "recipe": g.SetRecipe((Recipe)(int)F(A(1))); break;
                case "temper": g.SetTemper((Temper)(int)F(A(1))); break;
                case "tier": Prefs.SetTier((int)F(A(1), -1)); break;
                case "nums": NumsOff = A(1) == "0"; break;
                case "hud": HudOff = A(1) == "0"; break;
                case "lab": if (A(1) == "all") Lab.All(A(2) != "off"); else Lab.Set((int)F(A(1)), A(2) != "off"); break;
                case "cam": if (Rig.I) { if (A(1) == "") { Rig.Pose = new Vector3(float.NaN, 0, 0); Rig.PoseAt = null; } else { Rig.Pose = new Vector3(F(A(1)), F(A(2), 28), F(A(3), 80)); Rig.PoseAt = A(4) == "" ? null : new Vector3(F(A(4)), F(A(5)), F(A(6))); } } break;   // yaw elevation distance [x y z]
                case "frame": Rig.TryLens = F(A(1)); Rig.TryElev = F(A(2)); break;     // lens, elevation: degrees to add
                case "zoom": Rig.I?.Zoom(F(A(1)), new Vector3(F(A(2)), 0, F(A(3)))); break;
                case "orbit": Rig.I?.Orbit(F(A(1)), F(A(2))); break;
                case "look": Rig.I?.Look(new Vector3(F(A(1)), F(A(2)), F(A(3))), F(A(4), 40), F(A(5), 3), true); break;
                case "calm": Prefs.Calm = A(1) != "0"; Prefs.Set(); break;
                case "text": Prefs.TextSize = F(A(1), 1); Prefs.Set(); break;
                case "pilot": if (A(1) == "off") Pilot.Stop(); else Pilot.Go(F(A(1), 8)); break;
                case "shot": if (I) I.StartCoroutine(I.Snap(A(1) == "" ? "shot" : A(1), false)); break;
                case "inside": if (A(1) == "off") Ui.I?.CloseInside(); else Ui.I?.OpenInside(A(1) == "" ? null : A(1)); break;      // inside [upgrade id]: that room and that bud
                case "room": Inside.I?.Focus((int)F(A(1))); break;
                case "size": { var p = A(1).Split('x'); Screen.SetResolution((int)F(p[0]), (int)F(p[1]), false); break; }
                case "write": File.WriteAllBytes(A(1), Store.Bytes(g)); said = "wrote " + A(1); break;
                case "stats": break;
                case "quit": Leave(); break;
                default: said = "what is " + w[0]; break;
            }
            string st = Stats(said); if (w[0] == "stats" || said != null) Debug.Log("STATS " + (st.Length > 900 ? st.Substring(0, 900) : st)); Report("stats", st);
        }
        const System.Reflection.BindingFlags Own = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
        static void Inner(Game g, string field, float v) => typeof(Game).GetField(field, Own)?.SetValue(g, v);
        static string Num(double v) => double.IsFinite(v) ? v.ToString("0.###", Inv) : "\"" + v + "\"";
        static string Q(string s) { var b = new StringBuilder("\""); foreach (char c in s ?? "") if (c is '"' or '\\') b.Append('\\').Append(c); else if (c < ' ') b.Append(' '); else b.Append(c); return b.Append('"').ToString(); }
        public static string Stats(string said = null)
        {
            var g = Main.G; int hidden = 0, own = 0; foreach (var u in Data.Ups) if (g.Level(u.Id) > 0) own++; else hidden++;
            var b = new StringBuilder(600); void Add(string k, string v) { b.Append(b.Length == 0 ? "{" : ",").Append('"').Append(k).Append("\":").Append(v); }
            Add("phase", Q(g.Phase.ToString())); Add("act", Num(g.Act)); Add("time", Num(g.Time)); Add("actTime", Num(g.ActTime)); Add("day", Num(g.Day)); Add("area", Num(g.Area)); Add("peak", Num(g.Peak)); Add("green", Num(g.Green)); Add("people", Num(g.People)); Add("offerings", Num(g.Offerings)); Add("rate", Num(g.Rate)); Add("earned", Num(g.Earned)); Add("pressure", Num(g.Pressure)); Add("erupting", g.Erupting ? "true" : "false");
            Add("ups", Num(own)); Add("features", Num(g.Features.Count)); Add("sites", Num(g.Sites.Count)); Add("folk", Num(g.Folk.Count)); Add("vents", Num(g.Vents.Count)); Add("chain", Num(g.Chain.Count)); Add("requests", Num(g.Requests.Count)); Add("depth", Num(g.Depth)); Add("canSleep", g.CanSleep ? "true" : "false");
            Add("ms", Num(I ? I.ms : 0)); Add("tier", Num(Prefs.Tier)); Add("w", Num(Screen.width)); Add("h", Num(Screen.height)); Add("device", Q(Hand.LastDevice.ToString())); Add("hold", Hand.Hold ? "true" : "false"); Add("aimX", Num(Hand.Point.x)); Add("aimZ", Num(Hand.Point.z)); Add("cam", Num(Rig.I ? Rig.I.Distance : 0)); Add("yaw", Num(Rig.I ? Rig.I.Yaw : 0));
            Add("heapMB", Num(GC.GetTotalMemory(false) / 1048576.0)); Add("nativeMB", Num(UnityEngine.Profiling.Profiler.GetTotalAllocatedMemoryLong() / 1048576.0)); Add("errors", Num(Main.Errors)); Add("lastError", Q(Main.LastError)); Add("recovered", Store.Recovered ? "true" : "false"); Add("speed", Num(Main.Speed)); Add("ready", "true"); if (said != null) Add("said", Q(said)); return b.Append('}').ToString();
        }
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern void NlsReport(string key, string json);
        public static void Report(string key, string json) { try { NlsReport(key, json); } catch { } }
#else
        public static void Report(string key, string json) { }
#endif

        // ---------------------------------------------------------------- a believable island, quickly
        /// <summary>Plays the real rules with the pilot's own hands and a full purse until the given act is well under way (ripe 0 = just begun, 1 = about to end). Kept on disk, so the second time is instant.</summary>
        public static Game Mature(int act, float ripe = .7f, int seed = 11)
        {
            act = Mathf.Clamp(act, 1, 5); string dir = Path.Combine(Application.persistentDataPath, "dev"), file = Path.Combine(dir, $"act{act}-{ripe.ToString("0.0", Inv)}-{Application.buildGUID}.isl"); string root = Application.isEditor ? Environment.GetEnvironmentVariable("NLS_ROOT") : null, made = string.IsNullOrEmpty(root) ? null : Path.Combine(root, "build", "dev", $"act{act}-{ripe.ToString("0.0", Inv)}.isl"); if (made != null && File.Exists(made)) file = made;      // made beforehand by the console player
            if (!Has("again")) try { if (File.Exists(file)) { var k = Store.Parse(File.ReadAllBytes(file)); if (k != null) return k; } } catch { }
            double t0 = Time.realtimeSinceStartupAsDouble; float budget = Application.platform == RuntimePlatform.WebGLPlayer ? 60 : 240; var g = Brain.Grow(act, ripe, seed, () => Time.realtimeSinceStartupAsDouble - t0 > budget);
            g.Offerings = Math.Min(g.Offerings, Math.Max(500, g.Rate * 90)); Debug.Log($"DEV act {act} in {Time.realtimeSinceStartupAsDouble - t0:0.0} s, area {g.Area:0}, people {g.People}");
            try { Directory.CreateDirectory(dir); File.WriteAllBytes(file, Store.Bytes(g)); } catch { }
            return g;
        }
    }
}
