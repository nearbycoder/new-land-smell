// The autopilot: plays the real build from the first hold to the credits through the same hand the player has.  -pilot 8   or   ?pilot=8
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Scripting;

namespace NLS
{
    /// <summary>A sensible player in plain C#: looks at the game, moves the hand, buys, answers, sleeps. One Step before every Tick. Deterministic for a given game.</summary>
    public sealed class Brain
    {
        public bool Rich;                   // a full purse: used to make mature islands quickly
        public bool Stay;                   // do not end the act
        public string Skip = "";              // an upgrade it leaves alone
        public string Doing = ""; public int Bought, Asked; public Action<string> Did;
        float wait, buyIn = 1, thinkIn, restIn; int turn, eruptions; float tx, tz; bool down; float full; int aimFor = -1; double lastBuy; readonly Random01 rnd = new(4242);

        public void Step(Game g)
        {
            const float dt = Game.Dt; var h = new PlayerHand { Aim = true, X = tx, Z = tz };
            switch (g.Phase)
            {
                case Phase.Title: wait += dt; h.Hold = wait > 1.5f; if (h.Hold) { wait = 0; down = true; } break;
                case Phase.Play: case Phase.Free: Play(g, ref h); break;
                case Phase.Choose: down = false; wait += dt; if (wait > 1.5f && g.MemoryChoice.Length > 0) { wait = 0; int i = PickMemory(g); Did?.Invoke("memory " + g.MemoryChoice[i].Id); g.ChooseMemory(i); } break;
                case Phase.Ending:      // hold with the small one, let go, three times, leaning towards it
                    { tx = h.X = g.LittleX; tz = h.Z = g.LittleZ; wait += dt; float c = wait % 4.5f; h.Hold = c < 2.6f; break; }
                default: down = false; wait = 0; break;
            }
            g.In = h;
        }

        static int PickMemory(Game g) { string[] like = { "ember", "wide", "echo", "song", "fire" }; foreach (var l in like) for (int i = 0; i < g.MemoryChoice.Length; i++) if (g.MemoryChoice[i].Id == l) return i; return 0; }

        void Play(Game g, ref PlayerHand h)
        {
            const float dt = Game.Dt; if (Rich) g.Offerings = Math.Max(g.Offerings, 1e4 * Math.Pow(30, g.Act));
            if ((buyIn -= dt) <= 0) { buyIn = Rich ? .5f : 1.2f; Shop(g); Doors(g); }
            if (!Stay && g.CanSleep) { wait += dt; if (wait > 3) { wait = 0; Did?.Invoke("sleep"); down = false; g.Sleep(); return; } }
            // somebody asked for quiet, and it pays
            bool hush = false; foreach (var r in g.Requests) if (r.Def.Id.Contains("quiet") || r.Def.Id.Contains("hush") || r.Def.Text.Contains("quiet")) hush = true; if (hush) { h.Hold = false; down = false; Doing = "quiet"; return; }
            if (g.Act == 5) { Deep(g, ref h); return; }
            if (!down)
            {
                restIn -= dt; if (restIn > 0) { h.X = tx; h.Z = tz; return; }
                Think(g); down = true; full = eruptions % 7 == 6 && g.PressureMax > 1 ? g.PressureMax - .02f : 0;
            }
            h.X = tx; h.Z = tz; h.Hold = true; bool let = full > 0 ? g.Pressure >= full : g.Pressure >= g.Band0 + .035f; if (g.Pressure > 0 && let) { h.Hold = false; down = false; eruptions++; restIn = eruptions % 8 == 0 ? (Rich ? 16 : 3) : (Rich ? 1.4f : .3f) + rnd.Next() * .4f; }      // every so often it stops to look at what it made, and things grow
        }

