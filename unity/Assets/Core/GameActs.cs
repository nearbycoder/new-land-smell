// One act after another: waking in a new sea, going to sleep, what they remember, the ending, and staying awake.
using System;
using System.Collections.Generic;

namespace NLS
{
    public sealed partial class Game
    {
        public const float SleepSeconds = 40, CreditsSeconds = 95;
        public float SleepT;                                                 // 0..1 through the centuries
        public float LittleX, LittleZ; public int LittleTries;               // the small one next to you
        public OldIsland Asleep;                                             // the island going to sleep now (also last in Chain once a memory is chosen)

        void OpenSea(int act)
        {
            Act = act; F.Seabed(act, Seed); Vents.Clear(); Rafts.Clear(); Clouds.Clear(); Bombs.Clear(); Features.Clear(); Sites.Clear(); Folk.Clear(); minds.Clear(); Requests.Clear(); facts.Clear(); blasts.Clear();
            People = PeopleRoom = Watching = 0; Area = BestArea = Peak = Green = 0; Pressure = 0; Holding = Erupting = Pulling = false; ActTime = 0; actAsked = actFeats = linkedMost = chartsN = festN = 0; wallDone = false; wallHave = 0; Rain = rainT = 0; rainIn = 70; askT = act == 1 ? 14 : 8; canoeT = 5; buildT = 3; flatFail = 0; homeSet = false; calmT = 99; Climax = 0; climaxT = 0; ridgeNow = 0; RainbowOn = false; reviewT = 5; wantTag = null; glassN *= .5f;
            seen.RemoveWhere(s => s.StartsWith("dress:") || s.StartsWith("civic:") || s.StartsWith("land:") || s.StartsWith("goat:"));
            foreach (var s in F.Spots)
            {
                if (s.K == SpotK.Vent && act != 6) Vents.Insert(0, new Vent { X = s.X, Z = s.Z, Y = s.Y, Open = true });
                else if (s.K == SpotK.Seamount && act == 3) Vents.Add(new Vent { X = s.X, Z = s.Z, Y = s.Y, Undersea = Vents.Count > 0, Open = Vents.Count == 0 });
                else if (s.K == SpotK.Harbour) { harbX = s.X; harbZ = s.Z; }
                else if (s.K == SpotK.Elder) { ElderX = s.X; ElderY = s.Y; ElderZ = s.Z; }
            }
            if (Vents.Count == 0) Vents.Add(new Vent { X = 0, Z = 0, Y = F.Ground(0, 0), Open = true }); MainVent = 0; PullX = VX(0); PullZ = VZ(0); F.SetVents(LavaVents());
            Depth = 0; if (act == 5) StartDeep(); if (act == 4) HarbourTown();
            if (act is > 1 and < 5 && Has("rock")) { F.AddFill(VX(0) + 2.2f, VZ(0), 26, 3.4f, Mat.Basalt); }
            if (act <= 5) SetGoals(); CountRate();
        }
        void HarbourTown()
        {
            string[] m = { "longhouse", "hut2", "market", "hut1", "stilt_house", "observatory", "hut2", "lighthouse", "hut1", "flagpole" };
            for (int i = 0; i < m.Length; i++) { float a = .25f + i * .3f, r = 6.5f + (i % 3) * 2.6f, x = harbX + MathF.Cos(a) * r, z = harbZ + MathF.Sin(a) * r; if (F.Ground(x, z) > .2f) { var s = AddSite(m[i], x, z, null, 1, MathF.PI + Rnd.Range(-.3f, .3f), .2f); if (s != null) s.Grow = 1; } }
            foreach (float d in new[] { -3.5f, 3.5f }) if (Shape.ShoreSpot(F, harbX + d, harbZ + 1, Seed32(), out float x, out float z, out float dir)) { var s = AddSite("dock", x + MathF.Cos(dir), z + MathF.Sin(dir), null, 1, MathF.PI / 2 - dir, .2f); if (s != null) s.Grow = 1; }
            for (int i = 0; i < 6; i++) { float a = .3f + i * .45f; AddFolk(Bodies[Rnd.Int(Bodies.Length)], harbX + MathF.Cos(a) * 7, harbZ + MathF.Sin(a) * 7, Idle, 1); }
        }

