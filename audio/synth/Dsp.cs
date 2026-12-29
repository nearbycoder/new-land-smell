// The small set of tools every sound here is made from: noise, filters, struck modes, a reverb, loudness by BS.1770, WAV files.
using System;
using System.IO;

sealed class Rng
{
    uint s; public Rng(uint seed) { s = seed * 2654435761u + 1; if (s == 0) s = 7; for (int i = 0; i < 8; i++) U(); }
    public float U() { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s & 0xFFFFFF) / 16777216f; }
    public float N() => U() * 2 - 1;
    public float R(float a, float b) => a + (b - a) * U();
    public int I(int n) => (int)(U() * n) % n;
    public bool P(float p) => U() < p;
}

/// <summary>State variable filter (trapezoidal), safe to sweep every sample.</summary>
struct Svf
{
    float a, b; public float Lo, Bp, Hi;
    public void Run(float x, float f, float q)
    {
        float g = MathF.Tan(MathF.PI * MathF.Min(f, 19000) / D.SR), k = 1 / q, h = 1 / (1 + g * (g + k));
        float v1 = (a + g * (x - b)) * h, v2 = b + g * v1; a = 2 * v1 - a; b = 2 * v2 - b; Lo = v2; Bp = v1 * k; Hi = x - k * v1 - v2;
    }
    public float L(float x, float f, float q = .7f) { Run(x, f, q); return Lo; }
    public float B(float x, float f, float q = 1) { Run(x, f, q); return Bp; }
    public float H(float x, float f, float q = .7f) { Run(x, f, q); return Hi; }
}

/// <summary>Pink-ish noise (Paul Kellet's three pole version).</summary>
struct Pink { float a, b, c; public float Run(float w) { a = .99765f * a + w * .0990460f; b = .963f * b + w * .2965164f; c = .57f * c + w * 1.0526913f; return (a + b + c + w * .1848f) * .25f; } }

