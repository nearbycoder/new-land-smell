// The rules: time, the verb, eruptions, things that fly, weather. The rest of Game is in GameMoney, GamePeople, GameAsk, GameActs, GameDeep and GameSave.
using System;
using System.Collections.Generic;

namespace NLS
{
    public sealed partial class Game
    {
        // ---- more to look at than Api.cs lists
        public int Seed, Erupts, JustRights, RightRow, MainVent, Watching;   // MainVent = the vent nearest the finger, the one that will erupt; Watching = people with a good view
        public float SceneT;                                                 // seconds in this title, dormancy, ending or credits
        public float PullX, PullZ; public bool Pulling;                      // where lava is being led just now (finger, or wherever the hum is looking)
        public bool RainbowOn; public float RainbowT; public bool Humming;
        public bool HasSpace => slotsOpen() > 0;
        readonly int[] lv = new int[Data.Ups.Length];
        readonly HashSet<string> seen = new();                               // features, first times, lines already said

        /// <summary>One eruption under way at one vent.</summary>
        sealed class Blast { public int V, Style, Blobs; public float X, Z, Vol, Given, T, Dur, Power, AX, AZ, Delay, Blob; public Recipe R; public bool Right, Extra; public List<Vent> Own; /* cracks and curtain holes this one opened: they close when it ends */ }
        const int Flow = 0, Fountain = 1, Throw = 2, Rift = 3, Spit = 4;
        readonly List<Blast> blasts = new();
        bool wasHold, pressedFull; float sinceHold = 9, humT, calmT = 99, rainIn = 95, rainT, ashT, lastTap = -9, heldFor; int dayPart = -1, echoN;
        FlowParams fp = FlowParams.Default;

        static int Ix(string id) => Data.UpAt(id);
        static readonly int UThroat = Ix("throat"), UBreath = Ix("breath"), UArm = Ix("arm"), UFountain = Ix("fountain"), UQuick = Ix("quick"), URocks = Ix("rocks"), UHum = Ix("hum"), UEncore = Ix("encore"), UOver = Ix("overfill"),
            UWarm = Ix("warm"), URunny = Ix("runny"), UThick = Ix("thick"), UFoam = Ix("foam"), UGlass = Ix("glass"), UTubes = Ix("tubes"), UOliv = Ix("olivine"), UShake = Ix("handshake"), ULayer = Ix("layer"),
            USide1 = Ix("side1"), USide2 = Ix("side2"), UGeyser = Ix("geyser"), USprings = Ix("springs"), URift = Ix("rift"), UUnder = Ix("undersea"), UTogether = Ix("together"), UPlumb = Ix("plumbing"),
            URain = Ix("rain"), UTrade = Ix("trade"), URainbow = Ix("rainbow"), UAsh = Ix("ash"), ULight = Ix("lightning"),
            UDirt = Ix("dirt"), UGulls = Ix("gulls"), UMat = Ix("mat"), UTurtle = Ix("turtle"), UFarms = Ix("farms"), UNotice = Ix("notice"), USpa = Ix("spa"), UReef = Ix("reef"), UComp = Ix("complaints"), UFerry = Ix("ferries"), UFest = Ix("festival"), UGift = Ix("gifts"),
            UTemper = Ix("temper"), UGas = Ix("gaslift"), UPillow = Ix("pillow"), ULast = Ix("last");

        public static Game New(int seed)
        {
            var g = new Game { Seed = seed, Rnd = new Random01((uint)seed * 2654435761u + 77u), Phase = Phase.Title, Day = .27f };
            g.OpenSea(1); return g;
        }

        void Emit(EvKind k, float x = 0, float y = 0, float z = 0, float a = 0, int i = 0, string s = null, float qx = 0, float qy = 0, float qz = 0, float b = 0)
        {
            if (Events.Count > 1500) Events.RemoveRange(0, 500);        // nobody is watching (tests)
            Events.Add(new Ev { K = k, X = x, Y = y, Z = z, A = a, B = b, I = i, S = s, QX = qx, QY = qy, QZ = qz });
        }
        void Say(string line) => Emit(EvKind.Say, s: line);
        bool Once(string key) => seen.Add(key);

        public void Tick()
        {
            Time += Dt; SceneT += Dt; if (!float.IsFinite(In.X)) In.X = 0; if (!float.IsFinite(In.Z)) In.Z = 0;
            In.X = Math.Clamp(In.X, -Field.Half, Field.Half); In.Z = Math.Clamp(In.Z, -Field.Half, Field.Half);
            switch (Phase)
            {
                case Phase.Title: DayStep(1); World(); if (In.Hold) { Phase = Phase.Play; SceneT = 0; ActTime = 0; Emit(EvKind.ActStart, i: Act, s: Data.Acts[Act - 1].Line); Verb(); } break;
                case Phase.Play: case Phase.Free:
                    ActTime += Dt; Mark(0); DayStep(1); Verb(); Mark(1); Weather(); World(); Mark(3); if (Act == 5) Deep(); Mark(4); People_(); Mark(5); Asks(); Money(); GoalStep(); Mark(6); break;
                case Phase.Dormant: SleepStep(); break;
                case Phase.Choose: DayStep(1); World(); break;
                case Phase.Ending: DayStep(.35f); World(); EndingStep(); break;
                case Phase.Credits: DayStep(1); World(); if (SceneT > CreditsSeconds) ToFree(); break;
            }
            wasHold = In.Hold;
        }

