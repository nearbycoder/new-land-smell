// Plays the real rules headless, as three different people, and says where the game would be dull or broken.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace NLS.Bots
{
    public static class Program
    {
        public static bool Verbose, Curve; public static string Keep, From; public static int UntilAct = 9, Start = 1; public static double MaxMinutes = 420;
        public static int Main(string[] a)
        {
            var who = new List<string>(); int seed = 7; for (int i = 0; i < a.Length; i++) { if (a[i] == "--verbose") Verbose = true; else if (a[i] == "--curve") Curve = true; else if (a[i] == "--fast") Game.FieldEvery = 3; else if (a[i] == "--keep") Keep = a[++i]; else if (a[i] == "--from") From = a[++i]; else if (a[i] == "--act") Start = int.Parse(a[++i]); else if (a[i] == "--until") UntilAct = int.Parse(a[++i]); else if (a[i] == "--minutes") MaxMinutes = double.Parse(a[++i]); else if (int.TryParse(a[i], out int s)) seed = s; else if (a[i] == "all" || a[i] == "full") who.AddRange(new[] { "careful", "sloppy", "idle" }); else who.Add(a[i]); }
            if (who.Count == 0) who.AddRange(new[] { "careful", "sloppy", "idle", "hum" }); int bad = 0; if (From == null && Start == 1 && !Unit.Run()) bad++;
            if (who.Remove("hum") | a.Contains("full")) { var acts = new[] { 2, 3, 4 }; var bads = new List<string>[3]; Parallel.For(0, 3, i => bads[i] = Lull.Run(seed + i, acts[i])); foreach (var b in bads) foreach (var f in b) { bad++; Console.WriteLine("FAIL " + f); } }
            var runs = who.Select(w => new Run(w, seed)).ToArray(); Parallel.ForEach(runs, r => r.Play()); foreach (var r in runs) { Console.WriteLine(r.Report()); if (r.Fails.Count > 0) bad++; }
            Console.WriteLine(bad == 0 ? "BOT ok: all pass" : "BOT FAILED"); return bad == 0 ? 0 : 1;
        }
    }

    /// <summary>One player from new game to credits.</summary>
    public sealed class Run
    {
        public readonly string Who; readonly int seed; public readonly List<string> Fails = new(); readonly StringBuilder log = new(), curve = new(); Game g; readonly Random01 rnd;
        double lastUseful, gapMost; string gapAt = "", lastWhat = "start"; readonly List<(double gap, string at)> gaps = new(); double wall; int saveSize; readonly Dictionary<int, double> actAt = new(); double firstLand = -1, firstUp = -1, firstPay = -1; long ticks; int worstMs; bool endedOk;
        public Run(string who, int seed) { Who = who; this.seed = seed; rnd = new Random01((uint)seed * 31 + (uint)who.Length); }
        static string Clock(double t) => $"{(int)(t / 60),3}:{(int)(t % 60):00}";
        void Line(string s) { log.Append(Clock(g.Time)).Append("  act ").Append(g.Act).Append("  ").AppendLine(s); if (Program.Verbose) Console.WriteLine($"{Who,-8}{Clock(g.Time)}  {s}"); }
        void Useful(string what) { double gap = g.Time - lastUseful; if (gap > 60) gaps.Add((gap, $"{Clock(lastUseful)} to {Clock(g.Time)} (after {lastWhat}, until {what})")); if (gap > gapMost) { gapMost = gap; gapAt = $"{Clock(lastUseful)} to {Clock(g.Time)}, act {g.Act}, after {lastWhat}, until {what}"; } lastUseful = g.Time; lastWhat = what; }

        public void Play()
        {
            var sw = Stopwatch.StartNew(); g = Game.New(seed); double nextCurve = 0; if (Program.From != null) { g = Game.Load(System.IO.File.ReadAllBytes(Program.From)); lastUseful = nextCurve = g.Time; firstLand = firstUp = 1; t00 = g.Time; } else if (Program.Start > 1) { g = Game.Typical(seed, Program.Start); firstLand = firstUp = 1; actAt[g.Act] = 0; } else actAt[1] = 0; double saveAt = g.Time + 60 * 9; var idle = new List<double>();
            try
            {
                while (g.Phase != Phase.Credits && g.Act < Program.UntilAct)
                {
                    Hand(); if (g.Vents.Count > Game.VentsMost) throw new Exception($"{g.Vents.Count} vents at once"); if (g.BlastsNow == 0 && g.CracksNow > 0) throw new Exception($"{g.CracksNow} cracks left open with nothing erupting"); long t0 = Stopwatch.GetTimestamp(); g.Tick(); ticks++; double ms = (Stopwatch.GetTimestamp() - t0) * 1000.0 / Stopwatch.Frequency; if (ms > worstMs) worstMs = (int)ms;
                    Read(); if ((ticks & 15) == 0) { Shop(); Sane(); }
                    if (g.Time >= nextCurve) { nextCurve += 300; curve.AppendLine($"{Clock(g.Time)}  act {g.Act}  have {g.Offerings:0.###e0}  rate {g.Rate:0.###e0}/s (land {g.LandRate:0.0e0} places {g.PlaceRate:0.0e0} people {g.PeopleRate:0.0e0} old {g.OldRate:0.0e0})  area {g.Area:0}  peak {g.Peak:0.0}  green {g.Green:0.00}  people {g.People}/{g.PeopleRoom}  sites {g.Sites.Count}  features {g.Features.Count}  depth {g.Depth:0}  {(ticks > 0 ? sw.Elapsed.TotalMilliseconds / ticks : 0):0.00} ms/tick  hot {g.F.HotCells} lava {g.F.LavaVol:0} moving {g.F.Moving:0.00}  spent {string.Join(" ", Game.Spent.Select(q => (q / ticks).ToString("0.00")))}"); if (Program.Verbose) Console.WriteLine(curve.ToString().Split('\n')[^2]); }
                    if (g.Time > saveAt && g.Phase == Phase.Play && g.Climax == 0 && (g.CracksNow > 0 || g.BlastsNow > 0 && g.Time > saveAt + 40 || g.Time > saveAt + 90)) { saveAt = g.Time + 60 * 23; RoundTrip(); }
                    if (g.Time - t00 > Program.MaxMinutes * 60) { Fails.Add($"the ending was not reached in {Program.MaxMinutes:0} minutes (act {g.Act}, depth {g.Depth:0}; waiting for: {string.Join(", ", g.Goals().Where(q => !q.Done).Select(q => $"{q.Text} {q.Have:0.#}/{q.Want}"))})"); break; }
                }
                endedOk = g.Phase == Phase.Credits; if (endedOk) { Line("credits"); for (int i = 0; i < 30 * 100 && g.Phase == Phase.Credits; i++) { g.In = default; g.Tick(); } if (g.Phase != Phase.Free) Fails.Add("credits do not lead to free play"); for (int i = 0; i < 900; i++) { g.In = new PlayerHand { Hold = i % 60 < 40, Aim = true, X = 10, Z = 5 }; g.Tick(); g.Events.Clear(); } g.StayAwake(3); for (int i = 0; i < 300; i++) g.Tick(); }
            }
            catch (Exception e) { Fails.Add("exception: " + e); }
            wall = sw.Elapsed.TotalSeconds; if (gapMost > 240) Fails.Add($"nothing useful to do for {gapMost / 60:0.0} minutes: {gapAt}");
            if (firstLand < 0 || firstLand > (Who == "careful" ? 15 : 30)) Fails.Add($"first land after {firstLand:0.0} s"); if (firstUp < 0 || firstUp > (Who == "careful" ? 32 : 60)) Fails.Add($"first upgrade after {firstUp:0.0} s");
        }

        double t00; int ventsMost;
        void Sane() { ventsMost = Math.Max(ventsMost, g.Vents.Count); if (g.Vents.Count > 24) throw new Exception($"{g.Vents.Count} vents"); if (!double.IsFinite(g.Offerings) || !double.IsFinite(g.Rate) || !double.IsFinite(g.Earned) || !float.IsFinite(g.Area) || !float.IsFinite(g.Peak) || !float.IsFinite(g.Pressure) || !float.IsFinite(g.Depth) || g.Offerings < 0) throw new Exception($"a number went bad: offerings {g.Offerings} rate {g.Rate} area {g.Area} peak {g.Peak}"); if ((ticks & 1023) == 0) for (int i = 0; i < g.F.H.Length; i++) if (!float.IsFinite(g.F.H[i]) || !float.IsFinite(g.F.L[i]) || MathF.Abs(g.F.H[i]) > 500) throw new Exception("the ground went bad at cell " + i + ": " + g.F.H[i]); }

        void RoundTrip()
        {
            var a = g.Save(); saveSize = a.Length; var h = Game.Load(a); var b = h.Save(); if (!a.AsSpan().SequenceEqual(b)) { int d = 0; var ra = SaveCodec.Unpack(a); var rb = SaveCodec.Unpack(b); while (d < ra.Length && d < rb.Length && ra[d] == rb[d]) d++; if (ra.Length != rb.Length || d < ra.Length - 1100000) Fails.Add($"save, load, save again is not the same (byte {d} of {ra.Length} and {rb.Length})"); else log.AppendLine($"        (second save differs from byte {d}: ground is stored to 2 mm)"); }
            if (Math.Abs(h.Area - g.Area) > 3 + g.Area * .004 * Game.FieldEvery || h.People != g.People) Fails.Add($"the loaded game is not the saved one: area {g.Area}/{h.Area} rate {g.Rate}/{h.Rate} people {g.People}/{h.People}");
            var t = SaveCodec.FromText("  hello " + SaveCodec.ToText(a) + "\n"); if (!t.AsSpan().SequenceEqual(a)) Fails.Add("text export does not come back"); h.Events.Clear();
            // the same hand on the saved game and on the loaded one: both must go the same way (ground is stored to 2 mm, so to the metre, not to the bit)
            int cracks = g.CracksNow, blasts = g.BlastsNow; if (h.CracksNow != cracks || h.BlastsNow != blasts) Fails.Add($"eruption lost in the save: {blasts}/{h.BlastsNow} blasts, {cracks}/{h.CracksNow} cracks"); var c = Game.Load(a); for (int i = 0; i < 450; i++) { var hand = new PlayerHand { Aim = true, Hold = i % 90 < 60, X = aimX, Z = aimZ }; c.In = h.In = hand; c.Tick(); h.Tick(); c.Events.Clear(); h.Events.Clear(); }
            if (c.Offerings != h.Offerings || c.Area != h.Area || c.Folk.Count != h.Folk.Count) Fails.Add("the same save played twice goes two ways"); var g2 = Game.Load(a); for (int i = 0; i < 450; i++) { g2.In = default; g2.In.Aim = true; g2.Tick(); g2.Events.Clear(); } if (g2.BlastsNow == 0 && g2.CracksNow > 0) Fails.Add($"{g2.CracksNow} cracks left behind by a save in mid eruption");
            // The rate is counted twice a second, so the live game may still show the old one just after a change: then both run on for a second and must agree.
            var k = Game.Load(a); if (Math.Abs(k.Rate - g.Rate) > g.Rate * .12) for (int i = 0; i < 30; i++) { g.In = default; k.In = default; g.Tick(); k.Tick(); } if (Math.Abs(k.Rate - g.Rate) > g.Rate * .12) Fails.Add($"the loaded game earns differently: rate {g.Rate}/{k.Rate}");
            g = Game.Load(a); saves++; Line($"saved and loaded, {a.Length / 1024} KB, {blasts} blasts and {cracks} cracks open");
        }

        // ---- eyes ----
        void Read()
        {
            foreach (var e in g.Events) switch (e.K)
                {
                    case EvKind.FirstRock: if (firstLand < 0) { firstLand = g.Time; Useful("first rock"); } Line("first rock"); break;
                    case EvKind.Offering: if (firstPay < 0) firstPay = g.Time; break;
                    case EvKind.Bought: if (firstUp < 0) firstUp = g.Time; Line($"bought {e.S} {(int)e.A}"); break;
                    case EvKind.Goal: Useful("goal"); Line($"goal: {e.S}"); break;
                    case EvKind.Feature: if (e.S != null) { Useful("discovery"); Line($"discovered {e.S}"); } break;
                    case EvKind.RequestDone: Useful("request"); if (Program.Verbose) Line($"request done: {e.S} +{e.A:0}"); reqs++; break;
                    case EvKind.RequestNew: Useful("someone asks"); if (Program.Verbose) Line("asked: " + e.S); break;
                    case EvKind.ActStart: Useful("act"); actAt[g.Act] = g.Time; Line("ACT " + g.Act); if (Program.Keep != null) System.IO.File.WriteAllBytes($"{Program.Keep}/{Who}{g.Act}.sav", g.Save()); break;
                    case EvKind.ElderSpeaks: Useful("the old one"); Line("elder at " + e.A); break;
                    case EvKind.DepthMark: Useful("depth mark"); break;
                    case EvKind.Breakthrough: Line("BREAKTHROUGH"); break;
                    case EvKind.MemoryChosen: Line("memory: " + e.S); break;
                    case EvKind.Review: revs++; if (Program.Verbose) Line("review: " + e.S); break;
                    case EvKind.Evacuate: evac++; break; case EvKind.JustRight: rights++; break; case EvKind.Lightning: bolts++; break;
                }
            g.Events.Clear();
        }
        int saves, reqs, revs, evac, rights, bolts;

        // ---- a shopping list: cheapest first, but look a little ahead ----
        double thinkUntil;
        void Shop()
        {
            if (g.Phase == Phase.Choose) { if (g.SceneT > 4) g.ChooseMemory(rnd.Int(g.MemoryChoice.Length)); return; } if (g.Phase != Phase.Play) { lastUseful = g.Time; return; }
            string best = null; double cost = 1e300; bool any = false; foreach (var u in Data.Ups) { var s = g.State(u.Id); if (s != UpState.Open) continue; any = true; double c = g.CostOf(u.Id) * (u.Verb ? .7 : 1); if (Who == "sloppy") c *= .3 + 2 * rnd.Next(); if (Who == "idle" && u.Id == "hum") c = 0; if (c < cost) { cost = c; best = u.Id; } }
            if (any) Useful("can buy"); if (best == null) return; if (Who == "idle" && !Looking && g.Level("hum") > 0) return; if (Who == "sloppy" && rnd.Next() > .06f) return; if (Who == "careful" && g.Time < thinkUntil) return; thinkUntil = g.Time + 3; g.Buy(best);
            if (g.CanPlaceVent) wantVent = true;
        }
        bool wantVent;

        // ---- hands ----
        bool Looking => (g.Time % 150) < 32; float aimX, aimZ, holdFor, held; double nextAim; bool holding;
        void Hand()
        {
            g.In = default; if (g.Phase == Phase.Title) { g.In.Hold = g.Time > 1.2; g.In.Aim = true; g.In.X = 3; return; }
            if (g.Phase == Phase.Dormant || g.Phase == Phase.Choose) return;
            if (g.Phase == Phase.Ending) { g.In.Aim = true; g.In.X = g.LittleX + 2; g.In.Z = g.LittleZ; g.In.Hold = g.SceneT % 4 < 2; return; }
            if (g.CanSleep) { if (Who != "idle" || Looking) g.Sleep(); return; }
            if (Who == "idle" && g.Level("hum") > 0 && !Looking && g.Climax == 0) return;
            if (g.Temper == Temper.None && g.Level("temper") > 0) g.SetTemper(Who == "careful" ? Temper.Gentle : Temper.Loud);
            if ((wantVent || (ticks & 1023) == 0) && g.CanPlaceVent) { wantVent = false; Doors(); }
            if (g.Climax > 0) { g.In.Aim = true; g.In.Hold = g.Climax < 3; g.In.X = 5; return; }
            if (g.Time > nextAim || !holding && rnd.Next() < .01f) { Aim(); nextAim = g.Time + (Who == "sloppy" ? 4 + 8 * rnd.Next() : 3 + 3 * rnd.Next()); }
            g.In.Aim = true; g.In.X = aimX; g.In.Z = aimZ; bool quiet = Who != "sloppy" && g.Requests.Any(r => r.Def.Id == "quiet" || r.Def.Id == "stars" && g.Night); if (quiet) { holding = false; g.In.Hold = false; return; }
            if (!holding) { held += Game.Dt; if (held > (Who == "careful" ? .25f : .5f + (Who == "sloppy" ? 1.2f * rnd.Next() : .3f))) { holding = true; held = 0; bool small = g.Requests.Any(r => r.Def.Id is "small" or "puffs"); holdFor = small ? .22f * g.FillSeconds : Who == "sloppy" ? g.FillSeconds * (.3f + 1.5f * rnd.Next()) : Who == "idle" ? g.FillSeconds * 1.4f : 99; } }
            else { held += Game.Dt; bool go = held > holdFor; if (holdFor > 50) { float top = g.PressureMax - .02f; go = g.Pressure >= g.Band0 + .03f && g.Band1 >= top - .001f || held > 14; } if (go) { holding = false; held = 0; } }
            g.In.Hold = holding;
        }
        void Aim()
        {
            var v = g.Vents[0]; var open = g.Vents.Where(q => q.Open && q.Kind == 0).ToArray(); v = open[rnd.Int(open.Length)]; float r;
            if (g.Act == 5) { var cold = g.Vents.Where(q => q.Kind == 3).OrderBy(q => q.Glow).First(); if (Who != "sloppy" ? cold.Glow < .7f : rnd.Next() < .4f) { aimX = cold.X; aimZ = cold.Z; } else { aimX = v.X + rnd.Range(-9, 9); aimZ = v.Z + rnd.Range(-9, 9); } return; }
            if (Who == "sloppy" && rnd.Next() < .7f) { aimX = v.X + rnd.Range(-24, 24); aimZ = v.Z + rnd.Range(-24, 24); return; }
            var q0 = g.Requests.FirstOrDefault(x => x.HasPlace); if (q0 != null && rnd.Next() < .7f) { aimX = q0.X; aimZ = q0.Z; return; }
            if (g.Act == 4 && g.Goals().Any(q => !q.Done && q.Text.Contains("breakwater")) && rnd.Next() < .8f) { var h = g.F.Spots.First(s => s.K == SpotK.Harbour); aimX = h.X + rnd.Range(-7, 7); aimZ = h.Z - 9; return; }
            if (g.Act == 3 && open.Length > 1 && rnd.Next() < .4f) { var w = open[rnd.Int(open.Length)]; if (w != v) { float t = .25f + .3f * rnd.Next(); aimX = v.X + (w.X - v.X) * t; aimZ = v.Z + (w.Z - v.Z) * t; return; } }
            float best = 1e9f; for (int k = 0; k < 9; k++) { float a = rnd.Next() * 6.283f; r = 3; while (r < 46 && g.F.Ground(v.X + MathF.Cos(a) * r, v.Z + MathF.Sin(a) * r) > 0) r += 1; float score = r + 6 * rnd.Next(); float x = v.X + MathF.Cos(a) * (r + 2), z = v.Z + MathF.Sin(a) * (r + 2); if (Math.Abs(x) > 58 || Math.Abs(z) > 58) score += 40; if (score < best) { best = score; aimX = Math.Clamp(x, -58, 58); aimZ = Math.Clamp(z, -58, 58); } }
        }
        void Doors()
        {
            if (g.DoorSlots > 0) { var d = g.Vents.FirstOrDefault(v => v.Undersea && !v.Open); if (d != null && g.PlaceVent(d.X, d.Z)) { Line("opened a door"); Useful("door"); return; } }
            if (g.GeyserSlots > 0) for (int i = 0; i < Field.N * Field.N; i += 7) if (g.F.Pool[i] > .12f && rnd.Next() < .1f) { if (g.PlaceVent(Field.WX(i & 255), Field.WX(i >> 8))) { Line("geyser"); return; } }
            if (g.SideSlots > 0) for (int k = 0; k < 40; k++) { float a = rnd.Next() * 6.283f, r = 8 + 12 * rnd.Next(), x = g.Vents[0].X + MathF.Cos(a) * r, z = g.Vents[0].Z + MathF.Sin(a) * r; if (g.F.Ground(x, z) > .4f && g.PlaceVent(x, z)) { Line("side door"); return; } }
        }

        public string Report()
        {
            var s = new StringBuilder(); s.AppendLine($"==== {Who} (seed {seed}): {(endedOk ? "reached the credits" : "DID NOT FINISH")} at {Clock(g.Time)}, {ticks} ticks in {wall:0} s ({wall * 1000 / Math.Max(1, ticks):0.00} ms each, worst {worstMs}) ====");
            if (!Program.Verbose) s.Append(log); s.AppendLine($"first offering {firstPay:0.0} s, first land {firstLand:0.0} s, first upgrade {firstUp:0.0} s, save {saveSize / 1024} KB"); foreach (var k in actAt.OrderBy(q => q.Key)) s.Append($"act {k.Key} at {Clock(k.Value)}   "); s.AppendLine(); s.AppendLine($"saves {saves}, requests {reqs}, reviews {revs}, evacuations {evac}, just right {rights}, lightning {bolts}, eruptions {g.Erupts}, most vents {ventsMost}, upgrades bought {Data.Ups.Sum(u => g.Level(u.Id))} of {Data.Ups.Sum(u => u.Max)} levels, upgrades left: {string.Join(" ", Data.Ups.Where(u => g.Level(u.Id) < u.Max).Select(u => u.Id + ":" + g.Level(u.Id)))}");
            s.AppendLine($"longest wait with nothing new: {gapMost / 60:0.0} min, {gapAt}"); foreach (var q in gaps.OrderByDescending(q => q.gap).Take(8)) s.AppendLine($"   {q.gap:0} s  {q.at}"); s.Append(curve); foreach (var f in Fails) s.AppendLine("FAIL " + f); if (Fails.Count == 0) s.AppendLine("pass"); return s.ToString();
        }
    }

    /// <summary>Everything bought, eight minutes of the loudest play there is, then half an hour of nobody: the hum must leave land that is green and lived on.</summary>
    static class Lull
    {
        public static List<string> Run(int seed, int act)
        {
            var bad = new List<string>(); var g = Game.AllBought(seed, act); var rnd = new Random01((uint)seed + 5); int most = 0; float x = 20, z = 5; string mid = ""; float greenMin = 1; int peopleMin = 9999;
            for (int i = 0; i < 30 * 60 * 38; i++)
            {
                bool loud = i < 30 * 60 * 8; if (loud && i % 150 == 0) { float a = rnd.Next() * 6.283f, r = 10 + 22 * rnd.Next(); x = MathF.Cos(a) * r; z = MathF.Sin(a) * r; if (g.CanPlaceVent) { var d = g.Vents.FirstOrDefault(v => v.Undersea && !v.Open); if (g.DoorSlots > 0 && d != null) g.PlaceVent(d.X, d.Z); else g.PlaceVent(x * .5f, z * .5f); } }
                g.In = loud ? new PlayerHand { Aim = true, Hold = i % 75 < 68, X = x, Z = z } : default; g.Tick(); g.Events.Clear(); most = Math.Max(most, g.Vents.Count);
                if (g.BlastsNow == 0 && g.CracksNow > 0) { bad.Add($"act {act}: cracks left open"); break; } if (i == 30 * 60 * 8) mid = $"after the noise: green {g.Green:0.00} people {g.People} area {g.Area:0} hot {g.F.HotCells} lava {g.F.LavaVol:0}"; if (i > 30 * 60 * 23) { greenMin = Math.Min(greenMin, g.Green); peopleMin = Math.Min(peopleMin, g.People); }
                if ((i & 1023) == 0) for (int c = 0; c < g.F.H.Length; c++) if (!float.IsFinite(g.F.H[c] + g.F.L[c] + g.F.E[c] + g.F.Life[c] + g.F.Wet[c])) { bad.Add($"act {act}: bad ground at {c}"); return bad; }
            }
            if (most > Game.VentsMost) bad.Add($"act {act}: {most} vents at once"); if (!(g.Green > .02f) || !(greenMin > 0)) bad.Add($"act {act}: hum leaves it bare, green {g.Green:0.000}, lowest in the last quarter hour {greenMin:0.000}"); if (g.People < 1 || peopleMin < 1) bad.Add($"act {act}: hum leaves nobody, people {g.People}, lowest {peopleMin}");
            Console.WriteLine($"hum check act {act}: {mid}; after 30 idle minutes: green {g.Green:0.00} (lowest {greenMin:0.00}) people {g.People} (lowest {peopleMin}) area {g.Area:0} hot {g.F.HotCells} lava {g.F.LavaVol:0} most vents {most} rate {g.Rate:0.0e0} {(bad.Count == 0 ? "ok" : "BAD")}"); return bad;
        }
    }

    /// <summary>Small checks that need no long game: corrupt saves, silly input.</summary>
    static class Unit
    {
        public static bool Run()
        {
            bool ok = true; void Is(bool c, string what) { if (!c) { ok = false; Console.WriteLine("FAIL " + what); } }
            Is(Data.Ups.Length == 47, "47 upgrades, there are " + Data.Ups.Length); Is(Data.Ups.Count(u => u.Verb) >= 20, "20 verbs"); Is(Data.ReviewLines.Length >= 90, "90 reviews, there are " + Data.ReviewLines.Length); Is(Data.Reqs.Length >= 26, "26 requests"); Is(Data.Mems.Length >= 9, "9 memories");
            foreach (var u in Data.Ups) Is(u.Needs == null || u.Needs.Contains(':') || Data.UpAt(u.Needs) >= 0, u.Id + " needs " + u.Needs);
            var g = Game.New(3); for (int i = 0; i < 1500; i++) { g.In = new PlayerHand { Hold = i % 70 < 50, Aim = true, X = i % 9 - 4, Z = 2 }; g.Tick(); g.Events.Clear(); } var b = g.Save(); var r = new Random01(5); int threw = 0, tries = 120;
            for (int i = 0; i < tries; i++) { var c = (byte[])b.Clone(); if (i % 3 == 0) Array.Resize(ref c, r.Int(b.Length)); else c[r.Int(c.Length)] ^= (byte)(1 + r.Int(255)); try { Game.Load(c); } catch (SaveException) { threw++; } catch (Exception e) { Is(false, "damaged save threw " + e.GetType().Name); } } Is(threw == tries, $"damaged saves refused: {threw} of {tries}");
            foreach (string t in new[] { "", "hello", "NLS:abc", "NLS:!!!:", "NLS:AAAA:", null }) try { SaveCodec.FromText(t); Is(false, "bad text accepted"); } catch (SaveException) { }
            // a save whose checksum is right but whose contents are nonsense must also be refused politely
            var raw = SaveCodec.Unpack(b); for (int i = 0; i < 60; i++) { var c = (byte[])raw.Clone(); for (int k = 0; k < 4; k++) c[r.Int(i < 40 ? 4000 : c.Length)] = (byte)r.Int(256); try { var h = Game.Load(SaveCodec.Pack(c)); for (int k = 0; k < 40; k++) h.Tick(); } catch (SaveException) { } catch (Exception e) { Is(false, "nonsense save: " + e.GetType().Name + " " + e.Message + e.StackTrace.Split('\n')[0]); } }
            g.In = new PlayerHand { Hold = true, Aim = true, X = float.NaN, Z = float.PositiveInfinity }; for (int i = 0; i < 90; i++) g.Tick(); g.Offline(double.NaN); g.Offline(-5); var o = g.Offline(1e9); Is(double.IsFinite(g.Offerings) && o.Offerings >= 0, "offline"); Is(!g.Buy("nothing") && !g.PlaceVent(0, 0), "silly requests"); g.Dismiss(-1); g.Dismiss(4); g.ChooseMemory(2); g.SkipScene(); g.StayAwake(3); Console.WriteLine($"unit checks {(ok ? "ok" : "FAILED")}, young save {b.Length / 1024} KB"); return ok;
        }
    }
}
