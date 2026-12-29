// Everything flat on the screen. Built in code, styled by Resources/Ui/Ui.uss, one panel, no canvas.
//   Ui.I.Blocks(screen)  is the pointer over something flat        Ui.I.Modal   the island should not listen now
//   Ui.I.CounterPos      where flying offerings go, in pixels      Ui.I.Placing the next press puts a side door down
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.Scripting;
using UnityEngine.UIElements;

namespace NLS
{
    [Preserve]
    public sealed class Ui : MonoBehaviour, IView
    {
        public static Ui I; void Awake() { I = this; }
        public static event Action<bool> InsideOpen;                    // the camera or the sound may want to know

        public Game G; public VisualElement Root, Safe, LHud, LCard, LPage, LTop, LWorld; public float S = 1, W = 1280, H = 720; public bool Narrow, Low; public Device Dev = Application.isMobilePlatform ? Device.Touch : Device.Mouse;
        public Hud Hud; public Cards Cards; public Pages Pages; public Under Under; public Snap Snap;
        PanelSettings ps; UIDocument doc; VisualElement ring, tiny; INav at; VisualElement atE; float ringAway, sTo; int lastW, lastH; float kWas = -1; bool hcWas, cuesWas; string classWas = ""; bool dirty = true; float navT; Vector2Int navWas; bool begun; double t;
        public Rect Inset;                                              // extra safe area for tests, in pixels: left, top, right, bottom

        // ---- for the others
        /// <summary>True while a page, a letter or a choice is open, or the ring is walking over the buttons: Space, A, sticks and arrows belong to the UI then.</summary>
        public bool Modal => begun && (Pages.Open || Under.IsOpen || Cards.Modal || at != null);
        public bool Placing { get; private set; }
        public bool InsideIsOpen => begun && Under.IsOpen;
        /// <summary>Screen pixels, origin bottom left, as Input System gives them.</summary>
        public bool Blocks(Vector2 screen)
        {
            if (!begun || Root?.panel == null) return false; if (Pages.Open || Cards.Modal || Under.IsOpen) return true;
            var e = Root.panel.Pick(ToPanel(screen)); return e != null && e != Root;
        }
        public Vector2 ToPanel(Vector2 screen) => new(screen.x / S, H - screen.y / S);
        public Vector2 ToScreen(Vector2 panel) => new(panel.x * S, (H - panel.y) * S);
        public Vector2 CounterPos => begun ? ToScreen(Hud.CounterAt) : new Vector2(60, Screen.height - 60);
        public void OpenInside(string id = null) { if (begun && !Under.IsOpen) { Close(); Under.Open(id); Hud.SetInside(true); InsideOpen?.Invoke(true); } }
        public void OpenSettings() { if (begun) Open("pause"); }
        /// <summary>A short line at the bottom, for anything that wants to say something.</summary>
        public void Say(string line, float seconds = 0) { if (begun) Cards.Say(line, seconds); }
        public void Film(RenderTexture rt) { MakePanel(); ps.targetTexture = rt; ps.clearColor = true; ps.colorClearValue = Color.clear; Fit(true); }

        // ---- set up
        void MakePanel()
        {
            if (ps) return; var a = Resources.Load<PanelSettings>("Ui/Panel"); ps = a ? Instantiate(a) : ScriptableObject.CreateInstance<PanelSettings>(); if (!ps.themeStyleSheet) ps.themeStyleSheet = Resources.Load<ThemeStyleSheet>("Ui/Theme"); ps.scaleMode = PanelScaleMode.ConstantPixelSize; ps.sortingOrder = 10;
            doc = gameObject.AddComponent<UIDocument>(); doc.panelSettings = ps;
        }
        public void Begin(Game g)
        {
            G = g; MakePanel(); Snap = new Snap(); Hud = new Hud(this); Cards = new Cards(this); Pages = new Pages(this); Under = new Under(this); Fit(true); Build(); begun = true; Prefs.Changed += Changed;
            Cards.Start(g);
        }
        void OnDestroy() { Prefs.Changed -= Changed; if (I == this) I = null; }
        void Changed() { if (Prefs.TextSize != kWas || Prefs.Contrast != hcWas || Prefs.Cues != cuesWas) dirty = true; Root?.EnableInClassList("calm", Prefs.Calm); }
        public void OnQuality(int tier) { }
        public void OnReset(Game g) { G = g; Close(); Leave(); Placing = false; Cards.Reset(g); Hud.Reset(g); Under.Close(true); Hud.SetInside(false); }