static class D
{
    public const int SR = 44100; public const float Tau = MathF.PI * 2;
    public static float Hz(float midi) => 440 * MathF.Pow(2, (midi - 69) / 12);
    public static float Db(float d) => MathF.Pow(10, d / 20);
    public static float Clamp(float x, float a = 0, float b = 1) => x < a ? a : x > b ? b : x;
    public static float Lerp(float a, float b, float t) => a + (b - a) * t;
    public static float Smooth(float a, float b, float x) { x = Clamp((x - a) / (b - a)); return x * x * (3 - 2 * x); }
    public static int S(float sec) => (int)(sec * SR);
    public static float[] New(float sec) => new float[S(sec)];
    /// <summary>One struck mode: a sine that starts at zero and dies away. t60 in seconds.</summary>
    public static void Mode(float[] o, float at, float f, float amp, float t60, float phase = 0, float attack = .0008f)
    {
        if (f > 17000 || amp == 0) return; int i0 = S(at), n = Math.Min(o.Length - i0, S(t60 * 1.15f)); if (n <= 0 || i0 < 0) return;
        double w = 2 * Math.PI * f / SR, d = Math.Pow(.001, 1.0 / (t60 * SR)), c = 2 * Math.Cos(w) * d, d2 = d * d, y1 = Math.Sin(phase - w) / d, y2 = Math.Sin(phase - 2 * w) / d2; int an = Math.Max(1, S(attack)), fn = Math.Max(1, n / 12);
        for (int i = 0; i < n; i++) { double y = c * y1 - d2 * y2; y2 = y1; y1 = y; float e = i < an ? (float)i / an : i > n - fn ? (float)(n - i) / fn : 1; o[i0 + i] += (float)y * amp * e; }
    }
    /// <summary>A filtered puff of noise: attack, exponential fall, band from f0 to f1.</summary>
    public static void Puff(float[] o, Rng r, float at, float len, float f0, float f1, float q, float amp, float att = .002f, float curve = 5, int kind = 1)
    {
        int i0 = S(at), n = Math.Min(o.Length - i0, S(len)); if (n <= 0) return; var v = new Svf(); var v2 = new Svf(); float an = Math.Max(1, S(att)), g = kind == 1 ? 1 + q * .3f : 1;
        for (int i = 0; i < n; i++) { float t = (float)i / n, e = MathF.Exp(-curve * t) * (i < an ? i / an : 1) * Clamp((1 - t) * 8), f = f0 * MathF.Pow(f1 / f0, t); v.Run(r.N(), f, q); float x = kind == 0 ? v.Lo : kind == 1 ? v.Bp : v.Hi; if (kind == 0) x = v2.L(x, f, .7f); o[i0 + i] += x * e * amp * g; }
    }
    /// <summary>A sine whose pitch falls (kick, thud, sub).</summary>
    public static void Drop(float[] o, float at, float len, float f0, float f1, float amp, float fall = 8, float curve = 4, float att = .003f, float drive = 0)
    {
        int i0 = S(at), n = Math.Min(o.Length - i0, S(len)); double p = 0; for (int i = 0; i < n; i++) { float t = (float)i / n, s = (float)i / SR, f = f1 + (f0 - f1) * MathF.Exp(-fall * s); p += Tau * f / SR; float x = MathF.Sin((float)(p % Tau)); if (drive > 0) x = MathF.Tanh(x * (1 + drive)) / MathF.Tanh(1 + drive); o[i0 + i] += x * amp * MathF.Exp(-curve * t) * Clamp(s / att) * Clamp((1 - t) * 6); }
    }
    public static void Add(float[] o, float[] x, float at = 0, float g = 1) { int i0 = S(at); for (int i = 0; i < x.Length && i + i0 < o.Length; i++) if (i + i0 >= 0) o[i0 + i] += x[i] * g; }
    public static float[] Filter(float[] x, float lo, float hi) { var a = new Svf(); var b = new Svf(); var o = new float[x.Length]; for (int i = 0; i < x.Length; i++) o[i] = a.L(b.H(x[i], lo), hi); return o; }
    public static void Fade(float[] o, float a, float b) { int n = S(a), m = S(b); for (int i = 0; i < n && i < o.Length; i++) o[i] *= (float)i / n; for (int i = 0; i < m && i < o.Length; i++) o[o.Length - 1 - i] *= .5f - .5f * MathF.Cos(MathF.PI * i / m); }
    /// <summary>Ends shaped so that two copies laid over each other by `x` seconds sum to a steady level: how every bed loops, on any codec.</summary>
    public static float[] Bed(float[] o, float x) { int n = S(x), L = o.Length; for (int i = 0; i < n; i++) { float t = (i + .5f) / n; o[i] *= MathF.Sin(t * MathF.PI / 2); o[L - 1 - i] *= MathF.Sin(t * MathF.PI / 2); } return o; }

