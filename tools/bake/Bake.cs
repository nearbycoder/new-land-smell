using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

/// A finished part: welded corners in Unity's left-handed space.
sealed class Baked { public string Node, Mat; public Vector3 Pivot; public Vector3[] P, N; public float[] Ao; public uint[] Dye; public int[] I; }

static class Bake
{
    const string Version = "12";
    const int RayCount = 64;
    static readonly HashSet<string> Clear = new() { "glass", "water", "foam" };       // these let the sky through, so they shade nothing

    public static int Run(string root, string[] args)
    {
        string src = Path.Combine(root, "build/models"), dst = Path.Combine(root, "unity/Assets/Resources/Models"), work = Path.Combine(root, "build/bake-tool/stamps");
        Directory.CreateDirectory(src); Directory.CreateDirectory(dst); Directory.CreateDirectory(work);
        bool force = args.Contains("-f"), check = args.Contains("--check"); var names = args.Where(a => !a.StartsWith('-')).ToList();
        if (check) return Check(dst, names);
        bool some = names.Count > 0; if (!some) names = Directory.GetFiles(src, "*.bsm").Select(Path.GetFileNameWithoutExtension).Order().ToList();
        var far = Words(Path.Combine(root, "models/far.txt")); var slim = Slim(Path.Combine(root, "models/slim.txt")); var floats = Words(Path.Combine(root, "models/float.txt")); var pivots = Pivots(root); int bad = 0, done = 0, same = 0; var said = new object();
        Parallel.ForEach(names, new ParallelOptions { MaxDegreeOfParallelism = 6 }, name =>
        {
            var log = new StringBuilder();
            try
            {
                var file = Path.Combine(src, name + ".bsm"); if (!File.Exists(file)) throw new InvalidDataException($"{name}: no {file}");
                bool wantFar = far.Contains(name) && !File.Exists(Path.Combine(src, name + "_far.bsm")); var pv = pivots.TryGetValue(name, out var x) ? x : new(); var stamp = Path.Combine(work, name);
                string key = Version + Convert.ToHexString(SHA1.HashData(File.ReadAllBytes(file))) + string.Join(";", pv.OrderBy(k => k.Key, StringComparer.Ordinal).Select(k => k.Key + k.Value)) + wantFar + floats.Contains(name) + (slim.TryGetValue(name, out int most) ? ";slim" + most : "");
                string o = Path.Combine(dst, name + ".bytes"), of = Path.Combine(dst, name + "_far.bytes");
                if (!force && !some && File.Exists(o) && (!wantFar || File.Exists(of)) && File.Exists(stamp) && File.ReadAllText(stamp) == key) { Interlocked.Increment(ref same); return; }
                var m = Model.Load(file); var parts = Make(m, pv, log); bool stands = m.Stands && !floats.Contains(name.EndsWith("_far") ? name[..^4] : name); var f = wantFar ? Far.Make(Seen(parts, m), 0.15 * m.Tris) : null; if (most > 0) parts = Trim(parts, m, most, log); Finish(parts, m, stands); Save(o, parts, root);
                log.Insert(0, $"{name}: {m.Tris} tris, {m.Verts} -> {parts.Sum(p => p.P.Length)} corners, {parts.Count} parts, {new FileInfo(o).Length / 1024} KB");
                if (f != null) { Finish(f, m, stands); Save(of, f, root); log.Append($"; far {f.Sum(p => p.I.Length / 3)} tris, {new FileInfo(of).Length / 1024} KB"); }
                File.WriteAllText(stamp, key); Interlocked.Increment(ref done);
            }
            catch (Exception e) when (e is InvalidDataException || e is IOException) { Interlocked.Increment(ref bad); log.Append("FAILED " + e.Message); }
            lock (said) Console.WriteLine(log);
        });
        Console.WriteLine($"baked {done}, unchanged {same}, failed {bad}"); return bad > 0 ? 1 : 0;
    }