        void DayStep(float speed)
        {
            bool night = Day < .2f || Day > .82f; Day += Dt / 360f * speed * (night ? 1.7f : .86f); if (Day >= 1) Day -= 1;
            int p = Day < .2f || Day > .82f ? 0 : Day < .31f ? 1 : Day < .7f ? 2 : 3;
            if (p != dayPart) { dayPart = p; Emit(EvKind.DayPart, i: p); }
        }
        public bool Night => dayPart == 0; public bool Dusk => dayPart == 3;

        // ---- the verb -------------------------------------------------------------------------------------------
        static readonly float[] ThroatMul = { 1, 1.3f, 1.65f, 2.05f, 2.5f, 3.0f, 3.6f }, BreathMul = { 1, 1.2f, 1.42f, 1.68f, 2.0f, 2.4f };
        public float FillSeconds => 2.2f / BreathMul[lv[UBreath]] * (Temper == Temper.Gentle ? .85f : 1);
        /// <summary>Lava in a full eruption, cubic units.</summary>
        public float FullVolume => BaseVolume * ThroatMul[lv[UThroat]] * (Temper == Temper.Loud ? 1.3f : 1) * (Has("song") ? 1 + Math.Min(.4f, Watching * .02f) : 1);
        const float BaseVolume = 6.5f;
        public float PressureMax => lv[UGas] > 0 && Act == 5 ? 3 : lv[UOver] > 0 ? 2 : 1;

        void Verb()
        {
            sinceHold = In.Hold ? 0 : sinceHold + Dt; calmT = Math.Min(999, calmT + Dt); Humming = false;
            if (Climax > 0) { ClimaxVerb(); Blow(); return; }
            float floor = Has("ember") ? .33f : 0;
            Pulling = In.Aim || In.Hold; if (Pulling) { PullX = In.X; PullZ = In.Z; }
            MainVent = NearestVent(PullX, PullZ);
            if (In.Hold)
            {
                if (!wasHold || !Holding) { Holding = true; pressedFull = Pressure >= 1; heldFor = 0; Emit(EvKind.PressStart, VX(MainVent), VY(MainVent), VZ(MainVent), Pressure, MainVent); }
                heldFor += Dt; Build(1);
            }
            else if (Holding) { Holding = false; Release(Pressure, false); }
            else if (lv[UHum] > 0 && sinceHold > 1.1f && !Hushed)
            {
                Humming = true; if (!Pulling) { if (humT <= 0) { HumLook(); humT = 14; } humT -= Dt; Pulling = true; PullX = humX; PullZ = humZ; MainVent = NearestVent(PullX, PullZ); }
                bool lift = lv[UGas] > 0 && Act == 5; Build(lift ? .9f : .5f); if (Pressure >= (lift ? 2.5f : 1) && blasts.Count == 0) Release(lift ? 2.5f : 1, true);          // never on top of the last one: land has to cool to grow
            }
            else Pressure = Math.Max(floor, Pressure - Dt * .8f);
            Band();
            for (int i = 0; i < Vents.Count; i++) { var v = Vents[i]; float want = v.Open ? (i == MainVent ? Math.Min(1, Pressure) : .15f) : 0; v.Glow += (Math.Max(want, Math.Min(1, v.Flow * .12f)) - v.Glow) * .15f; }
            Blow();
        }

        float humX, humZ;
        /// <summary>With nobody pointing, the hum looks round for the lowest shore and leans that way, so an island left alone still grows on all sides.</summary>
        void HumLook()
        {
            int vi = MainVents(Rnd.Int(97)); float bx = 0, bz = 0, best = 1e9f, vx = VX(vi), vz = VZ(vi), turn = Rnd.Next() * 6.283f;
            for (int k = 0; k < 10; k++)
            {
                float a = turn + k * .6283f, r = 4; while (r < 50 && F.Ground(vx + MathF.Cos(a) * r, vz + MathF.Sin(a) * r) > F.SeaY && Math.Abs(vx + MathF.Cos(a) * r) < 58 && Math.Abs(vz + MathF.Sin(a) * r) < 58) r += 1.5f;
                float score = r + Rnd.Next() * 9; if (score < best) { best = score; bx = vx + MathF.Cos(a) * (r + 4); bz = vz + MathF.Sin(a) * (r + 4); }
            }
            humX = Math.Clamp(bx, -60, 60); humZ = Math.Clamp(bz, -60, 60);
        }
        int MainVents(int n) { int c = 0; for (int i = 0; i < Vents.Count; i++) if (IsMain(i)) c++; if (c == 0) return 0; n %= c; for (int i = 0; i < Vents.Count; i++) if (IsMain(i) && n-- == 0) return i; return 0; }
        bool IsMain(int i) => Vents[i].Open && (Vents[i].Kind == 0);
        int NearestVent(float x, float z) { int b = 0; float d = 1e9f; for (int i = 0; i < Vents.Count; i++) if (IsMain(i)) { float e = D2(Vents[i].X - x, Vents[i].Z - z); if (e < d) { d = e; b = i; } } return b; }
        static float D2(float x, float z) => x * x + z * z;
        static float Dist(float ax, float az, float bx, float bz) => MathF.Sqrt(D2(ax - bx, az - bz));
        float VX(int i) => Vents[i].X; float VZ(int i) => Vents[i].Z; float VY(int i) => Vents[i].Y;

