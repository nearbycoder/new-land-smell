// Everything that grows. The Life field says how alive a place is; this decides what stands there, always the same for the same place, so nothing has to be saved.
// Three jittered grids (trees, bushes and stones, grass) cut into 16 x 16 cell tiles. A few tiles are looked at each frame; only what changed is written again.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace NLS
{
    public sealed class Living : MonoBehaviour, IView
    {
        public static Living I;
        /// <summary>The clock of everything alive (births, fires and deaths are stamped with it).</summary>
        public static float Clock;
        /// <summary>For Fx: something small happened to a living thing. "flame" a plant catches fire, "leaf" one pops up big, "dust" a house lands, "splash", "sand", "feather", "heart". Size in units.</summary>
        public static event Action<string, Vector3, float> Small;
        public static void Tell(string what, Vector3 p, float size)
        {
            if (told > 6) return; told += what == "dust" ? .5f : 1; Small?.Invoke(what, p, size); if (!Fx.I) return;      // a burning forest is many plants but not many fires
            switch (what) { case "flame": Fx.I.Burst("flame", p, Mathf.Clamp(size * .6f, .2f, 1.2f)); break; case "leaf": Fx.I.Burst("leaves", p, .25f * size); break; case "sand": Fx.I.Burst("dust", p, .2f * size); break; default: Fx.I.Burst(what, p, size); break; }
        }
        static float told;
        public static int Count, Tris;                                          // plants drawn last frame

        // ---- the cast
        const int Tree = 0, Bush = 1, Grass = 2, None = 255;
        sealed class Kind { public string N; public Model M; public int Where; public bool Tree, Stone, Reef; public float Scale = 1, Tilt; public Batch Near, Far; }
        static Kind K(string n, float scale = 1, bool tree = false, bool stone = false, bool reef = false, float tilt = .5f) => new() { N = n, Scale = scale, Tree = tree, Stone = stone, Reef = reef, Tilt = tilt };
        const int Palm1 = 0, Palm2 = 1, PalmY = 2, Koa = 3, Banyan = 4, Bloom = 5, TFern = 6, Char = 7, Shrub1 = 8, Shrub2 = 9, Fern = 10, Flow1 = 11, Flow2 = 12, Taro = 13, Reeds = 14, Sprout = 15, Moss = 16, Gras1 = 17, Gras2 = 18, Boulder = 19, Rock1 = 20, Rock2 = 21, Rock3 = 22, Shards = 23, Oliv = 24, Drift = 25, Shells = 26, Star = 27, Coco = 28, Cor1 = 29, Cor2 = 30, Cor3 = 31, Kelp = 32, Pillow = 33;
        readonly Kind[] kinds =
        {
            K("palm1", .86f, true, tilt: .1f), K("palm2", .86f, true, tilt: .1f), K("palm_young", .95f, true, tilt: .2f), K("tree_koa", .82f, true, tilt: 0), K("tree_banyan", .80f, true, tilt: 0), K("tree_bloom", .86f, true, tilt: 0), K("tree_fern", .84f, true, tilt: .1f), K("charred_tree", .9f, true, tilt: 0),
            K("shrub1"), K("shrub2"), K("fern", 1.1f), K("flowers1", .95f), K("flowers2", .95f), K("taro"), K("reeds", .85f, tilt: 0), K("sprout", 1.25f, tilt: .2f), K("moss_clump", 1, tilt: .9f), K("grass1", 1.05f), K("grass2", .9f),
            K("boulder_moss", .8f, stone: true), K("rock1", .62f, stone: true, tilt: .8f), K("rock2", .62f, stone: true, tilt: .8f), K("rock3", .62f, stone: true, tilt: .8f), K("shards", .5f, stone: true), K("olivine_cluster", .45f, stone: true), K("driftwood", .8f, stone: true, tilt: .9f), K("shellpile", .8f, stone: true, tilt: .9f), K("starfish", .9f, stone: true, tilt: 1), K("coconut_pile", .8f, stone: true, tilt: .9f),
            K("coral1", 1.1f, reef: true), K("coral2", 1, reef: true), K("coral3", 1.1f, reef: true), K("kelp", 1.2f, reef: true, tilt: 0), K("pillow", .7f, stone: true, tilt: .6f),
        };

        struct Seat { public float X, Z, A, B, C; public float Size, Born, Burn, Dead, LifeAt; public byte Layer, Who; }
        sealed class Tile { public int First, N; public float X, Z, Top; public bool Busy; public int Shown; public Matrix4x4[] M; public Vector4[] P, Q; public readonly int[] At = new int[40]; }
        const int TN = 16; const float TS = Field.Size / TN;
        Seat[] seats; readonly Tile[] tiles = new Tile[TN * TN]; readonly byte[] taken = new byte[128 * 128]; /* 1 no trees here, 2 nothing at all: somebody lives here */
        int turn; bool first = true, redraw = true; Matrix4x4 lastView; readonly Plane[] fr = new Plane[6]; readonly List<int> busy = new(64);
        int tier = 2; float density = 1, nearTree = 46, nearGrass = 30, reach = 400; Vector4 shock = new(0, 0, -1000, 0); float wind = .5f; Camera cam;

        void Awake() { I = this; }
        public void Begin(Game g) { Seats(); first = true; }
        public void OnReset(Game g) { first = true; }
        public void OnQuality(int t) { tier = t; density = t == 0 ? .34f : t == 1 ? .62f : t == 2 ? .9f : 1; nearTree = t == 0 ? 0 : t == 1 ? 26 : t == 2 ? 44 : 80; nearGrass = t == 0 ? 0 : t == 1 ? 14 : t == 2 ? 26 : 46; reach = t == 0 ? 130 : 400; foreach (var k in kinds) k.Near = k.Far = null; first |= seats != null; redraw = true; }

        // ---- where things could stand: a jittered grid, then pushed apart a few times, which comes close to the even spacing of a real wood
        static float H(int x, int z, int s) { unchecked { uint h = (uint)(x * 374761393 + z * 668265263 + s * 1274126177); h = (h ^ (h >> 13)) * 1274126177; h ^= h >> 16; h *= 2246822519; h ^= h >> 13; return (h & 0xFFFFFF) / 16777216f; } }
        static float Soft(float x, float z, int s) { int a = Mathf.FloorToInt(x), b = Mathf.FloorToInt(z); float u = x - a, v = z - b; u = u * u * (3 - 2 * u); v = v * v * (3 - 2 * v); return Mathf.Lerp(Mathf.Lerp(H(a, b, s), H(a + 1, b, s), u), Mathf.Lerp(H(a, b + 1, s), H(a + 1, b + 1, s), u), v); }
        void Seats()
        {
            var all = new List<Seat>(60000); int[] grid = { 62, 116, 168 };
            for (int layer = 0; layer < 3; layer++)
            {
                int n = grid[layer]; float d = Field.Size / n; var px = new float[n * n]; var pz = new float[n * n]; for (int z = 0; z < n; z++) for (int x = 0; x < n; x++) { px[z * n + x] = (x + .5f + (H(x, z, layer) - .5f) * .95f) * d; pz[z * n + x] = (z + .5f + (H(x, z, layer + 7) - .5f) * .95f) * d; }
                for (int it = 0; it < 3; it++)
                    for (int z = 0; z < n; z++) for (int x = 0; x < n; x++)
                        {
                            int i = z * n + x; float ox = 0, oz = 0; for (int b = Math.Max(0, z - 1); b <= Math.Min(n - 1, z + 1); b++) for (int a = Math.Max(0, x - 1); a <= Math.Min(n - 1, x + 1); a++) { int j = b * n + a; if (j == i) continue; float vx = px[i] - px[j], vz = pz[i] - pz[j], q = vx * vx + vz * vz; if (q < d * d * .8f && q > 1e-6f) { q = Mathf.Sqrt(q); float k = (d * .9f - q) / q * .35f; ox += vx * k; oz += vz * k; } }
                            px[i] = Mathf.Clamp(px[i] + ox, .3f, Field.Size - .3f); pz[i] = Mathf.Clamp(pz[i] + oz, .3f, Field.Size - .3f);
                        }
                for (int z = 0; z < n; z++) for (int x = 0; x < n; x++) all.Add(new Seat { X = px[z * n + x] - Field.Half, Z = pz[z * n + x] - Field.Half, A = H(x, z, layer + 20), B = H(x, z, layer + 30), C = H(x, z, layer + 40), Layer = (byte)layer, Who = None, Burn = 1e9f, Dead = 1e9f });
            }
            int T(in Seat s) => Mathf.Clamp((int)((s.Z + Field.Half) / TS), 0, TN - 1) * TN + Mathf.Clamp((int)((s.X + Field.Half) / TS), 0, TN - 1);
            var count = new int[tiles.Length + 1]; foreach (var s in all) count[T(s) + 1]++; for (int i = 0; i < tiles.Length; i++) { count[i + 1] += count[i]; tiles[i] = new Tile { First = count[i], N = count[i + 1] - count[i], X = (i % TN + .5f) * TS - Field.Half, Z = (i / TN + .5f) * TS - Field.Half }; }
            seats = new Seat[all.Count]; var at = new int[tiles.Length]; foreach (var s in all) { int t = T(s); seats[tiles[t].First + at[t]++] = s; }
        }

        // ---- who stands here? Returns None for bare ground. Depends only on the place and the field.
        static float Up(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); }
        int Choose(Field f, in Seat s, int c, float life, out float size)
        {
            size = 1; float h = f.H[c], sea = f.SeaY, up = h - sea; int tk = taken[((int)(s.Z + Field.Half)) * 128 + (int)(s.X + Field.Half)]; if (tk == 2) return None;
            float shore = f.ShoreD[(c / Field.N / 2) * 128 + (c % Field.N) / 2]; float slope = f.Slope(s.X, s.Z), wet = f.Wet[c], pool = f.Pool[c]; var mat = f.M[c]; float grove = Soft(s.X * .085f + 3, s.Z * .085f + 9, 3);
            if (up < -.45f)
            {   // the reef
                if (s.Layer != Bush || life < .10f || slope > .62f) return None; float deep = -up; if (deep > 11 || s.A > life * .85f) return None; size = (.45f + .75f * Up(.1f, .8f, life)) * (.7f + .7f * s.B); if (deep < 1.1f) size *= deep / 1.1f;
                return deep > 3.2f && s.C < .42f ? Kelp : s.B < .36f ? Cor1 : s.B < .62f ? Cor2 : s.B < .93f ? Cor3 : Star;
            }
            if (up < .12f || pool > .16f) return pool > .16f && pool < .45f && s.Layer == Bush && s.A < .5f && life > .1f ? Reeds : None;
            bool beach = shore < 4.5f && up < 1.5f && slope < .3f;
            if (s.Layer == Tree)
            {
                if (tk == 1 || slope > .52f) return None;
                if (shore < 7 && up < 2.8f && up > .3f) { if (life < .34f + .34f * s.A || s.B > .62f) return None; size = (.62f + .38f * Up(.35f, .85f, life)) * (.78f + .42f * s.C); return s.C < .24f ? PalmY : s.B < .34f ? Palm1 : Palm2; }
                if (life < .56f + .34f * s.A || grove < .40f - .28f * Up(.7f, 1, life)) return None; size = (.55f + .45f * Up(.56f, 1, life)) * (.78f + .46f * s.C); float hue = Soft(s.X * .05f + 40, s.Z * .05f + 11, 5);
                if (s.B > .955f || hue > .74f && s.B > .72f) return Bloom; if (wet > .55f && s.B < .30f || up > 13 && s.B < .5f) return TFern; if (hue < .42f && slope < .28f && up < 9 && s.B < .52f) return Banyan; return s.B is > .5f and < .56f ? PalmY : Koa;
            }
            if (s.Layer == Bush)
            {
                if (life < .17f)
                {   // bare ground is not empty: stones, glass, and what the sea brings
                    if (f.Fresh[c] > .75f || slope > .5f) return None; size = .55f + .9f * s.B * s.B;
                    if (beach && s.A < .15f) return s.A < .035f ? Drift : s.A < .085f ? Shells : s.A < .11f ? Star : Rock2;
                    if (mat == Mat.Glass && s.A < .16f) return Shards; if (s.A < .004f) return Oliv; if (s.A < .085f) return s.C < .33f ? Rock1 : s.C < .66f ? Rock2 : Rock3; return s.A > .985f && slope < .3f ? Pillow : None;
                }
                if (beach && life < .4f && s.A < .06f) { size = .8f + .4f * s.B; return s.A < .02f ? Drift : s.A < .045f ? Shells : Star; }
                if (s.A > .955f) { size = .5f + .9f * s.C; return life > .3f ? Boulder : s.C < .5f ? Rock1 : Rock3; }
                if (life < .36f) { size = .8f + .5f * s.C; return s.A < (life - .15f) * 1.1f ? Sprout : s.A < .30f + life ? Moss : None; }
                if (s.A > .16f + life * .82f || slope > .62f) return None; size = (.62f + .5f * Up(.35f, .9f, life)) * (.75f + .5f * s.C); if (pool > .02f || wet > .82f && up < 6) return s.B < .55f ? Taro : Fern;
                if (shore < 6 && s.B > .975f && life > .5f) return Coco; float w = wet * .35f; return s.B < .20f + w ? Fern : s.B < .44f + w * .6f ? Shrub1 : s.B < .66f + w * .4f ? Shrub2 : s.B < .80f ? Flow1 : s.B < .90f ? Flow2 : grove < .5f ? Gras2 : Fern;
            }
            if (life < .19f || slope > .66f || s.A > density * (.10f + 1.15f * Up(.16f, .62f, life))) return None; size = (.68f + .5f * Up(.2f, .8f, life)) * (.75f + .5f * s.C);
            if (life < .33f) return s.B < .72f ? Moss : Gras1; if (grove > .45f && life > .84f && s.B < .30f) return Fern; return beach ? s.B < .7f ? Gras2 : Gras1 : s.B < .62f ? Gras1 : s.B < .86f ? Gras2 : s.B < .93f ? Flow2 : s.B < .96f ? Flow1 : Moss;
        }

        void Claims(Game g)
        {
            Array.Clear(taken, 0, taken.Length); void Mark(float x, float z, float r, byte v) { int x0 = Mathf.Clamp((int)(x - r + 64), 0, 127), x1 = Mathf.Clamp((int)(x + r + 64), 0, 127), z0 = Mathf.Clamp((int)(z - r + 64), 0, 127), z1 = Mathf.Clamp((int)(z + r + 64), 0, 127); for (int b = z0; b <= z1; b++) for (int a = x0; a <= x1; a++) { float dx = a + .5f - 64 - x, dz = b + .5f - 64 - z; if (dx * dx + dz * dz <= (r + .3f) * (r + .3f) && taken[b * 128 + a] < v) taken[b * 128 + a] = v; } }
            for (int i = 0; i < g.Sites.Count; i++) { var s = g.Sites[i]; var m = Models.Get(s.Model); float r = (m.Ok ? m.Radius : 1) * s.Scale; Mark(s.X, s.Z, r + 1.9f, 1); Mark(s.X, s.Z, r * .82f, 2); }
            for (int i = 0; i < g.Vents.Count; i++) { var v = g.Vents[i]; if (v.Open) { Mark(v.X, v.Z, 3.2f, 1); Mark(v.X, v.Z, 1.6f, 2); } }
        }

        // ---- looking at one tile
        bool Look(Field f, Tile t, bool instant)
        {
            bool changed = false; t.Busy = false; float now = Clock;
            for (int i = t.First; i < t.First + t.N; i++)
            {
                ref var s = ref seats[i]; int c = Field.At(Field.CX(s.X), Field.CX(s.Z)); float life = f.Life[c]; bool hot = f.L[c] > .05f || f.E[c] > .32f;
                if (s.Who != None)
                {
                    var k = kinds[s.Who];
                    if (s.Dead < 1e8f) { t.Busy = true; if (now > s.Dead + .7f) { s.Who = None; s.Dead = s.Burn = 1e9f; changed = true; } continue; }
                    if (s.Burn < 1e8f)
                    {   // a flash of flame, then a black trunk for a while, then nothing
                        t.Busy = true; float b = now - s.Burn; if (k.Tree && s.Who != Char && b > 1.5f && f.L[c] < 1.2f) { s.Who = Char; s.Size *= .8f + .4f * s.B; s.Born = -1000; s.Burn = now - 3.2f; changed = true; }
                        else if (b > (s.Who == Char ? 10 + 6 * s.B : 1.5f) || f.L[c] > (s.Who == Char ? 1.6f : 3)) { s.Dead = now; changed = true; } continue;
                    }
                    if (hot && !k.Reef) { if (k.Stone || life < .001f && s.LifeAt < .1f) s.Dead = now; else { s.Burn = now + s.C * .35f; if (!instant && s.Size > .3f && (k.Tree || s.A < .12f)) Tell("flame", new Vector3(s.X, f.Ground(s.X, s.Z) + (k.Tree ? 1.6f : .3f) * s.Size, s.Z), k.Tree ? 1.6f * s.Size : .5f); } t.Busy = changed = true; continue; }
                }
                else if (hot) continue;
                int who = Choose(f, s, c, life, out float size);
                if (who == s.Who) { if (who != None && Mathf.Abs(size - s.Size) > .035f * size) { s.Size = size; s.LifeAt = life; changed = true; } continue; }
                if (s.Who != None)
                {   // give way only when the place has really changed, or bushes would flicker at every border
                    if (who != None && Mathf.Abs(life - s.LifeAt) < .06f && !instant) continue; if (instant || who != None) { s.Who = (byte)who; } else { s.Dead = now; t.Busy = changed = true; continue; }
                }
                else s.Who = (byte)who;
                s.Size = size; s.LifeAt = life; s.Burn = s.Dead = 1e9f; s.Born = instant ? -1000 : now + s.C * 1.4f; changed = true; if (!instant && who < Char && s.B < .3f) Tell("leaf", new Vector3(s.X, f.Ground(s.X, s.Z) + 1, s.Z), size);
            }
            return changed;
        }

        static readonly Color Dry = new(1.22f, 1.10f, .72f), Lush = new(.80f, 1.02f, .86f);
        void Write(Field f, Tile t)
        {
            int nk = kinds.Length; var at = t.At; Array.Clear(at, 0, at.Length); int n = 0; for (int i = t.First; i < t.First + t.N; i++) if (seats[i].Who != None) { at[seats[i].Who + 1]++; n++; }
            for (int k = 0; k < nk; k++) at[k + 1] += at[k]; t.Shown = n; t.Top = 0; if (n == 0) return; if (t.M == null || t.M.Length < n) { int cap = Math.Min(t.N, n + n / 3 + 16); t.M = new Matrix4x4[cap]; t.P = new Vector4[cap]; t.Q = new Vector4[cap]; }
            Span<int> to = stackalloc int[nk]; for (int k = 0; k < nk; k++) to[k] = at[k];
            for (int i = t.First; i < t.First + t.N; i++)
            {
                ref var s = ref seats[i]; if (s.Who == None) continue; var k = kinds[s.Who]; int j = to[s.Who]++; f.Normal(s.X, s.Z, out float nx, out float ny, out float nz); float y = f.Ground(s.X, s.Z), sc = s.Size * k.Scale; var nn = Vector3.Slerp(Vector3.up, new Vector3(nx, ny, nz), k.Tilt); if (k.Tree) y -= (1 - ny) * .5f; else if (k.Stone) y -= .06f * sc;
                t.M[j] = Matrix4x4.TRS(new Vector3(s.X, y, s.Z), Quaternion.FromToRotation(Vector3.up, nn) * Quaternion.Euler(0, s.B * 360 + s.C * 720, 0), new Vector3(sc, sc * (.9f + .2f * s.A), sc)); if (y > t.Top) t.Top = y;
                float hue = Soft(s.X * .06f + 80, s.Z * .06f + 60, 9) * .7f + s.C * .3f, v = .86f + .28f * s.B; var tint = k.Stone || s.Who == Char ? new Color(1, 1, 1) : k.Reef ? new Color(.75f + .5f * s.C, .8f + .4f * s.B, .75f + .5f * s.A) : Color.Lerp(Dry, Lush, Mathf.Clamp01(hue * .8f + f.Wet[Field.At(Field.CX(s.X), Field.CX(s.Z))] * .5f)); t.P[j] = new Vector4(tint.r * v, tint.g * v, tint.b * v, s.Born); t.Q[j] = new Vector4(s.Burn, s.B, 0, s.Dead);
            }
        }

        static readonly int WindId = Shader.PropertyToID("_LvWind"), ShockId = Shader.PropertyToID("_LvShock"), LightId = Shader.PropertyToID("_LvLight");
        /// <summary>0 by day, 1 at night: lanterns, windows and fireflies.</summary>
        public static float Night(Game g) => g.Act == 5 && g.Phase == Phase.Play && g.Depth > 1 ? 1 : 1 - Up(.20f, .30f, g.Day) + Up(.69f, .78f, g.Day);

        public void Frame(Game g, float dt, float alpha)
        {
            Clock += dt * Mathf.Clamp(Main.Speed, 1, 8); var f = g.F; if (seats == null) Seats();
            // weather: a slow wind that swings round, stronger in rain, and the push of an eruption running outwards
            told = Mathf.Max(0, told - dt * 7); var fw = Fx.Wind; float ang = Mathf.Atan2(fw.z, fw.x); wind = Mathf.Lerp(wind, .42f + .22f * Mathf.Sin(Clock * .083f) + g.Rain * .75f, dt); shock.z += dt * 30; shock.w *= Mathf.Exp(-dt * 1.1f);
            Shader.SetGlobalVector(WindId, new Vector4(Mathf.Cos(ang), wind, Mathf.Sin(ang), Clock)); Shader.SetGlobalVector(ShockId, shock); Shader.SetGlobalVector(LightId, new Vector4(Night(g), 0, g.Rain, 0));
            if (first) { Claims(g); for (int i = 0; i < tiles.Length; i++) { for (int j = 0; j < 2; j++) Look(f, tiles[i], true); Write(f, tiles[i]); } busy.Clear(); first = false; redraw = true; }
            else
            {
                if (turn % tiles.Length < 6) Claims(g); int n = tier == 0 ? 3 : 6; for (int i = 0; i < n; i++) { int q = turn++ % tiles.Length; q = (q * 89 + 7) % tiles.Length; Visit(f, q); }     // 89 has no common factor with 256: every tile gets its turn, never two neighbours in a row
                if (busy.Count > 0) { int q = busy[turn % busy.Count]; busy.Remove(q); Visit(f, q); }
            }
            Draw();
        }
        void Visit(Field f, int q) { var t = tiles[q]; bool was = t.Busy; if (Look(f, t, false)) { Write(f, t); redraw = true; } if (t.Busy && !busy.Contains(q)) busy.Add(q); }

        void Draw()
        {
            if (!cam) cam = Camera.main; if (!cam) return; var view = cam.projectionMatrix * cam.worldToCameraMatrix; if (view != lastView) { lastView = view; redraw = true; }
            if (redraw) { redraw = false; Gather(cam.transform.position); }
            Tris = 0; for (int i = 0; i < kinds.Length; i++) { var k = kinds[i]; if (k.Near != null && k.Near.Count > 0) Tris += k.Near.Draw(); if (k.Far != null && k.Far.Count > 0) Tris += k.Far.Draw(); }
        }
        void Gather(Vector3 eye)
        {
            GeometryUtility.CalculateFrustumPlanes(lastView, fr); Count = 0;
            for (int i = 0; i < kinds.Length; i++)
            {
                var k = kinds[i]; if (k.M == null || !k.M.Ok) k.M = Models.Get(k.N); if (!k.M.Ok) continue;
                if (k.Near == null) { var n = k.M.Nodes[0]; bool small = !k.Tree && !k.Stone; int where = k.Reef || i is Gras1 or Gras2 or Moss ? 1 : small && tier < 2 ? 1 : 0; k.Near = new Batch(n.Mesh, n.Thin, where, 250); var fm = tier >= 2 && n.MidMesh ? n.MidMesh : n.FarMesh; k.Far = fm ? new Batch(fm, n.Thin, where, 250) : null; }
                k.Near.Clear(); k.Far?.Clear();
            }
            for (int q = 0; q < tiles.Length; q++)
            {
                var t = tiles[q]; if (t.Shown == 0) continue; var mid = new Vector3(t.X, t.Top * .5f, t.Z); float r = TS * .72f + t.Top * .5f + 3; bool seen = true; for (int p = 0; p < 5 && seen; p++) seen = fr[p].GetDistanceToPoint(mid) > -r; if (!seen) continue;
                float d = Vector3.Distance(eye, mid) - TS * .5f; if (d > reach) continue; bool ft = d > nearTree, fg = d > nearGrass; Count += t.Shown;
                for (int k = 0; k < kinds.Length; k++) { int a = t.At[k], n = t.At[k + 1] - a; if (n == 0) continue; var kd = kinds[k]; if (kd.Near == null) continue; var b = kd.Far != null && (kd.Tree ? ft : fg) ? kd.Far : kd.Near; b.AddRange(t.M, t.P, t.Q, a, n); }
            }
        }

        public void OnEvents(Game g, List<Ev> evs)
        {
            for (int i = 0; i < evs.Count; i++) { var e = evs[i]; if (e.K is EvKind.Erupt or EvKind.Breakthrough && g.Vents.Count > 0) { var v = g.Vents[Mathf.Clamp(e.I, 0, g.Vents.Count - 1)]; shock = new Vector4(v.X, v.Z, 0, Mathf.Clamp(.3f + e.A * 1.1f, .3f, 1.6f)); } else if (e.K is EvKind.Wake or EvKind.ActStart) first = true; }
        }
        /// <summary>A push that runs through the plants from this spot, 0..1.5.</summary>
        public void Shock(Vector3 p, float w) { shock = new Vector4(p.x, p.z, 0, w); }
    }
}