    /// models/slim.txt: `<model> <most triangles>`. What nobody can see goes first (only in models that do not move), then the flattest edges.
    static Dictionary<string, int> Slim(string f) => File.Exists(f) ? File.ReadAllLines(f).Select(l => l.Split('#')[0].Split((char[])null, StringSplitOptions.RemoveEmptyEntries)).Where(w => w.Length > 1).ToDictionary(w => w[0], w => int.Parse(w[1], CultureInfo.InvariantCulture)) : new();
    static List<Baked> Trim(List<Baked> parts, Model m, int most, StringBuilder log)
    {
        int Count(List<Baked> l) => l.Sum(p => p.I.Length / 3); int was = Count(parts); var r = parts; if (parts.All(p => p.Node == "root")) r = Seen(parts, m, true); int seen = Count(r); if (seen > most) r = Far.Make(r, most); log.Append($"; slim {was} -> {seen} seen -> {Count(r)}"); return r;
    }

    static HashSet<string> Words(string f) => File.Exists(f) ? File.ReadAllLines(f).Select(l => l.Split('#')[0]).SelectMany(l => l.Split((char[])null, StringSplitOptions.RemoveEmptyEntries)).ToHashSet() : new();

    static Dictionary<string, Dictionary<string, Vector3>> Pivots(string root)
    {
        var all = new Dictionary<string, Dictionary<string, Vector3>>(); var dir = Path.Combine(root, "models/pivots"); if (!Directory.Exists(dir)) return all;
        foreach (var f in Directory.GetFiles(dir, "*.txt").Order())
            foreach (var line in File.ReadAllLines(f))
            {
                var w = line.Split('#')[0].Split(new[] { ' ', '\t', ',' }, StringSplitOptions.RemoveEmptyEntries); if (w.Length == 0) continue; float[] v = new float[3];
                if (w.Length < 5 || !Enumerable.Range(0, 3).All(i => float.TryParse(w[i + 2], NumberStyles.Float, CultureInfo.InvariantCulture, out v[i]))) { Console.WriteLine($"{Path.GetFileName(f)}: cannot read \"{line}\""); continue; }
                if (!all.TryGetValue(w[0], out var m)) all[w[0]] = m = new(); m[w[1]] = new Vector3(v[0], v[1], v[2]);
            }
        return all;
    }

    /// Parts of the same node and material become one; corners are welded; the openness is fitted to samples all over the surface.
    static List<Baked> Make(Model m, Dictionary<string, Vector3> pivots, StringBuilder log)
    {
        var outp = new List<Baked>(); var missing = new List<string>();
        foreach (var group in m.Parts.GroupBy(p => (p.Node, p.Mat)))
        {
            Vector3 lo = new(float.MaxValue), hi = new(float.MinValue); foreach (var p in group) foreach (var i in p.I) { lo = Vector3.Min(lo, p.P[i]); hi = Vector3.Max(hi, p.P[i]); }
            Vector3 sc = (hi - lo) / 65535f; var weld = new Dictionary<(int, int, int, int, uint), int>(); var P = new List<Vector3>(); var N = new List<Vector3>(); var D = new List<uint>(); var I = new List<int>();
            int Q(float v, float o, float s) => s > 0 ? (int)MathF.Round((v - o) / s) : 0;
            var t = new int[3];
            foreach (var p in group)
                for (int i = 0; i < p.I.Length; i += 3)
                {
                    Vector3 a = p.P[p.I[i]], g = Vector3.Cross(p.P[p.I[i + 1]] - a, p.P[p.I[i + 2]] - a); if (g.Length() < 1e-12f) continue; g = Vector3.Normalize(g);
                    for (int k = 0; k < 3; k++)
                    {
                        int j = p.I[i + k]; Vector3 v = p.P[j], n = p.N[j] == Vector3.Zero ? g : p.N[j]; int nk = Pack(n);
                        var key = (Q(v.X, lo.X, sc.X), Q(v.Y, lo.Y, sc.Y), Q(v.Z, lo.Z, sc.Z), nk, p.Dye[j]);
                        if (!weld.TryGetValue(key, out t[k])) { t[k] = weld[key] = P.Count; P.Add(v); N.Add(n); D.Add(p.Dye[j]); }
                    }
                    if (t[0] == t[1] || t[1] == t[2] || t[0] == t[2]) continue; I.Add(t[0]); I.Add(t[1]); I.Add(t[2]);
                }
            if (I.Count == 0) continue;
            var node = group.Key.Node; Vector3 pivot = Vector3.Zero; if (node != "root" && !pivots.TryGetValue(node, out pivot) && !missing.Contains(node)) missing.Add(node);
            var b = new Baked { Node = node, Mat = group.Key.Mat, Pivot = pivot, P = P.ToArray(), N = N.ToArray(), Dye = D.ToArray(), I = I.ToArray() };
            outp.Add(b);
        }
        if (missing.Count > 0) log.Append("; NO PIVOT for " + string.Join(" ", missing));
        foreach (var k in pivots.Keys) if (!outp.Any(o => o.Node == k)) log.Append($"; pivot for {k}, but no such node");
        return outp;
    }

