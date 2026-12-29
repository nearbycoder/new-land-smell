// What is on the screen while you play: a luggage label with the offerings, one goal, the favours people asked for, the way inside, and little else.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace NLS
{
    /// <summary>A luggage label: cut corners, a hole with a ring round it, a printed line inside the edge.</summary>
    public class Tag : VisualElement
    {
        public Color Fill = Ink.Paper, Edge = Ink.Red; public bool Hole = true; readonly float cut;
        public Tag(float cut = 16) { this.cut = cut; pickingMode = PickingMode.Ignore; generateVisualContent += Draw; }
        void Shape(Painter2D p, float g, float dy) { float w = contentRect.width + resolvedStyle.paddingLeft + resolvedStyle.paddingRight, h = contentRect.height + resolvedStyle.paddingTop + resolvedStyle.paddingBottom, c = cut, r = 7; p.BeginPath(); p.MoveTo(new(c - g * .4f, -g + dy)); p.LineTo(new(w - r, -g + dy)); p.ArcTo(new(w + g, -g + dy), new(w + g, r + dy), r + g); p.LineTo(new(w + g, h - r + dy)); p.ArcTo(new(w + g, h + g + dy), new(w - r, h + g + dy), r + g); p.LineTo(new(c - g * .4f, h + g + dy)); p.LineTo(new(-g, h - c + g * .4f + dy)); p.LineTo(new(-g, c - g * .4f + dy)); p.ClosePath(); }
        void Draw(MeshGenerationContext m)
        {
            var p = m.painter2D; if (contentRect.width <= 0) return; float h = contentRect.height + resolvedStyle.paddingTop + resolvedStyle.paddingBottom;
            if (!Ink.Hc) for (int i = 4; i > 0; i--) { p.fillColor = new Color(.15f, .07f, .03f, .07f); Shape(p, i * 1.6f, 4); p.Fill(); }
            p.fillColor = Ink.Hc ? Color.white : Fill; Shape(p, 0, 0); p.Fill(); p.strokeColor = Ink.Hc ? Color.black : new Color(Edge.r, Edge.g, Edge.b, .55f); p.lineWidth = Ink.Hc ? 3 : 1.5f; Shape(p, Ink.Hc ? -1.5f : -5, 0); p.Stroke();
            if (Hole) { float x = 17; Ink.Dot(p, new Color(Edge.r, Edge.g, Edge.b, 1), x, h / 2, 7); Ink.Dot(p, new Color(.13f, .08f, .06f, 1), x, h / 2, 3.6f); }
        }
    }

    public sealed class Hud
    {
        readonly Ui u; public Hud(Ui ui) { u = ui; }
        VisualElement layer; Tag tag; Label sum, rate, gain, goalT, goalN; VisualElement tl, bl, goalBox, goalIn, reqBox, chips, recs, tems, lines, reviews, hint, hintGlyph, badge, inBox, vent, sleep, right; Label hintT, badgeT; Btn inside, book, gear; Pic glint; readonly List<Req> reqs = new(); readonly Btn[] rec = new Btn[5], tem = new Btn[3];
        double shown = -1, gained; float gainT, tick, slow, press, pulse; string lastSum = "", lastRate = "", goalWas; bool inInside; int afford, hintAt = -1; float hintT0, play, hintGap; string hintId; readonly HashSet<string> learnt = new(); int erupts; bool everHeld; string firstUp;
        public Vector2 CounterAt { get { var b = tag.worldBound; return b.width > 0 ? new Vector2(b.x + 44, b.center.y) : new Vector2(60, 50); } }
        public bool CanInside { get; private set; }
        /// <summary>How high the buttons along the bottom reach, so lines can sit above them.</summary>
        public float Lift { get { float a = layer != null && layer.resolvedStyle.display == DisplayStyle.Flex ? Mathf.Max(inBox.resolvedStyle.display == DisplayStyle.Flex ? inBox.layout.height : 0, chips.parent.layout.height) : 0; return float.IsNaN(a) || a < 1 ? 0 : a + 10; } }

        public void Build()
        {
            layer = u.LHud; if (learnt.Count == 0) foreach (var s in PlayerPrefs.GetString("ui.learnt", "").Split(',')) if (s.Length > 0) learnt.Add(s); bool nar = u.Narrow, low = u.Low; float bigN = nar ? 30 : low ? 26 : 38; reqs.Clear();
            // offerings
            tag = new Tag(nar || low ? 13 : 16); tag.Pad(0, nar || low ? 7 : 10); tag.style.paddingLeft = 32; tag.style.paddingRight = 20; tag.style.alignSelf = Align.FlexStart; tag.Cls("row"); tag.style.minWidth = 150;
            sum = Ink.T("0", bigN, "d", Ink.Hc ? Color.black : Ink.Red); rate = Ink.T("", 14, "b", Ink.Soft); lastSum = lastRate = ""; tag.Add(Ink.I("shell", (nar || low ? 30 : 38) * Mathf.Min(Ink.K, 1.3f), Ink.Red).Gap(0, 0, 9)); tag.Add(Ink.Box("", sum, rate)); gain = Ink.T("", 17, "b over fade gone fromB", Ink.Cream);
            // goal
            goalT = Ink.T("", 15, "b wrap"); goalN = Ink.T("", 14, "", Ink.Soft).Gap(10); goalIn = Ink.Box("in"); goalWas = null; var gr = Ink.Row(goalT.Grow(), goalN); goalBox = Ink.Box("paper fade gone fromL", gr, Ink.Box("bar", goalIn).Gap(0, 6)).Pad(13, 9).Gap(0, 10); goalBox.style.width = nar ? Mathf.Min(u.W - 20, 300) : low ? 250 : 292; if (Ink.K > 1.2f && !nar) goalBox.style.width = 340;
            sleep = new Btn("Go to sleep", "red fade gone fromL", () => u.Cards.AskSleep(), "moon", 17).Gap(0, 12); sleep.style.alignSelf = Align.FlexStart;
            if (nar) gain.style.visibility = Visibility.Hidden;       // no room beside the label: the book button is there
            tl = Ink.Box("", Ink.Row(tag, gain.Gap(12)), goalBox, sleep).At(0, 0); tl.style.alignItems = Align.FlexStart; layer.Add(tl);
            // corner
            gear = new Btn(null, "chip round", () => u.Open("pause"), "gear").Wh(50, 50); book = new Btn(null, "chip round", () => u.Open("book"), "book").Wh(50, 50).Gap(0, 0, 10); right = Ink.Box("", Ink.Row(book, gear)).At(null, 0, 0); right.style.alignItems = Align.FlexEnd; reqBox = Ink.Box().Gap(0, 12); reqBox.style.alignItems = nar ? Align.FlexStart : Align.FlexEnd; (nar ? tl : right).Add(reqBox); layer.Add(right);
            // below
            inside = new Btn(null, "chip round first", () => u.OpenInside(), "inside", 18, nar || low ? 46 : 54); float si = nar || low ? 72 : 86; inside.Wh(si, si); inside.style.backgroundColor = Ink.Hc ? Color.white : Ink.Kraft; glint = new Pic(-1, -1, (p, w, h) => { Ink.Arc(p, Ink.Hc ? Color.black : Ink.Gold, w / 2, h / 2, w / 2 - 2.5f, 5); Ink.Arc(p, Ink.Red, w / 2, h / 2, w / 2 - 6.5f, 1.4f); }); glint.Cls("fill"); inside.Add(glint); badgeT = Ink.T("", 14, "b", Ink.Cream, TextAnchor.MiddleCenter); badge = Ink.Box("badge", badgeT); inside.Add(badge);
            inBox = Ink.Box("fade gone fromB", inside, Ink.T("Inside", 15, "b over", Ink.Cream, TextAnchor.MiddleCenter).Gap(0, 4)).At(null, null, 0, 0); inBox.style.alignItems = Align.Center; layer.Add(inBox);
            string[] rn = { "Plain", "Runny", "Thick", "Foam", "Glass" }, tn = { "Gentle", "Steep", "Loud" }; recs = Ink.Row(); tems = Ink.Row().Gap(0, 0, 0, 8); if (Ink.K > 1.15f) { recs.style.flexWrap = Wrap.Wrap; tems.style.flexWrap = Wrap.Wrap; } for (int i = 0; i < 5; i++) { int k = i; recs.Add(rec[i] = Chip(rn[i], () => PickRecipe(k))); } for (int i = 0; i < 3; i++) { int k = i; tems.Add(tem[i] = Chip(tn[i], () => u.G.SetTemper(u.G.Temper == (Temper)(k + 1) ? Temper.None : (Temper)(k + 1)))); }
            vent = new Btn("Open a side door", "teal", () => { if (u.Placing) u.StopPlacing(); else u.StartPlacing(); }, "door", 16).Gap(0, 0, 0, 10); vent.style.alignSelf = Align.FlexStart; chips = Ink.Box("", tems, recs); if (nar) chips.style.maxWidth = u.W - 100; reviews = Ink.Box().Gap(0, 0, 0, 10); reviews.style.alignItems = Align.FlexStart; bl = Ink.Box("", reviews, vent, chips).At(0, null, null, 0); bl.style.alignItems = Align.FlexStart; bl.style.maxWidth = nar ? u.W - 20 : 420; layer.Add(bl);
            // one short line, only when it helps
            hintGlyph = Ink.Row(); hintT = Ink.T("", nar || low ? 16 : 18, "b wrap", Ink.Cream); hint = Ink.Box("row plate fade gone fromB", hintGlyph, hintT).Pad(18, 8); hintGlyph.style.flexShrink = 0; hintT.style.flexShrink = 1; hint.style.minHeight = 48; hint.style.maxWidth = Mathf.Min(u.W - 24, 560); hintId = null; u.Cards.HintBox = hint;
            Slow(u.G, true); DeviceChanged(); SetInside(inInside); Dim(false);
        }
        Btn Chip(string n, Action a) { bool sm = u.Narrow || u.Low; var b = new Btn(null, "chip", a); b.style.flexDirection = FlexDirection.Column; b.Pad(2, 4); b.style.minHeight = 48; b.style.minWidth = 46; b.style.width = Mathf.Max(sm ? Mathf.Clamp((u.W - 104) / 5 - 5, 46, 54) : 62, 46 * Ink.K); b.Gap(0, 0, 5); b.Add(b.Pict = Ink.I(n, sm ? 22 : 26, Ink.Dark)); b.Add(b.Text = Ink.T(n, 13, "b", null, TextAnchor.MiddleCenter)); b.Text.style.color = StyleKeyword.Null; b.name = n; return b; }
        void Mark(Btn b, bool on) { if (b.ClassListContains("on") == on) return; b.EnableInClassList("on", on); b.Remove(b.Pict); b.Insert(0, b.Pict = Ink.I(b.name, u.Narrow || u.Low ? 22 : 26, on ? Ink.Cream : Ink.Dark, on ? Ink.Teal : Ink.Paper)); }

        public void Reset(Game g) { shown = -1; goalWas = null; play = 0; erupts = 0; gained = 0; foreach (var r in reqs) r.El.RemoveFromHierarchy(); reqs.Clear(); reviews?.Clear(); Hint(null); Slow(g, true); }
        public void SetInside(bool on) { inInside = on; if (layer == null) return; right.See(!on); reqBox.See(!on); goalBox.parent.style.opacity = 1; goalBox.style.visibility = on ? Visibility.Hidden : StyleKeyword.Null; inBox.style.visibility = on ? Visibility.Hidden : StyleKeyword.Null; chips.parent.See(!on); if (on) Dim(false); }
        double earned = -1, got, over; public double Pace => over > 8 ? got / over : 0;
        public void Refresh() => Slow(u.G, true);
        void Dim(bool on) => layer.EnableInClassList("dim", on);

        // ---------------------------------------------------------------- each frame
        public void Frame(Game g, float dt)
        {
            bool ttl = g.Phase == Phase.Title, live = g.Phase is Phase.Play or Phase.Free; layer.See(live || ttl || u.InsideIsOpen); tl.See(!ttl); bl.See(!ttl && !inInside); if (ttl) { inBox.See(false); book.See(false); Dim(false); } if (!live) { foreach (var q in pops) if (q.T > 0) { q.T = 0; q.L.See(false); } TitleHint(g); return; }
            press = g.Holding ? press + dt : 0; if (!inInside) Dim(press > .35f && !u.Modal); play += dt;
            // what really came in lately, offerings of eruptions included: the upgrade cards reckon with it
            if (earned < 0 || g.Earned < earned) { earned = g.Earned; got = over = 0; } if (!inInside && dt > 0) { double k = Math.Exp(-dt / 40); got = got * k + (g.Earned - earned); over = over * k + dt; } earned = g.Earned;
            // the counter runs after the real number: quickly when far behind, never backwards on a gain
            double to = g.Offerings; if (shown < 0) shown = to; double gap = to - shown; if (Math.Abs(gap) < .5 || gap < 0 && -gap < 1) shown = to; else shown += gap * (1 - Math.Exp(-dt * 9)); if ((tick -= dt) < 0) { tick = .05f; string s = Ink.N(Math.Floor(shown + .001)); if (s != lastSum) sum.text = lastSum = s; }
            if (pulse > 0) { pulse = Mathf.Max(0, pulse - dt * 4); float k = Prefs.Calm ? 1 : 1 + pulse * pulse * .09f; sum.style.scale = new Scale(new Vector2(k, k)); }
            if (gainT > 0 && (gainT -= dt) <= 0) { gain.AddToClassList("gone"); gained = 0; }
            if (afford > 0 && inBox.resolvedStyle.display == DisplayStyle.Flex && !Prefs.Calm) { float q = Mathf.Max(0, Mathf.Sin(Time.unscaledTime * 2.6f)), k = 1 + q * q * .045f; inside.style.scale = new Scale(new Vector2(k, k)); glint.style.opacity = .55f + .45f * q; }
            if ((slow -= dt) < 0) Slow(g, false);
            for (int i = 0; i < pops.Count; i++) { var p = pops[i]; if (p.T <= 0) continue; p.T -= dt; if (p.T <= 0 || !u.World(p.At, out var at)) { p.L.See(false); p.T = 0; continue; } p.L.See(true); float a = 1 - p.T / p.Life; p.L.style.left = at.x; p.L.style.top = at.y - 30 - (Prefs.Calm ? 0 : a * 46); p.L.style.opacity = Mathf.Clamp01(p.T * 3) * Mathf.Clamp01(a * 12); float z = Prefs.Calm ? 1 : 1 + Mathf.Max(0, .16f - a) * 3; p.L.style.scale = new Scale(new Vector2(z, z)); }
            for (int i = reviews.childCount - 1; i >= 0; i--) { var e = reviews[i]; float left = (float)e.userData - dt; e.userData = left; if (left < 0) { if (left < -.5f) e.RemoveFromHierarchy(); else if (!e.ClassListContains("gone")) e.AddToClassList("gone"); } }
            if (u.Narrow || u.Low) reviews.See(!u.Cards.Posting); Hints(g, dt);
        }

        void Slow(Game g, bool all)
        {
            slow = .25f; if (g == null || layer == null) return; string r = g.Rate >= .05 ? $"+{Ink.N(g.Rate)} a second" : g.Offerings < 1 ? "offerings" : "offerings"; if (r != lastRate) rate.text = lastRate = r;
            // the first goal that is not done
            GoalView cur = null; var gs = g.Goals(); if (gs != null) foreach (var x in gs) if (!x.Done) { cur = x; break; }
            goalBox.Show(cur != null && !inInside && (erupts > 0 || g.Earned > 0 || g.Act > 1 || g.Area > 0)); if (cur != null) { if (cur.Text != goalWas) { goalWas = cur.Text; greenGoal = g.Act == 1 && cur.Text.Contains("green"); goalT.text = cur.Text; } goalN.text = cur.Want > 1 ? Ink.N(Math.Min(cur.Have, cur.Want)) + " / " + Ink.N(cur.Want) : ""; goalIn.style.width = Length.Percent(Mathf.Clamp01((float)(cur.Have / Math.Max(1e-9, cur.Want))) * 100); }
            sleep.Show(g.CanSleep && !inInside);
            // what can be had inside
            int n = 0; bool any = false; firstUp = null; foreach (var d in Data.Ups) { var st = g.State(d.Id); if (st == UpState.Open) { any = true; n++; firstUp ??= d.Id; } else if (st is UpState.Maxed or UpState.Locked) any = true; }
            CanInside = any && (g.Earned > 0 || g.Act > 1); inBox.Show(CanInside && !inInside); badge.See(n > 0); glint.See(n > 0); if (n != afford) { if (n > afford) Link.Snd("ui_glint"); badgeT.text = n > 9 ? "9+" : n.ToString(); if (n == 0) inside.style.scale = new Scale(Vector2.one); } afford = n;
            bool recipes = false; for (int i = 0; i < 5; i++) { bool h = i == 0 || g.Has((Recipe)i); recipes |= i > 0 && h; rec[i].See(h); Mark(rec[i], (int)g.Recipe == i); } recs.See(recipes); bool tm = g.Temper != Temper.None || g.Level("temper") > 0; tems.See(tm); if (tm) for (int i = 0; i < 3; i++) Mark(tem[i], (int)g.Temper == i + 1);
            vent.Show(g.CanPlaceVent && !inInside); ((Btn)vent).Text.text = u.Placing ? "Not now" : g.Act == 3 ? "Wake a sleeper" : "Open a side door"; if (!g.CanPlaceVent) vent.See(false); book.See(g.Reviews.Count > 0);
            // favours
            for (int i = reqs.Count - 1; i >= 0; i--) if (!g.Requests.Contains(reqs[i].R)) { var o = reqs[i]; o.Out += .25f; if (o.Out >= 1) { o.El.RemoveFromHierarchy(); reqs.RemoveAt(i); } else if (o.Out >= .5f) o.El.Show(false); }
            for (int i = 0; i < g.Requests.Count; i++) { var q = g.Requests[i]; Req v = null; foreach (var x in reqs) if (x.R == q) v = x; if (v == null) { v = new Req(u, q, all); reqs.Add(v); reqBox.Add(v.El); } v.Frame(.25f); }
        }

        /// <summary>A favour somebody asked for, on a label. It opens when new, then folds up; a tap opens it again.</summary>
        sealed class Req
        {
            public readonly Request R; public readonly VisualElement El; readonly VisualElement bar, body; readonly Btn no; float open; public float Out; readonly bool folds; readonly Ui u;
            public Req(Ui ui, Request r, bool old)
            {
                u = ui; R = r; folds = u.W < 1000 || u.Low; float w = u.Narrow ? Mathf.Min(u.W - 20, 320) : u.Low ? 270 : 300; var t = new Tag(13) { Edge = Ink.Teal }; t.Pad(0, 9); t.style.paddingLeft = 32; t.style.paddingRight = 4; t.style.width = w;
                no = new Btn(null, "quiet round", () => { int i = u.G.Requests.IndexOf(R); if (i >= 0) u.G.Dismiss(i); }, "close", 14, 20).Wh(46, 46); no.style.minWidth = no.style.minHeight = 46; bar = Ink.Box("in"); bar.style.backgroundColor = Ink.Teal; var text = Ink.T(r.Def.Text, 15, "wrap"); body = Ink.Box("", text, Ink.T($"Thanks: {Ink.N(r.Pay)} offerings", 13, "", Ink.Soft).Gap(0, 3)).Gap(0, 3);
                var left = Ink.Box("", Ink.T(r.Def.Who, 15, "b wrap", Ink.Hc ? Color.black : Ink.Teal), body, Ink.Box("bar", bar).Gap(0, 7)).Grow(); left.style.justifyContent = Justify.Center; t.Add(Ink.Box("row", left, no.Gap(8))); no.style.alignSelf = Align.FlexStart;
                El = Ink.Box("fade gone fromR", t).Gap(0, 0, 0, 10); if (folds) { t.Hit(); t.RegisterCallback<ClickEvent>(e => { if (e.target is not VisualElement v || v == no || no.Contains(v)) return; open = body.resolvedStyle.display == DisplayStyle.None ? 9 : 0; body.See(open > 0); }); } open = old ? 0 : 10; body.See(!folds || open > 0); El.Show(true);
            }
            public void Frame(float dt) { bar.style.width = Length.Percent(Mathf.Clamp01(R.Progress) * 100); if (folds && open > 0 && (open -= dt) <= 0) body.See(false); }
        }

        public void PickRecipe(int i) { var g = u.G; if (i == 0 || g.Has((Recipe)i)) { if ((int)g.Recipe != i) { g.SetRecipe((Recipe)i); Link.Snd("ui_tap"); } Learn("recipe"); Slow(g, false); } }
        public void NextRecipe() { var g = u.G; for (int k = 1; k < 6; k++) { int i = ((int)g.Recipe + k) % 5; if (i == 0 || g.Has((Recipe)i)) { PickRecipe(i); return; } } }
        public void NextTemper() { var g = u.G; if (g.Level("temper") <= 0) return; g.SetTemper((Temper)((int)g.Temper % 3 + 1)); Link.Snd("ui_tap"); Slow(g, false); }

        // ---------------------------------------------------------------- things that happen
        sealed class Pop { public Label L; public Vector3 At; public float T, Life; } readonly List<Pop> pops = new();
        public void PopAt(string s, Vector3 at, float life = 1.2f, bool big = false)
        {
            if (u.G == null || u.G.Phase is not (Phase.Play or Phase.Free)) return;       // nobody places them during a scene
            Pop p = null; foreach (var q in pops) if (q.T <= 0 && q.L.panel != null) p = q; pops.RemoveAll(q => q.L.panel == null); if (p == null) { if (pops.Count > 9) return; p = new Pop { L = Ink.T("", 20, "d over", Ink.Cream, TextAnchor.MiddleCenter) }; p.L.style.position = Position.Absolute; p.L.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50)); u.LWorld.Add(p.L); pops.Add(p); }
            p.L.text = s; p.L.style.fontSize = (big ? 30 : 20) * Ink.K; p.At = at; p.T = p.Life = life;
        }
        public void On(Game g, in Ev e)
        {
            switch (e.K)
            {
                case EvKind.Offering: gained += e.A; gainT = 1.3f; gain.text = "+" + Ink.N(gained); gain.See(true); gain.RemoveFromClassList("gone"); pulse = 1; break;
                case EvKind.JustRight: PopAt("Just right", Vent(g), 1.4f, true); break;
                case EvKind.Encore: PopAt("And again", Vent(g), 1.4f, true); break;
                case EvKind.Erupt: erupts++; if (e.A > .1f) Learn("hold"); break;
                case EvKind.PressStart: everHeld = true; break;
                case EvKind.Bought: Learn("inside"); Slow(g, false); break;
                case EvKind.Review: if (g.Reviews.Count > 0) Review(g.Reviews[^1]); break;
                case EvKind.RequestNew: Slow(g, false); break;
                case EvKind.RequestDone: foreach (var r in reqs) if (!g.Requests.Contains(r.R)) { r.El.Show(true); var st = Stamp("Done", 26).At(null, 6, 40); r.El.Add(st); st.AddToClassList("fade"); st.Show(true); var el = r.El; el.schedule.Execute(() => el.Show(false)).ExecuteLater(1500); el.schedule.Execute(() => { el.RemoveFromHierarchy(); }).ExecuteLater(2000); reqs.Remove(r); break; } break;
                case EvKind.Goal: Slow(g, false); goalBox.style.backgroundColor = Ink.Gold; goalBox.schedule.Execute(() => goalBox.style.backgroundColor = StyleKeyword.Null).ExecuteLater(500); break;
            }
        }
        static Vector3 Vent(Game g) => g.Vents.Count > 0 ? new Vector3(g.Vents[0].X, g.Vents[0].Y + 5, g.Vents[0].Z) : new Vector3(0, 5, 0);
        /// <summary>One or two words pressed on in red ink, a little crooked.</summary>
        public static VisualElement Stamp(string s, float size) { var e = Ink.Box("fromS", Ink.T(s, size, "d", Ink.Red)).Pad(12, 3).Turn(-8); e.style.borderTopWidth = e.style.borderBottomWidth = e.style.borderLeftWidth = e.style.borderRightWidth = 3; e.style.borderTopColor = e.style.borderBottomColor = e.style.borderLeftColor = e.style.borderRightColor = Ink.Red; e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = 8; e.style.backgroundColor = new Color(.976f, .937f, .851f, .92f); return e; }
        void Review(ReviewLine r)
        {
            while (reviews.childCount > (u.Narrow || u.Low ? 0 : 1)) reviews.RemoveAt(0); var e = Ink.Box("paper fade gone fromL", Ink.Row(Ink.Stars(r.Stars, 15, Ink.Hc ? Color.black : Ink.Red), Ink.T(r.Who, 14, "b", Ink.Soft).Gap(9)), Ink.T(r.Text, 16, "wrap").Gap(0, 3)).Pad(14, 9).Gap(0, 0, 0, 8); e.style.maxWidth = u.Narrow ? u.W - 30 : u.Low ? 320 : 380; e.userData = 5.5f + r.Text.Length * .03f; reviews.Add(e); e.Show(true);
        }

        // ---------------------------------------------------------------- hints
        void Learn(string id) { if (!learnt.Add(id)) return; PlayerPrefs.SetString("ui.learnt", string.Join(",", learnt)); if (hintId == id) Hint(null); }
        public void Forget() { learnt.Clear(); PlayerPrefs.DeleteKey("ui.learnt"); }
        bool greenGoal; string forced; public void Force(string id) { forced = string.IsNullOrEmpty(id) || id == "none" ? null : id; Hint(forced); }
        void Hint(string id) { if (hintId == id) return; hintId = id; hintT0 = 0; if (id == null) { hint?.Show(false); return; } Words(); hint.See(true); hint.Show(true); }
        public void DeviceChanged() { if (hintId != null) Words(); }
        void Words()
        {
            var (glyph, line) = Line(hintId); hintT.text = line; hintGlyph.Clear(); if (glyph != null) foreach (var k in glyph.Split(' ')) hintGlyph.Add(Glyph(k, 32).Gap(0, 0, 8));
        }
        (string, string) Line(string id)
        {
            var d = u.Dev; string By(string m, string t, string k, string p) => d switch { Device.Touch or Device.Pen => t, Device.Keys => k, Device.Pad => p, _ => m };
            return id switch
            {
                "hold" => (By("mouse", "hand", "Space", "pA"), "Hold."),
                "letgo" => (null, "Now let go."),
                "steer" => (By("mouse", "hand", "W A S D", "pL"), By("Lava runs towards the pointer.", "Lava runs towards your finger.", "Lava runs where you push it.", "Lava runs where you push it.")),
                "inside" => (By("inside", "inside", "I", "pX"), "Something inside you is loose. Go and look."),
                "turn" => (By("mouse", "hand", "Q E", "pR"), By("Drag with the right button to look round.", "Two fingers turn and zoom.", "Turn the island.", "Turn the island.")),
                "green" => (null, "Rock turns green by itself. Fresh lava burns that off, so aim somewhere else for a while."),
                "ask" => (null, "Favours can wait for ever. Wave one away if you like."),
                "recipe" => (By(null, null, "R", "pRB"), "Switch recipes whenever you like. It is free."),
                "place" => (By("mouse", "hand", "Space", "pA"), u.G.Act == 3 ? "Press one of the dark shapes in the water." : "Press where the door should be."),
                "sleep" => (null, "You are done here. Sleep whenever you like."),
                _ => (null, "")
            };
        }
        /// <summary>A key cap, a pad button, a mouse or a hand.</summary>
        public static VisualElement Glyph(string k, float s)
        {
            if (k is "mouse" or "hand" or "inside") return Ink.I(k, s, Ink.Cream, Ink.Dark); bool pad = k[0] == 'p'; if (pad) k = k[1..]; var e = Ink.Box("mid", Ink.T(pad && k == "L" ? "L stick" : pad && k == "R" ? "R stick" : k, s * .5f / Mathf.Max(1, Ink.K * .8f), "b", Ink.Dark, TextAnchor.MiddleCenter)); e.style.backgroundColor = Ink.Cream; e.style.height = s; e.style.minWidth = s; e.Pad(k.Length > 1 || pad && k is "L" or "R" && pad ? 9 : 2, 0); float r = pad ? s / 2 : 7; e.style.borderTopLeftRadius = e.style.borderTopRightRadius = e.style.borderBottomLeftRadius = e.style.borderBottomRightRadius = r; e.style.borderBottomWidth = 3; e.style.borderBottomColor = new Color(.6f, .5f, .38f); return e;
        }
        void TitleHint(Game g) { if (g.Phase == Phase.Title && !u.Pages.Open) { if (!g.Holding) Hint("hold"); else Hint(null); } else if (hintId != null) Hint(null); }
        void Hints(Game g, float dt)
        {
            if (forced != null) { Hint(forced); return; }
            if (u.Modal && !u.Placing || !Prefs.Hints) { if (hintId != null) Hint(null); return; } hintT0 += dt; hintGap -= dt;
            if (u.Placing) { Hint("place"); return; } if (hintId == "place") Hint(null);
            if (g.Holding && press > .7f && g.Pressure > .82f && erupts < 2 && !learnt.Contains("letgo")) { Hint("letgo"); return; }
            if (u.Cards.Busy) { if (hintId != null && hintId != "letgo") Hint(null); hintGap = Mathf.Max(hintGap, .8f); if (hintId == null) return; }                       // one line at a time
            if (hintId == "letgo" && !g.Holding) { Hint(null); hintGap = 2; if (erupts > 1) Learn("letgo"); }
            if (hintId != null) { float max = hintId is "hold" ? 60 : hintId == "inside" ? 20 : hintId == "green" ? 11 : 7; if (hintT0 > max) { string id = hintId; Hint(null); if (id != "hold" && id != "inside") Learn(id); hintGap = 6; } return; }
            if (hintGap > 0 || g.Holding) return;
            if (!learnt.Contains("hold") && play > 4) Hint("hold"); else if (erupts >= 3 && !learnt.Contains("steer")) Hint("steer"); else if (afford > 0 && !learnt.Contains("inside")) Hint("inside"); else if (greenGoal && erupts >= 5 && !learnt.Contains("green")) Hint("green"); else if (g.CanSleep && !learnt.Contains("sleep")) Hint("sleep"); else if (g.Requests.Count > 0 && !learnt.Contains("ask")) Hint("ask"); else if (recs.resolvedStyle.display == DisplayStyle.Flex && !learnt.Contains("recipe")) Hint("recipe"); else if (play > 100 && erupts > 8 && !learnt.Contains("turn")) Hint("turn");
        }
    }
}
