// The camera: a long lens looking down on a small world. It frames the island by its real size, drifts a little, leans with the pull, and tells the story shots.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.Scripting;

namespace NLS
{
    [Preserve]
    public sealed class Rig : MonoBehaviour, IView
    {
        public static Rig I;
        public static Camera Cam { get; private set; }                      // the one world camera; exists before any view begins
        public const float Near = 18, Far = 170;                            // closest and farthest the player can go
        public float Yaw => yaw;                                            // degrees; 0 looks along +z
        public float Distance { get; private set; } = 90;                   // from the lens to what it looks at
        public Vector3 Focus { get; private set; }                          // what it looks at
        public float Closeness => Mathf.InverseLerp(70, Near, Distance);    // 1 when you could count the buttons on a shirt
        public bool Taken => taken;                                         // the Inside has the camera
        /// <summary>Screen edges covered by panels, 0..1 of the screen: x left, y right, z top, w bottom. The island is centred in what is left. The UI sets it.</summary>
        public static Vector4 Inset;
        /// <summary>Points the camera somewhere for captures: yaw, elevation, distance; NaN gives it back.</summary>
        public static Vector3 Pose = new(float.NaN, 0, 0); public static Vector3? PoseAt;
        public static float TryLens, TryElev;                               // added to the lens and the elevation, to compare framings from the command line

        // what the player asked for
        const float Start = 12; float yaw = Start, yawTo = Start, tilt, tiltTo, zoom, zoomTo; Vector3 near; float hands = -99, userAt = -99;      // tilt: degrees added to the elevation; zoom: ln(distance / fitting distance)
        // what the island is
        Vector3 mid; float size = 14, tall; Vector3 midTo; float sizeTo = 14, tallTo; float scan;
        // what the moment is
        float rest, dive, above = 1, sleepYaw, ending, down; Vector2 leanTo, leanAt, leanV; Vector3 little; bool haveLittle;
        // a look
        Vector3 lookAt; float lookDist, lookFor, lookT = 99, lookW, lookGap;
        // somebody else has it
        bool taken; Vector3 takeP; Quaternion takeR = Quaternion.identity; float takeFov = 40, takeW, takeSpeed = 1e6f;
        Vector3 pos; Quaternion rot = Quaternion.identity; float fov = 26; bool fresh = true; Phase was; Transform tr; int warm = 3;

        public static void MakeCamera()
        {
            if (Cam) return; var old = Camera.main; var o = old ? old.gameObject : new GameObject("Eye"); o.tag = "MainCamera"; DontDestroyOnLoad(o); Cam = old ? old : o.AddComponent<Camera>(); if (!o.GetComponent<AudioListener>()) o.AddComponent<AudioListener>();
            Cam.fieldOfView = 26; Cam.nearClipPlane = 1; Cam.farClipPlane = 2400; Cam.allowHDR = true; Cam.allowMSAA = true; Cam.clearFlags = CameraClearFlags.Skybox; Cam.cullingMask = ~(1 << 7);     // 7 is only for the mirror
            var d = Cam.GetUniversalAdditionalCameraData(); d.renderPostProcessing = true; d.renderShadows = true; o.transform.SetPositionAndRotation(new Vector3(-40, 30, -70), Quaternion.Euler(20, 28, 0));
        }
        void Awake() { I = this; MakeCamera(); tr = Cam.transform; Inset = Vector4.zero; Pose = new Vector3(float.NaN, 0, 0); PoseAt = null; TryLens = TryElev = 0; }
        public void Begin(Game g) { Fresh(g); }
        public void OnQuality(int tier) { }
        public void OnReset(Game g) => Fresh(g);
        void Fresh(Game g)
        {
            yaw = yawTo = Start; tilt = tiltTo = zoom = zoomTo = 0; lookT = 99; lookFor = 0; lookW = 0; haveLittle = false; ending = 0; sleepYaw = 0; scan = 0; Measure(g); mid = midTo; size = sizeTo; tall = tallTo; was = g.Phase; above = Deep(g) ? 0 : 1; fresh = true; warm = 3; rest = g.Phase == Phase.Title ? 1 : 0; down = Deep(g) ? 1 : 0;
        }

