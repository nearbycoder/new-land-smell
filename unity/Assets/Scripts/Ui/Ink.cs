// How everything flat is made: type, paper, buttons, numbers and the little printed pictures.
using System;
using System.Globalization;
using UnityEngine;
using UnityEngine.UIElements;

namespace NLS
{
    public static class Ink
    {
        public static float K = 1;                                      // text size, 1..1.6
        public static bool Hc;                                          // high contrast
        static Color C(int c, float a = 1) => new((c >> 16 & 255) / 255f, (c >> 8 & 255) / 255f, (c & 255) / 255f, a);
        public static readonly Color Paper = C(0xF9EFD9), Kraft = C(0xF0DDB6), Dark = C(0x2B211C), Red = C(0xB83A26), Teal = C(0x18626B), Gold = C(0xE9A92E), Cream = C(0xFFF7E6), Sea = C(0x2D5F8A), Leaf = C(0x4C7A3A), Rose = C(0xE4836B), Soft = C(0x5E4E44);

        public static Label T(string s, float size, string cls = "", Color? c = null, TextAnchor at = TextAnchor.MiddleLeft)
        {
            var l = new Label(s) { pickingMode = PickingMode.Ignore, enableRichText = false }; l.style.fontSize = size * K; l.style.unityTextAlign = at; if (c != null && !(Hc && c.Value == Soft)) l.style.color = c.Value; Cls(l, cls); return l;
        }
        public static T Cls<T>(this T e, string cls) where T : VisualElement { if (cls.Length > 0) foreach (var k in cls.Split(' ')) e.AddToClassList(k); return e; }
        public static VisualElement Box(string cls = "", params VisualElement[] kids) { var e = new VisualElement { pickingMode = PickingMode.Ignore }.Cls(cls); foreach (var k in kids) if (k != null) e.Add(k); return e; }
        public static VisualElement Row(params VisualElement[] kids) => Box("row", kids);
        public static T With<T>(this T e, params VisualElement[] kids) where T : VisualElement { foreach (var k in kids) if (k != null) e.Add(k); return e; }
        public static T At<T>(this T e, float? l = null, float? t = null, float? r = null, float? b = null) where T : VisualElement { e.style.position = Position.Absolute; if (l != null) e.style.left = l.Value; if (t != null) e.style.top = t.Value; if (r != null) e.style.right = r.Value; if (b != null) e.style.bottom = b.Value; return e; }
        public static T Wh<T>(this T e, float w, float h = -1) where T : VisualElement { if (w >= 0) e.style.width = w; if (h >= 0) e.style.height = h; e.style.flexShrink = 0; return e; }
        public static T Pad<T>(this T e, float x, float y) where T : VisualElement { e.style.paddingLeft = e.style.paddingRight = x; e.style.paddingTop = e.style.paddingBottom = y; return e; }
        public static T Gap<T>(this T e, float l = 0, float t = 0, float r = 0, float b = 0) where T : VisualElement { if (l != 0) e.style.marginLeft = l; if (t != 0) e.style.marginTop = t; if (r != 0) e.style.marginRight = r; if (b != 0) e.style.marginBottom = b; return e; }
        public static T Grow<T>(this T e, float g = 1) where T : VisualElement { e.style.flexGrow = g; e.style.flexShrink = 1; e.style.flexBasis = 0; return e; }
        public static T Turn<T>(this T e, float deg) where T : VisualElement { e.style.rotate = new Rotate(deg); return e; }
        public static T Hit<T>(this T e) where T : VisualElement { e.pickingMode = PickingMode.Position; return e; }
        public static void See(this VisualElement e, bool on) { var d = on ? DisplayStyle.Flex : DisplayStyle.None; if (e.style.display != d) e.style.display = d; }
        /// <summary>Slides and fades in or out; out also takes it off the layout once it is gone.</summary>
        public static void Show(this VisualElement e, bool on)
        {
            bool was = !e.ClassListContains("gone"); if (was == on && e.style.display.keyword != StyleKeyword.Null) return;
            if (on) { e.See(true); e.AddToClassList("gone"); e.schedule.Execute(() => e.RemoveFromClassList("gone")).ExecuteLater(20); }
            else { e.AddToClassList("gone"); e.schedule.Execute(() => { if (e.ClassListContains("gone")) e.See(false); }).ExecuteLater(420); }
        }
        /// <summary>Never too long for the space: sets the type smaller when the words do not fit on one line.</summary>
        public static Label Fit(this Label l, float room)
        {
            float full = l.style.fontSize.value.value; string was = null;
            void Look() { if (l.panel == null || l.text == was) return; was = l.text; float now = l.resolvedStyle.fontSize; if (now <= 0) return; float w = l.MeasureTextSize(l.text, 0, VisualElement.MeasureMode.Undefined, 0, VisualElement.MeasureMode.Undefined).x * full / now; l.style.fontSize = w > room ? Mathf.Floor(full * room / w * 4) / 4 : full; }
            l.RegisterCallback<GeometryChangedEvent>(_ => Look()); return l;
        }

