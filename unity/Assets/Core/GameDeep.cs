// The last act: 4,000 metres of water on top of you. No land to make, only height. Water squashes eruptions; warm chimneys fill with creatures and creatures lift you.
using System;
using System.Collections.Generic;

namespace NLS
{
    public sealed partial class Game
    {
        public const float DeepMetres = 4000, BreakDepth = 120;
        public float ElderX = 50, ElderY = -40, ElderZ = 6;
        /// <summary>0 no, 1 ready (hold!), 2 charging, 3 breaking through, 4 over. ClimaxT = seconds in 3 and 4.</summary>
        public int Climax; public float ClimaxT => climaxT;
        public int Gathered;                                                 // creatures at warm chimneys right now
        public float Squash => .36f + .64f * MathF.Pow(1 - Depth / DeepMetres, 1.2f);      // how much of an eruption survives the weight of water
        public float Lift => 1 + .05f * Gathered;                            // what the crowd does about it
        float climaxT, deepUp, rise, deepBase = -42, deepHold; int elderN, deepMarks; readonly List<Vent> fieldVents = new();

        void StartDeep()
        {
            deepUp = rise = 0; elderN = deepMarks = 0; deepBase = VY(0); Depth = DeepMetres; ElderAwake = 0; Gathered = 0; Peak = deepBase;
            for (int i = 0; i < 6; i++) { float a = .5f + i * 1.047f + Rnd.Range(-.2f, .2f), r = 7.5f + 5.5f * (i % 2) + Rnd.Range(-1, 1.5f), x = MathF.Cos(a) * r, z = MathF.Sin(a) * r; Vents.Add(new Vent { X = x, Z = z, Y = F.Ground(x, z), Kind = 3, Undersea = true, Open = false }); }
        }
        /// <summary>The ground only needs to know about real vents: geysers and chimneys are not lava lakes.</summary>
        List<Vent> LavaVents() { fieldVents.Clear(); for (int i = 0; i < Vents.Count; i++) if (Vents[i].Kind != 3) fieldVents.Add(Vents[i]); return fieldVents; }

        /// <summary>Lava down here is mostly weight. What counts is how far one squeeze lifts the whole mountain.</summary>
        float DeepPour(Blast b, float vol)
        {
            if (Climax >= 3) return Math.Min(vol, 1.2f); float share = vol / Math.Max(.001f, b.Vol), p = Math.Min(3, b.Power);
            float m = 1.12f * MathF.Pow(ThroatMul[lv[UThroat]], .3f) * Squash * Lift * (p <= 1 ? p : MathF.Pow(p, 1.35f)) * (b.Right ? 1.35f : 1) * (lv[UPillow] > 0 ? 1.45f : 1) * (Temper == Temper.Steep ? 1.12f : 1) * (b.R == Recipe.Thick ? 1.05f : 1) * (lv[UTogether] > 0 ? 1.15f : 1);
            if (b.V != 0) m *= .4f; rise += m * share; return share * Math.Min(4.5f, b.Vol);
        }

