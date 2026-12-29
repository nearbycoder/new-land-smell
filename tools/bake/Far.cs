using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;

/// Fewer triangles for far away: quadric edge collapse. Every part keeps to itself; one queue serves them all, so the triangles go where the outline needs them.
static class Far
{
    struct Quad
    {
        double aa, ab, ac, ad, bb, bc, bd, cc, cd, dd;
        public static Quad Plane(Vector3 n, float d, double w) { double a = n.X, b = n.Y, c = n.Z; return new Quad { aa = w * a * a, ab = w * a * b, ac = w * a * c, ad = w * a * d, bb = w * b * b, bc = w * b * c, bd = w * b * d, cc = w * c * c, cd = w * c * d, dd = w * d * d }; }
        public static Quad operator +(Quad p, Quad q) => new() { aa = p.aa + q.aa, ab = p.ab + q.ab, ac = p.ac + q.ac, ad = p.ad + q.ad, bb = p.bb + q.bb, bc = p.bc + q.bc, bd = p.bd + q.bd, cc = p.cc + q.cc, cd = p.cd + q.cd, dd = p.dd + q.dd };
        public double At(Vector3 v) { double x = v.X, y = v.Y, z = v.Z; return Math.Max(0, aa * x * x + 2 * ab * x * y + 2 * ac * x * z + 2 * ad * x + bb * y * y + 2 * bc * y * z + 2 * bd * y + cc * z * z + 2 * cd * z + dd); }
        public bool Best(out Vector3 v)
        {
            double a = bb * cc - bc * bc, b = ac * bc - ab * cc, c = ab * bc - ac * bb, det = aa * a + ab * b + ac * c, s = aa + bb + cc; v = default; if (Math.Abs(det) < 1e-4 * s * s * s) return false;
            v = new Vector3((float)(-(a * ad + b * bd + c * cd) / det), (float)(-(b * ad + (aa * cc - ac * ac) * bd + (ab * ac - aa * bc) * cd) / det), (float)(-(c * ad + (ab * ac - aa * bc) * bd + (aa * bb - ab * ab) * cd) / det)); return true;
        }
    }
    struct Corner { public Vector3 N; public Vector4 Dye; }
    static readonly HashSet<string> Bright = new() { "lantern", "bio", "magma" };