        // ---- what others may ask
        /// <summary>Turn and tilt, in degrees.</summary>
        public void Orbit(float dYaw, float dTilt) { yawTo += dYaw; tiltTo = Mathf.Clamp(tiltTo + dTilt, -22, 38); User(); }
        /// <summary>In is positive. `at` is the place that should stay under the pointer.</summary>
        public void Zoom(float by, Vector3 at)
        {
            float before = Dist(zoomTo), a = zoomTo - by, fit = Fitting(); a = Mathf.Clamp(a, Mathf.Log(Near / fit), Mathf.Log(Mathf.Max(Far, fit * 1.25f) / fit)); zoomTo = a; User();
            if (by > 0) near = Vector3.Lerp(zoom > -.15f ? at : near, at, Mathf.Clamp01(1.6f * by)); else if (before > fit) near = mid; hands = Main.RealTime;
        }
        /// <summary>Back to the whole island.</summary>
        public void Home() { zoomTo = 0; tiltTo = 0; near = mid; User(); }
        void User() { userAt = hands = Main.RealTime; if (lookT < lookFor) lookT = Mathf.Max(lookT, lookFor); rest = Mathf.Min(rest, .6f); }

        /// <summary>A short look at something that matters. It never takes the hold away, gives way to the player's own hand on the camera, and does not come twice in a row.</summary>
        public void Look(Vector3 at, float distance, float seconds, bool must = false)
        {
            if (taken || Main.Speed > 4) return; if (!must && (Prefs.Calm || lookGap > 0 || Main.RealTime - userAt < 4 || lookT < lookFor)) return;
            lookAt = at; lookDist = Mathf.Clamp(distance, 14, 200); lookFor = Mathf.Clamp(seconds, .8f, 12); lookT = 0; lookGap = lookFor + 9;
        }
        /// <summary>Another place owns the camera (the Inside does). Call it every frame or once; seconds = how long the blend lasts, 0 cuts.</summary>
        public void Take(Vector3 p, Quaternion r, float f, float seconds = 0) { taken = true; takeP = p; takeR = r; takeFov = f; if (seconds <= 0) takeW = 1; takeSpeed = seconds <= 0 ? 1e6f : 1 / seconds; }
        public void Give(float seconds = 0) { taken = false; takeSpeed = seconds <= 0 ? 1e6f : 1 / seconds; if (seconds <= 0) takeW = 0; }

        // ---- how big the island is, from the land itself: middle and spread of everything dry, plus the vents
        void Measure(Game g)
        {
            var f = g.F; float sea = f.SeaY; double sx = 0, sz = 0, sr = 0; int n = 0; bool deep = Deep(g);
            if (!deep) for (int z = 1; z < Field.N; z += 3) for (int x = 1; x < Field.N; x += 3) { int i = z * Field.N + x; if (f.M[i] == Mat.Old || f.H[i] + f.L[i] <= sea) continue; float wx = Field.WX(x), wz = Field.WX(z); sx += wx; sz += wz; sr += wx * wx + wz * wz; n++; }
            Vector2 v = Vector2.zero; int k = 0; float vy = -999; for (int i = 0; i < g.Vents.Count; i++) { var e = g.Vents[i]; if (!e.Open || e.Kind == 3) continue; v += new Vector2(e.X, e.Z); k++; if (i == 0) vy = e.Y; }
            if (k > 0) v /= k; if (vy < -900) vy = f.Top(v.x, v.y);
            if (n < 6) { midTo = new Vector3(v.x, 0, v.y); sizeTo = 10; tallTo = 0; }
            else
            {
                float mx = (float)(sx / n), mz = (float)(sz / n); float rms = Mathf.Sqrt(Mathf.Max(0, (float)(sr / n) - mx * mx - mz * mz)); midTo = new Vector3(mx, 0, mz); sizeTo = rms * 1.5f + 4; tallTo = Mathf.Max(0, g.Peak);
            }
            for (int i = 0; i < g.Vents.Count; i++) { var e = g.Vents[i]; if (e.Open && e.Kind != 3) sizeTo = Mathf.Max(sizeTo, new Vector2(e.X - midTo.x, e.Z - midTo.z).magnitude + 5); }
            sizeTo = Mathf.Clamp(sizeTo, 10, 58);
            if (g.Act == 5 && !deep && g.Phase == Phase.Play) sizeTo = Mathf.Max(sizeTo, 36);      // the breakthrough: everybody's boats are in the picture
            if (deep) { midTo = new Vector3(v.x, vy - sea, v.y); sizeTo = Mathf.Lerp(26, 20, Mathf.Clamp01(g.Depth / 4000)); tallTo = 0; }
        }