        // ---- going dormant --------------------------------------------------------------------------------------
        public void Sleep()
        {
            if (!CanSleep) return; CountRate(); Phase = Phase.Dormant; SceneT = 0; SleepT = 0; slept = 0; Holding = false; Pressure = 0; Bombs.Clear(); Requests.Clear(); facts.Clear(); StopBlasts(); MainVent = 0;
            Emit(EvKind.DormantStart, VX(0), Peak, VZ(0), SleepSeconds, Act, Data.IslandNames[Act - 1]);
        }
        float slept; int sleepLine;
        void SleepStep()
        {
            float was = SleepT; SleepT = Math.Min(1, SleepT + Dt / SleepSeconds); Day += Dt * (SleepT < .12f || SleepT > .92f ? .08f : .5f); if (Day >= 1) Day -= 1;       // days and nights run together, stars wheel
            for (int i = 0; i < Vents.Count; i++) { Vents[i].Glow *= .98f; Vents[i].Flow = 0; }
            if (SleepT - slept >= .025f) { F.Sleep(SleepT - slept); slept = SleepT; Green = F.Green; Area = F.Area; Peak = F.Peak; for (int i = 0; i < Sites.Count; i++) { var s = Sites[i]; s.Away = false; s.Grow = 1; s.Y = F.Ground(s.X, s.Z); if (s.Y < .1f && s.Model != "dock" && s.Model != "stilt_house") { Sites.RemoveAt(i--); } } }
            int step = (int)(SleepT * 18); if (step != (int)(was * 18) && SleepT < .95f) TownGrows(step);
            int line = (int)(SleepT * (Data.SleepLines.Length + .4f)); if (line != (int)(was * (Data.SleepLines.Length + .4f)) || was == 0) if (line < Data.SleepLines.Length) Say(Data.SleepLines[line]);
            FolkStep(); if (SleepT < 1) return;
            Asleep = Snapshot(Data.IslandNames[Math.Min(Act, 5) - 1]); Phase = Phase.Choose; SceneT = 0; Offer3();
        }
        /// <summary>The village becomes a town: huts turn into houses with upstairs, and more of them.</summary>
        void TownGrows(int step)
        {
            for (int k = 0; k < 2; k++) { string m = step % 5 == 0 ? "longhouse" : step % 7 == 0 ? "school" : step % 6 == 0 ? "windmill" : step % 3 == 0 ? "hut2" : "hut1"; if (Shape.FlatSpot(F, Home(0) * .8f, Home(1) * .8f, 1.3f, Seed32(), out float x, out float z, 1.2f)) { bool ok = true; foreach (var s in Sites) if (D2(s.X - x, s.Z - z) < 4) ok = false; if (ok) AddSite(m, x, z, null, 1.1f, FaceRot(x, z), .2f); } }
            if (step % 4 == 0 && Sites.Count > 0) { var s = Sites[Rnd.Int(Sites.Count)]; if (s.Model.StartsWith("hut")) { s.Model = "longhouse"; s.Scale = .8f; } }
        }
        OldIsland Snapshot(string name)
        {
            var o = new OldIsland { Name = name, Act = Act, Area = Area, Rate = Math.Max(0, (Rate - OldRate) * .6) };
            for (int z = 0; z < 64; z++) for (int x = 0; x < 64; x++) { float h = -99, l = 0; for (int j = 0; j < 4; j++) for (int i = 0; i < 4; i++) { int c = (z * 4 + j) * Field.N + x * 4 + i; h = Math.Max(h, F.H[c]); l += F.Life[c]; } o.H[z * 64 + x] = (short)Math.Clamp(h * 100, -32000, 32000); o.Life[z * 64 + x] = (byte)Math.Clamp(l / 16 * 255, 0, 255); }
            foreach (var s in Sites) if (o.Sites.Count < 24 && s.Model != "shards" && !s.Away) o.Sites.Add(new Site { Id = s.Id, Model = s.Model, X = s.X, Y = s.Y, Z = s.Z, Rot = s.Rot, Scale = s.Scale, Grow = 1 }); return o;
        }
        void Offer3()
        {
            var left = new List<MemDef>(); foreach (var m in Data.Mems) if (!mems.Contains(m.Id)) left.Add(m); var got = new List<MemDef>();
            while (got.Count < 3 && left.Count > 0) { int i = Rnd.Int(left.Count); got.Add(left[i]); left.RemoveAt(i); } MemoryChoice = got.ToArray();
        }
        public void ChooseMemory(int i)
        {
            if (Phase != Phase.Choose || MemoryChoice.Length == 0) return; var m = MemoryChoice[Math.Clamp(i, 0, MemoryChoice.Length - 1)]; mems.Add(m.Id); Memories.Add(m.Id); if (Asleep != null) Chain.Add(Asleep); Asleep = null; MemoryChoice = Array.Empty<MemDef>(); Emit(EvKind.MemoryChosen, s: m.Id);
            Day = Act switch { 1 => .3f, 2 => .56f, 3 => .4f, _ => .3f }; OpenSea(Act + 1); Phase = Phase.Play; SceneT = 0; Emit(EvKind.Wake, VX(0), VY(0), VZ(0), 0, Act); Emit(EvKind.ActStart, VX(0), VY(0), VZ(0), 0, Act, Data.Acts[Act - 1].Line);
        }
        /// <summary>Hurry a scene along: the dormancy or the credits.</summary>
        public void SkipScene()
        {
            if (Phase == Phase.Dormant) { while (Phase == Phase.Dormant) SleepStep(); }
            else if (Phase == Phase.Credits) ToFree();
        }