    public static List<Baked> Make(List<Baked> parts, double want)
    {
        var P = new List<Vector3>(); var part = new List<int>(); var T = new List<int>(); var C = new List<Corner>(); var find = new Dictionary<(int, int, int, int), int>();
        Vector3 min = new(float.MaxValue), max = new(float.MinValue); foreach (var p in parts) foreach (var v in p.P) { min = Vector3.Min(min, v); max = Vector3.Max(max, v); } float cell = MathF.Max(1e-6f, (max - min).Length() * 4e-5f);
        int Spot(int k, Vector3 v)                          // faces made one by one meet only nearly: corners closer than half a cell are one place
        {
            var g = (v - min) / cell; int x = (int)MathF.Floor(g.X), y = (int)MathF.Floor(g.Y), z = (int)MathF.Floor(g.Z), sx = g.X - x > 0.5f ? 1 : -1, sy = g.Y - y > 0.5f ? 1 : -1, sz = g.Z - z > 0.5f ? 1 : -1;
            for (int c = 0; c < 8; c++) if (find.TryGetValue((k, x + (c & 1) * sx, y + (c >> 1 & 1) * sy, z + (c >> 2) * sz), out int f) && Vector3.Distance(P[f], v) < cell * 0.5f) return f;
            find[(k, x, y, z)] = P.Count; P.Add(v); part.Add(k); return P.Count - 1;
        }
        for (int k = 0; k < parts.Count; k++)
            foreach (var i in parts[k].I)
            {
                var b = parts[k]; int v = Spot(k, b.P[i]);
                uint d = b.Dye[i]; T.Add(v); C.Add(new Corner { N = b.N[i], Dye = new Vector4(d >> 16 & 255, d >> 8 & 255, d & 255, d >> 24) / 255f });
            }
        int nv = P.Count, nt = T.Count / 3, alive = 0; var pos = P.ToArray(); var tri = T.ToArray(); var cor = C.ToArray(); var gone = new bool[nt]; var q = new Quad[nv]; var area = new double[nv]; var dye = new Vector4[nv]; var use = new List<int>[nv]; var ver = new int[nv]; var dead = new bool[nv];
        for (int i = 0; i < nv; i++) use[i] = new List<int>(6);
        Vector3 lo = new(float.MaxValue), hi = new(float.MinValue); foreach (var p in pos) { lo = Vector3.Min(lo, p); hi = Vector3.Max(hi, p); } float size = (hi - lo).Length();
        Vector3 Cross(int t) => Vector3.Cross(pos[tri[t * 3 + 1]] - pos[tri[t * 3]], pos[tri[t * 3 + 2]] - pos[tri[t * 3]]);
        var edges = new Dictionary<(int, int), List<int>>();
        for (int t = 0; t < nt; t++)
        {
            int a = tri[t * 3], b = tri[t * 3 + 1], c = tri[t * 3 + 2]; if (a == b || b == c || a == c) { gone[t] = true; continue; } alive++;
            var n = Cross(t); float l = n.Length(); double w = l * 0.5 * (Bright.Contains(parts[part[a]].Mat) ? 6 : 1); if (l > 1e-14f) { n /= l; var e = Quad.Plane(n, -Vector3.Dot(n, pos[a]), w); q[a] += e; q[b] += e; q[c] += e; }
            for (int k = 0; k < 3; k++) { int v = tri[t * 3 + k], u = tri[t * 3 + (k + 1) % 3]; use[v].Add(t); area[v] += w / 3; dye[v] += cor[t * 3 + k].Dye * (float)(w / 3); var key = v < u ? (v, u) : (u, v); if (!edges.TryGetValue(key, out var li)) edges[key] = li = new(2); li.Add(t); }
        }
        for (int i = 0; i < nv; i++) if (area[i] > 0) dye[i] /= (float)area[i];
        foreach (var (e, li) in edges)                       // an outline: every triangle of the edge lies on the same side of it (open sheets, and leaves with two faces)
        {
            Vector3 a = pos[e.Item1], d = pos[e.Item2] - a; float l = d.Length(); if (l < 1e-9f) continue; d /= l; Vector3 first = default; bool open = true; double w = 0;
            foreach (var t in li) { int o = tri[t * 3]; if (o == e.Item1 || o == e.Item2) o = tri[t * 3 + 1]; if (o == e.Item1 || o == e.Item2) o = tri[t * 3 + 2]; var s = pos[o] - a; s -= d * Vector3.Dot(s, d); float sl = s.Length(); if (sl < 1e-9f) continue; s /= sl; w += l * sl * 0.5; if (first == default) first = s; else if (Vector3.Dot(first, s) < 0.7f) open = false; }
            if (open && first != default) { var x = Quad.Plane(first, -Vector3.Dot(first, a), Math.Max(w, l * l * 0.25) * 2); q[e.Item1] += x; q[e.Item2] += x; }
        }
        var heap = new PriorityQueue<(int a, int b, int va, int vb, Vector3 p), double>();
        void Offer(int a, int b)
        {
            var s = q[a] + q[b]; Vector3 pa = pos[a], pb = pos[b], mid = (pa + pb) * 0.5f, p = pa; double best = s.At(pa), e = s.At(pb); if (e < best) { best = e; p = pb; } e = s.At(mid); if (e < best) { best = e; p = mid; }
            float len = Vector3.Distance(pa, pb); if (s.Best(out var o) && Vector3.Distance(o, mid) < len) { e = s.At(o); if (e < best) { best = e; p = o; } }
            double m = Math.Min(area[a], area[b]); best += m * (len * len * 2e-3 + Vector4.DistanceSquared(dye[a], dye[b]) * size * size * 3e-3); best += Lost(a, b, p) * size * size * 4e-4; heap.Enqueue((a, b, ver[a], ver[b], p), best);
        }
        double Lost(int a, int b, Vector3 p)                // surface that would go away: shingles and planks are small, but together they are the roof
        {
            double was = 0, now = 0;
            for (int s = 0; s < 2; s++)
            {
                int v = s == 0 ? a : b, o = s == 0 ? b : a;
                foreach (var t in use[v])
                {
                    if (gone[t]) continue; int x = tri[t * 3], y = tri[t * 3 + 1], z = tri[t * 3 + 2]; bool both = x == o || y == o || z == o; if (both) { if (s == 0) was += Cross(t).Length(); continue; }
                    was += Cross(t).Length(); Vector3 i = x == v ? p : pos[x], j = y == v ? p : pos[y], k = z == v ? p : pos[z]; now += Vector3.Cross(j - i, k - i).Length();
                }
            }
            return Math.Max(0, was - now) * 0.5;
        }
        foreach (var e in edges.Keys) Offer(e.Item1, e.Item2);
        int goal = Math.Max(12, (int)want); var near = new HashSet<int>();
        bool Flips(int v, int other, Vector3 p)
        {
            foreach (var t in use[v])
            {
                if (gone[t]) continue; int a = tri[t * 3], b = tri[t * 3 + 1], c = tri[t * 3 + 2]; if (a == other || b == other || c == other) continue;
                var was = Cross(t); Vector3 x = a == v ? p : pos[a], y = b == v ? p : pos[b], z = c == v ? p : pos[c], now = Vector3.Cross(y - x, z - x); float l = was.Length() * now.Length(); if (l < 1e-16f || Vector3.Dot(was, now) < 0.25f * l) return true;
            }
            return false;
        }
        while (alive > goal && heap.TryDequeue(out var h, out _))
        {
            int a = h.a, b = h.b; if (dead[a] || dead[b] || ver[a] != h.va || ver[b] != h.vb) continue; if (Flips(a, b, h.p) || Flips(b, a, h.p)) continue;
            foreach (var t in use[b]) { if (gone[t]) continue; bool both = tri[t * 3] == a || tri[t * 3 + 1] == a || tri[t * 3 + 2] == a; if (both) { gone[t] = true; alive--; continue; } for (int k = 0; k < 3; k++) if (tri[t * 3 + k] == b) tri[t * 3 + k] = a; use[a].Add(t); }
            float f = area[a] + area[b] > 0 ? (float)(area[b] / (area[a] + area[b])) : 0.5f; dye[a] = Vector4.Lerp(dye[a], dye[b], f); pos[a] = h.p; q[a] += q[b]; area[a] += area[b]; dead[b] = true; use[b] = null; use[a].RemoveAll(t => gone[t]); ver[a]++;
            near.Clear(); foreach (var t in use[a]) for (int k = 0; k < 3; k++) if (tri[t * 3 + k] != a) near.Add(tri[t * 3 + k]); foreach (var o in near) Offer(a, o);
        }
        // corners that agree about colour and direction become one again
        var res = new List<Baked>();
        for (int k = 0; k < parts.Count; k++)
        {
            var np = new List<Vector3>(); var sum = new List<(Vector3 n, Vector4 d, float w)>(); var idx = new List<int>(); var by = new Dictionary<int, List<int>>();
            for (int t = 0; t < nt; t++)
            {
                if (gone[t] || part[tri[t * 3]] != k) continue; var g = Cross(t); float w = g.Length(); if (w < 1e-12f) continue; g /= w;
                for (int j = 0; j < 3; j++)
                {
                    int v = tri[t * 3 + j]; var c = cor[t * 3 + j]; if (Vector3.Dot(c.N, g) < 0.35f) c.N = g; if (!by.TryGetValue(v, out var li)) by[v] = li = new(); int hit = -1;
                    foreach (var i in li) { var s = sum[i]; if (Vector3.Dot(Vector3.Normalize(s.n), c.N) > 0.7f && Vector4.Distance(s.d / s.w, c.Dye) < 0.3f) { hit = i; break; } }
                    if (hit < 0) { hit = np.Count; li.Add(hit); np.Add(pos[v]); sum.Add((c.N * w, c.Dye * w, w)); } else { var s = sum[hit]; sum[hit] = (s.n + c.N * w, s.d + c.Dye * w, s.w + w); }
                    idx.Add(hit);
                }
            }
            if (idx.Count == 0) continue; uint By(float x) => (uint)Math.Clamp((int)MathF.Round(x * 255), 0, 255);
            res.Add(new Baked { Node = parts[k].Node, Mat = parts[k].Mat, Pivot = parts[k].Pivot, P = np.ToArray(), N = sum.Select(s => Vector3.Normalize(s.n)).ToArray(), Dye = sum.Select(s => { var d = s.d / s.w; return By(d.W) << 24 | By(d.X) << 16 | By(d.Y) << 8 | By(d.Z); }).ToArray(), I = idx.ToArray() });
        }
        return res;
    }
}