        void Band()
        {
            float w = Has("wide") ? .24f : .12f; if (Temper == Temper.Gentle) w += .05f;
            float top = Pressure > 1.0001f ? MathF.Ceiling(Pressure - .0001f) : 1; Band1 = top - .02f; Band0 = Band1 - w;
        }
        void Build(float speed)
        {
            float max = PressureMax, rate = speed / FillSeconds; if (Pressure >= 1) rate *= .55f;
            Band(); if (Pressure >= Band0 && Pressure < Band1) rate = Math.Min(rate * .5f, (Band1 - Band0) / .34f);      // the good bit always lasts long enough to hit
            float was = Pressure; Pressure = Math.Min(max, Pressure + rate * Dt);
            if (!pressedFull && Pressure >= 1) { pressedFull = true; Emit(EvKind.PressFull, VX(MainVent), VY(MainVent), VZ(MainVent), Pressure, MainVent); } if (was < 1 && Pressure < 1) pressedFull = false;
        }

        void Release(float p, bool auto)
        {
            Band(); bool right = !auto && p >= Band0 && p < Band1; Pressure = Has("ember") ? .33f : 0; pressedFull = false;
            float aim = Dist(PullX, PullZ, VX(MainVent), VZ(MainVent)); float power = Math.Clamp(p, .06f, 3);
            Erupts++; EruptPower = power;
            if (power >= .55f) calmT = 0; OnErupt(power, right, auto);
            // Small taps are for placing, not for speed: they carry a little less for the time they take.
            if (lv[UQuick] > 0 && power < .34f && !auto && Act < 5)
            {
                Start(MainVent, Spit, FullVolume * power * .75f, power, right, 0); Emit(EvKind.Erupt, VX(MainVent), VY(MainVent), VZ(MainVent), power, MainVent); return;
            }
            float vol = FullVolume * (power <= 1 ? MathF.Pow(power, 1.25f) : power * 1.1f) * (right ? 1.35f : 1);
            int style = lv[UFountain] > 0 && aim < FountainReach && In.Aim && !auto ? Fountain : lv[URift] > 0 && power > .84f && aim > 13 && Act < 5 ? Rift : lv[URocks] > 0 && power > .6f && aim > 6 ? Throw : Flow;
            Volley(style, vol, power, right, 0, auto);
            if (right)
            {
                JustRights++; RightRow++; Emit(EvKind.JustRight, VX(MainVent), VY(MainVent), VZ(MainVent), power, RightRow);
                if (lv[UEncore] > 0) { Volley(style, vol * .5f, power * .7f, false, .9f, auto); Emit(EvKind.Encore, VX(MainVent), VY(MainVent), VZ(MainVent), power * .7f, MainVent); }
                if (Has("cloud")) rainIn = Math.Min(rainIn, 3); if (lv[UFest] > 0) Festival();
            }
            else if (power > .4f && !auto) RightRow = 0;
            if (Has("echo") && ++echoN % 5 == 0) { Volley(style, vol, power, false, 1.5f, auto); Emit(EvKind.Encore, VX(MainVent), VY(MainVent), VZ(MainVent), power, MainVent, "echo"); }
        }
        public float FountainReach => 4.5f + .5f * lv[UThroat];

        /// <summary>One squeeze: the main vent, and every other door that takes part.</summary>
        void Volley(int style, float vol, float power, bool right, float delay, bool auto)
        {
            bool over = power > 1.3f && Act < 5; if (over) { Crack(vol * .5f, power, delay); vol *= .75f; }
            Start(MainVent, style, vol, power, right, delay); Emit(EvKind.Erupt, VX(MainVent), VY(MainVent), VZ(MainVent), power, MainVent);
            float share = SideShare[lv[UPlumb]];
            for (int i = 0; i < Vents.Count; i++)
            {
                if (i == MainVent || !Vents[i].Open || Vents[i].Kind >= 2) continue;
                bool all = lv[UTogether] > 0; float s = Vents[i].Kind == 1 ? (all ? Math.Max(1, share) : share) : all ? 1 : 0; if (s <= 0) continue;
                Start(i, style == Rift ? Flow : style, vol * s, power * Math.Min(1, s), right, delay + .12f + .1f * i); Emit(EvKind.Erupt, VX(i), VY(i), VZ(i), power * s, i);
            }
        }
        static readonly float[] SideShare = { .42f, .6f, .8f, 1, 1.15f };

