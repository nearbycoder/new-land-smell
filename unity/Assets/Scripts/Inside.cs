// The upgrade screen as a place: the volcano sawn in half, six rooms down one glowing throat, at y = -300 where nobody on the island can see it.
//   Inside.I.Open() / Close()          the dive and the way back up. Active is true from the first moment of the dive to the end of the climb
//   Inside.I.Spot(id)                  world position of an upgrade's bud (zero: not there)      ScreenPos(id): the same in pixels, origin bottom left
//   Inside.I.Hover(id), Focus(room)    choose a bud (the camera comes along), look at a room      Selected: id of the chosen bud
//   Inside.I.Pop(id)                   the bud shudders and bursts open (done by itself on EvKind.Bought)
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Scripting;

namespace NLS
{
    [Preserve, DefaultExecutionOrder(900)]
    public sealed class Inside : MonoBehaviour, IView
    {
        public static Inside I;
        public static event Action<string> Popped;                              // a bud has burst open: for sound and vibration
        public bool Active { get; private set; }                                // the camera belongs to the Inside, or is on its way
        public bool Deep => Active && dive >= Half;                             // past the turning point: only the Inside is drawn
        public Vector3 CamPos { get; private set; } public Quaternion CamRot { get; private set; } = Quaternion.identity; public float CamFov { get; private set; } = 32;
        public string Selected { get; private set; } public int Room { get; private set; }
        /// <summary>Seconds a bud must be held to buy it. HoldBuys off leaves buying to the UI alone.</summary>
        public const float HoldFor = .55f; public static bool HoldBuys = true; public float Held => held < 0 ? 0 : Mathf.Clamp01(held / HoldFor);

        const float Y0 = -300, Cy0 = -6.2f, Step = 11, Long = .9f, Half = .45f; const int N = 6, Layer = 6, PoolLayer = 5;
        static readonly Vector3 O = new(0, Y0, 0);
        struct Cave { public float X, Y, W, H, Side; }
        static readonly Cave[] C = new Cave[N];
        struct Pocket { public float X, Y, RX, RY, D; }
        static readonly List<Pocket> pockets = new();
        static readonly Color[] Hue = { new(1f, .62f, .16f), new(1f, .30f, .20f), new(.10f, .86f, .62f), new(.30f, .50f, 1f), new(.95f, .36f, .78f), new(1f, .42f, .12f) };

        sealed class Bud
        {
            public UpDef D; public Vector3 P; public Quaternion R; public Transform T; public MeshRenderer Shell, Core, Gem, Full, Halo; public Material MShell, MCore, MGem, MHalo; public UpState S = UpState.Hidden; public int Lv;
            public float Open, OpenV, Grow, GrowV, Glow, Hot, Focus, Shake, Crack = -1, Halo_, Seed, Size = 1, Dim; public bool Can;
        }
        readonly List<Bud> buds = new(); readonly Dictionary<string, Bud> by = new(); Bud sel;

        Game g; Transform root; Material mWall, mMagma, mPool, mSea, mSpark, mVeil; readonly List<Material> mats = new(); GameObject veil; Camera cam; int tier = 2; bool built; int step;
        float dive, scroll, scrollV, aim, sway, swayTo, side, sideV; Vector3 fromP; Quaternion fromR; float fromF; int maskWas; bool maskSet, shaftsWas; float slow, t0, surge, flow, held = -1; Vector2 pressAt, lastAt; bool pressed, dragging, spent; Vector2 look, lookTo;
        readonly float[] life = new float[N], lifeTo = new float[N], seen = new float[N], seenTo = new float[N], flash = new float[N];
        readonly Vector4[] la = new Vector4[8], lc = new Vector4[8], ll = new Vector4[8], bp = new Vector4[4], bc = new Vector4[4]; int burst; float litT = 99; Vector3 litP; Color litC;
        UnityEngine.UIElements.VisualElement muted;

        void Awake()
        {
            I = this; for (int i = 0; i < N; i++) { float s = i % 2 == 0 ? 1 : -1; C[i] = new Cave { X = i == 5 ? 0 : s * 1.15f, Y = Cy0 - Step * i - (i == 5 ? .5f : 0), W = i == 5 ? 5.7f : 4.9f, H = i == 5 ? 4.3f : 3.35f, Side = s }; }
            for (int i = 0; i < 4; i++) bp[i] = new Vector4(0, 0, 0, 99);
        }
        void OnDestroy() { Restore(); if (I == this) I = null; foreach (var m in mats) if (m) Destroy(m); if (rt) rt.Release(); }

        // ------------------------------------------------------------------ for the others
        public void Open() { if (g == null || Active && !closing) return; Finish(); if (!Active) { TakeCamera(); } closing = false; Active = true; root.gameObject.SetActive(true); veil.SetActive(true); States(true); if (sel == null) scroll = aim = StartRoom(); Snd("inside_open"); }
        public void Close() { if (!Active || closing) return; closing = true; held = -1; Snd("inside_close"); }
        bool closing;
        public void Toggle() { if (Active && !closing) Close(); else Open(); }
        /// <summary>Where the bud of an upgrade is in the world; zero when there is nothing to see of it yet.</summary>
        public Vector3 Spot(string id) => id != null && by.TryGetValue(id, out var b) && b.S != UpState.Hidden ? O + b.P + b.R * new Vector3(0, .5f, .1f) : Vector3.zero;
        public Vector2 ScreenPos(string id) { var p = Spot(id); if (p == Vector3.zero || !Cam) return new Vector2(-9999, -9999); var s = Cam.WorldToScreenPoint(p); return s.z > 0 ? new Vector2(s.x, s.y) : new Vector2(-9999, -9999); }
        public void Hover(string id) { Bud b = null; if (id != null) by.TryGetValue(id, out b); if (b == sel) return; sel = b; Selected = b?.D.Id; if (b != null && !pressed) Come(b); }
        public void Focus(int room) { aim = Mathf.Clamp(room, 0, N - 1); }
        public void Pop(string id) { if (id == null || !by.TryGetValue(id, out var b)) return; if (!built || !Active) { b.Shake = 0; States(true); return; } b.Crack = 0; b.Shake = 1; }
        public bool Buy(string id) { if (g == null || !g.Buy(id)) { if (id != null && by.TryGetValue(id, out var b)) b.Shake = .5f; return false; } return true; }

        float StartRoom() { for (int i = 0; i < N; i++) foreach (var b in buds) if (b.D.Chamber == i && b.Can) return i; return Mathf.Clamp(Room, 0, N - 1); }
        void Come(Bud b) { aim = b.D.Chamber; }
        static void Snd(string id, float vol = 1, float pitch = 1) { if (Sound.I) try { Sound.I.Play(id, null, vol, pitch); } catch { } }
        Camera Cam { get { if (!cam) cam = Rig.Cam ? Rig.Cam : Camera.main; return cam; } }

        // ------------------------------------------------------------------ IView
        public void Begin(Game game) { g = game; Skeleton(); States(true); }
        public void OnReset(Game game) { g = game; if (Active) { closing = false; dive = 0; Active = false; Restore(); if (root) root.gameObject.SetActive(false); if (veil) veil.SetActive(false); } sel = null; Selected = null; States(true); }
        public void OnQuality(int q) { tier = q; }
        public void OnEvents(Game game, List<Ev> evs)
        {
            for (int i = 0; i < evs.Count; i++) switch (evs[i].K)
                {
                    case EvKind.Bought: Pop(evs[i].S); slow = 0; break;
                    case EvKind.Unlocked: slow = 0; break;
                    case EvKind.CantAfford: if (evs[i].S != null && by.TryGetValue(evs[i].S, out var b)) b.Shake = Mathf.Max(b.Shake, .45f); break;
                    case EvKind.Erupt: if (Active) { surge = Mathf.Max(surge, .5f + evs[i].A); if (!Prefs.Calm) Shake.Add(.18f * evs[i].A); } break;
                }
        }
        public void Frame(Game game, float dt, float alpha)
        {
            g = game; if (!built) { Build(); }                                   // a slice of the rock each frame, so the first visit does not hitch
            if (!Active) return;
            dive = Mathf.MoveTowards(dive, closing ? 0 : Long, dt); if (closing && dive <= 0) { Active = closing = false; Restore(); root.gameObject.SetActive(false); veil.SetActive(false); return; }
            if ((slow -= dt) < 0) { slow = .2f; States(false); }
            Input_(dt); Animate(dt); Move(dt); Lights(dt); if (Rig.I) Rig.I.Take(CamPos, CamRot, CamFov);
        }
        void LateUpdate() { if (Active && Cam) { cam.transform.SetPositionAndRotation(CamPos, CamRot); cam.fieldOfView = CamFov; if (Deep) Reflect(); } }

