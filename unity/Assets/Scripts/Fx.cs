// Everything that flies, glows, steams, splashes or shakes. One sorted mesh of particles, one of ribbons, one of numbers and a handful of big shapes.
// Reads the game and its events; never changes the rules.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Scripting;

namespace NLS
{
    [Preserve]
    public sealed class Fx : MonoBehaviour, IView
    {
        public static Fx I;
        /// <summary>Metres per second, turns slowly all day. Plants, flags and smoke can share it.</summary>
        public static Vector3 Wind = new(1.1f, 0, .5f);
        /// <summary>0..1: the held breath before something huge. Sound ducks, the camera may lean in.</summary>
        public static float Hush;
        /// <summary>Something loud happened here (place, reach): birds fly up, goats look round.</summary>
        public static event Action<Vector3, float> Startle;

        // ---------------------------------------------------------------- particles
        /// <summary>Particle kinds, the same numbers as in Particle.shader.</summary>
        public enum K : byte { Billow, Wisp, Glow, Spark, Blob, Drop, Ring, Leaf, Glint, Flame, Pillar, Rain, Flake, Bubble }
        enum M : byte { Face, Stretch, Flat, Tumble, Up }
        [Flags] enum F : byte { None = 0, Lava = 1, Dies = 2, Trail = 4, Splash = 8, Blink = 16, Wander = 32, Rocket = 64, Cool = 128 }
        struct Bit { public Vector3 P, V; public float Age, Life, S0, S1, G, Drag, Air, Turb, Stretch, In, Out, Heat, Em, Seed, Tall; public Color32 C; public K Kind; public M Mode; public F Does; public byte Tag; }
        struct Vtx { public Vector3 P; public Color32 C, U, Q; }
        static readonly int[] Caps = { 400, 1600, 3400, 6000 }; static readonly float[] Amounts = { .28f, .65f, 1, 1.3f };
        const int Most = 6000, Buckets = 1024; const byte tFly = 1, tLeaf = 2, tSnow = 3, tRain = 4, tMote = 5;
        readonly Bit[] bits = new Bit[Most]; int n; Bit spare; readonly Vtx[] vb = new Vtx[Most * 4]; readonly int[] order = new int[Most], bucket = new int[Buckets + 1]; readonly ushort[] key = new ushort[Most]; readonly int[] tags = new int[8];
        int cap = 2400; float much = .7f; uint rs = 77;

        Mesh mesh, ribbon, words, gauge, domeMesh, wallMesh, bowMesh; Material mat, boltMat, wordMat, gaugeMat, domeMat, wallMat, bowMat, hazeMat; Texture2D billow; Transform gaugeT, domeT, wallT, bowT, hazeT; MeshRenderer gaugeR, domeR, wallR, bowR, hazeR; GameObject[] roots;
        Camera cam; float t; Game g; bool deep, inside; float sea; readonly float[] acc = new float[24]; readonly List<int> tris = new(6000);

        float R() { rs ^= rs << 13; rs ^= rs >> 17; rs ^= rs << 5; return (rs & 0xFFFFFF) / 16777216f; }
        float R(float a, float b) => a + (b - a) * R();
        Vector3 Ball() { var v = new Vector3(R(-1, 1), R(-1, 1), R(-1, 1)); return v.sqrMagnitude > 1 ? v * .6f : v; }
        Vector3 Round(float r) { float a = R(0, 6.2832f); return new Vector3(Mathf.Cos(a) * r, 0, Mathf.Sin(a) * r); }
        /// <summary>How many this frame at so many a second.</summary>
        int Per(int slot, float rate, float dt) { float a = acc[slot] += Mathf.Min(rate * dt, 60); int k = (int)a; acc[slot] = a - k; return k; }
        static Color Rgb(float r, float g, float b, float a = 1) => new(r, g, b, a);
        static readonly Color Steamy = Rgb(.95f, .965f, .98f), Dusty = Rgb(.56f, .49f, .42f), Ember = Rgb(1, .55f, .18f), Olive = Rgb(.66f, 1, .30f), Gold = Rgb(1, .84f, .45f), Foam = Rgb(.93f, .98f, 1), Cyan = Rgb(.35f, .95f, 1);

        ref Bit Add(K kind, Vector3 p, Vector3 v, Color c, float s0, float s1, float life)
        {
            if (n >= (kind is K.Rain or K.Flake or K.Wisp or K.Flame ? cap * 3 / 4 : kind is K.Glint or K.Ring or K.Pillar ? cap : cap * 15 / 16)) { spare = default; return ref spare; }      // small talk leaves room for what matters
            ref var b = ref bits[n++]; b = default; b.Kind = kind; b.P = p; b.V = v; b.C = c; b.S0 = s0; b.S1 = s1; b.Life = life; b.Seed = R(); b.In = .06f; b.Out = .35f; b.Em = 1; return ref b;
        }
        ref Bit Puff(Vector3 p, Vector3 v, Color c, float a, float s0, float s1, float life, K kind = K.Billow)
        {
            c.a = a; ref var b = ref Add(kind, p, v, c, s0, s1, life); b.Drag = .7f; b.Air = .55f; b.Turb = .35f; b.In = .1f; b.Out = .7f; b.Em = 0; return ref b;
        }
        ref Bit Spark(Vector3 p, Vector3 v, Color c, float s, float life, float em)
        {
            ref var b = ref Add(K.Spark, p, v, c, s, s * .35f, life); b.Mode = M.Stretch; b.Stretch = .045f; b.G = 7; b.Drag = .35f; b.Em = em; b.Out = .5f; b.In = .01f; return ref b;
        }
        void Glow(Vector3 p, Color c, float size, float em, float life) { ref var b = ref Add(K.Glow, p, Vector3.zero, c, size, size * 1.15f, life); b.Em = em; b.In = .04f; b.Out = .9f; b.Heat = 1; }
        void Ring(Vector3 p, Color c, float from, float to, float life, float glow = 0, float a = .8f) { c.a = a; ref var b = ref Add(K.Ring, p, Vector3.zero, c, from, to, life); b.Mode = M.Flat; b.Heat = glow > 0 ? 1 : 0; b.Em = glow; b.Out = .75f; b.In = .03f; }
        void Drops(Vector3 p, int k, float up, float wide, float size)
        {
            for (int i = 0; i < k; i++) { var d = Round(R(.1f, 1) * wide); ref var b = ref Add(K.Drop, p + d * .12f, d + Vector3.up * (up * R(.35f, 1)), Rgb(.9f, .97f, 1, .85f), size * R(.4f, 1), size * .3f, R(.5f, 1.1f) * Mathf.Sqrt(up) * .5f); b.Mode = M.Stretch; b.Stretch = .03f; b.G = 8; b.Drag = .2f; b.Out = .2f; }
        }

        // ---------------------------------------------------------------- setup
        void Awake() { I = this; }
        public void Begin(Game game)
        {
            g = game; billow = Billows(); mat = Make("NLS/Particle"); boltMat = Make("NLS/Bolt");
            mesh = Dyn("Particles"); mesh.SetVertexBufferParams(Most * 4, new VertexAttributeDescriptor(VertexAttribute.Position, VertexAttributeFormat.Float32, 3), new VertexAttributeDescriptor(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.UNorm8, 4), new VertexAttributeDescriptor(VertexAttribute.TexCoord1, VertexAttributeFormat.UNorm8, 4));
            var ix = new ushort[Most * 6]; for (int i = 0; i < Most; i++) { int o = i * 6, v = i * 4; ix[o] = (ushort)v; ix[o + 1] = ix[o + 4] = (ushort)(v + 1); ix[o + 2] = ix[o + 3] = (ushort)(v + 2); ix[o + 5] = (ushort)(v + 3); }
            mesh.SetIndexBufferParams(ix.Length, IndexFormat.UInt16); mesh.SetIndexBufferData(ix, 0, 0, ix.Length, MeshUpdateFlags.DontValidateIndices); mesh.subMeshCount = 1; mesh.SetSubMesh(0, new SubMeshDescriptor(0, 0), Quiet); mesh.bounds = Everywhere;
            var r0 = Show("Particles", mesh, mat, 0).gameObject; ribbon = Dyn("Ribbons"); var r1 = Show("Ribbons", ribbon, boltMat, 0).gameObject; roots = new[] { r0, r1 };
            words = Dyn("Numbers"); wordMat = Make("NLS/Glow"); wordMat.SetFloat("_Kind", 3); wordMat.SetFloat("_ZT", (float)CompareFunction.Always); wordMat.renderQueue = 3100; FindFont(); Show("Numbers", words, wordMat, 4);
            gauge = Annulus(128, .84f, 1, 6.2832f); gaugeMat = Make("NLS/Glow"); gaugeMat.SetFloat("_ZT", (float)CompareFunction.Always); gaugeMat.renderQueue = 3090; gaugeR = Show("Gauge", gauge, gaugeMat, 4); gaugeT = gaugeR.transform;
            domeMesh = Dome(48, 14); domeMat = Make("NLS/Glow"); domeMat.SetFloat("_Kind", 1); domeMat.SetFloat("_Cull", (float)CullMode.Back); domeMat.SetColor("_Tint", Rgb(.10f, .42f, .46f)); domeMat.renderQueue = 3055; domeR = Show("Dome", domeMesh, domeMat, 0); domeT = domeR.transform;
            wallMesh = Wall(96); wallMat = Make("NLS/Glow"); wallMat.SetFloat("_Kind", 4); wallMat.renderQueue = 3056; wallR = Show("Mist wall", wallMesh, wallMat, 0); wallT = wallR.transform;
            bowMesh = Annulus(72, .86f, 1, 3.1416f); bowMat = Make("NLS/Glow"); bowMat.SetFloat("_Kind", 2); bowMat.renderQueue = 3052; bowR = Show("Rainbow", bowMesh, bowMat, 0); bowT = bowR.transform;
            hazeMat = Make("NLS/Haze2"); hazeMat.renderQueue = 2850; hazeR = Show("Hot air", Quad(), hazeMat, 4); hazeT = hazeR.transform; gaugeR.enabled = domeR.enabled = wallR.enabled = bowR.enabled = hazeR.enabled = false;
        }
        const MeshUpdateFlags Quiet = MeshUpdateFlags.DontRecalculateBounds | MeshUpdateFlags.DontValidateIndices | MeshUpdateFlags.DontNotifyMeshUsers; static readonly Bounds Everywhere = new(Vector3.zero, Vector3.one * 4000);
        static Mesh Dyn(string s) { var m = new Mesh { name = s, hideFlags = HideFlags.DontSave }; m.MarkDynamic(); return m; }
        Material Make(string s) { var m = new Material(Refs.Shader(s)) { name = s, hideFlags = HideFlags.DontSave }; if (m.HasProperty("_Billow")) m.SetTexture("_Billow", billow); return m; }
        MeshRenderer Show(string s, Mesh m, Material a, int layer)
        {
            var o = new GameObject(s) { layer = layer }; o.transform.SetParent(transform, false); o.AddComponent<MeshFilter>().sharedMesh = m; var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = a; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; r.allowOcclusionWhenDynamic = false; r.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion; return r;
        }
        static Mesh Annulus(int k, float a, float b, float turn)
        {
            var v = new Vector3[(k + 1) * 2]; var u = new Vector2[v.Length]; var ix = new int[k * 6]; bool flat = turn > 4;
            for (int i = 0; i <= k; i++) { float f = i / (float)k, w = f * turn, c = Mathf.Cos(w), s = Mathf.Sin(w); for (int j = 0; j < 2; j++) { float r = j == 0 ? a : b; v[i * 2 + j] = flat ? new Vector3(-s * r, 0, -c * r) : new Vector3(c * r, s * r, 0); u[i * 2 + j] = new Vector2(f, j); } if (i < k) { int o = i * 6, q = i * 2; ix[o] = q; ix[o + 1] = ix[o + 4] = q + 1; ix[o + 2] = ix[o + 3] = q + 2; ix[o + 5] = q + 3; } }
            var m = new Mesh { vertices = v, uv = u, triangles = ix, hideFlags = HideFlags.DontSave }; m.bounds = new Bounds(Vector3.zero, Vector3.one * 3); return m;
        }
        static Mesh Dome(int k, int rows)
        {
            var v = new List<Vector3>(); var u = new List<Vector2>(); var ix = new List<int>();
            for (int j = 0; j <= rows; j++) for (int i = 0; i <= k; i++) { float e = j / (float)rows * 1.5708f, w = i / (float)k * 6.2832f; v.Add(new Vector3(Mathf.Cos(w) * Mathf.Cos(e), Mathf.Sin(e), Mathf.Sin(w) * Mathf.Cos(e))); u.Add(new Vector2(i / (float)k, j / (float)rows)); if (i < k && j < rows) { int o = j * (k + 1) + i, p = o + k + 1; ix.Add(o); ix.Add(p); ix.Add(o + 1); ix.Add(o + 1); ix.Add(p); ix.Add(p + 1); } }
            var m = new Mesh { hideFlags = HideFlags.DontSave }; m.SetVertices(v); m.SetNormals(v); m.SetUVs(0, u); m.SetTriangles(ix, 0); m.bounds = new Bounds(Vector3.zero, Vector3.one * 4); return m;
        }
        static Mesh Wall(int k)
        {
            var v = new Vector3[(k + 1) * 2]; var u = new Vector2[v.Length]; var ix = new int[k * 6];
            for (int i = 0; i <= k; i++) { float f = i / (float)k, w = f * 6.2832f; for (int j = 0; j < 2; j++) { v[i * 2 + j] = new Vector3(Mathf.Cos(w), j, Mathf.Sin(w)); u[i * 2 + j] = new Vector2(f, j); } if (i < k) { int o = i * 6, q = i * 2; ix[o] = q; ix[o + 1] = ix[o + 4] = q + 1; ix[o + 2] = ix[o + 3] = q + 2; ix[o + 5] = q + 3; } }
            var m = new Mesh { vertices = v, uv = u, triangles = ix, hideFlags = HideFlags.DontSave }; m.bounds = new Bounds(Vector3.zero, Vector3.one * 4); return m;
        }
        static Mesh Quad() => new() { vertices = new[] { new Vector3(-1, -1), new Vector3(1, -1), new Vector3(-1, 1), new Vector3(1, 1) }, uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one }, triangles = new[] { 0, 2, 1, 1, 2, 3 }, hideFlags = HideFlags.DontSave };