        void Deep(Game g, ref PlayerHand h)
        {
            if (g.Climax > 0) { h.X = g.Vents[0].X; h.Z = g.Vents[0].Z; h.Hold = g.Climax < 3; down = false; Doing = "breakthrough"; return; }
            if (!down)
            {
                if ((restIn -= Game.Dt) > 0) { h.X = tx; h.Z = tz; return; }
                // towards the coldest chimney: warm ones fill with creatures, and creatures lift the mountain
                Vent c = null; for (int i = 1; i < g.Vents.Count; i++) { var v = g.Vents[i]; if (v.Kind == 3 && v.Glow < .75f && (c == null || v.Glow < c.Glow)) c = v; } if (c != null) { tx = c.X; tz = c.Z; } else { tx = g.Vents[0].X + 1; tz = g.Vents[0].Z; }
                down = true; wait = 0; if (g.Has(Recipe.Thick) && c == null) g.SetRecipe(Recipe.Thick); else if (g.Has(Recipe.Runny)) g.SetRecipe(Recipe.Runny);
            }
            h.X = tx; h.Z = tz; wait += Game.Dt; h.Hold = true; float want = g.PressureMax > 1.5f ? g.PressureMax - .06f : g.Band0 + .035f; if (g.Pressure >= want || wait > 14) { h.Hold = false; down = false; eruptions++; restIn = 1.1f; } Doing = "deep";
        }

        // ---- islands with a past, for captures and tests
        /// <summary>Plays from nothing to the given act with a full purse, then lets the ground cool, the green close over and the people move in. ripe: how far into the act, 0..1.</summary>
        public static Game Grow(int act, float ripe, int seed, Func<bool> late)
        {
            var g = Game.New(seed); var b = new Brain { Rich = true, Stay = true, Skip = "hum" }; float enough = act == 5 ? 40 + 220 * ripe : 900, land = act switch { 1 => 640, 2 => 1900, 3 => 2900, _ => 2600 } * ripe;
            for (int n = 0; n < 30 * 60 * 60 && !late(); n++)
            {
                b.Step(g); g.Tick(); g.Events.Clear(); if (g.Act > act || g.Phase is Phase.Ending or Phase.Free) break;
                if (g.Act == act) { if (g.Phase == Phase.Play && (g.ActTime > enough || act < 5 && g.Area > land || act == 5 && g.Climax > 0)) break; } else if (g.Phase == Phase.Play && (g.CanSleep || g.ActTime > 170)) Onward(g);
            }
            if (g.Act < 5) for (int k = 0; k < 3; k++) { Idle(g, 25); g.Offline(1500); } Idle(g, 20); return g;
        }
        static void Idle(Game g, float seconds) { for (float t = 0; t < seconds; t += Game.Dt) { g.In = default; g.Tick(); g.Events.Clear(); } }
        // To the next act without waiting for its goals: the steps the rules take themselves, by name because nobody else should be able to.
        static void Onward(Game g)
        {
            const System.Reflection.BindingFlags own = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance; var t = typeof(Game); g.F.Sleep(.4f);
            g.Asleep = (OldIsland)t.GetMethod("Snapshot", own).Invoke(g, new object[] { Data.IslandNames[g.Act - 1] }); g.Asleep.Rate = Math.Max(g.Asleep.Rate, 1); g.Phase = Phase.Choose; t.GetMethod("Offer3", own).Invoke(g, null); g.ChooseMemory(0);
        }