        // ------------------------------------------------------------------ the still water on the floor: a second camera under it looks up at the same room. One floor at a time, half the pixels, and only from Medium up.
        Camera mir; RenderTexture rt; readonly RenderPipeline.StandardRequest rq = new(); static readonly int MirT = Shader.PropertyToID("_InMirror"), MirP = Shader.PropertyToID("_InMirrorP");
        void Reflect()
        {
            float y = Y0 + PoolY(C[Room]); bool on = tier > 0 && Lab.On(Lab.Mirror) && CamPos.y > y + .4f; Shader.SetGlobalVector(MirP, new Vector4(0, y - Y0, 0, on ? 1 : 0)); if (!on) return;
            if (!mir)
            {
                mir = new GameObject("InsideMirror").AddComponent<Camera>(); mir.transform.SetParent(transform, false); mir.enabled = false; mir.clearFlags = CameraClearFlags.SolidColor; mir.backgroundColor = Color.black; mir.allowHDR = true; mir.allowMSAA = false; mir.cullingMask = 1 << Layer;
                var u = mir.GetUniversalAdditionalCameraData(); u.renderPostProcessing = false; u.renderShadows = false; u.antialiasing = AntialiasingMode.None; u.requiresColorOption = CameraOverrideOption.Off; u.requiresDepthOption = CameraOverrideOption.Off; if (UniversalRenderPipeline.asset && UniversalRenderPipeline.asset.rendererDataList.Length > 1) u.SetRenderer(1);
            }
            int pw = cam.targetTexture ? cam.targetTexture.width : cam.pixelWidth, ph = cam.targetTexture ? cam.targetTexture.height : cam.pixelHeight, k = tier >= 2 ? 2 : 3, w = Mathf.Clamp(pw / k, 64, 1280), h = Mathf.Clamp(ph / k, 64, 900); if (!rt || rt.width != w || rt.height != h) { if (rt) { rt.Release(); Destroy(rt); } rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGBHalf) { name = "InsideMirror", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp }; rt.Create(); }
            static Vector3 M(Vector3 v) => new(v.x, -v.y, v.z); mir.transform.SetPositionAndRotation(new Vector3(CamPos.x, 2 * y - CamPos.y, CamPos.z), Quaternion.LookRotation(M(CamRot * Vector3.forward), M(CamRot * Vector3.up))); mir.fieldOfView = CamFov; mir.aspect = (float)pw / ph; mir.nearClipPlane = cam.nearClipPlane; mir.farClipPlane = 90; mir.ResetProjectionMatrix();
            var v2 = mir.worldToCameraMatrix; Vector3 n = v2.MultiplyVector(Vector3.up).normalized, o = v2.MultiplyPoint(new Vector3(CamPos.x, y - .03f, CamPos.z)); mir.projectionMatrix = mir.CalculateObliqueMatrix(new Vector4(n.x, n.y, n.z, -Vector3.Dot(o, n)));
            Shader.SetGlobalTexture(MirT, Texture2D.blackTexture); rq.destination = rt; if (RenderPipeline.SupportsRenderRequest(mir, rq)) RenderPipeline.SubmitRenderRequest(mir, rq); Shader.SetGlobalTexture(MirT, rt);
        }
        static float PoolY(in Cave k) => k.Y - k.H + .17f;

        // ------------------------------------------------------------------ camera
        void TakeCamera()
        {
            dive = 0; if (!Cam) return; fromP = cam.transform.position; fromR = cam.transform.rotation; fromF = cam.fieldOfView; maskWas = cam.cullingMask; nearWas = cam.nearClipPlane; farWas = cam.farClipPlane; flagsWas = cam.clearFlags; backWas = cam.backgroundColor; maskSet = false; if (Air.I) shaftsWas = Air.I.Shafts;
        }
        float tiltWas = .75f, nearWas = 1, farWas = 2400; CameraClearFlags flagsWas = CameraClearFlags.Skybox; Color backWas;
        void Restore()
        {
            if (Rig.I && Rig.I.Taken) Rig.I.Give(0); if (maskSet && Cam) { cam.cullingMask = maskWas; cam.GetUniversalAdditionalCameraData().renderShadows = true; cam.nearClipPlane = nearWas; cam.farClipPlane = farWas; cam.clearFlags = flagsWas; cam.backgroundColor = backWas; if (Air.I) { Air.I.Shafts = shaftsWas; Air.I.Tilt = tiltWas; Air.I.Focus = -1; } } maskSet = false;
        }
        void Below(bool on)
        {
            if (!Cam || on == maskSet) return;
            if (on) { maskSet = true; cam.cullingMask = 1 << Layer | 1 << PoolLayer; cam.GetUniversalAdditionalCameraData().renderShadows = false; cam.nearClipPlane = .5f; cam.farClipPlane = 220; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(.004f, .003f, .004f); if (Air.I) { Air.I.Shafts = false; tiltWas = Air.I.Tilt; Air.I.Tilt = .3f; } } else { var r = Rig.I; Rig keep = r; maskSet = true; Restore(); if (keep) keep.Take(CamPos, CamRot, CamFov); }
        }
        float Aspect => Cam ? cam.aspect : 1.78f;
        void Move(float dt)
        {
            float asp = Mathf.Max(Aspect, .3f), tall = Mathf.InverseLerp(1.15f, .6f, asp), fov = Mathf.Lerp(33, 50, tall), view = Mathf.Max(Mathf.Lerp(11.6f, 12.4f, tall), Mathf.Lerp(12.7f, 10.7f, tall) / asp);
            float dist = view * .5f / Mathf.Tan(fov * .5f * Mathf.Deg2Rad), room = C[0].Y - scroll * Step; var mouse = Vector2.ClampMagnitude(look, 1) * (Prefs.Calm ? 0 : 1);
            // a hand held camera on a very slow crane: never quite still, leans with the pointer so that the depth can be felt
            float t = Main.RealTime, br = Prefs.Calm ? 0 : 1; int ra = Mathf.Clamp(Mathf.FloorToInt(scroll), 0, N - 2); float cx = tall * Mathf.Lerp(C[ra].X, C[ra + 1].X, Mathf.SmoothStep(0, 1, scroll - ra));       // a narrow screen follows the rooms from side to side
            var at = new Vector3(cx + side * .5f, room + .1f - tall * view * .13f, -1.2f); var p = at + new Vector3(side - mouse.x * 1.5f + br * .25f * Mathf.Sin(t * .21f), 1.9f + mouse.y * .8f + br * .14f * Mathf.Sin(t * .27f + 1), dist + 1.2f);
            if (!Prefs.Calm && surge > 0) p += new Vector3(Mathf.PerlinNoise(t * 21, 0) - .5f, Mathf.PerlinNoise(0, t * 23) - .5f, 0) * (.10f * Mathf.Min(surge, 1.5f) * Prefs.ShakeAmount);
            var q = Quaternion.LookRotation(at - p); float d = dive / Long;
            if (d >= 1) { CamPos = O + p; CamRot = q; CamFov = fov; Below(true); Veil(0); if (Air.I) Air.I.Focus = dist + 3; return; }
            if (Prefs.Calm) { Veil(1 - Mathf.Abs(d * 2 - 1)); if (dive >= Half) { CamPos = O + p; CamRot = q; CamFov = fov; Below(true); } else { CamPos = fromP; CamRot = fromR; CamFov = fromF; Below(false); } return; }
            if (dive < Half)
            {   // out there: fall towards the vent and through the sea floor
                float k = dive / Half, e = k * k * (.35f + .65f * k); var v = g.Vents.Count > 0 ? new Vector3(g.Vents[0].X, -3, g.Vents[0].Z) : new Vector3(0, -3, 0); CamPos = Vector3.Lerp(fromP, v, e * .93f); CamRot = Quaternion.Slerp(fromR, Quaternion.LookRotation(v - fromP + Vector3.up * .01f), Mathf.Min(1, k * 1.6f)); CamFov = Mathf.Lerp(fromF, fromF * 1.5f, k * k); Below(false); Veil(Mathf.InverseLerp(.45f, .95f, k));
            }
            else
            {   // in here: come down along the cut and slow to a stop
                float k = (dive - Half) / Half, e = 1 - Mathf.Pow(1 - k, 3); CamPos = O + p + new Vector3(0, (1 - e) * 15, -(1 - e) * dist * .35f); CamRot = Quaternion.Slerp(q * Quaternion.Euler(28, 0, 0), q, e); CamFov = Mathf.Lerp(fov * 1.35f, fov, e); Below(true); Veil(1 - Mathf.InverseLerp(.05f, .55f, k));
            }
        }
        float veilK; void Veil(float k) { veilK = Prefs.Calm ? Mathf.SmoothStep(0, 1, k) : k; bool on = k > .002f; if (veil.activeSelf != on) veil.SetActive(on); if (on && Cam) veil.transform.position = CamPos + CamRot * Vector3.forward * 2; veil.layer = Deep ? Layer : 0; }