        // Cauliflower lumps (r), their slope (gb) and soft wisps (a), tileable. Made here in a few milliseconds, so it never depends on an import setting.
        static Texture2D Billows()
        {
            const int N = 256; var h = new float[N * N]; var w = new float[N * N]; var px = new Color32[N * N];
            static float H(int x, int y, int s) { uint q = (uint)(x * 374761393 + y * 668265263 + s * 974634777); q = (q ^ (q >> 13)) * 1274126177; return ((q ^ (q >> 16)) & 0xFFFF) / 65535f; }
            static float Cells(float x, float y, int f, int s)
            {
                x *= f; y *= f; int ix = (int)x, iy = (int)y; float m = 9; for (int j = -1; j <= 1; j++) for (int i = -1; i <= 1; i++) { int cx = (ix + i + f) % f, cy = (iy + j + f) % f; float dx = ix + i + H(cx, cy, s) - x, dy = iy + j + H(cx, cy, s + 9) - y, d = dx * dx + dy * dy; if (d < m) m = d; }
                return Mathf.Sqrt(Mathf.Max(0, 1 - m));     // the top half of a ball in every cell
            }
            static float Val(float x, float y, int f, int s) { x *= f; y *= f; int ix = (int)x, iy = (int)y; float a = x - ix, b = y - iy; a = a * a * (3 - 2 * a); b = b * b * (3 - 2 * b); int x1 = (ix + 1) % f, y1 = (iy + 1) % f; ix %= f; iy %= f; return Mathf.Lerp(Mathf.Lerp(H(ix, iy, s), H(x1, iy, s), a), Mathf.Lerp(H(ix, y1, s), H(x1, y1, s), a), b); }
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float u = (x + .5f) / N, v = (y + .5f) / N, k = 0, q = .5f; for (int o = 0; o < 5; o++) { k += Val(u, v, 6 << o, o + 40) * q; q *= .5f; } w[y * N + x] = k;
                    float du = (Val(u, v, 9, 3) - .5f) * .05f, dv = (Val(u, v, 9, 5) - .5f) * .05f; u = (u + du + 1) % 1; v = (v + dv + 1) % 1; h[y * N + x] = Cells(u, v, 5, 1) * .62f + Cells(u, v, 11, 2) * .22f + Cells(u, v, 23, 3) * .055f;
                }
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
                {
                    float a = h[y * N + (x + 1) % N] - h[y * N + (x + N - 1) % N], b = h[(y + 1) % N * N + x] - h[(y + N - 1) % N * N + x]; float hh = Mathf.Clamp01((h[y * N + x] - .58f) * 2.4f), ww = Mathf.Clamp01((w[y * N + x] - .5f) * 1.9f + .5f);
                    px[y * N + x] = new Color32((byte)(hh * 255), (byte)(Mathf.Clamp01(a * 9 + .5f) * 255), (byte)(Mathf.Clamp01(b * 9 + .5f) * 255), (byte)(ww * 255));
                }
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, true, true) { name = "Billows", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.DontSave }; tex.SetPixels32(px); tex.Apply(true, true); return tex;
        }

        public void OnQuality(int tier)
        {
            tier = Mathf.Clamp(tier, 0, 3); cap = Caps[tier]; much = Amounts[tier]; if (n > cap) n = cap;
            var rp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset; mat.SetFloat("_Soft", rp && rp.supportsCameraDepthTexture && tier > 0 ? 1 : 0); hazeOk = rp && rp.supportsCameraOpaqueTexture && tier >= 2; if (!hazeOk) hazeR.enabled = false;
        }
        bool hazeOk;
        public void OnReset(Game game)
        {
            g = game; n = 0; jets.Clear(); spots.Clear(); vents = 0; pops.Clear(); plans.Clear(); bolts.Clear(); vines.Clear(); shocks[0] = shocks[1] = default; dome = default; Hush = 0; bow = 0; press = 0; trails.Clear(); fires.Clear(); fumes.Clear(); Shake.Reset(); gaugeR.enabled = domeR.enabled = wallR.enabled = bowR.enabled = hazeR.enabled = false;
        }

        // ---------------------------------------------------------------- what is going on
        sealed class Jet { public int Vent; public float Pow, T, Dur; public Vector3 P; public bool Done, Away, Gold; }
        struct Spot { public Vector3 P; public float Amt, Acc; }
        struct Fire { public Vector3 P; public float T, Amt; }
        struct Shock { public Vector3 P; public float R, V, H, Max; }
        struct DomeS { public Vector3 P; public float T, Rise, Hold, Size, Hot; public bool On; }
        readonly List<Jet> jets = new(); readonly List<Spot> spots = new(48); readonly List<Fire> fires = new(24); readonly List<Spot> fumes = new(16); readonly Shock[] shocks = new Shock[2]; DomeS dome; float bow, press, pressWas, flash, inBand, breath; int vents; readonly List<(float at, Action go)> plans = new();
        readonly Dictionary<Bomb, float> trails = new();
        void At(float later, Action go) => plans.Add((t + later, go));
        static Vector3 V(Ev e) => new(e.X, e.Y, e.Z); static Vector3 Qv(Ev e) => new(e.QX, e.QY, e.QZ);
        float Ground(Vector3 p) => Mathf.Max(g.F.Top(p.x, p.z), g.F.SeaY);
        bool Wet(Vector3 p) => g.F.Top(p.x, p.z) < g.F.SeaY;
        static bool On(Vector3 p) => p.x > -63 && p.x < 63 && p.z > -63 && p.z < 63;
        Vector3 VentAt(int i) { if (i >= 0 && i < g.Vents.Count) { var v = g.Vents[i]; return new Vector3(v.X, v.Y, v.Z); } return new Vector3(0, g.F.Top(0, 0), 0); }

        /// <summary>How far the sea is lifted here right now by a shock ring: boats bob on it.</summary>
        public static float SeaKick(float x, float z) { if (I == null) return 0; float h = 0; for (int i = 0; i < 2; i++) { var s = I.shocks[i]; if (s.H <= 0) continue; float d = Mathf.Sqrt((x - s.P.x) * (x - s.P.x) + (z - s.P.z) * (z - s.P.z)) - s.R; h += s.H * Mathf.Exp(-d * d * .06f) * Mathf.Cos(d * .9f); } return h; }

        public void Frame(Game game, float dt, float alpha)
        {
            g = game; if (!cam) cam = Camera.main; if (!cam) return; t += dt; sea = g.F.SeaY; deep = g.Act == 5 && g.Depth > 1 && g.Phase != Phase.Ending && g.Phase != Phase.Credits; inside = cam.transform.position.y < -150;
            Shake.Step(dt, 1);      // Rig scales it by the setting
            float vdt = dt * Shake.View; float wa = t * .021f + 1; float ws = .9f + Mathf.PerlinNoise(t * .11f, 3) * 1.1f + g.Rain * .8f; Wind = deep ? new Vector3(Mathf.Cos(wa) * .16f, 0, Mathf.Sin(wa) * .16f) : new Vector3(Mathf.Cos(wa) * ws, 0, Mathf.Sin(wa) * ws);
            for (int i = 0; i < plans.Count; i++) if (plans[i].at <= t) { var go = plans[i].go; plans.RemoveAt(i--); go(); }
            if (!inside) { Pressing(vdt); Venting(vdt); BombTrails(); Contacts(vdt); Weather(vdt); Wander(vdt); Sleeping(vdt); }
            Big(vdt); Simulate(vdt);
        }

        // Pressure: the ground trembles, the throat glows, dust jumps off the rim, a ring fills.
        void Pressing(float dt)
        {
            float full = Mathf.Max(1, g.Band1), to = g.Holding ? Mathf.Clamp(g.Pressure / full, 0, 1.15f) : 0; press = g.Holding ? to : Mathf.MoveTowards(press, 0, dt * 5); flash = Mathf.MoveTowards(flash, 0, dt * 2.6f); var p = VentAt(0); bool wet = p.y < sea && !deep; float top = wet ? sea : Mathf.Max(p.y, g.F.Top(p.x, p.z));
            bool band = g.Holding && g.Pressure >= g.Band0 && g.Pressure <= g.Band1 + .001f; inBand = Mathf.MoveTowards(inBand, band ? 1 : 0, dt * 9); if (g.Holding) breath = 1; else breath = Mathf.MoveTowards(breath, 0, dt * 3.2f);
            gaugeR.enabled = breath > .01f && g.Phase != Phase.Dormant;
            if (gaugeR.enabled)
            {
                var at = new Vector3(p.x, top + .7f, p.z); float d = Vector3.Distance(cam.transform.position, at), r = Mathf.Max(2.3f, d * Mathf.Tan(cam.fieldOfView * .00873f) * .16f) * (1 + (1 - breath) * .35f + flash * .1f + inBand * .03f * Mathf.Sin(t * 26)); if (g.Holding) pressWas = g.Pressure / full;
                gaugeT.SetPositionAndRotation(at, Quaternion.Euler(0, cam.transform.eulerAngles.y, 0)); gaugeT.localScale = new Vector3(r, 1, r); gaugeMat.SetVector("_P", new Vector4(Mathf.Clamp01(pressWas), g.Band0 / full, Mathf.Min(g.Band1 / full, 1), breath)); gaugeMat.SetVector("_Q", new Vector4(inBand, flash, 0, 0));
            }
            if (!g.Holding || press < .02f) return; float q = press * press; Shake.Rumble(q * (band ? 1.2f : .9f));
            if (wet)
            {   // under water: a red light and the sea starting to boil
                for (int i = Per(0, 3 + press * 16 * much, dt); i > 0; i--) { var o = Round(R(0, .6f + press * 1.4f)); ref var b = ref Add(K.Bubble, new Vector3(p.x, sea + .05f, p.z) + o, Vector3.up * .15f, Foam, .05f, R(.12f, .3f), R(.25f, .6f)); b.Em = .1f; } for (int i = Per(1, press * 7, dt); i > 0; i--) { ref var b = ref Puff(new Vector3(p.x, sea + .1f, p.z) + Round(R(0, 1.2f)), Vector3.up * R(.6f, 1.5f), Steamy, .5f * press, .25f, 1.1f, 1.6f); b.Heat = .4f * press; b.Em = .6f; }
                if (Per(2, 5, dt) > 0) { Ring(new Vector3(p.x, sea + .06f, p.z), Foam, .4f, 2.2f + press * 2.5f, .9f, 0, .35f * press); Glow(new Vector3(p.x, sea + .15f, p.z), Rgb(1, .30f, .07f), 1.4f + press * 2.4f, .35f + press * .9f, .35f); }
                return;
            }
            if (Per(2, 14, dt) > 0) { Glow(new Vector3(p.x, top + .25f, p.z), Rgb(1, .36f, .08f), .8f + press * 2.4f, .25f + q * 2.6f, .16f); }
            if (deep) { for (int i = Per(0, press * 16 * much, dt); i > 0; i--) Bubbles(p + Round(R(0, 1)), 1, .2f); return; }
            for (int i = Per(0, (4 + 44 * q) * much, dt); i > 0; i--)
            {   // grit hopping on the rim
                var o = Round(R(.8f, 2.6f)); var s = new Vector3(p.x, 0, p.z) + o; s.y = Ground(s) + .04f; ref var b = ref Add(K.Flake, s, new Vector3(o.x * .15f, R(.6f, 1.9f) * press, o.z * .15f), Rgb(.17f, .13f, .11f), R(.03f, .075f), .03f, R(.25f, .45f)); b.G = 7; b.Em = 0; b.Out = .1f;
                if (R() < .3f) Puff(s, o.normalized * R(.2f, .8f) + Vector3.up * .25f, Dusty, .26f * press, .12f, .7f, R(.6f, 1.1f), K.Wisp);
            }
            for (int i = Per(1, 5 * press + q * 8, dt); i > 0; i--) { ref var b = ref Puff(new Vector3(p.x, top + .2f, p.z) + Round(R(0, .35f)), Vector3.up * R(.8f, 1.8f), Rgb(.62f, .56f, .53f), .3f + .25f * press, .2f, .95f, R(.9f, 1.6f)); b.Heat = .55f * press; b.Em = 2 * q; }
            if (press > .55f) for (int i = Per(3, (press - .5f) * 40 * much, dt); i > 0; i--) Spark(new Vector3(p.x, top + .1f, p.z), Ball() * .7f + Vector3.up * R(1.5f, 3.4f) * press, Ember, R(.03f, .06f), R(.4f, .8f), 4);
            // The sea shivers in small rings along the shore.
            for (int i = Per(4, 26 * q, dt); i > 0; i--) { var c = Coast(6); if (c.y > -900) { Ring(c, Foam, .08f, R(.35f, .8f), .5f, 0, .5f * press); if (R() < .4f) Drops(c, 1, 1.3f, .15f, .06f); } }
        }
        // A random place where the sea touches land, or y = -999.
        Vector3 Coast(int tries) { var f = g.F; for (int i = 0; i < tries * 8; i++) { int x = 8 + (int)(R() * 240), z = 8 + (int)(R() * 240), k = Field.At(x, z); if (f.H[k] < sea && f.H[k] > sea - .5f) return new Vector3(Field.WX(x), sea + .05f, Field.WX(z)); } return new Vector3(0, -999, 0); }

        // ---------------------------------------------------------------- eruptions
        void Erupts(int vent, Vector3 at, float pow, bool lucky)
        {
            pow = Mathf.Clamp(pow, .04f, 1.7f); var p = VentAt(vent); bool away = at != Vector3.zero && (at.x - p.x) * (at.x - p.x) + (at.z - p.z) * (at.z - p.z) > 2; if (away) p = at; bool wet = p.y < sea - .3f && !deep; var top = new Vector3(p.x, wet ? sea : p.y, p.z);
            jets.RemoveAll(x => x.Vent == vent && x.Away == away); if (jets.Count < 6) jets.Add(new Jet { Vent = vent, Pow = pow, Dur = .9f + pow * 2.6f, P = p, Away = away, Gold = lucky });
            Shake.Add(.16f + pow * .52f); if (pow > .85f) Shake.Slow(.12f); Startle?.Invoke(top, 6 + pow * 22);
            Color hot = Rgb(1, .52f, .16f); Glow(top + Vector3.up * (.4f + pow), hot, 2 + pow * 6, 1.4f + pow * 2.2f, .3f + pow * .25f); if (Prefs.Flashes) Flash(top + Vector3.up * (1 + pow * 3), hot * (1 + pow * 2), 6 + pow * 14, .35f);
            int k = (int)((8 + pow * 46) * much); float h = Height(pow); for (int i = 0; i < k; i++) Blob(top, h * R(.5f, 1.15f), .30f, pow);
            for (int i = 0; i < k; i++) Ejecta(top, h * R(.3f, 1.25f), .5f);
            for (int i = (int)(5 + pow * 12); i > 0; i--) { var d = Round(1); if (wet) Puff(top + d * .4f, d * R(1, 3 + pow * 3) + Vector3.up * R(.5f, 2), Steamy, .7f, .3f, (1.5f + pow * 2) * Mathf.Lerp(.55f, 1, Mathf.Clamp01(g.Area / 500)), R(.9f, 1.7f)).Drag = 1.8f; else Puff(top + d * .5f, d * R(1, 3 + pow * 4) + Vector3.up * R(.2f, 1.2f), Dusty, .5f, .3f, 1.2f + pow * 1.6f, R(1, 2), K.Wisp).Drag = 2; }
            if (wet) { Drops(top, (int)((14 + pow * 40) * much), 4 + pow * 7, 1.5f + pow * 2, .09f + pow * .1f); Ring(top + Vector3.up * .06f, Foam, .5f, 4 + pow * 9, 1.6f, 0, .5f); dome = new DomeS { P = new Vector3(p.x, sea, p.z), Rise = .28f, Hold = .02f, Size = 1.2f + pow * 1.6f, Hot = 1, On = true }; }
            if (pow > .55f && !deep) Wave(new Vector3(p.x, sea, p.z), 18 + pow * 10, .12f + pow * .25f, 40 + pow * 50);
            if (pow > .8f && t - waveAt < .01f) Ring(top + Vector3.up * 1.2f, Rgb(1, .93f, .85f), 1, 10 + pow * 12, .7f, 0, .25f);
            if (lucky) Lucky(top);
        }
        float luckyAt = -9;
        void Lucky(Vector3 p) { if (t - luckyAt < .8f) return; luckyAt = t; flash = 1; Ring(p + Vector3.up * .5f, Gold, 1, 7, .7f, 2.6f); Ring(new Vector3(p.x, Mathf.Max(sea, p.y * .3f) + .12f, p.z), Gold, 2, 26, 1.5f, 1.5f); Glow(p + Vector3.up * 1.5f, Gold, 7, 1.6f, .5f); for (int i = 0; i < 34; i++) { var d = Round(1); Sparkle(p + d * 1.5f + Vector3.up * .6f, Gold, d * R(2, 5) + Vector3.up * R(1, 4), R(.12f, .34f)); } }
        float Height(float pow) => Mathf.Lerp(1.1f, 12.5f, Mathf.Pow(Mathf.Clamp01(pow / 1.5f), 1.15f)) * (g.Temper == Temper.Steep ? 1.25f : g.Temper == Temper.Gentle ? .62f : 1) * (g.Recipe == Recipe.Runny ? 1.1f : g.Recipe == Recipe.Thick ? .85f : 1) * (deep ? .5f : 1);
        const float Fall = 7.2f;
        void Blob(Vector3 p, float h, float wide, float pow)
        {
            if (g.Temper == Temper.Gentle) wide *= 1.35f; else if (g.Temper == Temper.Steep) wide *= .75f; float up = Mathf.Sqrt(2 * Fall * h); var d = Round(R(0, 1)) * (up * wide); float s = R(.09f, .2f) * (1 + pow * .9f) * (g.Recipe == Recipe.Thick ? 1.5f : g.Recipe == Recipe.Runny ? .75f : 1);
            ref var b = ref Add(K.Blob, p + Ball() * .15f, d + Vector3.up * up, Color.white, s, s * .9f, 7); b.Mode = M.Stretch; b.Stretch = .028f; b.G = Fall; b.Drag = deep ? 1.1f : .06f; b.Does = F.Lava | F.Cool | (s > .3f ? F.Trail : 0); b.Heat = 1; b.Em = g.Recipe == Recipe.Glass ? 2.3f : 1.6f; b.Out = .03f; b.In = .01f;
        }
        void Ejecta(Vector3 p, float h, float wide) { float up = Mathf.Sqrt(2 * Fall * h); var d = Round(R(0, 1)) * (up * wide); ref var b = ref Spark(p, d + Vector3.up * up, R() < .5f ? Ember : Rgb(1, .72f, .32f), R(.028f, .075f), R(1.1f, 2.8f), 5); b.G = Fall * .8f; b.Drag = deep ? 1.6f : .3f; b.Air = .15f; b.Turb = 1.2f; b.Does = F.Dies | F.Cool; b.Heat = 1; }

        void Venting(float dt)
        {
            vents = 0; int nv = g.Vents.Count; Vector4 warm = Vector4.zero;
            for (int j = jets.Count - 1; j >= 0; j--)
            {
                var x = jets[j]; x.T += dt; bool going = x.T < x.Dur || g.Erupting && !x.Done; if (x.Done && x.T > .5f || !going || x.T > 14) { jets.RemoveAt(j); continue; }
                var v = x.Away ? x.P : VentAt(x.Vent); bool wet = v.y < sea - .3f && !deep; var from = new Vector3(v.x, wet ? sea : v.y + .1f, v.z); float env = Mathf.Min(1, x.T * 8 + .4f) * (x.T < x.Dur ? 1 : .55f) * (.8f + .35f * Mathf.PerlinNoise(t * 3.1f, x.Vent * 7)), pow = x.Pow * env; Jetting(from, pow, wet, dt, j < 3 ? j : 3, x.Gold);
            }
            for (int i = 0; i < nv; i++)
            {   // vents that run without an eruption: a low fountain, a breath of smoke
                var v = g.Vents[i]; if (!v.Open || v.Flow <= .01f && v.Glow <= .03f) continue; vents++; bool busy = false; foreach (var x in jets) if (x.Vent == i) busy = true; if (busy) continue; bool wet = v.Y < sea - .3f; var p = new Vector3(v.X, wet && !deep ? sea : v.Y + .1f, v.Z); float f = Mathf.Clamp01(v.Flow * .06f);
                if (v.Kind == 3) continue;
                if (R() < dt * (1.2f + v.Glow * 2)) { ref var b = ref Puff(p + Round(R(0, .3f)), Vector3.up * R(.5f, 1.1f), wet ? Steamy : Rgb(.72f, .68f, .66f), .32f, .22f, 1.6f, R(2, 3.4f)); b.Heat = .5f; b.Em = v.Glow; }
                if (f > .02f) { if (R() < dt * 26 * f * much) Blob(p, .5f + f * 2, .35f, f); if (R() < dt * 30 * f * much) Ejecta(p, .6f + f * 2.4f, .4f); if (R() < dt * 9) Glow(p + Vector3.up * .3f, Rgb(1, .42f, .1f), 1 + f * 2, .4f + f, .2f); }
            }
            if (hazeOk) { float hp = jets.Count > 0 ? 1 : press * .6f; hazeR.enabled = hp > .05f && !deep && !inside && VentAt(0).y > sea; if (hazeR.enabled) { var p = VentAt(0) + Vector3.up * 2.6f; hazeT.SetPositionAndRotation(p, cam.transform.rotation); hazeT.localScale = new Vector3(2.2f + hp, 3.2f + hp * 1.5f, 1); hazeMat.SetFloat("_P", hp); } }
        }
        void Jetting(Vector3 p, float pow, bool wet, float dt, int s, bool gold)
        {
            float h = Height(pow); s = 5 + s * 4; bool loud = g.Temper == Temper.Loud; Shake.Rumble(.35f + pow * .9f);
            for (int i = Per(s, (10 + 62 * pow) * much, dt); i > 0; i--) Blob(p, h * R(.35f, 1.1f), .27f, pow);
            for (int i = Per(s + 1, (16 + 120 * pow) * much, dt); i > 0; i--) Ejecta(p, h * R(.4f, 1.3f), .42f);
            for (int i = Per(s + 2, 30 + 20 * pow, dt); i > 0; i--)
            {   // the fire at the root of the fountain
                float up = Mathf.Sqrt(2 * Fall * h) * R(.35f, .7f), z = .35f + pow * .75f; ref var b = ref Add(K.Flame, p + Round(R(0, .22f)) + Vector3.up * .1f, Round(R(0, .7f)) + Vector3.up * up, Color.white, z * R(.5f, .9f), z * R(.9f, 1.4f), R(.28f, .55f)); b.Mode = M.Up; b.Tall = 1.9f; b.Drag = 1.2f; b.Heat = 1; b.Em = 1.1f; b.In = .1f; b.Out = .5f;
                if ((i & 3) == 0) Glow(p + Vector3.up * h * R(.1f, .5f), Rgb(1, .40f, .10f), 1.2f + pow * 3.6f, .5f + pow * .35f, .22f);
            }
            // Just right: gold dust rides up with the fountain and hangs in the air.
            if (gold && R() < dt * 34 * Mathf.Max(.5f, much)) { float up = Mathf.Sqrt(2 * 3 * h) * R(.6f, 1.15f); ref var b = ref Add(K.Glint, p + Ball() * .3f + Vector3.up * .5f, Round(R(.3f, 1)) * up * .3f + Vector3.up * up, R() < .7f ? Gold : Rgb(1, .95f, .8f), .10f, R(.22f, .5f), R(1.2f, 2.4f)); b.G = 3; b.Drag = .3f; b.Air = .3f; b.Turb = 1; b.Em = 3.2f; b.In = .08f; b.Out = .6f; }
            float young = Mathf.Lerp(.5f, 1, Mathf.Clamp01(g.Area / 500));       // a young island makes a thin column that lifts off quickly
            float smoke = (3 + 15 * pow * pow + 5 * pow) * (loud ? 1.6f : g.Temper == Temper.Gentle ? .6f : 1) * Mathf.Lerp(.7f, 1, much);
            for (int i = Per(s + 3, smoke, dt); i > 0; i--)
            {
                float big = (.5f + pow * 1.5f) * young, up = (2.6f + pow * 7.5f) * (wet || young < 1 ? 1.25f : 1), a = R(.55f, .9f); var c = wet ? Color.Lerp(Steamy, Rgb(.6f, .58f, .57f), pow * .5f) : Color.Lerp(Rgb(.46f, .42f, .40f), Rgb(.20f, .18f, .185f), Mathf.Clamp01(pow * (loud ? 1.2f : .8f)) * R(.7f, 1)); if (deep) { c = Rgb(.10f, .10f, .12f); up *= .45f; }
                ref var b = ref Puff(p + Round(R(0, .35f) * big) + Vector3.up * (.5f + h * R(young < 1 ? .3f : 0, young < 1 ? .6f : .35f)), Round(R(0, .9f)) + Vector3.up * up * R(.75f, 1.1f), c, a, big * .55f, big * R(2.4f, 3.7f), R(4.2f, 7.2f) * (.75f + pow * .3f)); b.Drag = .42f; b.G = -.35f; b.Air = .30f; b.Turb = .8f; b.Heat = .82f; b.Em = .7f; b.Does = F.Cool; b.In = .05f;
            }
            if (loud && pow > .7f && R() < dt * .8f) { var c = p + Vector3.up * R(6, 14) + Ball() * 3; Lightning(c, c + Ball() * 5 + Vector3.down * 3, .5f); }
        }

        void BombTrails()
        {
            if (g.Bombs.Count == 0) { if (trails.Count > 0) trails.Clear(); return; } float every = .035f / Mathf.Max(.5f, much);
            for (int i = 0; i < g.Bombs.Count; i++)
            {
                var b = g.Bombs[i]; trails.TryGetValue(b, out var last); if (t - last < every) continue; trails[b] = t; var p = new Vector3(b.X, b.Y, b.Z); if (deep) { Bubbles(p, 1, b.R); continue; }
                ref var q = ref Puff(p + Ball() * b.R * .3f, new Vector3(b.VX, b.VY, b.VZ) * .08f, Rgb(.33f, .29f, .28f), .6f, b.R * .8f, b.R * 2.6f, R(.9f, 1.7f)); q.Heat = .85f; q.Em = 2.4f * b.Heat; q.Does = F.Cool; q.Air = .4f;
                Glow(p, Rgb(1, .42f, .1f), b.R * 3.2f, .7f * b.Heat, .10f); if (R() < .7f) { ref var s = ref Spark(p + Ball() * b.R * .5f, new Vector3(b.VX, b.VY, b.VZ) * .3f + Ball() * 1.4f, Ember, R(.04f, .08f), R(.4f, 1), 5); s.Does = F.Dies; }
            }
        }

        // ---------------------------------------------------------------- lava meets water, fresh rock, burning
        void Steam(Vector3 p, float amt)
        {
            int best = -1; float d = 2.2f; for (int i = 0; i < spots.Count; i++) { float e = (spots[i].P - p).sqrMagnitude; if (e < d) { d = e; best = i; } } amt = Mathf.Clamp(.35f + amt * .12f, .35f, 1.6f);
            if (best >= 0) { var s = spots[best]; s.Amt = Mathf.Min(1.8f, s.Amt + amt * .35f); s.P = Vector3.Lerp(s.P, p, .3f); spots[best] = s; return; }
            if (spots.Count < 40) spots.Add(new Spot { P = p, Amt = amt }); else { int k = (int)(R() * 40); spots[k] = new Spot { P = p, Amt = amt }; }
        }
        /// Steam is as big as the land it comes from: on the first day it must not hide the first rock.
        void Contacts(float dt)
        {
            float small = Mathf.Lerp(.42f, 1, Mathf.Clamp01(g.Area / 500)), share = Mathf.Min(1, 14f / Mathf.Max(1, spots.Count)) * Mathf.Lerp(.6f, 1, small) * Mathf.Lerp(.6f, 1.1f, much);
            for (int i = spots.Count - 1; i >= 0; i--)
            {
                var s = spots[i]; s.Amt -= dt * .42f; if (s.Amt <= .03f) { spots[i] = spots[^1]; spots.RemoveAt(spots.Count - 1); continue; } float a = Mathf.Min(1, s.Amt); s.Acc += dt * (1.6f + 4.2f * a) * share; var p = s.P; p.y = deep ? p.y : Mathf.Max(sea, p.y);
                while (s.Acc > 1)
                {
                    s.Acc--; if (deep) { Bubbles(p, 3, .2f); continue; } var o = Round(R(0, .8f)); float z = (.6f + a * .9f) * small;
                    ref var b = ref Puff(p + o + Vector3.up * .15f, o * .5f + Vector3.up * R(1.1f, 2.4f), Steamy, R(.6f, .92f) * (.55f + .45f * a) * Mathf.Lerp(.7f, 1, small), .32f * z, R(1.5f, 2.7f) * z, R(2.6f, 4.8f) * Mathf.Lerp(.5f, 1, small)); b.G = -.22f; b.Heat = .62f; b.Em = 1.5f * a; b.Does = F.Cool; b.Turb = .5f;
                    if (R() < .5f) Puff(p + o * 1.4f + Vector3.up * .06f, o * 2.2f + Vector3.up * .15f, Steamy, .5f, .25f, 1.5f * z, 1.7f, K.Wisp).Drag = 1.7f;      // the hiss along the water
                    if (R() < .5f * a) Drops(p + o, 3, R(1.6f, 3.4f), .7f, .06f); if (R() < .4f) Glow(p + Vector3.up * .1f, Rgb(1, .40f, .10f), 1.1f * z, .55f * a, .35f); if (R() < .35f) Ring(p + o + Vector3.up * .05f, Foam, .2f, 1.4f, 1.1f, 0, .45f);
                }
                spots[i] = s;
            }
            for (int i = fires.Count - 1; i >= 0; i--)
            {
                var f = fires[i]; f.T -= dt; if (f.T <= 0) { fires.RemoveAt(i); continue; } fires[i] = f; float k = Mathf.Min(1, f.T) * f.Amt;
                if (R() < dt * 16) { var p = f.P + Round(R(0, .7f)); p.y = Ground(p); ref var b = ref Add(K.Flame, p + Vector3.up * .15f, Vector3.up * R(.4f, 1), Color.white, .22f * (.6f + k), .4f * (.6f + k), R(.35f, .7f)); b.Mode = M.Up; b.Tall = 1.6f; b.Heat = .85f; b.Em = .9f; b.In = .15f; }
                if (R() < dt * 9) Spark(f.P + Round(.4f), Ball() * .7f + Vector3.up * R(1.2f, 2.6f), Ember, .035f, R(.5f, 1.2f), 5).G = -.6f;
                if (R() < dt * 4) { ref var b = ref Puff(f.P + Vector3.up * .5f, Vector3.up * R(.9f, 1.6f), Rgb(.36f, .33f, .31f), .5f * k, .25f, 1.4f, R(1.4f, 2.4f)); b.Heat = .7f; b.Em = 1; b.Does = F.Cool; }
            }
            for (int i = fumes.Count - 1; i >= 0; i--)
            {
                var f = fumes[i]; f.Amt -= dt; if (f.Amt <= 0) { fumes.RemoveAt(i); continue; } f.Acc += dt * 3.2f; while (f.Acc > 1) { f.Acc--; if (deep) Bubbles(f.P, 1, .1f); else Puff(f.P + Round(.08f), Vector3.up * R(.6f, 1.1f), Steamy, .34f * Mathf.Min(1, f.Amt), .10f, R(.7f, 1.2f), R(1.6f, 2.8f), K.Wisp).Turb = .5f; } fumes[i] = f;
            }
        }
        void Bubbles(Vector3 p, int k, float wide) { for (int i = 0; i < k; i++) { ref var b = ref Add(K.Bubble, p + Ball() * wide, Vector3.up * R(1, 2.2f) + Ball() * .3f, Rgb(.7f, .95f, 1, .8f), R(.03f, .10f), R(.06f, .16f), R(1.2f, 3)); b.Turb = 1.2f; b.Em = .12f; b.Out = .15f; } }
        void Hiss(Vector3 p, float s) { p.y = sea + .04f; ref var b = ref Puff(p, Vector3.up * R(.7f, 1.4f), Steamy, .6f, .12f + s * .5f, .5f + s * 2.4f, R(.8f, 1.5f), s > .12f ? K.Billow : K.Wisp); b.Heat = .4f; b.Em = .8f; if (s > .08f) { Ring(p, Foam, .08f, .5f + s * 3, .7f, 0, .6f); Drops(p, 2 + (int)(s * 10), 1.6f + s * 4, .5f, .05f + s * .1f); } }
        void Splat(Vector3 p, float s, float heat)
        {
            Glow(p + Vector3.up * .12f, Rgb(1, .45f, .12f), .5f + s * 4.5f, .9f * heat + .2f, .28f); int k = s > .16f ? 4 : 2;
            for (int i = 0; i < k; i++) { ref var b = ref Spark(p + Vector3.up * .05f, Round(R(.5f, 1.8f)) + Vector3.up * R(1, 2.6f), Ember, R(.03f, .06f), R(.3f, .7f), 4); b.Does = F.Dies; }
        }

        // ---------------------------------------------------------------- weather, small life of the air, things found by looking at random cells
        void Weather(float dt)
        {
            var f = g.F; float night = Night(), day = 1 - night; var ct = cam.transform; Vector3 eye = ct.position, fwd = ct.forward, right = ct.right, up = ct.up; float hh = Mathf.Tan(cam.fieldOfView * .00873f) * 1.15f, hw = hh * cam.aspect, reach = Mathf.Clamp(eye.y > sea && fwd.y < -.05f ? (eye.y - sea) / -fwd.y : 80, 40, 150);
            int tries = deep ? 30 : 64; for (int q = 0; q < tries; q++)
            {
                int x = 2 + (int)(R() * 252), z = 2 + (int)(R() * 252), k = Field.At(x, z); float h = f.H[k]; var p = new Vector3(Field.WX(x), h + f.L[k], Field.WX(z));
                if (f.L[k] > .04f && f.E[k] > .35f)
                {
                    if (!deep && h < sea + .12f && h > sea - 1.2f && p.y > sea - .35f) { if (R() < .5f) Steam(new Vector3(p.x, sea, p.z), 2); }
                    else if (f.E[k] > .6f && R() < .5f) { if (deep) Bubbles(p, 2, .2f); else { Spark(p + Vector3.up * .05f, Ball() * .4f + Vector3.up * R(.8f, 1.8f), Ember, R(.025f, .05f), R(.4f, .9f), 4).G = 2.5f; if (R() < .3f) Puff(p + Vector3.up * .1f, Vector3.up * .6f, Rgb(.7f, .66f, .64f), .2f, .2f, 1.1f, 1.8f, K.Wisp); } }
                }
                else if (f.Fresh[k] > .3f && (h > sea + .05f || deep)) { if (fumes.Count < 12 && R() < .06f) fumes.Add(new Spot { P = p, Amt = R(3, 7) }); }
                else if (f.Pool[k] > .06f) { if (R() < .22f) Puff(new Vector3(p.x, h + f.Pool[k] + .05f, p.z), Vector3.up * .35f, Steamy, .28f, .3f, 1.3f, R(1.8f, 3), K.Wisp); }
                else if (h > sea + .1f && f.Life[k] > .32f && !deep)
                {
                    if (night > .5f) { if (tags[tFly] < 46 * much && R() < .16f) { ref var b = ref Add(K.Glow, p + Vector3.up * R(.3f, 1.3f), Ball() * .2f, Rgb(.78f, 1, .30f), .11f, .11f, R(4, 8)); b.Em = 2.6f; b.Heat = 1; b.Does = F.Blink | F.Wander; b.Tag = tFly; b.In = .2f; } }
                    else if (f.Life[k] > .6f && tags[tLeaf] < 26 * much && R() < .05f) Leaf(p + Vector3.up * R(.8f, 1.8f), R() < .22f ? Rgb(.98f, .62f, .72f) : R() < .4f ? Rgb(.80f, .78f, .22f) : Rgb(.34f, .62f, .16f), tLeaf);
                    else if (tags[tMote] < 50 * much && R() < .08f) { ref var b = ref Add(K.Flake, p + Vector3.up * R(.3f, 2), Vector3.up * .08f, Rgb(1, .96f, .78f, .55f), .025f, .025f, R(3, 6)); b.Air = .5f; b.Turb = .4f; b.Tag = tMote; b.In = .25f; b.Em = .15f; }
                }
                else if (!deep && h < sea && h > sea - .22f && R() < .10f) Ring(new Vector3(p.x, sea + .05f, p.z), Foam, .12f, R(.6f, 1.3f), R(1.4f, 2.2f), 0, .30f);
            }
            if (deep)
            {   // marine snow, and the plumes of the smokers
                for (int i = Mathf.Min(4, (int)(230 * much) - tags[tSnow]); i > 0; i--) { float d = R(8, reach); ref var b = ref Add(K.Flake, eye + fwd * d + right * (R(-hw, hw) * d) + up * (R(-hh, hh) * d), Vector3.down * R(.05f, .22f), Rgb(.62f, .86f, .95f, .6f), .0011f * (14 + d), .0012f * (14 + d), R(4, 9)); b.Air = .4f; b.Turb = .12f; b.In = .25f; b.Tag = tSnow; b.Em = .05f; }
                for (int i = 0; i < g.Vents.Count; i++) { var v = g.Vents[i]; if (R() < dt * 5) { ref var b = ref Puff(new Vector3(v.X, v.Y + .3f, v.Z) + Round(.15f), Vector3.up * R(1.1f, 2), Rgb(.09f, .09f, .11f), .75f, .25f, R(1.6f, 2.8f), R(4, 7)); b.Heat = .8f; b.Em = 1.4f; b.Does = F.Cool; b.G = -.12f; } if (R() < dt * 4) Bubbles(new Vector3(v.X, v.Y + .3f, v.Z), 1, .3f); }
                return;
            }
            if (g.Rain > .02f)
            {
                for (int i = Per(20, g.Rain * 620 * much, dt); i > 0; i--) { float d = Mathf.Lerp(6, reach, Mathf.Sqrt(R())); var p = eye + fwd * d + right * (R(-hw, hw) * d) + up * (R(-hh, hh * 1.2f) * d) + Vector3.up * 4; ref var b = ref Add(K.Rain, p, Wind * 1.6f + Vector3.down * R(21, 27), Rgb(1, 1, 1, .34f), .0006f * (14 + d), .0006f * (14 + d), .42f); b.Mode = M.Stretch; b.Stretch = .026f; b.Tag = tRain; b.In = .1f; b.Out = .2f; }
                for (int i = Per(21, g.Rain * 90 * much, dt); i > 0; i--) { var p = eye + fwd * (reach * R(.6f, 1.5f)); p += right * (R(-hw, hw) * reach); if (!On(p)) continue; p.y = Ground(p) + .05f; if (Wet(p)) Ring(p, Foam, .03f, R(.2f, .42f), .45f, 0, .5f); else Drops(p, 1, 1.4f, .5f, .045f); }
            }
            for (int i = 0; i < g.Clouds.Count; i++)
            {   // ash clouds: dark, lumpy, shedding flakes
                var c = g.Clouds[i]; var p = new Vector3(c.X, c.Y, c.Z); float l = Mathf.Clamp01(c.Life); if (R() < dt * 7 * l) { ref var b = ref Puff(p + Vector3.Scale(Ball(), new Vector3(c.R, c.R * .35f, c.R)), new Vector3(c.VX, 0, c.VZ), Rgb(.24f, .21f, .24f), .62f * l, c.R * .35f, c.R * .62f, R(2.6f, 4)); b.Air = 0; b.Drag = 0; b.In = .3f; } if (R() < dt * 34 * l * much) Flakes(p + Vector3.Scale(Ball(), new Vector3(c.R, .3f, c.R)), 1);
            }
            for (int i = 0; i < g.Rafts.Count; i++) { var r = g.Rafts[i]; if (r.Heat > .1f && R() < dt * 5 * r.Heat) Puff(new Vector3(r.X, sea + .2f, r.Z) + Round(r.R * .7f), Vector3.up * .8f, Steamy, .45f * r.Heat, .3f, 1.6f, 2.4f); if (R() < dt * .5f) Ring(new Vector3(r.X, sea + .05f, r.Z), Foam, r.R * .9f, r.R * 1.7f, 1.8f, 0, .22f); }
        }
        float Night() { float d = Mathf.Abs(g.Day - .5f) * 2; return Mathf.Clamp01((d - .46f) * 9); }
        void Flakes(Vector3 p, int k) { for (int i = 0; i < k; i++) { ref var b = ref Add(K.Flake, p + Ball() * .5f, Vector3.down * R(.7f, 1.3f), Rgb(.52f, .49f, .50f, .9f), R(.03f, .075f), .04f, R(4, 7)); b.Air = .5f; b.Turb = .9f; b.Does = F.Dies; b.Em = 0; } }
        void Leaf(Vector3 p, Color c, byte tag = 0) { ref var b = ref Add(K.Leaf, p, Ball() * .4f + Vector3.up * .3f, c, .07f, .07f, R(2.6f, 5)); b.Mode = M.Tumble; b.G = .5f; b.Drag = .8f; b.Air = .9f; b.Turb = 1.6f; b.Tag = tag; b.Out = .15f; }
        void Sparkle(Vector3 p, Color c, Vector3 v, float s) { ref var b = ref Add(K.Glint, p, v, c, s * .3f, s, R(.45f, .95f)); b.Drag = 2.4f; b.Em = 2.6f; b.Out = .6f; b.In = .2f; b.G = 1; }

        // ---------------------------------------------------------------- the small volcano, sleep, and other rare things
        void Wander(float dt)
        {
            if (g.Phase == Phase.Ending && g.LittleOne > .02f) { var p = little; if (R() < dt * 5) Glow(new Vector3(p.x, Mathf.Max(sea, p.y) + .1f, p.z), Rgb(1, .32f, .08f), .8f + g.LittleOne * 1.4f, .35f + g.LittleOne * .5f, .5f); if (R() < dt * 5) Bubbles2(p); }
        }
        Vector3 little = new(9, 0, -7);
        void Bubbles2(Vector3 p) { ref var b = ref Add(K.Bubble, new Vector3(p.x, sea + .05f, p.z) + Round(R(0, .7f)), Vector3.up * .1f, Foam, .03f, R(.08f, .18f), R(.3f, .7f)); b.Em = .1f; }

        sealed class Vine { public Vector3[] P; public int N; public float T, Life; public Color C; }
        readonly List<Vine> vines = new(); float nextVine, sweep;
        void Sleeping(float dt)
        {
            if (g.Phase != Phase.Dormant) { if (vines.Count > 0) Grow(dt); return; } Grow(dt);
            if ((nextVine -= dt) < 0 && vines.Count < (much < .6f ? 8 : 16)) { nextVine = .16f; var c = Coast(20); if (c.y > -900) vines.Add(Vines(c)); }
            // Clouds of centuries sweep over, low and fast.
            if ((sweep -= dt) < 0) { sweep = .07f / Mathf.Lerp(.6f, 1, much); var d = Wind.normalized; var side = new Vector3(-d.z, 0, d.x); ref var b = ref Puff(-d * R(38, 60) + side * R(-46, 46) + Vector3.up * R(13, 22), d * R(22, 34), Rgb(.97f, .97f, 1), .5f, R(4, 7), R(6, 10), R(2.6f, 3.6f)); b.Drag = 0; b.Air = 0; b.In = .3f; b.Out = .4f; }
            if (R() < dt * 26) { int x = 40 + (int)(R() * 176), z = 40 + (int)(R() * 176), k = Field.At(x, z); if (g.F.H[k] > sea) Sparkle(new Vector3(Field.WX(x), g.F.H[k] + .3f, Field.WX(z)), Rgb(.5f, 1, .45f), Vector3.up * .6f, R(.12f, .3f)); }
        }
        Vine Vines(Vector3 c)
        {
            var v = new Vine { P = new Vector3[30], Life = R(2.8f, 4), C = R() < .3f ? Rgb(.75f, 1, .35f) : Rgb(.25f, 1, .45f) }; var f = g.F; float a = R(0, 6.28f), curl = R(-.35f, .35f); var p = c;
            for (int i = 0; i < 30; i++)
            {   // uphill, with a will of its own
                p.y = Mathf.Max(f.Top(p.x, p.z), sea) + .12f; v.P[v.N++] = p; float gx = f.Top(p.x + 1, p.z) - f.Top(p.x - 1, p.z), gz = f.Top(p.x, p.z + 1) - f.Top(p.x, p.z - 1), m = Mathf.Sqrt(gx * gx + gz * gz) + .02f; a += curl + R(-.3f, .3f); var d = new Vector3(gx / m + Mathf.Cos(a) * .7f, 0, gz / m + Mathf.Sin(a) * .7f).normalized; p += d * .55f; if (!On(p)) break;
            }
            return v;
        }
        void Grow(float dt) { for (int i = vines.Count - 1; i >= 0; i--) { var v = vines[i]; v.T += dt; if (v.T > v.Life) { vines.RemoveAt(i); continue; } int h = (int)(Mathf.Min(1, v.T / v.Life * 1.8f) * (v.N - 1)); if (v.T < v.Life * .56f && R() < dt * 9) Sparkle(v.P[h], v.C, Ball() * .5f + Vector3.up * .5f, .16f); } }

        // ---------------------------------------------------------------- big shapes
        float waveAt = -9, waveMax;
        void Wave(Vector3 p, float speed, float h, float max)
        {
            if (t - waveAt < .8f && max <= waveMax * 1.3f) return; waveAt = t; waveMax = max;       // every opening goes off at once: one ring says it, five are a target
            int k = shocks[0].H <= shocks[1].H ? 0 : 1; shocks[k] = new Shock { P = p, R = 1, V = speed, H = h, Max = max }; float life = max / speed; p.y = sea + .09f; Ring(p, Foam, 1, max, life, 0, .6f * Mathf.Clamp01(.35f + h)); if (h > .2f) Ring(p + Vector3.up * .02f, Foam, .6f, max * .72f, life * 1.05f, 0, .18f);
            if (h > .24f) { wall = p; wallR0 = 1; wallV = speed * .92f; wallMax = max * .8f; wallH = 1.2f + h * 7; wallR.enabled = true; }
        }
        Vector3 wall; float wallR0, wallV, wallMax, wallH;
        void Big(float dt)
        {
            for (int i = 0; i < 2; i++) { ref var s = ref shocks[i]; if (s.H <= 0) continue; s.R += s.V * dt; if (s.R > s.Max) s = default; Shader.SetGlobalVector(i == 0 ? sShock0 : sShock1, new Vector4(s.P.x, s.P.z, s.R, s.H * (1 - s.R / Mathf.Max(1, s.Max)))); }
            if (wallR.enabled)
            {
                wallR0 += wallV * dt; float k = wallR0 / wallMax; if (k >= 1) wallR.enabled = false; else { wallT.position = wall - Vector3.up * .1f; float e = Mathf.Sin(Mathf.Clamp01(k * 1.1f + .1f) * 3.1416f); wallT.localScale = new Vector3(wallR0, wallH * (.35f + .65f * e), wallR0); wallMat.SetVector("_P", new Vector4(.62f * Mathf.Min(1, k * 9) * (1 - k) * (1 - k), k * 3, 0, 0)); wallMat.SetColor("_Tint", Rgb(.95f, .97f, 1)); }
            }
            domeR.enabled = dome.On;
            if (dome.On)
            {
                dome.T += dt; float up = Mathf.Clamp01(dome.T / dome.Rise), late = Mathf.Clamp01((dome.T - dome.Rise - dome.Hold) / (.22f + dome.Size * .03f)); if (late >= 1) dome.On = false; float e = 1 - (1 - up) * (1 - up), w = dome.Size * (.5f + .5f * e) * (1 + late * .55f);
                domeT.position = dome.P - Vector3.up * .15f; domeT.localScale = new Vector3(w, dome.Size * (.05f + e * .95f) * (1 + late * .7f), w); domeMat.SetVector("_P", new Vector4(Mathf.Min(1, up * 4) * (1 - late * late), late, .28f + late * .5f, 0)); domeMat.SetVector("_Q", new Vector4(dome.Hot * (1.2f + e * 1.6f), 0, 0, 0));
            }
            if (bow > 0)
            {
                bow -= dt; float a = Mathf.Min(1, bow * .35f) * Mathf.Min(1, (bowLong - bow) * .5f); Vector3 s = Shader.GetGlobalVector(sSun); s.y = 0; if (s.sqrMagnitude < .01f) s = Vector3.back; var d = -s.normalized; var e = cam.transform.position; bowT.SetPositionAndRotation(new Vector3(e.x, sea - 14, e.z) + d * 170, Quaternion.LookRotation(d)); bowT.localScale = Vector3.one * 105; bowMat.SetVector("_P", new Vector4(a * .85f, 0, 0, 0)); bowR.enabled = a > .01f && !deep && !inside;
            }
            else bowR.enabled = false;
            if (flashT > 0) { flashT -= dt; float k = Mathf.Clamp01(flashT / flashLong); Shader.SetGlobalVector(sFlashCol, flashC * (k * k)); } else if (flashC.a > 0) { flashC = default; Shader.SetGlobalVector(sFlashCol, Vector4.zero); }
            Shader.SetGlobalVector(sWind, Wind);
        }
        static readonly int sShock0 = Shader.PropertyToID("_Shock0"), sShock1 = Shader.PropertyToID("_Shock1"), sFlash = Shader.PropertyToID("_FxFlash"), sFlashCol = Shader.PropertyToID("_FxFlashCol"), sSun = Shader.PropertyToID("_SunDir"), sWind = Shader.PropertyToID("_FxWind");
        float bowLong, flashT, flashLong; Color flashC;
        void Flash(Vector3 p, Color c, float reach, float life) { Shader.SetGlobalVector(sFlash, new Vector4(p.x, p.y, p.z, reach)); c.a = 1; flashC = c; flashT = flashLong = life; }

        sealed class Bolt { public readonly List<(Vector3 a, Vector3 b, float w)> L = new(); public float T, Life, Power; }
        readonly List<Bolt> bolts = new(), boltPool = new();
        /// <summary>A branching bolt. power 0..1: how thick and bright.</summary>
        public void Lightning(Vector3 a, Vector3 b, float power = 1)
        {
            var o = boltPool.Count > 0 ? boltPool[^1] : new Bolt(); if (boltPool.Count > 0) boltPool.RemoveAt(boltPool.Count - 1); o.L.Clear(); o.T = 0; o.Life = .38f + power * .2f; o.Power = Prefs.Flashes ? power : power * .35f; Fork(o, a, b, .16f + power * .26f, 0); bolts.Add(o);
            var mid = Vector3.Lerp(a, b, .3f); if (Prefs.Flashes) { Flash(mid, Rgb(.72f, .74f, 1) * (2.5f + power * 3), 14 + power * 14, .28f); Glow(mid, Rgb(.62f, .66f, 1), 5 + power * 9, .9f * power, .2f); } Glow(b, Rgb(.8f, .82f, 1), 2.4f * power + .5f, 2.2f * power, .25f);
            if (power > .6f) { Shake.Add(.22f); if (!Wet(b)) { Burst("dust", b, .7f); for (int i = 0; i < 12; i++) Spark(b, Round(R(1, 4)) + Vector3.up * R(1, 5), Rgb(.85f, .88f, 1), .05f, R(.3f, .7f), 6); } else Burst("splash", b, 1); }
        }
        void Fork(Bolt o, Vector3 p, Vector3 q, float w, int depth)
        {
            int k = depth == 0 ? 14 : 6; float len = (q - p).magnitude; var a = p; for (int i = 1; i <= k; i++) { float f = i / (float)k; var b = Vector3.Lerp(p, q, f) + (i < k ? Ball() * (len * .07f) : Vector3.zero); o.L.Add((a, b, w * (1 - f * .45f))); if (depth < 2 && i > 1 && i < k && R() < (depth == 0 ? .42f : .25f)) Fork(o, b, b + (q - p) * R(.14f, .34f) + Ball() * len * .20f, w * .42f, depth + 1); a = b; }
        }

        /// <summary>The first rock: a hush, the sea holds its breath, then it breaks the surface.</summary>
        void FirstRock(Vector3 p, float size)
        {
            p.y = sea; Hush = 1; for (int i = 0; i < 5; i++) { float k = i * .1f; At(k, () => Ring(p + Vector3.up * .06f, Foam, 5 - k * 5, .5f, .5f, 0, .35f)); } At(.35f, () => dome = new DomeS { P = p, Rise = .4f, Hold = .05f, Size = 2.3f * size, Hot = 1.2f, On = true });
            At(.8f, () =>
            {
                Hush = 0; Shake.Add(.5f * size); Shake.Slow(.1f); Burst("splash", p, 3 * size); Wave(p, 11, .22f, 46 * size); Glow(p + Vector3.up * .5f, Rgb(1, .5f, .2f), 5, 2, .5f); for (int i = 0; i < 12; i++) Steam(p + Round(R(.3f, 1.6f)), 6);
                Ring(p + Vector3.up * .12f, Gold, .5f, 6, 1.1f, 1.6f); for (int i = 0; i < 26; i++) { var d = Round(R(.3f, 1)); Sparkle(p + d * 1.4f + Vector3.up * .5f, i % 3 == 0 ? Gold : Olive, d * R(1, 3) + Vector3.up * R(1.5f, 4.5f), R(.15f, .45f)); }
            });
            At(1.3f, () => Beam(p, Gold, 1));
        }
        /// <summary>The last act's climax: the biggest thing in the game, once.</summary>
        public void Breakthrough(Vector3 p)
        {
            p.y = sea; Hush = 1; float size = 11; for (int i = 0; i < 9; i++) { float k = i / 9f; At(i * .1f, () => { Ring(p + Vector3.up * .08f, Foam, 6 + k * 8, 2 + k * 6, .8f, 0, .6f); Shake.Add(.1f); for (int j = 0; j < 8; j++) Drops(p + Round(R(2, 4 + k * 8)), 2, 2 + k * 3, .5f, .12f); }); }
            At(.05f, () => dome = new DomeS { P = p, Rise = 1.05f, Hold = .1f, Size = size, Hot = 2.2f, On = true });
            At(1.2f, () =>
            {
                Hush = 0; Shake.Add(1); Shake.Slow(.15f); Startle?.Invoke(p, 90); if (Prefs.Flashes) { Glow(p + Vector3.up * 5, Rgb(1, .78f, .48f), 34, 3.4f, .55f); Flash(p + Vector3.up * 6, Rgb(1, .6f, .25f) * 5, 42, .9f); } Wave(p, 24, 1.1f, 105);
                for (int i = (int)(230 * much); i > 0; i--) { var d = Round(R(.2f, 1)); ref var b = ref Add(K.Drop, p + d * size * .8f + Vector3.up * R(0, 6), d * R(3, 13) + Vector3.up * R(7, 19), Rgb(.92f, .98f, 1, .9f), R(.10f, .34f), .06f, R(1.5f, 3)); b.Mode = M.Stretch; b.Stretch = .035f; b.G = 8.5f; b.Does = F.Splash; }
                for (int i = (int)(60 * Mathf.Max(.6f, much)); i > 0; i--) { var d = Round(1); ref var b = ref Puff(p + d * size * R(.5f, .95f) + Vector3.up * R(.3f, 5), d * R(3, 12) + Vector3.up * R(2, 9), Steamy, .85f, R(1, 2), R(4, 7), R(2.6f, 5)); b.Drag = 1.3f; b.Heat = .7f; b.Em = 1.6f; b.Does = F.Cool; }
                jets.RemoveAll(x => x.Vent == 0); jets.Add(new Jet { Vent = 0, Pow = 1.7f, Dur = 6, P = p }); for (int i = (int)(90 * much); i > 0; i--) { Blob(p + Vector3.up, R(7, 22), .36f, 1.5f); Ejecta(p + Vector3.up, R(6, 26), .5f); }
            });
            At(1.6f, () => { Wave(p, 17, .7f, 90); Shake.Add(.5f); });
            At(5, () => { bow = bowLong = 26; }); for (int i = 0; i < 9; i++) { float a = i * .7f; At(5.5f + i * .55f, () => Rocket(p + new Vector3(Mathf.Cos(a) * 30, 0, Mathf.Sin(a) * 30))); }
        }

        void Rocket(Vector3 p) { p.y = Ground(p) + .2f; ref var b = ref Spark(p, Round(R(0, 1.6f)) + Vector3.up * R(11, 15), Gold, .09f, R(1, 1.3f), 6); b.G = 6.5f; b.Drag = .1f; b.Does = F.Rocket | F.Trail; b.Out = .02f; }
        static readonly Color[] Bangs = { Rgb(1, .45f, .22f), Rgb(1, .82f, .36f), Rgb(.35f, .95f, .85f), Rgb(.95f, .42f, .72f), Rgb(.62f, 1, .42f), Rgb(.55f, .66f, 1) };
        void Bang(Vector3 p)
        {
            var c = Bangs[(int)(R() * 5.99f)]; var c2 = Bangs[(int)(R() * 5.99f)]; float v = R(5, 8); int k = (int)(R(54, 80) * Mathf.Max(.6f, much)); Glow(p, c, 6, 1.5f, .35f); if (Prefs.Flashes) Flash(p, c * 2, 16, .4f);
            for (int i = 0; i < k; i++) { float y = 1 - 2 * (i + .5f) / k, r = Mathf.Sqrt(1 - y * y), a = i * 2.39996f; ref var b = ref Spark(p, new Vector3(Mathf.Cos(a) * r, y, Mathf.Sin(a) * r) * v * R(.92f, 1.05f), i % 4 == 0 ? c2 : c, .085f, R(1.2f, 1.9f), 5); b.G = 1.6f; b.Drag = 1.5f; b.Stretch = .09f; b.Out = .6f; if (i % 5 == 0) b.Does = F.Blink; }
            Puff(p, Vector3.zero, Rgb(.7f, .68f, .7f), .22f, 1, 3.4f, 2.6f, K.Wisp);
        }
        /// <summary>A pillar of light: something was found.</summary>
        public void Beam(Vector3 p, Color c, float size = 1)
        {
            ref var b = ref Add(K.Pillar, p - Vector3.up * .3f, Vector3.zero, c, .5f * size, 1.1f * size, 2.6f); b.Mode = M.Up; b.Tall = 9; b.Em = 1.5f; b.Out = .7f; b.In = .12f; Ring(p + Vector3.up * .15f, c, .3f, 3.4f * size, .9f, 1.8f); for (int i = 0; i < 16; i++) Sparkle(p + Round(R(.2f, 1.2f) * size) + Vector3.up * R(0, 2), c, Vector3.up * R(.8f, 3.4f), R(.12f, .3f));
        }

        // ---------------------------------------------------------------- for everybody
        /// <summary>One-off effects by name: dust steam splash spark sparkle leaves ring smoke confetti flame flash beam bubbles puff feathers. amount about 1.</summary>
        public void Burst(string what, Vector3 p, float amount = 1)
        {
            if (mesh == null) return; float a = Mathf.Clamp(amount, .1f, 4); int k(float x) => Mathf.Max(1, (int)(x * Mathf.Sqrt(a) * Mathf.Lerp(.6f, 1, much)));
            switch (what)
            {
                case "dust": for (int i = k(11); i > 0; i--) { var d = Round(1); Puff(p + d * .3f * a + Vector3.up * .1f, d * R(.8f, 2.4f) * a + Vector3.up * R(.2f, .8f), Dusty, .55f, .2f * a, R(.7f, 1.3f) * a, R(.8f, 1.7f), i % 3 == 0 ? K.Billow : K.Wisp).Drag = 2.4f; } break;
                case "steam": for (int i = k(7); i > 0; i--) { ref var b = ref Puff(p + Round(.4f * a) + Vector3.up * .2f, Round(R(.2f, .9f)) + Vector3.up * R(.8f, 2), Steamy, .75f, .3f * a, R(1.1f, 2) * a, R(1.5f, 2.8f)); b.Heat = .4f; b.Em = .7f; } break;
                case "smoke": for (int i = k(6); i > 0; i--) Puff(p + Round(.3f * a), Vector3.up * R(.8f, 1.8f), Rgb(.33f, .3f, .3f), .6f, .3f * a, R(1, 1.8f) * a, R(1.6f, 3)); break;
                case "splash": { var q = p; Drops(q, k(18), 2.6f + a * 2.2f, .9f + a * .6f, .07f + a * .035f); Ring(q + Vector3.up * .05f, Foam, .2f, 1.4f + a * 1.6f, 1.1f, 0, .75f); Ring(q + Vector3.up * .06f, Foam, .1f, .8f + a, .9f, 0, .5f); for (int i = k(4); i > 0; i--) Puff(q + Round(.25f * a) + Vector3.up * .15f, Round(R(.3f, 1)) + Vector3.up * R(.5f, 1.4f) * a, Foam, .5f, .2f * a, .7f * a, R(.6f, 1.1f), K.Wisp); } break;
                case "spark": for (int i = k(14); i > 0; i--) Spark(p, Ball() * 2.4f * a + Vector3.up * R(1, 3), Ember, R(.03f, .07f), R(.35f, .9f), 5); break;
                case "sparkle": for (int i = k(12); i > 0; i--) Sparkle(p + Ball() * .7f * a, i % 2 == 0 ? Olive : Gold, Ball() * .8f + Vector3.up * R(.3f, 1.4f), R(.10f, .28f)); break;
                case "leaves": case "feathers": for (int i = k(10); i > 0; i--) Leaf(p + Ball() * .6f * a, what == "feathers" ? Rgb(.96f, .96f, .94f) : R() < .3f ? Rgb(.8f, .78f, .22f) : Rgb(.32f, .60f, .16f)); break;
                case "confetti": for (int i = k(38); i > 0; i--) { ref var b = ref Add(K.Leaf, p, Ball() * 2.6f * a + Vector3.up * R(3, 6), Bangs[(int)(R() * 5.99f)], .09f, .09f, R(1.8f, 3.4f)); b.Mode = M.Tumble; b.G = 2.6f; b.Drag = 1.1f; b.Air = .4f; b.Turb = 1.4f; b.Heat = 1; b.Out = .15f; } break;
                case "flame": fires.Add(new Fire { P = p, T = 1.6f, Amt = a }); break;
                case "flash": Glow(p, Gold, 2 * a, 2, .3f); break;
                case "ring": Ring(p + Vector3.up * .08f, Gold, .3f, 2.6f * a, .7f, 1.8f); break;
                case "beam": Beam(p, Gold, a); break;
                case "bubbles": Bubbles(p, k(10), .4f * a); break;
                default: Puff(p, Vector3.up * .5f, Steamy, .6f, .25f * a, a, 1.2f); break;
            }
        }

        public void OnEvents(Game game, List<Ev> evs)
        {
            g = game; bool lucky = false; foreach (var e in evs) if (e.K == EvKind.JustRight) lucky = true; int quiet = 0;
            for (int j = 0; j < evs.Count; j++)
            {
                var e = evs[j]; var p = V(e); switch (e.K)
                {
                    case EvKind.PressFull: flash = Mathf.Max(flash, .5f); break;
                    case EvKind.Erupt: Erupts(e.I, p, e.A, lucky); break;
                    case EvKind.EruptEnd: foreach (var x in jets) if (x.Vent == e.I || jets.Count == 1) { x.Done = true; x.T = Mathf.Max(x.T, 0); } break;
                    case EvKind.Encore: { var q = VentAt(e.I); Ring(q + Vector3.up * .6f, Gold, 1, 8, .9f, 2.4f); Burst("confetti", q + Vector3.up, 1.4f); break; }
                    case EvKind.BombLaunch: Glow(p, Rgb(1, .5f, .16f), 1.6f + e.B * 2, 1.6f, .2f); for (int i = 0; i < 8; i++) Ejecta(p, R(.6f, 2.4f), .8f); Shake.Add(.08f); break;
                    case EvKind.BombLand:
                        {
                            var q = Qv(e); if (q == Vector3.zero) q = p; float s = Mathf.Clamp(e.B, .2f, 2); Shake.Add(.12f + s * .1f); Startle?.Invoke(q, 4 + s * 4);
                            if (Wet(q) && !deep) { q.y = sea; Burst("splash", q, 1 + s); for (int i = 0; i < 4; i++) Steam(q + Round(.5f), 6); } else { q.y = Ground(q); Splat(q, s * .4f, 1); Burst("dust", q, .6f + s * .6f); for (int i = 0; i < 10; i++) { ref var b = ref Add(K.Blob, q + Vector3.up * .1f, Round(R(1, 4)) + Vector3.up * R(1.5f, 4.5f), Color.white, R(.06f, .16f), .08f, 3); b.Mode = M.Stretch; b.Stretch = .02f; b.G = Fall; b.Heat = .9f; b.Em = 1.6f; b.Does = F.Lava | F.Cool; } }
                            break;
                        }
                    case EvKind.Steam: Steam(p, e.A); break;
                    case EvKind.Splash: Burst("splash", new Vector3(p.x, deep ? p.y : sea, p.z), Mathf.Clamp(.4f + e.A * .12f, .4f, 3)); break;
                    case EvKind.NewLand: NewLand(p, e.A); break;
                    case EvKind.FirstRock: FirstRock(p, e.I == 6 ? .6f : 1); break;
                    case EvKind.Burn: if (fires.Count < 22) fires.Add(new Fire { P = p, T = R(1.4f, 2.4f), Amt = Mathf.Clamp(.4f + e.A * .1f, .4f, 1.4f) }); if (e.A > 3) Startle?.Invoke(p, 4); break;
                    case EvKind.Offering: if (quiet++ < 6) { Sparkle(p + Vector3.up * .5f, Gold, Vector3.up * .8f, .3f); Ring(p + Vector3.up * .1f, Gold, .15f, 1.1f, .5f, 1.1f, .7f); } Pop(p + Vector3.up * .7f, e.A); break;
                    case EvKind.Bought: { var q = VentAt(0); if (q.y < sea) q.y = sea; Ring(q + Vector3.up * .5f, Gold, .6f, 4, .8f, 1.6f); break; }
                    case EvKind.Feature: { if (e.I >= 0 && e.I < g.Features.Count) { var f = g.Features[e.I]; p = new Vector3(f.X, Mathf.Max(f.Y, sea), f.Z); } if (e.S != null) Beam(p, Gold, 1.2f); else { Ring(p + Vector3.up * .15f, Gold, .4f, 3, .9f, 1.4f); Burst("sparkle", p + Vector3.up * .5f, 1); } break; }
                    case EvKind.FeatureUp: { if (e.I >= 0 && e.I < g.Features.Count) { var f = g.Features[e.I]; p = new Vector3(f.X, Mathf.Max(f.Y, sea), f.Z); } Ring(p + Vector3.up * .15f, Gold, .4f, 2.6f, .8f, 1.2f); Burst("sparkle", p + Vector3.up * .5f, .7f); break; }
                    case EvKind.Arrive: if (Wet(p)) Ring(new Vector3(p.x, sea + .05f, p.z), Foam, .3f, 2, 1.3f, 0, .5f); else Burst("dust", p, .3f); break;
                    case EvKind.Build: Burst("dust", p, 1); Burst("leaves", p + Vector3.up * .4f, .4f); break;
                    case EvKind.Evacuate: Burst("dust", p, .7f); break;
                    case EvKind.Return: Burst("dust", p, .5f); Burst("sparkle", p + Vector3.up * .8f, .5f); break;
                    case EvKind.RequestDone: { if (p == Vector3.zero) p = VentAt(0); p.y = Ground(p) + .8f; Burst("confetti", p, 1); Ring(p, Gold, .4f, 4, .9f, 1.8f); break; }
                    case EvKind.Goal: { var q = VentAt(0); q.y = Mathf.Max(q.y, sea) + 1; Ring(q, Olive, 1, 7, 1, 1.5f); Burst("sparkle", q, 2); break; }
                    case EvKind.Ash: Flakes(p, 6); for (int i = 0; i < 9; i++) { ref var b = ref Puff(p + Ball() * 2.4f, Ball() * 1.2f + Vector3.up * .8f, Rgb(.24f, .21f, .24f), .7f, R(.8f, 1.4f), R(3, 4.6f), R(3, 5)); b.Drag = 1; } break;
                    case EvKind.Lightning: { var q = Qv(e); if (q == Vector3.zero) { q = p + new Vector3(R(-3, 3), 0, R(-3, 3)); q.y = Ground(q); if (p.y < q.y + 4) p.y = q.y + 13; } Lightning(p, q, 1); break; }
                    case EvKind.Geyser: Geyser(p, Mathf.Max(.5f, e.A)); break;
                    case EvKind.Rainbow: if (bow > 2) bow = Mathf.Max(bow, 20); else bow = bowLong = 22; if (bow > bowLong - 2) bowLong = bow + (bowT.gameObject && bowR.enabled ? 2 : 0); break;
                    case EvKind.Fireworks: { int k = e.A > 1.2f ? 1 : 3; for (int i = 0; i < k; i++) At((e.A > 1.2f ? 0 : e.I % 6 * .38f) + i * 2.2f + R(0, .2f), () => Rocket(p + Round(R(0, 2)))); break; }
                    case EvKind.Breakthrough: Breakthrough(p); break;
                    case EvKind.LittleOne: LittleOne(p, (int)e.A - 1, e.A); break;
                    case EvKind.DepthMark: Shake.Add(.2f); for (int i = 0; i < 4; i++) Bubbles(VentAt(0), 8, 1.5f); break;
                    case EvKind.Wake: Shake.Add(.25f); break;
                }
            }
        }
        void NewLand(Vector3 p, float cells)
        {
            p.y = Ground(p); float s = Mathf.Clamp(.7f + cells * .06f, .7f, 2.6f); Ring(p + Vector3.up * .12f, Olive, .25f, 1.7f * s, .7f, 1.3f, .7f); int k = Mathf.Clamp((int)(2 + cells * .35f), 2, 12); for (int i = 0; i < k; i++) Sparkle(p + Round(R(.1f, 1.2f) * s) + Vector3.up * .15f, i % 3 == 0 ? Gold : Olive, Vector3.up * R(.5f, 1.8f), R(.10f, .26f));
        }
        void Geyser(Vector3 p, float a)
        {
            Shake.Add(.06f); float h = 2.5f + a * 2.5f, up = Mathf.Sqrt(2 * 7 * h); for (int j = 0; j < 14; j++) At(j * .09f, () =>
            {
                for (int i = 0; i < 5 * much + 1; i++) { ref var b = ref Add(K.Drop, p, Round(R(0, .9f)) + Vector3.up * up * R(.7f, 1.05f), Rgb(.95f, .99f, 1, .85f), R(.06f, .15f), .05f, R(1, 1.8f)); b.Mode = M.Stretch; b.Stretch = .045f; b.G = 7; }
                ref var q = ref Puff(p + Vector3.up * .3f, Round(R(0, .4f)) + Vector3.up * up * R(.4f, .7f), Steamy, .7f, .18f, R(1.1f, 1.9f), R(1.4f, 2.6f)); q.Drag = 1.1f; q.G = -.2f;
            });
        }
        void LittleOne(Vector3 p, int go, float a)
        {
            if (p == Vector3.zero) p = little; else little = p; p.y = Mathf.Max(sea, On(p) ? g.F.Top(p.x, p.z) : sea); bool third = a > 9; go = Mathf.Clamp(go, 0, 3); float s = third ? .5f : .12f + go * .1f;
            dome = new DomeS { P = p, Rise = .2f, Hold = .02f, Size = .7f + s * 1.4f, Hot = 1, On = true }; Shake.Add(third ? .22f : .06f);
            At(.22f, () =>
            {
                Burst("splash", p, .5f + s); int k = third ? 26 : 5 + go * 3; for (int i = 0; i < k; i++) { Blob(p, R(.4f, 1) * (.7f + s * 5), .4f, 0); Ejecta(p, R(.4f, 1.4f) * (.7f + s * 4), .5f); } for (int i = 0; i < 3 + go; i++) Puff(p + Round(.15f) + Vector3.up * .2f, Vector3.up * R(1, 2), Steamy, .8f, .2f, .9f + s, R(1.4f, 2.2f)).Heat = .5f;
                Glow(p + Vector3.up * .4f, Rgb(1, .45f, .13f), 1.5f + s * 3, 1.2f, .4f); if (third) { Ring(p + Vector3.up * .1f, Gold, .4f, 7, 1.4f, 1.8f); Burst("sparkle", p + Vector3.up * .6f, 3); for (int i = 0; i < 8; i++) Steam(p + Round(R(.2f, .9f)), 4); }
            });
            if (!third) At(.55f, () => Ring(p + Vector3.up * .07f, Foam, .2f, 1.8f, 1.2f, 0, .5f));       // the small "hic" after
        }

        // ---------------------------------------------------------------- numbers in the world
        struct Num { public Vector3 P; public double V; public float T; public string S; }
        readonly List<Num> pops = new(); Font font; readonly List<Vector3> wv = new(); readonly List<Color> wc = new(); readonly List<Vector2> wu = new(); readonly List<int> wt = new(); const int Px = 56; static readonly Color Cream = Rgb(1.7f, 1.5f, 1.05f), Edge = Rgb(.17f, .045f, .012f);
        void FindFont()
        {
            foreach (var s in new[] { "Ui/Numbers", "Ui/Display", "Ui/Bold", "Fonts/Display", "Fonts/Bold" }) if (font = Resources.Load<Font>(s)) break; if (!font) { var all = Resources.LoadAll<Font>("Ui"); if (all.Length == 0) all = Resources.LoadAll<Font>("Fonts"); foreach (var f in all) if (!font || f.name.Contains("Bold") || f.name.Contains("Black")) font = f; }
            if (!font) font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); if (font && font.dynamic) font.RequestCharactersInTexture("0123456789+.,KMBTQaisx", Px, FontStyle.Normal);
        }
        /// <summary>An offering's worth, floating up. Those close together add up; never more than four at once.</summary>
        public void Pop(Vector3 p, double v)
        {
            if (!(v > 0) || Dev.NumsOff) return; int near = -1; bool full = pops.Count >= 4; float best = full ? 1e9f : 1;
            // Close means close on the screen: a number is about .26 of its height wide there and .11 high, and an older one has risen a little.
            if (cam)
            {
                Vector3 a = cam.WorldToViewportPoint(p); float narrow = Mathf.Clamp(cam.aspect / .85f, .58f, 1);
                for (int i = 0; i < pops.Count; i++) { if (pops[i].T > 1.25f && !full) continue; var b = cam.WorldToViewportPoint(pops[i].P + Vector3.up * Rise(pops[i])); float x = (a.x - b.x) * cam.aspect / (.26f * narrow), y = (a.y - b.y) / (.12f * narrow), d = x * x + y * y; if (d < best) { best = d; near = i; } }
            }
            if (near >= 0) { var q = pops[near]; q.V += v; q.T = Mathf.Min(q.T, .10f); q.S = "+" + Short(q.V); pops[near] = q; return; } pops.Add(new Num { P = p, V = v, S = "+" + Short(v) });
        }
        static readonly string[] Big3 = { "", "K", "M", "B", "T", "Qa", "Qi", "Sx" };
        static string Short(double v) { if (v < 10 && v != Math.Floor(v)) return v.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture); int k = 0; while (v >= 999.5 && k < 7) { v /= 1000; k++; } return (k == 0 || v >= 100 ? Math.Floor(v + .5).ToString("0") : v.ToString(v >= 10 ? "0.#" : "0.##", System.Globalization.CultureInfo.InvariantCulture)) + Big3[k]; }
        float Rise(in Num q) => (1 - Mathf.Exp(-q.T * 1.6f)) * Mathf.Max(2.2f, Vector3.Distance(cam.transform.position, q.P) * .05f);
        void Numbers(float dt)
        {
            if (pops.Count == 0) { if (wv.Count > 0) { wv.Clear(); words.Clear(); } return; } wv.Clear(); wc.Clear(); wu.Clear(); wt.Clear(); var ct = cam.transform; Vector3 rt = ct.right, up = ct.up; if (inside) { words.Clear(); pops.Clear(); return; }
            for (int i = pops.Count - 1; i >= 0; i--)
            {
                var q = pops[i]; q.T += dt; if (q.T > 1.7f) { pops.RemoveAt(i); continue; } pops[i] = q; if (font.dynamic) font.RequestCharactersInTexture(q.S, Px, FontStyle.Normal); float k = q.T, pop = k < .22f ? Mathf.Sin(k / .22f * 1.5708f) * 1.18f : Mathf.Lerp(1.18f, 1, Mathf.Clamp01((k - .22f) * 7)), a = Mathf.Clamp01((1.7f - k) * 2.6f); var at = q.P + Vector3.up * Rise(q);
                float s = Vector3.Distance(ct.position, at) * Mathf.Tan(cam.fieldOfView * .00873f) * .105f * Mathf.Clamp(cam.aspect / .85f, .58f, 1) * pop * Mathf.Clamp(Prefs.TextSize, .8f, 1.6f) * Mathf.Min(1.5f, 1 + (float)Math.Log10(Math.Max(1, q.V)) * .05f) / Px, w = 0; foreach (char c in q.S) if (font.GetCharacterInfo(c, out var ci, Px)) w += ci.advance;
                float o = Px * .055f; for (int e = 0; e < 8; e++) { float an = e * .7854f; Line(q.S, at, rt, up, s, -w / 2 + Mathf.Cos(an) * o, Mathf.Sin(an) * o, Edge, a * .9f); } Line(q.S, at, rt, up, s, -w / 2, 0, Cream, a);
            }
            words.Clear(); words.SetVertices(wv); words.SetColors(wc); words.SetUVs(0, wu); words.SetTriangles(wt, 0, false); words.bounds = Everywhere; if (font.material) wordMat.SetTexture("_MainTex", font.material.mainTexture);
        }
        void Line(string s, Vector3 at, Vector3 rt, Vector3 up, float k, float x, float y, Color c, float a)
        {
            c.a = a; foreach (char ch in s) { if (!font.GetCharacterInfo(ch, out var ci, Px)) continue; int o = wv.Count; float x0 = x + ci.minX, x1 = x + ci.maxX, y0 = y + ci.minY, y1 = y + ci.maxY; wv.Add(at + (rt * x0 + up * y0) * k); wv.Add(at + (rt * x1 + up * y0) * k); wv.Add(at + (rt * x0 + up * y1) * k); wv.Add(at + (rt * x1 + up * y1) * k); wu.Add(ci.uvBottomLeft); wu.Add(ci.uvBottomRight); wu.Add(ci.uvTopLeft); wu.Add(ci.uvTopRight); for (int i = 0; i < 4; i++) wc.Add(c); wt.Add(o); wt.Add(o + 2); wt.Add(o + 1); wt.Add(o + 1); wt.Add(o + 2); wt.Add(o + 3); x += ci.advance; }
        }

        // ---------------------------------------------------------------- moving, sorting, drawing
        void Simulate(float dt)
        {
            Array.Clear(tags, 0, tags.Length); float s1 = sea + .02f; var w = Wind; var f = g.F;
            for (int i = 0; i < n; i++)
            {
                ref var b = ref bits[i]; b.Age += dt; bool dead = b.Age >= b.Life;
                if (!dead && b.V.sqrMagnitude + b.G + b.Air + b.Turb > 0)
                {
                    if (b.G != 0) b.V.y -= b.G * dt; if (b.Drag > 0) { float k = 1 / (1 + b.Drag * dt); b.V.y *= k; if (b.Air > 0) { b.V.x = w.x * b.Air * 2.4f + (b.V.x - w.x * b.Air * 2.4f) * k; b.V.z = w.z * b.Air * 2.4f + (b.V.z - w.z * b.Air * 2.4f) * k; } else { b.V.x *= k; b.V.z *= k; } } else if (b.Air > 0) { float k = b.Air * dt; b.V.x += (w.x - b.V.x) * k; b.V.z += (w.z - b.V.z) * k; }
                    if (b.Turb > 0) { float q = b.Seed * 40 + t * 1.7f; b.V.x += Mathf.Sin(q + b.P.y * .9f) * b.Turb * dt; b.V.z += Mathf.Cos(q * 1.13f + b.P.y * .8f) * b.Turb * dt; if (b.Kind == K.Flake || b.Kind == K.Glow) b.V.y += Mathf.Sin(q * .7f) * b.Turb * .5f * dt; }
                    b.P += b.V * dt;
                }
                if (!dead && b.Does != 0)
                {
                    if ((b.Does & F.Wander) != 0) b.V += Ball() * (1.6f * dt); if ((b.Does & F.Cool) != 0) b.Heat = b.Kind == K.Blob ? Mathf.Max(.12f, b.Heat - dt * .26f) : Mathf.Max(0, b.Heat - dt * (b.Kind == K.Spark ? .3f : .42f));
                    if ((b.Does & F.Rocket) != 0 && b.V.y < 1.6f) { var p = b.P; bits[i] = bits[--n]; i--; Bang(p); continue; }
                    if ((b.Does & F.Trail) != 0 && R() < dt * 30) { if (b.Kind == K.Blob) { var p = b.P; float hs = b.S0; ref var q = ref Puff(p, b.V * .1f, Rgb(.35f, .31f, .3f), .42f, hs * .7f, hs * 2.6f, .9f); q.Heat = .8f; q.Em = 1.6f; q.Does = F.Cool; } else Spark(b.P, Ball() * .5f, Gold, .05f, .5f, 4).G = 1; }
                    if ((b.Does & (F.Lava | F.Dies | F.Splash)) != 0 && b.V.y < 0 && On(b.P))
                    {
                        float top = f.Top(b.P.x, b.P.z); if (b.P.y <= Mathf.Max(top, deep ? -999 : sea))
                        {
                            var p = b.P; float s = b.S0, heat = b.Heat; bool lava = (b.Does & F.Lava) != 0, wet = top < sea && !deep, spl = (b.Does & F.Splash) != 0, hot = b.Kind == K.Spark; bits[i] = bits[--n]; i--; p.y = top;
                            if (lava) { if (wet) Hiss(p, s); else Splat(p, s, heat); } else if (wet) { if (spl) Ring(new Vector3(p.x, s1 + .03f, p.z), Foam, .1f, .7f, .7f, 0, .45f); else if (hot && R() < .45f) Hiss(p, .03f); } continue;
                        }
                    }
                }
                if (dead) { bits[i] = bits[--n]; i--; continue; } tags[b.Tag]++;
            }
        }

        /// <summary>Builds the meshes for this frame. LateUpdate calls it; captures call it by hand.</summary>
        public void Draw(float dt)
        {
            if (!cam || mesh == null) return; var ct = cam.transform; Vector3 eye = ct.position, right = ct.right, up = ct.up, fwd = ct.forward; int layer = inside ? 6 : 0; if (roots[0].layer != layer) foreach (var r in roots) r.layer = layer;
            // Far to near by counting sort: 1024 slices of depth, no comparisons.
            Array.Clear(bucket, 0, bucket.Length); float far = 190, k0 = Buckets / far; for (int i = 0; i < n; i++) { ref var b = ref bits[i]; float d = (b.P.x - eye.x) * fwd.x + (b.P.y - eye.y) * fwd.y + (b.P.z - eye.z) * fwd.z; int q = Buckets - 1 - (int)(d * k0); q = q < 0 ? 0 : q >= Buckets ? Buckets - 1 : q; key[i] = (ushort)q; bucket[q + 1]++; }
            for (int i = 0; i < Buckets; i++) bucket[i + 1] += bucket[i]; for (int i = 0; i < n; i++) order[bucket[key[i]]++] = i;
            int o = 0; for (int j = 0; j < n; j++)
            {
                ref var b = ref bits[order[j]]; float k = b.Age / b.Life, e = 1 - (1 - k) * (1 - k), s = b.S0 + (b.S1 - b.S0) * (b.Kind == K.Rain ? k : e), a = 1; if (k < b.In) a = k / b.In; if (k > 1 - b.Out) { float z = (1 - k) / b.Out; a *= z * z * (3 - 2 * z); } if ((b.Does & F.Blink) != 0) a *= b.Tag == tFly ? Mathf.Clamp01(Mathf.Sin(b.Seed * 50 + t * (1.3f + b.Seed)) * 1.6f + .3f) : R() < .5f ? .25f : 1;
                Vector3 x, y; var c = b.P; if (b.Kind == K.Ring && s < 3 && c.y < sea + .3f && !deep) c.y = Mathf.Max(c.y, Sea.Height(c.x, c.z) + .05f);
                switch (b.Mode)
                {
                    case M.Face: x = right * s; y = up * s; break;
                    case M.Flat: x = new Vector3(s, 0, 0); y = new Vector3(0, 0, s); break;
                    case M.Up: { float h = s * b.Tall; x = new Vector3(right.x, 0, right.z).normalized * s; y = b.Kind == K.Pillar ? Vector3.up * h : (Vector3.up * .8f + b.V * .06f).normalized * h; c += y * .8f; break; }
                    case M.Stretch: { float v = b.V.magnitude; var d = v > .05f ? b.V / v : up; var sd = Vector3.Cross(d, c - eye); float m = sd.magnitude; sd = m > 1e-4f ? sd / m : right; float along = Mathf.Min(1, m / Mathf.Max(.01f, (c - eye).magnitude)); x = sd * s; y = d * (s + v * b.Stretch) + up * (s * (1 - along) * .8f); break; }
                    default: { float q = b.Seed * 9 + b.Age * (3 + b.Seed * 4), r = b.Seed * 31 + b.Age * 2.1f; x = new Vector3(Mathf.Cos(q), Mathf.Sin(q) * .6f, Mathf.Sin(r)).normalized * s; y = Vector3.Cross(x, new Vector3(Mathf.Sin(r), Mathf.Cos(r), Mathf.Cos(q))).normalized * s; break; }
                }
                Color32 col = b.C; col.a = (byte)(col.a * a); byte ka = (byte)(k * 255), sd8 = (byte)(b.Seed * 255), kn = (byte)Mathf.Min(255, (int)b.Kind * 255 / 16 + 1); float em = b.Kind == K.Blob || b.Does == 0 ? b.Em : b.Em; if (b.Kind == K.Spark && (b.Does & F.Cool) != 0) { em *= .15f + b.Heat; col.g = (byte)(col.g * (.45f + .55f * b.Heat)); col.b = (byte)(col.b * b.Heat); }
                var par = new Color32(kn, (byte)(Mathf.Clamp01(b.Heat) * 255), (byte)(Mathf.Sqrt(Mathf.Clamp01(em / 32)) * 255), (byte)(Mathf.Sqrt(Mathf.Clamp01(s / 20)) * 255));
                ref var v0 = ref vb[o]; v0.P = c - x - y; v0.C = col; v0.U = new Color32(0, 0, ka, sd8); v0.Q = par; ref var v1 = ref vb[o + 1]; v1.P = c + x - y; v1.C = col; v1.U = new Color32(255, 0, ka, sd8); v1.Q = par; ref var v2 = ref vb[o + 2]; v2.P = c - x + y; v2.C = col; v2.U = new Color32(0, 255, ka, sd8); v2.Q = par; ref var v3 = ref vb[o + 3]; v3.P = c + x + y; v3.C = col; v3.U = new Color32(255, 255, ka, sd8); v3.Q = par; o += 4;
            }
            if (o > 0) mesh.SetVertexBufferData(vb, 0, 0, o, 0, Quiet); mesh.SetSubMesh(0, new SubMeshDescriptor(0, n * 6) { bounds = Everywhere, vertexCount = o }, Quiet); mesh.bounds = Everywhere;
            Ribbons(eye, dt); Numbers(dt);
        }
        readonly List<Vector3> rv = new(), ru = new(); readonly List<Color> rc = new(); bool had;
        void Ribbons(Vector3 eye, float dt)
        {
            if (bolts.Count == 0 && vines.Count == 0) { if (had) { ribbon.Clear(); had = false; } return; } had = true; rv.Clear(); ru.Clear(); rc.Clear(); tris.Clear();
            void Seg(Vector3 a, Vector3 b, float wa, float wb, Color c, float ea, float eb) { var s = Vector3.Cross(b - a, eye - a).normalized; int o = rv.Count; rv.Add(a - s * wa); rv.Add(a + s * wa); rv.Add(b - s * wb); rv.Add(b + s * wb); ru.Add(new Vector3(0, 0, ea)); ru.Add(new Vector3(1, 0, ea)); ru.Add(new Vector3(0, 1, eb)); ru.Add(new Vector3(1, 1, eb)); for (int i = 0; i < 4; i++) rc.Add(c); tris.Add(o); tris.Add(o + 1); tris.Add(o + 2); tris.Add(o + 1); tris.Add(o + 3); tris.Add(o + 2); }
            for (int i = bolts.Count - 1; i >= 0; i--) { var b = bolts[i]; b.T += dt; if (b.T > b.Life) { bolts.RemoveAt(i); boltPool.Add(b); continue; } float k = b.T / b.Life, e = (1 - k) * (Prefs.Flashes ? k < .18f || k > .32f && k < .45f ? 1.5f : .55f : .8f) * (1.5f + b.Power * 2.5f); foreach (var (p, q, w) in b.L) Seg(p, q, w * 1.6f, w * 1.6f, Rgb(.55f, .60f, 1), e, e); }
            foreach (var v in vines) { float k = v.T / v.Life, head = Mathf.Min(1, k * 1.8f) * (v.N - 1), fade = Mathf.Clamp01((1 - k) * 2.4f); for (int i = 0; i + 1 < v.N && i < head; i++) { float a = Mathf.Clamp01(head - i), tip = Mathf.Exp(-(head - i) * .35f), w = .10f + .10f * (1 - i / (float)v.N); Seg(v.P[i], Vector3.Lerp(v.P[i], v.P[i + 1], a), w, w, v.C, fade * (.55f + tip * 2.2f), fade * (.55f + tip * 2.2f)); } }
            ribbon.Clear(); ribbon.SetVertices(rv); ribbon.SetUVs(0, ru); ribbon.SetColors(rc); ribbon.SetTriangles(tris, 0, false); ribbon.bounds = Everywhere;
        }
        void LateUpdate() { if (g != null && Application.isPlaying) Draw(Main.Dt * Shake.View); }
        void OnDestroy() { foreach (var o in new UnityEngine.Object[] { mesh, ribbon, words, gauge, domeMesh, wallMesh, bowMesh, mat, boltMat, wordMat, gaugeMat, domeMat, wallMat, bowMat, hazeMat, billow }) if (o) DestroyImmediate(o); if (I == this) I = null; Shake.Reset(); }
        public int Alive => n;
    }
}