        void Build()
        {
            string page = Pages.Name; navKeep = NavIndex(); bool inside = Under.IsOpen; string sel = Under.Sel; at = null; atE = null; dirty = false; kWas = Prefs.TextSize; hcWas = Prefs.Contrast; cuesWas = Prefs.Cues; Ink.K = Mathf.Clamp(kWas, .9f, 1.7f); Ink.Hc = hcWas;
            var top = doc.rootVisualElement; top.Clear(); top.pickingMode = PickingMode.Ignore; top.style.position = Position.Absolute; top.style.left = top.style.top = top.style.right = top.style.bottom = 0;
            var css = Resources.Load<StyleSheet>("Ui/Ui"); Root = Ink.Box("nls fill"); if (css) Root.styleSheets.Add(css); Root.EnableInClassList("hc", hcWas); Root.EnableInClassList("calm", Prefs.Calm); top.Add(Root);
            LWorld = Ink.Box("fill"); Root.Add(LWorld); Safe = Ink.Box("fill"); LHud = Ink.Box("fill hud"); LCard = Ink.Box("fill"); LPage = Ink.Box("fill"); LTop = Ink.Box("fill"); Under.Layer = Ink.Box("fill"); Root.Add(Under.Layer); Safe.Add(LHud); Safe.Add(LCard); Root.Add(Safe); Root.Add(LPage); Root.Add(LTop); Pads();
            Hud.Build(); Cards.Build(); Under.Build(inside, sel); Pages.Build(page); { int nav = navKeep; navKeep = -1; if (nav >= 0 && page == null) Root.schedule.Execute(() => NavTo(nav)).ExecuteLater(60); }
            ring = Ink.Box("ring"); ring.See(false); LTop.Add(ring);
            tiny = Ink.Box("fill mid paper", Ink.I("inside", 56, Ink.Red), Ink.T("A little more room, please.", 20, "d wrap", Ink.Red, TextAnchor.MiddleCenter), Ink.T("Even a small volcano needs a bigger window than this.", 13, "wrap", null, TextAnchor.MiddleCenter)).Hit(); tiny.style.borderTopLeftRadius = tiny.style.borderTopRightRadius = tiny.style.borderBottomLeftRadius = tiny.style.borderBottomRightRadius = 0; tiny.See(false); LTop.Add(tiny); tiny.See(W < 270 || H < 220);
        }

        // One design pixel is about one CSS pixel on a phone and grows gently with the screen on a desk.
        void Fit(bool force = false)
        {
            int w = ps.targetTexture ? ps.targetTexture.width : Screen.width, h = ps.targetTexture ? ps.targetTexture.height : Screen.height; if (w == lastW && h == lastH && !force) return; lastW = w; lastH = h;
            float dpi = ps.targetTexture ? 96 : Screen.dpi, dpr = dpi <= 0 ? 1 : Application.platform == RuntimePlatform.WebGLPlayer ? dpi / 96 : Application.isMobilePlatform ? dpi / 160 : Mathf.Max(1, dpi / 96); dpr = Mathf.Clamp(dpr, 1, 4); if (!Application.isMobilePlatform && Application.platform != RuntimePlatform.WebGLPlayer) dpr = Mathf.Clamp(Mathf.Min(w, h) / 720f, 1, dpr);       // a small window on a dense screen, or a screen that lies about its size, still gets room for everything
            float px = Mathf.Min(w, h) / dpr, want = px < 720 ? Mathf.Lerp(375, 720, Mathf.InverseLerp(360, 720, px)) : px < 1080 ? Mathf.Lerp(720, 880, (px - 720) / 360) : px < 1440 ? Mathf.Lerp(880, 940, (px - 1080) / 360) : Mathf.Lerp(940, 1040, (px - 1440) / 720); if (px < 360) want = Mathf.Max(px, 320);
            S = Mathf.Min(w, h) / want; W = w / S; H = h / S; ps.scale = S; Narrow = W < 600; Low = H < 500; string cls = Narrow + "" + Low + (W < 380) + (W > 1000) + (Narrow ? (int)(W / 40) : 0); if (cls != classWas) { classWas = cls; dirty = true; } Pads(); tiny?.See(W < 270 || H < 220);
        }
        void Pads()
        {
            if (Safe == null) return; var a = ps.targetTexture ? new Rect(0, 0, lastW, lastH) : Screen.safeArea; float m = Narrow || Low ? 10 : 20;
            Edges = new(Mathf.Max(0, a.xMin + Inset.x) / S + m, Mathf.Max(0, lastH - a.yMax + Inset.y) / S + m, Mathf.Max(0, lastW - a.xMax + Inset.width) / S + m, Mathf.Max(0, a.yMin + Inset.height) / S + m);
            Safe.style.left = Edges.x; Safe.style.top = Edges.y; Safe.style.right = Edges.z; Safe.style.bottom = Edges.w;
        }
        /// <summary>Margins inside the notch and the round corners: left, top, right, bottom.</summary>
        public Vector4 Edges { get; private set; }