        Blast Start(int v, int style, float vol, float power, bool right, float delay)
        {
            var b = new Blast { V = v, Style = style, Vol = vol * Choke, Power = power, Right = right, Delay = delay, X = VX(v), Z = VZ(v), AX = PullX, AZ = PullZ, R = Recipe, Dur = style == Spit ? .12f : .9f + 1.1f * Math.Min(2, power) };
            blasts.Add(b); return b;
        }
        /// <summary>Overfilled: a flank gives way and lava comes out of the side as well.</summary>
        void Crack(float vol, float power, float delay)
        {
            float a = MathF.Atan2(PullZ - VZ(MainVent), PullX - VX(MainVent)) + Rnd.Range(-.9f, .9f), r = 4 + 3 * Rnd.Next() + F.Peak * .3f;
            float x = Math.Clamp(VX(MainVent) + MathF.Cos(a) * r, -58, 58), z = Math.Clamp(VZ(MainVent) + MathF.Sin(a) * r, -58, 58);
            var b = Start(MainVent, Flow, vol, power * .7f, false, delay + .25f); b.Extra = true; b.X = x; b.Z = z; if (OpenCrack(b, x, z)) b.V = Vents.Count - 1; Emit(EvKind.Erupt, x, F.Top(x, z), z, power * .7f, b.V);
        }
        /// <summary>No more vents than this at any moment, whatever is going off. Nine places are kept for doors and geysers. With no room left the lava still comes, only the hole is not shown.</summary>
        public const int VentsMost = 24;
        bool OpenCrack(Blast b, float x, float z)
        {
            if (Vents.Count >= VentsMost || CountVents(2) >= VentsMost - 9) return false; var v = new Vent { X = x, Z = z, Y = F.Top(x, z), Open = true, Kind = 2, Glow = 1 }; Vents.Add(v); (b.Own ??= new List<Vent>()).Add(v); return true;
        }
        /// <summary>The only place where a vent goes away. Everything that remembers a vent by its number is put right here.</summary>
        void DropVent(int at)
        {
            if (at <= 0 || at >= Vents.Count) return; Vents.RemoveAt(at); int Fix(int v) => v == at ? 0 : v > at ? v - 1 : v;
            for (int i = 0; i < blasts.Count; i++) blasts[i].V = Fix(blasts[i].V); for (int i = 0; i < Bombs.Count; i++) Bombs[i].Vent = Fix(Bombs[i].Vent); MainVent = Fix(MainVent);
            if (Act == 5) { for (int i = 0; i < Folk.Count; i++) Folk[i].Home = Fix(Folk[i].Home); for (int i = 0; i < Requests.Count; i++) if (Requests[i].Def.Id is "chimney" or "crab") facts[i].A = Fix((int)facts[i].A); }
        }
        void CloseCracks(Blast b) { if (b.Own != null) foreach (var v in b.Own) DropVent(Vents.IndexOf(v)); b.Own = null; }
        /// <summary>Cracks that belong to no eruption (all of them once nothing is erupting).</summary>
        void CloseStrays() { for (int i = Vents.Count - 1; i > 0; i--) { if (Vents[i].Kind != 2) continue; bool own = false; foreach (var b in blasts) own |= b.Own != null && b.Own.Contains(Vents[i]); if (!own) DropVent(i); } }
        void StopBlasts() { blasts.Clear(); CloseStrays(); Erupting = false; }

        /// <summary>Share of an eruption's lava that has come out by the fraction u of its time: a hard start and a long tail.</summary>
        static float Burst(float u) { u = Math.Clamp(u, 0, 1); float k = 1 - u; return 1 - k * k * (1 + .5f * u * (1 - u)); }