    // K-weighted loudness. Whole = gated integrated, otherwise the loudest 400 ms.
    public static float Lufs(float[][] ch, bool whole)
    {
        int n = ch[0].Length, hop = S(.1f), blocks = Math.Max(1, (n + hop - 1) / hop); var z = new double[blocks];
        foreach (var c in ch)
        {
            double a1 = 0, a2 = 0, b1 = 0, b2 = 0; const double p0 = 1.5308412300503478, p1 = -2.6509799951547297, p2 = 1.1690790799215869, q1 = -1.6636551132560204, q2 = .7125954280732254, h1 = -1.9891696736297957, h2 = .9891990357870394;
            for (int i = 0; i < n; i++) { double x = c[i], w = x - q1 * a1 - q2 * a2, y = p0 * w + p1 * a1 + p2 * a2; a2 = a1; a1 = w; double u = y - h1 * b1 - h2 * b2, v = u - 2 * b1 + b2; b2 = b1; b1 = u; z[i / hop] += v * v / hop; }
        }
        double L(double p) => -.691 + 10 * Math.Log10(p + 1e-12); double best = 0, sum = 0; int m = 0; int span = Math.Min(4, blocks); var g = new double[Math.Max(1, blocks - span + 1)];
        for (int i = 0; i < g.Length; i++) { double s = 0; for (int k = 0; k < span; k++) s += z[i + k]; g[i] = s / 4; best = Math.Max(best, g[i]); }
        if (!whole) return (float)L(best);
        foreach (var v in g) if (L(v) > -70) { sum += v; m++; } double gate = L(sum / Math.Max(1, m)) - 10; sum = 0; m = 0; foreach (var v in g) if (L(v) > gate) { sum += v; m++; } return (float)L(sum / Math.Max(1, m));
    }
    public static float Peak(float[] o) { float p = 0; foreach (var x in o) p = MathF.Max(p, MathF.Abs(x)); return p; }
    /// <summary>Look-ahead limiter shared by the channels, so loud moments are held under the ceiling without a click.</summary>
    public static void Limit(float[][] ch, float ceil)
    {
        int n = ch[0].Length, la = S(.004f); var m = new float[n]; Array.Fill(m, 1f); bool any = false;
        for (int i = 0; i < n; i++) { float p = 0; foreach (var c in ch) p = MathF.Max(p, MathF.Abs(c[i])); if (p > ceil) { any = true; for (int k = Math.Max(0, i - la); k <= Math.Min(n - 1, i + la); k++) m[k] = MathF.Min(m[k], ceil / p); } } if (!any) return;
        float g = 1, rel = 1 - MathF.Exp(-1 / (.12f * SR)); for (int i = 0; i < n; i++) { g = m[i] < g ? m[i] : g + (m[i] - g) * rel; m[i] = g; }
        double acc = 0; int w = la; for (int i = 0; i < n; i++) { acc += m[i]; if (i >= w) acc -= m[i - w]; float s = (float)(acc / Math.Min(i + 1, w)); foreach (var c in ch) c[i] = Clamp(c[i] * s, -ceil, ceil); }
    }
    public static void Wav(string path, float[][] ch)
    {
        int n = ch[0].Length, c = ch.Length; using var w = new BinaryWriter(File.Create(path)); w.Write(0x46464952); w.Write(36 + n * c * 4); w.Write(0x45564157); w.Write(0x20746d66); w.Write(16); w.Write((short)3); w.Write((short)c); w.Write(SR); w.Write(SR * c * 4); w.Write((short)(c * 4)); w.Write((short)32); w.Write(0x61746164); w.Write(n * c * 4);
        var b = new byte[n * c * 4]; for (int i = 0, k = 0; i < n; i++) for (int j = 0; j < c; j++, k += 4) BitConverter.TryWriteBytes(b.AsSpan(k), ch[j][i]); w.Write(b);
    }
}

/// <summary>Eight delay lines in a loop with damping: a warm room, or a very large sea.</summary>
sealed class Verb
{
    readonly float[][] d = new float[8][]; readonly int[] p = new int[8]; readonly float[] lp = new float[8], hp = new float[8], g = new float[8]; readonly float damp; float mod; readonly float[] pre; int pp;
    static readonly int[] Len = { 1031, 1327, 1523, 1801, 2089, 2357, 2683, 2999 };
    public Verb(float t60, float size = 1, float dampHz = 5000, float preMs = 18) { for (int i = 0; i < 8; i++) { int n = (int)(Len[i] * size); d[i] = new float[n]; g[i] = MathF.Pow(.001f, n / (t60 * D.SR)); } damp = 1 - MathF.Exp(-D.Tau * dampHz / D.SR); pre = new float[Math.Max(1, D.S(preMs / 1000))]; }
    public (float, float) Run(float l, float r)
    {
        float il = pre[pp]; pre[pp] = (l + r) * .5f; pp = (pp + 1) % pre.Length; float side = (l - r) * .5f; Span<float> x = stackalloc float[8]; float sum = 0;
        for (int i = 0; i < 8; i++) { float y = d[i][p[i]]; lp[i] += (y - lp[i]) * damp; hp[i] += (lp[i] - hp[i]) * .004f; x[i] = (lp[i] - hp[i]) * g[i]; sum += x[i]; } sum *= .25f;
        for (int i = 0; i < 8; i++) { d[i][p[i]] = x[i] - sum + ((i & 1) == 0 ? il + side : il - side) * .35f; if (++p[i] >= d[i].Length) p[i] = 0; }
        mod += .00001f; return (x[0] - x[2] + x[4] - x[6], x[1] - x[3] + x[5] - x[7]);
    }
    public static float[] Mono(float[] x, float t60, float wet, float size = 1, float damp = 5000, float tail = 0) { var v = new Verb(t60, size, damp); var o = new float[x.Length + D.S(tail)]; for (int i = 0; i < o.Length; i++) { float s = i < x.Length ? x[i] : 0; var (a, b) = v.Run(s, s); o[i] = s + (a + b) * .7f * wet; } return o; }
}