    /// Only the triangles that something far away and not below can see: undersides, insides and buried ends need no triangles there.
    static List<Baked> Seen(List<Baked> parts, Model m, bool near = false)
    {
        float eps = MathF.Max(2e-5f, (m.Max - m.Min).Length() * 2e-4f); var block = new List<Vector3>(); foreach (var p in parts) if (!Clear.Contains(p.Mat)) foreach (var i in p.I) block.Add(p.P[i]);
        if (block.Count == 0) return parts; var bvh = new Bvh(block.ToArray()); var res = new List<Baked>();
        foreach (var p in parts)
        {
            var keep = new bool[p.I.Length / 3];
            Parallel.For(0, keep.Length, t =>
            {
                Vector3 a = p.P[p.I[t * 3]], b = p.P[p.I[t * 3 + 1]], c = p.P[p.I[t * 3 + 2]], n = Vector3.Normalize(Vector3.Cross(b - a, c - a)); if (!float.IsFinite(n.X)) return; int seen = 0;
                for (int s = 0; s < (near ? 72 : 7) && !keep[t]; s++)
                {
                    float u = s == 0 ? 1f / 3 : s < 4 ? (s == 1 ? 0.8f : 0.1f) : (s == 4 ? 0.1f : 0.45f), v = s == 0 ? 1f / 3 : s < 4 ? (s == 2 ? 0.8f : 0.1f) : (s == 5 ? 0.1f : 0.45f); if (s >= 7) { u = Rays.Frac(s * 0.7548777f); v = Rays.Frac(s * 0.5698403f); if (u + v > 1) { u = 1 - u; v = 1 - v; } } Vector3 o = a * (1 - u - v) + b * u + c * v + n * eps; float ra = Rays.Hash(t, s), rb = Rays.Hash(s + 31, t);
                    for (int i = near ? s % 3 : 0; i < 40; i += near ? 3 : 1) { var d = Rays.Cos(n, (i + ra) / 40, Rays.Frac(i * 0.61803399f + rb)); if (d.Y < (near ? -0.3f : -0.08f)) continue; bvh.Hit(o, d, 1e6f, out int k, out _, out _, true); if (k < 0 && ++seen >= (near ? 1 : 2)) { keep[t] = true; break; } }
                }
            });
            var I = new List<int>(); for (int t = 0; t < keep.Length; t++) if (keep[t]) { I.Add(p.I[t * 3]); I.Add(p.I[t * 3 + 1]); I.Add(p.I[t * 3 + 2]); }
            if (I.Count > 0) res.Add(new Baked { Node = p.Node, Mat = p.Mat, Pivot = p.Pivot, P = p.P, N = p.N, Dye = p.Dye, I = I.ToArray() });
        }
        return res;
    }