        void Deep()
        {
            if (rise > 0 && Climax < 3) { float u = Math.Min(rise, rise * Dt * 2 + .02f); rise -= u; float was = deepUp; deepUp = Math.Min(DeepMetres - BreakDepth, deepUp + u); if (deepUp > was) deepPaid += (deepUp - was) * Unit * .9; }
            Depth = Math.Max(0, DeepMetres - deepUp); if (((int)(Time * 30) % 3) == 0) Raise(3 * Dt); Peak = VY(0); if (Climax < 1) BestArea = Math.Max(BestArea, Area);
            if (deepPaid > Unit * 6) { Pay(deepPaid, VX(0), VY(0), VZ(0), "pearl"); deepPaid = 0; }
            // chimneys: warm ones glow and draw a crowd, and go cold again if you forget them
            int open = 0; for (int i = 1; i < Vents.Count; i++)
            {
                var v = Vents[i]; if (v.Kind != 3) continue; v.Y = F.Ground(v.X, v.Z); bool near = ((folkTick + i) & 7) == 0 && F.HotNear(v.X, v.Z, 4) < 2.9f; if (near) Warm(i, .16f);
                v.Glow = Math.Max(0, v.Glow - Dt / (lv[UPillow] > 0 ? 260 : 130)); if (v.Open && v.Glow < .08f) v.Open = false; if (v.Open) open++;
            }
            beastT -= Dt; if (beastT <= 0 && open > 0) { beastT = 2.6f + 3 * Rnd.Next(); Gather(); }
            Marks(); if (Depth <= BreakDepth + .5f && Climax == 0 && lv[ULast] > 0) { Climax = 1; climaxT = 0; Pressure = 0; Holding = false; StopBlasts(); Emit(EvKind.Say, VX(0), VY(0), VZ(0), 3, 0, Data.BreakReady); }
            if (Depth <= BreakDepth + .5f && lv[ULast] == 0 && Once("needlast")) Say("Something under everything is still shut. Look in the heart.");
            float eyes = Depth > 2600 ? 0 : Depth < 2200 ? 1 : (2600 - Depth) / 400; ElderAwake += (eyes - ElderAwake) * Dt * .8f;
        }
        double deepPaid; float beastT = 3;
        void Warm(int i, float a) { var v = Vents[i]; bool was = v.Open; v.Glow = Math.Min(1, v.Glow + a); if (!was && v.Glow > .3f) { v.Open = true; beastT = Math.Min(beastT, .6f); Emit(EvKind.Unlocked, v.X, v.Y, v.Z, 4, i, "chimney"); Emit(EvKind.Geyser, v.X, v.Y, v.Z, .5f, i); Pay(Income(12), v.X, v.Y, v.Z, "pearl"); } }
        void WarmNear(float x, float z, float r) { for (int i = 1; i < Vents.Count; i++) if (Vents[i].Kind == 3 && D2(Vents[i].X - x, Vents[i].Z - z) < r * r) Warm(i, .35f); }
        static readonly string[] Swimmers = { "jelly", "lamp_shrimp", "vent_crab", "squid", "jelly", "anglerfish", "lamp_shrimp", "manta", "squid" };
        void Gather()
        {
            int cap = lv[UPillow] > 0 ? 6 : 4, best = -1, least = 99; for (int i = 1; i < Vents.Count; i++) if (Vents[i].Kind == 3 && Vents[i].Open) { int n = 0; for (int k = 0; k < Folk.Count; k++) if (Folk[k].Home == i) n++; if (n < cap && n < least) { least = n; best = i; } }
            if (best < 0) return; var v = Vents[best]; float a = Rnd.Next() * 6.283f; AddBeast(Swimmers[Rnd.Int(Swimmers.Length)], v.X + MathF.Cos(a) * 26, v.Z + MathF.Sin(a) * 26); var f = Folk[^1]; f.Home = best; f.Speed = 2.2f; f.Mood = 5; f.TX = v.X + Rnd.Range(-2, 2); f.TZ = v.Z + Rnd.Range(-2, 2); minds[^1].T = 20; if (Rnd.Next() < .35f) React("deep", 4);
        }
        void DeepBeast(int i, Folk f, Mind m, bool there)
        {
            if (f.InBoat) return; if (f.Home < 0 || f.Home >= Vents.Count) { if (there) DropFolk(i); return; } var v = Vents[f.Home];
            if (!v.Open) { if (f.Mood == 5) { f.Mood = 0; float a = Rnd.Next() * 6.283f; f.TX = f.X + MathF.Cos(a) * 30; f.TZ = f.Z + MathF.Sin(a) * 30; } else if (there) DropFolk(i); return; }
            f.Mood = 5; if (!there && m.T > 0) return; f.Speed = f.Model is "vent_crab" or "sea_cucumber" ? .5f : 1.1f; float b = MathF.Atan2(f.Z - v.Z, f.X - v.X) + Rnd.Range(.5f, 1.4f), r = 1.2f + 2.4f * Rnd.Next(); f.TX = v.X + MathF.Cos(b) * r; f.TZ = v.Z + MathF.Sin(b) * r; m.T = 5;
        }
        void CountDeep()
        {
            Gathered = 0; for (int i = 0; i < Folk.Count; i++) if (Folk[i].Home > 0 && Folk[i].Home < Vents.Count && D2(Folk[i].X - Vents[Folk[i].Home].X, Folk[i].Z - Vents[Folk[i].Home].Z) < 30) Gathered++;
            OldRate = 0; for (int i = 0; i < Chain.Count; i++) OldRate += Chain[i].Rate; Multiplier = 1 + (1 - Depth / DeepMetres) * 2; DeepRate = Gathered * Unit * 1.6 * Multiplier; Rate = DeepRate + OldRate + Unit; if (!double.IsFinite(Rate)) Rate = 0;
        }

