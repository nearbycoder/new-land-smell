// The band: every instrument writes into a stereo stem with a dry bus and a send to the stem's room.
using System;

sealed class Stem
{
    public readonly float[] L, R, SL, SR_; public readonly float Loop; public readonly Rng G; public Verb Room; public float Wet = .5f;
    public Stem(float loop, float tail, uint seed, Verb room, float wet) { int n = (int)Math.Round((double)(loop + tail) * D.SR); L = new float[n]; R = new float[n]; SL = new float[n]; SR_ = new float[n]; Loop = loop; G = new Rng(seed); Room = room; Wet = wet; }
    /// <summary>Puts a mono note into the picture. pan -1..1, a short delay on the far ear gives width that survives mono.</summary>
    public void Put(float[] x, float at, float gain, float pan, float send)
    {
        int i0 = (int)(at * D.SR); float a = (pan + 1) * MathF.PI / 4, gl = MathF.Cos(a) * gain * 1.2f, gr = MathF.Sin(a) * gain * 1.2f; int dl = pan > 0 ? (int)(pan * 22) : 0, dr = pan < 0 ? (int)(-pan * 22) : 0;
        for (int i = 0; i < x.Length; i++) { int l = i0 + i + dl, r = i0 + i + dr; if (l >= 0 && l < L.Length) { L[l] += x[i] * gl; SL[l] += x[i] * gl * send; } if (r >= 0 && r < R.Length) { R[r] += x[i] * gr; SR_[r] += x[i] * gr * send; } }
    }
    public void Finish() { for (int i = 0; i < L.Length; i++) { var (a, b) = Room.Run(SL[i], SR_[i]); L[i] += a * Wet; R[i] += b * Wet; } float t = L.Length / (float)D.SR - Loop; int n = D.S(t * .6f); for (int i = 0; i < n; i++) { float g = .5f + .5f * MathF.Cos(MathF.PI * i / n); L[L.Length - n + i] *= g; R[R.Length - n + i] *= g; } }
}

