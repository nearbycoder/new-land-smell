// The one object in the scene: loads the save, creates every view, runs the rules at 30 Hz and hands each frame round.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Scripting;

namespace NLS
{
    /// <summary>Anything that shows, plays or reads the game. A MonoBehaviour with `public static X I`; Main adds it to its own child object and calls these, in the order of Main.Names.</summary>
    public interface IView
    {
        void Begin(Game g);                             // once, after every view exists (so X.I of the others is set, though they may not have begun)
        void Frame(Game g, float dt, float alpha);      // every frame after the rules ran. dt = real seconds, clamped to 0.1; alpha 0..1 = how far we are between the last rules step and the next
        void OnEvents(Game g, List<Ev> evs);            // once per frame, only when something happened
        void OnQuality(int tier);                       // once after Begin, then whenever Prefs.Tier changes
        void OnReset(Game g);                           // the game object was replaced (new game, import, load): forget everything about the old one
    }

    [DefaultExecutionOrder(-100), Preserve]
    public sealed class Main : MonoBehaviour
    {
        public static Main I; public static Game G;
        public static readonly List<Ev> Evs = new(256);             // this frame's events, valid from IView.OnEvents to the end of LateUpdate
        public static readonly List<IView> Views = new();
        public static float Speed = 1;                              // pilot runs and tests; players always have 1
        public static bool Paused;                                  // set by the settings page and the title of a phone turned the wrong way
        public static float Alpha, Dt, RealTime;                    // RealTime: seconds the game has been on screen, never jumps
        public static int Errors; public static string LastError = "";
        public static OfflineReport Away;                           // what happened while you were out. The UI shows it and sets it back to null
        public static Action<Game> BeforeTick;                       // the pilot's hands: called before every step of the rules
        public static event Action<string> Saved;                   // why it was saved ("auto", "buy"...), for a small sign in the corner

        // Created in this order. A name with no class behind it is skipped, so the game runs while parts are still missing.
        public static readonly string[] Names = { "Prefs", "Models", "Sky", "Land", "Sea", "Living", "Folks", "Fx", "Inside", "Air", "Rig", "Hand", "Sound", "Ui", "Pilot", "Dev" };

        readonly HashSet<string> said = new(); readonly List<IView> order = new();
        float acc, saveIn = 20, saveSoon = -1; bool ready; int act = -1, frames; Phase phase; DateTime seen; bool focused = true;

        void Awake()
        {
            if (I != null && I != this) { Destroy(gameObject); return; }
            I = this; name = "Main"; Views.Clear(); Evs.Clear(); Errors = 0; Speed = 1; Paused = false; Away = null; RealTime = 0;
            DontDestroyOnLoad(gameObject); Application.runInBackground = true; Time.maximumDeltaTime = .2f; Physics.simulationMode = SimulationMode.Script;
            Dev.ReadSwitches(); Rig.MakeCamera();
            G = Boot(out double gone); G.Events.Clear(); act = G.Act; phase = G.Phase; seen = DateTime.UtcNow;
            foreach (var n in Names) Make(n);
            foreach (var v in Views) Safe(v, "Begin", static (v, g) => v.Begin(g));
            Prefs.Apply(); Store.Hook(); foreach (var v in Views) Safe(v, "OnQuality", static (v, g) => v.OnQuality(Prefs.Tier));
            // The camera moves first each frame, so nothing that faces it is a frame late.
            foreach (var v in Views) if (v is Rig) order.Add(v); foreach (var v in Views) if (v is not Rig) order.Add(v);
            Pace(); GoneFor(gone); ready = true;
        }

        static Game Boot(out double gone)
        {
            gone = 0; Game g = null;
            try { g = Dev.StartState(); } catch (Exception e) { Oops("start state", e); }
            if (g == null && !Dev.Fresh) g = Store.Load(out gone);
            return g ?? Game.New(Dev.Seed != 0 ? Dev.Seed : (int)(DateTime.UtcNow.Ticks & 0x7fffffff) | 1);
        }

        void Make(string n)
        {
            try
            {
                var t = Type.GetType("NLS." + n + ", Assembly-CSharp") ?? typeof(Main).Assembly.GetType("NLS." + n);
                if (t == null || !typeof(MonoBehaviour).IsAssignableFrom(t) || !typeof(IView).IsAssignableFrom(t)) { if (t == null) Debug.Log("MAIN no " + n + " yet"); return; }
                var o = new GameObject(n); o.transform.SetParent(transform, false); Views.Add((IView)o.AddComponent(t));
            }
            catch (Exception e) { Oops("make " + n, e); }
        }

        // A view that throws is reported once per place and never stops the others.
        void Safe(IView v, string what, Action<IView, Game> f) { try { f(v, G); } catch (Exception e) { Oops(v.GetType().Name + "." + what, e); } }
        public static void Oops(string where, Exception e)
        {
            Errors++; LastError = where + ": " + e.GetType().Name + ": " + e.Message;
            if (I == null || I.said.Add(where + e.GetType().Name + e.Message)) Debug.LogError("NLS " + LastError + "\n" + e.StackTrace);
        }