        /// <summary>Under four thousand metres of water, until the summit breaks the surface.</summary>
        static bool Deep(Game g) => g.Act == 5 && g.Phase == Phase.Play && !(g.Climax >= 3 && g.ClimaxT >= 5);

        // ---- the lens: long, a little wider when far and when the picture is narrow
        float Aspect => Mathf.Max(.3f, (float)Cam.pixelWidth / Mathf.Max(1, Cam.pixelHeight));
        float Lens(float d) { float f = Mathf.Lerp(30, 34, Mathf.InverseLerp(30, 170, d)); float a = Aspect; if (a < 1) f = Mathf.Lerp(f, 44, Mathf.InverseLerp(1, .45f, a)); return f + TryLens; }
        float Elev(float d) => Mathf.Lerp(25, 20, Mathf.InverseLerp(Near, 50, d)) - Mathf.InverseLerp(80, 180, d) * 2.5f + TryElev;        // low enough for the horizon and the older islands on it, high enough to point at the far shore
        float Fitting()
        {
            float d = 90; for (int i = 0; i < 3; i++)
            {
                float f = Lens(d) * Mathf.Deg2Rad * .5f, tv = Mathf.Tan(f), th = tv * Aspect, e = Elev(d) * Mathf.Deg2Rad, freeW = Mathf.Clamp(1 - Inset.x - Inset.y, .4f, 1), freeH = Mathf.Clamp(1 - Inset.z - Inset.w, .35f, 1);
                float high = (size * Mathf.Sin(e) + tall * .5f * Mathf.Cos(e)) * 1.4f, wide = size * 1.12f; d = Mathf.Max(high / (tv * freeH), wide / (th * freeW)) + size * .3f;
            }
            return Mathf.Clamp(d, 34, 330);
        }
        float Dist(float z) => Mathf.Clamp(Fitting() * Mathf.Exp(z), Near, Mathf.Max(Far, Fitting() * 1.25f));

        static float Ease(float a, float b, float rate, float dt) => Mathf.Lerp(a, b, 1 - Mathf.Exp(-rate * dt));
        static float S(float x) { x = Mathf.Clamp01(x); return x * x * (3 - 2 * x); }

