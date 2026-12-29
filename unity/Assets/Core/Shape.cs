// Reads the land like a sailor would: where is a bay, a beach, a ridge. Works on a 128 x 128 copy (1 unit cells), one small job per tick, a full pass about every two seconds.
using System;
using System.Collections.Generic;

namespace NLS
{
    using Unity.IL2CPP.CompilerServices;

    public struct FeatNews { public Feature F; public bool New; public int From; }

    [Il2CppSetOption(Option.NullChecks, false), Il2CppSetOption(Option.ArrayBoundsChecks, false)]
    public sealed class Shape
    {
        const int M = 128, MM = M * M;
        public readonly List<FeatNews> News = new();
        sealed class Track { public Feature F; public int Seen, Missed; public bool Out; }
        struct Blob { public float X, Z, Y, Size, Dir; }
        readonly List<Track> _tr = new(); readonly List<Blob> _bl = new();
        readonly float[] h = new float[MM], sl = new float[MM], hi = new float[MM], score = new float[MM], tmp = new float[MM], lo = new float[MM]; readonly byte[] land = new byte[MM]; // 0 open sea, 1 land, 2 inland water
        readonly float[] life = new float[MM], pool = new float[MM]; readonly bool[] hot = new bool[MM], old = new bool[MM]; readonly int[] lab = new int[MM], q = new int[MM]; int _mark, _job, _id = 1, _wait; double _t;   // old = here before you: it never counts as something you made
        // size (units or m2) needed for each level; index = Feat
        static readonly float[][] Lv = { new[] { 12f, 32, 70, 130, 230 }, new[] { 7f, 16, 32, 56, 90 }, new[] { 14f, 34, 70, 120, 190 }, new[] { 14f, 34, 70, 120, 190 }, new[] { 4f, 10, 22, 42, 75 }, new[] { 6f, 14, 28, 48, 75 }, new[] { 5f, 18, 50, 110, 200 }, new[] { 16f, 45, 100, 180, 300 } };
        static readonly int[] Most = { 6, 6, 4, 6, 5, 5, 8, 6 }; static readonly float[] Reach = { 13, 8, 12, 9, 9, 8, 40, 10 };   // how far one feature may stretch from its heart, so a whole coast is not one beach

        public void Reset() { _tr.Clear(); News.Clear(); _job = 0; _wait = 0; }
        public static void Scan(Game g) => g.F.Shape.Tick(g.F, g.Features, g.Time);

        /// <summary>One slice of work. Keeps "o" up to date: features are added, grown, moved a little and removed, objects stay the same between scans.</summary>
        public void Tick(Field f, List<Feature> o, double time)
        {
            _t = time; if (_tr.Count == 0 && o.Count > 0) foreach (var e in o) { _tr.Add(new Track { F = e, Seen = 3, Out = true }); if (e.Id >= _id) _id = e.Id + 1; }      // after a load
            if (_wait > 0) { _wait--; return; }
            int j = _job++;
            if (j < 8) Sample(f, j * 16, j * 16 + 16);
            else if (j == 8) Slopes(f);
            else if (j < 9 + 16) Enclosure((j - 9) * 8, (j - 9) * 8 + 8);
            else
            {
                int k = j - 25, kind = k >> 1; if (kind >= 8) { _job = 0; _wait = 18; return; }
                if ((k & 1) == 0) { Array.Clear(score, 0, MM); Mask(f, (Feat)kind); } else { Blobs((Feat)kind); Match((Feat)kind, o); }
            }
        }
        void Sample(Field f, int z0, int z1)
        {
            const int N = Field.N; for (int z = z0; z < z1; z++) for (int x = 0; x < M; x++)
                {
                    int c = z * 2 * N + x * 2, i = z * M + x; float a = f.H[c], b = f.H[c + 1], d = f.H[c + N], e = f.H[c + N + 1]; h[i] = (a + b + d + e) * .25f; hi[i] = MathF.Max(MathF.Max(a, b), MathF.Max(d, e)); lo[i] = MathF.Min(MathF.Min(a, b), MathF.Min(d, e));
                    bool op = f.Open[c] | f.Open[c + N + 1]; land[i] = (byte)(h[i] + f.L[c] > f.SeaY + .04f ? 1 : op ? 0 : 2); life[i] = h[i] > f.SeaY ? (f.Life[c] + f.Life[c + 1] + f.Life[c + N] + f.Life[c + N + 1]) * .25f : 0; old[i] = f.M[c] == Mat.Old; pool[i] = MathF.Max(f.Pool[c], f.Pool[c + N + 1]); hot[i] = f.L[c] > .03f || f.L[c + N + 1] > .03f || f.E[c] > .2f;
                }
        }
        void Slopes(Field f) { for (int z = 1; z < M - 1; z++) for (int x = 1; x < M - 1; x++) { int i = z * M + x; float a = (h[i + 1] - h[i - 1]) * .5f, b = (h[i + M] - h[i - M]) * .5f; sl[i] = MathF.Sqrt(a * a + b * b); } }

