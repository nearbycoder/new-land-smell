// The land and the lava on it: a height field with thickness and heat, plain C#.
//
// ===== API for the rules (exact names) =====
// struct FlowParams { bool Pull; float PX, PZ, PullR, PullF; float Cool, Yield, Fluid, WaterCool, Rain, Spray, LifeMul, SoilMul, PoolMul, Cone; bool FoamRafts; static FlowParams Default }
//     PullR = reach in units (first upgrade about 16), PullF = strength (0.55 to start, up to 1.6). Multipliers are 1 by default. Rain 0..1.
// Recipe is carried by the lava itself: pass it to AddLava.
// F.Seabed(int act, int seed)                         act 1..5, 6 = the ending. Clears everything. Fills F.Spots (seamounts, vents, elder, harbour)
// F.Spots : List<Spot>  struct Spot { SpotK K; float X, Y, Z, R; }   SpotK { Vent, Seamount, Elder, Harbour, Shoal, LittleOne }
// F.SetVents(List<Vent> v)                            keeps craters open under these; call when the list changes (or every tick, it is cheap)
// F.AddLava(float x, float z, float volume, float radius, float heat, Recipe r = Plain)    vents, fountains, bombs. Mass is exact. Burns what is under it
// F.Step(float dt, in FlowParams p, List<Raft> rafts = null)    call once per Tick with dt = Game.Dt: flow, cooling, setting, slumps, shore, pools, rafts, life, Area/Peak/Green
// F.AddAsh(float x, float z, float radius, float amount)   F.Seed(float x, float z, float radius, float amount) (a bird dropped something)   F.AddFill(x, z, volume, radius, Mat m) (breakwater, dredging: cold ground at once)
// F.Haps : List<Hap>  what happened, merged per 8x8 patch and flushed about 4 times a second; the rules read it and Clear() it. struct Hap { HapK K; float X, Y, Z, A; int I; }
//     HapK { NewLand (A cells first time above the sea), Steam (A cells of hot lava meeting water), Burn (A = sum of life burnt), Slide (A = volume), Glass (A cells), RaftBorn, RaftLand (A = m2), PoolNew }
// F.NewCells (long, total cells ever new; each is .25 m2), F.HotCells (now), F.LavaVol, F.Added, F.Drained (mass book)
// F.Area, F.Peak, F.PeakX, F.PeakZ, F.Green, F.Moving (0..1 how much lava still runs)
// F.Ground(x,z) F.Top(x,z) F.Slope(x,z) F.Normal(x,z,out nx,out ny,out nz) F.Clean() F.Touch(x0,z0,x1,z1)
// F.HotNear(float x, float z, float r) nearest hot cell distance, or r if none.  F.Downhill(x,z,out dx,out dz)
// F.Save(BinaryWriter) F.Load(BinaryReader)           everything needed to go on (heights to 2 mm). About 700 kB raw, deflates very well: compress it
// F.Sleep(float centuries01)                          one step of the dormancy time-lapse: cools all, grows life fast; call with small pieces
// Shape.Scan(Game g)                                  every Tick; keeps g.Features current. F.Shape.News : List<FeatNews> { Feature F; bool New; int From } since you cleared it
// Shape.FlatSpot(Field f, float nx, float nz, float radius, uint seed, out float x, out float z, float clear = 2) bool   dry, cold, green if possible, level
// Shape.ShoreSpot(Field f, float nx, float nz, uint seed, out float x, out float z, out float dir, bool sheltered = false) bool   on land at the water, dir faces the sea (radians, atan2(dz, dx))
// Shape.SeaSpot(Field f, float nx, float nz, uint seed, out float x, out float z, float depth = .8f) bool   open water near there (boats)
// Life runs inside Step. Life.Total01(Field f) share covered.
using System;
using System.Collections.Generic;
using System.IO;

namespace Unity.IL2CPP.CompilerServices
{
    // IL2CPP looks for this by name; it takes bounds checks out of the hot loops in player builds.
    internal enum Option { NullChecks = 1, ArrayBoundsChecks = 2, DivideByZeroChecks = 3 }
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = true)]
    internal sealed class Il2CppSetOptionAttribute : Attribute { public Option Option; public object Value; public Il2CppSetOptionAttribute(Option o, object v) { Option = o; Value = v; } }
}

namespace NLS
{
    using Unity.IL2CPP.CompilerServices;

    public struct FlowParams
    {
        public bool Pull; public float PX, PZ, PullR, PullF;
        public float Cool, Yield, Fluid, WaterCool;      // multipliers: air cooling, stiffness, speed, sea cooling
        public float Cone;                                 // how eagerly spatter builds a summit round the vent (0 none, 1 normal, 2 steep)
        public float Rain, Spray, LifeMul, SoilMul, PoolMul;
        public bool FoamRafts;
        public static FlowParams Default => new() { PullR = 16, PullF = .55f, Cool = 1, Yield = 1, Fluid = 1, WaterCool = 1, Cone = 1, Spray = 1, LifeMul = 1, SoilMul = 1, PoolMul = 1, FoamRafts = true };
    }
    public enum HapK : byte { NewLand, Steam, Burn, Slide, Glass, RaftBorn, RaftLand, PoolNew }
    public struct Hap { public HapK K; public float X, Y, Z, A; public int I; }
    public enum SpotK : byte { Vent, Seamount, Elder, Harbour, Shoal, LittleOne }
    public struct Spot { public SpotK K; public float X, Y, Z, R; }

