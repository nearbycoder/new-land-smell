// One button and a direction, from whatever is in the player's hands: mouse, finger, pen, keyboard or gamepad, polled straight from the Input System.
// Fills PlayerHand for the rules and turns the camera. Screen points are pixels with the origin at the bottom left.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Scripting;

namespace NLS
{
    public enum Device : byte { Mouse, Touch, Pen, Keys, Pad }

    [Preserve]
    public sealed class Hand : MonoBehaviour, IView
    {
        public static Hand I;
        public static Device LastDevice { get; private set; } = Device.Mouse;       // for the right hint: "hold", "hold Space", "hold A"
        public static event Action<Device> DeviceChanged;
        public static bool Hold { get; private set; }
        public static bool Aim { get; private set; }                                // the pull point is somewhere on the world
        public static Vector3 Point { get; private set; }                           // where it is
        public static Vector2 Screen_ { get; private set; }                         // the pointer in pixels, wherever it is
        public static float Pull { get; private set; }                              // 0..1, eased: how strongly the player is pulling right now (the diorama leans by it)
        public static bool Steering => aim == Aimer.Stick;                          // a keyboard or gamepad moves the point, so a soft cursor is drawn on the land
        public static event Action<Vector3> Tapped;                                 // a press shorter than a fifth of a second
        /// <summary>Set by the pilot and by tests: real devices are ignored and this hand is used.</summary>
        public static bool Fake; public static PlayerHand FakeHand;

        enum Aimer : byte { None, Pointer, Finger, Stick }
        static Aimer aim; static Vector2 stick = new(9, -7), stickV; static float fingerLeft;
        static bool mouseHold, penHold, keyHold, padHold, touchHold, orbiting, waiting, gesture; static bool placing; static float touchAt, pulse, downAt; static int first = -1;
        static readonly HashSet<int> onUi = new(); static readonly List<int> gone = new(); static Vector2 firstPos, lastMouse; static float lastGap; static Vector2 lastMid; static bool two;
        const float FingerWait = .12f;                                              // a second finger inside this time means "turn the island", so nothing erupts

        static bool Blocks(Vector2 p) { try { return Ui.I && Ui.I.Blocks(p); } catch (Exception e) { Main.Oops("Ui.Blocks", e); return false; } }
        public static bool Modal { get { try { return Ui.I && Ui.I.Modal; } catch (Exception e) { Main.Oops("Ui.Modal", e); return false; } } }

        void Awake() { I = this; LastDevice = Application.isMobilePlatform ? Device.Touch : Device.Mouse; DeviceChanged = null; Tapped = null; Fake = false; aim = Aimer.None; Drop(); }
        public void Begin(Game g) { }

        /// <summary>Let go of everything: focus lost, a page opened, the game replaced.</summary>
        public static void Drop() { mouseHold = penHold = keyHold = padHold = touchHold = orbiting = waiting = gesture = two = Hold = false; first = -1; pulse = 0; onUi.Clear(); Rumble(0, 0); }

        static void Use(Device d) { if (d == LastDevice) return; LastDevice = d; try { DeviceChanged?.Invoke(d); } catch (Exception e) { Main.Oops("Hand.DeviceChanged", e); } }

