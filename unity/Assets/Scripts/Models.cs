// The model shelf: reads NLM1 files into meshes, holds the material table of NLS/Thing, and draws everything solid in instanced batches.
//   var m = Models.Get("hut1");                       never null; a missing file logs one line and draws nothing
//   Models.Put(m, pos, yaw, scale);                   draw it this frame (call it every frame)
//   Models.Q[Limb.ArmL] = Quaternion...;              turn a limb of the next Put only
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace NLS
{
    /// <summary>Names of the parts that can move. Everything else is Root.</summary>
    public static class Limb
    {
        public const int Root = 0, Head = 1, ArmL = 2, ArmR = 3, LegL = 4, LegR = 5, WingL = 6, WingR = 7, Tail = 8, FinL = 9, FinR = 10, Jaw = 11, Spin = 12, Sail = 13, Flag = 14, Light = 15, EyeL = 16, EyeR = 17, Body = 18, Count = 24;
        static readonly string[] N = { "root", "head", "armL", "armR", "legL", "legR", "wingL", "wingR", "tail", "finL", "finR", "jaw", "spin", "sail", "flag", "light", "eyeL", "eyeR", "body" };
        public static int Of(string s) { for (int i = 0; i < N.Length; i++) if (string.Equals(N[i], s, StringComparison.OrdinalIgnoreCase)) return i; return Root; }
    }

    /// <summary>One moving part (or the whole of a thing that does not move). The mesh is centred on its pivot.</summary>
    public sealed class Node
    {
        public string Name; public int Limb; public Vector3 Pivot; public Mesh Mesh, FarMesh, MidMesh; public int Tris, FarTris; internal object Heap; internal readonly Batch[] B = new Batch[4]; internal readonly Batch[] BF = new Batch[4]; internal bool Thin;
        internal Batch For(int where, bool far) { var s = far && FarMesh != null ? BF : B; return s[where] ??= new Batch(far && FarMesh != null ? FarMesh : Mesh, Thin, where, 64); }
    }

    public sealed class Model
    {
        public string Name; public bool Ok; public Node[] Nodes = Array.Empty<Node>(); public Bounds Bounds; public int Tris; public bool Thin;
        public Mesh Mesh => Nodes.Length > 0 ? Nodes[0].Mesh : null;               // all of a thing without moving parts, else its first part
        public float Height => Bounds.max.y;
        public float Radius => Mathf.Max(Bounds.extents.x, Bounds.extents.z);
        public Node Find(int limb) { foreach (var n in Nodes) if (n.Limb == limb) return n; return null; }
    }

    /// <summary>Many copies of one mesh. Arrays grow in chunks and are kept, so a steady scene makes no garbage.</summary>
    public sealed class Batch
    {
        sealed class Chunk { public Matrix4x4[] M; public Vector4[] A, B; public MaterialPropertyBlock P = new(); public bool Dirty; }
        readonly List<Chunk> chunks = new(); readonly int cap; readonly Mesh mesh; RenderParams rp; public int Count; public readonly int Tris;
        static readonly int IA = Shader.PropertyToID("_IA"), IB = Shader.PropertyToID("_IB");
        /// <param name="where">0 world with shadows, 1 world without shadows and not in the mirror, 2 the inside, 3 world without shadows</param>
        public Batch(Mesh m, bool thin, int where, int capacity)
        {
            mesh = m; cap = capacity; Tris = (int)m.GetIndexCount(0) / 3;
            rp = new RenderParams(thin ? Models.MatThin : Models.Mat) { layer = where == 1 ? 4 : where == 2 ? 6 : 0, shadowCastingMode = where is 0 or 2 ? ShadowCastingMode.On : ShadowCastingMode.Off, receiveShadows = true, worldBounds = where == 2 ? new Bounds(new Vector3(0, -300, 0), Vector3.one * 160) : new Bounds(new Vector3(0, 10, 0), new Vector3(900, 300, 900)) };
        }
        public void Shadows(bool on) => rp.shadowCastingMode = on ? ShadowCastingMode.On : ShadowCastingMode.Off;
        public void Clear() => Count = 0;
        Chunk At(int i) { while (chunks.Count <= i) chunks.Add(new Chunk { M = new Matrix4x4[cap], A = new Vector4[cap], B = new Vector4[cap] }); return chunks[i]; }
        public void Add(in Matrix4x4 m, in Vector4 a, in Vector4 b) { var c = At(Count / cap); int k = Count % cap; c.M[k] = m; c.A[k] = a; c.B[k] = b; c.Dirty = true; Count++; }
        public void AddRange(Matrix4x4[] m, Vector4[] a, Vector4[] b, int from, int n)
        {
            while (n > 0) { var c = At(Count / cap); int k = Count % cap, q = Math.Min(n, cap - k); Array.Copy(m, from, c.M, k, q); Array.Copy(a, from, c.A, k, q); Array.Copy(b, from, c.B, k, q); c.Dirty = true; from += q; n -= q; Count += q; }
        }
        public int Draw()
        {
            for (int i = 0, left = Count; left > 0; i++, left -= cap)
            {
                var c = chunks[i]; if (c.Dirty) { c.P.SetVectorArray(IA, c.A); c.P.SetVectorArray(IB, c.B); c.Dirty = false; }
                rp.matProps = c.P; Graphics.RenderMeshInstanced(rp, mesh, 0, c.M, Math.Min(left, cap));
            }
            return Count * Tris;
        }
    }

    [DefaultExecutionOrder(1000)]
    public sealed class Models : MonoBehaviour, IView
    {
        public static Models I; public static Material Mat, MatThin;             // Thin = both sides are drawn (leaves, cloth, feathers)
        public static readonly Quaternion[] Q = new Quaternion[Limb.Count];      // turns of the limbs of the next Put
        public static int DrawnTris, DrawnThings;                                // last frame, for Dev
        static readonly Dictionary<string, Model> all = new(); static readonly List<Batch> live = new(); static bool ready;
        static readonly HashSet<Batch> known = new();

        // ---- what things are made of. Order = row in the vertex data
        struct Row { public string N; public int C, S; public float Rough, Trans, Metal, Glow, Bump, Tile, Tex, Sheen, Flutter; public int Layer; }
        static Row R(string n, int c, float rough, int layer = -1, float tile = 1, float tex = 0, float bump = .3f, int sss = 0, float trans = 0, float metal = 0, float glow = 0, float sheen = 0, float flutter = 0) => new() { N = n, C = c, Rough = rough, Layer = layer, Tile = tile, Tex = tex, Bump = bump, S = sss, Trans = trans, Metal = metal, Glow = glow, Sheen = sheen, Flutter = flutter };
        const int Basalt = 2, BlackSand = 3, Turf = 5, CoralRock = 7, Bark = 8, Wood = 9, Thatch = 10, Weave = 11;
        static readonly Row[] Table =
        {
            R("bark", 0x7A5C42, .86f, Bark, .9f, .85f, .9f), R("wood", 0xA97B4E, .68f, Wood, .8f, .75f, .6f), R("paint", 0xE8E0D0, .46f, Wood, .8f, .28f, .3f), R("thatch", 0xC9A765, .9f, Thatch, .8f, .85f, 1f, 0xE8B050, .12f),
            R("leaf", 0x4F8A3A, .50f, bump: .5f, sss: 0xD8F040, trans: .62f, flutter: 1), R("palm", 0x5E9A3C, .40f, bump: .4f, sss: 0xE0F048, trans: .60f, flutter: .9f), R("grass", 0x7FAE48, .58f, bump: .3f, sss: 0xE8F458, trans: .66f, flutter: 1), R("moss", 0x5F7F35, .95f, Turf, 1.2f, .6f, .9f, 0xB8E040, .3f, sheen: .25f),
            R("petal", 0xF2A7B8, .55f, bump: .3f, sss: 0xFFB090, trans: .70f, flutter: 1), R("fruit", 0xE07B2C, .28f, bump: .25f, sss: 0xFF7020, trans: .22f), R("rock", 0x8C8780, .86f, Basalt, .55f, .75f, .9f), R("basalt", 0x4A4A50, .70f, Basalt, .6f, .7f, 1f),
            R("coral", 0xF08A78, .72f, CoralRock, 1.4f, .5f, .9f, 0xFF8060, .3f, sheen: .15f), R("shell", 0xF1DCC4, .24f, bump: .25f, sss: 0xFFC8A8, trans: .3f), R("skin", 0xB97A56, .48f, bump: .12f, sss: 0xFF5030, trans: .28f, sheen: .45f), R("cloth", 0xD9CDB8, .88f, Weave, 2.6f, .5f, .5f, 0xFFE0B0, .32f, sheen: .5f, flutter: .7f),
            R("hair", 0x3A2A22, .46f, bump: .5f, sss: 0x804020, trans: .1f, sheen: .4f), R("feather", 0xE9E4DA, .62f, bump: .35f, sss: 0xFFE8D0, trans: .45f, sheen: .5f, flutter: .4f), R("hide", 0x9A7B60, .78f, bump: .5f, sss: 0xC06038, trans: .14f, sheen: .55f), R("eye", 0x15120F, .07f, bump: 0),
            R("metal", 0x9DA3A8, .38f, bump: .3f, metal: .85f), R("brass", 0xD6A549, .28f, bump: .25f, metal: .95f), R("glass", 0xBFE3E8, .07f, bump: .05f, sss: 0xC8F4F8, trans: .6f), R("rope", 0xB99C6B, .92f, Weave, 3.4f, .6f, .8f),
            R("paper", 0xF4EAD2, .82f, Weave, 5f, .15f, .2f, 0xFFE8B8, .5f, flutter: .3f), R("ceramic", 0xE6D9C8, .20f, bump: .2f), R("lantern", 0xFFB454, .55f, bump: .1f, sss: 0xFFB050, trans: .5f, glow: 3.4f), R("bio", 0x3FF0E0, .4f, bump: .2f, sss: 0x40FFE8, trans: .5f, glow: 2.2f),
            R("magma", 0xFF5A1E, .7f, bump: .6f, glow: 1.15f), R("crystal", 0xA98CF0, .10f, bump: .1f, sss: 0xC0A0FF, trans: .7f, glow: .85f), R("olivine", 0x8CC63F, .10f, bump: .1f, sss: 0xB0FF50, trans: .75f, glow: .45f), R("obsidian", 0x15131A, .09f, bump: .12f),
            R("sand", 0xE8D3A2, .92f, BlackSand, .7f, .35f, .5f, 0xFFE0A0, .08f), R("water", 0x2FA3B5, .06f, bump: .6f, sss: 0x50E0E0, trans: .6f), R("foam", 0xF4FAFA, .8f, bump: .5f, sss: 0xE0FFFF, trans: .5f),
        };
        static readonly Dictionary<string, int> rows = new();
        static Vector4 Lin(int c, float w) { var k = new Color((c >> 16 & 255) / 255f, (c >> 8 & 255) / 255f, (c & 255) / 255f).linear; return new Vector4(k.r, k.g, k.b, w); }

        void Awake() { I = this; Ready(); }
        /// <summary>Everything a picture needs; also called by editor captures that have no Main.</summary>
        public static void Ready()
        {
            if (ready && Mat) return; ready = true; all.Clear(); live.Clear(); known.Clear(); for (int i = 0; i < Q.Length; i++) Q[i] = Quaternion.identity;
            var sh = Find("NLS/Thing"); if (sh == null) { Debug.LogError("NLS no shader NLS/Thing"); return; }
            Mat = new Material(sh) { name = "Thing", enableInstancing = true }; Mat.SetFloat("_Cull", 2); MatThin = new Material(sh) { name = "Thing thin", enableInstancing = true }; MatThin.SetFloat("_Cull", 0);
            Tables(); Textures();
        }
        static Shader Find(string n) { var t = typeof(Models).Assembly.GetType("NLS.Refs"); var f = t?.GetMethod("Shader", new[] { typeof(string) }); Shader s = null; try { s = f?.Invoke(null, new object[] { n }) as Shader; } catch { } return s ? s : Shader.Find(n); }

        static void Tables()
        {
            var a = new Vector4[36]; var b = new Vector4[36]; var c = new Vector4[36]; var d = new Vector4[36]; rows.Clear();
            for (int i = 0; i < Table.Length; i++) { var r = Table[i]; rows[r.N] = i; a[i] = Lin(r.C, r.Rough); b[i] = Lin(r.S, r.Trans); c[i] = new Vector4(r.Metal, r.Glow, r.Layer, r.Bump); d[i] = new Vector4(r.Tile, r.Tex, r.Sheen, r.Flutter); }
            Shader.SetGlobalVectorArray("_MA", a); Shader.SetGlobalVectorArray("_MB", b); Shader.SetGlobalVectorArray("_MC", c); Shader.SetGlobalVectorArray("_MD", d);
            Shader.SetGlobalVector("_LvWind", new Vector4(.8f, .5f, .6f, 0)); Shader.SetGlobalVector("_LvShock", new Vector4(0, 0, -1000, 0)); Shader.SetGlobalVector("_LvLight", Vector4.zero);
        }

        static readonly string[] Sets = { "pahoehoe", "aa", "basalt", "blacksand", "soil", "turf", "litter", "coralrock", "bark", "wood", "thatch", "weave" };
        static void Textures()
        {
            Shader.SetGlobalTexture("_ThingA", Resources.Load<Texture2DArray>("Tex/LandA") is { } x ? x : Pack("_a", false)); Shader.SetGlobalTexture("_ThingN", Resources.Load<Texture2DArray>("Tex/LandN") is { } y ? y : Pack("_n", true));
        }
        // No packed array yet: put the single pictures together here. What is missing or has another shape becomes plain grey.
        static Texture2DArray Pack(string end, bool linear)
        {
            var t = new Texture2D[Sets.Length]; Texture2D first = null; for (int i = 0; i < t.Length; i++) { t[i] = Resources.Load<Texture2D>("Tex/" + Sets[i] + end); first ??= t[i] ? t[i] : null; }
            if (first)
                try { var q = new Texture2DArray(first.width, first.height, t.Length, first.graphicsFormat, UnityEngine.Experimental.Rendering.TextureCreationFlags.MipChain, first.mipmapCount) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 }; for (int i = 0; i < t.Length; i++) { var s = t[i] && t[i].width == first.width && t[i].height == first.height && t[i].graphicsFormat == first.graphicsFormat ? t[i] : first; for (int m = 0; m < Math.Min(s.mipmapCount, q.mipmapCount); m++) Graphics.CopyTexture(s, 0, m, q, i, m); } return q; }
                catch (Exception e) { Debug.Log("NLS texture sets not packed: " + e.Message); }
            var g = new Texture2DArray(4, 4, t.Length, TextureFormat.RGBA32, false, linear); var px = new Color32[16]; Array.Fill(px, linear ? new Color32(128, 128, 255, 128) : new Color32(128, 128, 128, 160)); for (int i = 0; i < t.Length; i++) g.SetPixels32(px, i); g.Apply(); return g;
        }

        // ---- reading
        [StructLayout(LayoutKind.Sequential)] struct Vtx { public Vector3 P; public uint N, C, M; }
        static readonly VertexAttributeDescriptor[] Layout = { new(VertexAttribute.Position), new(VertexAttribute.Normal, VertexAttributeFormat.SNorm8, 4), new(VertexAttribute.Color, VertexAttributeFormat.UNorm8, 4), new(VertexAttribute.TexCoord0, VertexAttributeFormat.UNorm8, 4) };
        sealed class Heap { public string Name; public Vector3 Pivot; public readonly List<Vtx> V = new(); public readonly List<int> I = new(); public bool Thin; }

        public static Model Get(string name)
        {
            if (string.IsNullOrEmpty(name)) name = "?"; if (all.TryGetValue(name, out var m)) return m;
            all[name] = m = new Model { Name = name }; var f = Resources.Load<TextAsset>("Models/" + name); if (f == null) { if (!name.EndsWith("_far")) Debug.Log("NLS no model " + name + " yet"); return m; }
            try { Read(m, f.bytes); m.Ok = true; } catch (Exception e) { m.Nodes = Array.Empty<Node>(); Debug.LogWarning("NLS model " + name + ": " + e.Message); }
            Resources.UnloadAsset(f);
            if (m.Ok && !name.EndsWith("_far")) { var far = Get(name + "_far"); if (far.Ok) foreach (var n in m.Nodes) foreach (var q in far.Nodes) if (q.Name == n.Name) { n.FarMesh = q.Mesh; n.FarTris = q.Tris; if (n.Heap is Heap a && q.Heap is Heap c) Leafy(m, n, a, c); q.Heap = null; } }
            return m;
        }

        // How far a plant bends at its top, in tenths of a unit. A tree is stiff for its size, grass and kelp are not.
        static float Give(string n, float h) => n.StartsWith("palm") ? 1 : n.StartsWith("tree") ? .6f : n.StartsWith("kelp") ? 1 : n.StartsWith("grass") || n.StartsWith("fern") || n.StartsWith("flowers") || n.StartsWith("reeds") || n.StartsWith("taro") || n.StartsWith("shrub") || n.StartsWith("sprout") ? Mathf.Clamp(h * .55f, .16f, .7f) : n.StartsWith("tubeworm") || n.StartsWith("coral3") ? .35f : 0;

        static void Read(Model m, byte[] b)
        {
            int at = 0; int Int() { int v = BitConverter.ToInt32(b, at); at += 4; return v; } float F() { float v = BitConverter.ToSingle(b, at); at += 4; return v; } Vector3 Vec() => new(F(), F(), F());
            string Str() { int n = Int(); if (n < 0 || n > 64) throw new FormatException("not a model"); var s = Encoding.ASCII.GetString(b, at, n); at += n; return s; }
            if (Str() != "NLM1") throw new FormatException("not NLM1"); int parts = Int(); var heaps = new List<Heap>(); var lo = Vector3.one * 1e9f; var hi = -lo; float give = -1;
            int start = at; for (int k = 0; k < parts; k++) { Str(); Str(); at += 12; int n = Int(); var l = Vec(); var s = Vec(); lo = Vector3.Min(lo, l); hi = Vector3.Max(hi, l + s); at += n * 14; int c = Int(); at += c * (n > 65535 ? 4 : 2); }
            at = start; give = Give(m.Name, hi.y);
            for (int k = 0; k < parts; k++)
            {
                string node = Str(), mat = Str(); var pv = Vec(); int n = Int(); var l = Vec(); var s = Vec() / 65535f; if (!rows.TryGetValue(mat, out int row)) { Debug.Log($"NLS model {m.Name}: unknown material {mat}"); row = 10; }
                Heap h = null; foreach (var x in heaps) if (x.Name == node) h = x; if (h == null) heaps.Add(h = new Heap { Name = node, Pivot = node == "root" ? Vector3.zero : pv });
                bool soft = mat is "leaf" or "palm" or "grass" or "petal" or "cloth" or "paper" or "feather" or "hair" or "thatch" or "shell" or "glass" or "moss" || m.Name == "elder_mount"; h.Thin |= soft; int i0 = h.I.Count; int v0 = h.V.Count; float flap = mat is "cloth" or "palm" or "petal" or "paper" or "leaf" ? .10f : 0;
                for (int i = 0; i < n; i++)
                {
                    var p = l + Vector3.Scale(s, new Vector3(BitConverter.ToUInt16(b, at), BitConverter.ToUInt16(b, at + 2), BitConverter.ToUInt16(b, at + 4))); uint nn = (uint)(b[at + 6] | b[at + 7] << 8 | b[at + 8] << 16 | b[at + 9] / 2 << 24);
                    float sway = give > 0 ? Mathf.Pow(Mathf.Clamp01(p.y / Mathf.Max(hi.y, .1f)), 1.5f) * give : flap * Mathf.Clamp01(p.y * 1.5f);
                    h.V.Add(new Vtx { P = p - h.Pivot, N = nn, C = BitConverter.ToUInt32(b, at + 10), M = (uint)row | (uint)(sway * 255) << 8 | (uint)Limb.Of(node) << 16 | 255u << 24 }); at += 14;
                }
                int c = Int(); for (int i = 0; i < c; i++) { if (n > 65535) h.I.Add(v0 + Int()); else { h.I.Add(v0 + BitConverter.ToUInt16(b, at)); at += 2; } }
                for (int i = i0; i < h.I.Count; i += 3)
                {   // a leaf whose corners run the wrong way round would show its dark side to the sun: turn it to where its normals point
                    Vtx p0 = h.V[h.I[i]], p1 = h.V[h.I[i + 1]], p2 = h.V[h.I[i + 2]]; var way = Vector3.Cross(p1.P - p0.P, p2.P - p0.P); if (Vector3.Dot(way, Nrm(p0.N) + Nrm(p1.N) + Nrm(p2.N)) < 0) (h.I[i + 1], h.I[i + 2]) = (h.I[i + 2], h.I[i + 1]);
                }
            }
            m.Bounds = new Bounds((lo + hi) / 2, hi - lo); m.Nodes = new Node[heaps.Count];
            for (int i = 0; i < heaps.Count; i++)
            {
                var h = heaps[i]; var nd = new Node { Name = h.Name, Limb = Limb.Of(h.Name), Pivot = h.Pivot, Thin = h.Thin, Tris = h.I.Count / 3, Mesh = Build(m.Name + "." + h.Name, h.V, h.I) }; m.Thin |= h.Thin; m.Tris += nd.Tris; m.Nodes[i] = nd;
                if (give > 0 && heaps.Count == 1 && nd.Tris < 500 && !m.Name.EndsWith("_far")) Thinned(m, nd, h); if (m.Name.StartsWith("tree_")) nd.Heap = h;
            }
        }
        static Vector3 Nrm(uint n) => new((sbyte)(n & 255), (sbyte)(n >> 8 & 255), (sbyte)(n >> 16 & 255));
        static Mesh Build(string name, List<Vtx> v, List<int> ix)
        {
            var q = new Mesh { name = name, indexFormat = v.Count > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; q.SetVertexBufferParams(v.Count, Layout); q.SetVertexBufferData(v, 0, 0, v.Count, 0, MeshUpdateFlags.DontRecalculateBounds); q.SetTriangles(ix, 0, true); q.UploadMeshData(true); return q;
        }

        // A tree in the middle distance: the smooth crown and trunk of the far one with two in five of the real leaves, a bit bigger, stuck back on. Still looks like leaves, for a third of the price.
        static void Leafy(Model m, Node nd, Heap near, Heap far)
        {
            int n = near.V.Count; var up = new int[n]; for (int i = 0; i < n; i++) up[i] = i; int Root(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; }
            var where = new Dictionary<Vector3, int>(); for (int i = 0; i < n; i++) { if (where.TryGetValue(near.V[i].P, out int j)) up[Root(i)] = Root(j); else where[near.V[i].P] = i; }
            for (int i = 0; i < near.I.Count; i += 3) { up[Root(near.I[i])] = Root(near.I[i + 1]); up[Root(near.I[i + 1])] = Root(near.I[i + 2]); }
            var tris = new int[n]; var mid = new Vector4[n]; for (int i = 0; i < near.I.Count; i += 3) tris[Root(near.I[i])]++; for (int i = 0; i < n; i++) { var p = near.V[i].P; mid[Root(i)] += new Vector4(p.x, p.y, p.z, 1); }
            var v = new List<Vtx>(far.V); var ix = new List<int>(far.I); var to = new int[n]; Array.Fill(to, -1);
            for (int i = 0; i < near.I.Count; i += 3)
            {
                int k = Root(near.I[i]); if (tris[k] > 4 || k * .61803f % 1 > .42f) continue; var c = new Vector3(mid[k].x, mid[k].y, mid[k].z) / mid[k].w;
                for (int j = 0; j < 3; j++) { int a = near.I[i + j]; if (to[a] < 0) { to[a] = v.Count; var x = near.V[a]; x.P = c + (x.P - c) * 1.4f; v.Add(x); } ix.Add(to[a]); }
            }
            nd.MidMesh = Build(m.Name + ".mid", v, ix); nd.Heap = null;
        }

        // Grass from far away: a third of the blades, each a bit wider, so a meadow keeps its colour for a third of the price.
        static void Thinned(Model m, Node nd, Heap h)
        {
            int n = h.V.Count; var up = new int[n]; for (int i = 0; i < n; i++) up[i] = i; int Root(int i) { while (up[i] != i) i = up[i] = up[up[i]]; return i; }
            var where = new Dictionary<Vector3, int>(); for (int i = 0; i < n; i++) { if (where.TryGetValue(h.V[i].P, out int j)) up[Root(i)] = Root(j); else where[h.V[i].P] = i; }
            for (int i = 0; i < h.I.Count; i += 3) { up[Root(h.I[i])] = Root(h.I[i + 1]); up[Root(h.I[i + 1])] = Root(h.I[i + 2]); }
            var id = new Dictionary<int, int>(); for (int i = 0; i < n; i++) { int r = Root(i); if (!id.ContainsKey(r)) id[r] = id.Count; } if (id.Count < 6) return;
            var mid = new Vector4[id.Count]; for (int i = 0; i < n; i++) { int k = id[Root(i)]; var p = h.V[i].P; mid[k] += new Vector4(p.x, p.y, p.z, 1); }
            var v = new List<Vtx>(); var ix = new List<int>(); var to = new int[n]; Array.Fill(to, -1);
            for (int i = 0; i < h.I.Count; i += 3)
            {
                int k = id[Root(h.I[i])]; if (k * 0.61803f % 1 > .36f) continue; var c = new Vector3(mid[k].x, 0, mid[k].z) / mid[k].w;
                for (int j = 0; j < 3; j++) { int a = h.I[i + j]; if (to[a] < 0) { to[a] = v.Count; var x = h.V[a]; var d = new Vector3(x.P.x - c.x, 0, x.P.z - c.z) * .55f; x.P += d; v.Add(x); } ix.Add(to[a]); }
            }
            if (ix.Count < 9) return; nd.FarMesh = Build(m.Name + ".thin", v, ix); nd.FarTris = ix.Count / 3;
        }

        // ---- drawing
        static readonly Vector4 NoFire = new(1e9f, 0, 0, 1e9f);
        public static void Put(Model m, Vector3 p, float yaw = 0, float scale = 1, int where = 0) => Put(m, Matrix4x4.TRS(p, Quaternion.Euler(0, yaw, 0), new Vector3(scale, scale, scale)), new Vector4(1, 1, 1, -1000), NoFire, where);
        public static void Put(Model m, Vector3 p, Quaternion q, float scale, int where = 0, float glow = 0) => Put(m, Matrix4x4.TRS(p, q, new Vector3(scale, scale, scale)), new Vector4(1, 1, 1, -1000), new Vector4(1e9f, 0, glow, 1e9f), where);
        /// <param name="a">tint rgb, w = time of birth on Living.Clock (-1000: long ago)</param>
        /// <param name="b">x = time it caught fire (1e9: never), y = own number 0..1, z = extra glow, w = time of death (1e9: never)</param>
        public static void Put(Model m, in Matrix4x4 at, in Vector4 a, in Vector4 b, int where = 0, bool far = false)
        {
            for (int i = 0; i < m.Nodes.Length; i++)
            {
                var n = m.Nodes[i]; var t = n.For(where, far); if (t.Count == 0 && known.Add(t)) live.Add(t);
                if (n.Limb == 0) t.Add(at, a, b); else t.Add(at * Matrix4x4.TRS(n.Pivot, Q[n.Limb], Vector3.one), a, b);
            }
            if (m.Nodes.Length > 1 || m.Nodes.Length == 1 && m.Nodes[0].Limb != 0) for (int i = 1; i < Q.Length; i++) Q[i] = Quaternion.identity;
        }
        /// <summary>Draws what was Put this frame. Runs at the very end of the frame; editor captures call it themselves.</summary>
        public static void Flush() { int tris = 0, n = 0; for (int i = 0; i < live.Count; i++) { var b = live[i]; if (b.Count == 0) continue; tris += b.Draw(); n += b.Count; b.Clear(); } DrawnTris = tris; DrawnThings = n; }
        void LateUpdate() { if (Mat) Flush(); }

        // Models load one at a time in the first seconds, so nothing hitches when the first hut goes up.
        static readonly string[] Soon = ("rock1 rock2 rock3 gull fish_plate fish1 fish2 sprout moss_clump grass1 grass2 fern flowers1 flowers2 shrub1 shrub2 palm_young palm1 palm2 coral1 coral2 coral3 kelp shellpile starfish driftwood tree_koa tree_bloom tree_fern tree_banyan taro reeds charred_tree boulder_moss coconut_pile canoe villager1 villager2 villager3 elder child luggage deckchair umbrella hut1 hut2 crab turtle fruit_bowl garland " +
            "pearl shell_gift hat mug cake candle painting trophy blanket pie letter coconut_drink goat chicken seal parrot butterfly manta whale dolphin boat ferry raft towel_rack stilt_house longhouse dock spa farm_plot market lighthouse windmill shrine giftshop school observatory signpost flagpole bunting bench_lava pool_edge football_goal bandstand stack pillow shards olivine_cluster pumice bomb smoker tubeworms anglerfish jelly squid vent_crab glow_coral elder_mount lamp_shrimp sea_cucumber").Split(' ');
        int next;
        public void Begin(Game g) { Ready(); }
        public void Frame(Game g, float dt, float alpha) { if (next < Soon.Length) Get(Soon[next++]); }
        public void OnEvents(Game g, List<Ev> evs) { }
        public void OnQuality(int tier) { if (!Mat) return; foreach (var m in new[] { Mat, MatThin }) if (tier <= 1) m.EnableKeyword("_LITE"); else m.DisableKeyword("_LITE"); }
        public void OnReset(Game g) { }
    }
}