        void Blow()
        {
            for (int i = 0; i < Vents.Count; i++) { Vents[i].Flow = 0; Vents[i].Y = F.Top(Vents[i].X, Vents[i].Z); }
            for (int n = blasts.Count - 1; n >= 0; n--)
            {
                var b = blasts[n]; if (b.Delay > 0) { b.Delay -= Dt; continue; }
                b.T += Dt; float give = b.Vol * Burst(b.T / b.Dur) - b.Given; b.Given += give; float rate = give / Dt; if (b.V < Vents.Count) Vents[b.V].Flow += rate;
                float rad = 1.1f + .22f * MathF.Sqrt(FullVolume * Math.Min(1, b.Power));
                switch (b.Style)
                {
                    case Fountain:
                        b.Blob += give * .8f; Pour(b, b.X, b.Z, give * .2f, rad); float size = Math.Max(.5f, b.Vol / 26);
                        while (b.Blob >= size) { b.Blob -= size; float a = Rnd.Next() * 6.2832f, r = (3.5f + 1.1f * lv[UThroat]) * (1 + .5f * b.Power) * MathF.Sqrt(.12f + .88f * Rnd.Next()); Lob(b.V, b.X, b.Z, b.X + MathF.Cos(a) * r, b.Z + MathF.Sin(a) * r, size, false, 1.25f); }
                        break;
                    case Throw:
                        b.Blob += give * .42f; Pour(b, b.X, b.Z, give * .58f, rad); float sz = Math.Max(.6f, b.Vol * .42f / 7);
                        while (b.Blob >= sz) { b.Blob -= sz; ThrowTo(b, sz); }
                        break;
                    case Spit: Pour(b, b.X, b.Z, 0, rad); if (b.T >= b.Dur) ThrowTo(b, b.Vol, .4f); break;
                    case Rift: RiftPour(b, give); break;
                    default: Pour(b, b.X, b.Z, give, rad); break;
                }
                if (b.T < b.Dur) continue;
                if (b.Blob > .01f) F.AddLava(b.X, b.Z, b.Blob, rad, 1, b.R);
                blasts.RemoveAt(n); CloseCracks(b); if (b.V == MainVent || blasts.Count == 0) Emit(EvKind.EruptEnd, b.X, F.Top(b.X, b.Z), b.Z, b.Power, b.Extra ? MainVent : b.V);
            }
            Erupting = blasts.Count > 0;
            F.SetVents(LavaVents()); FlyBombs();
        }
        void Pour(Blast b, float x, float z, float vol, float rad)
        {
            if (!(vol > 0)) return; if (Act == 5) { F.AddLava(x, z, DeepPour(b, vol), rad, 1, b.R); return; }
            float low = Breakout(b, out float lx, out float lz); if (low > 0) { F.AddLava(lx, lz, vol * low, 1.5f + .2f * MathF.Sqrt(vol * low / Dt * .1f), 1, b.R); vol *= 1 - low; } F.AddLava(x, z, vol, rad, 1, b.R);
        }
        /// <summary>A summit only gets so tall for its island. After that most of the lava finds its own way down inside and comes out low on the flank, on the side you are pointing at, where it makes coast and not more mountain. Tubes do this for any island.</summary>
        float Breakout(Blast b, out float x, out float z)
        {
            x = b.X; z = b.Z; float right = .35f + .24f * MathF.Sqrt(F.Area), tall = Math.Clamp((F.Ground(b.X, b.Z) / (right * (Temper == Temper.Steep ? 1.4f : 1)) - .65f) / .5f, 0, 1), wide = Math.Clamp((F.Area - 220) / 700, 0, 1), share = Math.Min(.9f, Math.Max(.85f * tall, .68f * wide) + (lv[UTubes] > 0 ? .2f : 0)); if (share < .05f) return 0;
            float dx = b.AX - b.X, dz = b.AZ - b.Z, d = MathF.Sqrt(D2(dx, dz)); if (d < 3) return 0; dx /= d; dz /= d; float most = Math.Min(d, 24 + 8 * lv[UArm]), r = 3; while (r < most && F.Ground(b.X + dx * (r + 1), b.Z + dz * (r + 1)) > F.SeaY + .3f) r += .75f;
            x = b.X + dx * r; z = b.Z + dz * r; return share;
        }
        public float ThrowReach => 16 + 7 * lv[UArm] + (Temper == Temper.Steep ? 6 : 0);
        void ThrowTo(Blast b, float vol, float spread = 1.7f)
        {
            float dx = b.AX - b.X, dz = b.AZ - b.Z, d = MathF.Sqrt(dx * dx + dz * dz), m = d > ThrowReach ? ThrowReach / d : 1, a = Rnd.Next() * 6.2832f, r = spread * MathF.Sqrt(Rnd.Next()) * (1 + d * .02f);
            Lob(b.V, b.X, b.Z, b.X + dx * m + MathF.Cos(a) * r, b.Z + dz * m + MathF.Sin(a) * r, vol, true, 1);
        }
        void RiftPour(Blast b, float give)
        {
            float dx = b.AX - b.X, dz = b.AZ - b.Z, d = MathF.Sqrt(dx * dx + dz * dz), m = Math.Min(1, (26 + 5 * lv[UArm]) / Math.Max(1, d)); int k = 7; give *= 1.35f;
            if (b.Blobs == 0 && b.T > .1f) { for (int i = 1; i <= k; i++) OpenCrack(b, b.X + dx * m * i / k, b.Z + dz * m * i / k); b.Blobs = 1; }
            Pour(b, b.X, b.Z, give * .3f, 1.6f);
            for (int i = 1; i <= k; i++) F.AddLava(b.X + dx * m * i / k, b.Z + dz * m * i / k, give * .7f / k, 1.5f, 1, b.R);
            if (b.Own != null) foreach (var v in b.Own) { v.Flow = Math.Max(v.Flow, give / Dt * .1f); v.Y = F.Top(v.X, v.Z); }
        }