        public static void Fill(ref PlayerHand h)
        {
            float dt = Time.unscaledDeltaTime;
            if (Fake) { h = FakeHand; Hold = h.Hold; Aim = h.Aim; Point = new Vector3(h.X, Main.G.F.Top(h.X, h.Z), h.Z); Pull = Mathf.MoveTowards(Pull, h.Hold ? 1 : h.Aim ? .35f : 0, dt * 3); return; }
            bool was = Hold, busy = Modal; var rig = Rig.I;
            Mice(busy, dt); Fingers(busy, dt); Keys(busy, dt); Pads(busy, dt);
            if (busy) { mouseHold = penHold = touchHold = keyHold = padHold = false; pulse = 0; }
            pulse = Mathf.Max(0, pulse - dt); Hold = mouseHold || penHold || keyHold || padHold || touchHold || pulse > 0;
            // where
            Aim = false; if (!busy) switch (aim)
                {
                    case Aimer.Pointer: if (Inside(Screen_) && (Hold || !Blocks(Screen_))) { Aim = true; Point = At(Screen_); } break;
                    case Aimer.Finger: if (first >= 0 || (fingerLeft -= dt) > 0 || Main.G.Erupting) { Aim = true; Point = At(firstPos); } break;       // the lava still wants to know where the finger was
                    case Aimer.Stick: Aim = true; Point = new Vector3(stick.x, Main.G.F.Top(stick.x, stick.y), stick.y); break;
                }
            if (Hold && !Aim) { Aim = true; if (aim == Aimer.None) Point = new Vector3(stick.x, 0, stick.y); }
            if (Hold && !was) { downAt = Time.unscaledTime; placing = Ui.I && Ui.I.Placing; }
            if (was && !Hold && Time.unscaledTime - downAt < .2f && !busy && !placing) Tap(Point);
            Pull = Mathf.MoveTowards(Pull, Hold || Main.G.Erupting && Aim ? 1 : Aim ? .3f : 0, dt * (Hold ? 3.5f : 1.6f));
            h.Hold = Hold; h.Aim = Aim; h.X = Point.x; h.Z = Point.z;
        }
        // A tap opens a door where one fits; holding never does, so nobody opens one by accident. Taps that are plainly meant as a spit of lava are left alone.
        static void Tap(Vector3 p)
        {
            var g = Main.G; if (g.Phase is Phase.Play or Phase.Free && g.CanPlaceVent)
            {
                bool land = g.F.Ground(p.x, p.z) > g.F.SeaY + .15f, pool = g.F.Pool[Field.At(Field.CX(p.x), Field.CX(p.z))] > .08f, door = false;
                if (g.DoorSlots > 0) foreach (var v in g.Vents) if (v.Undersea && !v.Open && (v.X - p.x) * (v.X - p.x) + (v.Z - p.z) * (v.Z - p.z) < 81) door = true;
                if (door || pool && g.GeyserSlots > 0 || land && g.SideSlots > 0 || g.Level("quick") == 0 && g.SideSlots + g.DoorSlots > 0) g.PlaceVent(p.x, p.z);
            }
            try { Tapped?.Invoke(p); } catch (Exception e) { Main.Oops("Hand.Tapped", e); }
        }

        static bool Inside(Vector2 p) => p.x >= 0 && p.y >= 0 && p.x <= Screen.width && p.y <= Screen.height;

        static void Mice(bool busy, float dt)
        {
            var m = Mouse.current; if (m != null)
            {
                var p = m.position.ReadValue(); bool moved = (p - lastMouse).sqrMagnitude > 2; lastMouse = p;
                // Browsers send a mouse along with every finger; while a finger is down the mouse is only its echo.
                bool echo = first >= 0 || LastDevice == Device.Touch && Time.unscaledTime - touchAt < .8f;
                if (!echo)
                {
                    if (moved || m.leftButton.wasPressedThisFrame || m.rightButton.wasPressedThisFrame) { Use(Device.Mouse); aim = Aimer.Pointer; Screen_ = p; }
                    if (m.leftButton.wasPressedThisFrame && !busy && Inside(p) && !Blocks(p)) mouseHold = true;
                    bool side = m.rightButton.isPressed || m.middleButton.isPressed;
                    if ((m.rightButton.wasPressedThisFrame || m.middleButton.wasPressedThisFrame) && !busy && !Blocks(p)) orbiting = true; if (!side || busy) orbiting = false;
                    if (orbiting) { var d = m.delta.ReadValue() / Mathf.Max(400, Screen.height); Rig.I?.Orbit(d.x * 200, -d.y * 90); }
                    float w = m.scroll.ReadValue().y; if (w != 0 && !busy && Inside(p) && !Blocks(p)) { if (Mathf.Abs(w) >= 20) w /= 120; Rig.I?.Zoom(Mathf.Clamp(w, -2.5f, 2.5f) * .14f, At(p)); }
                }
                if (!m.leftButton.isPressed) mouseHold = false;
            }
            else mouseHold = orbiting = false;
            var n = Pen.current; if (n != null && n.inRange.isPressed | n.tip.isPressed)
            {
                var p = n.position.ReadValue(); Use(Device.Pen); aim = Aimer.Pointer; Screen_ = p; if (n.tip.wasPressedThisFrame && !busy && !Blocks(p)) penHold = true; if (!n.tip.isPressed) penHold = false;
            }
            else penHold = false;
        }