        // ------------------------------------------------------------------ hands: drag, wheel and right stick look around, holding a bud buys it. Choosing with keys and pad is the UI's ring, which calls Hover.
        void Input_(float dt)
        {
            float px = Cam ? Mathf.Max(1, cam.pixelHeight) : 1080; Vector2 at = default; bool down = false, has = false; var ts = Touchscreen.current; var m = Mouse.current;
            if (ts != null && (ts.primaryTouch.press.isPressed || pressed && m == null)) { at = ts.primaryTouch.position.ReadValue(); down = ts.primaryTouch.press.isPressed; has = down; lookTo = Vector2.zero; } else if (m != null) { at = m.position.ReadValue(); down = m.leftButton.isPressed; has = true; if (cam && Application.isFocused) lookTo = new Vector2(at.x / Mathf.Max(1, cam.pixelWidth) * 2 - 1, at.y / px * 2 - 1); }
            look = Vector2.Lerp(look, lookTo, 1 - Mathf.Exp(-dt * 3)); if (closing || dive < Half) { pressed = dragging = false; held = -1; return; }
            float view = 2 * Mathf.Tan(CamFov * .5f * Mathf.Deg2Rad) * Mathf.Abs(CamPos.z + 1), unit = view / px;
            if (down && !pressed) { bool card = OnCard(at); pressed = !card; dragging = false; spent = false; pressAt = lastAt = at; scrollV = 0; held = -1; if (pressed) { var b = Near(at, 60); if (b != null) { Hover(b.D.Id); held = 0; } } }
            else if (pressed && down)
            {
                var d = at - lastAt; lastAt = at; if (!dragging && (at - pressAt).magnitude > px * .018f) { dragging = true; held = -1; }
                if (dragging) { float k = d.y * unit / Step; scroll += k * (scroll < -.45f || scroll > N - .6f ? .35f : 1); scrollV = Mathf.Lerp(scrollV, k / Mathf.Max(dt, .001f), .4f); side = Mathf.Clamp(side + d.x * unit * .5f, -2.6f, 2.6f); aim = scroll; }
            }
            else if (pressed && !down) { pressed = false; if (dragging) { aim = Mathf.Clamp(Mathf.Round(scroll + Mathf.Clamp(scrollV * .22f, -1.4f, 1.4f)), 0, N - 1); } dragging = false; held = -1; Unmute(); }
            if (m != null && has && !OnCard(at)) { float w = m.scroll.ReadValue().y; if (w != 0) { if (Mathf.Abs(w) >= 20) w /= 120; wheel -= Mathf.Clamp(w, -2, 2) * .5f; if (Mathf.Abs(wheel) >= .45f) { aim = Mathf.Clamp(Mathf.Round(aim) + Math.Sign(wheel), 0, N - 1); wheel = 0; } } else wheel = Mathf.MoveTowards(wheel, 0, dt); }
            var p = Gamepad.current; if (p != null) { var v = p.rightStick.ReadValue(); if (v.sqrMagnitude > .06f) { aim = Mathf.Clamp(aim - v.y * dt * 2.6f, -.35f, N - .7f); side = Mathf.Clamp(side - v.x * dt * 5, -2.6f, 2.6f); stick = true; } else if (stick) { stick = false; aim = Mathf.Clamp(Mathf.Round(aim), 0, N - 1); } if (HoldBuys && Selected != null && p.buttonSouth.wasPressedThisFrame) spent = true; }
            var kb = Keyboard.current; if (kb != null) { if (kb.pageDownKey.wasPressedThisFrame) aim = Mathf.Min(N - 1, Mathf.Round(aim) + 1); if (kb.pageUpKey.wasPressedThisFrame) aim = Mathf.Max(0, Mathf.Round(aim) - 1); if (kb.homeKey.wasPressedThisFrame) aim = 0; if (kb.endKey.wasPressedThisFrame) aim = N - 1; }
            // holding: light gathers in the seams, then it gives
            if (held >= 0 && pressed && !dragging && HoldBuys && sel != null && sel.S == UpState.Open && !spent)
            {
                held += dt; sel.Shake = Mathf.Max(sel.Shake, Held * .5f); sel.Hot = Mathf.Max(sel.Hot, Held * .8f);
                if (held >= HoldFor) { spent = true; held = -1; Mute(at); if (!Buy(sel.D.Id)) Snd("ui_no"); }
            }
            // the crane: follows the hand while dragging, else eases to where it should be
            if (!dragging) { scroll = Mathf.SmoothDamp(scroll, aim, ref scrollV, Prefs.Calm ? .12f : .30f, 40, dt); side = Mathf.SmoothDamp(side, 0, ref sideV, .9f, 40, dt); }
            scroll = Mathf.Clamp(scroll, -.7f, N - .45f); Room = Mathf.Clamp(Mathf.RoundToInt(scroll), 0, N - 1);
        }
        float wheel; bool stick;
        Bud Near(Vector2 at, float px) { Bud best = null; float bd = px * Mathf.Max(1, (Cam ? cam.pixelHeight : 1080) / 1080f); foreach (var b in buds) { if (b.S == UpState.Hidden) continue; float d = (ScreenPos(b.D.Id) - at).magnitude; if (d < bd) { bd = d; best = b; } } return best; }
        // The UI lays round targets over the buds; those are ours to press. Anything else flat (the label, the way back) is not.
        bool OnCard(Vector2 at)
        {
            var u = Ui.I; if (!u || u.Root?.panel == null) return false; if (u.InsideIsOpen && Near(at, 40) != null) return false; var e = u.Root.panel.Pick(u.ToPanel(at)); if (e == null || e == u.Root) return false;
            for (var x = e; x != null && x != u.Root; x = x.hierarchy.parent) if (x is Tag || x is Btn) return true; return false;
        }
        // The bud has burst under the finger: letting go must not buy the next level as well.
        void Mute(Vector2 at) { var u = Ui.I; if (!u || u.Root?.panel == null) return; for (var x = u.Root.panel.Pick(u.ToPanel(at)); x != null; x = x.hierarchy.parent) if (x is Btn) { muted = x; x.SetEnabled(false); return; } }
        void Unmute() { var x = muted; muted = null; if (x != null) x.schedule.Execute(() => x.SetEnabled(true)).ExecuteLater(120); }

        // ------------------------------------------------------------------ what the rules say about every bud
        void States(bool jump)
        {
            if (g == null || buds.Count == 0) return; for (int i = 0; i < N; i++) { lifeTo[i] = 0; seenTo[i] = 0; } double have = g.Offerings;
            for (int i = 0; i < buds.Count; i++)
            {
                var b = buds[i]; UpState s; int lv; double cost; try { s = g.State(b.D.Id); lv = g.Level(b.D.Id); cost = s is UpState.Open or UpState.Locked ? g.CostOf(b.D.Id) : 1e300; } catch { s = b.D.Act <= g.Act ? UpState.Locked : UpState.Hidden; lv = 0; cost = 1e300; }
                b.S = s; b.Can = s == UpState.Open && cost <= have; if (b.Lv != lv && !jump && lv > b.Lv && b.Crack < 0 && b.Shake <= 0) Pop(b.D.Id); b.Lv = lv; int c = b.D.Chamber; lifeTo[c] += Mathf.Clamp01(lv / (float)Mathf.Max(1, b.D.Max)) * .5f + (lv > 0 ? .5f : 0); if (s is UpState.Open or UpState.Locked or UpState.Maxed) seenTo[c] = 1; else if (s == UpState.Hint) seenTo[c] = Mathf.Max(seenTo[c], .35f);
                if (b.T.gameObject.activeSelf != (s != UpState.Hidden)) b.T.gameObject.SetActive(s != UpState.Hidden);
            }
            for (int i = 0; i < N; i++) { int n = 0; foreach (var b in buds) if (b.D.Chamber == i) n++; lifeTo[i] = Mathf.Sqrt(lifeTo[i] / Mathf.Max(1, n)); if (i == 5) seenTo[i] = Mathf.Max(seenTo[i], .10f); if (jump) { life[i] = lifeTo[i]; seen[i] = seenTo[i]; } }
            if (jump) foreach (var b in buds) { b.Open = b.Lv > 0 ? 1 : 0; b.OpenV = 0; b.Grow = Size(b); b.GrowV = 0; b.Crack = -1; b.Shake = 0; }
        }
        static float Size(Bud b) => b.Lv <= 0 ? .0f : b.S == UpState.Maxed ? 1 : .62f + .38f * (b.Lv - 1) / Mathf.Max(1, b.D.Max - 1);