    /// Openness for every corner, then from right-handed to left-handed: x turns round, and so does the winding.
    static void Finish(List<Baked> parts, Model m, bool stands)
    {
        float size = MathF.Max(m.Size.X, MathF.Max(m.Size.Y, m.Size.Z)), reach = Math.Clamp(size * 0.5f, 0.05f, 1.5f), eps = MathF.Max(2e-5f, size * 3e-4f);
        var block = new List<Vector3>(); foreach (var p in parts) if (!Clear.Contains(p.Mat)) foreach (var i in p.I) block.Add(p.P[i]);
        var bvh = block.Count > 0 ? new Bvh(block.ToArray()) : null; foreach (var b in parts) b.Ao = Light(b, bvh, reach, eps, stands);
        foreach (var b in parts)
        {
            for (int i = 0; i < b.P.Length; i++) { b.P[i].X = -b.P[i].X; b.N[i].X = -b.N[i].X; }
            for (int i = 0; i < b.I.Length; i += 3) (b.I[i + 1], b.I[i + 2]) = (b.I[i + 2], b.I[i + 1]);
            b.Pivot.X = 0 - b.Pivot.X;
        }
    }

    static int Pack(Vector3 n) { n = Vector3.Normalize(n) * 127; return ((int)MathF.Round(n.X) & 255) | ((int)MathF.Round(n.Y) & 255) << 8 | ((int)MathF.Round(n.Z) & 255) << 16; }