        void Update()
        {
            if (!ready) return; if (frames < 4 && ++frames == 4) Store.Shown();
            float real = Time.captureDeltaTime > 0 ? Time.captureDeltaTime : Time.unscaledDeltaTime, dt = Dt = Mathf.Min(real, .1f); RealTime += dt;
            // A hidden tab, a sleeping laptop and a phone in a pocket all look the same: a hole in the clock.
            var now = DateTime.UtcNow; double hole = (now - seen).TotalSeconds; seen = now;
            if (hole > 3 && Speed <= 1 && Time.captureDeltaTime <= 0) GoneFor(hole);

            Hand.Fill(ref G.In);
            if (!Paused) Steps(dt * Speed);
            Alpha = Mathf.Clamp01(acc / Game.Dt); if (G.Phase == Phase.Title && G.Vents.Count > 0) G.Vents[0].Glow = .6f + .25f * Mathf.Sin(RealTime * 1.8f);      // something under the water, breathing

            Evs.Clear(); if (G.Events.Count > 0) { Evs.AddRange(G.Events); G.Events.Clear(); }
            for (int i = 0; i < order.Count; i++) { try { order[i].Frame(G, dt, Alpha); } catch (Exception e) { Oops(order[i].GetType().Name + ".Frame", e); } }
            if (Evs.Count > 0) for (int i = 0; i < order.Count; i++) { try { order[i].OnEvents(G, Evs); } catch (Exception e) { Oops(order[i].GetType().Name + ".OnEvents", e); } }
            WhenToSave(dt);
        }

        void Steps(float t)
        {
            acc += t; int n = 0, max = Speed <= 1 ? 4 : Mathf.CeilToInt(Speed * 4); double t0 = Time.realtimeSinceStartupAsDouble;
            while (acc >= Game.Dt && n < max)
            {
                acc -= Game.Dt; n++;
                try { BeforeTick?.Invoke(G); G.Tick(); } catch (Exception e) { Oops("Tick", e); }
                if (Time.realtimeSinceStartupAsDouble - t0 > (Speed > 1 ? .1 : .03)) break;    // a slow machine slows time down before it drops frames
            }
            if (acc > Game.Dt) acc = Game.Dt * .999f;
        }

        void WhenToSave(float dt)
        {
            for (int i = 0; i < Evs.Count; i++) switch (Evs[i].K)
                {
                    case EvKind.Bought: case EvKind.MemoryChosen: case EvKind.RequestDone: case EvKind.ActStart: case EvKind.Wake: case EvKind.TheEnd: if (saveSoon < 0) saveSoon = .4f; break;    // a moment later, so the hitch never lands on the pop
                }
            if (G.Act != act || G.Phase != phase) { act = G.Act; phase = G.Phase; if (saveSoon < 0) saveSoon = .4f; }
            if (saveSoon >= 0 && (saveSoon -= dt) < 0) { SaveNow("buy"); return; }
            // Never in the middle of a hold: the pause would be felt in the hand.
            if ((saveIn -= dt) < 0 && (!G.In.Hold || saveIn < -20)) SaveNow("auto");
        }

        public static void SaveNow(string why)
        {
            if (I == null || G == null) return; I.saveIn = 20; I.saveSoon = -1;
            if (Dev.NoSave) return;
            if (G.Phase == Phase.Title && !Store.Any) return;       // nothing to keep yet
            if (Store.Save(G)) Saved?.Invoke(why);
        }

        void GoneFor(double s)
        {
            if (!(s > 3) || G.Phase == Phase.Title || Dev.NoSave) return;
            if (double.IsNaN(s) || s > 86400 * 400) s = 86400 * 400;    // the rules cap what counts at 12 h
            try { var r = G.Offline(s); if (r != null && s > 60) Away = r; } catch (Exception e) { Oops("Offline", e); }
        }

        /// <summary>Puts another game in place of this one and tells every view.</summary>
        public static void Adopt(Game g)
        {
            if (g == null || I == null) return; G = g; g.Events.Clear(); Evs.Clear(); I.acc = 0; I.act = g.Act; I.phase = g.Phase; I.seen = DateTime.UtcNow; Away = null; Paused = false; Hand.Drop();
            foreach (var v in Views) I.Safe(v, "OnReset", static (v, g) => v.OnReset(g));
        }
        /// <summary>Start over. The old save is kept aside for one more regret.</summary>
        public static void Reset() { Store.Forget(); Adopt(Game.New((int)(DateTime.UtcNow.Ticks & 0x7fffffff) | 1)); }
        public static string Export() => Store.ToText(G);
        /// <summary>Returns null when it worked, else one short line to show.</summary>
        public static string Import(string text) { var g = Store.FromText(text, out string why); if (g == null) return why; Adopt(g); SaveNow("import"); return null; }

        // Desktop: the screen's own rhythm. Phones: 60. Nobody looking: just enough to keep the island going.
        public static void Pace()
        {
            bool look = I == null || I.focused || Speed > 1 || Dev.Shooting;
            if (Application.platform == RuntimePlatform.WebGLPlayer) { Application.targetFrameRate = -1; QualitySettings.vSyncCount = 1; return; }      // the browser does the pacing, hidden tabs included
            if (Speed > 1 || Dev.Shooting) { QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; return; }
            QualitySettings.vSyncCount = look && !Application.isMobilePlatform ? 1 : 0;
            Application.targetFrameRate = !look ? 15 : Application.isMobilePlatform ? 60 : 240;     // 240: a net for drivers that ignore vSync
        }

        void OnApplicationFocus(bool on) { focused = on || Application.isEditor; if (!ready) return; Hand.Drop(); Pace(); if (!on) SaveNow("away"); }
        void OnApplicationPause(bool on) { if (!ready) return; Hand.Drop(); if (on) SaveNow("away"); }
        void OnApplicationQuit() { if (ready) SaveNow("quit"); }
        void OnDestroy() { if (I == this) I = null; }

        // Called from the page (Plugins/WebGL/Nls.jslib and tests).
        [Preserve] public void Hidden(string s) { if (!ready) return; Hand.Drop(); if (s == "1") { Store.Rescue = true; SaveNow("away"); Store.Rescue = false; } }
        [Preserve] public void Cmd(string s) { try { Dev.Run(s); } catch (Exception e) { Oops("Cmd " + s, e); } }
    }
}