        /// <summary>The whole mountain swells from below, so its summit is exactly as deep as the numbers say.</summary>
        void Raise(float dt)
        {
            float x0 = VX(0), z0 = VZ(0), top = -1e9f; for (int k = 0; k < 8; k++) top = Math.Max(top, F.Ground(x0 + MathF.Cos(k * .785f) * 2.6f, z0 + MathF.Sin(k * .785f) * 2.6f));
            float want = Climax >= 3 && climaxT > 5 ? Math.Min(6.5f, (climaxT - 5) * .75f) : deepBase * Depth / DeepMetres, d = want - top; float step = Math.Clamp(d, -1.2f * dt, 5 * dt); if (Math.Abs(step) < .0005f) return;
            float R = step > 0 ? 50 : 12, ir = 1 / R; int a0 = Math.Max(2, Field.CX(x0 - R)), a1 = Math.Min(Field.N - 3, Field.CX(x0 + R)), b0 = Math.Max(2, Field.CX(z0 - R)), b1 = Math.Min(Field.N - 3, Field.CX(z0 + R)); var H = F.H;
            for (int z = b0; z <= b1; z++) for (int x = a0; x <= a1; x++) { float ax = Field.WX(x) - x0, az = Field.WX(z) - z0, w = 1 - MathF.Sqrt(ax * ax + az * az) * ir; if (w <= 0) continue; H[z * Field.N + x] += step * (step > 0 ? w * (.62f + .38f * w) : w * w); }
            F.Touch(a0, b0, a1, b1);
        }
        void Marks()
        {
            if (elderN < Data.ElderLines.Length && Depth <= Data.ElderLines[elderN].depth && Climax == 0) { var l = Data.ElderLines[elderN]; elderN++; bool old = l.depth <= 2200; if (l.depth > BreakDepth || lv[ULast] > 0) Emit(old ? EvKind.ElderSpeaks : EvKind.Say, ElderX, ElderY + 6, ElderZ, l.depth, elderN - 1, l.line); else elderN--; }
            int m = (int)((DeepMetres - Depth) / 200); if (m > deepMarks) { deepMarks = m; Emit(EvKind.DepthMark, VX(0), VY(0), VZ(0), DeepMetres - m * 200, m, m is 5 or 10 or 15 or 20 ? null : (DeepMetres - m * 200).ToString("#,0", System.Globalization.CultureInfo.InvariantCulture) + " metres to go."); Pay(Income(12), VX(0), VY(0), VZ(0), "pearl"); }
            if (Depth < 360 && Once("boats")) Boats();
        }
        /// <summary>Everybody from every island, in whatever floats.</summary>
        void Boats()
        {
            for (int i = 0; i < 30; i++) { float a = i * .2094f + Rnd.Range(-.08f, .08f), r = 33 + 9 * (i % 3) + Rnd.Range(-2, 2); var f = AddFolk(i % 7 == 0 ? "ferry" : i % 3 == 0 ? "boat" : "canoe", MathF.Cos(a) * 62, MathF.Sin(a) * 62, Guest, 1.6f); f.InBoat = true; f.TX = MathF.Cos(a) * r; f.TZ = MathF.Sin(a) * r; minds[^1].T = 1e6f; }
        }

