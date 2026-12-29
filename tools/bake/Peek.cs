using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;

/// The viewer: every model from the front at the game's angle and from behind, with sun, sky and grid.
static class Peek
{
    const int Cell = 600, Bar = 34;

    sealed class Scene
    {
        public Model M; public Bvh B; public Vector3[] N, P, Col; public Mat[] Mats; public float[] Ao; public float Reach, Eps, Floor; public bool Under; public int Turned; public List<string> Odd = new();
        public Scene(Model m, bool clay)
        {
            M = m; int n = m.Tris; P = new Vector3[n * 3]; N = new Vector3[n * 3]; Col = new Vector3[n * 3]; Mats = new Mat[n]; int t = 0; if (m.Parts.All(p => p.Ao != null)) Ao = new float[n * 3];
            foreach (var p in m.Parts)
            {
                if (!Mat.All.TryGetValue(p.Mat, out var mat)) { mat = Mat.Unknown; if (!Odd.Contains(p.Mat)) Odd.Add(p.Mat); }
                for (int i = 0; i < p.I.Length; i += 3, t++)
                {
                    Mats[t] = clay ? Mat.All["paper"] : mat;
                    for (int k = 0; k < 3; k++)
                    {
                        int j = p.I[i + k]; P[t * 3 + k] = p.P[j]; N[t * 3 + k] = p.N[j]; uint d = p.Dye[j];
                        Col[t * 3 + k] = Vector3.Lerp(mat.Base, Mat.Lin((int)(d & 0xFFFFFF)), (d >> 24) / 255f); if (clay) Col[t * 3 + k] = new Vector3(0.72f); if (Ao != null) Ao[t * 3 + k] = p.Ao[j];
                    }
                    var g = Vector3.Cross(P[t * 3 + 1] - P[t * 3], P[t * 3 + 2] - P[t * 3]);
                    if (Vector3.Dot(g, N[t * 3] + N[t * 3 + 1] + N[t * 3 + 2]) < -1e-3f * g.Length()) Turned++;
                }
            }
            B = new Bvh(P); float s = MathF.Max(m.Size.X, MathF.Max(m.Size.Y, m.Size.Z));
            Reach = Math.Clamp(s * 0.5f, 0.05f, 1.5f); Eps = MathF.Max(1e-5f, s * 3e-4f); Floor = m.Stands || m.Min.Y >= 0 ? 0 : m.Min.Y; Under = m.Min.Y < -0.01f && Floor == 0;
        }
    }

    static readonly Vector3 Sun = new Vector3(1.0f, 0.86f, 0.66f) * 2.9f, SkyUp = new(0.62f, 0.76f, 1.0f), SkyLow = new(0.95f, 0.88f, 0.80f), Bounce = new(0.42f, 0.38f, 0.34f);
    static Vector3 Sky(Vector3 d) => d.Y > 0 ? Vector3.Lerp(SkyLow, SkyUp, MathF.Sqrt(d.Y)) : Vector3.Lerp(SkyLow, Bounce, MathF.Min(1, -d.Y * 4));
    static readonly Vector3 Card = Mat.Lin(0x9C9C9E);