        // ---- things in the air ----------------------------------------------------------------------------------
        const float Grav = 13f;
        static float BombVol(float r) => 8 * r * r * r;
        void Lob(int vent, float x, float z, float tx, float tz, float vol, bool rock, float high)
        {
            if (Bombs.Count > 160) { F.AddLava(tx, tz, vol, 1.2f, 1, Recipe); return; }
            tx = Math.Clamp(tx, -61, 61); tz = Math.Clamp(tz, -61, 61); float y = F.Top(x, z) + .6f, ty = Math.Max(F.SeaY - (Act == 5 ? 999 : 0), F.Top(tx, tz)), d = Dist(x, z, tx, tz), t = (.75f + d * .045f) * high;
            var b = new Bomb { X = x, Y = y, Z = z, VX = (tx - x) / t, VZ = (tz - z) / t, VY = (ty - y + .5f * Grav * t * t) / t, R = MathF.Cbrt(vol / 8), Heat = rock ? 1 : .98f, Vent = vent };
            Bombs.Add(b); if (rock) Emit(EvKind.BombLaunch, x, y, z, t, vent, null, tx, ty, tz, b.R);
        }
        void FlyBombs()
        {
            for (int n = Bombs.Count - 1; n >= 0; n--)
            {
                var b = Bombs[n]; b.VY -= Grav * Dt; b.X += b.VX * Dt; b.Y += b.VY * Dt; b.Z += b.VZ * Dt;
                float floor = F.Top(b.X, b.Z), top = Act == 5 && Climax < 3 ? floor : Math.Max(F.SeaY, floor); if (b.VY > 0 || b.Y > top) continue;
                Bombs.RemoveAt(n); float vol = BombVol(b.R); bool wet = floor < F.SeaY; if (Act == 5) vol = Math.Min(vol, 6);
                bool rock = b.Heat > .99f || b.Heat == .5f; F.AddLava(b.X, b.Z, vol, .8f + b.R * .9f, 1, Recipe); if (rock) { rocksIn += wet ? 1 : 0; Emit(EvKind.BombLand, b.X, top, b.Z, 0, b.Vent, wet ? "wet" : null, b.X, top, b.Z, b.R); if (wet) Emit(EvKind.Splash, b.X, F.SeaY, b.Z, 2 + b.R * 6); OnBomb(b.X, b.Z); }
                if (b.Heat > .99f && Has("stone") && Bombs.Count < 120)      // skips once, and lands a second time further on
                {
                    float sp = MathF.Sqrt(D2(b.VX, b.VZ)) + .001f; int at = Bombs.Count; Lob(b.Vent, b.X, b.Z, b.X + b.VX / sp * 5, b.Z + b.VZ / sp * 5, vol * .7f, true, .8f); if (Bombs.Count > at) Bombs[^1].Heat = .5f;
                }
            }
        }