        // ---- the breakthrough -----------------------------------------------------------------------------------
        void ClimaxVerb()
        {
            var v = Vents[0]; MainVent = 0; Pulling = In.Aim || In.Hold; if (Pulling) { PullX = In.X; PullZ = In.Z; } if (Climax < 4) { float to = .262f - Day; to -= MathF.Round(to); Day += to * Dt * .3f; if (Day < 0) Day += 1; if (Day >= 1) Day -= 1; }
            if (Climax <= 2)
            {
                bool push = In.Hold || lv[UHum] > 0 && sinceHold > 9; Band0 = 2.7f; Band1 = 3; v.Glow = Math.Min(1.5f, .3f + Pressure * .4f);
                if (push) { if (!Holding) { Holding = true; Climax = 2; Emit(EvKind.PressStart, v.X, v.Y, v.Z, Pressure, 0); } float was = Pressure; Pressure = Math.Min(3, Pressure + Dt * (In.Hold ? .26f : .13f)); for (int k = 1; k <= 3; k++) if (was < k && Pressure >= k) Emit(EvKind.PressFull, v.X, v.Y, v.Z, Pressure, k); }
                else { Holding = false; Pressure = Math.Max(0, Pressure - Dt * .05f); }                                // nothing is lost by stopping to breathe
                if (Pressure >= 3 || !In.Hold && wasHold && Pressure > 2.7f) { Climax = 3; climaxT = 0; Holding = false; Pressure = 0; Erupts++; Emit(EvKind.Erupt, v.X, v.Y, v.Z, 3, 0); Emit(EvKind.JustRight, v.X, v.Y, v.Z, 3, 1); }
                return;
            }
            float t0 = climaxT; climaxT += Dt; float t = climaxT; bool At(float every, float from = 0) => t > from && (int)((t - from) / every) != (int)((t0 - from) / every);
            if (Climax == 3)
            {
                v.Glow = 1.5f; deepUp = DeepMetres - BreakDepth * Math.Clamp(1 - t / 5, 0, 1); if (t0 < 5 && t >= 5) { deepUp = DeepMetres; Emit(EvKind.Breakthrough, v.X, 0, v.Z, 1); foreach (var f in Folk) if (f.InBoat) f.Mood = 3; }
                if (t < 21)
                {
                    if (At(2.2f)) Fire(Fountain, 26, 1.6f, Rnd.Next() * 6.283f); if (At(1.7f, .6f)) Fire(Throw, 22, 1.2f, Rnd.Next() * 6.283f); if (t > 6 && At(3.1f, 6)) Fire(Rift, 26, 1.3f, t);
                    if (At(1.1f, 1)) { float a = Rnd.Next() * 6.283f, r = 6 + 16 * Rnd.Next(); Emit(EvKind.Lightning, v.X + MathF.Cos(a) * 5, 16, v.Z + MathF.Sin(a) * 5, 1, 0, null, v.X + MathF.Cos(a) * r, 0, v.Z + MathF.Sin(a) * r); }
                    if (t > 7 && At(.55f, 7)) { float a = Rnd.Next() * 6.283f; Emit(EvKind.Fireworks, MathF.Cos(a) * 36, 0, MathF.Sin(a) * 36, 1.4f, (int)(t * 3)); } if (At(4, 2) && Clouds.Count < 5) AshPuff(1.6f); if (t > 5 && At(.8f, 5)) Emit(EvKind.Geyser, Rnd.Range(-14, 14), 0, Rnd.Range(-14, 14), 1, 0);
                }
                if (t0 < 15 && t >= 15) { RainbowOn = true; RainbowT = 60; Emit(EvKind.Rainbow, a: 1); } if (t >= 24) { Climax = 4; Say(Data.BreakDone); Pay(Income(600), v.X, Peak, v.Z, "trophy"); }
            }
            else if (t > 36 && Phase == Phase.Play) StartEnding();
        }
        void Fire(int style, float vol, float power, float a) { float r = style == Throw ? 14 + 10 * Rnd.Next() : 22; PullX = VX(0) + MathF.Cos(a) * r; PullZ = VZ(0) + MathF.Sin(a) * r; Start(0, style, vol, power, true, 0); Emit(EvKind.Erupt, VX(0), VY(0), VZ(0), power, 0); }
    }
}