        // For each sea cell: how much of the horizon is land? 16 rays, 13 units long. A bay has land round two thirds of it and one clear way out.
        static readonly float[] RX = new float[16], RZ = new float[16]; static Shape() { for (int i = 0; i < 16; i++) { RX[i] = MathF.Cos(i * MathF.PI / 8); RZ[i] = MathF.Sin(i * MathF.PI / 8); } }
        void Enclosure(int z0, int z1)
        {
            for (int z = z0; z < z1; z++) for (int x = 0; x < M; x++)
                {
                    int i = z * M + x; tmp[i] = 0; if (land[i] != 0 || h[i] < -14) continue; if (x < 14 || z < 14 || x > M - 15 || z > M - 15) continue; int hits = 0, mine = 0; float ox = 0, oz = 0;
                    // four long looks first: open water on three sides cannot be a bay
                    for (int r = 0; r < 16; r++) { if (r == 8 && hits < 2) break; int rr = (r * 5) & 15; float px = x + .5f, pz = z + .5f; bool hit = false; for (int s = 1; s <= 13; s += s < 5 ? 1 : 2) if (land[(int)(pz + RZ[rr] * s) * M + (int)(px + RX[rr] * s)] is 1) { hit = true; if (!old[(int)(pz + RZ[rr] * s) * M + (int)(px + RX[rr] * s)]) mine++; break; } if (hit) hits++; else { ox += RX[rr]; oz += RZ[rr]; } }
                    if (hits >= 9 && hits < 16 && mine >= 4) { tmp[i] = hits / 16f; dirX[i] = ox; dirZ[i] = oz; }
                }
        }
        readonly float[] dirX = new float[MM], dirZ = new float[MM];

        void Mask(Field f, Feat k)
        {
            float sea = f.SeaY; var sd = f.ShoreD;
            for (int z = 2; z < M - 2; z++) for (int x = 2; x < M - 2; x++)
                {
                    int i = z * M + x; bool ld = land[i] == 1 && !old[i]; float s = 0;
                    switch (k)
                    {
                        case Feat.Bay: s = tmp[i] >= .56f && h[i] < sea - .15f ? tmp[i] : 0; break;
                        case Feat.Beach: if (ld && !hot[i] && h[i] < sea + .75f && sl[i] < .42f && Any(i, 0)) s = (f.M[z * 2 * Field.N + x * 2] == Mat.Sand ? 1 : .55f) * (1 - sl[i]); break;
                        case Feat.Ridge: if (ld && h[i] > sea + 2.2f) { float m = (h[i + 2] + h[i - 2] + h[i + 2 * M] + h[i - 2 * M]) * .25f; float near = (h[i - M - 1] + h[i + M + 1] + h[i - M + 1] + h[i + M - 1]) * .25f; if (h[i] > m + .12f || h[i] > near + .05f || h[i] > sea + 5) s = h[i] - sea; } break;
                        case Feat.Flat: if (ld && !hot[i] && pool[i] < .08f && h[i] > sea + .28f && sl[i] < .20f && sl[i - 1] < .3f && sl[i + 1] < .3f && sl[i - M] < .3f && sl[i + M] < .3f && hi[i] - lo[i] < .5f) s = 1.2f - sl[i] * 3; break;
                        case Feat.Pool: if (pool[i] > .12f) s = pool[i]; break;
                        case Feat.Cliff: if (ld && !hot[i] && hi[i] > sea + 1.1f && sd[i] < 3.2f && (sl[i] > .85f || hi[i] - lo[i] > .8f)) s = hi[i] - lo[i]; break;
                        case Feat.Islet: if (land[i] == 1) s = 1; break;
                        case Feat.Forest: if (ld && life[i] > .62f) s = life[i]; break;
                    }
                    score[i] = s;
                }
        }
        bool Any(int i, byte w) => land[i - 1] == w || land[i + 1] == w || land[i - M] == w || land[i + M] == w || land[i - M - 1] == w || land[i + M + 1] == w || land[i - M + 1] == w || land[i + M - 1] == w;