        static void Fingers(bool busy, float dt)
        {
            var s = Touchscreen.current; if (s == null) { touchHold = waiting = gesture = false; first = -1; return; }
            var all = s.touches; int n = 0; Vector2 a = default, b = default; bool firstHere = false; gone.Clear();
            for (int i = 0; i < all.Count; i++)
            {
                var t = all[i]; int id = t.touchId.ReadValue(); if (!t.press.isPressed) { if (id != 0 && onUi.Count > 0) onUi.Remove(id); if (id == first && t.press.wasReleasedThisFrame) firstPos = t.position.ReadValue(); continue; }
                var p = t.position.ReadValue(); if (t.press.wasPressedThisFrame) { Use(Device.Touch); if (busy || Blocks(p)) onUi.Add(id); }
                if (onUi.Contains(id)) continue; touchAt = Time.unscaledTime;
                if (first < 0 && !gesture && t.press.wasPressedThisFrame) { first = id; firstPos = p; waiting = true; downTouch = Time.unscaledTime; }
                if (id == first) { firstHere = true; firstPos = p; Screen_ = p; aim = Aimer.Finger; fingerLeft = 2.5f; }
                if (n == 0) a = p; else if (n == 1) b = p; n++;
            }
            float held = Time.unscaledTime - downTouch;
            if (n >= 2)
            {
                if (waiting || touchHold && held < .2f) { waiting = touchHold = false; first = -1; }        // it was never a hold
                gesture = true; float gap = Mathf.Max(8, Vector2.Distance(a, b)); var mid = (a + b) * .5f;
                if (two && Rig.I != null) { float k = 1f / Mathf.Max(320, Mathf.Min(Screen.width, Screen.height)); var d = (mid - lastMid) * k; if (d.sqrMagnitude < .09f) Rig.I.Orbit(d.x * 150, -d.y * 70); Rig.I.Zoom(Mathf.Clamp(Mathf.Log(gap / lastGap), -.4f, .4f), At(mid)); }
                two = true; lastGap = gap; lastMid = mid;
            }
            else two = false;
            if (first >= 0 && !firstHere)
            {
                if (waiting) pulse = .1f;           // a quick tap: shorter than the wait, but it still counts
                first = -1; waiting = touchHold = false;
            }
            if (waiting && held >= FingerWait) { waiting = false; touchHold = true; }
            if (n == 0) { gesture = false; first = -1; touchHold = waiting = false; }
        }
        static float downTouch;