    [Il2CppSetOption(Option.NullChecks, false), Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    public sealed partial class Field
    {
        public const float ESet = .24f;                       // colder than this and it is rock
        const int NN = N * N, T = 32, TS = 8;                 // T x T patches of TS cells for merged events and hot lookups
        public readonly byte[] Kind = new byte[NN];           // recipe the lava in a cell was cooked with
        public readonly bool[] Seen = new bool[NN];           // has been land before
        public readonly bool[] Open = new bool[NN];           // water joined to the open sea
        public readonly float[] Fill = new float[NN];         // water level each spot would fill to (rim of its hollow, or the sea)
        public readonly float[] ShoreD = new float[128 * 128];// units to the open sea on land (+), to land at sea (-)
        public readonly List<Spot> Spots = new(); public readonly List<Hap> Haps = new(64);
        public readonly Shape Shape = new();
        public long NewCells; public int HotCells; public float LavaVol, Moving; public double Added, Drained;
        public float Area, Peak, PeakX, PeakZ, Green, OldArea; public int ActNo = 1, FloodPass;

        readonly int[] _act = new int[NN]; int _n; readonly bool[] _in = new bool[NN];
        readonly float[] _dL = new float[NN], _dQ = new float[NN], _rough = new float[NN];
        readonly int[] _hotT = new int[T * T], _hotT2 = new int[T * T];
        List<Vent> _vents; readonly bool[] _crater = new bool[NN]; readonly List<int> _craterCells = new();
        bool _runny; FlowParams _pull; int _tick; float _deep = 1, _seaCool = 1;                           // _deep = how much the sea stiffens lava (the last act is all under water)
        static readonly int[] OX = { 1, -1, 0, 0, 1, -1, 1, -1 }, OZ = { 0, 0, 1, -1, 1, -1, -1, 1 }, OI = { 1, -1, N, -N, N + 1, -N - 1, -N + 1, N - 1 };
        static readonly float[] Stiff = new float[65]; static Field() { for (int i = 0; i < 65; i++) Stiff[i] = 26f * MathF.Exp(-3.3f * (1 - (i + .5f) / 64)); }     // how freely lava runs by heat
        const float Q2 = .70710678f;
        // recipe tables: Plain, Runny, Thick, Foam, Glass
        static readonly float[] KY = { .026f, .005f, .34f, .050f, .020f }, KF = { 1f, 3.2f, .16f, .9f, 1.2f }, KC = { 1f, .55f, .8f, 1.1f, 1.1f }, KS = { 1f, .95f, 1.9f, .9f, 1.5f }, KP = { 1f, .62f, 1.45f, .8f, .9f };   // yield, speed, cooling, how high it stacks at the sea, how high a summit it builds

        public Field() { Array.Fill(H, -4f); Clean(); }

        // ---------------------------------------------------------------- small questions
        public void Clean() { DX0 = DZ0 = N; DX1 = DZ1 = -1; }
        public void Touch(int x0, int z0, int x1, int z1) { if (x0 < DX0) DX0 = Math.Max(0, x0); if (z0 < DZ0) DZ0 = Math.Max(0, z0); if (x1 > DX1) DX1 = Math.Min(N - 1, x1); if (z1 > DZ1) DZ1 = Math.Min(N - 1, z1); Version++; }
        static float Bil(float[] a, float x, float z)
        {
            float u = (x + Half) / Cell - .5f, v = (z + Half) / Cell - .5f; u = u < 0 ? 0 : u > N - 1.001f ? N - 1.001f : u; v = v < 0 ? 0 : v > N - 1.001f ? N - 1.001f : v;
            int i = (int)u, j = (int)v; u -= i; v -= j; int c = j * N + i;
            return (a[c] * (1 - u) + a[c + 1] * u) * (1 - v) + (a[c + N] * (1 - u) + a[c + N + 1] * u) * v;
        }
        public float Ground(float x, float z) => Bil(H, x, z);
        public float Top(float x, float z) => Bil(H, x, z) + Bil(L, x, z);
        void Grad(float x, float z, out float gx, out float gz) { gx = (Bil(H, x + .5f, z) - Bil(H, x - .5f, z)); gz = (Bil(H, x, z + .5f) - Bil(H, x, z - .5f)); }
        /// <summary>0 level, 0.5 = 45 degrees, 1 = wall.</summary>
        public float Slope(float x, float z) { Grad(x, z, out var a, out var b); float g = MathF.Sqrt(a * a + b * b); return g / (1 + g); }
        public void Normal(float x, float z, out float nx, out float ny, out float nz) { Grad(x, z, out var a, out var b); float k = 1 / MathF.Sqrt(a * a + b * b + 1); nx = -a * k; ny = k; nz = -b * k; }
        public void Downhill(float x, float z, out float dx, out float dz) { Grad(x, z, out var a, out var b); float g = MathF.Sqrt(a * a + b * b); if (g < 1e-5f) { dx = 1; dz = 0; } else { dx = -a / g; dz = -b / g; } }
        internal float Slope1(int c) { float a = H[c + 1] - H[c - 1], b = H[c + N] - H[c - N]; return MathF.Sqrt(a * a + b * b); } // per unit, since 2 cells = 1 unit
        public float HotNear(float x, float z, float r)
        {
            int cx = CX(x), cz = CX(z), t0x = Math.Max(0, CX(x - r) / TS), t1x = CX(x + r) / TS, t0z = Math.Max(0, CX(z - r) / TS), t1z = CX(z + r) / TS; float best = r * r;
            for (int tz = t0z; tz <= t1z; tz++) for (int tx = t0x; tx <= t1x; tx++)
                {
                    if (_hotT2[tz * T + tx] == 0) continue;
                    float ex = Math.Max(0, Math.Max(tx * TS - cx, cx - tx * TS - TS + 1)) * Cell, ez = Math.Max(0, Math.Max(tz * TS - cz, cz - tz * TS - TS + 1)) * Cell; if (ex * ex + ez * ez >= best) continue;
                    for (int j = tz * TS; j < tz * TS + TS; j++) for (int i = tx * TS; i < tx * TS + TS; i++) if (L[j * N + i] > .02f && E[j * N + i] > .3f) { float a = WX(i) - x, b = WX(j) - z, d = a * a + b * b; if (d < best) best = d; }
                }
            return MathF.Sqrt(best);
        }

        // ---------------------------------------------------------------- putting things in
        void Wake(int c) { if (!_in[c]) { _in[c] = true; _act[_n++] = c; } }
        public void AddLava(float x, float z, float volume, float radius, float heat, Recipe r = Recipe.Plain)
        {
            if (!(volume > 0) || !float.IsFinite(volume) || !float.IsFinite(x) || !float.IsFinite(z)) return; heat = heat < .3f ? .3f : heat > 1 ? 1 : heat; radius = MathF.Max(radius, .7f);
            if (_pull.PullF > 0 && _pull.Pull && _crater[At(CX(x), CX(z))]) { float dx = _pull.PX - x, dz = _pull.PZ - z, d = MathF.Sqrt(dx * dx + dz * dz), k = MathF.Min(.9f, .5f + .4f * _pull.PullF) * radius * MathF.Min(1, d * .3f) / (d + .01f); x += dx * k; z += dz * k; }     // the fountain leans to the finger, so even a small eruption goes that way
            int x0 = Math.Max(3, CX(x - radius)), x1 = Math.Min(N - 4, CX(x + radius)), z0 = Math.Max(3, CX(z - radius)), z1 = Math.Min(N - 4, CX(z + radius)); if (x1 < x0 || z1 < z0) return;
            float sum = 0, ir = 1 / (radius * radius);
            for (int p = 0; p < 2; p++)
            {
                float k = p == 0 ? 0 : volume / (sum * Cell * Cell);
                for (int j = z0; j <= z1; j++) for (int i = x0; i <= x1; i++)
                    {
                        float a = WX(i) - x, b = WX(j) - z, w = 1 - (a * a + b * b) * ir; if (w <= 0) continue;
                        if (p == 0) { sum += w; continue; }
                        int c = j * N + i; float m = w * k, l = L[c]; if (l < 1e-6f) { l = 0; E[c] = 0; }
                        E[c] = (E[c] * l + heat * m) / (l + m); L[c] = l + m; if (m > l * .5f) Kind[c] = (byte)r; Wake(c); _runny = r == Recipe.Runny;
                    }
                if (p == 0 && sum <= 0) { int c = At(Math.Clamp(CX(x), 3, N - 4), Math.Clamp(CX(z), 3, N - 4)); float m = volume / (Cell * Cell); E[c] = (E[c] * L[c] + heat * m) / (L[c] + m); L[c] += m; Kind[c] = (byte)r; Wake(c); break; }
            }
            Added += volume; Touch(x0, z0, x1, z1);
        }
        public void AddFill(float x, float z, float volume, float radius, Mat m)
        {
            if (!(volume > 0) || !float.IsFinite(volume)) return; radius = MathF.Max(radius, .5f);
            int x0 = Math.Max(3, CX(x - radius)), x1 = Math.Min(N - 4, CX(x + radius)), z0 = Math.Max(3, CX(z - radius)), z1 = Math.Min(N - 4, CX(z + radius)); if (x1 < x0 || z1 < z0) return; float sum = 0;
            for (int p = 0; p < 2; p++) for (int j = z0; j <= z1; j++) for (int i = x0; i <= x1; i++)
                    {
                        float a = WX(i) - x, b = WX(j) - z, w = 1 - (a * a + b * b) / (radius * radius); if (w <= 0) continue; if (p == 0) { sum += w; continue; }
                        int c = j * N + i; H[c] += w * volume / (sum * Cell * Cell); M[c] = m; Fresh[c] = MathF.Max(Fresh[c], .5f); FirstLand(c);
                    }
            _moved = true; if (sum > 0) Added += volume; Touch(x0, z0, x1, z1);
        }
        void Each(float x, float z, float r, Action<int, float> f) { int x0 = Math.Max(2, CX(x - r)), x1 = Math.Min(N - 3, CX(x + r)), z0 = Math.Max(2, CX(z - r)), z1 = Math.Min(N - 3, CX(z + r)); for (int j = z0; j <= z1; j++) for (int i = x0; i <= x1; i++) { float a = WX(i) - x, b = WX(j) - z, w = 1 - (a * a + b * b) / (r * r); if (w > 0) f(j * N + i, w); } Touch(x0, z0, x1, z1); }
        public void AddAsh(float x, float z, float radius, float amount) => Each(x, z, radius, (c, w) => { if (H[c] > SeaY) Ash[c] = MathF.Min(1, Ash[c] + amount * w * (.7f + .3f * _rough[c])); });
        public void Seed(float x, float z, float radius, float amount) => Each(x, z, MathF.Max(.6f, radius), (c, w) => { if (H[c] > SeaY + .1f && L[c] < .01f && E[c] < .15f) Life[c] = MathF.Max(Life[c], MathF.Min(.3f, Life[c] + amount * w)); });
        public void SetVents(List<Vent> v) { _vents = v; }

        // ---------------------------------------------------------------- one step
        public void Step(float dt, in FlowParams p, List<Raft> rafts = null)
        {
            _tick++; _pull = p; _seaCool = p.WaterCool * (ActNo == 5 ? .13f : 1); _deep = Math.Clamp(_seaCool, 0, 1);
            if ((_tick & 7) == 1) Craters();
            if (_n > 0) { int sub = p.Fluid > 1.3f || _runny ? 3 : 2; for (int i = 0; i < sub; i++) Flow(dt / sub, p); Cool(dt, p); }
            Lake(dt);
            Roll(dt, p); FloodTick(1700);
            if (rafts != null) RaftTick(dt, p, rafts);
            NLS.Life.Tick(this, dt, p, _tick);
            if ((_tick & 7) == 0) { FlushHaps(); Array.Copy(_hotT, _hotT2, _hotT.Length); }
        }

        // Bingham film flow. Each hot cell pushes lava down its own surface slope (plus the pull), if it is thick enough to beat its yield stress.
        void Flow(float dt, in FlowParams p)
        {
            float[] h = H, l = L, e = E, dL = _dL, dQ = _dQ, ro = _rough; int n = _n; bool pull = p.Pull && p.PullF > 0; float R = MathF.Max(2, p.PullR), moved = 0;
            Span<float> s = stackalloc float[8];
            for (int a = 0; a < n; a++)
            {
                int c = _act[a]; float lc = l[c], ec = e[c]; if (lc < .002f || ec <= ESet) continue; int x = c & (N - 1), z = c >> 8; if (x < 3 || z < 3 || x > N - 4 || z > N - 4) continue;
                float hot = (ec - ESet) * (1 / (1 - ESet)), cold = 1 - hot, sc = h[c] + lc, fx = 0, fz = 0, ux = 0, uz = 0; int k = Kind[c];
                if (pull)
                {
                    float px = p.PX - WX(x), pz = p.PZ - WX(z), d = MathF.Sqrt(px * px + pz * pz), f = p.PullF * .8f * MathF.Min(1, hot * 1.8f) * (d > R ? R / d : 1) / (d + 1.2f); // fades to nothing at the finger so it puddles there
                    fx = px * f; fz = pz * f; float bias = MathF.Min(.88f, .35f + p.PullF * .7f) * hot / (d + 1.2f); ux = px * bias; uz = pz * bias;
                }
                float s0 = (sc - h[c + 1] - l[c + 1]) * 2 + fx, s1 = (sc - h[c - 1] - l[c - 1]) * 2 - fx, s2 = (sc - h[c + N] - l[c + N]) * 2 + fz, s3 = (sc - h[c - N] - l[c - N]) * 2 - fz;
                const float D = 2 * Q2; float fp = (fx + fz) * Q2, fm = (fx - fz) * Q2;
                float s4 = (sc - h[c + N + 1] - l[c + N + 1]) * D + fp, s5 = (sc - h[c - N - 1] - l[c - N - 1]) * D - fp, s6 = (sc - h[c - N + 1] - l[c - N + 1]) * D + fm, s7 = (sc - h[c + N - 1] - l[c + N - 1]) * D - fm;
                if (pull)
                {
                    // and it holds back on the sides that face away: this is what turns a round puddle into a tongue
                    float up = (ux + uz) * Q2, um = (ux - uz) * Q2; s0 *= 1 + ux; s1 *= 1 - ux; s2 *= 1 + uz; s3 *= 1 - uz; s4 *= 1 + up; s5 *= 1 - up; s6 *= 1 + um; s7 *= 1 - um;
                }
                float gx = s0 > s1 ? s0 : s1, gz = s2 > s3 ? s2 : s3; if (gx < 0) gx = 0; if (gz < 0) gz = 0; float da = s4 > s5 ? s4 : s5, db = s6 > s7 ? s6 : s7; if (da < 0) da = 0; if (db < 0) db = 0;
                float g = MathF.Sqrt(MathF.Max(gx * gx + gz * gz, da * da + db * db)); if (g < 1e-4f) continue;
                float y = KY[k] * p.Yield * (1 + 7 * cold * cold * cold);
                if (sc < SeaY + .1f) y += _deep * KS[k] * .42f * (h[c] < SeaY - .15f ? 1 : .25f);           // the sea chills the skin: it stacks up to the surface before it goes on
                y *= ro[c];
                if (_crater[c]) y *= .2f; else if (pull) { float al = (s0 > s1 ? s0 : -s1) * ux + (s2 > s3 ? s2 : -s3) * uz; y *= 1 - .75f * al / (g + .05f); }     // runs easier towards the finger, sticks on the way back
                float hc = y / g; if (lc <= hc) continue;
                float mob = KF[k] * p.Fluid * Stiff[(int)(hot * 63.99f)] * (lc * lc * lc - 1.5f * lc * lc * hc + .5f * hc * hc * hc), K = mob * dt * 4; if (K > .19f) K = .19f; // flux per slope, capped where explicit steps stay calm
                float wa = K * (1f / 3), wd = K * .11785f, sum = 0;                                   // nine point weights: no grid axis in the fronts
                s[0] = s0; s[1] = s1; s[2] = s2; s[3] = s3; s[4] = s4; s[5] = s5; s[6] = s6; s[7] = s7;
                for (int i = 0; i < 8; i++) { float q = s[i] > 0 ? s[i] * (i < 4 ? wa : wd) : 0; s[i] = q; sum += q; }
                float most = (lc - hc * .5f) * .7f; if (sum <= 1e-7f) continue; float sk = sum > most ? most / sum : 1;
                for (int i = 0; i < 8; i++)
                {
                    float q = s[i] * sk; if (q <= 0) continue; int t = c + OI[i]; dL[t] += q; dQ[t] += q * ec; if (!_in[t]) { _in[t] = true; _act[_n++] = t; Kind[t] = (byte)k; if (l[t] < 1e-5f) e[t] = 0; } else if (q > l[t]) Kind[t] = (byte)k;
                }
                sum *= sk; dL[c] -= sum; dQ[c] -= sum * ec; moved += sum;
            }
            for (int a = 0; a < _n; a++)
            {
                int c = _act[a]; float d = dL[c]; if (d == 0) continue; float o = l[c], m = o + d; if (m > 1e-7f) { float q = (o * e[c] + dQ[c]) / m; e[c] = q < 0 ? 0 : q > 1 ? 1 : q; } l[c] = m < 0 ? 0 : m; dL[c] = 0; dQ[c] = 0;
            }
            Moving += (Math.Min(1, moved * .25f) - Moving) * .05f;
        }

        void Cool(float dt, in FlowParams p)
        {
            Array.Clear(_hotT, 0, _hotT.Length); int w = 0, x0 = N, x1 = -1, z0 = N, z1 = -1, hot = 0; double vol = 0; float sea = SeaY;
            for (int a = 0; a < _n; a++)
            {
                int c = _act[a]; float l = L[c], h = H[c]; int x = c & (N - 1), z = c >> 8; if (x < x0) x0 = x; if (x > x1) x1 = x; if (z < z0) z0 = z; if (z > z1) z1 = z;
                if (l <= 0) { _in[c] = false; continue; }
                float e = E[c]; int t = (z / TS) * T + x / TS, k = Kind[c];
                if (l > .015f)
                {
                    if (Life[c] > .01f) { if (h > sea) Report(HapK.Burn, t, x, z, Life[c]); Ash[c] = MathF.Min(1, Ash[c] + Life[c] * .7f); Life[c] = 0; }
                    if (Pool[c] > .01f) { Report(HapK.Steam, t, x, z, 1); Pool[c] = 0; e -= .02f; }
                    Fresh[c] = 1; Wet[c] = 0;
                }
                float rate = .050f * p.Cool * KC[k] * (.28f + 1.5f * e * e * e * e) / (.10f + l);
                float sub = sea - h; if (sub > 0 && _deep > 0 && !_crater[c])
                {
                    float f = sub / (l + .02f); if (f > 1) f = 1; rate += (k == 4 ? 3f : .75f) * f * _seaCool / (.35f + l);
                    if (e > .3f && Open[c]) Report(HapK.Steam, t, x, z, ActNo == 5 ? dt * .2f : dt * 2);
                }
                else if (sub > 0) rate *= 1.2f;
                e -= rate * dt; if (_crater[c]) { if (e < .55f) e = .55f; }
                else if (e <= ESet || l < .006f)
                {
                    if (e < .02f) e = .02f; float s = l < .02f ? l : MathF.Min(l, dt * (.25f + l * 2.5f)); if (k == 4 && sub > 0) s = l; l -= s; H[c] = h += s; L[c] = l; Fresh[c] = 1; _moved = true;
                    var mat = k == 4 && sub > -.5f ? Mat.Glass : k == 3 ? Mat.Pumice : Mat.Basalt; bool fresh = mat != M[c]; M[c] = mat; if (mat == Mat.Glass && fresh) Report(HapK.Glass, t, x, z, 1); FirstLand(c);
                    if (e < ESet - .02f) e = ESet - .02f;                                          // sets with its glow, which then fades in Roll
                    if (l <= 0) { L[c] = 0; E[c] = e; _in[c] = false; continue; }
                }
                E[c] = e; vol += l; if (e > .3f) { hot++; _hotT[t]++; }
                _act[w++] = c;
            }
            _n = w; if ((_tick & 31) == 0 && w > 400) { w = 0; for (int z = z0; z <= z1; z++) for (int c = z * N + x0, e = z * N + x1; c <= e; c++) if (_in[c]) _act[w++] = c; _n = w; }      // back in memory order now and then: the cache likes it
            HotCells = hot; LavaVol = (float)(vol * Cell * Cell); if (x1 >= 0) Touch(x0 - 1, z0 - 1, x1 + 1, z1 + 1);
        }
        void FirstLand(int c) { if (Seen[c] || H[c] <= SeaY + .02f) return; Seen[c] = true; NewCells++; int x = c & (N - 1), z = c >> 8; Report(HapK.NewLand, (z / TS) * T + x / TS, x, z, 1); }

        // Craters: under each open vent the ground is a bowl a little lower than its rim, holding a small lake that never sets and drains when the eruption stops.
        void Craters()
        {
            foreach (int c in _craterCells) _crater[c] = false; _craterCells.Clear(); if (_vents == null) return;
            foreach (var v in _vents)
            {
                if (!v.Open && v.Flow <= 0) continue; float rise = MathF.Max(0, Ground(v.X, v.Z) - (SeaY - 1.5f)), r = MathF.Min(2.4f, .75f + .11f * rise) * (v.Kind == 0 ? 1 : .8f), dep = MathF.Min(1.3f, .18f + .11f * rise);
                float rim = 0, rmin = 1e9f; for (int i = 0; i < 12; i++) { float q = Ground(v.X + MathF.Cos(i * .5236f) * (r + .45f), v.Z + MathF.Sin(i * .5236f) * (r + .45f)); rim += q / 12; if (q < rmin) rmin = q; }
                rim = rim * .4f + rmin * .6f; int x0 = Math.Max(3, CX(v.X - r)), x1 = Math.Min(N - 4, CX(v.X + r)), z0 = Math.Max(3, CX(v.Z - r)), z1 = Math.Min(N - 4, CX(v.Z + r));
                for (int j = z0; j <= z1; j++) for (int i = x0; i <= x1; i++)
                    {
                        float a = WX(i) - v.X, b = WX(j) - v.Z, w = 1 - (a * a + b * b) / (r * r); if (w <= 0) continue; int c = j * N + i; _crater[c] = true; _craterCells.Add(c); float want = rim - dep * MathF.Min(1, w * 1.8f), d = want - H[c];
                        if (d > 0) { float m = MathF.Min(MathF.Max(0, L[c] - .1f), d * .3f); L[c] -= m; H[c] += m; FirstLand(c); }        // the floor climbs with the rim, out of the lake's own lava
                        else if (d < -.02f) { float m = -d * .25f; H[c] -= m; L[c] += m; if (E[c] < .6f) E[c] = .6f; Wake(c); }   // old floor melts back
                        if (L[c] < .1f) { Drained -= (.1f - L[c]) * Cell * Cell; L[c] = .1f; if (E[c] < .7f) E[c] = .7f; Wake(c); }  // the throat never goes quite dark
                    }
                if (v.Flow > 0 && _pull.Cone > 0)
                {
                    // spatter: lava on the shoulders sets early while it erupts, so the island gets a real summit instead of a pancake
                    float peak = SeaY + (.35f + .24f * MathF.Sqrt(Area)) * (.6f + .4f * _pull.Cone) * (v.Kind == 0 ? 1 : .6f), ro = r + 1 + (peak - SeaY) * 1.6f; if (ActNo == 5) { peak = v.Y + 1.5f; ro = r + 6; }
                    int a0 = Math.Max(3, CX(v.X - ro)), a1 = Math.Min(N - 4, CX(v.X + ro)), b0 = Math.Max(3, CX(v.Z - ro)), b1 = Math.Min(N - 4, CX(v.Z + ro));
                    for (int j = b0; j <= b1; j++) for (int i = a0; i <= a1; i++) { int c = j * N + i; if (_crater[c] || L[c] < .05f) continue; float a = WX(i) - v.X, b = WX(j) - v.Z, want = SeaY + (peak - SeaY) * (ActNo == 5 ? 1 : KP[Kind[c]]) - (MathF.Sqrt(a * a + b * b) - r) * .62f * (.8f + .2f * _rough[c]), d = want - H[c]; if (d <= 0) continue; float m = MathF.Min(L[c] * .10f, d * .2f); L[c] -= m; H[c] += m; M[c] = Mat.Basalt; _moved = true; FirstLand(c); }
                }
                v.Y = Top(v.X, v.Z); if (x1 >= x0) Touch(x0, z0, x1, z1);
            }
        }
        void Lake(float dt)
        {
            if (_craterCells.Count == 0) return; bool on = false; foreach (var v in _vents) if (v.Flow > 0) on = true; if (on) return;
            foreach (int c in _craterCells) { float l = L[c]; if (l > .12f) { float m = MathF.Min(l - .12f, (l - .10f) * .35f * dt); L[c] = l - m; Drained += m * Cell * Cell; } }
        }

        // ---------------------------------------------------------------- slow work, 32 rows a tick
        double _area, _old, _green; float _peak; int _px, _pz;
        void Roll(float dt, in FlowParams p)
        {
            int ph = _tick & 7; float d8 = dt * 8, fade = d8 / 110f, eF = MathF.Exp(-d8 / 9f), aF = d8 * .004f, sea = SeaY; int lo = N, hi = -1, zlo = N, zhi = -1; bool diag = (_tick & 8) != 0;
            if (ph == 0) { _area = _old = _green = 0; _peak = -1e9f; }
            for (int z = ph; z < N; z += 8)
            {
                if (z < 2 || z > N - 3) continue; int r = z * N;
                for (int x = 2; x < N - 2; x++)
                {
                    int c = r + x; float h = H[c]; bool ch = false;
                    if (h > sea) { if (M[c] == Mat.Old) _old++; else { _area++; if (Life[c] > .2f) _green++; if (h > _peak) { _peak = h; _px = x; _pz = z; } } } else if (h > _peak) { _peak = h; _px = x; _pz = z; }
                    if (L[c] <= 0) { if (E[c] > 0) { float e = E[c] * (h < sea ? eF * eF : eF); E[c] = e < .012f ? 0 : e; ch = true; } if (Fresh[c] > 0) { Fresh[c] = MathF.Max(0, Fresh[c] - fade); ch = true; } }
                    if (Ash[c] > 0) { Ash[c] = MathF.Max(0, Ash[c] - aF * (.4f + Wet[c])); ch = true; }
                    if (dt > .001f && M[c] != Mat.Old && !_crater[c]) ch |= Settle(c, x, z, h, sea, diag, d8);
                    if (Pool[c] > 0 || Fill[c] > h + .1f) ch |= PoolCell(c, h, d8 * p.PoolMul);
                    if (ch) { if (x < lo) lo = x; if (x > hi) hi = x; if (z < zlo) zlo = z; if (z > zhi) zhi = z; }
                }
            }
            if (hi >= 0) Touch(lo, zlo, hi + 1, zhi + 1);
            if (ph == 7) { Area = (float)_area * .25f; OldArea = (float)_old * .25f; Green = _area > 0 ? (float)(_green / _area) : 0; Peak = _peak; PeakX = WX(_px); PeakZ = WX(_pz); }
        }
        // Loose ground slides (gently, never a hole or a spike) and waves turn low gentle shores into black sand.
        bool Settle(int c, int x, int z, float h, float sea, bool diag, float d8)
        {
            int k = c; float low = h - .01f, low2 = low; int o = diag ? 4 : 0; for (int i = o; i < o + 4; i++) { int t = c + OI[i]; float q = H[t] + .12f * _rough[t]; if (q < low + .05f && H[t] < h && (k == c || q < low2)) { low2 = q; k = t; } }     // a little chance in the way down, or scree falls in straight lines
            low = H[k];
            bool ch = false; float drop = h - low, lim = (M[c] == Mat.Sand && h > sea - .45f ? .13f : h < sea + .25f ? .60f : 1.5f) * (diag ? 1.4142f : 1) * (.8f + .2f * MathF.Min(1.6f, _rough[c]));
            if (drop > lim) { float m = (drop - lim) * .22f; H[c] -= m; H[k] += m; if (M[k] != M[c] && m > .02f) M[k] = M[c]; if (m > .05f) Report(HapK.Slide, (z / TS) * T + x / TS, x, z, m * Cell * Cell); FirstLand(k); _moved = true; return true; }
            if (h > sea - .5f && h < sea + 1.1f && L[c] <= 0 && E[c] < .1f && Fresh[c] < .75f && M[c] != Mat.Sand && M[c] != Mat.Glass && ((x + z + _tick / 8) & 3) == 0 && NearSea(x, z))
            {
                // sand gathers where the coast bends in or lies low; headlands and lava walls stay rock
                int ld = 0, wall = 0; for (int i = 0; i < 8; i++) { int t = c + OI[i] * (i < 4 ? 7 : 5); if (t < 0 || t >= NN) continue; if (H[t] > sea) ld++; if (H[t] > sea + 1.5f) wall++; }
                if (ld + 3.4f * (NLS.Life.Patch[c] - .5f) - wall * .3f > 3.8f && ld < 8) { M[c] = Mat.Sand; ch = true; }
            }
            else if (M[c] == Mat.Sand && h < sea + .14f && h > sea - .42f && L[c] <= 0 && (((x ^ z) + _tick / 8) & 3) == 0 && NearSea(x, z))
            {
                int ld = 0, by = 0; for (int i = 0; i < 8; i++) { if (H[c + OI[i]] > sea + .05f) by++; int t = c + OI[i] * (i < 4 ? 6 : 4); if (t >= 0 && t < NN && H[t] > sea) ld++; }
                if (by >= 2 && ld >= 3) { float m = .035f * d8 * (h > sea ? .5f : 1); H[c] += m; Added += m * Cell * Cell; if (h > sea - .05f) Fresh[c] = 0; FirstLand(c); ch = _moved = true; }      // the swell carries sand up into the quiet corners until the beach has filled its shelf
            }
            return ch;
        }
        bool NearSea(int x, int z) => MathF.Abs(ShoreD[(z >> 1) * 128 + (x >> 1)]) < 2.2f;
        bool PoolCell(int c, float h, float d)
        {
            float want = L[c] > .01f || Open[c] || _crater[c] ? 0 : MathF.Max(0, MathF.Min(2.5f, Fill[c] - h)), o = Pool[c]; if (want < .06f) want = 0; if (want > 0) { int k = 0; for (int i = 0; i < 8; i++) if (Fill[c + OI[i]] > H[c + OI[i]] + .05f && !Open[c + OI[i]]) k++; if (k < 5) want = 0; } if (want == o) return false; float v = want > o ? MathF.Min(want, o + d * .035f) : MathF.Max(want, o - d * .5f);
            if (o < .1f && v >= .1f) Report(HapK.PoolNew, ((c >> 8) / TS) * T + (c & 255) / TS, c & 255, c >> 8, 1); Pool[c] = v; return true;
        }

        // ---------------------------------------------------------------- which water is sea and which hollow holds a pool: a priority flood with height buckets, a slice per tick
        const int NB = 1400; const float BH = .05f; readonly int[] _head = new int[NB], _next = new int[NN]; readonly float[] _lev = new float[NN]; readonly bool[] _op = new bool[NN], _vis = new bool[NN]; int _b = -1; bool _moved = true;   // _moved: some ground changed since the last flood began
        void Push(int c, float lev, bool open) { _vis[c] = true; _lev[c] = lev; _op[c] = open; int b = open ? 0 : 1 + (int)((lev - SeaY) / BH); b = b < _b ? _b : b >= NB ? NB - 1 : b; _next[c] = _head[b]; _head[b] = c; }   // all of the open sea goes first
        void FloodTick(int budget)
        {
            if (_b < 0) { if (!_moved) return; _moved = false; Array.Fill(_head, -1); Array.Clear(_vis, 0, NN); _b = 0; for (int i = 0; i < N; i++) { Edge(i); Edge(i + NN - N); Edge(i * N); Edge(i * N + N - 1); } }
            while (budget > 0)
            {
                while (_b < NB && _head[_b] < 0) _b++; if (_b >= NB) { FloodDone(); return; }
                int c = _head[_b]; _head[_b] = _next[c]; budget--; float lev = _lev[c]; bool op = _op[c]; int x = c & 255, z = c >> 8;
                if (x > 0) Go(c - 1, lev, op); if (x < N - 1) Go(c + 1, lev, op); if (z > 0) Go(c - N, lev, op); if (z < N - 1) Go(c + N, lev, op);
            }
        }
        void Edge(int c) { if (!_vis[c]) Push(c, MathF.Max(SeaY, H[c]), H[c] + L[c] < SeaY); }
        void Go(int t, float lev, bool op) { if (_vis[t]) return; float h = H[t] + L[t]; Push(t, h > lev ? h : lev, op && h < SeaY); }
        void FloodDone()
        {
            _b = -1; FloodPass++; Array.Copy(_lev, Fill, NN); Array.Copy(_op, Open, NN);
            var d = ShoreD; const float D1 = 1, D2 = 1.4142f; for (int z = 0; z < 128; z++) for (int x = 0; x < 128; x++) d[z * 128 + x] = 0;
            for (int s = 0; s < 2; s++)                                                                   // two chamfer passes for land, two for the sea, on half resolution
            {
                bool sea = s == 1; var q = _sd; for (int i = 0; i < q.Length; i++) q[i] = Open[((i >> 7) * 2) * N + (i & 127) * 2] == sea ? 999 : 0;
                for (int z = 1; z < 127; z++) for (int x = 1; x < 127; x++) { int c = z * 128 + x; q[c] = MathF.Min(MathF.Min(q[c], MathF.Min(q[c - 1], q[c - 128]) + D1), MathF.Min(q[c - 129], q[c - 127]) + D2); }
                for (int z = 126; z > 0; z--) for (int x = 126; x > 0; x--) { int c = z * 128 + x; q[c] = MathF.Min(MathF.Min(q[c], MathF.Min(q[c + 1], q[c + 128]) + D1), MathF.Min(q[c + 129], q[c + 127]) + D2); }
                for (int i = 0; i < q.Length; i++) if (q[i] > 0) d[i] = sea ? -q[i] : q[i];
            }
        }
        readonly float[] _sd = new float[128 * 128];

        // ---------------------------------------------------------------- floating pumice
        void RaftTick(float dt, in FlowParams p, List<Raft> rafts)
        {
            const float Th = .7f, Puff = 1.6f;                                                             // foam is mostly air: a little lava makes a lot of raft
            if (p.FoamRafts && (_tick & 3) == 0) for (int a = 0; a < _n; a++)
                {
                    int c = _act[a]; if (Kind[c] != 3 || L[c] < .05f || !Open[c] || H[c] > SeaY - .5f || E[c] < .26f) continue; float x = WX(c & 255), z = WX(c >> 8), v = L[c] * Cell * Cell * Puff; Raft b = null; float bd = 1e9f;
                    foreach (var q in rafts) { float d = (q.X - x) * (q.X - x) + (q.Z - z) * (q.Z - z); if (d < bd && q.Age < 5 && q.R < 3.2f && d < (q.R + 1.4f) * (q.R + 1.4f)) { b = q; bd = d; } }
                    if (b == null) { if (rafts.Count > 60) continue; b = new Raft { X = x, Z = z, R = .1f, Heat = 1 }; rafts.Add(b); Haps.Add(new Hap { K = HapK.RaftBorn, X = x, Y = SeaY, Z = z, A = 1, I = rafts.Count - 1 }); }
                    b.R = MathF.Sqrt(b.R * b.R + v / (MathF.PI * Th)); Drained += L[c] * Cell * Cell; L[c] = 0;
                }
            for (int i = rafts.Count - 1; i >= 0; i--)
            {
                var b = rafts[i]; b.Age += dt; b.Heat = MathF.Max(0, b.Heat - dt * .07f); float ax = 0, az = 0, near = 0;
                if (p.Pull) { float dx = p.PX - b.X, dz = p.PZ - b.Z, d = MathF.Sqrt(dx * dx + dz * dz) + .01f; near = d; float f = MathF.Min(1, d / 3) * .9f; ax = dx / d * f; az = dz / d * f; } else { ax = .12f * MathF.Sin(b.Age * .1f + i); az = .12f * MathF.Cos(b.Age * .13f + i * 2); }
                foreach (var q in rafts) if (q != b) { float dx = b.X - q.X, dz = b.Z - q.Z, d = MathF.Sqrt(dx * dx + dz * dz) + .01f, o = b.R + q.R - d; if (o > 0) { ax += dx / d * o * 1.6f; az += dz / d * o * 1.6f; } }
                b.VX += (ax - b.VX * .6f) * dt; b.VZ += (az - b.VZ * .6f) * dt; b.X = Math.Clamp(b.X + b.VX * dt, -Half + 4, Half - 4); b.Z = Math.Clamp(b.Z + b.VZ * dt, -Half + 4, Half - 4);
                bool land = false; if (b.Age > 2.5f) for (int k = 0; k < 8 && !land; k++) { float u = k * .7854f; land = Ground(b.X + MathF.Cos(u) * (b.R + .2f), b.Z + MathF.Sin(u) * (b.R + .2f)) > SeaY - .15f; }
                float under = Ground(b.X, b.Z); if (!land && b.Age > 2.5f) land = under > SeaY - .9f || (p.Pull && near < 1.5f + b.R * .4f && b.Age > 6 && under > SeaY - 5) || b.Age > 240 && under > SeaY - 5;
                if (land) { Beach(b); rafts.RemoveAt(i); }
            }
        }
        void Beach(Raft b)
        {
            float r = b.R + .3f, v = 0, need = 0; int n = 0; Each(b.X, b.Z, r, (c, w) => { need += MathF.Max(0, SeaY + .3f - H[c]) * Cell * Cell; }); float can = MathF.PI * b.R * b.R * 1.6f + .5f; if (need > can) r = MathF.Max(.9f, r * MathF.Sqrt(can / need));    // over deep water the same raft makes a smaller patch
            Each(b.X, b.Z, r, (c, w) =>
            {
                float t = SeaY + .42f * MathF.Min(1, w * 2.2f) - .25f * (1 - MathF.Min(1, w * 3)) + .16f * (_rough[c] - 1), d = t - H[c]; if (d <= 0 || L[c] > .02f) return; v += d * Cell * Cell; H[c] = t; M[c] = Mat.Pumice; Fresh[c] = .8f; E[c] = MathF.Max(E[c], .2f * b.Heat); if (t > SeaY) n++; FirstLand(c);
            });
            Added += v; _moved = true; Haps.Add(new Hap { K = HapK.RaftLand, X = b.X, Y = SeaY + .4f, Z = b.Z, A = n * .25f });
        }

        // ---------------------------------------------------------------- merged reports
        readonly float[] _rA = new float[5 * T * T], _rX = new float[5 * T * T], _rZ = new float[5 * T * T]; readonly List<int> _rl = new(256); readonly bool[] _pn = new bool[T * T];
        void Report(HapK k, int tile, int x, int z, float a) { int kk = (int)k; if (kk > 4) { if (_pn[tile]) return; _pn[tile] = true; Haps.Add(new Hap { K = k, X = WX(x), Y = Fill[z * N + x], Z = WX(z), A = a }); return; } int i = kk * T * T + tile; if (_rA[i] == 0) _rl.Add(i); _rA[i] += a; _rX[i] += a * x; _rZ[i] += a * z; }
        void FlushHaps()
        {
            if ((_tick & 1023) == 0) Array.Clear(_pn, 0, _pn.Length); if (Haps.Count > 600) Haps.RemoveRange(0, Haps.Count - 600);      // nobody is reading: do not grow for ever
            foreach (int i in _rl) { float a = _rA[i], x = WX(0) + _rX[i] / a * Cell, z = WX(0) + _rZ[i] / a * Cell; Haps.Add(new Hap { K = (HapK)(i / (T * T)), X = x, Z = z, Y = MathF.Max(SeaY, Top(x, z)), A = a }); _rA[i] = _rX[i] = _rZ[i] = 0; }
            _rl.Clear();
        }

        // ---------------------------------------------------------------- noise
        static float Hash(int x, int z, int s) { uint h = (uint)(x * 374761393 + z * 668265263 + s * 982451653); h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16; return (h & 0xFFFFFF) / 16777216f; }
        internal static float Vn(float x, float z, int s) { int i = (int)MathF.Floor(x), j = (int)MathF.Floor(z); x -= i; z -= j; x = x * x * x * (x * (x * 6 - 15) + 10); z = z * z * z * (z * (z * 6 - 15) + 10); float a = Hash(i, j, s), b = Hash(i + 1, j, s), c = Hash(i, j + 1, s), d = Hash(i + 1, j + 1, s); return a + (b - a) * x + (c - a) * z + (a - b - c + d) * x * z; }
        internal static float Fbm(float x, float z, int s, int oct) { float a = .5f, r = 0, t = 0; for (int i = 0; i < oct; i++) { r += a * Vn(x, z, s + i * 17); t += a; a *= .5f; float nx = x * 1.62f - z * 1.18f + 3.1f; z = x * 1.18f + z * 1.62f - 1.7f; x = nx; } return r / t * 2 - 1; }   // -1..1, turned each octave so no axis shows
        internal static float Ridge(float x, float z, int s, int oct) { float a = .5f, r = 0, t = 0; for (int i = 0; i < oct; i++) { float v = 1 - MathF.Abs(Vn(x, z, s + i * 31) * 2 - 1); r += a * v * v; t += a; a *= .5f; float nx = x * 1.62f - z * 1.18f; z = x * 1.18f + z * 1.62f + 5; x = nx; } return r / t; }
        static float Sm(float a, float b, float x) { x = (x - a) / (b - a); x = x < 0 ? 0 : x > 1 ? 1 : x; return x * x * (3 - 2 * x); }
        static float Hump(float x, float z, float cx, float cz, float r, float h) { float d = ((x - cx) * (x - cx) + (z - cz) * (z - cz)) / (r * r); return h * MathF.Exp(-d); }

        // ---------------------------------------------------------------- the sea floors
        public void Seabed(int act, int seed)
        {
            ActNo = act; SeaY = 0; Spots.Clear(); Haps.Clear(); NewCells = 0; Added = Drained = 0; _n = 0; _b = -1; FloodPass = 0; Area = Green = OldArea = LavaVol = Moving = 0; HotCells = 0; _tick = 0; _rl.Clear(); _craterCells.Clear(); _vents = null; _pull = default; Shape.Reset();
            foreach (var a in new[] { L, E, Life, Wet, Fresh, Ash, Pool, Fill, _dL, _dQ, _rA, _rX, _rZ }) Array.Clear(a, 0, a.Length); Array.Clear(Kind, 0, NN); Array.Clear(Seen, 0, NN); Array.Clear(_in, 0, NN); Array.Clear(_crater, 0, NN); Array.Clear(_hotT, 0, T * T); Array.Clear(_hotT2, 0, T * T); Array.Fill(Open, true); Array.Fill(ShoreD, -99f);
            seed = seed * 7919 + act * 104729; var rn = new Random01((uint)seed | 1); for (int i = 0; i < 8; i++) rn.Next(); float an = rn.Range(0, 6.283f);
            var hx = new float[12]; var hz = new float[12]; var hr = new float[12]; var hh = new float[12]; int m = 0;
            void Add(float x, float z, float r, float h) { hx[m] = x; hz[m] = z; hr[m] = r; hh[m++] = h; }
            if (act <= 1) for (int i = 0; i < 6; i++) { float a = an + i * 1.047f + rn.Range(-.3f, .3f), d = i % 2 == 0 ? rn.Range(12, 17) : rn.Range(24, 34); Add(MathF.Cos(a) * d, MathF.Sin(a) * d, rn.Range(3, 5.5f), rn.Range(1.4f, 2.9f)); }
            else if (act == 2) for (int i = 0; i < 7; i++) { float a = an + i * .9f + rn.Range(-.3f, .3f), d = rn.Range(14, 27); Add(MathF.Cos(a) * d, MathF.Sin(a) * d, rn.Range(3.5f, 6.5f), rn.Range(2.6f, 5.4f)); }
            else if (act == 3)
            {
                float[] bx = { -25, 23, 29, -21 }, bz = { -20, -25, 19, 25 };
                for (int i = 0; i < 4; i++) { float x = bx[i] + rn.Range(-3, 3), z = bz[i] + rn.Range(-3, 3); Add(x, z, rn.Range(8, 10), i == 0 ? 7.6f : rn.Range(6.2f, 7.2f)); Add(x + rn.Range(-7, 7), z + rn.Range(-7, 7), 5, rn.Range(2, 3.6f)); Spots.Add(new Spot { K = SpotK.Seamount, X = x, Z = z, R = 9 }); }
                Add(rn.Range(-4, 4), rn.Range(-4, 4), 6, 4.4f);
            }
            for (int z = 0; z < N; z++) for (int x = 0; x < N; x++)
                {
                    int c = z * N + x; float wx = WX(x), wz = WX(z), d = MathF.Sqrt(wx * wx + wz * wz), h, fb0 = Fbm(wx * .12f, wz * .12f, seed + 8, 3), qx = wx + 5 * Fbm(wx * .05f, wz * .05f, seed + 5, 2), qz = wz + 5 * Fbm(wx * .05f + 9, wz * .05f, seed + 6, 2); M[c] = Mat.Old;     // warped coordinates so humps are never round
                    _rough[c] = Math.Clamp(MathF.Exp(1.5f * Fbm(wx * .24f, wz * .24f, seed + 77, 4) + .5f * (Hash(x, z, seed) - .5f)), .35f, 2.4f);
                    float fb = Fbm(wx * .045f, wz * .045f, seed, 5), rd = Ridge(qx * .06f, qz * .06f, seed + 40, 4), hum = 0; for (int i = 0; i < m; i++) hum = MathF.Max(hum, Hump(qx, qz, hx[i], hz[i], hr[i], hh[i]) + .25f * Hump(qx, qz, hx[i], hz[i], hr[i] * 2, hh[i]));
                    switch (act)
                    {
                        case 2:
                            {
                                float a = MathF.Atan2(wz, wx), rr = 36 + 10 * Fbm(MathF.Cos(a) * 1.5f, MathF.Sin(a) * 1.5f, seed + 3, 4) + 3 * fb0, gap = Sm(-.15f, .15f, Fbm(MathF.Cos(a) * 2.1f, MathF.Sin(a) * 2.1f, seed + 9, 2) + .12f), k = (d - rr) / (2.2f + 3.4f * Vn(wx * .11f, wz * .11f, seed + 4)); float reef = MathF.Exp(-k * k) * gap * (5.7f + .8f * fb);
                                h = -7 + 1.1f * fb + 1.5f * (rd - .4f) + MathF.Max(hum, reef) - Sm(44, 62, d) * 3; h = MathF.Max(h, -7.5f + 6.1f * MathF.Exp(-(qx * qx + qz * qz) / 46) + .4f * rd + .4f * fb - .3f); break;
                            }
                        case 3: h = -9 + 1.2f * fb + 2.4f * (rd - .4f) + hum - Sm(48, 63, d) * 3; break;
                        case 4:
                            {
                                float coast = 33 + 7 * Fbm(wx * .035f, 3, seed + 11, 3) + 2 * Fbm(wx * .14f, 7, seed + 12, 3), t = wz - coast, hx0 = 8, hz0 = coast + 2, hb = MathF.Sqrt((wx - hx0) * (wx - hx0) * .8f + (wz - hz0) * (wz - hz0) * 1.2f) + 2.6f * fb0;
                                float land = .35f + .10f * t + Sm(5, 24, t) * (2.2f + 3.6f * Ridge(qx * .045f, qz * .045f, seed + 14, 4)) + .35f * fb, sea = MathF.Max(-8 + 1.2f * fb + 2f * (rd - .4f), -.5f + t * .42f + .5f * fb); h = t > 0 ? land : MathF.Min(land, sea);
                                float town = 1 - Sm(8, 17, hb); if (t > -3 && h > 0) h += (.85f + .12f * fb - h) * town;                                     // level ground for the old town round its harbour
                                h = h + (MathF.Min(h, -2.4f + .3f * fb) - h) * (1 - Sm(5.2f, 7.4f, hb)); h = MathF.Max(h, -8.6f + 7.2f * MathF.Exp(-(qx * qx + (qz + 12) * (qz + 12)) / 40) + .4f * rd); 
                                if (h > .3f) { float g = .5f + .5f * Fbm(wx * .09f, wz * .09f, seed + 60, 4); Life[c] = Math.Clamp(.12f + g * .95f + Sm(3, 7, h) * .15f, .1f, 1) * (h < .7f ? .5f : 1) * (1 - .6f * town); Wet[c] = .5f; } break;
                            }
                        case 5:
                            {
                                float cl = 41 + 9 * Fbm(wz * .04f, 5, seed + 21, 3) + 3 * Ridge(wz * .11f, wx * .03f, seed + 22, 3), wall = Sm(cl - 2.5f, cl + 3.5f, wx) * 24 + Sm(cl + 4, cl + 14, wx) * 9;
                                h = -60 + 3.2f * fb + 7 * (rd - .35f) + wall + (wall > 1 ? 2.5f * Ridge(qx * .16f, qz * .16f, seed + 23, 3) : 0); h = MathF.Max(h, -61 + 18 * MathF.Exp(-(qx * qx + qz * qz) / 420) + 1.8f * rd + fb); break;
                            }
                        case 6:
                            {
                                float me = MathF.Sqrt((qx + 40) * (qx + 40) + (qz - 14) * (qz - 14)), cone = 11 * MathF.Exp(-me * me / 190) - 4 + 2.6f * fb0 * Sm(4, 9, me) + 1.4f * Ridge(MathF.Atan2(qz - 14, qx + 40) * 2.2f, me * .03f, seed + 9, 2) * Sm(3, 10, me); h = MathF.Max(-5 + 1.1f * fb + 1.3f * (rd - .4f), cone); h = MathF.Max(h, -5.2f + 4.2f * MathF.Exp(-(qx * qx + qz * qz) / 26) + .3f * fb);
                                if (h > .15f) { M[c] = h < .6f ? Mat.Sand : Mat.Basalt; Life[c] = h < .6f ? .05f : Math.Clamp(.55f + .5f * Fbm(wx * .1f, wz * .1f, seed + 60, 4), .1f, 1); Wet[c] = .6f; } break;
                            }
                        default: h = -3.7f + .75f * fb + 1.3f * (rd - .4f) + hum - Sm(40, 62, d) * 2.4f; h = MathF.Max(h, -4.3f + 2.75f * MathF.Exp(-(qx * qx + qz * qz) / 150) + .5f * MathF.Exp(-(qx * qx + qz * qz) / 20) + .5f * rd + .4f * fb); break;
                    }
                    H[c] = h; if (h > 0) Seen[c] = true;
                }
            int mid = At(N / 2, N / 2); void Vent(SpotK k, float x, float z, float y, float r)                                                                                         // set the summit exactly where the numbers want it
            {
                float d = y - Ground(x, z); Each(x, z, r, (c, w) => { H[c] += d * MathF.Min(1, w * 1.6f); if (H[c] > y + .05f && w > .3f) H[c] = y + .05f; }); Spots.Add(new Spot { K = k, X = x, Y = y, Z = z, R = r });
            }
            if (act == 3) for (int i = 0; i < 4; i++) { var s = Spots[0]; Spots.RemoveAt(0); Vent(SpotK.Seamount, s.X, s.Z, i == 0 ? -1.3f : -2.1f, 7); }
            else if (act == 4) { Vent(SpotK.Vent, 0, -12, -1.3f, 6); float hz0 = 0; for (float z = 20; z < 60; z += .5f) if (Ground(8, z) > .3f) { hz0 = z; break; } Spots.Add(new Spot { K = SpotK.Harbour, X = 8, Y = .85f, Z = hz0, R = 7 }); }
            else if (act == 5) { Vent(SpotK.Vent, 0, 0, -42, 9); float ex = 30; for (; ex < 58; ex += .5f) if (Ground(ex, 6) > -46) break; Spots.Add(new Spot { K = SpotK.Elder, X = ex, Y = Ground(ex, 6), Z = 6, R = 10 }); }
            else if (act == 6) { Vent(SpotK.LittleOne, 0, 0, -.95f, 4); Spots.Add(new Spot { K = SpotK.Seamount, X = -40, Y = Ground(-40, 14), Z = 14, R = 14 }); }
            else Vent(SpotK.Vent, 0, 0, act == 2 ? -1.4f : -1.2f, 5);
            for (int i = 0; i < m && act <= 2; i++) if (hh[i] > (act == 2 ? 3.8f : 2)) Spots.Add(new Spot { K = SpotK.Shoal, X = hx[i], Y = Ground(hx[i], hz[i]), Z = hz[i], R = hr[i] });
            if (act != 5) for (int c = 0; c < NN; c++) if (H[c] < -.4f && H[c] > -3.4f) Life[c] = Math.Clamp(Fbm(WX(c & 255) * .16f, WX(c >> 8) * .16f, seed + 90, 3) * 1.6f - (H[c] < -2.6f ? .3f : 0), 0, .8f);           // old reefs
            _moved = true; FloodTick(int.MaxValue); _tick = 7; for (int i = 0; i < 8; i++) { _tick++; Roll(1 / 240f, FlowParams.Default); } _tick = 0; Array.Clear(_rA, 0, _rA.Length); _rl.Clear(); Haps.Clear(); Touch(0, 0, N - 1, N - 1);
        }

        /// <summary>The dormancy time-lapse: everything cools and sets, then forest closes over. a = 0..1 share of the whole sleep in this piece.</summary>
        public void Sleep(float a)
        {
            for (int i = 0; i < _n; i++) { int c = _act[i]; H[c] += L[c]; L[c] = 0; _in[c] = false; Fresh[c] = .6f; FirstLand(c); } _n = 0; HotCells = 0; LavaVol = 0; Array.Clear(_hotT, 0, _hotT.Length); float k = MathF.Exp(-a * 14);
            for (int c = 0; c < NN; c++) { E[c] *= k; Fresh[c] *= k; Ash[c] *= k; }
            var p = FlowParams.Default; p.LifeMul = 1; float dt = a * 1500 / 64; for (int i = 0; i < 64; i++) NLS.Life.Tick(this, dt, p, i); Touch(0, 0, N - 1, N - 1);
        }

        // ---------------------------------------------------------------- save
        public void Save(BinaryWriter w)
        {
            w.Write((byte)1); w.Write(ActNo); w.Write(SeaY); w.Write(NewCells); w.Write(Added); w.Write(Drained); var b = new byte[NN]; var h2 = new byte[NN * 2];
            for (int pass = 0; pass < 2; pass++) { int prev = 0; for (int c = 0; c < NN; c++) { int v = pass == 0 ? (int)MathF.Round(Math.Clamp(H[c], -65, 65) * 500) : (int)MathF.Round(Math.Clamp(L[c], 0, 60) * 500); int d = v - prev; prev = v; h2[c] = (byte)d; h2[c + NN] = (byte)(d >> 8); } w.Write(h2); }   // differences, low and high bytes apart: deflates to a fraction
            foreach (var (a, k) in Bytes()) { for (int c = 0; c < NN; c++) b[c] = (byte)Math.Clamp((int)MathF.Round(a[c] * k), 0, 255); w.Write(b); }
            for (int c = 0; c < NN; c++) b[c] = (byte)((int)M[c] | Kind[c] << 3 | (Seen[c] ? 64 : 0)); w.Write(b); for (int c = 0; c < NN; c++) b[c] = (byte)MathF.Min(255, _rough[c] * 100); w.Write(b);
            w.Write(Spots.Count); foreach (var s in Spots) { w.Write((byte)s.K); w.Write(s.X); w.Write(s.Y); w.Write(s.Z); w.Write(s.R); }
        }
        (float[], float)[] Bytes() => new[] { (E, 255f), (Life, 255f), (Wet, 255f), (Fresh, 255f), (Ash, 255f), (Pool, 100f) };
        public void Load(BinaryReader r)
        {
            if (r.ReadByte() != 1) throw new InvalidDataException("field version"); ActNo = r.ReadInt32(); SeaY = r.ReadSingle(); NewCells = r.ReadInt64(); Added = r.ReadDouble(); Drained = r.ReadDouble(); if (!float.IsFinite(SeaY)) throw new InvalidDataException("field sea"); byte[] Rd(int n) { var q = r.ReadBytes(n); if (q.Length != n) throw new EndOfStreamException(); return q; }
            for (int pass = 0; pass < 2; pass++) { var h2 = Rd(NN * 2); int v = 0; var a = pass == 0 ? H : L; for (int c = 0; c < NN; c++) { v += (short)(h2[c] | h2[c + NN] << 8); a[c] = v / 500f; } }
            foreach (var (a, k) in Bytes()) { var b = Rd(NN); for (int c = 0; c < NN; c++) a[c] = b[c] / k; }
            { var b = Rd(NN); for (int c = 0; c < NN; c++) { M[c] = (Mat)Math.Min(4, b[c] & 7); Kind[c] = (byte)Math.Min(4, b[c] >> 3 & 7); Seen[c] = (b[c] & 64) != 0; } b = Rd(NN); for (int c = 0; c < NN; c++) _rough[c] = Math.Clamp(b[c] / 100f, .3f, 2.6f); }
            Spots.Clear(); int ns = r.ReadInt32(); if (ns < 0 || ns > 64) throw new InvalidDataException("field spots"); for (int i = 0; i < ns; i++) Spots.Add(new Spot { K = (SpotK)r.ReadByte(), X = r.ReadSingle(), Y = r.ReadSingle(), Z = r.ReadSingle(), R = r.ReadSingle() });
            _n = 0; for (int c = 0; c < NN; c++) { _in[c] = false; if (L[c] > 0) { int x = c & 255, z = c >> 8; if (x < 3 || z < 3 || x > N - 4 || z > N - 4) L[c] = 0; else Wake(c); } }
            Array.Clear(_dL, 0, NN); Array.Clear(_dQ, 0, NN); Array.Clear(_crater, 0, NN); _craterCells.Clear(); _vents = null; Haps.Clear(); _rl.Clear(); Array.Clear(_rA, 0, _rA.Length); Array.Clear(_rX, 0, _rX.Length); Array.Clear(_rZ, 0, _rZ.Length); Shape.Reset(); _b = -1; _moved = true; FloodTick(int.MaxValue); _tick = 7; for (int i = 0; i < 8; i++) { _tick++; Roll(1e-4f, FlowParams.Default); } Touch(0, 0, N - 1, N - 1);
        }
    }
}