        // ---- where to send the next one
        void Think(Game g)
        {
            var f = g.F; turn++; Doing = "land"; int nv = 0; for (int i = 0; i < g.Vents.Count; i++) if (g.Vents[i].Open && g.Vents[i].Kind == 0) nv++;
            int pick = nv > 0 ? turn % nv : 0; Vent me = null; for (int i = 0; i < g.Vents.Count; i++) if (g.Vents[i].Open && g.Vents[i].Kind == 0 && pick-- == 0) { me = g.Vents[i]; break; } if (me == null) { tx = tz = 4; return; }
            // a favour with a place comes first, every other time
            if (turn % 2 == 0) foreach (var r in g.Requests) if (r.HasPlace) { tx = r.X; tz = r.Z; Doing = "favour " + r.Def.Id; return; }
            if (g.Act == 3 && nv > 1 && turn % 3 == 0) { var o = Nearest(g, me); if (o != null) { float k = .35f + .65f * rnd.Next(); tx = me.X + (o.X - me.X) * k; tz = me.Z + (o.Z - me.Z) * k; Doing = "bridge"; Cook(g, 1); return; } }
            if (g.Act == 4 && turn % (Rich ? 9 : 3) == 0) foreach (var s in f.Spots) if (s.K == SpotK.Harbour) { float k = .55f + .4f * rnd.Next(); tx = me.X + (s.X + rnd.Range(-9, 9) - me.X) * k; tz = me.Z + (s.Z - 8 - me.Z) * k; Doing = "breakwater"; return; }
            foreach (var c in g.Clouds) if (g.Level("lightning") > 0 && turn % 4 == 1) { tx = c.X; tz = c.Z; Doing = "cloud"; return; }
            // else the nearest shore, a little beyond it: islands grow round, with a lobe now and then
            float best = 1e9f, turn0 = rnd.Next() * 6.283f; for (int k = 0; k < 14; k++)
            {
                float a = turn0 + k * .4488f, ca = MathF.Cos(a), sa = MathF.Sin(a), r = 2; while (r < 54 && Math.Abs(me.X + ca * r) < 59 && Math.Abs(me.Z + sa * r) < 59 && f.Ground(me.X + ca * r, me.Z + sa * r) > f.SeaY) r += 1;
                float ex = me.X + ca * r, ez = me.Z + sa * r; if (Math.Abs(ex) > 57 || Math.Abs(ez) > 57) continue; float deep = f.SeaY - f.Ground(me.X + ca * (r + 3), me.Z + sa * (r + 3)), score = r + deep * .8f + rnd.Next() * 6; if (score < best) { best = score; float o = r + (g.Area < 60 ? 1.2f : 2.4f); tx = me.X + ca * o; tz = me.Z + sa * o; }
            }
            Cook(g, turn / 9 % 3);
        }
        static Vent Nearest(Game g, Vent me) { Vent b = null; float d = 1e9f; foreach (var v in g.Vents) if (v != me && v.Open && v.Kind == 0) { float e = (v.X - me.X) * (v.X - me.X) + (v.Z - me.Z) * (v.Z - me.Z); if (e < d) { d = e; b = v; } } return b; }
        static void Cook(Game g, int k) { var want = g.Area < 350 ? Recipe.Thick : k == 0 ? Recipe.Runny : k == 1 ? (g.Act >= 3 ? Recipe.Foam : Recipe.Runny) : Recipe.Thick; if (!g.Has(want)) want = g.Area >= 350 && g.Has(Recipe.Runny) ? Recipe.Runny : Recipe.Plain; if (g.Recipe != want && g.Has(want)) g.SetRecipe(want); }