        void Animate(float dt)
        {
            float t = Main.RealTime; surge = Mathf.MoveTowards(surge, 0, dt * .7f); for (int i = 0; i < 4; i++) bp[i].w += dt; litT += dt; for (int i = 0; i < N; i++) { life[i] = Mathf.MoveTowards(life[i], lifeTo[i], dt * .35f); seen[i] = Mathf.MoveTowards(seen[i], seenTo[i], dt * .8f); flash[i] = Mathf.MoveTowards(flash[i], 0, dt * 1.1f); }
            for (int i = 0; i < buds.Count; i++)
            {
                var b = buds[i]; if (b.S == UpState.Hidden) continue; float near = Mathf.Abs(b.D.Chamber - scroll); bool vis = near < (Aspect < 1 ? 2.2f : 1.4f); if (b.T.gameObject.activeSelf != vis) b.T.gameObject.SetActive(vis); if (!vis && b.Crack < 0) continue;
                if (b.Crack >= 0)
                {   // shudder, crack, then all the light at once
                    b.Crack += dt; b.Hot = Mathf.Max(b.Hot, b.Crack * 4); if (b.Crack > .20f) { b.Crack = -1; Burst(b); b.OpenV = 9; b.GrowV = 5; b.Shake = .35f; b.Hot = 1; Popped?.Invoke(b.D.Id); }
                }
                bool opened = b.Lv > 0 && b.Crack < 0; float to = opened ? 1 : b == sel && b.S == UpState.Open ? .10f + .05f * Held : 0, gt = opened ? Size(b) : 0; Spring(ref b.Open, ref b.OpenV, to, 130, 11, dt); Spring(ref b.Grow, ref b.GrowV, gt, 90, 9, dt); b.Grow = Mathf.Max(0, b.Grow); b.Shake = Mathf.MoveTowards(b.Shake, 0, dt * 2.6f); b.Hot = Mathf.MoveTowards(b.Hot, 0, dt * 1.8f); b.Focus = Mathf.MoveTowards(b.Focus, b == sel ? 1 : 0, dt * 6);
                float glow = b.S switch { UpState.Hint => .10f + .12f * Mathf.Max(0, Mathf.Sin(t * 1.3f + b.Seed * 40)), UpState.Locked => b.Lv > 0 ? .55f : .06f, UpState.Open => b.Can ? 1.35f : .55f, _ => 1.05f }; if (b.Lv > 0) glow = Mathf.Max(glow, .7f + .3f * b.Grow); glow *= 1 + .25f * b.Focus; b.Glow = Mathf.Lerp(b.Glow, glow, 1 - Mathf.Exp(-dt * 4)); b.Dim = Mathf.Lerp(b.Dim, b.S == UpState.Hint ? .42f : b.S == UpState.Locked ? .8f : 1, 1 - Mathf.Exp(-dt * 4));
                float sh = Prefs.Calm ? b.Shake * .3f : b.Shake; var q = new Vector4(b.Seed, Prefs.Flashes ? b.Hot : b.Hot * .4f, b.Focus, b.Dim); b.MShell.SetVector(P_, new Vector4(b.Open, 0, b.Glow, sh)); b.MShell.SetVector(Q_, q); b.MCore.SetVector(P_, new Vector4(0, b.Lv > 0 && b.Open > .5f ? .55f : 1, b.Glow, sh)); b.MCore.SetVector(Q_, q);
                bool gem = b.Grow > .02f, full = b.S == UpState.Maxed && b.D.Max > 1 || b.D.Max == 1 && b.Lv > 0; if (b.Gem.enabled != (gem && !full)) b.Gem.enabled = gem && !full; if (b.Full.enabled != (gem && full)) b.Full.enabled = gem && full; b.MGem.SetVector(P_, new Vector4(0, b.Grow * (full ? b.D.Max > 1 ? .74f : .60f : 1), b.Glow, sh)); b.MGem.SetVector(Q_, q);
                float pulse = .8f + .2f * Mathf.Sin(t * 2.2f + b.Seed * 30), halo = b.S == UpState.Hint ? .02f : b.Can ? .34f * pulse : b.Lv > 0 ? .16f + .08f * b.Grow : b.S == UpState.Open ? .09f * pulse : .015f; b.Halo_ = Mathf.Lerp(b.Halo_, halo + b.Focus * .06f + b.Hot * .5f, 1 - Mathf.Exp(-dt * 6)); b.MHalo.SetVector(P_, new Vector4((1.5f + .35f * b.Grow + b.Hot * 1.2f) * b.Size, b.Halo_ * seen[b.D.Chamber], 0, 0));
                b.T.localScale = Vector3.one * (b.Size * (1 + .06f * b.Focus + .05f * Held * b.Focus));
            }
        }
        static void Spring(ref float x, ref float v, float to, float k, float c, float dt) { dt = Mathf.Min(dt, .033f); v += (-k * (x - to) - c * v) * dt; x += v * dt; }
        void Burst(Bud b) { var p = b.P + b.R * new Vector3(0, .6f, .15f); bp[burst] = new Vector4(p.x, p.y, p.z, 0); bc[burst] = Color.Lerp(HueOf(b), new Color(1, .8f, .5f), .25f); burst = (burst + 1) % 4; litT = 0; litP = p + new Vector3(0, .2f, 1); litC = HueOf(b); flash[b.D.Chamber] = 1; lifeTo[b.D.Chamber] = Mathf.Max(lifeTo[b.D.Chamber], life[b.D.Chamber] + .02f); if (!Prefs.Calm) Shake.Add(b.D.Verb ? .4f : .25f); }
        static Color HueOf(Bud b) => Hue[b.D.Chamber];

        static readonly int P_ = Shader.PropertyToID("_P"), Q_ = Shader.PropertyToID("_Q"), Tint = Shader.PropertyToID("_Tint"), M_ = Shader.PropertyToID("_M");
        void Lights(float dt)
        {
            float t = Main.RealTime, press = g.Pressure; flow += dt * (.5f + press * 1.6f + surge * 3.2f + (g.Erupting ? 1.2f : 0)); float s = Mathf.Clamp(press * .45f + surge * .6f, 0, 1.3f); int n = 0; float reach = Aspect < 1 ? 2.3f : 1.5f; int mid = Mathf.Clamp(Mathf.RoundToInt(scroll), 0, N - 1);
            for (int d = 0; d < 3; d++)
            {
                int i = d == 0 ? mid : d == 1 ? mid + (scroll > mid ? 1 : -1) : mid - (scroll > mid ? 1 : -1); if (i < 0 || i >= N) { la[n] = new Vector4(0, -500, 0, 1); lc[n++] = Vector4.zero; la[n] = la[n - 1]; lc[n++] = Vector4.zero; continue; }
                var c = C[i]; float k = Mathf.Clamp01(reach - Mathf.Abs(i - scroll)) * Mathf.Lerp(.06f, 1, seen[i]), fl = .92f + .08f * Mathf.Sin(t * 5.1f + i * 3) * Mathf.Sin(t * 3.3f + i), a = life[i], f = flash[i];
                la[n] = new Vector4(c.X - c.Side * 2.1f, c.Y - c.H + 1.15f, i == 5 ? -.6f : -1.1f, 9.5f); var fire = new Color(1, .40f, .10f) * (k * fl * (3.0f + 2.2f * a + 2.4f * s)); lc[n++] = new Vector4(fire.r, fire.g, fire.b, .034f);
                la[n] = new Vector4(c.X + c.Side * 1.3f, c.Y + .7f, -1.0f, 8.5f); var h = Color.Lerp(Hue[i], Color.white, .18f) * (k * (.45f + 3.6f * a + 5 * f)); lc[n++] = new Vector4(h.r, h.g, h.b, .026f);
            }
            if (sel != null && sel.S != UpState.Hidden) { var h = Color.Lerp(HueOf(sel), new Color(1, .75f, .45f), .4f) * (sel.Focus * (1.0f + sel.Hot * 3)); var p = sel.P + sel.R * new Vector3(0, .9f, .3f) + Vector3.forward * .9f; la[6] = new Vector4(p.x, p.y, p.z, 3.4f); lc[6] = new Vector4(h.r, h.g, h.b, 0); } else lc[6] = Vector4.zero;
            { float k = Mathf.Exp(-litT * 3.4f) * 15 * (Prefs.Flashes ? 1 : .35f); la[7] = new Vector4(litP.x, litP.y, litP.z, 11); lc[7] = new Vector4(litC.r * k, litC.g * k, litC.b * k, 0); }
            for (int i = 0; i < N; i++) ll[i] = new Vector4(life[i], seen[i], flash[i], 0);
            Color sky = Shader.GetGlobalVector(Zen), hor = Shader.GetGlobalVector(Hor), sun = Shader.GetGlobalVector(SunC); if (sky.maxColorComponent < .01f) { sky = new Color(.20f, .38f, .62f); hor = new Color(.62f, .70f, .74f); sun = new Color(1.6f, 1.35f, 1.0f); }
            sky = Color.Lerp(sky, hor, .4f); float mx = Mathf.Max(sun.maxColorComponent, .3f); sun = sun / mx * Mathf.Clamp(mx, .7f, 1.7f); var sea = Color.Lerp(new Color(.02f, .22f, .30f), new Color(.03f, .30f, .32f), .5f) * Mathf.Clamp(sky.maxColorComponent + .35f, .5f, 1.3f);
            float cy = C[0].Y - scroll * Step; Shader.SetGlobalVector("_InO", O); Shader.SetGlobalVector("_InPar", new Vector4(t, s, flow, veilK)); Shader.SetGlobalVector("_InSky", sky); Shader.SetGlobalVector("_InSun", sun); Shader.SetGlobalVector("_InSea", sea); Shader.SetGlobalVector("_InLamp", new Vector4(.62f, .60f, .50f, .62f)); Shader.SetGlobalVector("_InLampC", new Vector4(side, cy + .5f, 0, 0));
            Shader.SetGlobalVectorArray("_InA", la); Shader.SetGlobalVectorArray("_InC", lc); Shader.SetGlobalVectorArray("_InLife", ll); Shader.SetGlobalVectorArray("_InBurst", bp); Shader.SetGlobalVectorArray("_InBurstC", bc);
        }
        static readonly int Zen = Shader.PropertyToID("_Zenith"), Hor = Shader.PropertyToID("_Horizon"), SunC = Shader.PropertyToID("_SunCol");

