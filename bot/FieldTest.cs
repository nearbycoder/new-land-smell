// Runs the lava field alone, checks that no mass is lost, nothing turns NaN and a step is cheap, and draws hillshaded pictures to look at.
// tools: dotnet run --project bot/FieldTest.csproj -c Release -- [out folder] [act] [recipe] [eruptions] [volume of the first]
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using NLS;

static class FieldTest
{
    static string dir = "build/fieldtest"; static int bad;
    static void Check(bool ok, string what) { Console.WriteLine((ok ? "ok    " : "FAIL  ") + what); if (!ok) bad++; }
    static double Mass(Field f) { double s = 0; for (int i = 0; i < f.H.Length; i++) s += f.H[i] + (double)f.L[i]; return s * .25; }

    static int Main(string[] a)
    {
        if (a.Length > 0) dir = a[0]; Directory.CreateDirectory(dir); int act = a.Length > 1 ? int.Parse(a[1]) : 1; var rec = a.Length > 2 ? (Recipe)int.Parse(a[2]) : Recipe.Plain; int count = a.Length > 3 ? int.Parse(a[3]) : 30; float vol0 = a.Length > 4 ? float.Parse(a[4]) : 9;
        if (act == 0) { for (int i = 1; i <= 6; i++) { var w = new Field(); var t = Stopwatch.StartNew(); w.Seabed(i, 5); Console.WriteLine($"seabed {i}: {t.ElapsedMilliseconds} ms, spots {w.Spots.Count}, peak {w.Peak:F1} old {w.OldArea:F0}"); foreach (var s in w.Spots) Console.WriteLine($"   {s.K} {s.X:F1} {s.Y:F2} {s.Z:F1}"); Png(w, null, $"{dir}/sea{i}.png", -1, 0, 0); } return 0; }
        var g = new Game(); var f = g.F; f.Seabed(act, 5); var sp = f.Spots[0]; var v = new Vent { X = sp.X, Z = sp.Z, Open = true }; f.SetVents(new List<Vent> { v });
        double m0 = Mass(f); var all = new List<long>(); long worst = 0, total = 0, steps = 0; double hotMs = 0; int hotN = 0; var p = FlowParams.Default; var log = new Dictionary<HapK, double>(); int maxHot = 0;
        double first = -1; float t0 = 0; int[] shots = { 1, 2, 3, 6, 10, 20, 30, 60, 100, 150 };
        for (int e = 1; e <= count; e++)
        {
            float ang = .6f + (e - 1) / 5 * 1.35f, dist = 9 + e * .35f, power = .75f + .25f * ((e * 7) % 5) / 4f; p.Pull = true; p.PX = v.X + MathF.Cos(ang) * dist; p.PZ = v.Z + MathF.Sin(ang) * dist; p.PullF = .55f + MathF.Min(.5f, e * .015f);
            float vol = vol0 * (1 + e * .09f) * power, dur = 1.6f + e * .03f; int n = (int)(dur * 30), rest = 110;
            for (int s = 0; s < n + rest; s++)
            {
                v.Flow = s < n ? vol / dur : 0; if (s < n) f.AddLava(v.X, v.Z, vol / n, .9f + .02f * e, 1, rec);
                if (s < n && s % 9 == 0 && e > 4) { float u = s * 1.7f, r = 2.5f + (s * 13 % 7); f.AddLava(v.X + MathF.Cos(u) * r, v.Z + MathF.Sin(u) * r, .05f, .5f, .8f, rec); }
                long q = Stopwatch.GetTimestamp(); f.Step(1 / 30f, p, g.Rafts); q = Stopwatch.GetTimestamp() - q; Shape.Scan(g); g.Time += 1 / 30.0; steps++; all.Add(q); total += q; if (f.HotCells > 1500) { hotMs += q * 1000.0 / Stopwatch.Frequency / f.HotCells * 12000; hotN++; } maxHot = Math.Max(maxHot, f.HotCells);
                foreach (var h in f.Haps) { log.TryGetValue(h.K, out var o); log[h.K] = o + h.A; } f.Haps.Clear(); if (first < 0 && f.NewCells > 0) first = g.Time;
                if (Array.IndexOf(shots, e) >= 0 && s == n + 12) Png(f, g, $"{dir}/a{act}r{(int)rec}_{e:000}hot.png", 0, p.PX, p.PZ);
            }
            if (Array.IndexOf(shots, e) >= 0 || e == count) { Png(f, g, $"{dir}/a{act}r{(int)rec}_{e:000}.png", 0, p.PX, p.PZ); Console.WriteLine($"{e,4} t={g.Time:F0} area {f.Area:F0} peak {f.Peak:F2} new {f.NewCells} green {f.Green:F2} lava {f.LavaVol:F1} hot {f.HotCells} poured {f.Added:F0} drained {f.Drained:F1} rafts {g.Rafts.Count} feats {Feats(g)}"); }
        }
        double err = Mass(f) - m0 - (f.Added - f.Drained); Check(Math.Abs(err) < .002 * f.Added + .5, $"mass: poured {f.Added:F2}, drained {f.Drained:F2}, error {err:F4}");
        bool fin = true; for (int i = 0; i < f.H.Length; i++) if (!float.IsFinite(f.H[i] + f.L[i] + f.E[i] + f.Life[i] + f.Wet[i] + f.Pool[i]) || f.L[i] < 0) fin = false; Check(fin, "everything finite");
        all.Sort(); worst = all[all.Count * 99 / 100]; double ms = 1000.0 / Stopwatch.Frequency; Console.WriteLine($"step mean {total * ms / steps:F3} ms, 99th {worst * ms:F2} ms, worst {all[^1] * ms:F2} ms, most hot cells {maxHot}, per 12000 hot cells {(hotN > 0 ? hotMs / hotN : 0):F2} ms; first land after {first:F1} s"); Check(total * ms / steps < 1.5, "a step is cheap");
        foreach (var (k, x) in log) Console.Write($"{k} {x:F0}  "); Console.WriteLine();
        // let it grow for five minutes
        v.Flow = 0; p.Pull = false; for (int s = 0; s < 300 * 30; s++) { f.Step(1 / 30f, p, g.Rafts); Shape.Scan(g); g.Time += 1 / 30.0; f.Haps.Clear(); if (s == 60 * 30) Png(f, g, $"{dir}/a{act}r{(int)rec}_grow1.png", 0, 0, 0); } Png(f, g, $"{dir}/a{act}r{(int)rec}_grow5.png", 0, 0, 0); int sand = 0; foreach (var m in f.M) if (m == Mat.Sand) sand++; Console.WriteLine($"sand cells {sand}"); Console.WriteLine($"after 5 quiet minutes: green {f.Green:F2} hot {f.HotCells} feats {Feats(g)}");
        // a flood of lava: how dear is a step with ten thousand hot cells
        { var w = new Field(); w.Seabed(2, 9); for (int i = 0; i < 9; i++) w.AddLava(MathF.Cos(i * .7f) * 12 * (i > 0 ? 1 : 0), MathF.Sin(i * .7f) * 12 * (i > 0 ? 1 : 0), 1900, 12, 1, Recipe.Runny); var q = p; q.Pull = true; q.PX = 30; q.Cool = .1f; for (int s = 0; s < 60; s++) w.Step(1 / 30f, q); var me = Process.GetCurrentProcess(); var sw = me.TotalProcessorTime; double cells = 0; for (int s = 0; s < 200; s++) { w.Step(1 / 30f, q); cells += w.HotCells; } me.Refresh(); double t = (me.TotalProcessorTime - sw).TotalMilliseconds / 200; Console.WriteLine($"stress: {cells / 200:F0} hot cells, {t:F2} ms a step, {t * 12000 / (cells / 200):F2} ms per 12000"); }
        var qt = Stopwatch.StartNew(); for (int s = 0; s < 600; s++) f.Step(1 / 30f, p, g.Rafts); Console.WriteLine($"quiet step {qt.Elapsed.TotalMilliseconds / 600:F3} ms");
        var mem = new MemoryStream(); f.Save(new BinaryWriter(mem)); var z = new MemoryStream(); using (var df = new DeflateStream(z, CompressionLevel.Fastest, true)) df.Write(mem.ToArray()); var f2 = new Field(); mem.Position = 0; f2.Load(new BinaryReader(mem)); double dh = 0; for (int i = 0; i < f.H.Length; i++) dh = Math.Max(dh, Math.Abs(f.H[i] - f2.H[i])); Check(dh < .003 && Math.Abs(f2.Area - f.Area) < 1, $"save {mem.Length / 1024} kB, deflated {z.Length / 1024} kB, height error {dh:F4}");
        return bad;
    }
    static string Feats(Game g) { var s = ""; foreach (Feat k in Enum.GetValues(typeof(Feat))) { int n = 0, l = 0; foreach (var f in g.Features) if (f.Kind == k) { n++; l = Math.Max(l, f.Level); } if (n > 0) s += $"{k}x{n}(L{l}) "; } return s; }