        // ---------------------------------------------------------------- pen
        public static void Dot(Painter2D p, Color c, float x, float y, float r) { p.fillColor = c; p.BeginPath(); p.Arc(new(x, y), r, 0, 360); p.Fill(); }
        public static void Arc(Painter2D p, Color c, float x, float y, float r, float w, float a0 = 0, float a1 = 360) { p.strokeColor = c; p.lineWidth = w; p.lineCap = a1 - a0 >= 360 ? LineCap.Butt : LineCap.Round; p.BeginPath(); p.Arc(new(x, y), r, a0, a1); p.Stroke(); }
        public static void Line(Painter2D p, Color c, float w, params Vector2[] v) { p.strokeColor = c; p.lineWidth = w; p.lineCap = LineCap.Round; p.lineJoin = LineJoin.Round; p.BeginPath(); p.MoveTo(v[0]); for (int i = 1; i < v.Length; i++) p.LineTo(v[i]); p.Stroke(); }
        public static void Poly(Painter2D p, Color c, params Vector2[] v) { p.fillColor = c; p.BeginPath(); p.MoveTo(v[0]); for (int i = 1; i < v.Length; i++) p.LineTo(v[i]); p.ClosePath(); p.Fill(); }
        public static void Rect(Painter2D p, Color c, float x, float y, float w, float h, float r = 0, float line = 0)
        {
            r = Mathf.Min(r, w / 2, h / 2); p.BeginPath(); p.MoveTo(new(x + r, y)); p.LineTo(new(x + w - r, y)); if (r > 0) p.ArcTo(new(x + w, y), new(x + w, y + r), r); p.LineTo(new(x + w, y + h - r)); if (r > 0) p.ArcTo(new(x + w, y + h), new(x + w - r, y + h), r); p.LineTo(new(x + r, y + h)); if (r > 0) p.ArcTo(new(x, y + h), new(x, y + h - r), r); p.LineTo(new(x, y + r)); if (r > 0) p.ArcTo(new(x, y), new(x + r, y), r); p.ClosePath();
            if (line > 0) { p.strokeColor = c; p.lineWidth = line; p.Stroke(); } else { p.fillColor = c; p.Fill(); }
        }
        /// <summary>The edge of a postage stamp: a row of round bites all the way along.</summary>
        public static void Perforated(Painter2D p, Color c, float w, float h, float bite)
        {
            int nx = Mathf.Max(3, Mathf.RoundToInt(w / (bite * 3))), ny = Mathf.Max(3, Mathf.RoundToInt(h / (bite * 3))); float sx = w / nx, sy = h / ny; p.fillColor = c; p.BeginPath(); p.MoveTo(new(0, 0));
            for (int i = 0; i < nx; i++) { float x = (i + .5f) * sx; p.LineTo(new(x - bite, 0)); p.Arc(new(x, 0), bite, 180, 0, ArcDirection.CounterClockwise); } p.LineTo(new(w, 0));
            for (int i = 0; i < ny; i++) { float y = (i + .5f) * sy; p.LineTo(new(w, y - bite)); p.Arc(new(w, y), bite, 270, 90, ArcDirection.CounterClockwise); } p.LineTo(new(w, h));
            for (int i = nx - 1; i >= 0; i--) { float x = (i + .5f) * sx; p.LineTo(new(x + bite, h)); p.Arc(new(x, h), bite, 0, 180, ArcDirection.CounterClockwise); } p.LineTo(new(0, h));
            for (int i = ny - 1; i >= 0; i--) { float y = (i + .5f) * sy; p.LineTo(new(0, y + bite)); p.Arc(new(0, y), bite, 90, 270, ArcDirection.CounterClockwise); } p.ClosePath(); p.Fill();
        }
        public static void Star(Painter2D p, Color c, float x, float y, float r, bool full = true)
        {
            p.BeginPath(); for (int i = 0; i < 10; i++) { float a = -90 + i * 36, q = i % 2 == 0 ? r : r * .46f; var v = new Vector2(x + Mathf.Cos(a * Mathf.Deg2Rad) * q, y + Mathf.Sin(a * Mathf.Deg2Rad) * q); if (i == 0) p.MoveTo(v); else p.LineTo(v); } p.ClosePath();
            p.lineJoin = LineJoin.Round; if (full) { p.fillColor = c; p.Fill(); } p.strokeColor = c; p.lineWidth = r * .16f; p.Stroke();
        }
        public static Pic Stars(int n, float h, Color c) => new(h * 5.6f, h, (p, w, q) => { for (int i = 0; i < 5; i++) Star(p, i < n ? c : new Color(c.r, c.g, c.b, .45f), q * (.55f + i * 1.12f), q * .53f, q * .42f, i < n); });