        // ---- every frame
        public void Frame(Game g, float dt, float alpha)
        {
            if (!begun) return; G = g; t += dt; Fit(); if (dirty && !Holding) Build(); WhichDevice(); if (Main.Away != null) { Cards.Letter(Main.Away); Main.Away = null; }
            Hud.Frame(g, dt); Under.Frame(g, dt); Cards.Frame(g, dt); Pages.Frame(g, dt); Navigate(dt); Place(g); Ring(dt);
            if (setIn > 0 && (setIn -= dt) <= 0) Prefs.Set();
        }
        public void OnEvents(Game g, List<Ev> evs) { if (!begun) return; for (int i = 0; i < evs.Count; i++) { var e = evs[i]; Hud.On(g, e); Cards.On(g, e); Under.On(g, e); } }
        bool Holding => Mouse.current != null && Mouse.current.leftButton.isPressed || Touchscreen.current != null && Touchscreen.current.primaryTouch.press.isPressed;
        float setIn; /// <summary>A setting moved: tell everyone, a moment after the last change.</summary>
        public void Settle() => setIn = .12f;

        void WhichDevice()
        {
            var was = Dev; var ts = Touchscreen.current; var m = Mouse.current; var k = Keyboard.current; var p = Gamepad.current;
            if (ts != null && ts.primaryTouch.press.isPressed) Dev = Device.Touch; else if (m != null && Dev != Device.Mouse && (m.leftButton.wasPressedThisFrame || Dev != Device.Touch && m.delta.ReadValue().sqrMagnitude > 9)) Dev = Device.Mouse;
            if (k != null && k.anyKey.wasPressedThisFrame) Dev = Device.Keys; if (p != null && (p.wasUpdatedThisFrame && (p.leftStick.ReadValue().sqrMagnitude > .2f || p.rightStick.ReadValue().sqrMagnitude > .2f || p.buttonSouth.isPressed || p.buttonEast.isPressed || p.buttonWest.isPressed || p.buttonNorth.isPressed || p.dpad.IsActuated() || p.startButton.isPressed || p.rightShoulder.isPressed || p.leftShoulder.isPressed))) Dev = Device.Pad;
            if (was != Dev) { Hud.DeviceChanged(); Under.DeviceChanged(); }
            if (m != null && (m.leftButton.wasPressedThisFrame) || ts != null && ts.primaryTouch.press.wasPressedThisFrame) Leave();
        }