        public void Frame(Game g, float dt, float alpha)
        {
            float t = Main.RealTime; bool calm = Prefs.Calm; if ((scan -= dt) <= 0) { scan = .5f; Measure(g); }
            if (g.Phase != was) { Turn(g, was); was = g.Phase; }
            float follow = warm > 0 ? 1e3f : 1; if (warm > 0) warm--; bool deep = Deep(g); if (!deep && down > .99f && g.Phase == Phase.Play) scan = 0;
            mid = Vector3.Lerp(mid, midTo, 1 - Mathf.Exp(-dt * follow * (deep ? 1.6f : .6f))); size = Ease(size, sizeTo, .5f * follow, dt); tall = Ease(tall, tallTo, .5f * follow, dt);
            yaw = Ease(yaw, yawTo, 7, dt); tilt = Ease(tilt, tiltTo, 6, dt); zoom = Ease(zoom, zoomTo, 5.5f, dt);

            // nobody is steering or holding: the camera lowers itself until the horizon and the older islands come into the picture
            bool still = t - hands > 14 && !g.Holding && !g.Erupting && !Hand.Modal && g.Phase is Phase.Play or Phase.Free && zoomTo > -.35f;
            float restTo = g.Phase == Phase.Title ? 1 : still && !calm ? .72f : 0; if (g.Holding || g.Erupting) hands = Mathf.Max(hands, t - 6); rest = Mathf.MoveTowards(rest, restTo, dt * (restTo > rest ? .07f : g.Phase == Phase.Title ? 1 : .55f));
            float scene = g.Phase is Phase.Dormant or Phase.Choose ? 1 : 0; dive = Ease(dive, scene, scene > dive ? .8f : 1.4f, dt); ending = Ease(ending, g.Phase == Phase.Ending ? 1 : g.Phase == Phase.Credits ? 2 : 0, .5f, dt);
            if (scene > 0) sleepYaw += dt * (calm ? 1.2f : 5) * dive;

            // where and from where
            float d = Dist(zoom), fit = Fitting(), close = Mathf.Clamp01((fit - d) / Mathf.Max(6, fit * .45f)); var at = Vector3.Lerp(mid, near, S(close));
            if (Hand.Steering && close > .3f) { near = Vector3.Lerp(near, Hand.Point, 1 - Mathf.Exp(-dt * 1.5f)); }                                                  // a stick needs the camera to come along
            down = Mathf.MoveTowards(down, deep ? 1 : 0, dt * .45f); float dw = S(down);
            float gy = g.F.SeaY + (deep ? mid.y - 3 : Mathf.Lerp(tall * .22f, Mathf.Max(0, g.F.Top(at.x, at.z) - g.F.SeaY) + .8f, S(close))); at.y = fresh ? gy : Mathf.Lerp(Focus.y, gy, 1 - Mathf.Exp(-dt * 3));
            float e = Elev(d) + tilt, r = S(rest); e = Mathf.Lerp(e, Mathf.Min(e, 13.5f + tilt), r); d = Mathf.Lerp(d, d * 1.08f, r); float y = yaw + sleepYaw;

            if (dw > 0)
            {   // beside the seamount, looking slightly up its flank; it climbs because the summit climbs
                float up = Mathf.Clamp01(g.Depth / 400); d = Mathf.Lerp(d, Mathf.Lerp(42, 48, up) * Mathf.Exp(Mathf.Clamp(zoom, -1.1f, .45f)), dw); e = Mathf.Lerp(e, Mathf.Lerp(8, 13, up) + tilt * .6f, dw);
            }
            if (dive > .001f) { float k = S(dive); d = Mathf.Lerp(d, fit * 1.08f, k); e = Mathf.Lerp(e, 14, k); at = Vector3.Lerp(at, new Vector3(mid.x, g.F.SeaY + tall * .3f, mid.z), k); }
            if (g.Phase == Phase.Ending) { little = new Vector3(g.LittleX, 0, g.LittleZ); haveLittle = true; }
            if (ending > .001f)
            {   // you, the small one, and the line of islands behind you both
                float k = S(Mathf.Min(1, ending)), c = S(ending - 1); var you = g.Vents.Count > 0 ? new Vector3(g.Vents[0].X, 0, g.Vents[0].Z) : mid; var pair = haveLittle ? (you + little) * .5f : mid + new Vector3(12, 0, 5); float span = haveLittle ? new Vector2(little.x - you.x, little.z - you.z).magnitude * .5f + 11 : 26;
                float th = Mathf.Tan(Lens(110) * Mathf.Deg2Rad * .5f) * Aspect, far = Mathf.Clamp(span * 1.25f / th, 62, 300); pair.y = g.F.SeaY + 2 + c * 4; at = Vector3.Lerp(at, pair, k); d = Mathf.Lerp(d, far * (1 + c * .35f), k); e = Mathf.Lerp(e, 9 + c * 2 + Mathf.Clamp(tilt, -4, 20), k); if (g.Phase == Phase.Credits && !calm) sleepYaw += dt * .55f;
            }

            // a look at something
            lookGap -= dt; if (lookT < lookFor + 1.5f) lookT += dt; float lw = lookT < lookFor ? 1 : 0; lookW = Mathf.MoveTowards(lookW, lw, dt * (lw > lookW ? .85f : .7f)); float held = g.Holding && lookW < 1 ? .5f : 1;
            if (lookW > .001f) { float k = S(lookW) * held; at = Vector3.Lerp(at, lookAt + Vector3.up * .5f, k * .85f); d = Mathf.Lerp(d, Mathf.Min(d, lookDist), k); e = Mathf.Lerp(e, Mathf.Clamp(e - 4, 14, 40), k); }

            // breathing
            if (!calm) { float a = .35f + .65f * S(Mathf.Clamp01((d - 20) / 60)); y += (Mathf.Sin(t * .083f) * 2.4f + Mathf.Sin(t * .037f + 1) * 1.6f) * a; e += Mathf.Sin(t * .061f + 2) * .8f * a; d *= 1 + Mathf.Sin(t * .047f) * .012f; }

            // the whole diorama leans towards the pull
            float yr = y * Mathf.Deg2Rad; var pull = Hand.Aim && !Hand.Modal && !taken ? new Vector2(Hand.Point.x - at.x, Hand.Point.z - at.z) / Mathf.Max(18, size * 1.4f) : Vector2.zero; pull = Vector2.ClampMagnitude(pull, 1) * (Hand.Pull * (calm ? .15f : 1));
            leanTo = new Vector2(pull.x * Mathf.Cos(yr) - pull.y * Mathf.Sin(yr), pull.x * Mathf.Sin(yr) + pull.y * Mathf.Cos(yr)); leanV += ((leanTo - leanAt) * 26 - leanV * 8.5f) * dt; leanAt += leanV * dt;
            float roll = leanAt.x * 2.6f; e -= leanAt.y * 2.4f; var right = new Vector3(Mathf.Cos(yr), 0, -Mathf.Sin(yr)); at += (right * leanAt.x + new Vector3(Mathf.Sin(yr), 0, Mathf.Cos(yr)) * leanAt.y) * Mathf.Min(3.2f, d * .025f);

            if (!float.IsNaN(Pose.x)) { y = Pose.x; e = Pose.y; d = Pose.z; roll = 0; if (PoseAt.HasValue) { at = PoseAt.Value; } }
            e = Mathf.Clamp(e, deep ? -8 : 5, 68); fov = Lens(d);

            // centre the island in what the panels leave free, with a little more sea in front than behind
            float tanV = Mathf.Tan(fov * Mathf.Deg2Rad * .5f), oy = Inset.w - Inset.z + .17f * (1 - S(close)) * (1 - dw), ox = Inset.x - Inset.y, tip = Mathf.Atan(tanV * oy) * Mathf.Rad2Deg, side = Mathf.Atan(tanV * Aspect * ox) * Mathf.Rad2Deg;
            tip += r * (deep ? 0 : 2.5f) * (float.IsNaN(Pose.x) ? 1 : 0);           // at rest the island sits low and the sky gets room
            rot = Quaternion.Euler(e, y, 0); pos = at - rot * Vector3.forward * d; rot = rot * Quaternion.Euler(-tip, -side, 0) * Quaternion.Euler(0, 0, roll);

            // never inside a hill, never in the skin of the sea
            var f = g.F; float sea = f.SeaY; if (Mathf.Abs(pos.x) < Field.Half && Mathf.Abs(pos.z) < Field.Half) pos.y = Mathf.Max(pos.y, f.Top(pos.x, pos.z) + 2.5f);
            above = Mathf.MoveTowards(above, deep ? 0 : 1, dt * .8f);
            float dry = Mathf.Max(pos.y, sea + 2.2f), wet = Mathf.Min(pos.y, sea - 3.5f); pos.y = above >= 1 ? dry : above <= 0 ? wet : Mathf.Lerp(wet, dry, S(above));

            fresh = false; Focus = at; Distance = d;
            takeW = Mathf.MoveTowards(takeW, taken ? 1 : 0, dt * takeSpeed); float w = S(takeW); if (w > 0) { pos = Vector3.Lerp(pos, takeP, w); rot = Quaternion.Slerp(rot, takeR, w); fov = Mathf.Lerp(fov, takeFov, w); }
            float sh = Prefs.ShakeAmount * (calm ? .25f : 1), far01 = Mathf.Clamp(d / 70, .35f, 1.6f); var q = rot; if (Clean(Shake.Offset) && Clean(Shake.Angles)) { pos += rot * Shake.Offset * (sh * far01); q = rot * Quaternion.Euler(Shake.Angles * sh); }
            tr.SetPositionAndRotation(pos, q); if (Mathf.Abs(Cam.fieldOfView - fov) > .001f) Cam.fieldOfView = fov; Cam.nearClipPlane = w > .5f ? .1f : Mathf.Clamp(d * .04f, .3f, 4); Tiers.Fit(w > .5f ? 40 : d);
        }
        static bool Clean(Vector3 v) => v.sqrMagnitude < 1e4f;        // false for NaN too