        void Blobs(Feat k)
        {
            _bl.Clear(); float min = Lv[(int)k][0] * .6f, reach = Reach[(int)k]; reach *= reach; int big = -1; float bigA = 0; bool main = false;
            for (int i = 0; i < MM; i++) lab[i] = 0;
            // seed at features we already know so they keep their place, then sweep
            foreach (var t in _tr) if (t.F.Kind == k && k != Feat.Islet) { int cx = (int)(t.F.X + 64), cz = (int)(t.F.Z + 64), best = -1; float bd = 26; for (int z = cz - 4; z <= cz + 4; z++) for (int x = cx - 4; x <= cx + 4; x++) { if (x < 2 || z < 2 || x > M - 3 || z > M - 3) continue; int i = z * M + x; float d = (x - cx) * (x - cx) + (z - cz) * (z - cz); if (score[i] > 0 && lab[i] == 0 && d < bd) { bd = d; best = i; } } if (best >= 0) Grow(k, best, cx, cz, reach, min, ref big, ref bigA, ref main); }
            for (int i = 2 * M; i < MM - 2 * M; i++) if (score[i] > 0 && lab[i] == 0)
                {
                    int s = i, cx = i & 127, cz = i >> 7; if (k != Feat.Islet) for (int g = 0; g < 24; g++) { int n = s; float w = Mass(s); for (int d = 0; d < 4; d++) { int t = s + (d == 0 ? 1 : d == 1 ? -1 : d == 2 ? M : -M); if (score[t] > 0 && lab[t] == 0 && Mass(t) > w) { w = Mass(t); n = t; } } if (n == s) break; s = n; }   // climb to the heart of the patch
                    Grow(k, s, s & 127, s >> 7, reach, min, ref big, ref bigA, ref main);
                    if (lab[i] == 0) lab[i] = -1;
                }
            if (k == Feat.Islet && big >= 0) _bl.RemoveAt(big);                       // the largest piece of land is the island, not an islet
            _bl.Sort((a, b) => b.Size.CompareTo(a.Size));
        }
        float Mass(int i) { float s = 0; int x = i & 127, z = i >> 7; if (x < 3 || z < 3 || x > M - 4 || z > M - 4) return 0; for (int d = 1; d <= 3; d++) { if (score[i + d] > 0) s++; if (score[i - d] > 0) s++; if (score[i + d * M] > 0) s++; if (score[i - d * M] > 0) s++; } return s; }
        void Grow(Feat k, int s, int cx, int cz, float reach, float min, ref int big, ref float bigA, ref bool main)
        {
            int a = 0, b = 0; q[b++] = s; lab[s] = 1; float n = 0, sx = 0, sz = 0, sy = 0, dx = 0, dz = 0, top = -1e9f; int ti = s, olds = 0;
            while (a < b)
            {
                int i = q[a++], x = i & 127, z = i >> 7; n++; if (old[i]) olds++; sx += x; sz += z; sy += h[i]; if (k == Feat.Bay) { dx += dirX[i]; dz += dirZ[i]; } if (score[i] > top) { top = score[i]; ti = i; }
                if (k is Feat.Beach or Feat.Cliff) for (int r = 0; r < 16; r += 2) { int t = Math.Clamp(z + (int)(RZ[r] * 3.5f), 0, 127) * M + Math.Clamp(x + (int)(RX[r] * 3.5f), 0, 127); if (land[t] == 0) { dx += RX[r]; dz += RZ[r]; } }
                for (int d = 0; d < 8; d++) { int t = i + (d == 0 ? 1 : d == 1 ? -1 : d == 2 ? M : d == 3 ? -M : d == 4 ? M + 1 : d == 5 ? -M - 1 : d == 6 ? M - 1 : 1 - M); int tx = t & 127, tz = t >> 7; if (tx < 2 || tz < 2 || tx > M - 3 || tz > M - 3 || lab[t] > 0 || score[t] <= 0) continue; if ((tx - cx) * (tx - cx) + (tz - cz) * (tz - cz) > reach) continue; lab[t] = 1; q[b++] = t; }
            }
            if (n < min || k == Feat.Islet && olds > n * .5f) return; float mx = sx / n, mz = sz / n;
            if (k is not Feat.Islet and not Feat.Ridge) { float bd = 1e9f; for (int i = 0; i < b; i++) { int x = q[i] & 127, z = q[i] >> 7; float d = (x - mx) * (x - mx) + (z - mz) * (z - mz); if (d < bd) { bd = d; ti = q[i]; } } }          // the marker sits on the thing itself, even if it is a crescent
            if (k == Feat.Islet) { ti = q[0]; float bd = -1e9f; for (int i = 0; i < b; i++) if (h[q[i]] > bd) { bd = h[q[i]]; ti = q[i]; } if (n > bigA) { bigA = n; big = _bl.Count; } }
            float px = (ti & 127) - 63.5f, pz = (ti >> 7) - 63.5f; if (dx * dx + dz * dz < .01f) { dx = px; dz = pz; }
            _bl.Add(new Blob { X = px, Z = pz, Y = h[ti], Size = n, Dir = MathF.Atan2(dz, dx) });
        }