        static void Keys(bool busy, float dt)
        {
            var k = Keyboard.current; if (k == null) { keyHold = false; return; }
            if (!k.spaceKey.isPressed) keyHold = false; if (busy) return;
            if (k.spaceKey.wasPressedThisFrame) { Use(Device.Keys); keyHold = true; if (aim == Aimer.None || aim == Aimer.Pointer && !Inside(Screen_)) aim = Aimer.Stick; }
            if (k.ctrlKey.isPressed || k.leftMetaKey.isPressed || k.altKey.isPressed) return;
            var v = new Vector2((k.dKey.isPressed || k.rightArrowKey.isPressed ? 1 : 0) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1 : 0), (k.wKey.isPressed || k.upArrowKey.isPressed ? 1 : 0) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1 : 0));
            if (v != Vector2.zero) { Use(Device.Keys); Walk(v.normalized, dt); } else if (LastDevice == Device.Keys) stickV = Vector2.MoveTowards(stickV, Vector2.zero, dt * 8);
            float o = (k.qKey.isPressed ? 1 : 0) - (k.eKey.isPressed ? 1 : 0), z = (k.equalsKey.isPressed || k.numpadPlusKey.isPressed || k.pageUpKey.isPressed ? 1 : 0) - (k.minusKey.isPressed || k.numpadMinusKey.isPressed || k.pageDownKey.isPressed ? 1 : 0);
            if (o != 0) { Use(Device.Keys); Rig.I?.Orbit(o * dt * 75, 0); } if (z != 0) { Use(Device.Keys); Rig.I?.Zoom(z * dt * 1.3f, Point); }
            if (k.homeKey.wasPressedThisFrame || k.cKey.wasPressedThisFrame) Rig.I?.Home();
        }
        static void Pads(bool busy, float dt)
        {
            var g = Gamepad.current; if (g == null) { padHold = false; return; }
            if (rumble > 0 && (rumble -= dt) <= 0) Rumble(0, 0);
            if (!g.buttonSouth.isPressed) padHold = false; if (busy) return;
            if (g.buttonSouth.wasPressedThisFrame) { Use(Device.Pad); padHold = true; if (aim != Aimer.Stick) aim = Aimer.Stick; }
            var l = g.leftStick.ReadValue(); var r = g.rightStick.ReadValue(); float z = g.rightTrigger.ReadValue() - g.leftTrigger.ReadValue();
            if (l.sqrMagnitude > .02f) { Use(Device.Pad); Walk(l * l.magnitude, dt); } else if (LastDevice == Device.Pad) stickV = Vector2.MoveTowards(stickV, Vector2.zero, dt * 8);
            if (r.sqrMagnitude > .02f) { Use(Device.Pad); Rig.I?.Orbit(-r.x * dt * 95, r.y * dt * 45); }
            if (Mathf.Abs(z) > .05f) { Use(Device.Pad); Rig.I?.Zoom(z * dt * 1.4f, Point); }
            if (g.rightStickButton.wasPressedThisFrame) Rig.I?.Home();
        }
        static void Walk(Vector2 v, float dt)
        {
            if (aim != Aimer.Stick) { if (Aim) stick = new Vector2(Point.x, Point.z); aim = Aimer.Stick; }
            stickV = Vector2.MoveTowards(stickV, v, dt * 6); float yaw = Rig.I ? Rig.I.Yaw * Mathf.Deg2Rad : 0, s = Rig.I ? Mathf.Clamp(Rig.I.Distance * .34f, 9, 42) : 26, c = Mathf.Cos(yaw), n = Mathf.Sin(yaw);
            stick += new Vector2(stickV.x * c + stickV.y * n, -stickV.x * n + stickV.y * c) * (s * dt); float m = stick.magnitude; if (m > 61) stick *= 61 / m;
        }

        // ---- pointer to world: march over the heights and the sea, no physics
        /// <summary>Where a screen point touches the land, the lava or the sea. Pointing at the sky gives the edge of the world that way.</summary>
        public static Vector3 At(Vector2 screen) { var c = Rig.Cam; if (!c) return Vector3.zero; return Cast(c.ScreenPointToRay(screen)); }
        public static Vector3 Cast(Ray r)
        {
            var f = Main.G.F; var o = r.origin; var d = r.direction; float sea = f.SeaY; bool under = o.y < sea; const float R = Field.Half - .5f;
            float t0 = 0, t1 = 900; Slab(o.x, d.x, R, ref t0, ref t1); Slab(o.z, d.z, R, ref t0, ref t1);
            float water = !under && d.y < -1e-4f ? (sea - o.y) / d.y : float.MaxValue;
            if (t1 > t0)
            {
                float top = Mathf.Max(sea, Main.G.Peak + sea) + 3; if (o.y + d.y * t0 > top && d.y < 0) t0 = Mathf.Max(t0, (top - o.y) / d.y);
                float end = Mathf.Min(t1, water), t = t0, last = t0; int n = 0;
                while (t < end && n++ < 420)
                {
                    float x = o.x + d.x * t, y = o.y + d.y * t, z = o.z + d.z * t, h = y - f.Top(x, z);
                    if (h <= 0) { for (int i = 0; i < 6; i++) { float m = (last + t) * .5f; if (o.y + d.y * m > f.Top(o.x + d.x * m, o.z + d.z * m)) last = m; else t = m; } return new Vector3(o.x + d.x * t, o.y + d.y * t, o.z + d.z * t); }
                    last = t; t += Mathf.Clamp(h * .55f, .3f, 4);
                }
            }
            if (water < 900) { var p = o + d * water; float m = new Vector2(p.x, p.z).magnitude; if (m > 62) { p.x *= 62 / m; p.z *= 62 / m; } p.y = sea; return p; }
            var e = new Vector2(o.x + d.x * 400, o.z + d.z * 400); float l = Mathf.Max(1, e.magnitude); e *= Mathf.Min(1, 62 / l); return new Vector3(e.x, under ? f.Top(e.x, e.y) : sea, e.y);
        }
        static void Slab(float o, float d, float R, ref float t0, ref float t1)
        {
            if (Mathf.Abs(d) < 1e-6f) { if (Mathf.Abs(o) > R) t1 = -1; return; } float a = (-R - o) / d, b = (R - o) / d; if (a > b) (a, b) = (b, a); t0 = Mathf.Max(t0, a); t1 = Mathf.Min(t1, b);
        }

        // ---- a gamepad feels the eruption
        static float rumble;
        static void Rumble(float low, float high) { try { Gamepad.current?.SetMotorSpeeds(low, high); } catch { } }
        static void Kick(float a, float s) { a *= Prefs.ShakeAmount; if (LastDevice != Device.Pad || a < .02f) return; Rumble(a, a * .6f); rumble = Mathf.Max(rumble, s); }

        public void Frame(Game g, float dt, float alpha) => Ring(g, dt);
        public void OnEvents(Game g, List<Ev> evs)
        {
            if (LastDevice == Device.Pad) for (int i = 0; i < evs.Count; i++) if (evs[i].K == EvKind.Erupt) Kick(Mathf.Clamp01(.15f + evs[i].A * .6f), .25f + evs[i].A * .4f); else if (evs[i].K is EvKind.JustRight or EvKind.FirstRock or EvKind.Breakthrough) Kick(.7f, .35f);
        }
        public void OnQuality(int tier) { }
        public void OnReset(Game g) { stick = new Vector2(9, -7); Drop(); }

        // ---- the soft cursor for keyboard and gamepad: a warm ring lying on whatever is there
        Mesh ring; Material mat; MeshRenderer show; Vector3[] v; Color32[] col; float seen; const int S = 40;
        void Ring(Game g, float dt)
        {
            bool on = Aim && Steering && !Fake && g.Phase is Phase.Play or Phase.Free or Phase.Title; seen = Mathf.MoveTowards(seen, on && Aim && Steering ? 1 : 0, dt * 4); if (seen <= 0) { if (show && show.enabled) show.enabled = false; return; }
            if (!show) Build(); show.enabled = true; float s = Rig.I ? Mathf.Clamp(Rig.I.Distance * .016f, .5f, 2.2f) : 1.2f, puls = Prefs.Calm ? 0 : Mathf.Sin(Main.RealTime * 3) * .06f, r0 = s * (Hold ? .62f : .9f + puls), w = s * .16f; var p = Point; var f = g.F;
            for (int i = 0; i <= S; i++)
            {
                float a = i * Mathf.PI * 2 / S, cx = Mathf.Cos(a), cz = Mathf.Sin(a); for (int k = 0; k < 3; k++) { float r = r0 + (k - 1) * w, x = p.x + cx * r, z = p.z + cz * r; v[i * 3 + k] = new Vector3(x, Mathf.Max(f.Top(x, z), g.Act == 5 ? -999 : f.SeaY) + .14f + s * .05f, z); }
            }
            float glow = seen * (Hold ? 1 : .75f); var mid = new Color(1, .62f, .28f, glow); for (int i = 0; i < col.Length; i++) col[i] = i % 3 == 1 ? (Color32)mid : new Color32(255, 120, 40, 0);
            ring.vertices = v; ring.colors32 = col; ring.bounds = new Bounds(p, Vector3.one * 12);
        }
        void Build()
        {
            v = new Vector3[(S + 1) * 3]; col = new Color32[v.Length]; var uv = new Vector2[v.Length]; var t = new int[S * 12]; for (int i = 0; i < v.Length; i++) uv[i] = new Vector2(.5f, .5f);
            for (int i = 0, n = 0; i < S; i++) for (int k = 0; k < 2; k++) { int a = i * 3 + k, b = a + 3; t[n++] = a; t[n++] = b; t[n++] = a + 1; t[n++] = b; t[n++] = b + 1; t[n++] = a + 1; }
            ring = new Mesh { name = "cursor" }; ring.MarkDynamic(); ring.vertices = v; ring.uv = uv; ring.colors32 = col; ring.triangles = t;
            var o = new GameObject("cursor"); o.transform.SetParent(transform, false); o.AddComponent<MeshFilter>().sharedMesh = ring; show = o.AddComponent<MeshRenderer>(); show.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; show.receiveShadows = false;
            mat = new Material(Refs.HasShader("NLS/Glow") ? Refs.Shader("NLS/Glow") : Shader.Find("Sprites/Default") ?? Refs.Shader("NLS/Glow")) { renderQueue = 3100 }; mat.SetFloat("_Kind", 3); show.sharedMaterial = mat;      // kind 3 draws vertex colours at world positions
        }
    }
}