        void Turn(Game g, Phase from)
        {
            if (from == Phase.Title) { hands = Main.RealTime; }
            if (g.Phase is Phase.Dormant) { zoomTo = 0; tiltTo = 0; lookT = 99; }
            if (g.Phase is Phase.Play or Phase.Free && from is Phase.Choose or Phase.Dormant or Phase.Credits) { sleepYaw = 0; float yy = yaw; Fresh(g); yaw = yy; yawTo = Start + Mathf.Round((yy - Start) / 360) * 360; dive = ending = 0; rest = .8f; hands = Main.RealTime - 5; Blink(-9); }
            if (g.Phase is Phase.Ending) { Fresh(g); rest = 0; ending = above = 1; down = dive = 0; Blink(5); }
        }

        // Another place all at once: out of the dark after a sleep, out of the light after the breakthrough. The film's exposure does it and comes back by itself.
        static void Blink(float stops) { if (Air.I) Air.I.Flash = Prefs.Flashes ? stops : -Mathf.Abs(stops); }

        bool arrived;
        public void OnEvents(Game g, List<Ev> evs)
        {
            for (int i = 0; i < evs.Count; i++)
            {
                var e = evs[i]; var p = new Vector3(e.X, e.Y, e.Z); switch (e.K)
                {
                    case EvKind.FirstRock: Look(p, 28, 3.2f, !Prefs.Calm); break;                               // the first rock, and the gull that lands on it
                    case EvKind.Feature: if (!string.IsNullOrEmpty(e.S)) { if (p == Vector3.zero && e.I >= 0 && e.I < g.Features.Count) { var q = g.Features[e.I]; p = new Vector3(q.X, q.Y, q.Z); } Look(p, 34, 2.8f); } break;
                    case EvKind.Arrive: if (!arrived && g.People <= 2) Look(p, 26, 3.4f); arrived = true; break;
                    case EvKind.RequestDone: if (e.X != 0 || e.Z != 0) Look(p, 36, 2.2f); break;
                    case EvKind.ElderSpeaks: Look(p, 34, 4.5f, true); break;
                    case EvKind.Breakthrough: zoomTo = 0; tiltTo = 0; scan = 0; break;
                    case EvKind.ActStart: arrived = false; break;
                }
            }
        }
    }
}