    static void Draw(Scene s, Pic pic, int ox, int oy, float yaw, float pitch, bool seeUnder)
    {
        float ya = yaw * MathF.PI / 180, pa = pitch * MathF.PI / 180;
        Vector3 back = new(MathF.Sin(ya) * MathF.Cos(pa), MathF.Sin(pa), MathF.Cos(ya) * MathF.Cos(pa)), fwd = -back, right = Vector3.Normalize(Vector3.Cross(fwd, Vector3.UnitY)), up = Vector3.Cross(right, fwd);
        float tan = MathF.Tan(12.5f * MathF.PI / 180), fit = tan * 0.90f; float cut = seeUnder ? float.MinValue : s.Floor - 0.001f;
        Vector3 c = (s.M.Min + s.M.Max) * 0.5f; float dist = 1;
        for (int pass = 0; pass < 5; pass++)            // the closest place from which everything fits, and the middle of what is seen
        {
            dist = 0.02f; foreach (var p in s.P) { if (p.Y < cut) continue; var q = p - c; float z = Vector3.Dot(q, fwd); dist = MathF.Max(dist, MathF.Max(MathF.Abs(Vector3.Dot(q, right)), MathF.Abs(Vector3.Dot(q, up))) / fit - z); }
            float x0 = 9, x1 = -9, y0 = 9, y1 = -9; foreach (var p in s.P) { if (p.Y < cut) continue; var q = p - c; float z = 1 / (Vector3.Dot(q, fwd) + dist), x = Vector3.Dot(q, right) * z, y = Vector3.Dot(q, up) * z; x0 = MathF.Min(x0, x); x1 = MathF.Max(x1, x); y0 = MathF.Min(y0, y); y1 = MathF.Max(y1, y); }
            c += (right * (x0 + x1) + up * (y0 + y1)) * (0.5f * dist);
        }
        Vector3 eye = c - fwd * dist, sun = Vector3.Normalize(-right * 0.75f + Vector3.UnitY * 1.05f + new Vector3(back.X, 0, back.Z) * 0.62f);
        Vector3 sx = Vector3.Normalize(Vector3.Cross(sun, Vector3.UnitY)), sy = Vector3.Cross(sx, sun);
        float px = 2 * tan / Cell, size = MathF.Max(s.M.Size.X, MathF.Max(s.M.Size.Y, s.M.Size.Z));

        float Lit(Vector3 o, float a, float b)
        {
            float sum = 0; for (int i = 0; i < 2; i++) { float r = MathF.Sqrt(Rays.Frac(a + i * 0.5f)) * 0.03f, f = Rays.Frac(b + i * 0.618f) * MathF.Tau; s.B.Hit(o, Vector3.Normalize(sun + sx * (r * MathF.Cos(f)) + sy * (r * MathF.Sin(f))), 1e6f, out int t, out _, out _, true); if (t < 0) sum += 0.5f; }
            return sum;
        }
        float Line(float x, float w, float step, float thick) { float d = MathF.Abs(Rays.Frac(x / step + 0.5f) - 0.5f) * step; return Math.Clamp((thick + w - d) / w, 0, 1) * MathF.Min(1, step / (w * 4)); }
        Vector3 Ground(Vector3 o, Vector3 d, float t, float a, float b)
        {
            Vector3 p = o + d * t; p.Y = s.Floor; float w = t * px * 0.5f / MathF.Max(0.15f, -d.Y);
            float g = MathF.Max(Line(p.X, w, 1, size * 0.0012f), Line(p.Z, w, 1, size * 0.0012f)) * 0.55f; if (size < 2.5f) g = MathF.Max(g, MathF.Max(Line(p.X, w, 0.1f, 0), Line(p.Z, w, 0.1f, 0)) * 0.18f);
            Vector3 q = p + new Vector3(0, s.Eps, 0); float near = Vector3.Distance(p, c) / (size + 0.01f), ao = near < 2.5f ? Rays.Open(s.B, q, Vector3.UnitY, s.Reach, 5, a, b, false) : 1;
            Vector3 col = Card * (1 - g * 0.6f) * (Sun * (sun.Y * Lit(q, a, b) * 0.32f) + SkyUp * (0.42f * ao)); return Vector3.Lerp(col, SkyLow * 0.62f, Math.Clamp((near - 3) / 9, 0, 1));
        }
        Vector3 Shade(Vector3 o, Vector3 d, float a, float b)
        {
            float t = s.B.Hit(o, d, 1e6f, out int k, out float u, out float v, false, true), tb = s.B.Hit(o, d, t, out int kb, out float ub, out float vb), tg = d.Y < -1e-6f && o.Y > s.Floor ? (s.Floor - o.Y) / d.Y : float.MaxValue;
            if (kb >= 0 && tb < t - s.Eps * 4) { t = tb; k = kb; u = ub; v = vb; }          // a back face with no front face lying on it
            if (k < 0) return tg < 1e6f ? Ground(o, d, tg, a, b) : SkyLow * 0.62f;
            Vector3 p = o + d * t, g = Vector3.Normalize(Vector3.Cross(s.P[k * 3 + 1] - s.P[k * 3], s.P[k * 3 + 2] - s.P[k * 3])), col;
            if (Vector3.Dot(g, d) > 0) col = new Vector3(1, 0, 0.8f) * (0.35f - 0.55f * MathF.Min(0, Vector3.Dot(g, fwd) * -1));
            else
            {
                float w = 1 - u - v; Vector3 n = s.N[k * 3] * w + s.N[k * 3 + 1] * u + s.N[k * 3 + 2] * v; n = n.LengthSquared() > 1e-6f ? Vector3.Normalize(n) : g;
                Vector3 alb = s.Col[k * 3] * w + s.Col[k * 3 + 1] * u + s.Col[k * 3 + 2] * v; Mat m = s.Mats[k];
                if (m.Glow >= 1) { float face = MathF.Max(0, -Vector3.Dot(n, d)); col = alb * (m.Glow * (0.75f + 0.6f * face)); }
                else
                {
                    bool fl = s.Floor > s.M.Min.Y - 1e-4f || s.M.Stands; Vector3 q = p + g * s.Eps;
                    for (int i = 0; i < 3; i++) { Vector3 vn = s.N[k * 3 + i]; float e = Vector3.Dot(p - s.P[k * 3 + i], vn); if (e < 0) q -= vn * (e * (i == 0 ? w : i == 1 ? u : v)); }     // start on the round surface the normals describe, so facets do not shade themselves
                    float nl0 = Vector3.Dot(n, sun), lit = nl0 > 0 ? Lit(q, a, b) : 0, nl = MathF.Max(0, Vector3.Dot(n, sun)), ao = s.Ao != null ? s.Ao[k * 3] * w + s.Ao[k * 3 + 1] * u + s.Ao[k * 3 + 2] * v : Rays.Open(s.B, q, n, s.Reach, 6, a, b, fl);
                    Vector3 amb = Vector3.Lerp(Bounce, SkyUp, n.Y * 0.5f + 0.5f) * (ao * 0.62f), r = Vector3.Reflect(d, n), h = Vector3.Normalize(sun - d); float fr = MathF.Pow(1 - MathF.Max(0, -Vector3.Dot(n, d)), 5);
                    col = alb * (1 - m.Metal * 0.75f) * (Sun * (nl * lit * 0.36f) + amb);
                    float spec = m.Spec * (m.Gloss + 8) / 25f * MathF.Pow(MathF.Max(0, Vector3.Dot(n, h)), m.Gloss) * nl * lit; Vector3 tint = Vector3.Lerp(Vector3.One, alb * 1.4f, m.Metal);
                    col += tint * Sun * (spec * 0.30f) + tint * Sky(r) * ((m.Spec * 0.55f + (1 - m.Spec) * fr * MathF.Min(0.5f, m.Spec * 4)) * (0.35f + 0.65f * ao));
                    col += alb * (m.Glow + m.Clear * 0.35f * MathF.Max(0, 0.6f + 0.4f * Vector3.Dot(-n, sun)));
                }
            }
            if (tg < t) col = Vector3.Lerp(Ground(o, d, tg, a, b), col, seeUnder ? 0.55f : 0);
            return col;
        }
        static float Enc(float c) { c = MathF.Max(0, c); if (c > 0.7f) c = 0.7f + 0.3f * (1 - MathF.Exp(-(c - 0.7f) / 0.3f)); return (c <= 0.0031308f ? c * 12.92f : 1.055f * MathF.Pow(c, 1 / 2.4f) - 0.055f) * 255 + 0.5f; }
        Parallel.For(0, Cell, y =>
        {
            for (int x = 0; x < Cell; x++)
            {
                Vector3 sum = Vector3.Zero; float ra = Rays.Hash(x + ox, y + oy), rb = Rays.Hash(y + 7919 + oy, x + ox);
                for (int k = 0; k < 4; k++)
                {
                    float fx = (x + (k & 1) * 0.5f + 0.25f) * px - tan, fy = tan - (y + (k >> 1) * 0.5f + 0.25f) * px;
                    var l = Shade(eye, Vector3.Normalize(fwd + right * fx + up * fy), Rays.Frac(ra + k * 0.25f), Rays.Frac(rb + k * 0.1545f)); sum += Vector3.Min(l, new Vector3(1.6f));
                }
                sum *= 0.25f; pic.Set(ox + x, oy + y, (int)Enc(sum.X) << 16 | (int)Enc(sum.Y) << 8 | (int)Enc(sum.Z));
            }
        });
    }