    /// Openness by corner. Samples are spread over every triangle and the corner values are the ones that, blended across the triangles, come closest to them (least squares),
    /// so a big wall is not darkened by one buried corner. What is under the ground or inside something else does not count.
    static float[] Light(Baked b, Bvh bvh, float reach, float eps, bool stands)
    {
        int n = b.P.Length, tris = b.I.Length / 3; var ao = new float[n]; if (bvh == null) { Array.Fill(ao, 1); return ao; }
        var same = new Dictionary<(Vector3, int), int>(); var g = new int[n]; for (int i = 0; i < n; i++) { var k = (b.P[i], Pack(b.N[i])); if (!same.TryGetValue(k, out g[i])) same[k] = g[i] = same.Count; } int un = same.Count;
        (float, float) See(Vector3 p, Vector3 nn, int seed)
        {
            float a = Rays.Hash(seed, 17), c = Rays.Hash(seed, 91), sum = 0; int inside = 0;
            for (int i = 0; i < RayCount; i++)
            {
                Vector3 d = Rays.Cos(nn, (i + a) / RayCount, Rays.Frac(i * 0.61803399f + c)); float t = reach; if (stands && p.Y > 0 && d.Y < -1e-5f) t = MathF.Min(t, -p.Y / d.Y);
                float h = bvh.Hit(p, d, t, out int k, out _, out _); if (k >= 0 && bvh.Behind(k, d)) inside++; sum += h >= reach ? 1 : h * h / (reach * reach);
            }
            float seen = inside > RayCount * 0.45f || stands && p.Y < -0.01f ? 0.002f : 1; return (sum / RayCount, seen);
        }
        var at = new int[tris + 1]; var area = new float[tris];
        for (int t = 0; t < tris; t++) { Vector3 p = b.P[b.I[t * 3]]; area[t] = Vector3.Cross(b.P[b.I[t * 3 + 1]] - p, b.P[b.I[t * 3 + 2]] - p).Length() * 0.5f; at[t + 1] = at[t] + Math.Clamp(3 + (int)(area[t] / (reach * reach * 0.03f)), 3, 32); }
        int total = at[tris]; var y = new float[total]; var w = new float[total]; var bu = new Vector3[total];
        Parallel.For(0, tris, t =>
        {
            int i0 = b.I[t * 3], i1 = b.I[t * 3 + 1], i2 = b.I[t * 3 + 2], cnt = at[t + 1] - at[t]; Vector3 geo = Vector3.Normalize(Vector3.Cross(b.P[i1] - b.P[i0], b.P[i2] - b.P[i0]));
            for (int s = 0; s < cnt; s++)
            {
                float u = Rays.Frac(0.5f + (s + 1) * 0.7548777f), v = Rays.Frac(0.5f + (s + 1) * 0.5698403f); if (u + v > 1) { u = 1 - u; v = 1 - v; } var c = new Vector3(1 - u - v, u, v);
                Vector3 p = b.P[i0] * c.X + b.P[i1] * c.Y + b.P[i2] * c.Z, nn = b.N[i0] * c.X + b.N[i1] * c.Y + b.N[i2] * c.Z, q = p + geo * eps; nn = nn.Length() > 1e-4f ? Vector3.Normalize(nn) : geo;
                for (int k = 0; k < 3; k++) { int j = k == 0 ? i0 : k == 1 ? i1 : i2; float e = Vector3.Dot(p - b.P[j], b.N[j]); if (e < 0) q -= b.N[j] * (e * (k == 0 ? c.X : k == 1 ? c.Y : c.Z)); }
                var (o, seen) = See(q, nn, at[t] + s); y[at[t] + s] = o; w[at[t] + s] = seen * area[t] / cnt + 1e-12f; bu[at[t] + s] = c;
            }
        });
        var direct = new float[un]; var hold = new double[un]; var rep = new int[un]; for (int i = 0; i < n; i++) rep[g[i]] = i;
        Parallel.For(0, un, i => { int j = rep[i]; var (o, seen) = See(b.P[j] + b.N[j] * eps, b.N[j], i * 7 + 3); direct[i] = o; hold[i] = seen; });
        var around = new double[un]; for (int t = 0; t < tris; t++) for (int k = 0; k < 3; k++) around[g[b.I[t * 3 + k]]] += area[t] / 3;
        // conjugate gradients on the normal equations
        var x = new double[un]; var r = new double[un]; var dg = new double[un]; var dir = new double[un]; var ap = new double[un];
        for (int i = 0; i < un; i++) { hold[i] = hold[i] * around[i] * 0.06 + around[i] * 1e-4 + 1e-13; x[i] = direct[i]; dg[i] = hold[i]; }
        void Mul(double[] v, double[] o) { for (int i = 0; i < un; i++) o[i] = hold[i] * v[i]; for (int t = 0; t < tris; t++) { int i0 = g[b.I[t * 3]], i1 = g[b.I[t * 3 + 1]], i2 = g[b.I[t * 3 + 2]]; for (int s = at[t]; s < at[t + 1]; s++) { var c = bu[s]; double f = w[s] * (c.X * v[i0] + c.Y * v[i1] + c.Z * v[i2]); o[i0] += c.X * f; o[i1] += c.Y * f; o[i2] += c.Z * f; } } }
        Mul(x, ap); for (int i = 0; i < un; i++) r[i] = hold[i] * direct[i] - ap[i];
        for (int t = 0; t < tris; t++) for (int s = at[t]; s < at[t + 1]; s++) for (int k = 0; k < 3; k++) { int i = g[b.I[t * 3 + k]]; double c = k == 0 ? bu[s].X : k == 1 ? bu[s].Y : bu[s].Z; r[i] += w[s] * c * y[s]; dg[i] += w[s] * c * c; }
        double rz = 0; for (int i = 0; i < un; i++) { dir[i] = r[i] / dg[i]; rz += r[i] * dir[i]; }
        for (int it = 0; it < 40 && rz > 1e-18; it++)
        {
            Mul(dir, ap); double q = 0; for (int i = 0; i < un; i++) q += dir[i] * ap[i]; if (q <= 0) break; double al = rz / q, rn = 0;
            for (int i = 0; i < un; i++) { x[i] += al * dir[i]; r[i] -= al * ap[i]; rn += r[i] * r[i] / dg[i]; } double be = rn / rz; rz = rn; for (int i = 0; i < un; i++) dir[i] = r[i] / dg[i] + be * dir[i];
        }
        for (int i = 0; i < n; i++) ao[i] = (float)Math.Clamp(x[g[i]], 0, 1); return ao;
    }