        // ---- the purse: the cheapest thing first, the ones that change the verb a little sooner
        void Shop(Game g)
        {
            for (int n = 0; n < (Rich ? 6 : 1); n++)
            {
                UpDef best = null; double bc = 1e300; foreach (var u in Data.Ups) { if (u.Id == Skip || g.State(u.Id) != UpState.Open) continue; double c = g.CostOf(u.Id), w = c * (u.Verb ? .45 : 1); if (w < bc) { bc = w; best = u; } }
                if (best == null || g.CostOf(best.Id) > g.Offerings) return; if (g.Buy(best.Id)) { Bought++; lastBuy = g.Time; Did?.Invoke("buy " + best.Id + " " + g.Level(best.Id)); if (best.Id == "temper") g.SetTemper(Temper.Gentle); } else return;
            }
        }
        void Doors(Game g)
        {
            if (!g.CanPlaceVent || g.Vents.Count == 0) return; var f = g.F;
            foreach (var s in f.Spots) if (s.K == SpotK.Seamount) { bool open = false; foreach (var v in g.Vents) if (v.Open && Math.Abs(v.X - s.X) + Math.Abs(v.Z - s.Z) < 3) open = true; if (!open && g.PlaceVent(s.X, s.Z)) { Did?.Invoke("undersea door"); return; } }
            var m = g.Vents[0]; foreach (var p in g.Features) if (p.Kind == Feat.Pool && Math.Abs(p.X - m.X) + Math.Abs(p.Z - m.Z) < 50)
                {
                    bool taken = false; foreach (var v in g.Vents) if (Math.Abs(v.X - p.X) + Math.Abs(v.Z - p.Z) < 5) taken = true; if (!taken && g.PlaceVent(p.X, p.Z)) { Did?.Invoke("geyser"); return; }
                }
             for (int k = 0; k < 12; k++) { float a = rnd.Next() * 6.283f, r = 7 + rnd.Next() * 12, x = m.X + MathF.Cos(a) * r, z = m.Z + MathF.Sin(a) * r; if (f.Ground(x, z) > f.SeaY + .5f && g.PlaceVent(x, z)) { Did?.Invoke("side door"); return; } }
        }
    }

    [Preserve]
    public sealed class Pilot : MonoBehaviour, IView
    {
        public static Pilot I; public static bool On { get; private set; }
        static Brain brain; static float speed; static double began; static int errs; static bool done; static readonly StringBuilder sb = new();
        float sayIn, tellIn = 1, uiIn = 40, uiFor = -1; int act; Phase phase; double lastGood; string lastGoals = ""; float worst;

        void Awake() { I = this; On = false; done = false; brain = null; Application.logMessageReceived += Heard; }
        void OnDestroy() { Application.logMessageReceived -= Heard; if (I == this) I = null; }
        static void Heard(string m, string s, LogType t) { if (On && t is LogType.Exception or LogType.Assert && On) { errs++; } }
        public void Begin(Game g) { if (Dev.PilotSpeed > 0) Go(Dev.PilotSpeed); }

        public static void Go(float s)
        {
            speed = s; brain = new Brain { Did = d => Say("does " + d) }; On = true; done = false; errs = 0; began = Time.realtimeSinceStartupAsDouble; Hand.Fake = true; Main.Speed = s; Main.Pace(); Main.BeforeTick = Drive; Say($"start speed {s} seed {Main.G.Seed}"); if (I) { I.act = Main.G.Act; I.phase = Main.G.Phase; I.lastGood = Main.G.Time; }
        }
        public static void Stop() { if (!On) return; On = false; Main.BeforeTick = null; Hand.Fake = false; Hand.FakeHand = default; Main.Speed = 1; Main.Pace(); }
        static void Drive(Game g) { brain.Step(g); Hand.FakeHand = g.In; }
        static void Say(string s) => Debug.Log("PILOT " + s);

        static string N(double v) => v.ToString(v < 1000 ? "0.#" : "0.###e0", CultureInfo.InvariantCulture);
        static string Where(Game g) => $"t {g.Time / 60:0.0} min act {g.Act} {g.Phase} area {g.Area:0} people {g.People} got {N(g.Offerings)} rate {N(g.Rate)} ups {brain.Bought} depth {g.Depth:0} fps {1 / Mathf.Max(.001f, Time.smoothDeltaTime):0} errors {Main.Errors + errs}";

        public void OnQuality(int t) { } public void OnReset(Game g) { if (On) { brain = new Brain { Did = d => Say("does " + d) }; } }
        public void OnEvents(Game g, List<Ev> evs)
        {
            if (!On) return; for (int i = 0; i < evs.Count; i++) switch (evs[i].K)
                {
                    case EvKind.Goal: case EvKind.ActStart: case EvKind.DormantReady: case EvKind.Breakthrough: case EvKind.TheEnd: case EvKind.FirstRock: case EvKind.MemoryChosen: Say($"event {evs[i].K} {evs[i].S} at {g.Time / 60:0.0} min"); break;
                }
        }