        // ---- keys and pad
        static bool K(KeyControl k) => k != null && k.wasPressedThisFrame; static bool B(ButtonControl b) => b != null && b.wasPressedThisFrame;
        VisualElement Scope => Pages.Open ? LPage : Cards.Modal ? LCard : Under.IsOpen ? Under.Layer : LHud;
        void Navigate(float dt)
        {
            var k = Keyboard.current; var p = Gamepad.current; bool typing = Pages.Typing; bool full = Pages.Open || Cards.Modal || Under.IsOpen;
            bool back = k != null && K(k.escapeKey) || p != null && B(p.buttonEast), use = !typing && k != null && (K(k.enterKey) || K(k.numpadEnterKey) || K(k.spaceKey)) || p != null && B(p.buttonSouth), held = !typing && k != null && (k.enterKey.isPressed || k.spaceKey.isPressed) || p != null && p.buttonSouth.isPressed;
            if (typing && !back) return;
            if (p != null && B(p.startButton) || k != null && K(k.pKey)) { if (Pages.Open) Close(); else Open("pause"); return; }
            if (back) { if (Placing) { Placing = false; Hud.Refresh(); } else if (Pages.Open) Pages.Back(); else if (Cards.Modal) Cards.Back(); else if (Under.IsOpen) CloseInside(); else if (at != null) Leave(); else if (Cards.Dismiss()) { } else if (k != null && K(k.escapeKey)) Open("pause"); Link.Snd("ui_back"); return; }
            if (k != null && K(k.iKey) || p != null && B(p.buttonWest)) { if (Under.IsOpen) CloseInside(); else if (!Pages.Open && !Cards.Modal && Hud.CanInside) OpenInside(); return; }
            if (Pages.Open && p != null && (B(p.rightShoulder) || B(p.leftShoulder))) { Pages.Step(B(p.rightShoulder) ? 1 : -1); return; }
            if (Under.IsOpen && !Pages.Open && !Cards.Modal)
            {
                int to = p != null && B(p.rightShoulder) ? 1 : p != null && B(p.leftShoulder) ? -1 : 0; if (to != 0) { Under.Step(to); return; }
                if (k != null) for (int i = 0; i < 6; i++) if (K(k[Key.Digit1 + i])) { Under.Go(i); return; }
            }
            else if (!Pages.Open && !Cards.Modal && G.Phase is Phase.Play or Phase.Free)
            {
                if (k != null && K(k.gKey) || p != null && B(p.buttonNorth)) { Open("book"); return; }
                if (k != null) for (int i = 0; i < 5; i++) if (K(k[Key.Digit1 + i])) Hud.PickRecipe(i);
                if (k != null && K(k.tKey) || p != null && B(p.leftShoulder)) Hud.NextTemper(); if (k != null && K(k.rKey) || p != null && B(p.rightShoulder)) Hud.NextRecipe();
                if (k != null && K(k.vKey) && G.CanPlaceVent) StartPlacing();
            }
            // which way: arrows and D-pad anywhere; stick and WASD only when a page has them to itself
            var d = Vector2Int.zero; if (k != null && full && !Placing) { d.x += (k.rightArrowKey.isPressed || k.dKey.isPressed ? 1 : 0) - (k.leftArrowKey.isPressed || k.aKey.isPressed ? 1 : 0); d.y += (k.downArrowKey.isPressed || k.sKey.isPressed ? 1 : 0) - (k.upArrowKey.isPressed || k.wKey.isPressed ? 1 : 0); }
            if (p != null) { var v = p.dpad.ReadValue(); if (full && v.sqrMagnitude < .1f) v = p.leftStick.ReadValue(); if (v.sqrMagnitude > .3f) { if (Mathf.Abs(v.x) > Mathf.Abs(v.y)) d.x += Math.Sign(v.x); else d.y -= Math.Sign(v.y); } }
            bool step = d != navWas && d != Vector2Int.zero; if (d == Vector2Int.zero) navT = 0; else { navT += dt; if (!step && navT > .42f) { navT -= .09f; step = true; } } navWas = d;
            if (k != null && K(k.tabKey)) { Cycle(k.shiftKey.isPressed ? -1 : 1); return; }
            if (step) { ringAway = 0; if (at == null || !Good(atE)) First(); else if (d.x == 0 || !at.Side(d.x)) Go(d); }
            else if (at != null && !full) { ringAway += dt; if (ringAway > 5) Leave(); }
            if (at != null) { if (use) { ringAway = 0; var n = at; n.Use(); } else if (held) at.Held(dt); if (at != null && !Good(atE)) { if (full) First(); else Leave(); } }
            else if (use && full && Dev is Device.Keys or Device.Pad && use) First();
        }
        readonly List<VisualElement> navs = new();
        static bool Good(VisualElement e) { if (e?.panel == null) return false; for (var x = e; x != null; x = x.hierarchy.parent) if (x.resolvedStyle.display == DisplayStyle.None || x.ClassListContains("gone")) return false; return true; }
        void Collect() { navs.Clear(); Scope?.Query<VisualElement>(className: "nav").ForEach(e => { if (Good(e) && e.worldBound.width > 1) navs.Add(e); }); }
        /// <summary>Puts the ring on the best thing to start with: the one marked "first", else the first there is.</summary>
        public void First() { Collect(); VisualElement f = null; foreach (var e in navs) if (e.ClassListContains("first")) { f = e; break; } f ??= navs.Count > 0 ? navs[0] : null; Focus(f); }
        public void FocusIfKeys() { if (Dev is Device.Keys or Device.Pad) Root.schedule.Execute(() => { if (Pages.Open || Cards.Modal || Under.IsOpen) First(); }).ExecuteLater(60); else Leave(); }
        int navKeep = -1; /// <summary>Where the ring is, counted, so that a page that is drawn again can put it back.</summary>
        public int NavIndex() { if (navKeep >= 0) return navKeep; if (at == null) return -1; Collect(); return navs.IndexOf(atE); }
        public void NavTo(int i) { if (i < 0) return; Collect(); if (navs.Count > 0) { at = null; atE = null; Focus(navs[Mathf.Min(i, navs.Count - 1)]); } }
        void Cycle(int s) { Collect(); if (navs.Count == 0) return; int i = navs.IndexOf(atE); Focus(navs[i < 0 ? s > 0 ? 0 : navs.Count - 1 : (i + s + navs.Count) % navs.Count]); ringAway = 0; }
        void Go(Vector2Int d)
        {
            Collect(); var a = atE.worldBound; VisualElement best = null; float bs = 1e9f;
            foreach (var e in navs)
            {
                if (e == atE) continue; var b = e.worldBound; Vector2 v = b.center - a.center; float along, side, over;
                if (d.x != 0) { along = v.x * d.x; side = Mathf.Abs(v.y); over = Mathf.Min(a.yMax, b.yMax) - Mathf.Max(a.yMin, b.yMin); } else { along = v.y * d.y; side = Mathf.Abs(v.x); over = Mathf.Min(a.xMax, b.xMax) - Mathf.Max(a.xMin, b.xMin); }
                if (along < 4) continue; float s = along + side * (over > 0 ? .35f : 2.2f); if (s < bs) { bs = s; best = e; }
            }
            if (best != null) { Focus(best); Link.Snd("ui_move"); }
        }
#if UNITY_EDITOR
        public void Move(int x, int y) { if (at == null || !Good(atE)) First(); else if (x == 0 || !at.Side(x)) Go(new Vector2Int(x, y)); }
        public void UseNow() => at?.Use();
        public void Again() { dirty = true; Prefs.Set(); Fit(true); }
#endif
        public void Focus(VisualElement e) { if (atE == e) return; at?.Focus(false); atE = e; at = e as INav; if (e == null) return; for (var x = e.parent; x != null; x = x.parent) if (x is ScrollView sv) { sv.ScrollTo(e); break; } at?.Focus(true); }
        void Leave() { at?.Focus(false); at = null; atE = null; } public void Pointed() => Leave();
        void Ring(float dt)
        {
            bool on = atE != null && Good(atE); ring.See(on); if (!on) return; var b = atE.worldBound; float o = 5 + (Prefs.Calm ? 0 : Mathf.Sin((float)t * 5) * 1.2f); ring.style.left = b.x - o; ring.style.top = b.y - o; ring.style.width = b.width + o * 2; ring.style.height = b.height + o * 2; float r = Mathf.Min(atE.resolvedStyle.borderTopLeftRadius, b.height / 2) + o; ring.style.borderTopLeftRadius = ring.style.borderTopRightRadius = ring.style.borderBottomLeftRadius = ring.style.borderBottomRightRadius = r;
        }