        // ---- the ending -----------------------------------------------------------------------------------------
        float littleT; bool littleHeld, littleDone; int littleLine;
        void StartEnding()
        {
            Asleep = null; CountDeep(); var o = Snapshot(Data.IslandNames[4]); o.Rate = Rate * .6; Chain.Add(o); double old = Rate; People = 0;
            F.Seabed(6, Seed); Vents.Clear(); Rafts.Clear(); Clouds.Clear(); Bombs.Clear(); blasts.Clear(); Features.Clear(); Sites.Clear(); Folk.Clear(); minds.Clear(); Requests.Clear(); facts.Clear(); goals.Clear(); goalArr = Array.Empty<GoalView>(); goalKind = Array.Empty<string>();
            foreach (var s in F.Spots) { if (s.K == SpotK.LittleOne) { LittleX = s.X; LittleZ = s.Z; } else if (s.K == SpotK.Seamount) Vents.Insert(0, new Vent { X = s.X, Z = s.Z, Y = s.Y, Open = true }); }
            if (Vents.Count == 0) Vents.Add(new Vent { X = -40, Z = 14, Y = F.Ground(-40, 14), Open = true }); Vents.Add(new Vent { X = LittleX, Z = LittleZ, Y = F.Ground(LittleX, LittleZ), Kind = 1, Open = true, Undersea = true }); F.SetVents(LavaVents());
            Phase = Phase.Ending; SceneT = 0; Day = .24f; dayPart = -1; Depth = 0; Climax = 0; Pressure = 0; Holding = false; LittleOne = 0; LittleTries = 0; littleT = 0; littleDone = false; littleHeld = false; Rate = old; MainVent = 0; Rain = 0; Pulling = false;
            AddBeast("gull", LittleX + 14, LittleZ - 9); Say(Data.EndLines[0]);
        }
        /// <summary>You hold, it holds. You let go, it hiccups. Three tries.</summary>
        void EndingStep()
        {
            var you = Vents[0]; var it = Vents[^1]; littleT += Dt; Pulling = In.Aim || In.Hold; if (Pulling) { PullX = In.X; PullZ = In.Z; } for (int i = 0; i < Folk.Count; i++) { var g = Folk[i]; float dx = g.TX - g.X, dz = g.TZ - g.Z, d = MathF.Sqrt(D2(dx, dz)); if (d > .05f) { float v = Math.Min(d, 3 * Dt); g.X += dx / d * v; g.Z += dz / d * v; } else if (!littleDone) { float a = Rnd.Next() * 6.283f; g.TX = LittleX + MathF.Cos(a) * 11; g.TZ = LittleZ + MathF.Sin(a) * 9; } }
            if (littleDone) { LittleOne = Math.Min(1, LittleOne + Dt * .25f); it.Glow = .5f + .2f * MathF.Sin(SceneT * 2); you.Glow *= .97f; if (littleT > 4 && littleLine == 0) { littleLine = 1; Say(Data.EndLines[6]); foreach (var g in Folk) { g.TX = LittleX + .6f; g.TZ = LittleZ + .3f; } } if (littleT > 11) { Emit(EvKind.TheEnd); Phase = Phase.Credits; SceneT = 0; } return; }
            if (In.Hold)
            {
                if (!littleHeld) { littleHeld = true; Holding = true; Emit(EvKind.PressStart, you.X, you.Y, you.Z, 0, 0); if (LittleTries == 0) Say(Data.EndLines[1]); }
                Pressure = Math.Min(1, Pressure + Dt / 1.8f); littleT = 0;
            }
            else if (littleHeld) { littleHeld = false; Holding = false; float p = Pressure; Pressure = 0; if (p > .3f) LittleTry(p); }
            else { Pressure = 0; if (littleT > 25) { littleT = 0; LittleTry(.8f); } }                            // it practises by itself if you only want to watch
            float want = .25f + .1f * MathF.Sin(SceneT * 1.7f) + Pressure * .7f; it.Glow += (want - it.Glow) * .08f; you.Glow += (Pressure - you.Glow) * .15f; Band0 = .86f; Band1 = .98f;
        }
        void LittleTry(float p)
        {
            LittleTries++; littleT = 0; bool lean = In.Aim && Dist(In.X, In.Z, LittleX, LittleZ) < 13; float y = Math.Max(0, F.Top(LittleX, LittleZ)); Emit(EvKind.Erupt, VX(0), VY(0), VZ(0), .25f, 0); Emit(EvKind.Steam, LittleX, 0, LittleZ, 6); LittleOne = Math.Min(.6f, LittleTries * .2f);
            if (LittleTries < 3 || !lean && LittleTries < 6) { Emit(EvKind.LittleOne, LittleX, y, LittleZ, LittleTries); Say(LittleTries == 1 ? Data.EndLines[2] : LittleTries == 2 ? Data.EndLines[4] : Data.EndLines[3]); F.AddLava(LittleX, LittleZ, .5f, 1.1f, 1); return; }
            littleDone = true; littleLine = 0; for (int k = 0; k < 5; k++) F.AddLava(LittleX + Rnd.Range(-.4f, .4f), LittleZ + Rnd.Range(-.4f, .4f), 1.7f, 1.7f, 1); F.AddFill(LittleX, LittleZ, 6, 2.2f, Mat.Basalt); Emit(EvKind.LittleOne, LittleX, .2f, LittleZ, 10); Emit(EvKind.FirstRock, LittleX, .3f, LittleZ, 1, 6); Say(Data.EndLines[5]);
        }