static class Inst
{
    static float Vel(float v) => .25f + .75f * v;
    public static float[] Marimba(Rng r, float midi, float v)
    {
        float f = D.Hz(midi), t = D.Clamp(1.9f * MathF.Pow(220 / f, .55f), .35f, 2.6f); var o = D.New(t * 1.2f); float b = Vel(v);
        D.Mode(o, 0, f, .8f * b, t); D.Mode(o, 0, f * 3.98f, .22f * b * v, t * .28f); D.Mode(o, 0, f * 9.7f, .07f * b * v * v, t * .1f); D.Mode(o, 0, f * 1.003f, .12f * b, t * .8f, .4f);
        D.Puff(o, r, 0, .03f, 900 + f, 500, 1.2f, .16f * b * v, .0006f, 6); D.Drop(o, 0, .06f, f * .9f, f * .5f, .12f * b, 40, 6); return o;
    }
    public static float[] Kalimba(Rng r, float midi, float v)
    {
        float f = D.Hz(midi), t = D.Clamp(2.6f * MathF.Pow(330 / f, .5f), .6f, 3.4f); var o = D.New(t * 1.2f); float b = Vel(v), w = r.R(.997f, 1.003f);
        D.Mode(o, 0, f, .7f * b, t, 0, .002f); D.Mode(o, 0, f * 2.002f, .1f * b, t * .5f); D.Mode(o, 0, f * 5.42f * w, .1f * b * v, t * .16f); D.Mode(o, 0, f * 8.9f * w, .035f * b * v, t * .08f); D.Mode(o, 0, 196, .05f * b, .12f); D.Mode(o, 0, 410, .035f * b, .07f);
        D.Puff(o, r, 0, .02f, 2600, 1800, 1.5f, .06f * b, .0005f, 5); return o;
    }
    /// <summary>Karplus-Strong string: noise burst shaped by where it is plucked, a loop with loss, then a small wooden body.</summary>
    public static float[] Uke(Rng r, float midi, float v, float sustain = 1)
    {
        float f = D.Hz(midi); int n = D.S(1.7f * sustain); var o = new float[n]; float len = D.SR / f - .5f; int N = (int)len; float fr = len - N; var d = new float[N + 2]; var s = new Svf(); float hard = 1400 + 4200 * v; for (int i = 0; i < d.Length; i++) d[i] = s.L(r.N(), hard); int pk = Math.Max(1, (int)(N * .28f)); for (int i = d.Length - 1; i >= pk; i--) d[i] -= d[i - pk] * .7f;
        float loss = MathF.Pow(.001f, 1 / (f * 1.5f * sustain)), z = 0; int p = 0; var b1 = new Svf(); var b2 = new Svf(); var b3 = new Svf(); float dc = 0;
        for (int i = 0; i < n; i++) { int q = (p + 1) % d.Length, q2 = (p + 2) % d.Length; float x = d[q] * (1 - fr) + d[p] * fr; float y = (x * .74f + z * .26f) * loss; z = x; d[p] = y; p = q; dc += (x - dc) * .002f; float e = x - dc; o[i] = (e * .55f + b1.B(e, 285, 2.2f) * .9f + b2.B(e, 520, 3) * .5f + b3.B(e, 1150, 3) * .25f) * Vel(v) * 1.5f; }
        D.Fade(o, .0008f, .25f); return o;
    }
    /// <summary>Soft gut-like bass: a few harmonics that close down as it rings.</summary>
    public static float[] Bass(Rng r, float midi, float v, float len)
    {
        float f = D.Hz(midi); int n = D.S(len + .25f); var o = new float[n]; double p = 0; for (int i = 0; i < n; i++) { float t = (float)i / D.SR; p += D.Tau * f / D.SR; float a = (float)(p % (D.Tau * 60)), e = MathF.Exp(-t * 1.1f), k = MathF.Exp(-t * 5); o[i] = (MathF.Sin(a) * .8f + MathF.Sin(2 * a) * (.12f + .3f * k) + MathF.Sin(3 * a) * (.04f + .16f * k) + MathF.Sin(4 * a) * .06f * k) * e * MathF.Min(1, t / .012f) * D.Clamp((len + .25f - t) / .25f) * Vel(v); } return o;
    }
    // Vowels as formants: frequency, gain, width.
    static readonly (float f, float g, float w)[] Oo = { (330, 1, 90), (720, .32f, 120), (2350, .03f, 220) }, Ah = { (680, 1, 130), (1120, .55f, 150), (2600, .08f, 260) }, Mm = { (250, 1, 80), (1000, .06f, 200), (2200, .015f, 220) };
    public static float Form((float f, float g, float w)[] v, float f) { float s = 0; foreach (var x in v) { float d = (f - x.f) / x.w; s += x.g / (1 + d * d); } return s; }
    /// <summary>A choir of n voices singing one note. vowel 0 mm, 1 oo, 2 ah.</summary>
    public static void Choir(Stem s, float midi, float at, float len, float gain, float vowel, float att = 1.2f, float rel = 1.6f, int voices = 5, float send = .8f)
    {
        float f = D.Hz(midi); const int T = 2048; int H = Math.Min(28, (int)(4200 / f)); var ta = new float[T + 1]; var tb = new float[T + 1]; var va = vowel < 1 ? Mm : Oo; var vb = vowel < 1 ? Oo : Ah; float mix = vowel < 1 ? vowel : vowel - 1;
        for (int h = 1; h <= H; h++) { float g = Form(va, f * h) * (1 - mix) + Form(vb, f * h) * mix, a = g / MathF.Pow(h, .55f) + (h == 1 ? .3f : 0), ph = h * h * 1.7f; for (int i = 0; i <= T; i++) ta[i] += a * MathF.Sin(D.Tau * h * i / T + ph); }
        float pk = 0; foreach (var x in ta) pk = MathF.Max(pk, MathF.Abs(x)); for (int i = 0; i <= T; i++) ta[i] *= .35f / pk;
        for (int k = 0; k < voices; k++)
        {
            float det = s.G.R(-9, 9), vr = s.G.R(4.2f, 5.6f), vp = s.G.R(0, 6), late = s.G.R(0, .12f), pan = voices == 1 ? 0 : (k / (voices - 1f) * 2 - 1) * .75f, sh = s.G.R(.15f, .4f), sp = s.G.R(0, 6); int n = D.S(len + rel); var o = new float[n]; double p = s.G.U() * T; var air = new Svf(); float inc = f * T / D.SR * MathF.Pow(2, det / 1200);
            for (int i = 0; i < n; i++) { float t = (float)i / D.SR, vib = 1 + .0035f * MathF.Sin(D.Tau * vr * t + vp) * D.Clamp(t - .4f), e = D.Smooth(0, att, t) * (1 - D.Smooth(len, len + rel, t)) * (1 - .18f + .18f * MathF.Sin(D.Tau * sh * t + sp)); p += inc * vib; if (p >= T) p -= T; int q = (int)p; float fr = (float)p - q; o[i] = (ta[q] + (ta[q + 1] - ta[q]) * fr) * e; if ((i & 1) == 0) o[i] += air.B(s.G.N(), 1900, 1) * .012f * e; }
            s.Put(o, at + late, gain / MathF.Sqrt(voices), pan, send);
        }
    }
    /// <summary>Low brass: harmonics open with loudness and close again.</summary>
    public static float[] Brass(Rng r, float midi, float v, float len, float att = .5f, float bright = 1)
    {
        float f = D.Hz(midi); int n = D.S(len + .6f), H = Math.Min(22, (int)(5200 / f)); var o = new float[n]; double p = 0; float det = r.R(-5, 5); var fl = new Svf();
        for (int i = 0; i < n; i++) { float t = (float)i / D.SR, e = D.Smooth(0, att, t) * (1 - D.Smooth(len, len + .6f, t)), sw = e * v * (.8f + .2f * D.Smooth(0, len, t)); p += D.Tau * f * MathF.Pow(2, (det - 14 * MathF.Exp(-t * 9) + 5 * MathF.Sin(t * 29) * D.Clamp(t - .5f)) / 1200) / D.SR; float a = (float)(p % (D.Tau * 60)), k = .95f - .55f * sw * bright, g = 1, x = 0; for (int h = 1; h <= H; h++) { x += MathF.Sin(a * h + h * .3f) * g; g *= k * .78f + (h < 3 ? .2f : 0); if (g < .002f) break; } o[i] = fl.L(MathF.Tanh(x * .5f), 500 + 2600 * sw * bright) * e * Vel(v) * .7f; } return o;
    }
    public static float[] Flute(Rng r, float midi, float v, float len, float from = 0)
    {
        float f = D.Hz(midi); int n = D.S(len + .18f); var o = new float[n]; double p = 0; var b = new Svf(); var b2 = new Svf(); float vr = r.R(4.6f, 5.4f);
        for (int i = 0; i < n; i++) { float t = (float)i / D.SR, e = D.Smooth(0, .07f, t) * (1 - D.Smooth(len, len + .18f, t)), vb = D.Clamp((t - .25f) * 2) * MathF.Sin(D.Tau * vr * t), bend = from == 0 ? -35 * MathF.Exp(-t * 28) : from * 100 * MathF.Exp(-t * 22); p += D.Tau * f * MathF.Pow(2, (bend + 14 * vb) / 1200) / D.SR; float a = (float)(p % (D.Tau * 60)), w = r.N(); o[i] = ((MathF.Sin(a) + .22f * MathF.Sin(2 * a) + .1f * MathF.Sin(3 * a) + .02f * MathF.Sin(5 * a)) * (1 + .12f * vb) * .55f + b.B(w, f * 2.02f, 5) * .1f + b2.B(w, 3800, .8f) * .022f * (1 + 3 * MathF.Exp(-t * 30))) * e * Vel(v); } return o;
    }
    /// <summary>Tuned pan: partials that bloom a moment after the stroke.</summary>
    public static float[] Pan(Rng r, float midi, float v)
    {
        float f = D.Hz(midi), t = D.Clamp(1.6f * MathF.Pow(440 / f, .4f), .6f, 2.2f); var o = D.New(t * 1.2f); float b = Vel(v);
        D.Mode(o, 0, f, .6f * b, t, 0, .003f); D.Mode(o, 0, f * 2.004f, .3f * b * v, t * .7f, .5f, .02f); D.Mode(o, 0, f * 3.01f, .13f * b * v, t * .4f, .2f, .03f); D.Mode(o, 0, f * 4.02f, .05f * b * v, t * .25f, 0, .02f); D.Mode(o, 0, f * .997f, .15f * b, t); D.Puff(o, r, 0, .025f, 1500, 900, 1, .07f * b, .0006f, 6); return o;
    }
    /// <summary>Glassy bell with slow bloom, for the light that lives in the deep.</summary>
    public static float[] Bell(Rng r, float midi, float v, float t = 4)
    {
        float f = D.Hz(midi); var o = D.New(t * 1.15f); float b = Vel(v); (float m, float g, float d)[] P = { (1, .5f, 1), (2.003f, .2f, .7f), (2.99f, .14f, .5f), (4.21f, .07f, .3f), (5.43f, .045f, .2f), (6.8f, .02f, .14f) }; foreach (var x in P) D.Mode(o, 0, f * x.m * r.R(.9995f, 1.0005f), x.g * b, t * x.d, 0, .006f); D.Mode(o, 0, f * 1.0025f, .3f * b, t * .9f, 0, .02f); return o;
    }
    /// <summary>A long singing slide between notes, two voices of harmonics and a throat. pts = (time, midi, loudness).</summary>
    public static float[] Whale(Rng r, (float t, float m, float v)[] pts, float len, float rough = .15f)
    {
        int n = D.S(len); var o = new float[n]; double p = 0; int k = 0; var fm = new Svf(); var fm2 = new Svf(); float mm = pts[0].m, vv = 0;
        for (int i = 0; i < n; i++) { float t = (float)i / D.SR; while (k < pts.Length - 1 && pts[k + 1].t <= t) k++; mm += (pts[k].m - mm) * 1.6e-4f; vv += (pts[k].v - vv) * 9e-5f; float vib = MathF.Sin(D.Tau * 4.1f * t + MathF.Sin(t) * 2) * .16f * D.Smooth(.3f, 1.4f, t - pts[k].t); float f = D.Hz(mm + vib); p += D.Tau * f / D.SR; float a = (float)(p % (D.Tau * 60)), x = MathF.Sin(a) + .35f * MathF.Sin(2 * a + .4f) + .2f * MathF.Sin(3 * a) + .1f * MathF.Sin(4 * a + 1) + .05f * MathF.Sin(6 * a), g = 1 + rough * MathF.Sin(a * .5f) * D.Smooth(.6f, 1, vv); o[i] = (x * .4f + fm.B(x, 480 + 260 * MathF.Sin(t * .7f), 3) * .5f + fm2.B(x, 1250, 4) * .2f) * vv * g * .55f; } D.Fade(o, .05f, .4f); return o;
    }