    public static int Run(string root, string[] args)
    {
        string dir = Path.Combine(root, "build/models"), outName = null; bool clay = false; var names = new List<string>();
        for (int i = 0; i < args.Length; i++) if (args[i] == "-o" && i + 1 < args.Length) outName = args[++i]; else if (args[i] == "--clay") clay = true; else names.Add(args[i]);
        if (names.Count == 0) { Console.WriteLine("usage: tools/peek.sh [-o picture] [--clay] <name or file.bsm>...   draws build/peek/<names>.png. In build/models: " + string.Join(" ", Directory.GetFiles(dir, "*.bsm").Select(Path.GetFileNameWithoutExtension).Order())); return 2; }
        var scenes = new List<Scene>(); int bad = 0;
        foreach (var n in names)
        {
            var f = n.EndsWith(".bsm") || n.Contains('/') ? n : Path.Combine(dir, n + ".bsm"); if (!File.Exists(f) && File.Exists(Path.Combine(root, "unity/Assets/Resources/Models", n + ".bytes"))) f = Path.Combine(root, "unity/Assets/Resources/Models", n + ".bytes"); if (!File.Exists(f)) { Console.Error.WriteLine($"no {f}"); bad++; continue; }
            try { scenes.Add(new Scene(f.EndsWith(".bytes") ? Model.Of(f) : Model.Load(f), clay)); } catch (InvalidDataException e) { Console.Error.WriteLine(e.Message); bad++; }
        }
        if (scenes.Count == 0) return 1;
        int cols = scenes.Count <= 3 ? 1 : 2, rows = (scenes.Count + cols - 1) / cols; var pic = new Pic(cols * Cell * 2, rows * (Cell + Bar)); pic.Fill(0, 0, pic.W, pic.H, 0x202024);
        for (int i = 0; i < scenes.Count; i++)
        {
            var s = scenes[i]; int x = i % cols * Cell * 2, y = i / cols * (Cell + Bar); Vector3 z = s.M.Size;
            Draw(s, pic, x, y + Bar, 32, 33, false); Draw(s, pic, x + Cell, y + Bar, 205, 14, s.Under); pic.Fill(x + Cell - 1, y + Bar, 1, Cell, 0x202024);
            string info = $"{z.X:0.00} x {z.Y:0.00} x {z.Z:0.00}  Y {s.M.Min.Y:0.00}..{s.M.Max.Y:0.00}  {s.M.Tris} tris  {s.M.Parts.Count} parts";
            string warn = (s.Turned > 0 ? $"  {s.Turned} tris wound against their normals" : "") + (s.Odd.Count > 0 ? "  unknown material " + string.Join(" ", s.Odd) : "");
            int e = pic.Text(x + 10, y + 10, s.M.Name, 2, 0xFFD27A); e = pic.Text(e + 14, y + 10, info, 2, 0xE8E8EA); if (warn != "") pic.Text(e, y + 14, warn, 1, 0xFF6AD5);
            Console.WriteLine($"{s.M.Name}: {info}{warn}");
        }
        outName ??= scenes.Count <= 4 ? string.Join("-", scenes.Select(s => s.M.Name)) : $"{scenes[0].M.Name}-and-{scenes.Count - 1}-more";
        var o = outName.EndsWith(".png") ? outName : Path.Combine(root, "build/peek", outName + ".png"); Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(o))); pic.Save(o); Console.WriteLine(o);
        return bad > 0 ? 1 : 0;
    }
}