        // ---- weather --------------------------------------------------------------------------------------------
        public float WindX => -.35f - .1f * lv[UTrade]; public float WindZ => .12f;
        void Weather()
        {
            if (Act == 5) { Rain = 0; RainbowOn = false; CloudStep(); return; }
            bool ridge = seen.Contains("f:Ridge") && ridgeNow > 0; int r = lv[URain];
            if (rainT > 0) { rainT -= Dt; Rain = Math.Min(1, Rain + Dt * .4f); if (rainT <= 0) { Emit(EvKind.RainEnd); rainIn = Rnd.Range(110, 170) / (1 + r) / (1 + .25f * ridgeNow); } }
            else
            {
                Rain = Math.Max(0, Rain - Dt * .25f);
                if (Act > 1 || F.Area > 250) rainIn -= Dt; if (rainIn <= 0) { rainT = ridge ? 26 + 5 * r : 14; Emit(EvKind.RainStart, a: rainT); if (!Holding) React("rain", 6); }
            }
            bool sun = !Night && Rain > .15f; if (sun && lv[URainbow] > 0 && !RainbowOn) { RainbowOn = true; Emit(EvKind.Rainbow, a: 1); React("rainbow", 5); }
            RainbowT = sun ? 9 : Math.Max(0, RainbowT - Dt); if (RainbowT <= 0 || Night) RainbowOn = false;
            GeyserStep(); CloudStep();
        }
        void AshPuff(float power)
        {
            if (lv[UAsh] == 0 || Act == 5 && Climax < 3 || power < .7f || Clouds.Count >= 5) return; int v = MainVent;
            Clouds.Add(new AshCloud { X = VX(v), Z = VZ(v), Y = VY(v) + 9, R = 4 + 1.5f * Math.Min(2, power), Life = 26, VX = WindX * 2, VZ = WindZ * 2, Charge = 0 }); Emit(EvKind.Ash, VX(v), VY(v) + 9, VZ(v), power, Clouds.Count - 1);
        }
        void CloudStep()
        {
            ashT += Dt; bool drop = ashT > .25f; if (drop) ashT = 0;
            for (int n = Clouds.Count - 1; n >= 0; n--)
            {
                var c = Clouds[n]; c.Life -= Dt; float pull = 0;
                if (Pulling) { float dx = PullX - c.X, dz = PullZ - c.Z, d = MathF.Sqrt(D2(dx, dz)) + .01f; pull = Math.Min(1, d / 4); c.VX += (dx / d * 5 * pull - c.VX) * Dt * .8f; c.VZ += (dz / d * 5 * pull - c.VZ) * Dt * .8f; } else { c.VX += (WindX * 2 - c.VX) * Dt; c.VZ += (WindZ * 2 - c.VZ) * Dt; }
                c.X += c.VX * Dt; c.Z += c.VZ * Dt; c.R = Math.Min(11, c.R + Dt * .22f); c.Y += (F.Ground(c.X, c.Z) * .5f + 11 - c.Y) * Dt * .3f;
                if (drop) F.AddAsh(c.X, c.Z, c.R, .05f);
                if (lv[ULight] > 0 && In.Hold && Dist(In.X, In.Z, c.X, c.Z) < c.R + 1.5f) { c.Charge += Dt / 1.6f; if (c.Charge >= 1) Bolt(c); } else c.Charge = Math.Max(0, c.Charge - Dt * .15f);
                if (c.Life <= 0 || Math.Abs(c.X) > 70 || Math.Abs(c.Z) > 70) Clouds.RemoveAt(n);
            }
        }
        void Bolt(AshCloud c)
        {
            c.Charge = 0; c.Life -= 9; float x = Math.Clamp(c.X + Rnd.Range(-2.5f, 2.5f), -60, 60), z = Math.Clamp(c.Z + Rnd.Range(-2.5f, 2.5f), -60, 60), y = Math.Max(F.SeaY, F.Top(x, z));
            Emit(EvKind.Lightning, c.X, c.Y, c.Z, 1, 0, null, x, y, z); Pay(Income(5), x, y, z, "crystal_open"); React("bolt", 1); boltsN++;
            if (F.Ground(x, z) > F.SeaY + .3f && Climax == 0) AddSite("shards", x, z, null, .7f + .5f * Rnd.Next(), Rnd.Next() * 6.28f);        // a tree of glass where it struck
        }
        int boltsN, rocksIn;