        /// <summary>One-colour pictures in a unit square, as cut for a rubber stamp.</summary>
        public static void Icon(Painter2D p, string k, float x, float y, float s, Color c, Color back)
        {
            Vector2 V(float u, float v) => new(x + u * s, y + v * s); float w = s * .075f;
            void L(params Vector2[] v) => Line(p, c, w, v); void D(float u, float v, float r) => Dot(p, c, x + u * s, y + v * s, r * s); void A(float u, float v, float r, float a0 = 0, float a1 = 360) => Arc(p, c, x + u * s, y + v * s, r * s, w, a0, a1);
            switch (k)
            {
                case "shell":
                    p.fillColor = c; p.BeginPath(); p.MoveTo(V(.40f, .86f)); p.LineTo(V(.60f, .86f)); p.LineTo(V(.62f, .78f)); for (int i = 0; i <= 5; i++) { float a = Mathf.Lerp(-8, -172, i / 5f) * Mathf.Deg2Rad, b = Mathf.Lerp(-8, -172, Mathf.Min(1, (i + .5f) / 5f)) * Mathf.Deg2Rad; p.LineTo(V(.5f + Mathf.Cos(a) * .42f, .56f + Mathf.Sin(a) * .44f)); if (i < 5) p.LineTo(V(.5f + Mathf.Cos(b) * .47f, .56f + Mathf.Sin(b) * .49f)); } p.LineTo(V(.38f, .78f)); p.ClosePath(); p.Fill();
                    for (int i = 1; i < 5; i++) { float a = Mathf.Lerp(-8, -172, i / 5f) * Mathf.Deg2Rad; Line(p, back, s * .035f, V(.5f + Mathf.Cos(a) * .08f, .74f + Mathf.Sin(a) * .06f), V(.5f + Mathf.Cos(a) * .36f, .56f + Mathf.Sin(a) * .37f)); } break;
                case "gear": for (int i = 0; i < 8; i++) { float a = i * 45 * Mathf.Deg2Rad; Line(p, c, s * .15f, V(.5f + Mathf.Cos(a) * .27f, .5f + Mathf.Sin(a) * .27f), V(.5f + Mathf.Cos(a) * .33f, .5f + Mathf.Sin(a) * .33f)); } Arc(p, c, x + .5f * s, y + .5f * s, .21f * s, s * .15f); break;
                case "book": Poly(p, c, V(.08f, .22f), V(.30f, .18f), V(.48f, .26f), V(.48f, .82f), V(.30f, .74f), V(.08f, .78f)); Poly(p, c, V(.92f, .22f), V(.70f, .18f), V(.52f, .26f), V(.52f, .82f), V(.70f, .74f), V(.92f, .78f)); for (int i = 0; i < 3; i++) { Line(p, back, s * .035f, V(.17f, .36f + i * .12f), V(.39f, .37f + i * .12f)); Line(p, back, s * .035f, V(.61f, .37f + i * .12f), V(.83f, .36f + i * .12f)); } break;
                case "inside": Poly(p, c, V(.04f, .86f), V(.34f, .26f), V(.43f, .30f), V(.57f, .30f), V(.66f, .26f), V(.96f, .86f)); Line(p, back, s * .07f, V(.5f, .30f), V(.5f, .62f)); Dot(p, back, x + .5f * s, y + .67f * s, s * .11f); Dot(p, back, x + .33f * s, y + .60f * s, s * .055f); Dot(p, back, x + .67f * s, y + .56f * s, s * .055f); Line(p, back, s * .04f, V(.5f, .54f), V(.34f, .60f)); Line(p, back, s * .04f, V(.5f, .48f), V(.66f, .56f)); D(.5f, .13f, .055f); D(.38f, .10f, .035f); D(.62f, .08f, .035f); break;
                case "close": L(V(.26f, .26f), V(.74f, .74f)); L(V(.74f, .26f), V(.26f, .74f)); break;
                case "tick": Line(p, c, s * .11f, V(.22f, .54f), V(.42f, .74f), V(.80f, .28f)); break;
                case "back": L(V(.58f, .24f), V(.30f, .5f), V(.58f, .76f)); L(V(.32f, .5f), V(.78f, .5f)); break;
                case "moon": p.fillColor = c; p.BeginPath(); p.MoveTo(V(.60f, .12f)); p.BezierCurveTo(V(.06f, .12f), V(.06f, .88f), V(.60f, .88f)); p.BezierCurveTo(V(.74f, .88f), V(.84f, .80f), V(.88f, .70f)); p.BezierCurveTo(V(.50f, .80f), V(.34f, .34f), V(.60f, .12f)); p.ClosePath(); p.Fill(); break;
                case "lock": Rect(p, c, x + .24f * s, y + .46f * s, .52f * s, .38f * s, .07f * s); Arc(p, c, x + .5f * s, y + .44f * s, .17f * s, w, 180, 360); break;
                case "Plain": p.fillColor = c; p.BeginPath(); p.MoveTo(V(.5f, .10f)); p.BezierCurveTo(V(.60f, .32f), V(.80f, .46f), V(.80f, .63f)); p.BezierCurveTo(V(.80f, .98f), V(.20f, .98f), V(.20f, .63f)); p.BezierCurveTo(V(.20f, .46f), V(.40f, .32f), V(.5f, .10f)); p.Fill(); break;
                case "Runny": for (int i = 0; i < 3; i++) { p.strokeColor = c; p.lineWidth = s * .09f; p.lineCap = LineCap.Round; p.BeginPath(); float q = .28f + i * .22f; p.MoveTo(V(.12f, q)); p.BezierCurveTo(V(.30f, q - .18f), V(.36f, q + .18f), V(.52f, q)); p.BezierCurveTo(V(.68f, q - .18f), V(.74f, q + .18f), V(.90f, q)); p.Stroke(); } break;
                case "Thick": Rect(p, c, x + .12f * s, y + .62f * s, .76f * s, .22f * s, .11f * s); Rect(p, c, x + .22f * s, y + .38f * s, .56f * s, .20f * s, .10f * s); Rect(p, c, x + .33f * s, y + .16f * s, .34f * s, .18f * s, .09f * s); break;
                case "Foam": D(.36f, .60f, .22f); D(.68f, .66f, .16f); D(.62f, .34f, .13f); D(.36f, .24f, .08f); Dot(p, back, x + .30f * s, y + .53f * s, s * .06f); Dot(p, back, x + .65f * s, y + .62f * s, s * .045f); break;
                case "Glass": Poly(p, c, V(.5f, .06f), V(.80f, .40f), V(.62f, .92f), V(.36f, .92f), V(.20f, .40f)); Line(p, back, s * .035f, V(.5f, .10f), V(.47f, .44f), V(.38f, .88f)); Line(p, back, s * .035f, V(.24f, .41f), V(.47f, .44f), V(.77f, .40f)); break;
                case "Gentle": p.fillColor = c; p.BeginPath(); p.MoveTo(V(.04f, .78f)); p.BezierCurveTo(V(.26f, .44f), V(.74f, .44f), V(.96f, .78f)); p.ClosePath(); p.Fill(); D(.5f, .40f, .05f); break;
                case "Steep": Poly(p, c, V(.16f, .86f), V(.42f, .22f), V(.58f, .22f), V(.84f, .86f)); D(.5f, .11f, .05f); break;
                case "Loud": Poly(p, c, V(.18f, .90f), V(.40f, .56f), V(.60f, .56f), V(.82f, .90f)); L(V(.5f, .44f), V(.5f, .12f)); L(V(.36f, .44f), V(.22f, .20f)); L(V(.64f, .44f), V(.78f, .20f)); break;
                case "None": A(.5f, .5f, .28f); break;
                case "mouse": Rect(p, c, x + .28f * s, y + .10f * s, .44f * s, .80f * s, .22f * s, w); Poly(p, c, V(.32f, .42f), V(.32f, .30f), V(.40f, .17f), V(.48f, .15f), V(.48f, .42f)); L(V(.30f, .45f), V(.70f, .45f)); break;
                case "hand": D(.5f, .38f, .11f); A(.5f, .38f, .24f, 150, 390); Line(p, c, s * .15f, V(.5f, .40f), V(.5f, .70f)); Rect(p, c, x + .34f * s, y + .62f * s, .40f * s, .28f * s, .12f * s); break;
                case "door": Rect(p, c, x + .26f * s, y + .14f * s, .48f * s, .74f * s, .22f * s, w); D(.62f, .54f, .045f); L(V(.12f, .88f), V(.88f, .88f)); break;
                case "pic": Rect(p, c, x + .12f * s, y + .2f * s, .76f * s, .6f * s, .06f * s, w); Poly(p, c, V(.2f, .72f), V(.42f, .42f), V(.56f, .60f), V(.66f, .50f), V(.8f, .72f)); break;
                default: D(.5f, .5f, .16f); break;
            }
        }
        public static Pic I(string k, float s, Color c, Color? back = null) => new(s, s, (p, w, h) => Icon(p, k, 0, 0, Mathf.Min(w, h), c, back ?? Paper));