    static void Save(string path, List<Baked> parts, string root)
    {
        var o = new MemoryStream(); var w = new BinaryWriter(o); void Str(string s) { w.Write(s.Length); w.Write(Encoding.ASCII.GetBytes(s)); } void Vec(Vector3 v) { w.Write(v.X); w.Write(v.Y); w.Write(v.Z); }
        Str("NLM1"); w.Write(parts.Count);
        foreach (var p in parts)
        {
            Vector3 lo = new(float.MaxValue), hi = new(float.MinValue); foreach (var v in p.P) { lo = Vector3.Min(lo, v); hi = Vector3.Max(hi, v); } Vector3 s = hi - lo; ushort Q(float v, float a, float d) => d > 0 ? (ushort)Math.Clamp((int)MathF.Round((v - a) / d * 65535f), 0, 65535) : (ushort)0;
            Str(p.Node); Str(p.Mat); Vec(p.Pivot); w.Write(p.P.Length); Vec(lo); Vec(s);
            for (int i = 0; i < p.P.Length; i++)
            {
                var v = p.P[i]; w.Write(Q(v.X, lo.X, s.X)); w.Write(Q(v.Y, lo.Y, s.Y)); w.Write(Q(v.Z, lo.Z, s.Z)); int n = Pack(p.N[i]); w.Write((byte)n); w.Write((byte)(n >> 8)); w.Write((byte)(n >> 16)); w.Write((byte)MathF.Round(p.Ao[i] * 255));
                uint d = p.Dye[i]; w.Write((byte)(d >> 16)); w.Write((byte)(d >> 8)); w.Write((byte)d); w.Write((byte)(d >> 24));
            }
            w.Write(p.I.Length); bool wide = p.P.Length > 65535; foreach (var i in p.I) if (wide) w.Write(i); else w.Write((ushort)i);
        }
        w.Flush(); var data = o.ToArray(); if (File.Exists(path) && File.ReadAllBytes(path).AsSpan().SequenceEqual(data)) return;       // the same file again would only wake Unity
        var tmp = Path.Combine(root, "build/bake-tool", Path.GetFileName(path) + "." + Environment.ProcessId + ".tmp"); File.WriteAllBytes(tmp, data); File.Move(tmp, path, true);
    }