        void Match(Feat k, List<Feature> o)
        {
            foreach (var t in _tr) if (t.F.Kind == k) t.Missed++;
            var lv = Lv[(int)k]; int have = 0; foreach (var t in _tr) if (t.F.Kind == k) have++;
            foreach (var b in _bl)
            {
                Track m = null; float bd = MathF.Max(5, MathF.Sqrt(b.Size) * .9f); foreach (var t in _tr) { if (t.F.Kind != k || t.Missed == 0) continue; float d = MathF.Sqrt((t.F.X - b.X) * (t.F.X - b.X) + (t.F.Z - b.Z) * (t.F.Z - b.Z)); if (d < bd) { bd = d; m = t; } }
                if (m == null) { if (b.Size < lv[0] || have >= Most[(int)k]) continue; have++; _tr.Add(new Track { Seen = 1, F = new Feature { Kind = k, X = b.X, Y = b.Y, Z = b.Z, Size = b.Size, Dir = b.Dir, Level = 0, Id = _id++, Born = (float)_t } }); continue; }
                m.Missed = 0; m.Seen++; var f = m.F; f.X += (b.X - f.X) * .35f; f.Z += (b.Z - f.Z) * .35f; f.Y += (b.Y - f.Y) * .5f; f.Size += (b.Size - f.Size) * .5f; float dd = b.Dir - f.Dir; dd -= MathF.Round(dd / 6.2831853f) * 6.2831853f; f.Dir += dd * .3f;
                int l = 0; while (l < 5 && f.Size >= lv[l]) l++; if (l < f.Level && f.Size > lv[f.Level - 1] * .78f) l = f.Level;                              // it takes a real loss to lose a level
                if (m.Seen >= 2 && l < 1) l = 1; int from = f.Level;
                if (!m.Out) { if (m.Seen < 2) continue; f.Level = l; m.Out = true; o.Add(f); News.Add(new FeatNews { F = f, New = true }); } else if (l != from) { f.Level = l; if (l > from) News.Add(new FeatNews { F = f, From = from }); }
            }
            for (int i = _tr.Count - 1; i >= 0; i--) { var t = _tr[i]; if (t.F.Kind == k && t.Missed >= (t.Out ? 3 : 1)) { if (t.Out) o.Remove(t.F); _tr.RemoveAt(i); } }
            if (News.Count > 100) News.RemoveRange(0, 50);
        }

