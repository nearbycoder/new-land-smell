// The ground: turns the height field into textures, draws it as one displaced grid, throws the light of hot lava, and keeps every island you made before on the horizon.
// For others: Land.I, Land.FieldTex, Land.Old (list of islands standing on the horizon), Land.OldPos(i), Land.DrawOld(chain), Land.OldMesh(island), Land.Swell(x, z, height, radius).
using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Scripting;

namespace NLS
{
    [Preserve]
    public sealed class Land : MonoBehaviour, IView
    {
        public static Land I;
        const int N = Field.N, Q = 4, G = 64, Side = N / Q;                         // Q x Q pieces, so shadows and the mirror only draw what they see

        public struct Half4 { public ushort R, G, B, A; }
        Texture2D ta, tb, tc, tg, th; Material mat, oldMat; Mesh fine, coarse, dense, skirt, skirtLow; MeshFilter beyond; readonly MeshRenderer[] bits = new MeshRenderer[Q * Q]; readonly MeshFilter[] fills = new MeshFilter[Q * Q];
        readonly float[] lo = new float[Q * Q], hi = new float[Q * Q]; Field seen; int version = -1; float glowIn; bool glowDue = true, full = true; int tier = 2;
        readonly float[] gr = new float[G * G], gg = new float[G * G], gb = new float[G * G], gy = new float[G * G], tmp = new float[G * G], wide = new float[G * G];
        Vector4 finger, swell; float swellNow, swellExtra;

        static readonly int IdFinger = Shader.PropertyToID("_Finger"), IdVent = Shader.PropertyToID("_Vent0"), IdSwell = Shader.PropertyToID("_Swell"), IdSea = Shader.PropertyToID("_SeaY"), IdFine = Shader.PropertyToID("_Fine");
        public static Texture FieldTex => I ? I.ta : null;
        public static Material Material => I ? I.mat : null;

        void Awake() { I = this; }
        void OnDestroy() { if (I == this) I = null; foreach (var t in new UnityEngine.Object[] { ta, tb, tc, tg, th, mat, oldMat, fine, coarse, dense, skirt, skirtLow }) if (t) Kill(t); ClearOld(); }
        static void Kill(UnityEngine.Object o) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }

