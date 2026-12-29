// Everybody. People, their houses and boats, and every animal: the rules say where, this gives them bodies, legs, moods and somewhere to sit.
// Nothing here changes the game. Bodies are pooled and everything is drawn through Models.Put, so a full village costs a handful of draw calls.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace NLS
{
    public sealed class Folks : MonoBehaviour, IView
    {
        public static Folks I;
        // ---- for the UI: gifts arc from where they were left to the counter
        /// <summary>World position gifts fly to. Null: where Ui.I.CounterPos says, or the top left of the picture.</summary>
        public static Func<Vector3> Counter;
        /// <summary>A gift has reached the counter: model name, value.</summary>
        public static event Action<string, double> Landed;
        public static int Drawn;                                    // bodies this frame

        const float D2R = Mathf.Deg2Rad; Game g; Field f; float T, dt, night; int tier = 2; Camera cam; Vector3 eye; readonly Plane[] fr = new Plane[6]; static readonly Quaternion No = Quaternion.identity;
        static Quaternion X(float a) => Quaternion.AngleAxis(a, Vector3.right); static Quaternion Y(float a) => Quaternion.AngleAxis(a, Vector3.up); static Quaternion Z(float a) => Quaternion.AngleAxis(a, Vector3.forward);
        static float S(float a) => Mathf.Sin(a); static float Ease(float x) { x = Mathf.Clamp01(x); return x * x * (3 - 2 * x); } static float Rn(ref uint s) { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s & 0xFFFFFF) / 16777216f; }
        float Gr(float x, float z) => f.Ground(x, z); float Sea => f.SeaY; static float YawOf(float x, float z) => Mathf.Atan2(x, z) * Mathf.Rad2Deg;

        void Awake() { I = this; }
        void OnEnable() { Fx.Startle += Startle; } void OnDisable() { Fx.Startle -= Startle; }
        public void Begin(Game game) { OnReset(game); }
        public void OnQuality(int t) { tier = t; wildDue = 0; farAt = t switch { 0 => 0, 1 => 26, 2 => 48, _ => 80 }; }
        public void OnReset(Game game) { g = game; f = g.F; folk.Clear(); homes.Clear(); wild.Clear(); gifts.Clear(); boats.Clear(); beached.Clear(); wildDue = 0; whaleIn = 30; lastAct = g.Act; settle = true; lidL = lidR = 0; }
        bool settle; int lastAct;

        // ==================================================================== one body
        enum Way : byte { Walk, Trot, Bird, Flit, Swim, Drift, Scuttle, Crawl, Hen }
        sealed class Body
        {
            public Model M; public string Name; public Way Way; public Vector3 P, V; public float Yaw, Step, Go, Seed, Born = -1000, High, Act, ActFor, Wait, Size = 1, Roll, Pitch, Sit, Fold = 1, Flap; public int Do, Stamp, Home = -1; public uint R; public bool Gone, Scared, Fled, InSea, Boat;
            public float HX, HZ, HR, TX, TZ, TY;     // where a wild one lives and where it is going
        }
        readonly Dictionary<int, Body> folk = new(); readonly List<int> dead = new(); int stamp;
        static Way WayOf(string n) => n switch { "gull" or "parrot" => Way.Bird, "butterfly" => Way.Flit, "goat" => Way.Trot, "chicken" => Way.Hen, "crab" or "vent_crab" => Way.Scuttle, "turtle" or "seal" => Way.Crawl, "fish1" or "fish2" or "dolphin" or "whale" or "manta" or "anglerfish" or "lamp_shrimp" or "squid" => Way.Swim, "jelly" => Way.Drift, _ => Way.Walk };
        static float SizeOf(string n) => n switch { "gull" => 1.15f, "parrot" => .95f, "butterfly" => 1.1f, "goat" => 1.05f, "turtle" => .95f, "crab" => .7f, "chicken" => .85f, "whale" => .62f, "dolphin" => .9f, "manta" => .8f, "fish1" or "fish2" => .85f, "anglerfish" => 1.5f, "jelly" => 1.5f, "squid" => 1.4f, "lamp_shrimp" => 1.1f, "seal" => .9f, _ => 1.12f };
        Body New(string n, float x, float z, uint seed) { var m = Models.Get(n); return new Body { Name = n, M = m, Way = WayOf(n), P = new Vector3(x, Mathf.Max(Gr(x, z), Sea), z), R = seed * 2654435761u | 1, Seed = seed * .61803399f % 1, Size = SizeOf(n), TX = x, TZ = z, HX = x, HZ = z, Yaw = seed * 77 % 360 }; }
        bool Sees(Vector3 p, float r) { for (int i = 0; i < 5; i++) if (fr[i].GetDistanceToPoint(p) < -r) return false; return true; }

        void Show(Body b, Vector3 p, Quaternion q, float glow = 0)
        {
            if (!b.M.Ok || !Sees(p, b.M.Bounds.extents.magnitude * b.Size + 2)) { ClearQ(); return; }
            float age = T - b.Born, s = b.Size * (1 + grow * (b.Name is "whale" or "manta" or "ferry" ? .12f : b.Name is "boat" or "dolphin" ? .3f : .45f)); if (age < .6f) { float k = Mathf.Max(.01f, 1 - Mathf.Exp(-8 * age) * Mathf.Cos(12 * age)); s *= k; } if (b.Gone) s *= Mathf.Clamp01(1 - b.Act);
            Models.Put(b.M, Matrix4x4.TRS(p, q, new Vector3(s, s, s)), new Vector4(1, 1, 1, -1000), new Vector4(1e9f, b.Seed, glow, 1e9f), 0, Off_(p, farAt)); Drawn++;
        }
        float farAt = 48, grow; /* 0 near .. 1 far: small folk are drawn a little bigger from far away, so they can still be read */ bool Off_(Vector3 p, float d) { p -= eye; return p.sqrMagnitude > d * d; }      // far away the light version of the model will do
        static void ClearQ() { for (int i = 1; i < Models.Q.Length; i++) Models.Q[i] = No; }
        // How a hull lies on the waves: its height and tilt from four places round it.
        static float Ride(float x, float z, float yaw, float half, out Quaternion tilt)
        {
            float s = S(yaw * D2R) * half, c = Mathf.Cos(yaw * D2R) * half, a = NLS.Sea.Height(x + s, z + c), b = NLS.Sea.Height(x - s, z - c), rt = NLS.Sea.Height(x + c * .6f, z - s * .6f), l = NLS.Sea.Height(x - c * .6f, z + s * .6f); tilt = Quaternion.Euler(-Mathf.Atan2(a - b, 2 * half) / D2R, yaw, Mathf.Atan2(rt - l, 1.2f * half) / D2R * .8f); return (a + b + rt + l) * .25f;
        }
        // Moves over the ground towards a place with a soft start and stop, and turns the nose where it goes.
        float Head(Body b, float x, float z, float speed, float turn)
        {
            float dx = x - b.P.x, dz = z - b.P.z, d = Mathf.Sqrt(dx * dx + dz * dz), want = Mathf.Min(speed, d * 3.5f); float k = 1 - Mathf.Exp(-dt * 7); float vx = d > .01f ? dx / d * want : 0, vz = d > .01f ? dz / d * want : 0; b.V.x += (vx - b.V.x) * k; b.V.z += (vz - b.V.z) * k; b.P.x += b.V.x * dt; b.P.z += b.V.z * dt;
            float v = Mathf.Sqrt(b.V.x * b.V.x + b.V.z * b.V.z); if (v > .08f) { float to = YawOf(b.V.x, b.V.z), was = b.Yaw; b.Yaw = Mathf.LerpAngle(b.Yaw, to, 1 - Mathf.Exp(-dt * turn)); b.Roll = Mathf.Lerp(b.Roll, Mathf.Clamp(Mathf.DeltaAngle(was, b.Yaw) / Mathf.Max(dt, .001f) * .12f, -35, 35), dt * 4); } else b.Roll = Mathf.Lerp(b.Roll, 0, dt * 4); return v;
        }
        void Face(Body b, float x, float z, float turn = 6) { b.Yaw = Mathf.LerpAngle(b.Yaw, YawOf(x - b.P.x, z - b.P.z), 1 - Mathf.Exp(-dt * turn)); }

        // ==================================================================== people
        void Person(Body b, Folk w)
        {
            float speed = Mathf.Max(w.Speed, .6f) * (w.Mood == 1 ? 2.7f : 1.25f), far = Mathf.Abs(w.X - b.P.x) + Mathf.Abs(w.Z - b.P.z); if (far > 9) { b.P.x = w.X; b.P.z = w.Z; b.Born = T; }     // the rules moved them a long way: they arrive with a pop rather than sliding across the island
            float v = Head(b, w.X, w.Z, speed + far, 9), gy = Gr(b.P.x, b.P.z), top = gy + Mathf.Max(0, f.L[Field.At(Field.CX(b.P.x), Field.CX(b.P.z))]); bool sea = gy < Sea - .22f; if (sea != b.InSea) { b.InSea = sea; Living.Tell("splash", new Vector3(b.P.x, Sea, b.P.z), .35f); }
            float go = Mathf.Clamp01(v / .55f); b.Go = Mathf.Lerp(b.Go, go, 1 - Mathf.Exp(-dt * 10)); b.Step += v / (.30f * b.Size) * dt * Mathf.PI * .5f + dt * b.Go * 1.5f; int mood = w.Mood; var vent = Vent(b.P);
            if (mood == 1) b.Fled = true; if (mood is 0 or 4) b.Fled = false;
            // what to do with yourself when there is nothing to do
            b.ActFor -= dt; if (b.ActFor < 0) { b.Do = b.Go > .3f ? 0 : 1 + (int)(Rn(ref b.R) * 5.99f); b.Act = 0; b.ActFor = b.Do is 1 or 2 ? 2.2f : 1.6f + 3 * Rn(ref b.R); if (Rn(ref b.R) < .4f) b.Do = 0; } b.Act += dt;
            float still = 1 - b.Go, st = b.Step, t = T + b.Seed * 20, y = Mathf.Max(top, sea ? Sea - .40f * b.Size : gy), roll = S(st) * 5 * b.Go, pitch = 4 * b.Go, hop = Mathf.Abs(S(st)) * .075f * b.Go; float leg = S(st) * 38 * b.Go, aL = -S(st) * 34 * b.Go, aR = -aL, aLz = 0, aRz = 0, hx = 0, hy = S(t * .6f) * 22 * still + S(t * .23f) * 14 * still, hz = -roll * .5f; float sit = 0;
            if (sea) mood = 5;
            Site chair = null; if (still > .9f && !sea && mood is 0 or 2 && b.Go < .1f) chair = Seat(b, w); bool own = false; if (chair == null && b.Fled && mood == 2 && still > .9f && !sea) { own = true; }
            switch (mood)
            {
                case 5 when sea: { float c = t * 4.2f; aL = -100 - S(c) * 80; aR = -100 + S(c) * 80; pitch = 12 * b.Go; hop = S(t * 2.1f) * .03f; leg = S(c * 1.6f) * 20; hx = -8; if (Rn(ref b.R) < dt * .5f) Living.Tell("splash", new Vector3(b.P.x, Sea, b.P.z), .12f); break; }
                case 1: { aL = -172 + S(st) * 7; aR = -172 - S(st) * 7; pitch = 9; hop *= 1.4f; break; }                 // luggage over the head and off
                case 3: { float c = Mathf.Abs(S(t * 5.2f)); hop = c * c * .22f; aL = -160 - S(t * 10) * 16; aR = -160 + S(t * 10) * 16; aLz = 26; aRz = -26; leg = (1 - c) * 10; hx = -14; Face(b, vent.x, vent.z); break; }
                case 2: { Face(b, vent.x, vent.z); hx = -12 - 6 * S(t * .7f); hy = S(t * .9f) * 10; if (b.Do is 1 or 2) { aR = -118 + S(b.Act * 5) * 5; aRz = 6; } else if (b.Do == 3) { aL = -128; aR = -128; aLz = 26; aRz = -26; } else { float c = S(t * 9) * (b.Do == 4 ? 1 : 0); aL = -40 + c * 14; aR = -40 - c * 14; aLz = 16; aRz = -16; } break; }
                case 4: { float c = S(t * 3.4f); pitch = 24 + c * 13; aL = aR = -78 - c * 46; hx = 8; break; }          // hoeing
                default:
                    if (still > .5f) switch (b.Do)
                        {
                            case 1: aR = -150; aRz = -26 + S(b.Act * 11) * 22; hz = 5; break;                             // hello
                            case 2: hop = Mathf.Abs(S(b.Act * 6)) * .10f * Mathf.Clamp01(2 - b.Act); aL = aR = -30; aLz = -30; aRz = 30; break;
                            case 3: aR = -140; aRz = 22 + S(b.Act * 14) * 6; hx = 8; hz = -8; break;                    // a scratch
                            case 4: aL = aR = -52; aLz = 38; aRz = -38; hy += 10 * S(b.Act); break;                      // arms folded, thinking about it
                            case 5: hx = 26; pitch = 7; break;                                                          // looking at a small thing on the ground
                            default: aLz = -4 + S(t * 1.6f) * 2; aRz = -aLz; break;
                        }
                    break;
            }
            if (chair != null) { sit = 1; b.P.x = Mathf.Lerp(b.P.x, chair.X, dt * 5); b.P.z = Mathf.Lerp(b.P.z, chair.Z, dt * 5); b.Yaw = Mathf.LerpAngle(b.Yaw, chair.Rot * Mathf.Rad2Deg, dt * 6); } else if (own) sit = 1; b.Sit = Mathf.Lerp(b.Sit, sit, 1 - Mathf.Exp(-dt * 6)); float si = b.Sit;
            if (si > .02f) { leg = Mathf.Lerp(leg, 0, si); pitch = Mathf.Lerp(pitch, -20, si); hop = Mathf.Lerp(hop, .20f, si); roll *= 1 - si; if (b.Do != 1 || mood == 2) { aL = Mathf.Lerp(aL, -35, si * .8f); aR = Mathf.Lerp(aR, b.Do == 2 ? -110 : -35, si * .8f); } }
            float breath = S(t * 2.1f) * .010f * still; var q = Quaternion.Euler(pitch, b.Yaw, roll); var p = new Vector3(b.P.x, y + hop + breath, b.P.z); b.P.y = p.y; var Q = Models.Q;
            Q[Limb.LegL] = X(Mathf.Lerp(-leg, -82, si)); Q[Limb.LegR] = X(Mathf.Lerp(leg, -82, si)); Q[Limb.ArmL] = Z(-7 + aLz) * X(aL); Q[Limb.ArmR] = Z(7 + aRz) * X(aR); Q[Limb.Head] = Quaternion.Euler(hx + pitch * -.5f, hy, hz); Show(b, p, q);
            if (own && si > .2f) Models.Put(Models.Get("deckchair"), new Vector3(b.P.x, y, b.P.z), Quaternion.Euler(0, b.Yaw, 0), .95f * Ease(si));
            if (w.Mood == 1 && !own) { var lg = Models.Get("luggage"); if (lg.Ok) Models.Put(lg, p + q * new Vector3(0, .80f * b.Size, .02f), Quaternion.Euler(pitch + S(st * 2) * 5, b.Yaw + 90, S(st) * 9), .42f); }
        }
        Site Seat(Body b, Folk w)
        {
            if (b.Home >= 0) { for (int i = 0; i < g.Sites.Count; i++) { var s = g.Sites[i]; if (s.Id == b.Home) { if (!s.Away && Near(s.X, s.Z, w.X, w.Z, 2.6f)) return s; break; } } b.Home = -1; }
            if (b.Do == 0 || ((stamp + (int)(b.Seed * 64)) & 63) != 0) return null;
            for (int i = 0; i < g.Sites.Count; i++) { var s = g.Sites[i]; if (s.Model is not ("deckchair" or "bench_lava") || s.Away || s.Grow < 1 || !Near(s.X, s.Z, w.X, w.Z, 2.2f)) continue; bool full = false; foreach (var o in folk.Values) if (o.Home == s.Id) full = true; if (!full) { b.Home = s.Id; return s; } } return null;
        }
        static bool Near(float ax, float az, float bx, float bz, float r) { ax -= bx; az -= bz; return ax * ax + az * az < r * r; }
        Vector3 Vent(Vector3 p) { var best = Vector3.zero; float d = 1e9f; for (int i = 0; i < g.Vents.Count; i++) { var v = g.Vents[i]; float q = (v.X - p.x) * (v.X - p.x) + (v.Z - p.z) * (v.Z - p.z); if (v.Open && q < d) { d = q; best = new Vector3(v.X, v.Y, v.Z); } } return best; }

        // Seated in a canoe, two paddles, one song.
        void Canoe(Body b, Folk w)
        {
            float far = Mathf.Abs(w.X - b.P.x) + Mathf.Abs(w.Z - b.P.z); if (far > 12) { b.P.x = w.X; b.P.z = w.Z; } float v = Head(b, w.X, w.Z, w.Speed * 1.2f + far, 3); b.Step += dt * (1.6f + v * 1.2f); float y = Mathf.Max(Ride(b.P.x, b.P.z, b.Yaw, 1.3f, out var q) - .02f, Gr(b.P.x, b.P.z) + .06f); q *= Quaternion.Euler(-v * .8f, 0, b.Roll * .3f + S(T * 1.1f + b.Seed * 7) * 2); var p = new Vector3(b.P.x, y, b.P.z); b.P.y = y; if (!Sees(p, 3)) return;
            float cs = 1 + .3f * grow; Models.Put(Models.Get("canoe"), p, q, cs); float s = S(b.Step * 2.2f), side = S(b.Step * .28f) > 0 ? 1 : -1; if (s > .97f && v > .5f) Living.Tell("splash", p + q * new Vector3(side * .5f, 0, .2f), .1f); var Q = Models.Q;
            for (int k = 0; k < 2; k++) { var m = k == 0 ? b.M : Models.Get(b.Seed < .5f ? "villager2" : "child"); float a = -62 + (k == 0 ? s : -s * .8f) * 34; Q[Limb.ArmL] = Z(side * 14) * X(a); Q[Limb.ArmR] = Z(side * 14) * X(a - 12); Q[Limb.LegL] = Q[Limb.LegR] = X(-84); Q[Limb.Head] = Quaternion.Euler(-4, S(T * .7f + k * 2 + b.Seed * 9) * 24, 0); Models.Put(m, p + q * new Vector3(0, .02f, k == 0 ? .42f : -.45f) * cs, q * X(6 + (k == 0 ? s : -s) * 7), cs); Drawn++; }
        }

        // Canoes stay on the sand where they came in. The oldest is taken home when there are too many; lava sends them all off.
        struct Beached { public float X, Z, Yaw, Born; } readonly List<Beached> beached = new();
        void Beach(float x, float z, float yaw)
        {
            float dx = S(yaw * D2R), dz = Mathf.Cos(yaw * D2R); for (int k = 0; k < 14 && Gr(x + dx * .9f, z + dz * .9f) < Sea + .28f; k++) { x += dx * .3f; z += dz * .3f; } for (int i = 0; i < beached.Count; i++) if (Near(beached[i].X, beached[i].Z, x, z, 1.5f)) { x -= dz * 1.5f; z += dx * 1.5f; } if (beached.Count > 6) beached.RemoveAt(0); beached.Add(new Beached { X = x, Z = z, Yaw = yaw + 14 * S(x * 7), Born = T });
        }
        void Canoes()
        {
            if (settle && g.People > 2 && g.Act < 5) for (uint k = 0; k < Mathf.Min(4, 1 + g.People / 6); k++) { float sx = 0, sz = 0; if (g.Sites.Count > 0) { var s = g.Sites[(int)k * 3 % g.Sites.Count]; sx = s.X; sz = s.Z; } if (Shape.ShoreSpot(f, sx, sz, k * 977 + 13, out float x, out float z, out float dir, true)) Beach(x + Mathf.Cos(dir) * .8f, z + Mathf.Sin(dir) * .8f, YawOf(-Mathf.Cos(dir), -Mathf.Sin(dir))); }
            for (int i = beached.Count - 1; i >= 0; i--)
            {
                var c = beached[i]; if (f.L[Field.At(Field.CX(c.X), Field.CX(c.Z))] > .04f) { beached.RemoveAt(i); continue; } float s = S(c.Yaw * D2R) * 1.2f, w = Mathf.Cos(c.Yaw * D2R) * 1.2f, a = Gr(c.X + s, c.Z + w), b = Mathf.Max(Gr(c.X - s, c.Z - w), Sea - .12f), y = Mathf.Max((a + b) * .5f, Gr(c.X, c.Z)); if (Sees(new Vector3(c.X, y, c.Z), 2)) Models.Put(Models.Get("canoe"), new Vector3(c.X, y + .07f, c.Z), Quaternion.Euler(-Mathf.Atan2(a - b, 2.4f) / D2R, c.Yaw, -5), 1);
            }
        }

        // ==================================================================== animals
        void Bird(Body b, float x, float z, bool resting, float cruise, float speed)
        {
            float gx = Gr(b.P.x, b.P.z), ground = Mathf.Max(gx, Sea), d = Mathf.Abs(x - b.P.x) + Mathf.Abs(z - b.P.z); bool down = resting && d < 5 && !b.Scared; float aim = down && d < 2.2f ? ground : ground + (down ? 1.5f : cruise) + S(T * .6f + b.Seed * 9) * .6f;
            float v = Head(b, x, z, b.High < .1f && down && d < .6f ? .3f : speed, 3); float was = b.P.y; b.P.y = Mathf.MoveTowards(b.P.y, aim, dt * (aim > b.P.y ? 3.2f : 2.6f) * Mathf.Clamp(Mathf.Abs(aim - b.P.y), .25f, 1.6f)); if (b.P.y < ground) b.P.y = ground; b.High = b.P.y - ground; float air = Ease(b.High * 3), climb = (b.P.y - was) / Mathf.Max(dt, .001f);
            b.Fold = Mathf.Lerp(b.Fold, 1 - air, 1 - Mathf.Exp(-dt * 7)); float beat = b.Name == "parrot" ? 15 : climb > .3f ? 11 : 8, glide = b.Name == "parrot" ? 1 : Mathf.Clamp01(S(T * .7f + b.Seed * 12) * 2.5f + .6f + climb); b.Step += dt * beat; b.Go = Mathf.Lerp(b.Go, glide, dt * 3); float flap = S(b.Step) * 42 * b.Go + 6; var Q = Models.Q; float t = T + b.Seed * 30;
            if (b.Fold > .02f && b.ActFor < T) { b.ActFor = T + 1.2f + 3 * Rn(ref b.R); b.Do = (int)(Rn(ref b.R) * 4); b.Act = T; } float a = T - b.Act, peck = b.Do == 1 && a < .8f ? S(a / .8f * Mathf.PI) * 58 : 0, look = b.Do switch { 2 => 48, 3 => -40, _ => 0 } * Mathf.Clamp01(a * 9);
            float wing = Mathf.Lerp(-flap, 76, b.Fold); Q[Limb.WingL] = Z(wing) * Y(b.Fold * -22); Q[Limb.WingR] = Z(-wing) * Y(b.Fold * 22); Q[Limb.Head] = Quaternion.Euler(peck + (1 - b.Fold) * 8, look * b.Fold, 0); Q[Limb.LegL] = Q[Limb.LegR] = X((1 - b.Fold) * 80); Q[Limb.Tail] = X(S(t * 3) * 6 - 10 * Mathf.Clamp(climb, -1, 1));
            float ph = Mathf.Lerp(-climb * 9 - 2, b.Do == 1 && a < .8f ? peck * .3f : 0, b.Fold); Show(b, b.P + Vector3.up * (S(b.Step + 1.4f) * .05f * air * b.Go + b.Fold * Mathf.Abs(S(v * T * 9)) * .04f * Mathf.Clamp01(v)), Quaternion.Euler(ph, b.Yaw, -b.Roll * air));
        }
        void Goat(Body b, float x, float z, float speed, bool hen)
        {
            float far = Mathf.Abs(x - b.P.x) + Mathf.Abs(z - b.P.z); if (far > 12) { b.P.x = x; b.P.z = z; } float v = Head(b, x, z, speed + Mathf.Max(0, far - 2), 6), y = Gr(b.P.x, b.P.z); b.Go = Mathf.Lerp(b.Go, Mathf.Clamp01(v / .5f), dt * 8); b.Step += (v / (hen ? .16f : .32f) + b.Go) * dt * 2.4f; b.ActFor -= dt; if (b.ActFor < 0) { b.ActFor = 2 + 4 * Rn(ref b.R); b.Do = (int)(Rn(ref b.R) * 4); b.Act = 0; } b.Act += dt; float st = b.Step, l = S(st) * 34 * b.Go, still = 1 - b.Go, t = T + b.Seed * 20; var Q = Models.Q;
            float graze = b.Do is 1 or 2 ? Ease(b.Act * 2) * still : 0; Q[Limb.LegL] = Q[Limb.ArmR] = X(l); Q[Limb.LegR] = Q[Limb.ArmL] = X(-l); if (hen) { Q[Limb.LegL] = X(l); Q[Limb.LegR] = X(-l); } Q[Limb.Head] = Quaternion.Euler(hen ? graze * (45 + S(t * 11) * 25) + S(st * 2) * 14 * b.Go : graze * 62 + S(t * 6) * 4 * graze + S(st) * 5 * b.Go, b.Do == 3 ? S(b.Act * 2) * 45 * still : 0, 0); Q[Limb.Tail] = Quaternion.Euler(0, S(t * 9) * 24, 0);
            f.Normal(b.P.x, b.P.z, out float nx, out float ny, out float nz); var up = Vector3.Slerp(Vector3.up, new Vector3(nx, ny, nz), .6f); b.P.y = y + Mathf.Abs(S(st)) * .07f * b.Go; if (y > Sea - .05f) Show(b, b.P, Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(-S(st + .7f) * 5 * b.Go, b.Yaw, 0));
        }
        void Turtle(Body b, float x, float z, float speed)
        {
            float far = Mathf.Abs(x - b.P.x) + Mathf.Abs(z - b.P.z); if (far > 14) { b.P.x = x; b.P.z = z; } float gy = Gr(b.P.x, b.P.z); bool sea = gy < Sea - .35f; float v = Head(b, x, z, speed * (sea ? 1.6f : .8f), sea ? 2.5f : 1.6f), y = sea ? Mathf.Max(gy + .25f, Sea - .16f + S(T + b.Seed * 9) * .05f) : gy; if (b.InSea != sea) { b.InSea = sea; Living.Tell("splash", new Vector3(b.P.x, Sea, b.P.z), .3f); } b.P.y = Mathf.Lerp(b.P.y, y, 1 - Mathf.Exp(-dt * 5)); b.Step += dt * (sea ? 2.4f : 3.4f) * Mathf.Clamp(v * 2, .15f, 1.4f); float s = S(b.Step), heave = Mathf.Max(0, s), go = Mathf.Clamp01(v * 3); var Q = Models.Q;
            if (b.Name == "seal") { Q[Limb.FinL] = Y(-s * 22 * go) * Z(-20 - 10 * s); Q[Limb.FinR] = Y(s * 22 * go) * Z(20 + 10 * s); Q[Limb.Head] = Quaternion.Euler(-8 + S(T * .9f + b.Seed * 7) * 8, S(T * .5f + b.Seed * 9) * 30, 0); Q[Limb.Tail] = X(S(T * 2) * 10 * (.3f + go)); }
            else if (sea) { Q[Limb.FinL] = Z(s * 38); Q[Limb.FinR] = Z(-s * 38); Q[Limb.LegL] = Y(s * 14); Q[Limb.LegR] = Y(-s * 14); Q[Limb.Head] = X(-10 + S(T * .7f) * 8); }
            else { Q[Limb.FinL] = Quaternion.Euler(0, s * 34 * go, -8 * heave); Q[Limb.FinR] = Quaternion.Euler(0, -s * 34 * go, 8 * heave); Q[Limb.LegL] = Y(-s * 18 * go); Q[Limb.LegR] = Y(s * 18 * go); Q[Limb.Head] = Quaternion.Euler(-6 - 10 * heave * go, S(T * .4f + b.Seed * 9) * 18, 0); if (go > .5f && s > .98f) Living.Tell("sand", b.P, .3f); }
            f.Normal(b.P.x, b.P.z, out float nx, out float ny, out float nz); var up = sea ? Vector3.up : new Vector3(nx, ny, nz); Show(b, b.P + Vector3.up * (sea ? 0 : heave * .04f * go), Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(sea ? 0 : -heave * 6 * go, b.Yaw, sea ? -b.Roll * .5f : 0));
        }
        void Swimmer(Body b, float x, float y, float z, float speed, float turn = 2.5f)
        {
            float v = Head(b, x, z, speed, turn), was = b.P.y; b.P.y = Mathf.Lerp(b.P.y, y, 1 - Mathf.Exp(-dt * 1.4f)); float climb = Mathf.Clamp((b.P.y - was) / Mathf.Max(dt, .001f), -2, 2); b.Step += dt * (b.Name is "fish1" or "fish2" ? 7 + v * 6 : b.Name == "whale" ? 1.1f : b.Name == "manta" ? 1.5f : 3.2f); float s = S(b.Step), t = T + b.Seed * 20; var Q = Models.Q; float glow = 0; var q = Quaternion.Euler(-climb * 22, b.Yaw, -b.Roll * .7f);
            switch (b.Name)
            {
                case "whale": Q[Limb.Tail] = X(s * 16); Q[Limb.FinL] = Z(S(t * .8f) * 14); Q[Limb.FinR] = Z(-S(t * .8f) * 14); break;
                case "dolphin": Q[Limb.Tail] = X(s * 24); Q[Limb.FinL] = Z(s * 10); Q[Limb.FinR] = Z(-s * 10); break;
                case "manta": Q[Limb.FinL] = Z(s * 26); Q[Limb.FinR] = Z(-s * 26); Q[Limb.Tail] = Quaternion.Euler(S(t) * 8, S(t * .7f) * 12, 0); q *= Quaternion.Euler(S(b.Step - .8f) * 4, 0, 0); break;
                case "anglerfish": Q[Limb.Jaw] = X(8 + Mathf.Max(0, S(t * .9f)) * 18); Q[Limb.Tail] = Y(s * 20); Q[Limb.FinL] = Y(S(t * 6) * 22); Q[Limb.FinR] = Y(-S(t * 6) * 22); Q[Limb.Light] = Quaternion.Euler(S(t * 1.6f) * 12, 0, S(t * 1.1f) * 12); break;
                case "squid": { float k = Mathf.Pow(Mathf.Max(0, S(t * 1.5f)), 3); Q[Limb.ArmL] = Y(-10 + k * 9) * X(S(t * 2) * 6); Q[Limb.ArmR] = Y(10 - k * 9) * X(-S(t * 2) * 6); Q[Limb.FinL] = Z(S(t * 6) * 24); Q[Limb.FinR] = Z(-S(t * 6) * 24); q *= Y(180); break; }     // squid go backwards
                case "lamp_shrimp": Q[Limb.Tail] = X(12 + s * 16); Q[Limb.LegL] = X(S(t * 12) * 20); Q[Limb.LegR] = X(-S(t * 12) * 20); Q[Limb.Light] = X(S(t * 2) * 14); break;
                default: Q[Limb.Tail] = Y(s * 26); Q[Limb.FinL] = Y(S(t * 8) * 20); Q[Limb.FinR] = Y(-S(t * 8) * 20); q *= Y(-s * 5); break;
            }
            Show(b, b.P, q, glow);
        }
        void Jelly(Body b, float x, float y, float z) { float t = T * 1.3f + b.Seed * 20, k = Mathf.Pow(Mathf.Max(0, S(t)), 2); b.P.x = Mathf.Lerp(b.P.x, x, dt * .25f); b.P.z = Mathf.Lerp(b.P.z, z, dt * .25f); b.P.y = Mathf.Lerp(b.P.y, y + S(t - .9f) * .35f, dt * 1.5f); Models.Q[Limb.Tail] = Quaternion.Euler(S(t * .6f) * 9, 0, S(t * .5f + 2) * 9); float s = b.Size; b.Size = s * (1 + .10f * k); Show(b, b.P, Quaternion.Euler(S(T * .4f + b.Seed * 9) * 9, b.Yaw + T * 6, S(T * .33f + b.Seed * 5) * 9), .25f * k); b.Size = s; }
        void Crab(Body b, float x, float z)
        {
            float v = Head(b, x, z, b.Scared ? 2.6f : 1.1f, 0), y = Gr(b.P.x, b.P.z), t = T + b.Seed * 20; b.Yaw = Mathf.LerpAngle(b.Yaw, YawOf(b.V.x, b.V.z) + 90, v > .1f ? dt * 5 : 0); b.Step += v * dt * 22; float s = S(b.Step) * Mathf.Clamp01(v * 2); bool wave = v < .1f && S(t * .5f) > .55f; var Q = Models.Q; Q[Limb.LegL] = Z(s * 16); Q[Limb.LegR] = Z(s * 16); Q[Limb.ArmL] = X(wave ? -40 + S(t * 9) * 22 : -6); Q[Limb.ArmR] = X(wave ? -40 - S(t * 9) * 22 : -6);
            b.P.y = y; if (f.L[Field.At(Field.CX(b.P.x), Field.CX(b.P.z))] < .02f) Show(b, b.P + Vector3.up * Mathf.Abs(s) * .02f, Quaternion.Euler(0, b.Yaw, s * 3));
        }
        void Butterfly(Body b)
        {
            float t = T * .5f + b.Seed * 50, x = b.HX + S(t * 1.1f) * b.HR + S(t * 3.7f) * .7f, z = b.HZ + Mathf.Cos(t * .83f) * b.HR + S(t * 4.3f) * .7f, y = Mathf.Max(Gr(x, z), Sea) + 1.1f + .6f * S(t * 5.1f) + b.Seed; var p = new Vector3(x, y, z); var d = p - b.P; if (d.x * d.x + d.z * d.z > 1e-5f) b.Yaw = Mathf.LerpAngle(b.Yaw, YawOf(d.x, d.z), dt * 6); b.P = p; b.Step += dt * 19; float w = 18 + 52 * Mathf.Abs(S(b.Step)); Models.Q[Limb.WingL] = Z(-w); Models.Q[Limb.WingR] = Z(w); Show(b, p, Quaternion.Euler(-14, b.Yaw, 0));
        }

        // Who Folk entries turn into, by what they are.
        void Walkers()
        {
            stamp++; for (int i = 0; i < g.Folk.Count; i++)
            {
                var w = g.Folk[i]; if (w.Model == null) continue; if (!folk.TryGetValue(w.Id, out var b) || b.Name != w.Model)
                {
                    folk[w.Id] = b = New(w.Model, w.X, w.Z, (uint)w.Id + 11); b.Born = settle ? -1000 : T; if (b.Way == Way.Bird && !settle) { b.P += new Vector3(-9, 7, -7); b.Born = -1000; b.Fold = 0; }      // the first gull comes down out of the sky
                }
                b.Stamp = stamp; float dx = w.TX - w.X, dz = w.TZ - w.Z; bool rest = dx * dx + dz * dz < .3f;
                if (g.Act == 5 && b.Way is Way.Swim or Way.Drift) { float y = Mathf.Max(Gr(b.P.x, b.P.z) + 2.2f + 3 * b.Seed, Under(b)); if (b.Way == Way.Drift) Jelly(b, w.X, y, w.Z); else Swimmer(b, w.X + S(T * .3f + b.Seed * 9) * 2, y, w.Z + S(T * .27f + b.Seed * 7) * 2, w.Speed * 1.4f + .4f); continue; }
                switch (b.Way)
                {
                    case Way.Walk: if (w.InBoat) { b.Boat = true; Canoe(b, w); } else { if (b.Boat) { b.Boat = false; Beach(b.P.x, b.P.z, b.Yaw); } Person(b, w); } break;
                    case Way.Bird: b.Scared = scare > 0 && b.Seed > .2f; Bird(b, w.X, w.Z, rest, b.Name == "parrot" ? 3.4f : 4.5f, w.Speed * 1.5f + 1); break;
                    case Way.Trot: Goat(b, w.X, w.Z, w.Speed * 1.3f * (w.Mood == 1 ? 1.6f : 1), false); break;
                    case Way.Hen: Goat(b, w.X, w.Z, w.Speed * 1.3f, true); break;
                    case Way.Crawl: Turtle(b, w.X, w.Z, w.Speed * 1.5f); break;
                    case Way.Swim: Swimmer(b, w.X, Mathf.Max(Gr(b.P.x, b.P.z) + .5f, Sea - .8f), w.Z, w.Speed * 1.5f); break;
                    case Way.Drift: Jelly(b, w.X, Sea - 1.2f, w.Z); break;
                    case Way.Scuttle: Crab(b, w.X, w.Z); break;
                    case Way.Flit: b.HX = w.X; b.HZ = w.Z; b.HR = 3; Butterfly(b); break;
                }
            }
            foreach (var k in folk) if (k.Value.Stamp != stamp) dead.Add(k.Key); for (int i = 0; i < dead.Count; i++) folk.Remove(dead[i]); dead.Clear();
        }
        float Under(Body b) => Vent(b.P).y - 2 + 7 * b.Seed;

        // ==================================================================== houses
        sealed class Home { public Site S; public int Stamp; public float Y, YV, W, WV, Shown, Rot, Kick, OutT, SX, SZ, TX, TZ; public int Stage; public bool Out, Sea; public Vector3 P; }
        readonly Dictionary<int, Home> homes = new(); static readonly string[] Carriers = { "villager1", "villager2" };
        void Houses()
        {
            for (int i = 0; i < g.Sites.Count; i++)
            {
                var s = g.Sites[i]; if (s.Model == null) continue; if (!homes.TryGetValue(s.Id, out var h)) { homes[s.Id] = h = new Home { S = s, P = new Vector3(s.X, s.Y, s.Z) }; if (settle || s.Grow >= .99f) { h.Y = h.W = 1; h.Stage = 4; } }
                h.S = s; h.Stamp = stamp; var m = Models.Get(s.Model);
                if (s.Away) { Carried(h, s, m); continue; }
                if (h.Out) { h.Out = false; h.Y = .5f; h.W = .8f; h.Stage = 3; if (h.OutT > .1f) { Living.Tell("dust", new Vector3(s.X, s.Y, s.Z), 1); h.YV = 5; } h.OutT = 0; }        // home again, set down with a bump
                // four stages, each with a bounce and a puff: floor, walls, roof, done
                int st = s.Grow >= .97f ? 4 : 1 + (int)(s.Grow * 3.2f); if (st > h.Stage) { h.Stage = st; h.YV += 3.4f; h.WV += 1.6f; Living.Tell("dust", new Vector3(s.X, s.Y + .1f, s.Z), st == 4 ? 1.2f : .7f); if (st == 4) Living.Tell("sparkle", new Vector3(s.X, s.Y + 1, s.Z), .8f); }
                float ty = h.Stage switch { 0 => .02f, 1 => .20f, 2 => .52f, 3 => .82f, _ => 1 }, tw = h.Stage switch { 0 => .3f, 1 => .92f, 2 => .95f, _ => 1 }; h.YV += ((ty - h.Y) * 150 - h.YV * 11) * dt; h.Y += h.YV * dt; h.WV += ((tw - h.W) * 150 - h.WV * 12) * dt; h.W += h.WV * dt;
                h.P = new Vector3(s.X, Floor(s), s.Z); Put(m, s, h.P, s.Rot * Mathf.Rad2Deg, 0, 0, Mathf.Max(h.W, .02f), Mathf.Max(h.Y, .02f));
            }
            foreach (var k in homes) if (k.Value.Stamp != stamp) dead.Add(k.Key); for (int i = 0; i < dead.Count; i++) { homes.Remove(dead[i]); } dead.Clear();
        }
        float Floor(Site s) { float y = Gr(s.X, s.Z); return s.Model is "dock" ? Sea + .12f : s.Model == "stilt_house" ? Mathf.Max(y, Sea - .4f) : y - .02f; }
        void Put(Model m, Site s, Vector3 p, float yaw, float pitch, float roll, float w, float y)
        {
            if (!m.Ok || !Sees(p, m.Bounds.extents.magnitude + 2)) return; float c = s.Scale * (s.Model is "dock" or "pool_edge" ? 1 : 1.06f + .16f * grow); var Q = Models.Q; float t = T + s.Id * 1.7f, wind = Mathf.Atan2(Fx.Wind.x, Fx.Wind.z) * Mathf.Rad2Deg;
            if (m.Nodes.Length > 1) { Q[Limb.Spin] = s.Model == "windmill" ? Z(T * (30 + 50 * g.Rain) + s.Id * 40) : Y(T * 25); Q[Limb.Flag] = Y(wind + 90 - yaw + S(t * 2.3f) * 9) * Z(S(t * 3.1f) * 4); Q[Limb.Light] = Y(T * 40); Q[Limb.Sail] = Y(S(t * .7f) * 8); }
            Models.Put(m, Matrix4x4.TRS(p, Quaternion.Euler(pitch, yaw, roll), new Vector3(c * w, c * y, c * w)), new Vector4(1, 1, 1, -1000), new Vector4(1e9f, s.Id * .618f % 1, 0, 1e9f), 0, Off_(p, farAt * 1.35f));
        }
        // The owners get underneath, lift, and run for the sea with it; there it waits on a raft until the ground is cold.
        void Carried(Home h, Site s, Model m)
        {
            if (!h.Out)
            {
                h.Out = true; h.OutT = settle ? 99 : 0; h.SX = h.P.x; h.SZ = h.P.z; var v = Vent(h.P); float a = Mathf.Atan2(h.SZ - v.z, h.SX - v.x), r = 0; h.Sea = false; for (int k = 0; k < 5 && !h.Sea; k++) { float b = a + (k % 2 == 0 ? .35f : -.35f) * k; for (r = 2; r < 34; r += 1) if (Gr(h.SX + Mathf.Cos(b) * r, h.SZ + Mathf.Sin(b) * r) < Sea - .7f) { h.Sea = true; a = b; r += 1.5f; break; } }
                if (!h.Sea) r = 12; h.TX = h.SX + Mathf.Cos(a) * r; h.TZ = h.SZ + Mathf.Sin(a) * r; Living.Tell("dust", h.P, 1);
            }
            h.OutT += dt; float d = Mathf.Sqrt((h.TX - h.SX) * (h.TX - h.SX) + (h.TZ - h.SZ) * (h.TZ - h.SZ)), u = Mathf.Clamp01((h.OutT - .45f) * 4.2f / Mathf.Max(d, 1)), x = Mathf.Lerp(h.SX, h.TX, u), z = Mathf.Lerp(h.SZ, h.TZ, u), gy = Gr(x, z); bool there = u >= 1, wet = gy < Sea - .15f; float st = h.OutT * 13, lift = Ease(h.OutT * 3) * .52f; float big = Mathf.Lerp(1, .72f, Ease(h.OutT)); float yaw = there ? s.Rot * Mathf.Rad2Deg : YawOf(h.TX - h.SX, h.TZ - h.SZ);
            h.Rot = h.OutT < .1f ? s.Rot * Mathf.Rad2Deg : Mathf.LerpAngle(h.Rot, yaw, dt * 4); if (wet) { float w = Mathf.Max(1, m.Radius * big * s.Scale * .8f), y = Ride(x, z, h.Rot, w, out var deck) + .14f; h.P = new Vector3(x, y, z); var e = deck.eulerAngles; Models.Put(Models.Get("raft"), new Vector3(x, y - .12f, z), deck, w); Put(m, s, h.P, h.Rot, e.x, e.z, big, big); return; }
            h.P = new Vector3(x, gy + (there ? 0 : lift + Mathf.Abs(S(st)) * .10f), z); Put(m, s, h.P, h.Rot, there ? 0 : 3, there ? 0 : S(st) * 4, big, big); if (there) return;
            for (int k = 0; k < 4; k++) { float px = (k % 2 * 2 - 1) * Mathf.Min(m.Radius * .45f, 1.1f), pz = (k / 2 * 2 - 1) * Mathf.Min(m.Radius * .4f, 1); var p = new Vector3(x, 0, z) + Quaternion.Euler(0, h.Rot, 0) * new Vector3(px, 0, pz); p.y = Gr(p.x, p.z) + Mathf.Abs(S(st + k)) * .07f; float l = S(st + k * 1.3f) * 42; var Q = Models.Q; Q[Limb.LegL] = X(l); Q[Limb.LegR] = X(-l); Q[Limb.ArmL] = Q[Limb.ArmR] = X(-174); Models.Put(Models.Get(Carriers[k & 1]), p, Quaternion.Euler(8, h.Rot, S(st + k) * 5), 1.1f); }
        }

        // ==================================================================== the wild: nobody told them to come
        readonly List<Body> wild = new(); float wildDue, scare, whaleIn = 30; Body whale; float whaleT; Vector3 whaleA, whaleB; Vector3 scareAt;
        void Startle(Vector3 p, float reach) { scare = 5; scareAt = p; for (int i = 0; i < wild.Count; i++) { var b = wild[i]; if (Near(b.P.x, b.P.z, p.x, p.z, reach + 8)) b.Wait = 0; } }
        void Want(string n, int count, float x, float z, float r, int home)
        {
            if (tier == 0) count = (count + 1) / 2; else if (tier == 1) count = (count * 3 + 3) / 4; int have = 0; for (int i = 0; i < wild.Count; i++) if (wild[i].Home == home && wild[i].Name == n) { var b = wild[i]; b.Stamp = stampW; b.HX = x; b.HZ = z; b.HR = r; if (++have > count) b.Stamp = 0; }
            while (have++ < count && wild.Count < 150) { uint sd = (uint)(home * 131 + have * 17 + n.Length * 7 + 5); var b = New(n, x, z, sd); float a = Rn(ref b.R) * 6.28f, q = Mathf.Sqrt(Rn(ref b.R)) * r; b.P.x = b.TX = x + Mathf.Cos(a) * q; b.P.z = b.TZ = z + Mathf.Sin(a) * q; b.P.y = Mathf.Max(Gr(b.P.x, b.P.z), Sea - 1) + (b.Way == Way.Bird ? 9 : 0); b.Home = home; b.HX = x; b.HZ = z; b.HR = r; b.Stamp = stampW; b.Born = settle ? -1000 : T + have * .15f; b.Size *= .85f + .3f * b.Seed; wild.Add(b); }
        }
        int stampW;
        void Census()
        {
            stampW++; if (g.Act == 5 && g.Phase == Phase.Play && g.Depth > 1) { Deep(); } else
            {
                float area = g.Area; var v = Vent(Vector3.zero); if (area > 6) Want("gull", Mathf.Clamp(1 + (int)(area / 260), 1, 5), v.x, v.z, 9 + Mathf.Sqrt(area) * .35f, -2); if (g.Green > .22f && area > 60) Want("butterfly", Mathf.Clamp((int)(area * g.Green / 130), 2, 12), v.x, v.z, Mathf.Sqrt(area) * .45f, -3);
                if (g.Act >= 2 && g.Act < 5) Want("manta", 2, v.x - 24, v.z + 20, 14, -4); Want("dolphin", g.Act is 1 or 3 or 4 ? 3 : 2, v.x + 34, v.z - 26, 14, -5);
                for (int i = 0; i < g.Features.Count && i < 26; i++) { var q = g.Features[i]; int id = 100 + q.Id * 4, lv = Mathf.Clamp(q.Level, 1, 4); switch (q.Kind) { case Feat.Bay: { float ox = Mathf.Cos(q.Dir), oz = Mathf.Sin(q.Dir); Want(q.Id % 2 == 0 ? "fish1" : "fish2", 7 + lv * 2, q.X + ox * 2, q.Z + oz * 2, 3.5f, id); if (q.Id % 3 == 0) Want("seal", 1, q.X, q.Z, 4, id + 1); break; } case Feat.Beach: Want("crab", 2 + lv, q.X, q.Z, 3.5f, id); Want("turtle", 1, q.X, q.Z, 6, id + 1); break; case Feat.Ridge: Want("goat", 1 + lv / 2, q.X, q.Z, 5, id); break; case Feat.Cliff: Want("gull", 2 + lv, q.X, q.Z, 5, id); break; case Feat.Forest: Want("parrot", 2 + lv, q.X, q.Z, 5, id); break; case Feat.Flat: if (g.People > 2) Want("chicken", 2, q.X, q.Z, 3, id); break; } }
                int huts = 0; for (int i = 0; i < g.Sites.Count && huts < 5; i++) { var s = g.Sites[i]; if (s.Model == "hut1" && !s.Away) { huts++; Want("chicken", 2, s.X, s.Z, 2.6f, 5000 + s.Id); } }
            }
            for (int i = wild.Count - 1; i >= 0; i--) if (wild[i].Stamp != stampW) wild.RemoveAt(i);
        }
        void Deep() { for (int i = 0; i < g.Vents.Count; i++) { var v = g.Vents[i]; int id = 900 + i * 10; Want("vent_crab", 4, v.X, v.Z, 7, id); if (i > 0 && !v.Open) continue; Want("jelly", 4, v.X, v.Z, 16, id + 1); Want("lamp_shrimp", 5, v.X, v.Z, 9, id + 2); Want("anglerfish", 1, v.X, v.Z, 18, id + 3); Want("squid", 1, v.X, v.Z, 20, id + 4); } }

        bool Spot(Body b, bool land, bool shallow, out float x, out float z)
        {
            for (int k = 0; k < 5; k++) { float a = Rn(ref b.R) * 6.283f, r = Mathf.Sqrt(Rn(ref b.R)) * b.HR; x = b.HX + Mathf.Cos(a) * r; z = b.HZ + Mathf.Sin(a) * r; if (Mathf.Abs(x) > 62 || Mathf.Abs(z) > 62) continue; float h = Gr(x, z); int c = Field.At(Field.CX(x), Field.CX(z)); if (f.L[c] > .01f || f.E[c] > .1f) continue; if (land ? h > Sea + .12f && f.Slope(x, z) < .5f : h < Sea - (shallow ? .45f : 1.1f)) return true; } x = b.P.x; z = b.P.z; return false;
        }
        void Wild()
        {
            wildDue -= dt; if (wildDue <= 0) { wildDue = 1.5f; Census(); } scare -= dt;
            bool deepNow = g.Act == 5 && g.Phase == Phase.Play && g.Depth > 1; if (!deepNow) wild.RemoveAll(static b => b.Name is "jelly" or "anglerfish" or "squid" or "lamp_shrimp" or "vent_crab");
            for (int i = 0; i < wild.Count; i++)
            {
                var b = wild[i]; b.Wait -= dt; bool there = Near(b.P.x, b.P.z, b.TX, b.TZ, .5f); b.Scared = scare > 0 && Near(b.P.x, b.P.z, scareAt.x, scareAt.z, 30);
                switch (b.Way)
                {
                    case Way.Bird:
                        if (b.Name == "gull" && (b.Do >= 10 || b.Scared || S(T * .05f + b.Seed * 40) > -.35f)) { b.Do = 0; float r = b.HR * (.75f + .6f * b.Seed), a = T * (2.6f / r) * (b.Seed > .4f ? 1 : -1) + b.Seed * 50; b.Wait = 0; Bird(b, b.HX + Mathf.Cos(a) * r, b.HZ + Mathf.Sin(a) * r, false, 5.5f + 5 * b.Seed + (b.Scared ? 3 : 0), b.Scared ? 6 : 4); b.TX = b.P.x; b.TZ = b.P.z; break; }
                        if (b.Wait < 0 && (there || b.Wait < -8)) { b.Wait = 4 + 9 * Rn(ref b.R); if (Spot(b, true, false, out float x, out float z)) { b.TX = x; b.TZ = z; } } Bird(b, b.TX, b.TZ, true, b.Name == "parrot" ? 3.6f : 4, 4.5f); break;
                    case Way.Trot: case Way.Hen: if (b.Wait < 0) { b.Wait = 3 + 7 * Rn(ref b.R); if (Spot(b, true, false, out float x, out float z)) { b.TX = x; b.TZ = z; } } Goat(b, b.TX, b.TZ, b.Scared ? 1.9f : .7f, b.Way == Way.Hen); break;
                    case Way.Scuttle: if (b.Wait < 0) { b.Wait = b.Scared ? .4f : 1.5f + 5 * Rn(ref b.R); if (g.Act == 5) { float a = Rn(ref b.R) * 6.28f, r = 2 + Rn(ref b.R) * b.HR; b.TX = b.HX + Mathf.Cos(a) * r; b.TZ = b.HZ + Mathf.Sin(a) * r; } else if (Spot(b, true, false, out float x, out float z) && Gr(x, z) < Sea + 1.4f) { b.TX = x; b.TZ = z; } } Crab(b, b.TX, b.TZ); break;
                    case Way.Crawl: if (b.Wait < 0 && (there || b.Wait < -20)) { b.Do ^= 1; b.Wait = b.Do == 1 ? 9 : 4; if (Spot(b, b.Do == 1, true, out float x, out float z)) { b.TX = x; b.TZ = z; } } Turtle(b, b.TX, b.TZ, .8f); break;
                    case Way.Flit: if (night < .7f && g.Rain < .4f) Butterfly(b); break;
                    case Way.Drift: { float a = T * .02f + b.Seed * 40; Jelly(b, b.HX + Mathf.Cos(a) * b.HR * (.3f + b.Seed), Mathf.Max(Vent(b.P).y + 1 + 14 * b.Seed, Gr(b.P.x, b.P.z) + 1.5f), b.HZ + Mathf.Sin(a) * b.HR * (.3f + b.Seed)); break; }
                    case Way.Swim: Swims(b, i); break;
                }
            }
            Whale();
        }
        void Swims(Body b, int i)
        {
            float t = T + b.Seed * 60; if (g.Act == 5) { float r = b.HR * (.45f + .5f * b.Seed), a = T * (b.Name == "lamp_shrimp" ? .16f : .06f) * (b.Seed > .5f ? 1 : -1) + b.Seed * 40, x = b.HX + Mathf.Cos(a) * r, z = b.HZ + Mathf.Sin(a) * r; Swimmer(b, x, Mathf.Max(Gr(x, z) + 1.4f, Vent(b.P).y - 3 + 10 * b.Seed + S(t * .3f) * 1.5f), z, 2.4f); return; }
            if (b.Name == "dolphin")
            {   // three in a row, one leap after the other
                float a = T * .13f + b.Home, r = b.HR; int k = i % 3; a -= k * .11f; float x = b.HX + Mathf.Cos(a) * r, z = b.HZ + Mathf.Sin(a) * r * .8f; if (Gr(x, z) > Sea - 1.2f) { float ax = b.P.x - Vent(b.P).x, az = b.P.z - Vent(b.P).z, q = Mathf.Max(1, Mathf.Sqrt(ax * ax + az * az)); x = b.P.x + ax / q * 5; z = b.P.z + az / q * 5; }
                float c = (T * .55f - k * .22f) % 3.4f, y = Sea - .9f; bool up = c < 1; if (up) y = Sea - .7f + S(c * Mathf.PI) * 2.1f; if (up != (b.Do == 1)) { b.Do = up ? 1 : 0; } float was = b.P.y; Head(b, x, z, 4.6f, 2.5f); b.P.y = Mathf.Lerp(b.P.y, y, 1 - Mathf.Exp(-dt * 14)); if (was < Sea != b.P.y < Sea) Living.Tell("splash", new Vector3(b.P.x, Sea, b.P.z), .5f); b.Step += dt * 9; float s = S(b.Step), climb = (b.P.y - was) / Mathf.Max(dt, .001f); b.Pitch = Mathf.Lerp(b.Pitch, Mathf.Clamp(-climb * 11, -58, 58), dt * 9); Models.Q[Limb.Tail] = X(s * 22); Show(b, b.P, Quaternion.Euler(b.Pitch, b.Yaw, 0)); return;
            }
            if (b.Name == "manta") { float a = T * .07f * (b.Seed > .5f ? 1 : -1) + b.Seed * 30, x = b.HX + Mathf.Cos(a) * b.HR, z = b.HZ + Mathf.Sin(a) * b.HR; if (Gr(x, z) > Sea - 1.5f) { x = Mathf.Sign(b.HX) * 40; z = Mathf.Sign(b.HZ) * 40; } Swimmer(b, x, Mathf.Max(Gr(b.P.x, b.P.z) + .7f, Sea - 1.3f), z, 2, 1.4f); return; }
            // a school: everybody follows the same wandering point with their own small opinion, and all turn at once when something is up
            float ga = T * .22f + b.Home, gx = b.HX + S(ga) * b.HR * .8f + S(ga * 2.7f) * .8f, gz = b.HZ + Mathf.Cos(ga * .8f) * b.HR * .8f, ox = S(b.Seed * 90 + T * .5f) * 1.1f, oz = Mathf.Cos(b.Seed * 70 + T * .43f) * 1.1f; float fx = gx + ox, fz = gz + oz, bed = Gr(fx, fz); if (bed > Sea - .5f) { fx = b.HX + ox; fz = b.HZ + oz; if (Gr(fx, fz) > Sea - .5f) { fx = b.P.x; fz = b.P.z; if (Gr(fx, fz) > Sea - .3f) return; } }
            Swimmer(b, fx, Mathf.Clamp(Sea - .45f - .5f * b.Seed, Gr(b.P.x, b.P.z) + .2f, Sea - .25f), fz, b.Scared ? 5 : 1.7f, 5);
        }
        // Every minute or two somebody very large goes by, breathes, and shows a tail.
        void Whale()
        {
            if (g.Act == 5 || g.Phase == Phase.Dormant) return; if (whale == null) whale = New("whale", 0, 70, 5); whaleIn -= dt; if (whaleIn > 0 && whaleT <= 0) return;
            if (whaleT <= 0) { float a = Rn(ref whale.R) * 6.28f, r = 54; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); var side = new Vector3(-d.z, 0, d.x); var c = d * r; bool ok = true; for (int k = -5; k <= 5; k++) { var q = c + side * k * 11; if (Mathf.Abs(q.x) < 63 && Mathf.Abs(q.z) < 63 && Gr(q.x, q.z) > Sea - 2) ok = false; } if (!ok) { whaleIn = 5; return; } whaleA = c - side * 60; whaleB = c + side * 60; whaleT = .001f; whale.P = whaleA + Vector3.down * 5; whale.Yaw = YawOf(side.x, side.z); whale.V = side * 2.6f; whale.Do = 0; }
            whaleT += dt; float u = whaleT * 2.7f / 120; if (u > 1) { whaleT = 0; whaleIn = 55 + 60 * Rn(ref whale.R); return; } float br = whaleT % 11, y = Sea - 2.6f; if (br < 5) y = Sea - 2.6f + S(br / 5 * Mathf.PI) * 2.35f; var tp = Vector3.Lerp(whaleA, whaleB, u); bool blow = br is > 1.7f and < 2.2f; if (blow && whale.Do == 0) Living.Tell("steam", tp + Vector3.up * 1.4f + whale.V.normalized * 2.4f, 1.6f); whale.Do = blow ? 1 : 0; Swimmer(whale, tp.x, y, tp.z, 3.4f, 1);
        }

        // ==================================================================== boats that belong to nobody in particular
        sealed class Boat { public Body B; public float X, Z, Wait; public int From, To; public string Kind; }
        readonly List<Boat> boats = new(); float boatDue;
        void Boats()
        {
            if (g.Act == 5 && g.Depth > 1) { return; } boatDue -= dt; if (boatDue < 0) { boatDue = 4; docks.Clear(); for (int i = 0; i < g.Sites.Count; i++) { var s = g.Sites[i]; if (s.Model == "dock" && !s.Away) docks.Add(s); } int fish = Mathf.Min(docks.Count, 3), ferry = g.Act >= 3 && docks.Count > 1 ? Mathf.Min(2, docks.Count / 2) : 0; int a = 0, c = 0; for (int i = boats.Count - 1; i >= 0; i--) { if (boats[i].Kind == "boat" ? ++a > fish : ++c > ferry) boats.RemoveAt(i); } while (a < fish) Launch("boat", a++); while (c < ferry) Launch("ferry", c++); }
            for (int i = 0; i < boats.Count; i++)
            {
                var o = boats[i]; var b = o.B; o.Wait -= dt; if (o.Wait < 0 && Near(b.P.x, b.P.z, o.X, o.Z, 1.2f) || o.Wait < -30) Sail(o); float x = o.X, z = o.Z, vx = x - b.P.x, vz = z - b.P.z, l = Mathf.Sqrt(vx * vx + vz * vz) + .01f, ax = b.P.x + vx / l * 4, az = b.P.z + vz / l * 4; if (l > 3 && Gr(ax, az) > Sea - .6f) { var v = Vent(b.P); float ox = b.P.x - v.x, oz = b.P.z - v.z, ol = Mathf.Sqrt(ox * ox + oz * oz) + .01f, sd = ox * vz - oz * vx > 0 ? 1 : -1; x = b.P.x + (-oz / ol * sd + ox / ol * .7f) * 4; z = b.P.z + (ox / ol * sd + oz / ol * .7f) * 4; }     // land ahead: follow the coast round
                float s = Head(b, x, z, o.Wait > 0 ? 0 : o.Kind == "ferry" ? 3.4f : 2.4f, 1.3f), y = Ride(b.P.x, b.P.z, b.Yaw, o.Kind == "ferry" ? 2.6f : 1.5f, out var hull); if (Gr(b.P.x, b.P.z) > Sea - .2f) continue; Models.Q[Limb.Sail] = Y(S(T * .5f + b.Seed * 5) * 14); Models.Q[Limb.Flag] = Y(S(T * 3) * 14); b.P.y = y; if (s > 1 && ((int)(T * 2) + i) % 5 == 0 && (int)(T * 2) != b.Do) { b.Do = (int)(T * 2); Living.Tell("splash", b.P + Quaternion.Euler(0, b.Yaw, 0) * Vector3.forward * b.M.Bounds.extents.z, .12f); } Show(b, b.P, hull * Quaternion.Euler(-s * .6f, 0, S(T * .9f + b.Seed * 3) * 2 + b.Roll * .4f));
            }
        }
        readonly List<Site> docks = new();
        void Launch(string n, int i) { var d = docks[i % docks.Count]; var b = New(n, d.X, d.Z, (uint)(d.Id + i * 7 + n.Length)); b.Size = .9f; var o = new Boat { B = b, Kind = n, From = i, To = i + 1 }; Off(d, out b.P.x, out b.P.z); b.Born = T; o.X = b.P.x; o.Z = b.P.z; o.Wait = 1 + 3 * b.Seed; boats.Add(o); }
        void Off(Site d, out float x, out float z) { x = d.X + S(d.Rot) * 4; z = d.Z + Mathf.Cos(d.Rot) * 4; for (int k = 0; k < 8 && Gr(x, z) > Sea - .7f; k++) { x += S(d.Rot); z += Mathf.Cos(d.Rot); } }
        void Sail(Boat o) { if (docks.Count == 0) return; if (o.Kind == "ferry") { o.From = o.To; o.To = (o.To + 1) % docks.Count; Off(docks[o.To], out o.X, out o.Z); o.Wait = 5; return; } o.Wait = 5 + 6 * Rn(ref o.B.R); if ((o.From ^= 1) == 0) Off(docks[o.To % docks.Count], out o.X, out o.Z); else for (int k = 0; k < 8; k++) { float a = Rn(ref o.B.R) * 6.28f, r = 8 + 14 * Rn(ref o.B.R), x = o.B.P.x + Mathf.Cos(a) * r, z = o.B.P.z + Mathf.Sin(a) * r; if (Mathf.Abs(x) < 60 && Mathf.Abs(z) < 60 && Gr(x, z) < Sea - 1) { o.X = x; o.Z = z; break; } } }

        // ==================================================================== gifts
        struct Gift { public Model M; public Vector3 P, Q; public float T, Spin; public double V; public string S; }
        readonly List<Gift> gifts = new(32);
        /// <summary>A real little thing hops up where it was left, shows itself, and flies to the counter. The game's own offerings call this by themselves.</summary>
        public void Give(string model, Vector3 from, double value) { if (gifts.Count > (tier == 0 ? 8 : 18)) { Landed?.Invoke(model, value); return; } var m = Models.Get(model == "goat" ? "goat_with_bow" : model); if (!m.Ok) m = Models.Get(model); if (!m.Ok) m = Models.Get("fruit_bowl"); gifts.Add(new Gift { M = m, P = from, T = -.02f * gifts.Count, V = value, S = model, Spin = gifts.Count * 70 }); }
        void Gifts()
        {
            if (gifts.Count == 0) return; Vector3 to; if (Counter != null) to = Counter(); else if (Ui.I) { var c = Ui.I.CounterPos; to = cam.ScreenToWorldPoint(new Vector3(c.x, c.y, 14)); } else to = cam.ViewportToWorldPoint(new Vector3(.12f, .93f, 14)); float dead = 14 * Mathf.Tan(cam.fieldOfView * .5f * D2R);
            for (int i = gifts.Count - 1; i >= 0; i--)
            {
                var k = gifts[i]; k.T += dt; float t = k.T; if (t < 0) { gifts[i] = k; continue; } float rise = Mathf.Min(1, t / .45f), u = Mathf.Clamp01((t - .85f) / .75f); if (u >= 1) { gifts.RemoveAt(i); Landed?.Invoke(k.S, k.V); continue; }
                float back = 1 - Mathf.Pow(1 - rise, 3), d0 = Vector3.Distance(eye, k.P), h0 = Mathf.Max(d0 * .034f, .7f), hs = Mathf.Max(Mathf.Max(k.M.Bounds.size.y, k.M.Bounds.size.x * .7f), .1f); var a = k.P + Vector3.up * (back * h0 * 1.9f + S(t * 5) * h0 * .05f); float e = u * u * (3 - 2 * u); var mid = Vector3.Lerp(a, to, .4f) + cam.transform.up * d0 * .10f; var p = Vector3.Lerp(Vector3.Lerp(a, mid, e), Vector3.Lerp(mid, to, e), e);
                float grow = t < .5f ? 1 - Mathf.Exp(-9 * t) * Mathf.Cos(13 * t) : 1, size = Vector3.Distance(eye, p) / d0 * h0 * (1 - .35f * e) * grow / hs; Models.Put(k.M, p - Vector3.up * hs * size * .3f, Quaternion.Euler(8, k.Spin + t * 150, 0), Mathf.Max(size, .001f), 3, .12f); gifts[i] = k;
            }
        }

        // ==================================================================== rocks that move, and the old one under the sea
        float lidL, lidR, blink = 5; readonly List<(string n, Vector3 p, float yaw, float s)> set = new(); int setAct = -1, setVents; readonly Dictionary<Raft, float> rafts = new();
        void Things()
        {
            for (int i = 0; i < g.Rafts.Count; i++) { var r = g.Rafts[i]; var m = Models.Get("pumice"); if (!m.Ok) break; float n = r.R * 1.0f / Mathf.Max(.3f, m.Radius), y = NLS.Sea.Height(r.X, r.Z) - .05f; float w = (r.X * 7.1f + r.R * 90) % 360; int c = r.R > 2 ? 4 : r.R > 1.1f ? 3 : 1; for (int k = 0; k < c; k++) { float a = k * 2.4f + r.R * 7, q = c == 1 ? 0 : r.R * .5f; Models.Put(m, new Vector3(r.X + Mathf.Cos(a) * q, y + .03f * k, r.Z + Mathf.Sin(a) * q), Quaternion.Euler(S(T * .8f + k) * 3, w + a * 57, S(T * .9f + i + k) * 3), n * (c == 1 ? 1 : .62f), 0, r.Heat * 1.5f); } }
            for (int i = 0; i < g.Bombs.Count; i++) { var b = g.Bombs[i]; var m = Models.Get("bomb"); if (!m.Ok) break; Models.Q[Limb.Spin] = Quaternion.Euler(T * 260 + i * 50, T * 170, 0); Models.Put(m, new Vector3(b.X, b.Y, b.Z), Quaternion.identity, b.R * 1.4f / Mathf.Max(.2f, m.Radius), 0, b.Heat * 2); }
            Scenery(); for (int i = 0; i < set.Count; i++) { var s = set[i]; var m = Models.Get(s.n); if (!m.Ok || !Sees(s.p, m.Bounds.extents.magnitude * s.s + 2)) continue; if (s.n == "elder_mount") Elder(m, s); else Models.Put(m, s.p, Quaternion.Euler(0, s.yaw, 0), s.s); }
        }
        void Elder(Model m, in (string n, Vector3 p, float yaw, float s) s)
        {   // one eye first, then the other, and once awake he blinks like someone who has all the time in the world
            float a = g.ElderAwake; blink -= dt; if (blink < 0) blink = 5 + 6 * S(T) * S(T); float bl = a > .6f && blink < .5f ? S(blink / .5f * Mathf.PI) : 0; lidL = Mathf.Lerp(lidL, Ease(a * 1.6f) * (1 - bl), dt * (bl > 0 ? 12 : 1.2f)); lidR = Mathf.Lerp(lidR, Ease(a * 1.6f - .6f) * (1 - bl), dt * (bl > 0 ? 12 : 1)); Models.Q[Limb.EyeL] = X(-75 * lidL); Models.Q[Limb.EyeR] = X(-75 * lidR); Models.Put(m, s.p, Quaternion.Euler(S(T * .3f) * .4f, s.yaw, 0), s.s);
        }
        // Set pieces that belong to the sea floor of an act: smokers and worm gardens round the warm vents, sea stacks on the shoals.
        void Scenery()
        {
            if (setAct == g.Act * 100 + f.Spots.Count && setVents == g.Vents.Count && ((stamp & 127) != 0 || g.Act != 5)) return; setAct = g.Act * 100 + f.Spots.Count; setVents = g.Vents.Count; set.Clear(); uint r = 77;
            for (int i = 0; i < f.Spots.Count; i++) { var s = f.Spots[i]; if (s.K == SpotK.Elder) { float v = YawOf(-s.X, -s.Z); set.Add(("elder_mount", new Vector3(s.X, s.Y, s.Z), v, 1)); } else if (s.K == SpotK.Shoal && i % 2 == 0 && -.21f * s.X - .98f * s.Z < .77f * Mathf.Sqrt(s.X * s.X + s.Z * s.Z)) {   // none between the camera and the island
                     float x = s.X, z = s.Z; set.Add(("stack", new Vector3(x, Gr(x, z) - .3f, z), i * 77, .8f + .4f * Rn(ref r))); } }
            if (g.Act != 5) return;
            for (int i = 0; i < g.Vents.Count; i++)
            {
                var v = g.Vents[i]; int n = tier == 0 ? 6 : 12; for (int k = 0; k < n; k++) { float a = k * 2.399f + i, q = (i == 0 ? 7 : 2.2f) + 1.5f * Mathf.Sqrt(k) + Rn(ref r), x = v.X + Mathf.Cos(a) * q, z = v.Z + Mathf.Sin(a) * q; int c = Field.At(Field.CX(x), Field.CX(z)); if (f.L[c] > .02f || f.E[c] > .2f) continue; float y = Gr(x, z); string m = k % 6 == 0 ? "smoker" : k % 3 == 1 ? "tubeworms" : k % 4 == 3 ? "starfish" : "glow_coral"; set.Add((m, new Vector3(x, y - .05f, z), a * 57, .8f + .5f * Rn(ref r))); }
            }
        }

        // ==================================================================== the frame
        public void Frame(Game game, float d, float alpha)
        {
            g = game; f = g.F; dt = Mathf.Min(d * Mathf.Clamp(Main.Speed, 1, 4), .1f); T = Living.Clock; Drawn = 0; if (!cam) cam = Camera.main; if (!cam || dt <= 0) return; eye = cam.transform.position; GeometryUtility.CalculateFrustumPlanes(cam.projectionMatrix * cam.worldToCameraMatrix, fr); night = Living.Night(g); grow = Ease(Mathf.InverseLerp(48, 135, Rig.I ? Rig.I.Distance : 60)) * (g.Act == 5 ? .6f : 1);
            if (lastAct != g.Act) { lastAct = g.Act; wild.Clear(); boats.Clear(); beached.Clear(); homes.Clear(); setAct = -1; whaleT = 0; lidL = lidR = 0; }
            Walkers(); Canoes(); Houses(); if (g.Phase != Phase.Dormant) { Wild(); Boats(); } Things(); Gifts(); settle = false;
        }