        // ---------------------------------------------------------------- where people put things
        /// <summary>A dry, cold, level place for something of this radius, as near (nx, nz) as chance allows; green ground preferred.</summary>
        public static bool FlatSpot(Field f, float nx, float nz, float radius, uint seed, out float x, out float z, float clear = 2)
        {
            var r = new Random01(seed * 2654435761u + 77); for (int i = 0; i < 5; i++) r.Next(); float best = -1e9f; x = nx; z = nz;
            for (int i = 0; i < 70; i++)
            {
                float d = 1 + 22f * MathF.Pow(i / 70f, 1.3f) * (.6f + .6f * r.Next()), a = r.Next() * 6.2832f, px = Math.Clamp(nx + MathF.Cos(a) * d, -60, 60), pz = Math.Clamp(nz + MathF.Sin(a) * d, -60, 60); if (i == 0) { px = nx; pz = nz; }
                int c = Field.At(Field.CX(px), Field.CX(pz)); float h = f.H[c]; if (h < f.SeaY + .3f || f.L[c] > .01f || f.E[c] > .1f || f.Pool[c] > .05f) continue; float lo = h, hi = h; bool ok = true;
                for (int k = 0; k < 8 && ok; k++) { float u = k * .7854f, g = f.Ground(px + MathF.Cos(u) * radius, pz + MathF.Sin(u) * radius); if (g < f.SeaY + .22f) ok = false; lo = MathF.Min(lo, g); hi = MathF.Max(hi, g); }
                if (!ok || hi - lo > .22f + radius * .42f) continue; if (f.HotNear(px, pz, clear + radius) < clear + radius) continue;
                float s = -d * .12f - (hi - lo) * 2.2f + MathF.Min(.5f, f.Life[c]) * 2 - (f.Life[c] > .7f ? .6f : 0) - f.Fresh[c] * 2; if (s > best) { best = s; x = px; z = pz; }
            }
            return best > -1e8f;
        }
        /// <summary>A place on land right at the water. dir faces the sea. sheltered: prefers calm water with land around it.</summary>
        public static bool ShoreSpot(Field f, float nx, float nz, uint seed, out float x, out float z, out float dir, bool sheltered = false)
        {
            var r = new Random01(seed * 2654435761u + 991); for (int i = 0; i < 5; i++) r.Next(); float best = -1e9f; x = nx; z = nz; dir = 0; float turn = r.Next() * 6.2832f;
            for (int i = 0; i < 32; i++)
            {
                // march from inland outwards, or from the sea inwards, until the waterline
                float a = turn + i * .19635f, cx = MathF.Cos(a), cz = MathF.Sin(a); bool was = f.Ground(nx, nz) > f.SeaY + .12f; for (float d = .5f; d < 34; d += .5f)
                {
                    float px = nx + cx * d, pz = nz + cz * d; if (MathF.Abs(px) > 61 || MathF.Abs(pz) > 61) break; bool ld = f.Ground(px, pz) > f.SeaY + .12f; if (ld == was) continue; was = ld;
                    float lx = ld ? px : px - cx * .5f, lz = ld ? pz : pz - cz * .5f; int c = Field.At(Field.CX(lx + (ld ? -cx : cx)), Field.CX(lz + (ld ? -cz : cz))); if (!f.Open[c]) continue; if (f.HotNear(lx, lz, 3) < 3) continue;
                    float ox = 0, oz = 0; int seas = 0; for (int k = 0; k < 16; k++) { float g = f.Ground(lx + RX[k] * 3, lz + RZ[k] * 3); if (g < f.SeaY - .1f) { ox += RX[k]; oz += RZ[k]; seas++; } } if (seas == 0) continue;
                    float s = -d * .1f - f.Slope(lx, lz) * 1.5f + r.Next() * .6f + (sheltered ? (8 - seas) * .25f : 0); if (s > best) { best = s; x = lx; z = lz; dir = MathF.Atan2(oz, ox); }
                }
            }
            return best > -1e8f;
        }
        public static bool SeaSpot(Field f, float nx, float nz, uint seed, out float x, out float z, float depth = .8f)
        {
            var r = new Random01(seed * 2654435761u + 13); for (int i = 0; i < 5; i++) r.Next(); x = nx; z = nz;
            for (int i = 0; i < 90; i++) { float d = i * .35f, a = r.Next() * 6.2832f, px = Math.Clamp(nx + MathF.Cos(a) * d, -62, 62), pz = Math.Clamp(nz + MathF.Sin(a) * d, -62, 62); int c = Field.At(Field.CX(px), Field.CX(pz)); if (f.Open[c] && f.H[c] < f.SeaY - depth && f.L[c] < .01f) { x = px; z = pz; return true; } }
            return false;
        }
    }
}