    // ---- percussion
    public static float[] Shaker(Rng r, float v, float len = .09f) { var o = D.New(len + .05f); float q = r.R(.9f, 1.1f); D.Puff(o, r, 0, len, 5200 * q, 6800 * q, 1.1f, .3f * v, .018f, 4); D.Puff(o, r, .012f, len * .6f, 8800, 9500, 1.5f, .12f * v, .01f, 5); return o; }
    public static float[] Bamboo(Rng r, float midi, float v) { float f = D.Hz(midi); var o = D.New(.4f); D.Mode(o, 0, f, .5f * v, .22f); D.Mode(o, 0, f * 2.71f, .2f * v, .09f); D.Mode(o, 0, f * 5.1f, .06f * v, .04f); D.Puff(o, r, 0, .06f, f * 1.02f, f, 6, .5f * v, .0008f, 5); D.Puff(o, r, 0, .012f, 3400, 2000, 1, .12f * v, .0004f, 5); return o; }
    public static float[] Hand(Rng r, float v, float hz = 92, bool slap = false) { var o = D.New(.55f); if (!slap) { D.Drop(o, 0, .5f, hz * 1.5f, hz, .75f * v, 26, 5); D.Mode(o, 0, hz * 1.62f, .18f * v, .16f); D.Puff(o, r, 0, .05f, 700, 300, 1, .25f * v, .001f, 6); } else { D.Drop(o, 0, .14f, hz * 3.4f, hz * 2.5f, .35f * v, 30, 5); D.Puff(o, r, 0, .09f, 1900, 1100, 1.1f, .5f * v, .0008f, 6); D.Mode(o, 0, hz * 4.3f, .12f * v, .1f); } return o; }
    public static float[] Block(Rng r, float midi, float v) { float f = D.Hz(midi); var o = D.New(.25f); D.Mode(o, 0, f, .5f * v, .12f); D.Mode(o, 0, f * 1.52f, .2f * v, .07f); D.Mode(o, 0, f * 3.6f, .06f * v, .03f); D.Puff(o, r, 0, .01f, 3000, 2500, 1, .15f * v, .0004f, 5); return o; }
    public static float[] Seeds(Rng r, float v, float len = .5f) { var o = D.New(len + .1f); int n = (int)(len * 70); for (int i = 0; i < n; i++) { float t = r.U(); t = t * len; float e = MathF.Sin(MathF.PI * t / len); D.Mode(o, t, r.R(3200, 7800), .06f * v * e * r.U(), .02f); } return o; }
    public static float[] Tom(Rng r, float hz, float v) { var o = D.New(1.3f); D.Drop(o, 0, 1.2f, hz * 1.7f, hz, .9f * v, 18, 5.5f, .003f, .4f); D.Mode(o, 0, hz * 1.59f, .2f * v, .35f); D.Mode(o, 0, hz * 2.3f, .1f * v, .2f); D.Puff(o, r, 0, .08f, 500, 180, .8f, .35f * v, .001f, 5); return o; }
}