        // ---------------------------------------------------------------- life
        public void Begin(Game g)
        {
            I = this;
            ta = Tex(N, TextureFormat.RGBAHalf, "_FieldA"); tb = Tex(N, TextureFormat.RGBA32, "_FieldB"); tc = Tex(N, TextureFormat.RGBA32, "_FieldC"); tg = Tex(N, TextureFormat.RGBAHalf, "_FieldG"); th = Tex(G, TextureFormat.RGBAHalf, "_HeatGlow");
            mat = new Material(Refs.Shader("NLS/Land")) { name = "Land" }; oldMat = new Material(Refs.Shader("NLS/LandOld")) { name = "Old island" };
            Shader.SetGlobalTexture("_LandA", Refs.I.LandA ? Refs.I.LandA : Stack("_a", false)); Shader.SetGlobalTexture("_LandN", Refs.I.LandN ? Refs.I.LandN : Stack("_n", true));
            Shader.SetGlobalTexture("_Crack", Resources.Load<Texture2D>("Tex/crack")); var noise = Resources.Load<Texture2D>("Tex/noise"); if (noise) Shader.SetGlobalTexture("_Noise", noise);
            fine = Grid(Side); coarse = Grid(Side / 2); skirt = Skirt(2, 15); skirtLow = Skirt(4, 9);
            for (int i = 0; i < Q * Q; i++)
            {
                var o = new GameObject("Ground " + i); o.transform.SetParent(transform, false); o.transform.position = new Vector3(i % Q * Side * Field.Cell - Field.Half, 0, i / Q * Side * Field.Cell - Field.Half);
                fills[i] = o.AddComponent<MeshFilter>(); fills[i].sharedMesh = fine; bits[i] = Dress(o, mat, true);
            }
            var s = new GameObject("Beyond"); s.transform.SetParent(transform, false); beyond = s.AddComponent<MeshFilter>(); beyond.sharedMesh = skirt; Dress(s, mat, false);
            OnReset(g); Frame(g, 0, 1);
        }
        static MeshRenderer Dress(GameObject o, Material m, bool shade) { var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = shade ? ShadowCastingMode.On : ShadowCastingMode.Off; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; r.allowOcclusionWhenDynamic = false; return r; }
        static Texture2D Tex(int n, TextureFormat f, string name) { var t = new Texture2D(n, n, f, false, true) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, hideFlags = HideFlags.DontSave }; Shader.SetGlobalTexture(name, t); return t; }

        public void OnReset(Game g) { seen = null; version = -1; full = true; glowDue = true; glowIn = 0; finger = default; swellNow = 0; oldCount = -1; }
        // Triangles on screen at most: low 40 k, medium and high 145 k, ultra 310 k (the field is read with a cubic curve, so more points are really smoother).
        public void OnQuality(int q) { tier = q; if (!mat) return; mat.SetFloat(IdFine, q > 0 ? 1 : 0); if (q > 2 && !dense) dense = Grid(Side * 3 / 2); var m = q > 2 ? dense : q > 0 ? fine : coarse; foreach (var f in fills) if (f) f.sharedMesh = m; if (beyond) beyond.sharedMesh = q > 0 ? skirt : skirtLow; }
        public void OnEvents(Game g, List<Ev> evs) { for (int i = 0; i < evs.Count; i++) if (evs[i].K == EvKind.Erupt) swellExtra = Mathf.Min(swellExtra + .25f + evs[i].A * .5f, 1); }

        public void Frame(Game g, float dt, float alpha)
        {
            var f = g.F; if (!ReferenceEquals(f, seen)) { seen = f; full = true; }
            if (full || f.Version != version) { Upload(f); version = f.Version; glowDue = true; }
            if ((glowIn -= dt) <= 0 && glowDue) { glowIn = .066f; glowDue = false; Glow(f); }

            // Where the pull is: eased, so the light on the lava glides after the finger.
            float want = g.In.Hold ? 1 : g.In.Aim ? .35f : 0, k = 1 - Mathf.Exp(-dt * 9); if (finger.w < .02f) { finger.x = g.In.X; finger.z = g.In.Z; }
            finger.x += (g.In.X - finger.x) * k; finger.z += (g.In.Z - finger.z) * k; finger.y = Height(f, finger.x, finger.z); finger.w += (want - finger.w) * k; Shader.SetGlobalVector(IdFinger, finger);

            // The vent, and the ground round it: it lifts as pressure builds and drops back with a wobble when it goes.
            Vent v = null; foreach (var q in g.Vents) if (q.Open && (v == null || q.Glow > v.Glow)) v = q;
            float p = Mathf.Clamp(g.Pressure, 0, 1.15f), aim = g.Holding ? p * p : 0; swellNow = Mathf.Lerp(swellNow, aim, 1 - Mathf.Exp(-dt * (aim > swellNow ? 10 : 5))); swellExtra = Mathf.MoveTowards(swellExtra, 0, dt * 1.6f);
            if (v != null) { swell = new Vector4(v.X, v.Z, swellNow * .75f - swellExtra * .22f * Mathf.Cos(swellExtra * 14), 26); Shader.SetGlobalVector(IdVent, new Vector4(v.X, Mathf.Max(v.Y, Height(f, v.X, v.Z)) + .6f, v.Z, Mathf.Clamp01(Mathf.Max(v.Glow, swellNow * .5f)))); }
            else { swell.z = 0; Shader.SetGlobalVector(IdVent, Vector4.zero); }
            Shader.SetGlobalVector(IdSwell, swell);
            if (g.Chain.Count != oldCount || g.Act != oldAct) DrawOld(g.Chain, g.Act);
        }
        static float Height(Field f, float x, float z) { int i = Field.At(Field.CX(x), Field.CX(z)); return f.H[i] + f.L[i]; }

        // ---------------------------------------------------------------- field to textures
        static ushort Half(float v)
        {   // cheaper than Mathf.FloatToHalf by far, and rounds, which keeps slopes even
            int i = BitConverter.SingleToInt32Bits(v), s = (i >> 16) & 0x8000; i &= 0x7fffffff; if (i < 0x38800000) return (ushort)s; i += 0x1000; return i >= 0x47800000 ? (ushort)(s | 0x7bff) : (ushort)(s | (i - 0x38000000) >> 13);
        }
        static byte B(float v) => (byte)(v <= 0 ? 0 : v >= 1 ? 255 : (int)(v * 255 + .5f));

        void Upload(Field f)
        {
            int x0 = 0, z0 = 0, x1 = N - 1, z1 = N - 1; if (!full) { x0 = Mathf.Max(f.DX0 - 1, 0); z0 = Mathf.Max(f.DZ0 - 1, 0); x1 = Mathf.Min(f.DX1 + 1, N - 1); z1 = Mathf.Min(f.DZ1 + 1, N - 1); } full = false; f.Clean(); if (x1 < x0 || z1 < z0) return;
            var A = ta.GetPixelData<Half4>(0); var Bp = tb.GetPixelData<Color32>(0); var C = tc.GetPixelData<Color32>(0); var S = tg.GetPixelData<Half4>(0); float[] H = f.H, L = f.L, E = f.E;
            for (int z = z0; z <= z1; z++)
            {
                int zm = z > 0 ? -N : 0, zp = z < N - 1 ? N : 0;
                for (int x = x0, i = z * N + x0; x <= x1; x++, i++)
                {
                    float h = H[i], l = L[i]; A[i] = new Half4 { R = Half(h), G = Half(l), B = Half(E[i]), A = Half(f.Fresh[i]) }; Bp[i] = new Color32(B(f.Life[i]), B(f.Wet[i]), B(f.Ash[i]), B(f.Pool[i] * .25f));
                    var m = f.M[i]; C[i] = new Color32((byte)(m == Mat.Glass ? 255 : 0), (byte)(m == Mat.Pumice ? 255 : 0), (byte)(m == Mat.Sand ? 255 : 0), (byte)(m == Mat.Old ? 255 : 0));
                    int a = x > 0 ? i - 1 : i, b = x < N - 1 ? i + 1 : i, c = i + zm, d = i + zp; float ha = H[a] + L[a], hb = H[b] + L[b], hc = H[c] + L[c], hd = H[d] + L[d];
                    // heat of the lava right here or beside: the rim of a flow must not look cold because its neighbour is
                    float e = l > .004f ? E[i] : 0; if (L[a] > .004f && E[a] > e) e = E[a]; if (L[b] > .004f && E[b] > e) e = E[b]; if (L[c] > .004f && E[c] > e) e = E[c]; if (L[d] > .004f && E[d] > e) e = E[d];
                    S[i] = new Half4 { R = Half((hb - ha) / (2 * Field.Cell)), G = Half((hd - hc) / (2 * Field.Cell)), B = Half((ha + hb + hc + hd) * .25f - h - l), A = Half(e) };
                }
            }
            ta.Apply(false); tb.Apply(false); tc.Apply(false); tg.Apply(false);
        }

        /// <summary>Colour of light from rock this hot. The same curve as Ember() in Lava.hlsl, without the last push to white.</summary>
        public static Color Ember(float t) { t = Mathf.Clamp01(t); float p = t * t * (.4f + t * t * 5); return new Color(p, p * Mathf.Lerp(.05f, .40f, t * t), p * Mathf.Lerp(.003f, .09f, t * t * t)); }

        void Glow(Field f)
        {
            float[] H = f.H, L = f.L, E = f.E; for (int i = 0; i < Q * Q; i++) { lo[i] = 1e9f; hi[i] = -1e9f; }
            for (int cz = 0; cz < G; cz++) for (int cx = 0; cx < G; cx++)
                {
                    float hot = 0, top = 0, min = 1e9f, max = -1e9f, heat = 0; for (int z = 0; z < 4; z++) for (int x = 0, i = (cz * 4 + z) * N + cx * 4; x < 4; x++, i++) { float h = H[i] + L[i], e = E[i]; top += h; if (h < min) min = h; if (h > max) max = h; if (e > .12f) { float w = L[i] > .01f ? 1 : .22f; hot += w; heat += e * w; } }
                    int k = cz * G + cx, b = cz / (G / Q) * Q + cx / (G / Q); if (min < lo[b]) lo[b] = min; if (max > hi[b]) hi[b] = max; gy[k] = top / 16; var c = hot > 0 ? Ember(heat / hot) : default; hot /= 16; gr[k] = c.r * hot; gg[k] = c.g * hot; gb[k] = c.b * hot;
                }
            Spread(gr); Spread(gg); Spread(gb); Box(gy, tmp, 2); Box(gy, tmp, 1);
            var o = th.GetPixelData<Half4>(0); for (int i = 0; i < G * G; i++) o[i] = new Half4 { R = Half(gr[i]), G = Half(gg[i]), B = Half(gb[i]), A = Half(gy[i]) }; th.Apply(false);
            for (int i = 0; i < Q * Q; i++) if (bits[i]) { float s = Side * Field.Cell; bits[i].localBounds = new Bounds(new Vector3(s / 2, (lo[i] + hi[i]) / 2, s / 2), new Vector3(s, hi[i] - lo[i] + 4, s)); }
        }
        // Light falls off fast and then lingers: a tight halo plus a wide one.
        void Spread(float[] a) { Box(a, tmp, 1); Array.Copy(a, wide, a.Length); Box(wide, tmp, 3); Box(wide, tmp, 4); for (int i = 0; i < a.Length; i++) a[i] = a[i] * .62f + wide[i] * 1.5f; }
        static void Box(float[] a, float[] t, int r)
        {
            float w = 1f / (2 * r + 1);
            for (int z = 0; z < G; z++) { int o = z * G; float s = a[o] * r; for (int x = 0; x <= r; x++) s += a[o + x]; for (int x = 0; x < G; x++) { t[o + x] = s * w; s += a[o + Math.Min(x + r + 1, G - 1)] - a[o + Math.Max(x - r, 0)]; } }
            for (int x = 0; x < G; x++) { float s = t[x] * r; for (int z = 0; z <= r; z++) s += t[z * G + x]; for (int z = 0; z < G; z++) { a[z * G + x] = s * w; s += t[Math.Min(z + r + 1, G - 1) * G + x] - t[Math.Max(z - r, 0) * G + x]; } }
        }

        // ---------------------------------------------------------------- meshes
        static Mesh Grid(int n)
        {
            var v = new Vector3[(n + 1) * (n + 1)]; var t = new int[n * n * 6]; float c = Side * Field.Cell / n; for (int z = 0, i = 0; z <= n; z++) for (int x = 0; x <= n; x++) v[i++] = new Vector3(x * c, 0, z * c);
            for (int z = 0, i = 0; z < n; z++) for (int x = 0; x < n; x++) { int a = z * (n + 1) + x, b = a + 1, d = a + n + 1, e = d + 1; if (((x ^ z) & 1) == 0) { t[i++] = a; t[i++] = d; t[i++] = e; t[i++] = a; t[i++] = e; t[i++] = b; } else { t[i++] = a; t[i++] = d; t[i++] = b; t[i++] = b; t[i++] = d; t[i++] = e; } }
            var m = new Mesh { name = "Ground " + n, vertices = v, triangles = t, bounds = new Bounds(new Vector3(n * c / 2, 0, n * c / 2), new Vector3(n * c, 160, n * c)) }; m.UploadMeshData(true); return m;
        }
        // Square rings round the field out to the haze. The first ring tucks a little under the field, so there is no gap.
        static Mesh Skirt(int skip, int R)
        {
            int W = N / skip, P = 4 * W; var v = new List<Vector3>(); var t = new List<int>();
            for (int r = 0; r < R; r++) { float j = r * 14f / (R - 1), k = r == 0 ? .998f : 1 + .016f * j + .0105f * Mathf.Pow(j, 2.4f); for (int i = 0; i < P; i++) { int s = i / W; float a = (i % W) * skip * Field.Cell - Field.Half, h = Field.Half; var p = s switch { 0 => new Vector3(a, 0, -h), 1 => new Vector3(h, 0, a), 2 => new Vector3(-a, 0, h), _ => new Vector3(-h, 0, -a) }; v.Add(p * k); } }
            for (int r = 0; r < R - 1; r++) for (int i = 0; i < P; i++) { int a = r * P + i, b = r * P + (i + 1) % P, c = a + P, d = b + P; t.Add(a); t.Add(b); t.Add(d); t.Add(a); t.Add(d); t.Add(c); }
            var m = new Mesh { name = "Beyond", indexFormat = IndexFormat.UInt32 }; m.SetVertices(v); m.SetTriangles(t, 0); m.bounds = new Bounds(Vector3.zero, new Vector3(2000, 300, 2000)); m.UploadMeshData(true); return m;
        }

        // Only used when the packed arrays are missing: builds them from the single pictures.
        static Texture2DArray Stack(string tail, bool raw)
        {
            const int S = 512; var a = new Texture2DArray(S, S, 8, TextureFormat.RGBA32, true, raw) { name = "Land" + tail, wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4, hideFlags = HideFlags.DontSave };
            var rt = RenderTexture.GetTemporary(S, S, 0, RenderTextureFormat.ARGB32, raw ? RenderTextureReadWrite.Linear : RenderTextureReadWrite.sRGB); var t = new Texture2D(S, S, TextureFormat.RGBA32, false, raw); var was = RenderTexture.active;
            for (int i = 0; i < 8; i++)
            {
                var p = Resources.Load<Texture2D>("Tex/" + Refs.Layers[i] + tail); Graphics.Blit(p ? p : Texture2D.grayTexture, rt); RenderTexture.active = rt; t.ReadPixels(new Rect(0, 0, S, S), 0, 0); a.SetPixelData(t.GetPixelData<byte>(0), 0, i);
            }
            RenderTexture.active = was; RenderTexture.ReleaseTemporary(rt); Kill(t); a.Apply(true, true); Debug.Log("LAND built its own texture stack" + tail); return a;
        }

        // ---------------------------------------------------------------- the islands you made before
        public sealed class OldOne { public OldIsland Isle; public Transform T; public MeshRenderer R; public Vector3 Pos; public float Scale; }
        public static readonly List<OldOne> Old = new(); int oldCount = -1, oldAct = -1; Transform oldRoot;
        static readonly Dictionary<OldIsland, Mesh> shapes = new();

        /// <summary>The first you made stands farthest off; each younger one nearer, along a gentle curve, as real island chains do.</summary>
        public static Vector3 OldPlace(int i, int n) { float k = n < 2 ? .25f : (n - 1 - i) / (float)(n - 1), far = Mathf.Lerp(200, 400, k), a = Mathf.Lerp(112, 58, k) * Mathf.Deg2Rad; return new Vector3(Mathf.Cos(a) * far, 0, Mathf.Sin(a) * far); }
        public static Vector3 OldPos(int i) => i >= 0 && i < Old.Count ? Old[i].Pos : Vector3.zero;

        /// <summary>Puts these islands on the horizon. Called by Land itself whenever the chain grows; the credits may call it with places of their own.</summary>
        public static void DrawOld(IReadOnlyList<OldIsland> chain, int act = 0, Func<int, int, Vector3> place = null, float scale = 1)
        {
            if (!I) return; I.ClearOld(); I.oldCount = chain.Count; I.oldAct = act; if (!I.oldRoot) { I.oldRoot = new GameObject("Old islands").transform; I.oldRoot.SetParent(I.transform, false); }
            if (act == 5) return;       // four thousand metres down there is no horizon
            for (int i = 0; i < chain.Count; i++)
            {
                var o = new GameObject("Old " + chain[i].Name); o.transform.SetParent(I.oldRoot, false); o.AddComponent<MeshFilter>().sharedMesh = OldMesh(chain[i]); var p = (place ?? OldPlace)(i, chain.Count); p.y = I.seen != null ? I.seen.SeaY : 0;
                o.transform.localPosition = p; o.transform.localRotation = Quaternion.Euler(0, i * 47, 0); o.transform.localScale = Vector3.one * scale; Old.Add(new OldOne { Isle = chain[i], T = o.transform, R = Dress(o, I.oldMat, false), Pos = p, Scale = scale });
            }
        }
        void ClearOld() { foreach (var o in Old) if (o.T) Kill(o.T.gameObject); Old.Clear(); foreach (var m in shapes.Values) if (m) Kill(m); shapes.Clear(); }

        /// <summary>The island as it was when you fell asleep: 64 x 64 heights over 128 units, sea at 0. Colour: r life, g shade in hollows.</summary>
        public static Mesh OldMesh(OldIsland o)
        {
            if (shapes.TryGetValue(o, out var m) && m) return m; const int K = 64; const float C = Field.Size / K; var v = new Vector3[K * K]; var c = new Color32[K * K]; var t = new List<int>(K * K * 6);
            float Y(int x, int z) => o.H[Mathf.Clamp(z, 0, K - 1) * K + Mathf.Clamp(x, 0, K - 1)] * .01f;
            for (int z = 0, i = 0; z < K; z++) for (int x = 0; x < K; x++, i++) { float h = Y(x, z), avg = (Y(x - 1, z) + Y(x + 1, z) + Y(x, z - 1) + Y(x, z + 1) + Y(x - 2, z) + Y(x + 2, z) + Y(x, z - 2) + Y(x, z + 2)) / 8; v[i] = new Vector3((x + .5f) * C - Field.Half, h, (z + .5f) * C - Field.Half); c[i] = new Color32(o.Life[i], B(1 - Mathf.Max(0, avg - h) * .35f), 0, 255); }
            for (int z = 0; z < K - 1; z++) for (int x = 0; x < K - 1; x++) { int a = z * K + x, b = a + 1, d = a + K, e = d + 1; if (Mathf.Max(v[a].y, v[b].y, Mathf.Max(v[d].y, v[e].y)) < -1.5f) continue; if (Mathf.Abs(v[a].y - v[e].y) < Mathf.Abs(v[b].y - v[d].y)) { t.Add(a); t.Add(d); t.Add(e); t.Add(a); t.Add(e); t.Add(b); } else { t.Add(a); t.Add(d); t.Add(b); t.Add(b); t.Add(d); t.Add(e); } }
            m = new Mesh { name = "Old " + o.Name, hideFlags = HideFlags.DontSave }; m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateNormals(); m.RecalculateBounds(); m.UploadMeshData(true); return shapes[o] = m;
        }
    }
}
