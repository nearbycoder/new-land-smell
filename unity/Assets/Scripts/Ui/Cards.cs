// Things that come through the letterbox: the title stamp, act names, postcards of new places, a letter after a time away, what they remember, what the old one says, and the credits.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace NLS
{
    public sealed class Cards
    {
        readonly Ui u; public Cards(Ui ui) { u = ui; }
        public VisualElement HintBox; VisualElement layer, low, plate, title, act, post, big, skip; Label plateT, voice, sub; Btn skipB;
        readonly Queue<(string s, float t, bool deep, bool tick)> lines = new(); float lineT; bool lineDeep; float intro; Phase phase = (Phase)99; float scene, actT, postT; int credit = -1, pick = -1, sleepLine; bool told; OfflineReport letter; Action again;
        readonly Queue<(string kind, string head, string text, string model)> posts = new(); (string kind, string head, string text, string model) nowPost; string actHead, actLine;
        /// <summary>A letter or a choice that wants an answer.</summary>
        public bool Modal { get; private set; }
        /// <summary>Somebody is saying something at the bottom of the screen.</summary>
        public bool Busy => lineT > 0;
        public bool Posting => postT > 0; float postB;

        public void Start(Game g) { if (g.Phase is Phase.Play or Phase.Free) { intro = 3.2f; title.Show(true); } }
        public void Reset(Game g) { lines.Clear(); posts.Clear(); lineT = postT = actT = 0; phase = (Phase)99; credit = -1; pick = -1; Shut(); post?.Show(false); act?.Show(false); plate?.Show(false); voice?.Show(false); if (g.Phase != Phase.Title) title?.Show(false); }

        public void Build()
        {
            layer = u.LCard; bool nar = u.Narrow, lo = u.Low;
            title = Title().Cls("fade gone fromT"); title.See(false); layer.Add(title);
            act = Ink.Box("fade gone fromT").At(0, nar ? u.H * .22f : u.H * .13f, 0); act.style.alignItems = Align.Center; act.See(false); layer.Add(act); if (actT > 0) ActCard();
            low = Ink.Box().At(0, null, 0, 0); low.style.alignItems = Align.Center; plateT = Ink.T("", nar || lo ? 16 : 18, "wrap", Ink.Cream, TextAnchor.MiddleCenter); plate = Ink.Box("row plate fade gone fromB", plateT).Pad(20, 10).Gap(0, 0, 0, 10); plate.style.maxWidth = Mathf.Min(u.W - 28, 620); plate.See(false);
            voice = Ink.T("", nar ? 21 : lo ? 21 : 28, "wrap over fade gone", Ink.Cream, TextAnchor.MiddleCenter).Gap(0, 0, 0, lo ? 8 : 26); voice.style.maxWidth = Mathf.Min(u.W - 36, 820); voice.See(false); low.With(voice, plate, HintBox); HintBox.See(false); layer.Add(low);
            skipB = new Btn("Skip", "chip", () => u.G.SkipScene(), null, 16); skip = Ink.Box("fade gone", skipB).At(null, 0, 0); skip.See(false); layer.Add(skip);
            post = Ink.Box("fade gone fromR"); post.See(false); layer.Add(post); if (postT > 0) Postcard();
            big = Ink.Box("fill mid scrim fade gone"); big.style.left = big.style.right = big.style.top = big.style.bottom = -200; big.See(false); layer.Add(big); bool was = Modal; Modal = false; if (was) again?.Invoke(); if (phase == Phase.Title) title.Show(true);
        }

        // ---------------------------------------------------------------- the stamp with the name on it
        VisualElement Title()
        {
            float w = u.Narrow ? Mathf.Min(320, u.W - 40) : u.Low ? 300 : 470, h = w * .62f; var c = Ink.Box("fill"); c.style.alignItems = Align.Center; c.style.paddingTop = u.Narrow ? u.H * .10f : u.Low ? 0 : u.H * .07f;
            var s = new Pic(w, h, (p, W, H) =>
            {
                for (int i = 4; i > 0; i--) Ink.Rect(p, new Color(.13f, .06f, .03f, .07f), -i * 2, 5 - i * 2, W + i * 4, H + i * 4, 6 + i * 2); Ink.Perforated(p, Ink.Paper, W, H, W * .0135f);
                float m = W * .042f, x0 = m, y0 = m, iw = W - 2 * m, ih = H - 2 * m, cx = W * .5f, sea = y0 + ih * .76f; Ink.Rect(p, new Color(.93f, .72f, .36f), x0, y0, iw, ih);
                Vector2 o = new(cx, sea); for (int i = 0; i < 11; i++) { float a0 = (180 + i * 180f / 10.5f) * Mathf.Deg2Rad, a1 = (180 + (i + .5f) * 180f / 10.5f) * Mathf.Deg2Rad; Ink.Poly(p, new Color(.97f, .84f, .56f), o, Edge(o, a0, x0, y0, iw, ih), Edge(o, a1, x0, y0, iw, ih)); }
                Ink.Poly(p, Ink.Red, new(cx - W * .035f, sea - H * .085f), new(cx + W * .035f, sea - H * .085f), new(cx + W * .06f, sea - H * .02f), new(cx - W * .06f, sea - H * .02f)); Ink.Poly(p, Ink.Dark, new(cx - W * .13f, sea), new(cx - W * .035f, sea - H * .07f), new(cx + W * .035f, sea - H * .07f), new(cx + W * .13f, sea));
                Ink.Rect(p, Ink.Teal, x0, sea, iw, y0 + ih - sea); for (int r = 0; r < 3; r++) for (int i = 0; i < 9; i++) { float x = x0 + iw * ((i + (r % 2) * .5f + .3f) / 9.4f), y = sea + (y0 + ih - sea) * (.24f + r * .26f); if (x + W * .035f < x0 + iw) Ink.Line(p, new Color(.62f, .84f, .80f, .8f), W * .005f, new(x - W * .02f, y), new(x + W * .02f, y)); }
                Ink.Line(p, Ink.Red, W * .010f, new(cx - W * .012f, sea + H * .03f), new(cx + W * .02f, sea + H * .055f), new(cx - W * .015f, sea + H * .085f));
            });
            Label L(string t, float z) { var l = Ink.T(t, z / Ink.K, "d", Ink.Red, TextAnchor.MiddleCenter); l.style.textShadow = new TextShadow { offset = new(w * .006f, w * .008f), blurRadius = 0, color = Ink.Paper }; return l; }
            var words = Ink.Box("", L("New Land", w * .185f), L("Smell", w * .185f)); words.At(0, h * .07f, 0); words[1].style.marginTop = -w * .055f; words.style.alignItems = Align.Center; s.Add(words); s.Turn(-3.5f); s.Add(Postmark(w * .30f).At(null, null, u.Narrow ? w * .02f : -w * .13f, -w * .085f)); c.Add(s); return c;
        }
        static Vector2 Edge(Vector2 o, float a, float x, float y, float w, float h) { float c = Mathf.Cos(a), s = Mathf.Sin(a), t = 1e9f; if (c > .001f) t = Mathf.Min(t, (x + w - o.x) / c); if (c < -.001f) t = Mathf.Min(t, (x - o.x) / c); if (s < -.001f) t = Mathf.Min(t, (y - o.y) / s); return o + new Vector2(c, s) * t; }
        /// <summary>First day of issue, which is true.</summary>
        static VisualElement Postmark(float d)
        {
            var c = new Color(.17f, .13f, .11f, .88f); var e = new Pic(d, d, (p, w, h) => { Ink.Arc(p, c, w / 2, h / 2, w * .47f, w * .018f); Ink.Arc(p, c, w / 2, h / 2, w * .29f, w * .014f); for (int i = 0; i < 4; i++) { p.strokeColor = c; p.lineWidth = w * .018f; p.BeginPath(); float y = h * (.30f + i * .13f), x = w * 1.0f; p.MoveTo(new(x, y)); p.BezierCurveTo(new(x + w * .10f, y - h * .06f), new(x + w * .16f, y + h * .06f), new(x + w * .26f, y)); p.Stroke(); } });
            string t = "FIRST DAY * FIRST DAY * "; for (int i = 0; i < t.Length; i++) { float a = i * 360f / t.Length - 90; if (t[i] == ' ') continue; var l = Ink.T(t[i] == '*' ? "\u2022" : t[i].ToString(), d * .115f / Ink.K, "b", c, TextAnchor.MiddleCenter); l.style.position = Position.Absolute; l.style.width = l.style.height = d * .16f; l.style.left = d / 2 + Mathf.Cos(a * Mathf.Deg2Rad) * d * .38f - d * .08f; l.style.top = d / 2 + Mathf.Sin(a * Mathf.Deg2Rad) * d * .38f - d * .08f; l.Turn(a + 90); e.Add(l); }
            var n = Ink.T("1", d * .30f / Ink.K, "d", c, TextAnchor.MiddleCenter).Cls("fill"); e.Add(n); e.Turn(14); return e;
        }

        // ---------------------------------------------------------------- lines at the bottom
        public void Say(string s, float t = 0) => Push(s, t, false); void Push(string s, float t, bool deep, bool tick = false) { if (string.IsNullOrEmpty(s) || lines.Count > 5) return; lines.Enqueue((s, t > 0 ? t : 2.4f + s.Length * (deep ? .062f : .045f), deep, tick)); }
        void Lines(float dt)
        {
            if (lineT > 0) { lineT -= dt; if (lineT <= 0) { plate.Show(false); voice.Show(false); lineT = -.35f; } return; } if (lineT < 0) { lineT = Mathf.Min(0, lineT + dt); return; }
            if (lines.Count == 0 || u.Pages.Open || Modal) return; var l = lines.Dequeue(); lineT = l.t; lineDeep = l.deep; if (l.deep) { voice.text = l.s; voice.Show(true); } else { plateT.text = l.s; if (plate.childCount > 1) plate.RemoveAt(0); if (l.tick) plate.Insert(0, Ink.I("tick", 22, Ink.Gold, Ink.Dark).Gap(0, 0, 9)); plate.Show(true); }
        }

        // ---------------------------------------------------------------- each frame
        public void Frame(Game g, float dt)
        {
            if (g.Phase != phase) Turn(g); scene += dt; if (intro > 0 && (intro -= dt) <= 0 && phase != Phase.Title) title.Show(false); Lines(dt); bool hide = u.InsideIsOpen || u.Pages.Open; low.See(!u.Pages.Open); HintBox.style.marginBottom = 0; float lift = u.InsideIsOpen ? 0 : u.Narrow || u.Low ? u.Hud.Lift : 0; if (postT > 0 && (u.Narrow || u.Low) && post.layout.height > 1) lift = Mathf.Max(lift, postB + post.layout.height + 8); low.style.bottom = lift; low.style.right = u.InsideIsOpen && !u.Narrow ? Mathf.Min(u.Low ? 330 : 380, u.W * .45f) + 24 : 0;      /* beside the upgrade card, never under it */
            if (actT > 0 && !hide && (actT -= dt) <= 0) act.Show(false);
            if (postT > 0) { if (!hide && !Modal) postT -= dt; if (postT <= 0) post.Show(false); post.style.visibility = hide ? Visibility.Hidden : StyleKeyword.Null; } else if (postT > -1) postT -= dt; else if (posts.Count > 0 && !hide && !Modal && !g.Holding && actT <= 0 && g.Phase is Phase.Play or Phase.Free && posts.Count > 0 && !hide) { nowPost = posts.Dequeue(); postT = 7 + nowPost.text.Length * .045f; Postcard(); Link.Snd("ui_card"); }
            if (g.Phase == Phase.Dormant && !told && scene > 5 + sleepLine * 6.2f && sleepLine < Data.SleepLines.Length) Push(Data.SleepLines[sleepLine++], 5.4f, true);
            if (g.Phase == Phase.Credits) { int k = (int)(scene / 5.2f); if (k != credit) { credit = k; if (k < Data.CreditLines.Length) { var s = Data.CreditLines[k]; act.Clear(); act.Add(Ink.T(s, k == 0 ? u.Narrow ? 46 : 68 : u.Narrow ? 23 : 30, k == 0 ? "d over wrap" : "over wrap", Ink.Cream, TextAnchor.MiddleCenter)); act[0].style.maxWidth = u.W - 40; actT = 4.4f; act.Show(true); } } }
            if (g.Phase == Phase.Choose && !Modal && scene > .8f && g.MemoryChoice.Length > 0) Choose();
        }
        void Turn(Game g)
        {
            var was = phase; phase = g.Phase; scene = 0; told = false; sleepLine = 0; credit = -1; title.Show(phase == Phase.Title || intro > 0); skip.Show(phase is Phase.Dormant or Phase.Credits); if (phase is Phase.Dormant or Phase.Ending) { u.Close(); u.CloseInside(); posts.Clear(); post.Show(false); postT = 0; lines.Clear(); Shut(); }
            if (was is Phase.Dormant or Phase.Choose) { lines.Clear(); if (lineT > .3f) lineT = .3f; }      // nothing from the long sleep is said on the next morning
            if (was == Phase.Choose && phase != Phase.Choose) Shut(); if (phase == Phase.Free && was is Phase.Credits or Phase.Ending) u.Open("seas");
        }
        public void On(Game g, in Ev e)
        {
            switch (e.K)
            {
                case EvKind.Say: if (g.Phase == Phase.Choose) break; bool scene = g.Phase is Phase.Dormant or Phase.Ending or Phase.Credits; if (g.Phase == Phase.Dormant) told = true; Push(e.S, 0, scene); break;
                case EvKind.ElderSpeaks: Push(e.S, 0, true); break;
                case EvKind.LittleOne: case EvKind.Breakthrough: case EvKind.TheEnd: Push(e.S, 0, true); break;
                case EvKind.DepthMark: Push(e.S, 0, true); break;
                case EvKind.DormantReady: Push(e.S, 0, false); break;
                case EvKind.Goal: if (!string.IsNullOrEmpty(e.S)) Push(e.S, 2.6f, false, true); break;
                case EvKind.RequestDone: if (!string.IsNullOrEmpty(e.S)) Push(Data.Req(e.S)?.Done ?? e.S, 0, false); break;
                case EvKind.RequestGone: if (!string.IsNullOrEmpty(e.S)) Push(e.S, 2.6f, false); break;
                case EvKind.ActStart: { int a = Mathf.Clamp(e.I, 1, Data.Acts.Length); var d = Data.Acts[a - 1]; if (a == 1) { Push(e.S ?? d.Line, 4, false); break; } actHead = d.Name; actLine = e.S ?? d.Line; actT = 6.5f; ActCard(); break; }
                case EvKind.Feature: if (!string.IsNullOrEmpty(e.S)) { int k = e.I >= 0 && e.I < g.Features.Count ? (int)g.Features[e.I].Kind : -1; if (k < 0 && Enum.TryParse<Feat>(e.S, true, out var f)) k = (int)f; if (k >= 0) posts.Enqueue(("New here", Data.FeatNames[k], Data.FeatCards[k], Model((Feat)k))); } break;
                case EvKind.FeatureUp: if (e.I >= 0 && e.I < g.Features.Count) { var f = g.Features[e.I]; u.Hud.PopAt(f.Level switch { 2 => "A better ", 3 => "A fine ", _ => "A famous " } + Data.FeatNames[(int)f.Kind].ToLowerInvariant(), new Vector3(f.X, f.Y + 3, f.Z), 1.8f); } break;
            }
        }
        public void Try(int k) { postT = -2; posts.Enqueue(("New here", Data.FeatNames[k], Data.FeatCards[k], Model((Feat)k))); }
        static string Model(Feat f) => f switch { Feat.Bay => "canoe", Feat.Beach => "turtle", Feat.Ridge => "tree_fern", Feat.Flat => "hut1", Feat.Pool => "spa", Feat.Cliff => "gull", Feat.Islet => "lighthouse", _ => "parrot" };

        void ActCard()
        {
            act.Clear(); act.Add(Ink.T(actHead, u.Narrow ? 46 : u.Low ? 46 : 78, "d over", Ink.Cream, TextAnchor.MiddleCenter).Fit(u.W - 40)); var l = Ink.T(actLine, u.Narrow ? 18 : 22, "over wrap", Ink.Cream, TextAnchor.MiddleCenter).Gap(0, 6); l.style.maxWidth = Mathf.Min(u.W - 48, 640); act.Add(l); act.Show(true); title.Show(false);
        }

        // ---------------------------------------------------------------- postcards
        /// <summary>The printed front of a card: rays, sea, and the thing itself standing in it.</summary>
        VisualElement Front(string model, float w, float h, int hue)
        {
            var sky = (hue % 3) switch { 0 => new Color(.95f, .76f, .42f), 1 => new Color(.55f, .76f, .74f), _ => new Color(.91f, .60f, .47f) }; var ray = Color.Lerp(sky, Ink.Paper, .5f); var sea = hue % 3 == 1 ? new Color(.16f, .37f, .52f) : Ink.Teal;
            var e = new Pic(w, h, (p, W, H) => { Ink.Rect(p, sky, 0, 0, W, H); Vector2 o = new(W * .5f, H * .70f); for (int i = 0; i < 9; i++) { float a0 = (180 + i * 180f / 8.5f) * Mathf.Deg2Rad, a1 = (180 + (i + .5f) * 180f / 8.5f) * Mathf.Deg2Rad; Ink.Poly(p, ray, o, Edge(o, a0, 0, 0, W, H), Edge(o, a1, 0, 0, W, H)); } Ink.Rect(p, sea, 0, H * .70f, W, H * .30f); p.fillColor = new Color(.93f, .84f, .64f); p.BeginPath(); p.MoveTo(new(W * .10f, H * .92f)); p.BezierCurveTo(new(W * .26f, H * .72f), new(W * .74f, H * .72f), new(W * .90f, H * .92f)); p.ClosePath(); p.Fill(); }); e.style.overflow = Overflow.Hidden;
            var t = u.Snap.Of(model); if (t) { var im = Ink.Box("fill"); im.style.backgroundImage = Background.FromRenderTexture((RenderTexture)t); im.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Contain); im.style.backgroundRepeat = new BackgroundRepeat(Repeat.NoRepeat, Repeat.NoRepeat); im.style.backgroundPositionX = new BackgroundPosition(BackgroundPositionKeyword.Center); im.style.backgroundPositionY = new BackgroundPosition(BackgroundPositionKeyword.Center); im.style.top = h * .04f; im.style.bottom = h * .04f; e.Add(im); }
            else e.Add(Ink.Box("fill mid", Ink.I("inside", h * .5f, Ink.Red, Ink.Paper)));
            return e;
        }
        void Postcard()
        {
            post.Clear(); bool flat = u.Narrow || u.Low; float w = flat ? Mathf.Min(u.W - 20, 440) : 336, gap = u.W - 20 - 300 - 92; bool beside = u.Low && !u.Narrow && gap > 380; if (beside) w = Mathf.Min(440, gap); var n = nowPost; int hue = Mathf.Abs(n.head.Length + n.head[0]); var card = Ink.Box("paper").Hit().Pad(9, 9); card.style.width = w; card.style.borderTopLeftRadius = card.style.borderTopRightRadius = card.style.borderBottomLeftRadius = card.style.borderBottomRightRadius = 5;
            var words = Ink.Box("", Ink.T(n.kind, 14, "b", Ink.Hc ? Color.black : Ink.Teal), Ink.T(n.head, flat ? 24 : 32, "d", Ink.Hc ? Color.black : Ink.Red), Ink.T(n.text, flat ? 15 : 16, "wrap").Gap(0, 3)); var x = new Btn(null, "chip round", () => Dismiss(), "close", 14, 20).Wh(46, 46).At(null, 2, 2);
            if (flat) { card.Cls("row"); card.style.alignItems = Align.Stretch; card.Add(Front(n.model, w * .30f, 116 * Mathf.Lerp(1, Ink.K, .8f), hue)); words.Grow().Pad(12, 2); words.style.paddingRight = 2; words[1].style.paddingRight = 40; card.Add(words); } else { card.Add(Front(n.model, w - 18, 176, hue)); words.Pad(8, 9); card.Add(words); } card.Add(x);
            postB = beside ? 0 : u.Hud.Lift + 6; if (flat) post.At(beside ? 300 + (gap - w) / 2 : Mathf.Max(0, (u.W - 20 - w) / 2), null, null, postB); else post.At(null, null, 0, 138); if (!Prefs.Calm && !flat) card.Turn(1.6f); post.Add(card); post.Show(true);
        }
        public bool Dismiss() { if (postT <= 0) return false; postT = .01f; return true; }

        // ---------------------------------------------------------------- letters and choices
        VisualElement Sheet(Action how, float w)
        {
            again = how; Modal = true; big.Clear(); big.Hit(); var e = u.Edges; var s = Ink.Box("paper"); s.style.width = Mathf.Min(u.W - 20, w); s.style.maxHeight = u.H - 24; s.Pad(u.Narrow ? 20 : 34, u.Narrow || u.Low ? 18 : 28); big.Add(s); big.Show(true); u.FocusIfKeys(); return s;
        }
        void Shut() { if (!Modal) return; Modal = false; again = null; big?.Show(false); u.Pointed(); }
        public void Back() { if (letter != null) { letter = null; Shut(); } else if (phase != Phase.Choose) Shut(); }

        /// <summary>What happened while nobody was looking, as a letter from the island.</summary>
        public void Letter(OfflineReport r)
        {
            if (r == null || r.Offerings <= 0 && (r.Lines == null || r.Lines.Length == 0) || phase is Phase.Dormant or Phase.Choose or Phase.Ending or Phase.Credits) return; letter = r; var s = Sheet(() => Letter(r), 560); title.Show(false);
            var stamp = new Pic(74, 88, (p, w, h) => { Ink.Perforated(p, Ink.Kraft, w, h, 3.2f); Ink.Rect(p, Ink.Teal, 8, 8, w - 16, h - 16); Ink.Icon(p, "inside", 13, 18, w - 26, Ink.Cream, Ink.Red); }).At(null, 18, 20).Turn(4); s.Add(stamp);
            var h = Ink.T("Dear Volcano,", u.Narrow ? 30 : 38, "d", Ink.Hc ? Color.black : Ink.Red); h.style.marginRight = 80; s.Add(h); s.Add(Ink.T($"You were out for {Long(r.Seconds)}.", 16, "wrap", Ink.Soft).Gap(0, 2, 84)); var sv = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden }; sv.style.flexShrink = 1; sv.style.marginTop = u.Narrow ? 34 : 14; if (r.Lines != null) foreach (var l in r.Lines) sv.Add(Ink.T(l, 18, "wrap").Gap(0, 0, 0, 9)); if (r.NewPeople > 0) sv.Add(Ink.T(r.NewPeople == 1 ? "One new person moved in." : $"{r.NewPeople} new people moved in.", 18, "wrap").Gap(0, 0, 0, 9)); s.Add(sv);
            s.Add(Ink.Row(Ink.I("shell", 40, Ink.Red), Ink.Box("", Ink.T("+" + Ink.N(r.Offerings), 32, "d", Ink.Hc ? Color.black : Ink.Red), Ink.T("left on your doorstep", 15, "", Ink.Soft)).Gap(12)).Gap(0, 10, 0, 16)); s.Add(new Btn("Good morning", "red first", () => { letter = null; Link.Snd("ui_stamp"); Shut(); }, null, 19)); Link.Snd("ui_card");
        }
        static string Long(double s) => s < 5400 ? $"{Math.Max(1, Math.Round(s / 60)):0} minutes" : s < 129600 ? $"{Math.Round(s / 3600):0} hours" : $"{Math.Round(s / 86400):0} days";

        public void AskSleep()
        {
            var s = Sheet(AskSleep, 520); s.Add(Ink.T("Go to sleep?", u.Narrow ? 32 : 42, "d", Ink.Hc ? Color.black : Ink.Red)); s.Add(Ink.T("Centuries go by. The land stays as you made it, the people stay, and they keep sending you things. You wake somewhere new, and you remember everything.", 18, "wrap").Gap(0, 8, 0, 20));
            var a = new Btn("Sleep", "red first", () => { Shut(); u.G.Sleep(); }, "moon", 19); var b = new Btn("Not yet", "quiet", Shut, null, 19); s.Add(Ink.Row(a.Grow(), b.Grow().Gap(12)));
        }

        void Choose()
        {
            var g = u.G; bool col = u.Narrow; bool tall = !u.Narrow && !u.Low; pick = -1; var s = Sheet(Choose, col ? 480 : 980); s.RemoveFromClassList("paper"); s.style.width = Mathf.Min(u.W - 20, col ? 480 : 980); s.Pad(0, 0); s.Add(Ink.T("What do they remember?", u.Narrow ? 28 : u.Low ? 30 : 46, "d over", Ink.Cream, TextAnchor.MiddleCenter).Fit(u.W - 30)); if (!u.Low) s.Add(Ink.T("They will tell it to the next one. You keep it for good.", 17, "over wrap", Ink.Cream, TextAnchor.MiddleCenter).Gap(0, 2));
            var ok = new Btn("Keep this one", "red", () => { if (pick >= 0) { int k = pick; Shut(); g.ChooseMemory(k); } }, null, 19) { Can = false }; ok.style.alignSelf = Align.Center; ok.style.minWidth = 220;
            var row = new VisualElement(); row.style.flexDirection = col ? FlexDirection.Column : FlexDirection.Row; row.style.marginTop = row.style.marginBottom = u.Low ? 8 : 16; row.style.flexShrink = 1; var all = new List<Btn>();
            for (int i = 0; i < g.MemoryChoice.Length; i++)
            {
                int k = i; var m = g.MemoryChoice[i]; var b = new Btn(null, "paper" + (i == 0 ? " first" : ""), null); b.style.alignItems = Align.Stretch; b.style.justifyContent = Justify.FlexStart; b.Pad(10, 10); b.style.borderTopLeftRadius = b.style.borderTopRightRadius = b.style.borderBottomLeftRadius = b.style.borderBottomRightRadius = 6; float bw = (Mathf.Min(u.W - 20, 980) - 32) / 3;
                var words = Ink.Box("", Ink.T(m.Name, col || u.Low ? 21 : 27, "d wrap", Ink.Hc ? Color.black : Ink.Red), Ink.T(m.Text, col || u.Low ? 15 : 17, "wrap").Gap(0, 4)); if (col) { b.style.flexDirection = FlexDirection.Row; b.Add(Front(m.Model, 92, 100, i + 1)); words.Grow().Pad(12, 2); b.Gap(0, i > 0 ? 10 : 0); } else { b.style.flexDirection = FlexDirection.Column; b.style.width = bw; b.Add(Front(m.Model, bw - 20, tall ? 190 : 78, i + 1)); words.Pad(6, 10); if (i > 0) b.Gap(16); } b.Add(words);
                b.Act = () => { if (pick == k) { ok.Use(); return; } pick = k; ok.Can = true; for (int j = 0; j < all.Count; j++) { var old = all[j].Q("kept"); if (j != k) old?.RemoveFromHierarchy(); else if (old == null) { var st = Hud.Stamp("This one", 20).At(null, 14, 12); st.name = "kept"; all[j].Add(st); st.AddToClassList("fade"); st.Show(true); } all[j].style.opacity = j == k ? 1 : .72f; } }; all.Add(b); row.Add(b);
            }
            if (col) { var sv = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden }; sv.style.flexShrink = 1; sv.Add(row); s.Add(sv); } else s.Add(row); s.Add(ok);
        }
    }
}