#if UNITY_EDITOR
        // Pictures of one thing after another:   tools/shot.sh out.png -act 1 -t 2,4 -each NLS.Folks.See -see "village 30 24 22 2.5; goat 60 20 9 5"     (what, yaw, elevation, distance, until this second)
        public static void See(float t)
        {
            var a = (Environment.GetEnvironmentVariable("NLS_ARGS") ?? "").Split('\x1f'); int i = Array.IndexOf(a, "-see"); if (i < 0 || i + 1 >= a.Length || !I || I.g == null) return;
            foreach (var one in a[i + 1].Split(';')) { var w = one.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries); float N(int k) => float.Parse(w[k], System.Globalization.CultureInfo.InvariantCulture); if (w.Length < 5 || t > N(4) + .02f) continue; if (w[0] == "home") { Rig.Pose = new Vector3(float.NaN, 0, 0); Rig.PoseAt = null; return; } Rig.Pose = new Vector3(N(1), N(2), N(3)); Rig.PoseAt = I.Find(w[0]); return; }
        }
        Vector3 Find(string what)
        {
            if (what == "village") { Site best = null; int n = -1; foreach (var s in g.Sites) { int k = 0; foreach (var o in g.Sites) if (Near(s.X, s.Z, o.X, o.Z, 9)) k++; if (k > n) { n = k; best = s; } } if (best != null) return new Vector3(best.X, Gr(best.X, best.Z) + 1, best.Z); }
            if (what == "forest") { float m = -1; int at = 0; for (int z = 20; z < 236; z += 4) for (int x = 20; x < 236; x += 4) { float v = 0; for (int q = -12; q <= 12; q += 6) for (int p = -12; p <= 12; p += 6) { int c = Field.At(x + p, z + q); if (f.H[c] > Sea + .3f) v += f.Life[c]; } if (v > m) { m = v; at = Field.At(x, z); } } return new Vector3(Field.WX(at % Field.N), f.H[at] + 1.5f, Field.WX(at / Field.N)); }
            foreach (var s in g.Sites) if (s.Model == what) return new Vector3(s.X, Gr(s.X, s.Z) + 1, s.Z); foreach (var b in folk.Values) if (b.Name == what) return b.P + Vector3.up * .4f; foreach (var b in wild) if (b.Name == what) return b.P + Vector3.up * .2f; foreach (var b in boats) if (b.Kind == what) return b.B.P + Vector3.up; foreach (var s in set) if (s.n == what) return s.p + Vector3.up * (what == "elder_mount" ? 8 : 1); return Vent(Vector3.zero);
        }
#endif
        public void OnEvents(Game game, List<Ev> evs)
        {
            for (int i = 0; i < evs.Count; i++)
            {
                var e = evs[i]; switch (e.K)
                {
                    case EvKind.Offering: if (e.S != null && g.Phase is Phase.Play or Phase.Free) Give(e.S, new Vector3(e.X, e.Y, e.Z), e.A); break;
                    case EvKind.Erupt: Startle(g.Vents.Count > 0 ? new Vector3(g.Vents[Mathf.Clamp(e.I, 0, g.Vents.Count - 1)].X, 0, g.Vents[Mathf.Clamp(e.I, 0, g.Vents.Count - 1)].Z) : Vector3.zero, 10 + 22 * e.A); break;
                    case EvKind.Lightning: Startle(new Vector3(e.X, e.Y, e.Z), 14); break;
                    case EvKind.Bought when e.S == "whale": whaleIn = 0; break;
                }
            }
        }
    }
}