        public void Frame(Game g, float dt, float alpha)
        {
            if (!On || done) return; worst = Mathf.Max(worst, Time.unscaledDeltaTime);
            if (g.Act != act || g.Phase != phase) { Say($"now act {g.Act} {g.Phase}, " + Where(g)); act = g.Act; phase = g.Phase; lastGood = g.Time; }
            if ((sayIn -= dt * speed) <= 0) { sayIn = 60; Say(Where(g) + $" worst {worst * 1000:0} ms doing {brain.Doing}"); worst = 0; Watch(g); }
            if ((tellIn -= dt) <= 0) { tellIn = 1; Tell(g, false); }
            Screens(g, dt);
            if (g.Phase == Phase.Free || g.Phase == Phase.Credits && g.SceneT > 40) Finish(g);
        }

        // opens the real pages now and then, so what the player would see is really drawn and closed again
        void Screens(Game g, float dt)
        {
            if (g.Phase != Phase.Play) { if (uiFor >= 0) { uiFor = -1; Page(false); } return; }
            if (uiFor >= 0) { if ((uiFor -= dt) < 0) { uiFor = -1; Page(false); } return; }
            if ((uiIn -= dt) <= 0) { uiIn = 45; uiFor = 2.5f; Page(true); }
        }
        static void Page(bool on) { try { if (!Ui.I) return; if (on) Ui.I.OpenInside(); else Ui.I.CloseInside(); } catch (Exception e) { Main.Oops("Pilot.Page", e); } }

        void Watch(Game g)
        {
            sb.Clear(); try { foreach (var q in g.Goals()) sb.Append(q.Done ? "+" : "-").Append(q.Text).Append(' ').Append(N(q.Have)).Append('/').Append(N(q.Want)).Append("; "); } catch (Exception e) { Main.Oops("Goals", e); }
            var s = sb.ToString(); if (s != lastGoals) { lastGoals = s; lastGood = g.Time; Say("goals " + s); } else if (g.Time - lastGood > 900) { lastGood = g.Time; Say("STUCK for 15 minutes: " + s); }
            if (!double.IsFinite(g.Offerings) || !double.IsFinite(g.Rate) || !float.IsFinite(g.Area)) { Main.Errors++; Main.LastError = "numbers broke"; Say("ERROR numbers broke"); }
        }
        void Tell(Game g, bool end)
        {
            Dev.Report("pilot", $"{{\"done\":{(end ? "true" : "false")},\"act\":{g.Act},\"phase\":\"{g.Phase}\",\"minutes\":{(g.Time / 60).ToString("0.0", CultureInfo.InvariantCulture)},\"area\":{(int)g.Area},\"people\":{g.People},\"ups\":{brain.Bought},\"errors\":{Main.Errors + errs},\"fps\":{(int)(1 / Mathf.Max(.001f, Time.smoothDeltaTime))},\"heapMB\":{GC.GetTotalMemory(false) >> 20}}}");
        }
        void Finish(Game g)
        {
            done = true; Page(false); Say($"DONE act {g.Act} {g.Phase} in {g.Time / 60:0.0} game minutes, {(Time.realtimeSinceStartupAsDouble - began) / 60:0.0} real minutes, ups {brain.Bought}, chain {g.Chain.Count}, errors {Main.Errors + errs} {Main.LastError}"); Tell(g, true);
            int code = Main.Errors + errs > 0 ? 4 : 0; Stop(); if (!Application.isEditor && Application.platform != RuntimePlatform.WebGLPlayer && Dev.PilotSpeed > 0) Application.Quit(code);
        }
    }
}