        // ---- pages
        public void Open(string page) { if (!begun) return; Leave(); Pages.Show(page); FocusIfKeys(); }
        public void Close() { if (Pages.Open) { Pages.Hide(); Leave(); if (Under.IsOpen || Cards.Modal) FocusIfKeys(); } }
        public void CloseInside() { if (!Under.IsOpen) return; Under.Close(); Hud.SetInside(false); Leave(); InsideOpen?.Invoke(false); }

        // ---- a side door
        public void StartPlacing() { CloseInside(); Close(); Placing = G.CanPlaceVent; heldWas = true; Hud.Refresh(); } bool heldWas;
        public void StopPlacing() { Placing = false; Hud.Refresh(); }
        void Place(Game g) { bool h = g.In.Hold; if (Placing) { if (!g.CanPlaceVent) StopPlacing(); else if (h && !heldWas && !Modal && g.PlaceVent(g.In.X, g.In.Z)) { StopPlacing(); Link.Snd("ui_stamp"); } } heldWas = h; }

        // ---- where in the picture
        Camera cam; public Camera Cam { get { if (!cam) cam = Camera.main; return cam; } }
        /// <summary>Panel position of a place in the world; false when it is behind the camera.</summary>
        public bool World(Vector3 p, out Vector2 at) { at = default; var c = Cam; if (!c) return false; var v = c.WorldToViewportPoint(p); at = new Vector2(v.x * W, (1 - v.y) * H); return v.z > 0; }
    }
}
