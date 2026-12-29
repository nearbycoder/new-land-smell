using System;
using System.Numerics;

/// A binned SAH tree over triangles, for shadow and ambient occlusion rays and for the viewer.
sealed class Bvh
{
    struct Node { public Vector3 Lo; public int First; public Vector3 Hi; public int Count; }   // Count 0: First is the left child, the right one follows it
    readonly Node[] nodes; readonly Vector3[] v0, e1, e2; public readonly int[] Id; int used = 1;

    public Bvh(Vector3[] tri)       // three corners per triangle
    {
        int n = tri.Length / 3; Id = new int[n]; nodes = new Node[Math.Max(2, n * 2)];
        var c = new Vector3[n]; var lo = new Vector3[n]; var hi = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            Id[i] = i; Vector3 a = tri[i * 3], b = tri[i * 3 + 1], d = tri[i * 3 + 2];
            lo[i] = Vector3.Min(a, Vector3.Min(b, d)); hi[i] = Vector3.Max(a, Vector3.Max(b, d)); c[i] = (lo[i] + hi[i]) * 0.5f;
        }
        face = new Vector3[n]; for (int i = 0; i < n; i++) face[i] = Vector3.Cross(tri[i * 3 + 1] - tri[i * 3], tri[i * 3 + 2] - tri[i * 3]);
        nodes[0] = new Node { First = 0, Count = n };
        Split(0, c, lo, hi, 0);
        v0 = new Vector3[n]; e1 = new Vector3[n]; e2 = new Vector3[n];
        for (int i = 0; i < n; i++) { int t = Id[i] * 3; v0[i] = tri[t]; e1[i] = tri[t + 1] - tri[t]; e2[i] = tri[t + 2] - tri[t]; }
    }

    static float Area(Vector3 d) => d.X * d.Y + d.Y * d.Z + d.Z * d.X;
    static float Get(Vector3 v, int a) => a == 0 ? v.X : a == 1 ? v.Y : v.Z;

    void Split(int k, Vector3[] c, Vector3[] lo, Vector3[] hi, int depth)
    {
        ref Node q = ref nodes[k]; Vector3 a = new(float.MaxValue), b = new(float.MinValue), ca = a, cb = b;
        for (int i = q.First; i < q.First + q.Count; i++) { int t = Id[i]; a = Vector3.Min(a, lo[t]); b = Vector3.Max(b, hi[t]); ca = Vector3.Min(ca, c[t]); cb = Vector3.Max(cb, c[t]); }
        q.Lo = a - new Vector3(1e-6f); q.Hi = b + new Vector3(1e-6f);
        if (q.Count <= 3 || depth > 56) return;
        const int B = 12; float best = Area(b - a) * q.Count; int axis = -1, cut = 0;
        Span<Vector3> bl = stackalloc Vector3[B], bh = stackalloc Vector3[B]; Span<int> bn = stackalloc int[B]; Span<float> right = stackalloc float[B];
        for (int x = 0; x < 3; x++)
        {
            float o = Get(ca, x), w = Get(cb, x) - o; if (w < 1e-7f) continue; float s = B * 0.9999f / w;
            bl.Fill(new(float.MaxValue)); bh.Fill(new(float.MinValue)); bn.Clear();
            for (int i = q.First; i < q.First + q.Count; i++) { int t = Id[i], j = (int)((Get(c[t], x) - o) * s); bl[j] = Vector3.Min(bl[j], lo[t]); bh[j] = Vector3.Max(bh[j], hi[t]); bn[j]++; }
            Vector3 l = new(float.MaxValue), h = new(float.MinValue); int n = 0;
            for (int j = B - 1; j > 0; j--) { l = Vector3.Min(l, bl[j]); h = Vector3.Max(h, bh[j]); n += bn[j]; right[j] = n == 0 ? 0 : Area(h - l) * n; }
            l = new(float.MaxValue); h = new(float.MinValue); n = 0;
            for (int j = 0; j < B - 1; j++)
            {
                l = Vector3.Min(l, bl[j]); h = Vector3.Max(h, bh[j]); n += bn[j]; if (n == 0 || n == q.Count) continue;
                float cost = Area(h - l) * n + right[j + 1] + Area(b - a) * 0.6f; if (cost < best) { best = cost; axis = x; cut = j; }
            }
        }
        int mid;
        if (axis >= 0)
        {
            float o = Get(ca, axis), s = B * 0.9999f / (Get(cb, axis) - o); int i = q.First, j = q.First + q.Count - 1;
            while (i <= j) { if ((int)((Get(c[Id[i]], axis) - o) * s) <= cut) i++; else { (Id[i], Id[j]) = (Id[j], Id[i]); j--; } }
            mid = i;
        }
        else { if (q.Count <= 12) return; mid = q.First + q.Count / 2; }
        int left = used; used += 2; int first = q.First, count = q.Count;
        nodes[left] = new Node { First = first, Count = mid - first }; nodes[left + 1] = new Node { First = mid, Count = first + count - mid };
        q.First = left; q.Count = 0;
        Split(left, c, lo, hi, depth + 1); Split(left + 1, c, lo, hi, depth + 1);
    }

    /// Whether a ray that goes this way meets triangle i (an index into the list given to the constructor) from behind.
    public bool Behind(int i, Vector3 d) => Vector3.Dot(face[i], d) > 0;
    readonly Vector3[] face;

    static float Box(in Node n, Vector3 o, Vector3 inv, float far)
    {
        Vector3 a = (n.Lo - o) * inv, b = (n.Hi - o) * inv, lo = Vector3.Min(a, b), hi = Vector3.Max(a, b);
        float t0 = MathF.Max(MathF.Max(lo.X, lo.Y), MathF.Max(lo.Z, 0)), t1 = MathF.Min(MathF.Min(hi.X, hi.Y), MathF.Min(hi.Z, far));
        return t0 <= t1 ? t0 : float.MaxValue;
    }

    static Vector3 Inv(Vector3 d) => new(1 / (MathF.Abs(d.X) < 1e-9f ? 1e-9f : d.X), 1 / (MathF.Abs(d.Y) < 1e-9f ? 1e-9f : d.Y), 1 / (MathF.Abs(d.Z) < 1e-9f ? 1e-9f : d.Z));

    /// The nearest hit closer than far: its distance, or far if there is none. any = true stops at the first one found; front = true looks through back faces.
    public float Hit(Vector3 o, Vector3 d, float far, out int tri, out float u, out float v, bool any = false, bool front = false)
    {
        tri = -1; u = v = 0; var inv = Inv(d); Span<int> st = stackalloc int[64]; int sp = 0, k = 0;
        if (Box(nodes[0], o, inv, far) == float.MaxValue) return far;
        while (true)
        {
            ref Node n = ref nodes[k];
            if (n.Count > 0)
            {
                for (int i = n.First; i < n.First + n.Count; i++)
                {
                    Vector3 p = Vector3.Cross(d, e2[i]); float det = Vector3.Dot(e1[i], p); if (MathF.Abs(det) < 1e-14f || front && det < 0) continue;
                    float f = 1 / det; Vector3 s = o - v0[i]; float a = f * Vector3.Dot(s, p); if (a < 0 || a > 1) continue;
                    Vector3 q = Vector3.Cross(s, e1[i]); float b = f * Vector3.Dot(d, q); if (b < 0 || a + b > 1) continue;
                    float t = f * Vector3.Dot(e2[i], q); if (t <= 0 || t >= far) continue;
                    far = t; tri = i; u = a; v = b; if (any) { tri = Id[tri]; return far; }
                }
            }
            else
            {
                int l = n.First, r = l + 1; float a = Box(nodes[l], o, inv, far), b = Box(nodes[r], o, inv, far);
                if (a > b) { (a, b) = (b, a); (l, r) = (r, l); }
                if (a != float.MaxValue) { k = l; if (b != float.MaxValue && sp < 64) st[sp++] = r; continue; }
            }
            if (sp == 0) break; k = st[--sp];
        }
        if (tri >= 0) tri = Id[tri];
        return far;
    }
}

