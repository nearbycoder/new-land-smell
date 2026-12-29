// What grows: bare rock, soil, moss, grass, fern, forest; reef in the shallows. 8 rows of 256 a tick, so each cell is looked at about once a second.
using System;

namespace NLS
{
    using Unity.IL2CPP.CompilerServices;

    [Il2CppSetOption(Option.NullChecks, false), Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    public static class Life
    {
        const int N = Field.N;
        internal static readonly float[] Patch = new float[N * N], ReefP = new float[N * N];   // the same patches always, so growth comes in tongues and clearings, not as a wash
        static Life() { for (int z = 0; z < N; z++) for (int x = 0; x < N; x++) { Patch[z * N + x] = Field.Vn(x * .13f, z * .13f, 77) * .65f + Field.Vn(x * .31f + z * .17f, z * .31f - x * .17f, 78) * .35f; ReefP[z * N + x] = Field.Vn(x * .085f, z * .085f, 501) * 1.5f - .42f; } }
        public static void Tick(Field f, float dt, in FlowParams p, int tick)
        {
            float[] H = f.H, L = f.L, E = f.E, V = f.Life, W = f.Wet, A = f.Ash, P = f.Pool, F = f.Fresh, SD = f.ShoreD; float sea = f.SeaY, d = dt * 32; int lo = N, hi = -1, a = N, b = -1;
            float kUp = 1 - MathF.Exp(-d * .10f), kDn = 1 - MathF.Exp(-d * .03f);
            for (int z = tick & 31; z < N; z += 32)
            {
                if (z < 2 || z > N - 3) continue;
                for (int x = 2; x < N - 2; x++)
                {
                    int c = z * N + x; float h = H[c], v = V[c], v0 = v;
                    if (h <= sea)
                    {
                        W[c] = 1; float dep = sea - h; if (L[c] > 0 || E[c] > .06f) { if (v > 0) v = 0; }
                        else if (dep > .25f && dep < 4)
                        {
                            // reef: patchy, likes one to two units of clear water, creeps out from what is there
                            float cap = ReefP[c] * (1 - MathF.Abs(dep - 1.5f) / 2.6f); if (cap > .85f) cap = .85f; if (v < cap) v = MathF.Min(cap, v + d * p.LifeMul * (.0016f + .006f * MathF.Max(MathF.Max(V[c - 1], V[c + 1]), MathF.Max(V[c - N], V[c + N]))));
                        }
                        else if (dep >= 5 && v > 0) v = MathF.Max(0, v - d * .01f);
                    }
                    else
                    {
                        // water: spray by the shore, cloud on the heights, and whatever runs down from the wetter ground above
                        float sd = SD[(z >> 1) * 128 + (x >> 1)], want = h < sea + .3f ? 1 : .16f + .5f * p.Spray * MathF.Exp(-MathF.Max(0, sd) * .28f), up = (h - sea - 2.2f) * .16f; want += up < 0 ? 0 : up > .55f ? .55f : up; want += p.Rain * .8f;
                        float hx = H[c + 1] - H[c - 1], hz = H[c + N] - H[c - N], sl = MathF.Sqrt(hx * hx + hz * hz);
                        if (sl > .05f) { int u = c + (MathF.Abs(hx) > MathF.Abs(hz) ? (hx > 0 ? 1 : -1) : hz > 0 ? N : -N); if (f.M[u] != Mat.Glass) want = MathF.Max(want, W[u] * .975f); }
                        if (P[c] > .05f) want = 1; if (want > 1) want = 1; if (L[c] > .01f) want = 0; W[c] += (want - W[c]) * (want > W[c] ? kUp : kDn);
                        if (L[c] > .01f || E[c] > .10f || P[c] > .08f) { if (P[c] > .08f && v > .2f) v = MathF.Max(.2f, v - d * .02f); }
                        else
                        {
                            float n = MathF.Max(MathF.Max(V[c - 1], V[c + 1]), MathF.Max(V[c - N], V[c + N])), patch = Patch[c];
                            float cap = sl < .55f ? 1 : sl < 1.7f ? 1 - (sl - .55f) * .72f : .17f; if (h < sea + .3f) cap = MathF.Min(cap, .06f); else if (f.M[c] == Mat.Sand) cap = MathF.Min(cap, .12f + (h - sea - .3f) * .8f); cap = MathF.Min(cap, .52f + .75f * patch);
                            float g = v < .15f ? .0040f + .030f * n : v < .3f ? .0035f + .014f * n : .0016f + .0068f * n; if (n < .02f && F[c] > .55f + MathF.Min(.35f, A[c])) g = 0;      // burnt ground remembers what grew there and starts again sooner
                            g *= (.3f + 1.15f * W[c]) * (.55f + .9f * patch) * (1 + 1.6f * A[c]) * p.LifeMul; if (v < .15f) g *= p.SoilMul; if (f.M[c] == Mat.Glass) g *= .3f; else if (f.M[c] == Mat.Pumice) g *= 1.25f;
                            if (v < cap) v = MathF.Min(cap, v + g * d); else if (v > cap + .02f) v = MathF.Max(cap, v - .02f * d);
                        }
                    }
                    if (v != v0) { V[c] = v; if (x < lo) lo = x; if (x > hi) hi = x; if (z < a) a = z; if (z > b) b = z; }
                }
            }
            if (hi >= 0) f.Touch(lo, a, hi, b);
        }
        /// <summary>Share of your land with something growing on it.</summary>
        public static float Total01(Field f) => f.Green;
    }
}