        // ---- the ground and what it tells us -------------------------------------------------------------------
        void World()
        {
            float arm = lv[UArm]; ref var p = ref fp; p = FlowParams.Default; p.Pull = Pulling || Phase == Phase.Ending && In.Aim; p.PX = PullX; p.PZ = PullZ;
            p.PullR = 16 + 7 * arm; p.PullF = (.55f + .26f * arm) * (Holding || Erupting ? 1.2f : 1); p.Cool = CoolMul[lv[UWarm]] * (lv[UTubes] > 0 ? .8f : 1) * Crust; p.Fluid = lv[UTubes] > 0 ? 1.15f : 1;
            p.Yield = Temper == Temper.Steep ? 1.35f : Temper == Temper.Gentle ? .8f : 1; p.Rain = Rain; p.Spray = lv[UShake] > 0 ? 2.6f : 1; p.PoolMul = lv[USprings] > 0 ? 1.6f : .6f; p.WaterCool = lv[UTubes] > 0 ? .8f : 1;
            p.LifeMul = DirtMul[lv[UDirt]] * ActLife[Math.Clamp(Act, 0, 5)] * (Temper == Temper.Gentle ? 1.3f : Temper == Temper.Loud ? .8f : 1); p.SoilMul = (1 + .3f * lv[UDirt]) * (Has("fire") ? 1.8f : 1); p.FoamRafts = true;
            if (FieldEvery <= 1) F.Step(Dt, p, Rafts); else if (++fieldSkip % FieldEvery == 0) F.Step(Dt * FieldEvery, p, Rafts);
            Mark(2); Area = F.Area; Peak = F.Peak; Green = F.Green; if (Area > BestArea) BestArea = Area;
            Shape.Scan(this); ReadHaps(); ReadNews();
        }
        /// <summary>The more lava lies about, the faster all of it sets: an island must never be one hot lake with nowhere to stand.</summary>
        float Crust { get { float x = F.LavaVol / (220 + 90 * lv[UWarm] + (Act == 3 ? 200 : 0)), wide = 1 + 9 * Math.Clamp(F.HotCells * .25f / (280 + F.Area) - .17f, 0, .5f); return wide * (x <= .5f ? 1 : Math.Min(16, .6f + .55f * x + .5f * x * x)); } }
        /// <summary>With a lot of lava still lying about, the next eruption brings up less: somebody who never stops pressing gets a growing island too, and not one hot lake that burns everybody's garden.</summary>
        float Choke { get { if (Act >= 5) return 1; float x = Math.Max(F.LavaVol / (330 + .3f * F.Area) - .6f, F.HotCells * .25f / (280 + F.Area) * 2 - .55f); float big = Act < 2 ? 1 : 1 + F.Area / ((Act == 3 ? 1400 : 900) * (onlyLand ? 6 : 1)); return x <= 0 ? 1 / big : 1 / (big * (1 + 2.2f * x) * (1 + 2.2f * x)); } }
        /// <summary>For the balance bot only: 2 or 3 = the ground moves in longer steps, so a whole game takes a minute. Always 1 in the real game.</summary>
        public static int FieldEvery = 1; int fieldSkip;
#if NLS_BOT
        /// <summary>For the bot's checks: this sea with every upgrade already bought.</summary>
        public static Game AllBought(int seed, int act) { var g = New(seed); for (int i = 0; i < g.lv.Length; i++) g.lv[i] = Data.Ups[i].Max; g.OpenSea(act); g.Phase = Phase.Play; return g; }
        /// <summary>For the bot: this act as somebody who plays normally reaches it.</summary>
        public static Game Typical(int seed, int act)
        {
            var g = New(seed); double cap = act == 2 ? 2500 : act == 3 ? 6e5 : act == 4 ? 3e7 : 4e8; for (int i = 0; i < g.lv.Length; i++) if (Data.Ups[i].Act < act) while (g.lv[i] < Data.Ups[i].Max && Data.Price(Data.Ups[i], g.lv[i]) < cap) g.lv[i]++;
            double[] old = { 0, 28, 2400, 9e4, 7e5 }; for (int k = 1; k < act; k++) { g.Act = k; var o = g.Snapshot(Data.IslandNames[k - 1]); o.Rate = old[k]; g.Chain.Add(o); g.mems.Add(Data.Mems[(seed + k * 5) % Data.Mems.Length].Id); }
            g.OpenSea(act); g.Phase = Phase.Play; return g;
        }
        public int BlastsNow => blasts.Count; public int CracksNow => CountVents(2);
        public static readonly double[] Spent = new double[8]; static long markAt; static void Mark(int i) { long t = System.Diagnostics.Stopwatch.GetTimestamp(); if (i > 0) Spent[i] += (t - markAt) * 1000.0 / System.Diagnostics.Stopwatch.Frequency; markAt = t; }
#else
        [System.Diagnostics.Conditional("NLS_BOT")] static void Mark(int i) { }
#endif
        static readonly float[] ActLife = { 1, 1, 1.45f, 1.7f, 1.7f, 1 };        // bigger seas, busier volcanoes: the green keeps up
        static readonly float[] CoolMul = { 1, .78f, .62f, .5f, .4f }, DirtMul = { 1.6f, 2.2f, 2.9f, 3.7f, 4.6f, 5.6f };
        void ReadHaps()
        {
            var hs = F.Haps; bool live = Phase == Phase.Play || Phase == Phase.Free;
            for (int i = 0; i < hs.Count; i++)
            {
                var h = hs[i];
                switch (h.K)
                {
                    case HapK.NewLand: Emit(EvKind.NewLand, h.X, h.Y, h.Z, h.A); if (live) OnLand(h.X, h.Y, h.Z, h.A); break;
                    case HapK.Steam: Emit(EvKind.Steam, h.X, h.Y, h.Z, h.A); break;
                    case HapK.Burn: Emit(EvKind.Burn, h.X, h.Y, h.Z, h.A); if (live && Has("fire") && h.A > 0) { F.Seed(h.X, h.Z, 3, .3f); Pay(h.A * LandWorth * .25f, h.X, h.Y, h.Z, "fruit_bowl"); } break;
                    case HapK.Slide: Emit(EvKind.Splash, h.X, F.SeaY, h.Z, h.A); break;
                    case HapK.Glass: glassN += h.A; if (h.A > 4) React("glass", 12); break;
                    case HapK.RaftLand: raftsN++; React("foam", 3); break;
                    case HapK.PoolNew: break;
                }
            }
            hs.Clear();
        }
        float glassN; int raftsN;
        void OnLand(float x, float y, float z, float cells)
        {
            if (Once("land:" + Act))
            {
                Emit(EvKind.FirstRock, x, y, z, 1, Act); if (Act == 1 && !finished) { Say(Data.SayGull); Pay(6, x, y, z, "fish_plate"); } if (Act < 5) AddBeast("gull", x, z);
            }
            double v = cells * .25 * LandWorth; if (Has("night") && Night) v *= 2; Pay(v, x, y, z, Rnd.Next() < .6f ? "shell_gift" : "pearl", true);
        }
        /// <summary>Offerings for one square metre of new land.</summary>
        public double LandWorth => Unit * OlivMul[lv[UOliv]] * 1.1;
        static readonly double[] OlivMul = { 1, 1.5, 2.2, 3.2 };
    }
}