        // ------------------------------------------------------------------ building
        Material Mat(string kind, bool add = false, bool both = false) { var m = new Material(Refs.Shader("NLS/Inside")) { name = kind }; m.EnableKeyword(kind); m.SetFloat("_Cull", both ? 0 : 2); if (add) { m.SetFloat("_Src", (float)BlendMode.One); m.SetFloat("_Dst", (float)BlendMode.One); m.SetFloat("_ZW", 0); m.renderQueue = 3100; } mats.Add(m); return m; }
        MeshRenderer Put(string n, Mesh m, Material mat, Transform at, Vector3 p = default, Quaternion? r = null, float s = 1) { var o = new GameObject(n) { layer = Layer }; o.transform.SetParent(at, false); o.transform.localPosition = p; o.transform.localRotation = r ?? Quaternion.identity; o.transform.localScale = Vector3.one * s; o.AddComponent<MeshFilter>().sharedMesh = m; var q = o.AddComponent<MeshRenderer>(); q.sharedMaterial = mat; q.shadowCastingMode = ShadowCastingMode.Off; q.receiveShadows = false; q.lightProbeUsage = LightProbeUsage.Off; q.reflectionProbeUsage = ReflectionProbeUsage.Off; return q; }

        void Skeleton()
        {
            root = new GameObject("InsideRoot").transform; root.SetParent(transform, false); root.position = O; root.gameObject.SetActive(false); Models.Ready();
            mWall = Mat("IN_WALL"); mMagma = Mat("IN_MAGMA"); mPool = Mat("IN_POOL"); mPool.renderQueue = 2100; mSea = Mat("IN_SEA"); mSpark = Mat("IN_SPARK", true, true); mVeil = Mat("IN_VEIL", false, true); mVeil.SetFloat("_Src", (float)BlendMode.SrcAlpha); mVeil.SetFloat("_Dst", (float)BlendMode.OneMinusSrcAlpha); mVeil.SetFloat("_ZW", 0); mVeil.SetFloat("_ZT", (float)CompareFunction.Always); mVeil.renderQueue = 3900;
            veil = Put("Veil", Quad(1), mVeil, transform).gameObject; veil.SetActive(false); Shader.SetGlobalTexture("_InNoise", MakeNoise());
            var a = Refs.I.LandA; var b = Refs.I.LandN; if (a && b) { Shader.SetGlobalTexture("_InTexA", a); Shader.SetGlobalTexture("_InTexN", b); } else { Shader.SetGlobalTexture("_InTexA", Shader.GetGlobalTexture("_ThingA")); Shader.SetGlobalTexture("_InTexN", Shader.GetGlobalTexture("_ThingN")); }
            pockets.Clear(); foreach (var d in Decor) if (d.Hole > 0) pockets.Add(new Pocket { X = d.X - Mathf.Sin(d.Roll * Mathf.Deg2Rad) * d.HY, Y = d.Y + Mathf.Cos(d.Roll * Mathf.Deg2Rad) * d.HY, RX = d.HX, RY = d.HR, D = d.Hole });
            foreach (var d in Data.Ups) { var k = C[Mathf.Clamp(d.Chamber, 0, N - 1)]; var q = new Bud { D = d, Seed = (buds.Count * .618f + .13f) % 1, Dim = 1 }; q.P = Place(d, k, out q.R, out q.Size); buds.Add(q); by[d.Id] = q; Make(q); }
        }

        // The cut is looked at from +z, so +x is on the left of the picture.
        /// <summary>U across the room from left to right, V from the floor to the ceiling and at the same time from the front to the back, like seats in a theatre.</summary>
        static Vector3 Place(UpDef d, Cave k, out Quaternion r, out float size)
        {
            float u = (d.U - .5f) * 2, v = d.V; size = 1.05f; bool heart = d.Chamber == 5; float x = k.X - u * (k.W - 1.05f) * (heart ? 1.75f : 1.02f) * (1 - .12f * v * v), y = k.Y + Mathf.Lerp(-k.H + .75f, k.H - 1.05f, Mathf.InverseLerp(.14f, .90f, v)), z = Back(k, (y - k.Y) / k.H, heart) + .30f; if (heart) { z = -1.35f; if (v > .7f) y = k.Y + k.H - .12f; else y -= .6f; if (v < .4f) { y = k.Y - k.H + .42f; z = -.75f; } }
            var up = heart && v > .7f ? new Vector3(0, -1, .55f) : new Vector3(u * .16f, 1, Mathf.Lerp(.35f, .85f, v)); r = Quaternion.LookRotation(Vector3.Cross(Vector3.right, up.normalized).normalized * 1, up.normalized) * Quaternion.Euler(0, d.U * 777 % 60, 0); return new Vector3(x, y, z);
        }
        // How deep the back of a room is at a height, -1 floor .. 1 ceiling: it leans away like an apse.
        static float Back(in Cave k, float h, bool heart) => heart ? -6.6f : -Mathf.Lerp(2.5f, 4.9f, Mathf.SmoothStep(0, 1, (h + .95f) / 1.7f));

        void Make(Bud b)
        {
            var o = new GameObject(b.D.Id) { layer = Layer }; b.T = o.transform; b.T.SetParent(root, false); b.T.localPosition = b.P; b.T.localRotation = b.R; b.T.localScale = Vector3.one * b.Size; Color h = HueOf(b); Model shut = Models.Get("crystal_closed"), open = Models.Get("crystal_open"), full = Models.Get("crystal_max");
            Mesh Of(Model m, string node, Func<Mesh> or) { if (m.Ok) foreach (var n in m.Nodes) if (n.Name == node) return n.Mesh; return or(); }
            b.MShell = Mat("IN_BUD", false, true); b.MCore = Mat("IN_CRYSTAL"); b.MCore.SetVector(M_, new Vector4(1, 1, 0, 0)); b.MGem = Mat("IN_CRYSTAL"); b.MGem.SetVector(M_, new Vector4(0, 1.2f, 0, 0)); b.MHalo = Mat("IN_SPARK", true, true); foreach (var m in new[] { b.MShell, b.MCore, b.MGem, b.MHalo }) m.SetColor(Tint, h);
            b.Shell = Put("shell", Of(shut, "root", Shell), b.MShell, b.T); b.Core = Put("core", Of(shut, "light", () => Spike(1, .3f)), b.MCore, b.T); b.Gem = Put("gem", Of(open, "light", () => Spike(6, 1.1f)), b.MGem, b.T); b.Full = Put("full", Of(full, "light", () => Spike(14, 2)), b.MGem, b.T); b.Gem.enabled = b.Full.enabled = false; b.Halo = Put("halo", Quad(2, 4), b.MHalo, b.T);
        }

        // Things set into the rock: model, place, scale, turn, and the hole the wall leaves for it
        struct Dec { public string M; public float X, Y, Z, S, Yaw, Roll, Hole, HX, HY, HR; public float Glow; }
        static Dec D(string m, float x, float y, float z, float s, float yaw = 0, float roll = 0, float hole = 0, float hx = 0, float hy = 0, float hr = 0, float glow = 1) => new() { M = m, X = x, Y = y, Z = z, S = s, Yaw = yaw, Roll = roll, Hole = hole, HX = hx, HY = hy, HR = hr, Glow = glow };
        static float CY(int i) => Cy0 - Step * i;
        static readonly Dec[] Decor =
        {
            D("root_bundle", -1.5f, -3.15f, -1.7f, .62f, 20), D("root_bundle", 3.5f, -3.0f, -2.0f, .55f, 140), D("root_bundle", 5.6f, 1.0f, .15f, .8f, 60), D("root_bundle", -6.3f, .2f, .2f, .85f, 200), D("root_bundle", 2.4f, 2.3f, .1f, .7f, 100),
            D("fossil", 7.6f, CY(0) - 4.6f, -.36f, 1.25f, 0, 14, 1.5f, 1.02f, 1.0f, .94f), D("chamber_small", -8.7f, CY(0) - 1.4f, -.80f, 1, 0, -8, 2.4f, 1.78f, 1.2f, 1.17f, 1.1f), D("gas_cyst", -8.2f, CY(1) + 3.6f, -.52f, 1.35f, 0, 12, 1.7f, 1.32f, 1.0f, .98f), D("fossil", -5.9f, CY(1) - 5.0f, -.28f, .95f, 0, -40, 1.2f, .80f, .75f, .74f),
            D("chamber_small", 8.8f, CY(1) - 1.2f, -.80f, 1, 0, 10, 2.4f, 1.78f, 1.2f, 1.17f), D("chamber_small", -8.7f, CY(2) + 2.0f, -.80f, 1, 0, 5, 2.4f, 1.78f, 1.2f, 1.17f), D("gas_cyst", 7.9f, CY(3) + 2.4f, -.50f, 1.3f, 0, -10, 1.7f, 1.28f, .97f, .95f), D("fossil", 6.6f, CY(3) - 4.7f, -.32f, 1.1f, 0, 60, 1.4f, .92f, .87f, .85f), D("chamber_small", -8.7f, CY(4) + 2.4f, -.80f, 1, 0, -12, 2.4f, 1.78f, 1.2f, 1.17f), D("gas_cyst", 7.3f, CY(4) - 4.4f, -.42f, 1.1f, 0, 18, 1.5f, 1.08f, .83f, .82f),
            D("lantern_fungus", 4.9f, CY(0) - 3.05f, -1.5f, .85f, -20), D("lantern_fungus", -4.6f, CY(1) - 3.05f, -1.3f, .75f, 30), D("lantern_fungus", 4.9f, CY(2) - 3.0f, -1.6f, .8f, -35), D("lantern_fungus", 5.0f, CY(4) - 3.05f, -1.2f, .9f, -10), D("lantern_fungus", -1.9f, CY(4) - 3.15f, -2.0f, .6f, 60),
            D("valve_rock", 4.6f, CY(2) - .6f, -2.6f, .95f, -38), D("valve_rock", -2.3f, CY(2) + .9f, -4.3f, .95f, 22), D("valve_rock", -4.5f, CY(3) + .2f, -3.1f, .8f, 34),
            D("heart", 0, CY(5) - 4.75f, -3.7f, 1.16f, 0),
        };