        // ---------------------------------------------------------------- numbers
        static readonly string[] Words = { "", "", "", " billion", " trillion", " quadrillion", " quintillion", " sextillion", " septillion", " octillion", " nonillion", " decillion" };
        /// <summary>1,234 then 12.3K, 4.56M, then words. Prefs.Numbers: 0 short, 1 words from a million, 2 powers of ten.</summary>
        public static string N(double v)
        {
            if (double.IsNaN(v)) return "0"; if (double.IsInfinity(v)) return "endless"; var ci = CultureInfo.InvariantCulture; if (v < 0) return "-" + N(-v);
            if (v < 9.95 && v != Math.Floor(v)) return v.ToString("0.0", ci); if (v < 10000) return Math.Floor(v).ToString("#,0", ci);
            int e = (int)Math.Floor(Math.Log10(v) + 1e-12); if (Prefs.Numbers == 2 && e >= 6 || e >= 36) { double m = Math.Floor(v / Math.Pow(10, e) * 100) / 100; return m.ToString("0.00", ci) + "e" + e; }
            int g = e / 3; double q = v / Math.Pow(10, g * 3); string f = q >= 100 ? "0" : q >= 10 ? "0.0" : "0.00"; double r = q >= 100 ? 1 : q >= 10 ? 10 : 100; string t = (Math.Floor(q * r) / r).ToString(f, ci);
            return g == 1 ? t + "K" : g == 2 ? t + (Prefs.Numbers == 1 ? " million" : "M") : t + Words[g];
        }
        public static string Clock(double s) => s < 90 ? $"{Math.Max(1, Math.Ceiling(s)):0} s" : s < 5400 ? $"{Math.Ceiling(s / 60):0} min" : s < 172800 ? $"{s / 3600:0.#} h" : $"{s / 86400:0} days";
    }