    /// Reads what Save wrote, the way the game does, and complains about anything odd.
    public static List<Baked> Read(string path)
    {
        var b = File.ReadAllBytes(path); var r = new BinaryReader(new MemoryStream(b)); string Str() { int n = r.ReadInt32(); if (n < 0 || n > 64) throw new InvalidDataException("bad string"); return Encoding.ASCII.GetString(r.ReadBytes(n)); } Vector3 Vec() => new(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
        if (Str() != "NLM1") throw new InvalidDataException("not NLM1"); int parts = r.ReadInt32(); var all = new List<Baked>();
        for (int k = 0; k < parts; k++)
        {
            var p = new Baked { Node = Str(), Mat = Str(), Pivot = Vec() }; int n = r.ReadInt32(); Vector3 lo = Vec(), s = Vec(); p.P = new Vector3[n]; p.N = new Vector3[n]; p.Ao = new float[n]; p.Dye = new uint[n];
            for (int i = 0; i < n; i++)
            {
                p.P[i] = lo + s * new Vector3(r.ReadUInt16(), r.ReadUInt16(), r.ReadUInt16()) / 65535f; p.N[i] = new Vector3(r.ReadSByte(), r.ReadSByte(), r.ReadSByte()) / 127f; p.Ao[i] = r.ReadByte() / 255f;
                uint R = r.ReadByte(), G = r.ReadByte(), B = r.ReadByte(), A = r.ReadByte(); p.Dye[i] = A << 24 | R << 16 | G << 8 | B;
            }
            p.I = new int[r.ReadInt32()]; for (int i = 0; i < p.I.Length; i++) { p.I[i] = n > 65535 ? r.ReadInt32() : r.ReadUInt16(); if ((uint)p.I[i] >= (uint)n) throw new InvalidDataException("index out of range"); }
            all.Add(p);
        }
        if (r.BaseStream.Position != b.Length) throw new InvalidDataException($"{b.Length - r.BaseStream.Position} bytes left over"); return all;
    }

    /// Looks from eight sides, from a little above: the share of what is seen that is a back face with no front face on it, and the part with the most of them.
    static (float, string) Backs(List<Baked> parts)
    {
        var tri = new List<Vector3>(); var of = new List<Baked>(); foreach (var p in parts) for (int i = 0; i < p.I.Length; i++) { tri.Add(p.P[p.I[i]]); if (i % 3 == 0) of.Add(p); }
        var bvh = new Bvh(tri.ToArray()); Vector3 lo = new(float.MaxValue), hi = new(float.MinValue); foreach (var v in tri) { lo = Vector3.Min(lo, v); hi = Vector3.Max(hi, v); } Vector3 c = (lo + hi) / 2; float r = (hi - lo).Length() / 2, eps = r * 1e-3f; int hits = 0; var backs = new Dictionary<Baked, int>();
        for (int a = 0; a < 8; a++)
        {
            float f = a * MathF.PI / 4 + 0.3f; Vector3 b = Vector3.Normalize(new Vector3(MathF.Sin(f), 0.6f, MathF.Cos(f))), x = Vector3.Normalize(Vector3.Cross(b, Vector3.UnitY)), y = Vector3.Cross(x, b);
            for (int i = 0; i < 48; i++) for (int j = 0; j < 48; j++) { Vector3 o = c + b * (r * 2) + x * (r * (i / 23.5f - 1)) + y * (r * (j / 23.5f - 1)); float front = bvh.Hit(o, -b, r * 5, out int k, out _, out _, false, true), any = bvh.Hit(o, -b, r * 5, out int t, out _, out _); if (t < 0) continue; hits++; if (any < front - eps) backs[of[t]] = backs.GetValueOrDefault(of[t]) + 1; }
        }
        if (hits == 0 || backs.Count == 0) return (0, ""); var w = backs.MaxBy(k => k.Value).Key; return (backs.Values.Sum() / (float)hits, w.Node + "/" + w.Mat);
    }

    static int Check(string dir, List<string> names)
    {
        int bad = 0; long tris = 0, bytes = 0; var files = Directory.GetFiles(dir, "*.bytes").Where(f => names.Count == 0 || names.Contains(Path.GetFileNameWithoutExtension(f))).Order().ToList();
        foreach (var f in files)
        {
            var name = Path.GetFileNameWithoutExtension(f);
            try
            {
                var parts = Read(f); int t = 0, turned = 0; double ao = 0; int n = 0; var odd = parts.Where(p => !Mat.All.ContainsKey(p.Mat)).Select(p => p.Mat).Distinct().ToList(); bytes += new FileInfo(f).Length;
                foreach (var p in parts)
                {
                    for (int i = 0; i < p.I.Length; i += 3) { t++; Vector3 a = p.P[p.I[i]], g = Vector3.Cross(p.P[p.I[i + 1]] - a, p.P[p.I[i + 2]] - a), m = p.N[p.I[i]] + p.N[p.I[i + 1]] + p.N[p.I[i + 2]]; if (Vector3.Dot(g, m) < -0.05f * g.Length()) turned++; }
                    foreach (var x in p.Ao) { ao += x; n++; } foreach (var x in p.N) if (MathF.Abs(x.Length() - 1) > 0.05f) throw new InvalidDataException("a normal is not a unit long");
                }
                tris += t; if (t == 0) throw new InvalidDataException("empty"); string say = (turned > t * 0.02 ? $" {turned} of {t} tris wound against their normals;" : "") + (odd.Count > 0 ? " unknown material " + string.Join(" ", odd) + ";" : "") + (ao / n < 0.2 ? $" very dark, mean AO {ao / n:0.00};" : ""); var (behind, worst) = Backs(parts); if (behind > 0.04f) say += $" {behind * 100:0} % of what is seen from around are back faces, most of them {worst};";
                if (say != "") Console.WriteLine($"{name}:{say}");
            }
            catch (Exception e) when (e is InvalidDataException || e is IOException) { bad++; Console.WriteLine($"{name}: BROKEN, {e.Message}"); }
        }
        Console.WriteLine($"checked {files.Count} files, {tris} tris, {bytes / 1024} KB, {bad} broken"); return bad > 0 ? 1 : 0;
    }
}