        // Beside the heart there is no back wall to stand on: a boulder grows out of the side for each bud there.
        void Consoles()
        {
            var m = Models.Get("rock1"); if (!m.Ok || !m.Mesh) return; var t = Mat("IN_THING"); t.SetColor(Tint, new Color(.55f, .50f, .52f, 1)); t.SetVector(P_, Vector4.zero); t.SetVector(Q_, new Vector4(.3f, 0, 0, 1));
            foreach (var b in buds) if (b.D.Chamber == 5 && b.D.V is > .4f and < .7f) { float s = 2.5f / Mathf.Max(.1f, m.Bounds.size.x); for (int i = 0; i < 2; i++) Put("Console", m.Mesh, t, root, b.P + new Vector3(Mathf.Sign(b.P.x) * (.55f + i * .5f), -m.Bounds.max.y * s * (1 - .1f * i) + .16f - i * .75f, -.25f - i * .2f), Quaternion.Euler(0, 90 * i + 40, 0), s * (1 - .1f * i)); }
        }

        void Finish() { while (!built) Build(); }
        void Build()
        {
            int k = step++;
            if (k < 8) { Put("Rock" + k, Wall(k), mWall, root); return; }
            if (k == 8) { Throat(); return; }
            if (k == 9) { for (int i = 0; i < N; i++) Put("Pool" + i, Pool(C[i]), mPool, root).gameObject.layer = PoolLayer; Put("Sea", SeaMesh(), mSea, root); return; }
            if (k == 10) { foreach (var d in Decor) { var m = Models.Get(d.M); if (!m.Ok) continue; var t = Mat("IN_THING", false, true); t.SetColor(Tint, new Color(1, 1, 1, d.Glow)); t.SetVector(P_, Vector4.zero); t.SetVector(Q_, new Vector4(d.X * .13f, 0, 0, 1)); foreach (var n in m.Nodes) Put(d.M, n.Mesh, t, root, new Vector3(d.X, d.Y, d.Z) + Quaternion.Euler(0, d.Yaw, d.Roll) * n.Pivot * d.S, Quaternion.Euler(0, d.Yaw, d.Roll), d.S); } Consoles(); return; }
            Put("Sparks", Sparks(), mSpark, root); built = true; if (Active) Lights(0);
        }