        // ---- afterwards -----------------------------------------------------------------------------------------
        void ToFree() { finished = true; StayAwake(2); }
        bool finished; public bool Finished => finished;
        /// <summary>Free play on any of the first four seas, with everything open and no goals.</summary>
        public void StayAwake(int act)
        {
            if (!finished && Phase is not Phase.Credits and not Phase.Free) return; finished = true; act = Math.Clamp(act, 1, 4);
            if (Phase == Phase.Free && Area > 250) { CountRate(); Chain.Add(Snapshot("Another Morning")); while (Chain.Count > 12) Chain.RemoveAt(5); }
            for (int i = 0; i < lv.Length; i++) if (Data.Ups[i].Act < 5) lv[i] = Data.Ups[i].Max; Seed = Seed * 31 + 7; OpenSea(act); Phase = Phase.Free; SceneT = 0; goalArr = Array.Empty<GoalView>(); Emit(EvKind.Wake, VX(0), VY(0), VZ(0), 1, act);
        }

        // ---- while you were away --------------------------------------------------------------------------------
        /// <summary>What happened while the game was closed. Paid in full for up to twelve hours; the clock going backwards is simply no time at all.</summary>
        public OfflineReport Offline(double seconds)
        {
            if (!double.IsFinite(seconds) || seconds < 0) seconds = 0; double real = seconds; seconds = Math.Min(seconds, 12 * 3600); var rep = new OfflineReport { Seconds = real, Lines = Array.Empty<string>() }; if (Phase is not Phase.Play and not Phase.Free || seconds < 30) return rep;
            CountRate(); double v = Rate * seconds; if (!double.IsFinite(v)) v = 0; Offerings += v; Earned += v; rep.Offerings = v;
            var lines = new List<string>(); if (Act < 5)
            {
                F.Sleep((float)Math.Min(.35, seconds / 3600 * .1)); Green = F.Green; int room = Math.Max(0, PeopleRoom - People), come = (int)Math.Min(room, seconds / 60 * (1 + lv[UGulls])); People += come; rep.NewPeople = come; for (int i = 0; i < come && Folk.Count < FolkMax; i++) { int k = Sites.Count > 0 ? Rnd.Int(Sites.Count) : -1; float x = k >= 0 ? Sites[k].X : VX(0) + 4, z = k >= 0 ? Sites[k].Z + .8f : VZ(0); AddFolk(Bodies[Rnd.Int(Bodies.Length)], x, z, Idle, 1); }
                for (int i = 0; i < Sites.Count; i++) { Sites[i].Away = false; Sites[i].Grow = 1; Sites[i].Y = F.Ground(Sites[i].X, Sites[i].Z); }
                if (come > 0) lines.Add(come == 1 ? "Somebody moved in. They brought a chair." : come + " people moved in, with chairs.");
            }
            var pool = Act == 5 ? Data.AwayDeep : Data.Away; int want = seconds < 600 ? 1 : seconds < 3600 ? 2 : 3, at = Rnd.Int(pool.Length); for (int i = 0; i < want; i++) lines.Add(pool[(at + i * 5) % pool.Length]); if (Chain.Count > 0 && seconds > 1800) lines.Add(Chain[Rnd.Int(Chain.Count)].Name + " sent its share, and a postcard."); if (real > seconds + 60) lines.Add("After twelve hours everybody went to bed.");
            rep.Lines = lines.ToArray(); return rep;
        }
    }
}
