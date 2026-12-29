// synth <outdir> [music|fx|all] [filter]   renders WAV files; make.sh turns them into ogg. meter <dir> prints loudness.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

static class Program
{
    static void Main(string[] a)
    {
        CultureInfo.CurrentCulture = CultureInfo.InvariantCulture; string dir = a[0], what = a.Length > 1 ? a[1] : "all", only = a.Length > 2 ? a[2] : ""; Directory.CreateDirectory(dir); var po = new ParallelOptions { MaxDegreeOfParallelism = 10 };
        if (what == "meter") { Meter(dir, only); return; }
        if (what != "fx") { Directory.CreateDirectory(dir + "/music"); Parallel.ForEach(Score.All().Where(p => p.Name.Contains(only)).OrderByDescending(p => p.Bars * p.Stems.Length), po, p => Music(dir + "/music/", p)); }
        if (what != "music") { Directory.CreateDirectory(dir + "/fx"); Parallel.ForEach(Fx.All().Where(f => f.Id.Contains(only)), po, f => { try { Effect(dir + "/fx/", f); } catch (Exception e) { Console.WriteLine($"FAILED {f.Id}: {e.Message} {e.StackTrace.Split('\n')[0]}"); } }); }
    }
    /// <summary>Numbers for ears that are not there: loudness, peak, where the energy sits, the biggest jump between two samples, how it starts and ends.</summary>
    static void Meter(string dir, string only)
    {
        Console.WriteLine("file                       sec  LUFS  peak | <150  -500  -2k   -6k   >6k (dB of the whole) | jump  first  last");
        foreach (var f in Directory.GetFiles(dir, "*.wav", SearchOption.AllDirectories).Where(f => f.Contains(only)).OrderBy(f => f))
        {
            var b = File.ReadAllBytes(f); int c = BitConverter.ToInt16(b, 22), n = (b.Length - 44) / 4 / c; var ch = new float[c][]; for (int j = 0; j < c; j++) { ch[j] = new float[n]; for (int i = 0; i < n; i++) ch[j][i] = BitConverter.ToSingle(b, 44 + (i * c + j) * 4); }
            float[] cut = { 150, 500, 2000, 6000 }; var e = new double[5]; double all = 1e-12; float jump = 0, pk = ch.Max(D.Peak); var x = ch[0]; var v = new Svf[4]; var w = new Svf[4];
            for (int i = 0; i < n; i++) { float r = x[i]; all += r * r; if (i > 0) jump = MathF.Max(jump, MathF.Abs(x[i] - x[i - 1])); for (int k = 0; k < 4; k++) { v[k].Run(r, cut[k], .7f); float lo = v[k].Lo; e[k] += lo * lo; r = v[k].Hi; } e[4] += r * r; }
            string S(double q) => (10 * Math.Log10(q / all + 1e-9)).ToString("0").PadLeft(5); Console.WriteLine($"{Path.GetFileNameWithoutExtension(f),-24} {n / (float)D.SR,5:0.0} {D.Lufs(ch, n > D.SR * 9),5:0.0} {20 * MathF.Log10(pk),5:0.0} |{S(e[0])} {S(e[1])} {S(e[2])} {S(e[3])} {S(e[4])} | {jump / MathF.Max(pk, 1e-6f),4:0.00} {x[0],6:0.0000} {x[n - 1],6:0.0000}");
        }
    }
    static uint Seed(string s) { uint h = 2166136261; foreach (char c in s) h = (h ^ c) * 16777619; return h; }
    static void Music(string dir, Piece p)
    {
        var st = new Stem[p.Stems.Length]; Parallel.For(0, st.Length, i => { var d = p.Stems[i]; var s = new Stem(p.Loops ? (float)p.Len : p.Len, p.Tail, Seed(p.Name + d.n), d.room, d.wet); d.play(new Pen { P = p, S = s, G = s.G, Tonic = p.Tonic, Minor = p.Minor }); s.Finish(); st[i] = s; });
        int n = st[0].L.Length; var L = new float[n]; var R = new float[n];
        for (int i = 0; i < st.Length; i++) { float g = D.Db(p.Stems[i].lufs - D.Lufs(new[] { st[i].L, st[i].R }, true)); for (int k = 0; k < n; k++) { st[i].L[k] *= g; st[i].R[k] *= g; L[k] += st[i].L[k]; R[k] += st[i].R[k]; } }
        float all = D.Lufs(new[] { L, R }, true), want = st.Length > 1 ? -20 : p.Stems[0].lufs, G = D.Db(want - all), sum = 0;
        for (int i = 0; i < st.Length; i++) { for (int k = 0; k < n; k++) { st[i].L[k] *= G; st[i].R[k] *= G; } float pk = MathF.Max(D.Peak(st[i].L), D.Peak(st[i].R)); D.Limit(new[] { st[i].L, st[i].R }, st.Length > 1 ? .55f : .7f); string f = dir + p.Name + (p.Stems[i].n == "" ? "" : "_" + p.Stems[i].n) + ".wav"; D.Wav(f, new[] { st[i].L, st[i].R }); Console.WriteLine($"{Path.GetFileName(f),-24} {n / (float)D.SR,6:0.0}s loop {(p.Loops ? p.Len : 0),7:0.000}  {D.Lufs(new[] { st[i].L, st[i].R }, true),6:0.0} LUFS  peak before limit {20 * MathF.Log10(pk),5:0.0}"); }
        for (int k = 0; k < n; k++) { L[k] *= G; R[k] *= G; } sum = MathF.Max(D.Peak(L), D.Peak(R)); Console.WriteLine($"  {p.Name}: all stems together {want} LUFS, peak {20 * MathF.Log10(sum):0.0} dB");
    }
    static void Effect(string dir, FxDef f)
    {
        for (int i = 1; i <= f.N; i++)
        {
            var r = new Rng(Seed(f.Id) + (uint)i * 7919); var x = f.Make(r, i - 1); // no rumble below hearing, no direct current
            var hp = new Svf(); for (int k = 0; k < x.Length; k++) x[k] = hp.H(x[k], f.Low, .7f); if (!f.Bed) { int end = x.Length; while (end > 2000 && MathF.Abs(x[end - 1]) < .0006f) end--; Array.Resize(ref x, end); D.Fade(x, .001f, MathF.Min(.08f, x.Length * .1f / D.SR)); }
            float g = D.Db(f.Lufs - D.Lufs(new[] { x }, f.Bed)); for (int k = 0; k < x.Length; k++) x[k] *= g; D.Limit(new[] { x }, .7f); if (f.Bed) D.Bed(x, 1.5f); D.Wav(dir + f.Id + (f.N > 1 ? "_" + i : "") + ".wav", new[] { x });
        }
    }
}
sealed class FxDef { public string Id; public int N; public float Lufs, Low; public bool Bed; public Func<Rng, int, float[]> Make; }