    // ---- a map: hillshade from the north west, depth tint, heat, plants; features as coloured crosses, the pull point as a white one
    static void Png(Field f, Game g, string path, int mode, float px, float pz)
    {
        const int S = 3; int W = Field.N * S; var img = new byte[W * W * 3]; float Hn(float[] a, float x, float z) { x = Math.Clamp(x, 0, Field.N - 1.01f); z = Math.Clamp(z, 0, Field.N - 1.01f); int i = (int)x, j = (int)z; x -= i; z -= j; int c = j * Field.N + i; return (a[c] * (1 - x) + a[c + 1] * x) * (1 - z) + (a[c + Field.N] * (1 - x) + a[c + Field.N + 1] * x) * z; }
        float floor = 0; if (mode < 0 || true) { floor = 1e9f; foreach (var h in f.H) floor = Math.Min(floor, h); }
        for (int y = 0; y < W; y++) for (int x = 0; x < W; x++)
            {
                float u = (x + .5f) / S - .5f, v = Field.N - 1 - ((y + .5f) / S - .5f), h = Hn(f.H, u, v), l = Hn(f.L, u, v), t = h + l; float T(float a, float b) => Hn(f.H, a, b) + Hn(f.L, a, b); float gx = T(u + 1, v) - T(u - 1, v), gz = T(u, v + 1) - T(u, v - 1), n = 1 / MathF.Sqrt(gx * gx + gz * gz + 1), sh = Math.Clamp((gx * .55f - gz * .5f + .67f) * n, 0, 1); int c = Field.At((int)Math.Clamp(u + .5f, 0, 255), (int)Math.Clamp(v + .5f, 0, 255));
                float e = Hn(f.E, u, v), li = Hn(f.Life, u, v), fr = Hn(f.Fresh, u, v), po = Hn(f.Pool, u, v); float r = .36f, gr = .34f, b = .33f; var m = f.M[c]; if (m == Mat.Sand) { r = .27f; gr = .25f; b = .27f; } if (m == Mat.Glass) { r = .1f; gr = .2f; b = .22f; } if (m == Mat.Pumice) { r = .66f; gr = .62f; b = .56f; } if (m == Mat.Old) { r = .5f; gr = .47f; b = .38f; }
                float k = 1 - .55f * fr; r *= k; gr *= k; b *= k; void Mix(float a, float r2, float g2, float b2) { a = Math.Clamp(a, 0, 1); r += (r2 - r) * a; gr += (g2 - gr) * a; b += (b2 - b) * a; }
                if (t > f.SeaY) { if (li > .05f) Mix(li * 4, .42f, .52f, .2f); if (li > .4f) Mix((li - .4f) * 3, .13f, .36f, .14f); } else if (li > .1f) Mix(li, .8f, .45f, .45f);
                float s2 = .25f + 1.05f * sh; r *= s2; gr *= s2; b *= s2; if (t < f.SeaY) { float d = f.SeaY - t; Mix(.28f + .6f * (1 - MathF.Exp(-d * .42f)), .05f, .27f + .1f * MathF.Exp(-d), .42f); if (f.SeaY - floor > 40) { r = gr = b = sh * (.2f + .8f * (t - floor) / 40); } } if (po > .06f) Mix(.75f, .2f, .75f, .75f);
                if (e > .12f) { float a = Math.Clamp((e - .12f) * 2.2f, 0, 1) * (l > .01f ? 1 : .7f); Mix(a, 1, Math.Clamp(e * 1.25f - .3f, .05f, 1), Math.Clamp(e * 2f - 1.3f, 0, .8f)); }
                int q = (y * W + x) * 3; img[q] = B(r); img[q + 1] = B(gr); img[q + 2] = B(b);
            }
        static byte B(float v) => (byte)Math.Clamp(MathF.Pow(Math.Clamp(v, 0, 1), .8f) * 255, 0, 255);
        void Dot(float wx, float wz, int rad, int r, int gg, int bb) { int x = (int)((wx + 64) / 128 * W), y = W - (int)((wz + 64) / 128 * W); for (int d = -rad; d <= rad; d++) for (int o = -1; o <= 1; o++) { Set(x + d, y + o); Set(x + o, y + d); } void Set(int i, int j) { if (i < 0 || j < 0 || i >= W || j >= W) return; int q = (j * W + i) * 3; img[q] = (byte)r; img[q + 1] = (byte)gg; img[q + 2] = (byte)bb; } }
        if (g != null) { int[] cr = { 60, 255, 255, 160, 0, 200, 255, 0 }, cg = { 120, 230, 120, 255, 255, 0, 255, 120 }, cb = { 255, 80, 40, 60, 230, 200, 255, 0 }; foreach (var q in g.Features) { int i = (int)q.Kind; Dot(q.X, q.Z, 4 + q.Level * 2, cr[i], cg[i], cb[i]); } foreach (var q in g.Rafts) Dot(q.X, q.Z, (int)(q.R * 6), 240, 230, 210); if (px != 0) Dot(px, pz, 12, 255, 255, 255); }
        // crop to the middle for small islands
        int c0 = 0, cw = W; if (mode == 0 && f.Area < 900 && f.SeaY - floor < 40) { c0 = W / 5; cw = W * 3 / 5; }
        using var fs = File.Create(path); var raw = new MemoryStream(); using (var zs = new ZLibStream(raw, CompressionLevel.Fastest, true)) for (int y = 0; y < cw; y++) { zs.WriteByte(0); zs.Write(img, ((y + c0) * W + c0) * 3, cw * 3); }
        void Chunk(string t, byte[] d) { var o = new byte[d.Length + 8]; for (int i = 0; i < 4; i++) { o[i] = (byte)t[i]; } Array.Copy(d, 0, o, 4, d.Length); uint c = 0xFFFFFFFF; for (int i = 0; i < d.Length + 4; i++) { c ^= o[i]; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? c >> 1 ^ 0xEDB88320 : c >> 1; } c ^= 0xFFFFFFFF; I(d.Length); fs.Write(o, 0, d.Length + 4); I((int)c); void I(int v) { fs.WriteByte((byte)(v >> 24)); fs.WriteByte((byte)(v >> 16)); fs.WriteByte((byte)(v >> 8)); fs.WriteByte((byte)v); } }
        fs.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }); Chunk("IHDR", new byte[] { 0, 0, (byte)(cw >> 8), (byte)cw, 0, 0, (byte)(cw >> 8), (byte)cw, 8, 2, 0, 0, 0 }); Chunk("IDAT", raw.ToArray()); Chunk("IEND", Array.Empty<byte>());
    }
}