        // ---- the same course as in Inside.shader
        static float Pipe(float y) { float u = y - Cy0, c = Mathf.Cos(u * Mathf.PI / Step), s = -5.5f * c * (1.5f - .5f * c * c) * (1 - Smooth(1.5f, 7, u)); return Mathf.Lerp(s, 0, Smooth(-Step * 4.22f, -Step * 4.64f, u)); }
        static float Smooth(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); }
        static float PipeD(float x, float y) { float a = Pipe(y), s = (Pipe(y + .05f) - a) * 20, d = Mathf.Abs(x - a) / Mathf.Sqrt(1 + s * s), below = Mathf.Max(Cy0 - Step * 4.68f - y, 0); return Mathf.Sqrt(d * d + below * below); }
        static float P(float x, float y) => Mathf.PerlinNoise(x + 137.3f, y + 291.7f) - .5f;
        // The surface the saw came down through: a cone, a shoulder, and the sea on both sides
        static float Land_(float x) => 5.4f * Mathf.Exp(-x * x * .022f) + 1.5f * Mathf.Exp(-(x - 11) * (x - 11) * .06f) - 1.9f - 2.6f * Smooth(12, 24, Mathf.Abs(x)) + .7f * P(x * .31f, 5) + .25f * P(x * 1.3f, 9) - 1.1f * Mathf.Exp(-x * x * .9f);

        // One point of the rock: moves (x, y) of the cut face to where the rock really is, and says what it is there.
        static Vector3 Rock(float x, float y, out float r, out int room, out float cave, out float wet, out float soil)
        {
            room = Mathf.Clamp(Mathf.RoundToInt((Cy0 - y) / Step), 0, N - 1); var k = C[room]; float dx = (x - k.X) / k.W, dy = (y - k.Y) / k.H, ax = Mathf.Abs(dx), ay = Mathf.Abs(dy), n = dy < 0 ? 3.6f : 2.25f; r = Mathf.Pow(Mathf.Pow(ax, n) + Mathf.Pow(ay, n), 1 / n); float ang = Mathf.Atan2(dy, dx); r += .11f * P(Mathf.Cos(ang) * 1.9f + room * 7, Mathf.Sin(ang) * 1.9f) + .06f * P(Mathf.Cos(ang) * 5 + room * 3, Mathf.Sin(ang) * 5);
            var p = new Vector3(x, y, 0); cave = 0; float top = Land_(x); soil = y > top - 1.5f - .8f * P(x * .5f, 3) ? 1 : 0; wet = Mathf.Clamp01(1 - Mathf.Abs(y + 2.5f) / 7);
            // the cut: ledges where hard layers stand out, saw marks, chips
            float st = y + 2 * P(x * .09f, y * .09f) + .45f * Mathf.Sin(x * .23f + 1), led = Mathf.Abs(Mathf.Repeat(st * .95f + .3f * Mathf.Sin(st * 1.1f), 1) - .5f); p.z = .30f * P(x * .33f, y * .5f) + .20f * P(x * 1.1f, y * 1.7f) + .10f * P(x * 3.1f, y * 4.3f) + .13f * Smooth(.18f, .32f, led) - .06f;
            // the throat's groove
            float pd = PipeD(x, y); if (y < 4.6f) p.z -= 1.9f * Smooth(1.12f, .90f, pd) - .10f * Mathf.Exp(-(pd - 1.3f) * (pd - 1.3f) * 12);
            for (int i = 0; i < pockets.Count; i++) { var q = pockets[i]; float ex = (x - q.X) / q.RX, ey = (y - q.Y) / q.RY, e = ex * ex + ey * ey; if (e < 1.3f) p.z -= q.D * Smooth(1.0f, .80f, e); }
            if (r < 1)
            {
                float t = Mathf.Clamp01((1 - r) / .27f), g = Mathf.Lerp(1, 1 / .73f, t), into = 1 - (1 - t) * (1 - t); cave = Smooth(0, .12f, t); p.x = k.X + (x - k.X) * g; p.y = k.Y + (y - k.Y) * g; float h = Mathf.Clamp((p.y - k.Y) / k.H, -1, 1), back = Back(k, h, room == 5), lump = .75f * P(p.x * .55f, p.y * .55f + room * 9) + .35f * P(p.x * 1.5f, p.y * 1.5f) + .14f * P(p.x * 4, p.y * 4);
                p.z = Mathf.Lerp(p.z, back, into) + lump * t; if (t < 1) { float b = Mathf.Sin(t * Mathf.PI); p.x += Mathf.Cos(ang) * b * .30f; p.y += Mathf.Sin(ang) * b * (dy < 0 ? .06f : .30f); }
                if (t >= 1) p.z += Ledges(p.x, p.y, room);
            }
            else p.z -= .16f * Mathf.Exp(-(r - 1) * (r - 1) * 900);
            return p;
        }
        // Every bud sits on its own little shelf.
        static float Ledges(float x, float y, int room) { float z = 0; if (room == 5) return 0; for (int i = 0; i < shelf.Count; i++) { var s = shelf[i]; if (s.w != room) continue; float dx = (x - s.x) / .72f, dy = y - (s.y + .04f); if (dx * dx > 4 || dy > .4f || dy < -2) continue; z = Mathf.Max(z, .85f * Mathf.Exp(-dx * dx * dx * dx) * (dy > 0 ? Mathf.Exp(-dy * dy * 60) : Mathf.Exp(-dy * dy * 1.6f))); } return z; }
        static readonly List<Vector4> shelf = new();

        static Mesh Wall(int k)
        {
            if (shelf.Count == 0) foreach (var d in Data.Ups) { var p = Place(d, C[d.Chamber], out _, out _); shelf.Add(new Vector4(p.x, p.y, p.z, d.Chamber)); }
            const float fine = .125f; bool topmost = k == 0; float y1 = Cy0 + Step * .5f - (k - 1) * Step, y0 = y1 - Step; if (topmost) { y0 = Cy0 + Step * .5f; } var xs = new List<float>(); for (float x = -26; x <= 26.01f;) { xs.Add(x); float a = Mathf.Abs(x); x += a < 7 || x < 0 && a < 7.6f ? fine : a < 10 ? .17f : a < 14 ? .30f : .6f; }
            int w = xs.Count, h = topmost ? 52 : k == 7 ? 24 : Mathf.CeilToInt(Step / fine) + 1, back = topmost ? 14 : 0; if (k == 7) y0 = y1 - 7; int W = w, H_ = h + back + 2; var pos = new Vector3[W * H_]; var cr = new float[W * H_]; var ro = new int[W * H_]; var cv = new float[W * H_]; var we = new float[W * H_]; var so = new float[W * H_];
            for (int j = 0; j < H_; j++) for (int i = 0; i < W; i++)
                {
                    int q = j * W + i; float x = xs[i], f = (j - 1) / (float)(h - 1), lt = Land_(x), up = topmost ? Mathf.LerpUnclamped(Mathf.Min(y0, lt), lt, f) : Mathf.LerpUnclamped(y0, k == 1 ? Mathf.Min(y1, lt) : y1, f); int b = topmost ? j - h : 0;
                    if (b > 0) { up = Land_(x); }
                    pos[q] = Rock(x, up, out cr[q], out ro[q], out cv[q], out we[q], out so[q]); if (b > 0) { float d = b * b * .11f + b * .12f; pos[q].z -= d; pos[q].y += (.9f * P(x * .2f, d * .2f) + .3f * P(x * .9f, d * .9f)) * Mathf.Min(1, d) - d * .05f - (Mathf.Abs(x) < 1.6f && d < 3 ? .6f * (1.6f - Mathf.Abs(x)) : 0); so[q] = 1; we[q] = 0; }
                }
            int rows = H_ - 2; var V = new Vector3[W * rows]; var Nn = new Vector3[W * rows]; var Cc = new Color32[W * rows]; var U = new Vector4[W * rows];
            for (int j = 0; j < rows; j++) for (int i = 0; i < W; i++)
                {
                    int q = (j + 1) * W + i, o = j * W + i; var l = pos[i > 0 ? q - 1 : q]; var rr = pos[i < W - 1 ? q + 1 : q]; var n = Vector3.Cross(rr - l, pos[q + W] - pos[q - W]); n = n.sqrMagnitude > 1e-9f ? n.normalized : Vector3.forward; V[o] = pos[q]; Nn[o] = n;
                    // hollows are dark: how far the neighbours stand in front of this place
                    float av = 0; int c = 0; for (int a = 0; a < 8; a++) { int R = a < 4 ? 3 : 7, jj = Mathf.Clamp(j + 1 + (a % 4 == 0 ? R : a % 4 == 1 ? -R : 0), 0, H_ - 1), ii = Mathf.Clamp(i + (a % 4 == 2 ? R : a % 4 == 3 ? -R : 0), 0, W - 1); av += pos[jj * W + ii].z; c++; } av = av / c - pos[q].z; float dp = Mathf.Clamp01(-pos[q].z / 6), ao = Mathf.Clamp01(1 - Mathf.Clamp01(av * .75f) * .75f) * Mathf.Lerp(1, .52f, dp * cv[q]) * Mathf.Lerp(1, .8f + .2f * Mathf.Max(0, n.z), .8f);
                    Cc[o] = new Color32((byte)(ao * 255), (byte)(cv[q] * 255), (byte)(we[q] * 255), (byte)(so[q] * 255)); U[o] = new Vector4(cr[q], ro[q], 0, 0);
                }
            var ix = new List<int>(W * rows * 6); for (int j = 0; j < rows - 1; j++) for (int i = 0; i < W - 1; i++) { int a = j * W + i, b = a + 1, c = a + W, d = c + 1; if ((V[a] - V[d]).sqrMagnitude < (V[b] - V[c]).sqrMagnitude) { ix.Add(a); ix.Add(b); ix.Add(d); ix.Add(a); ix.Add(d); ix.Add(c); } else { ix.Add(a); ix.Add(b); ix.Add(c); ix.Add(b); ix.Add(d); ix.Add(c); } }
            var m = new Mesh { name = "rock" + k, indexFormat = V.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; m.SetVertices(V); m.SetNormals(Nn); m.SetColors(Cc); m.SetUVs(0, U); m.SetTriangles(ix, 0); m.RecalculateBounds(); m.UploadMeshData(true); return m;
        }

        // The throat: lengths of the workshop's sawn pipe, bent along the course in the shader. Without the model, a plain tube of magma.
        void Throat()
        {
            var m = Models.Get("vent_pipe"); float bottom = Cy0 - Step * 4.68f, top = Land_(0) + .25f, y = bottom, run = 0; const float S = 1.30f, L = 4 * S;
            if (!m.Ok) { Put("Throat", Tube(bottom, top), mMagma, root); return; }
            for (int i = 0; i < 40 && y < top - .1f; i++)
            {   // every piece gets the same length of road, however much it leans
                float a = y, len = 0; while (len < L && y < top) { float s = (Pipe(y + .05f) - Pipe(y)) * 20; y += .02f; len += .02f * Mathf.Sqrt(1 + s * s); }
                var t = Mat("IN_THING", false, true); t.SetColor(Tint, Color.white); t.SetVector(P_, new Vector4(a, y, S, 1)); t.SetVector(Q_, new Vector4(i * .37f, run, 0, 1)); run += L; foreach (var n in m.Nodes) { var r = Put("Throat" + i, n.Mesh, t, root); r.localBounds = new Bounds(new Vector3(0, (a + y) / 2, 0), new Vector3(16, y - a + 2, 5)); }
            }
        }
        static Mesh Tube(float a, float b)
        {
            var v = new List<Vector3>(); var n = new List<Vector3>(); var u = new List<Vector4>(); var ix = new List<int>(); const int S = 9; float run = 0; int j = 0; Vector2 was = default;
            for (float y = a; y <= b; y += .16f, j++) { float s = (Pipe(y + .05f) - Pipe(y)) * 20; var d = new Vector2(s, 1).normalized; var c = new Vector2(Pipe(y), y); if (j > 0) run += (c - was).magnitude; was = c; for (int i = 0; i < S; i++) { float w = i / (S - 1f) * 2 - 1, an = w * 1.5f; var x = Mathf.Sin(an) * .8f; v.Add(new Vector3(c.x + d.y * x, c.y - d.x * x, Mathf.Cos(an) * .7f - .55f)); n.Add(new Vector3(d.y * Mathf.Sin(an), -d.x * Mathf.Sin(an), Mathf.Cos(an))); u.Add(new Vector4(w, run, 1.1f, 1)); } }
            for (int q = 0; q < j - 1; q++) for (int i = 0; i < S - 1; i++) { int o = q * S + i; ix.Add(o); ix.Add(o + 1); ix.Add(o + S); ix.Add(o + 1); ix.Add(o + S + 1); ix.Add(o + S); }
            var m = new Mesh { name = "tube" }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, u); m.SetTriangles(ix, 0); m.RecalculateBounds(); return m;
        }

        // uv.x > 0: the magma's side of the room. uv.y: how far from the rim
        static Mesh Pool(Cave k)
        {
            const int A = 28, B = 8; var v = new Vector3[(A + 1) * (B + 1)]; var u = new Vector4[v.Length]; var n = new Vector3[v.Length]; var ix = new List<int>(); float y = PoolY(k), z0 = -.30f, z1 = k.H > 4 ? -5.8f : -3.1f;
            for (int j = 0; j <= B; j++) for (int i = 0; i <= A; i++) { float s = i / (float)A * 2 - 1, f = j / (float)B, x = k.X + s * k.W * 1.02f; int o = j * (A + 1) + i; v[o] = new Vector3(x, y, Mathf.Lerp(z0, z1, f)); n[o] = Vector3.up; float melt = k.H > 4 ? .35f - Mathf.Abs(s) * .9f + f * .4f : -s * k.Side - .30f + f * .25f; u[o] = new Vector4(melt, Mathf.Min(f * 1.2f + .06f, (1 - Mathf.Abs(s)) * 2.2f), 0, 0); }
            for (int j = 0; j < B; j++) for (int i = 0; i < A; i++) { int o = j * (A + 1) + i; ix.Add(o); ix.Add(o + 1); ix.Add(o + A + 1); ix.Add(o + 1); ix.Add(o + A + 2); ix.Add(o + A + 1); }
            var m = new Mesh { name = "pool" }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, u); m.SetTriangles(ix, 0); m.RecalculateBounds(); return m;
        }
        // The sea is one sheet in front of the rock where the rock is low; the sky stands far behind.
        static Mesh SeaMesh()
        {
            var v = new List<Vector3>(); var ix = new List<int>(); const float dx = .5f;       // only from the ground up: rooms lie deeper than this sheet and would drown behind it
            for (float x = -60; x < 60; x += dx) { float a = Mathf.Max(-9, Land_(x) - .9f), b = Mathf.Max(-9, Land_(x + dx) - .9f); if (a > .5f && b > .5f) continue; int o = v.Count; v.Add(new Vector3(x, Mathf.Min(a, .5f), -.42f)); v.Add(new Vector3(x + dx, Mathf.Min(b, .5f), -.42f)); v.Add(new Vector3(x, .5f, -.42f)); v.Add(new Vector3(x + dx, .5f, -.42f)); ix.AddRange(new[] { o, o + 1, o + 2, o + 1, o + 3, o + 2 }); }
            int s = v.Count; v.Add(new Vector3(-90, -14, -46)); v.Add(new Vector3(90, -14, -46)); v.Add(new Vector3(-90, 60, -46)); v.Add(new Vector3(90, 60, -46)); ix.AddRange(new[] { s, s + 1, s + 2, s + 1, s + 3, s + 2 });
            var u = new Vector4[v.Count]; for (int i = s; i < u.Length; i++) u[i] = new Vector4(0, 0, 1); var m = new Mesh { name = "sea" }; m.SetVertices(v); m.SetNormals(new Vector3[v.Count].Fill(Vector3.forward)); m.SetUVs(0, u); m.SetTriangles(ix, 0); m.RecalculateBounds(); return m;
        }

        static Mesh Quad(int kind, float k = 0) { var m = new Mesh { name = "quad" }; m.vertices = kind == 1 ? new[] { new Vector3(-.5f, -.5f), new Vector3(.5f, -.5f), new Vector3(-.5f, .5f), new Vector3(.5f, .5f) } : new Vector3[4]; m.normals = new Vector3[4].Fill(Vector3.forward); m.colors32 = new Color32[4]; m.SetUVs(0, new[] { new Vector4(-1, -1, .5f, k), new Vector4(1, -1, .5f, k), new Vector4(-1, 1, .5f, k), new Vector4(1, 1, .5f, k) }); m.triangles = new[] { 0, 2, 1, 1, 2, 3 }; m.bounds = new Bounds(new Vector3(0, .4f, 0), Vector3.one * (kind == 1 ? 20 : 3.5f)); return m; }

        // Embers over every pool and along the throat, drips from the wet ceilings near the sea, dust in the lamp, and the shards of the last four buds.
        static Mesh Sparks()
        {
            var v = new List<Vector3>(); var u = new List<Vector4>(); var ix = new List<int>(); var rnd = new Random01(77);
            void Add(Vector3 p, int kind) { int o = v.Count; float s = rnd.Next(); for (int c = 0; c < 4; c++) { v.Add(p); u.Add(new Vector4(c % 2 * 2 - 1, c / 2 * 2 - 1, s, kind)); } ix.Add(o); ix.Add(o + 2); ix.Add(o + 1); ix.Add(o + 1); ix.Add(o + 2); ix.Add(o + 3); }
            for (int i = 0; i < N; i++)
            {
                var k = C[i]; for (int j = 0; j < 34; j++) Add(new Vector3(k.X - k.Side * rnd.Range(.3f, 4.2f), k.Y - k.H + .3f, rnd.Range(-2.6f, -.5f)), 0); for (int j = 0; j < 16; j++) { float y = k.Y + rnd.Range(-5.2f, 5.2f); Add(new Vector3(Pipe(y) + rnd.Range(-.5f, .5f), y, .5f), 0); }
                for (int j = 0; j < (i < 3 ? 14 - i * 4 : 3); j++) { float x = rnd.Range(-3.6f, 3.6f); Add(new Vector3(k.X + x, k.Y + k.H * Mathf.Sqrt(Mathf.Max(.1f, 1 - x * x / 22)) - .35f, rnd.Range(-2.4f, -.5f)), 1); }
                for (int j = 0; j < 40; j++) Add(new Vector3(rnd.Range(-10, 10), k.Y + rnd.Range(-5.5f, 5.5f), rnd.Range(.5f, 7)), 2);
            }
            for (int j = 0; j < 260; j++) Add(Vector3.zero, 3);
            var m = new Mesh { name = "sparks" }; m.SetVertices(v); m.SetNormals(new Vector3[v.Count].Fill(Vector3.forward)); m.SetColors(new Color32[v.Count]); m.SetUVs(0, u); m.SetTriangles(ix, 0); m.bounds = new Bounds(new Vector3(0, -30, 0), new Vector3(60, 140, 60)); return m;
        }

        // Four channels of tileable gradient noise, three octaves each, stretched to use the whole range. Our own, so the rock looks the same whatever the textures are.
        static Texture2D MakeNoise()
        {
            const int S = 256; var px = new Color32[S * S]; var rnd = new Random01(4242); var f = new float[S * S];
            for (int ch = 0; ch < 4; ch++)
            {
                Array.Clear(f, 0, f.Length); float amp = 1; for (int o = 0; o < 4; o++, amp *= .5f)
                {
                    int c = 4 << o + (ch == 2 ? 1 : 0); var gx = new float[c * c]; var gy = new float[c * c]; for (int i = 0; i < c * c; i++) { float a = rnd.Next() * Mathf.PI * 2; gx[i] = Mathf.Cos(a); gy[i] = Mathf.Sin(a); } float k = c / (float)S;
                    for (int y = 0; y < S; y++) { float fy = (y + .5f) * k; int y0 = (int)fy, y1 = (y0 + 1) % c; float ty = fy - y0, sy = ty * ty * ty * (ty * (ty * 6 - 15) + 10); for (int x = 0; x < S; x++) { float fx = (x + .5f) * k; int x0 = (int)fx, x1 = (x0 + 1) % c; float tx = fx - x0, sx = tx * tx * tx * (tx * (tx * 6 - 15) + 10); int a = y0 * c + x0, b = y0 * c + x1, d = y1 * c + x0, e = y1 * c + x1; float n0 = gx[a] * tx + gy[a] * ty, n1 = gx[b] * (tx - 1) + gy[b] * ty, n2 = gx[d] * tx + gy[d] * (ty - 1), n3 = gx[e] * (tx - 1) + gy[e] * (ty - 1); n0 += (n1 - n0) * sx; n2 += (n3 - n2) * sx; f[y * S + x] += (n0 + (n2 - n0) * sy) * amp; } }
                }
                for (int i = 0; i < f.Length; i++) { byte b = (byte)Mathf.Clamp(127.5f + f[i] * 175, 0, 255); if (ch == 0) px[i].r = b; else if (ch == 1) px[i].g = b; else if (ch == 2) px[i].b = b; else px[i].a = b; }
            }
            var t = new Texture2D(S, S, TextureFormat.RGBA32, true, true) { name = "InsideNoise", wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4 }; t.SetPixels32(px); t.Apply(true, true); return t;
        }

        // ---- plain stand-ins for the workshop's buds and crystals: same vertex layout idea (row of the material in uv.x)
        static Mesh Shell()
        {
            var v = new List<Vector3>(); var ix = new List<int>(); float[] R = { .17f, .30f, .415f, .385f, .21f, .02f }, Y = { -.10f, .10f, .36f, .64f, .92f, 1.10f }; const int A = 36; for (int j = 0; j < 6; j++) for (int i = 0; i <= A; i++) { float a = i / (float)A * Mathf.PI * 2, ri = R[j] * (1 + .06f * Mathf.Abs(Mathf.Sin(a * 3))); v.Add(new Vector3(Mathf.Sin(a) * ri, Y[j], Mathf.Cos(a) * ri)); }
            for (int j = 0; j < 5; j++) for (int i = 0; i < A; i++) { int o = j * (A + 1) + i; ix.Add(o); ix.Add(o + A + 1); ix.Add(o + 1); ix.Add(o + 1); ix.Add(o + A + 1); ix.Add(o + A + 2); } return Plain(v, ix, 10, new Color32(60, 50, 52, 240));
        }
        static Mesh Spike(int n, float tall)
        {
            var v = new List<Vector3>(); var ix = new List<int>(); for (int k = 0; k < n; k++) { float a = k * 2.4f, l = k == 0 ? 0 : .3f + .5f * k / n, h = tall * (k == 0 ? 1 : .75f - .45f * k / n), w = h * .13f; var d = new Vector3(Mathf.Sin(a) * l, 1, Mathf.Cos(a) * l).normalized; var q = Quaternion.FromToRotation(Vector3.up, d); for (int i = 0; i < 6; i++) { Vector3 At(int s, float y, float r) => q * new Vector3(Mathf.Sin(s * Mathf.PI / 3) * r, y, Mathf.Cos(s * Mathf.PI / 3) * r); int o = v.Count; v.Add(At(i, 0, w)); v.Add(At(i + 1, 0, w)); v.Add(At(i, h * .75f, w)); v.Add(At(i + 1, h * .75f, w)); v.Add(At(0, h, 0)); ix.AddRange(new[] { o, o + 2, o + 1, o + 1, o + 2, o + 3, o + 2, o + 4, o + 3 }); } } return Plain(v, ix, 26, new Color32(255, 190, 110, 240));
        }
        static Mesh Plain(List<Vector3> v, List<int> ix, int row, Color32 c) { var m = new Mesh { name = "plain" }; m.SetVertices(v); m.SetTriangles(ix, 0); m.RecalculateNormals(); var col = new Color32[v.Count]; Array.Fill(col, c); m.SetColors(col); var u = new Vector4[v.Count]; Array.Fill(u, new Vector4(row / 255f, 0, 0, 1)); m.SetUVs(0, u); return m; }
    }
    static class InsideTools { public static T[] Fill<T>(this T[] a, T v) { Array.Fill(a, v); return a; } }
}