    /// <summary>A picture drawn with a pen instead of loaded from a file.</summary>
    public class Pic : VisualElement
    {
        readonly Action<Painter2D, float, float> draw;
        public Pic(float w, float h, Action<Painter2D, float, float> d) { draw = d; pickingMode = PickingMode.Ignore; style.flexShrink = 0; if (w >= 0) style.width = w; if (h >= 0) style.height = h; generateVisualContent += c => { float a = contentRect.width, b = contentRect.height; if (a > 0 && b > 0) draw(c.painter2D, a, b); }; }
    }

    /// <summary>Something you can go to with the arrows and use with one button.</summary>
    public interface INav { void Use(); bool Side(int d); void Focus(bool on); bool Can { get; } void Held(float dt); }

    public class Btn : VisualElement, INav
    {
        public Action Act, OnFocus; public Label Text; public Pic Pict; bool can = true; readonly Clickable click;
        public bool Can { get => can; set { if (can == value) return; can = value; EnableInClassList("off", !value); } }
        public Btn(string text, string cls, Action act, string icon = null, float size = 18, float iconSize = 26)
        {
            Act = act; this.Cls("btn nav " + cls); bool light = cls.Contains("red") || cls.Contains("teal") || cls.Contains("on"); var c = light ? Ink.Cream : Ink.Dark;
            if (icon != null) { Pict = Ink.I(icon, iconSize, c, light ? cls.Contains("red") ? Ink.Red : Ink.Teal : Ink.Paper); Add(Pict); if (!string.IsNullOrEmpty(text)) Pict.style.marginRight = 8; }
            if (!string.IsNullOrEmpty(text)) { Text = Ink.T(text, size, "b"); Text.style.color = StyleKeyword.Null; Text.style.unityTextAlign = TextAnchor.MiddleCenter; Add(Text); }
            click = new Clickable(() => { Ui.I?.Pointed(); Use(); }); this.AddManipulator(click);
            RegisterCallback<PointerDownEvent>(_ => AddToClassList("down"), TrickleDown.TrickleDown); RegisterCallback<PointerUpEvent>(_ => RemoveFromClassList("down"), TrickleDown.TrickleDown); RegisterCallback<PointerLeaveEvent>(_ => RemoveFromClassList("down")); RegisterCallback<PointerCaptureOutEvent>(_ => RemoveFromClassList("down"));
            RegisterCallback<PointerEnterEvent>(e => { if (e.pointerType == UnityEngine.UIElements.PointerType.mouse) OnFocus?.Invoke(); });
        }
        public virtual void Use() { Link.Snd(can ? "ui_tap" : "ui_no"); Act?.Invoke(); }
        public virtual bool Side(int d) => false; public virtual void Focus(bool on) { if (on) OnFocus?.Invoke(); } public virtual void Held(float dt) { }
    }