static class Rays
{
    /// A cosine-weighted direction around n from two numbers in 0..1.
    public static Vector3 Cos(Vector3 n, float a, float b)
    {
        float s = n.Z >= 0 ? 1 : -1, p = -1 / (s + n.Z), q = n.X * n.Y * p;
        Vector3 t = new(1 + s * n.X * n.X * p, s * q, -s * n.X), w = new(q, s + n.Y * n.Y * p, -n.Y);
        float r = MathF.Sqrt(a), f = b * MathF.Tau; return t * (r * MathF.Cos(f)) + w * (r * MathF.Sin(f)) + n * MathF.Sqrt(MathF.Max(0, 1 - a));
    }
    public static float Frac(float x) => x - MathF.Floor(x);
    public static float Hash(int x, int y) { uint h = (uint)x * 0x9E3779B1u ^ (uint)y * 0x85EBCA77u; h = (h ^ h >> 15) * 0xC2B2AE3Du; h = (h ^ h >> 13) * 0x27D4EB2Fu; h ^= h >> 16; return (h >> 8) * (1f / 16777216f); }

    /// How open a point is (1 = nothing near), looking n rays far. floor: a ground plane at y = 0 counts too.
    public static float Open(Bvh b, Vector3 o, Vector3 n, float reach, int rays, float sa, float sb, bool floor)
    {
        float sum = 0;
        for (int i = 0; i < rays; i++)
        {
            Vector3 d = Cos(n, Frac((i + 0.5f) / rays + sa / rays), Frac(i * 0.61803399f + sb));
            float t = reach; if (floor && d.Y < -1e-5f && o.Y > 0) t = MathF.Min(t, -o.Y / d.Y);
            t = b.Hit(o, d, t, out _, out _, out _); float k = t / reach; sum += t >= reach ? 1 : k * k;
        }
        return sum / rays;
    }
}