    /// <summary>For things you cannot take back: fills up while you hold it.</summary>
    public sealed class HoldBtn : Btn
    {
        float t; bool down; readonly Action done; readonly VisualElement fill; const float Need = 1.6f;
        public HoldBtn(string text, Action a) : base(text, "red", null) { done = a; fill = new VisualElement { pickingMode = PickingMode.Ignore }.At(0, 0, null, 0); fill.style.backgroundColor = new Color(0, 0, 0, .28f); fill.style.width = 0; fill.style.borderTopLeftRadius = fill.style.borderBottomLeftRadius = 12; Insert(0, fill); RegisterCallback<PointerDownEvent>(_ => down = true, TrickleDown.TrickleDown); RegisterCallback<PointerUpEvent>(_ => down = false, TrickleDown.TrickleDown); RegisterCallback<PointerLeaveEvent>(_ => down = false); schedule.Execute(s => { if (down) Held(s.deltaTime / 1000f); else if (t > 0) Set(t - s.deltaTime / 600f); }).Every(16); }
        void Set(float v) { t = Mathf.Max(0, v); fill.style.width = Length.Percent(Mathf.Clamp01(t / Need) * 100); if (t >= Need) { t = 0; down = false; done(); } }
        public override void Held(float dt) => Set(t + dt); public override void Use() { }
    }

    public sealed class Slide : VisualElement, INav
    {
        public bool Can => true; readonly Func<float> get; readonly Action<float> set; readonly VisualElement knob; readonly float lo, hi, step; readonly Label val; readonly Func<float, string> show;
        public Slide(Func<float> g, Action<float> s, float lo = 0, float hi = 1, float step = .05f, Func<float, string> show = null)
        {
            get = g; set = s; this.lo = lo; this.hi = hi; this.step = step; this.show = show ?? (v => $"{v * 100:0}%"); this.Cls("row nav"); style.flexGrow = 1; style.maxWidth = 420; style.minWidth = 0; style.flexShrink = 1;
            var tr = new VisualElement().Cls("track"); tr.style.minWidth = 90; tr.Add(new VisualElement { pickingMode = PickingMode.Ignore }.Cls("rail")); knob = new VisualElement { pickingMode = PickingMode.Ignore }.Cls("knob"); tr.Add(knob); Add(tr); val = Ink.T("", 16, "b", null, TextAnchor.MiddleRight).Wh(58 * Ink.K); Add(val);
            void To(Vector2 p) { float u = Mathf.Clamp01((p.x - 13) / Mathf.Max(1, tr.contentRect.width - 26)); Put(this.lo + u * (this.hi - this.lo)); }
            tr.RegisterCallback<PointerDownEvent>(e => { tr.CapturePointer(e.pointerId); To(e.localPosition); e.StopPropagation(); }); tr.RegisterCallback<PointerMoveEvent>(e => { if (tr.HasPointerCapture(e.pointerId)) { To(e.localPosition); e.StopPropagation(); } }); tr.RegisterCallback<PointerUpEvent>(e => { if (tr.HasPointerCapture(e.pointerId)) { tr.ReleasePointer(e.pointerId); Link.Snd("ui_tap"); Ui.I?.Settle(); } });
            tr.RegisterCallback<GeometryChangedEvent>(_ => Look()); Look();
        }
        void Put(float v) { v = Mathf.Clamp(Mathf.Round(v / step) * step, lo, hi); if (Mathf.Abs(v - get()) < step * .4f) return; set(v); Look(); }
        void Look() { float u = Mathf.InverseLerp(lo, hi, get()), w = knob.parent.contentRect.width; if (!float.IsNaN(w)) knob.style.left = 13 + u * Mathf.Max(0, w - 26); val.text = show(get()); }
        public void Use() { } public bool Side(int d) { Put(get() + d * step); Ui.I?.Settle(); return true; } public void Focus(bool on) { } public void Held(float dt) { }
    }

    public sealed class Switch : VisualElement, INav
    {
        public bool Can => true; readonly Func<bool> get; readonly Action<bool> set;
        public Switch(Func<bool> g, Action<bool> s) { get = g; set = s; this.Cls("nav mid"); this.Wh(76, 48); var b = Ink.Box("sw", Ink.Box("dot")); b.Add(Ink.I("tick", 18, Ink.Cream).At(8, 7)); Add(b); this.AddManipulator(new Clickable(() => { Ui.I?.Pointed(); Use(); })); Look(); }
        void Look() { this[0].EnableInClassList("on", get()); this[0][1].See(get()); } public void Use() { set(!get()); Look(); Link.Snd("ui_tap"); Ui.I?.Settle(); } public bool Side(int d) { if (get() != d > 0) Use(); return true; } public void Focus(bool on) { } public void Held(float dt) { }
    }
}
