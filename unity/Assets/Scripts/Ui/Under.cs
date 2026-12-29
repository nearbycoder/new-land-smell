// Over the Inside: a round target on every bud in the rock, and one big label that says what the chosen one does and what it costs.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace NLS
{
    public sealed class Under
    {
        readonly Ui u; public Under(Ui ui) { u = ui; }
        public VisualElement Layer; public bool IsOpen { get; private set; } public string Sel { get; private set; }
        readonly List<Bud> buds = new(); Tag card; Label chamber, name, text, level, price, line; VisualElement pips, top, map; Btn buy, close; readonly Btn[] rooms = new Btn[6]; VisualElement roomBox; int room = -1; float slow, since; bool flat; UpDef cur; VisualElement head;

        sealed class Bud { public UpDef D; public Btn B; public Label P; public UpState St = (UpState)99; public int Lv = -1; public bool Seen; }

        public void Build(bool open, string sel)
        {
            Layer.Clear(); buds.Clear(); Layer.See(false); IsOpen = false; if (open) { Open(sel, true); }
        }

        public void Open(string id = null, bool quiet = false)
        {
            IsOpen = true; since = 0; Layer.Clear(); buds.Clear(); Layer.See(true); if (!quiet) { Link.InsideShow(true); Link.Snd("ui_open"); } flat = !Link.InsideReady; var e = u.Edges; bool wide = !u.Narrow;
            if (flat) { map = Map(); Layer.Add(map); }
            foreach (var d in Data.Ups)
            {
                var b = new Bud { D = d }; b.B = new Btn(null, "round", null).Wh(54, 54); b.B.style.position = Position.Absolute; b.B.style.translate = new Translate(Length.Percent(-50), Length.Percent(-50)); b.B.style.minWidth = b.B.style.minHeight = 46; b.B.Act = () => { if (Sel == d.Id && since > .25f) Buy(); else Pick(d.Id); }; b.B.OnFocus = () => Pick(d.Id); var bb = b; b.B.Add(new Pic(-1, -1, (p, w, h) => Ring(p, w, h, bb)).Cls("fill")); b.P = Ink.T("", 13, "b", Ink.Dark, TextAnchor.MiddleCenter); var chip = Ink.Box("", b.P).Pad(7, 1); if (wide && !u.Low) { var nm = Ink.T(d.Name, 12, "b", Ink.Dark, TextAnchor.MiddleCenter); nm.style.whiteSpace = WhiteSpace.NoWrap; chip.Insert(0, nm); chip.Pad(8, 2); } chip.style.backgroundColor = Ink.Paper; chip.style.borderTopLeftRadius = chip.style.borderTopRightRadius = chip.style.borderBottomLeftRadius = chip.style.borderBottomRightRadius = 6; var hold = Ink.Box("mid", chip).At(-60, null, -60, wide && !u.Low ? -30 : -13); b.B.Add(hold); b.B.See(false); buds.Add(b); Layer.Add(b.B);
            }
            // which room this is
            chamber = Ink.T("", u.Narrow ? 28 : 38, "d over", Ink.Cream); line = Ink.T("", 16, "over wrap", Ink.Cream).Gap(0, 2); head = Ink.Box("", chamber, line).Pad(14, 6); head.style.backgroundColor = new Color(.09f, .045f, .03f, .66f); head.style.borderTopLeftRadius = head.style.borderTopRightRadius = head.style.borderBottomLeftRadius = head.style.borderBottomRightRadius = 12; head.At(wide ? null : e.x + 4, wide ? e.y : null, null, null); if (wide) { head.style.right = e.z + 66; head.style.alignItems = Align.FlexEnd; } else { head.style.top = e.y + 74 * Mathf.Lerp(1, Ink.K, .7f); head.style.right = e.z; } if (!u.Low) Layer.Add(head);
            close = new Btn(u.Narrow ? null : "Back up", "chip", () => u.CloseInside(), "back", 17); if (u.Narrow) close.Cls("round").Wh(50, 50); Layer.Add(close.At(null, e.y, e.z)); if (wide) head.style.right = e.z + 150 * Mathf.Lerp(1, Ink.K, .6f);
            // the way from room to room, for every hand
            roomBox = Ink.Box(); room = -1; if (!flat) { bool lie = u.Narrow; roomBox.style.flexDirection = lie ? FlexDirection.Row : FlexDirection.Column; for (int i = 0; i < 6; i++) { int k = i; var rb = rooms[i] = new Btn(null, "round", () => Go(k)).Wh(46, 46); rb.style.minWidth = rb.style.minHeight = 46; rb.name = "room"; rb.Add(new Pic(-1, -1, (p, w, h) => { bool on = room == k; int can = 0; foreach (var b in buds) if (b.D.Chamber == k && b.St == UpState.Open) can++; Ink.Dot(p, new Color(.1f, .05f, .03f, .62f), w / 2, h / 2, on ? 15 : 10); Ink.Dot(p, on ? Ink.Gold : new Color(1, .95f, .86f, .85f), w / 2, h / 2, on ? 11 : 6); if (can > 0) { Ink.Dot(p, Ink.Cream, w / 2 + 11, h / 2 - 11, 7.5f); Ink.Dot(p, Ink.Red, w / 2 + 11, h / 2 - 11, 5.5f); } }).Cls("fill")); roomBox.Add(rb); } if (lie) roomBox.At(e.x, e.y + 60 * Mathf.Lerp(1, Ink.K, .7f)); else roomBox.At(e.x, u.H * .5f - 138); Layer.Add(roomBox); if (lie) head.style.top = e.y + 106 * Mathf.Lerp(1, Ink.K, .7f); }
            // the label
            card = new Tag(18) { Fill = Ink.Paper }; card.Hit(); card.Pad(0, 14); card.style.paddingLeft = 36; card.style.paddingRight = 18; name = Ink.T("", u.Low ? 22 : 26, "d wrap", Ink.Hc ? Color.black : Ink.Red); text = Ink.T("", 16, "wrap").Gap(0, 4); level = Ink.T("", 15, "wrap", Ink.Hc ? Color.black : Ink.Teal).Gap(0, 5); pips = Ink.Row(); price = Ink.T("", 20, "b wrap", Ink.Hc ? Color.black : Ink.Dark); buy = new Btn("Buy", "red", Buy, "shell", 20, 24); buy.style.minWidth = u.Low ? 118 : 150; buy.style.flexShrink = 0;
            var say = Ink.Box("", pips, price); say.style.flexShrink = 1; say.style.flexGrow = 1; say.style.marginRight = 8; var foot = Ink.Row(say, buy).Gap(0, 12); card.Add(Ink.Row(name)); card.Add(text); card.Add(level); card.Add(foot); card.style.position = Position.Absolute; card.style.bottom = e.w; if (wide) { card.style.right = e.z; card.style.width = Mathf.Min(u.Low ? 330 : 380, u.W * .5f) * Mathf.Lerp(1, Ink.K, .5f); } else { card.style.left = e.x; card.style.right = e.z; } Layer.Add(card);
            slow = 0; Refresh(u.G); if (id == null) { string first = null, any = null; foreach (var b in buds) { if (b.St == UpState.Open && first == null) first = b.D.Id; if (b.St == UpState.Locked && any == null) any = b.D.Id; } id = first ?? any; } Sel = null; Pick(id); if (!quiet) u.FocusIfKeys();
        }
        public void Close(bool quiet = false) { if (!IsOpen) return; IsOpen = false; Layer.See(false); Layer.Clear(); buds.Clear(); Sel = null; Link.Hover(null); Link.InsideShow(false); if (!quiet) Link.Snd("ui_close"); }

        void Ring(Painter2D p, float w, float h, Bud b)
        {
            float x = w / 2, y = h / 2, r = w / 2 - 4; bool sel = b.D.Id == Sel; var c = b.St == UpState.Open ? Ink.Gold : new Color(1, .97f, .9f, b.St == UpState.Hint ? .5f : .75f); if (Ink.Hc) c = b.St == UpState.Open ? Color.yellow : Color.white;
            if (b.St == UpState.Hint) { for (int i = 0; i < 8; i++) Ink.Arc(p, c, x, y, r - 3, 3, i * 45, i * 45 + 20); }
            else if (b.St == UpState.Maxed) { Ink.Dot(p, Ink.Teal, x + r * .72f, y - r * .72f, 9); Ink.Icon(p, "tick", x + r * .72f - 7, y - r * .72f - 7, 14, Ink.Cream, Ink.Teal); }
            else { Ink.Arc(p, new Color(.1f, .05f, .03f, .5f), x, y, r, b.St == UpState.Open ? 7 : 5); Ink.Arc(p, c, x, y, r, b.St == UpState.Open ? 4.5f : 2.5f); if (b.D.Max > 1) for (int i = 0; i < b.D.Max; i++) { float a = (-90 + (i - (b.D.Max - 1) * .5f) * 24) * Mathf.Deg2Rad; Ink.Dot(p, i < b.Lv ? Ink.Red : new Color(.2f, .12f, .09f, .85f), x + Mathf.Cos(a) * r, y + Mathf.Sin(a) * r, 4.6f); if (i < b.Lv) Ink.Dot(p, Ink.Cream, x + Mathf.Cos(a) * r, y + Mathf.Sin(a) * r, 1.8f); } }
            if (sel) { Ink.Arc(p, Ink.Cream, x, y, r + 5.5f, 3); }
            if (flat) { var col = b.St == UpState.Maxed ? Ink.Red : b.St == UpState.Hint ? new Color(.35f, .22f, .18f) : new Color(.55f, .28f, .2f); Ink.Dot(p, col, x, y, r - 8); if (b.St == UpState.Hint) { } else Ink.Dot(p, new Color(1, .8f, .5f, .5f), x - r * .2f, y - r * .25f, r * .16f); }
        }

        void Pick(string id)
        {
            if (Sel == id) return; since = 0; foreach (var b in buds) if (b.D.Id == Sel || b.D.Id == id) b.B[0].MarkDirtyRepaint(); Sel = id; cur = Data.Up(id); Link.Hover(id); foreach (var b in buds) if (b.D.Id == Sel) b.B[0].MarkDirtyRepaint(); Words();
        }
        public void Step(int d) => Go(Mathf.Clamp((room < 0 ? 0 : room) + d, 0, 5));
        public void Go(int k) { Inside.I?.Focus(k); string first = null, any = null; foreach (var b in buds) if (b.D.Chamber == k && b.St != UpState.Hidden) { if (b.St == UpState.Open) first ??= b.D.Id; any ??= b.D.Id; } if ((first ?? any) != null) Pick(first ?? any); }
        void Words()
        {
            card.See(cur != null); if (cur == null) { chamber.text = "The Inside"; line.text = "It is warm in here."; return; } var g = u.G; var st = g.State(cur.Id); int lv = g.Level(cur.Id); int at = flat || !Inside.I ? cur.Chamber : Inside.I.Room; chamber.text = Data.ChamberNames[at]; line.text = Data.ChamberLines[at];
            if (st == UpState.Hint) { name.text = "Something in the rock"; text.text = NeedLine(cur, g); level.See(false); pips.Clear(); price.text = ""; buy.See(false); return; }
            name.text = cur.Name; text.text = cur.Text; bool more = cur.Levels != null && cur.Levels.Length > 1; string next = more ? cur.Levels[Mathf.Clamp(st == UpState.Maxed ? lv - 1 : lv, 0, cur.Levels.Length - 1)] : ""; level.See(more && next != cur.Text); level.text = next;
            pips.Clear(); if (cur.Max > 1) pips.Add(new Pic(cur.Max * 17, 18, (p, w, h) => { for (int i = 0; i < cur.Max; i++) { if (i < lv) Ink.Dot(p, Ink.Hc ? Color.black : Ink.Red, 7 + i * 17, h / 2, 5.5f); else Ink.Arc(p, Ink.Hc ? Color.black : Ink.Soft, 7 + i * 17, h / 2, 5, 1.6f); } }));
            bool max = st == UpState.Maxed; buy.See(!max); double c = max ? 0 : g.CostOf(cur.Id); buy.Can = st == UpState.Open; buy.Text.text = Ink.N(Math.Ceiling(c)); double lack = c - g.Offerings; price.style.fontSize = 14 * Ink.K; price.text = max ? cur.Max > 1 ? "Fully grown" : "Yours" : lack > 0 ? Wait(lack, g) : cur.Verb && lv == 0 ? "Something new to do" : "You can have this";
        }
        /// <summary>What is missing, or how long that takes at the pace of the last minute, eruptions and all. Never a wait of hours: an eruption shortens it anyway.</summary>
        string Wait(double lack, Game g) { double pace = Math.Max(g.Rate, u.Hud.Pace), s = pace > 0 ? lack / pace : 1e9; return s < 1200 ? "in about " + Ink.Clock(s) : Ink.N(Math.Ceiling(lack)) + " to go"; }
        static string NeedLine(UpDef d, Game g)
        {
            string n = d.Needs; if (string.IsNullOrEmpty(n)) return d.Act > g.Act ? "Not in this sea. Later." : "Not yet. Keep going."; var up = Data.Up(n); if (up != null) return g.State(n) is UpState.Hint or UpState.Hidden ? "Something else has to open first." : $"It is waiting for \"{up.Name}\"."; int k = n.IndexOf(':'); if (k < 0) return "Not yet. Keep going."; string v = n[(k + 1)..];
            return n[..k] switch { "f" => $"It wants to see a {v.ToLowerInvariant()} first.", "p" => $"It opens when {v} people live here.", "a" => $"It opens at {v} square metres of land.", "n" => $"It opens after {v} eruptions.", _ => "Not in this sea. Later." };
        }
        void Buy() { if (cur == null || since < .12f) return; var g = u.G; if (g.State(cur.Id) == UpState.Maxed || g.State(cur.Id) == UpState.Hint) return; if (g.Buy(cur.Id)) { since = 0; foreach (var b in buds) b.Lv = -1; Refresh(g); Words(); } else { Link.Snd("ui_no"); buy.AddToClassList("down"); buy.schedule.Execute(() => buy.RemoveFromClassList("down")).ExecuteLater(140); Words(); } }

        public void Frame(Game g, float dt)
        {
            if (!IsOpen) return; since += dt; if (!flat && Inside.I && Inside.I.Room != room) { room = Inside.I.Room; for (int i = 0; i < 6; i++) rooms[i][0].MarkDirtyRepaint(); Words(); } if ((slow -= dt) < 0) { slow = .3f; Refresh(g); Words(); }
            foreach (var b in buds)
            {
                bool see = b.St != UpState.Hidden; Vector2 at = default; if (see) see = flat ? Flat(b.D, out at) : Link.Spot(b.D.Id, out var w) && u.World(w, out at) && at.x > -30 && at.y > -30 && at.x < u.W + 30 && at.y < u.H + 30; if (b.Seen != see) { b.Seen = see; b.B.See(see); } if (see) { b.B.style.left = at.x; b.B.style.top = at.y; }
            }
        }
        void Refresh(Game g)
        {
            if (!flat) for (int i = 0; i < 6; i++) rooms[i][0].MarkDirtyRepaint();
            foreach (var b in buds) { var st = g.State(b.D.Id); int lv = g.Level(b.D.Id); if (st != b.St || lv != b.Lv) { b.St = st; b.Lv = lv; b.B[0].MarkDirtyRepaint(); b.P.parent.parent.See(st is UpState.Open or UpState.Locked); b.B.EnableInClassList("first", b.D.Id == Sel); } if (st is UpState.Open or UpState.Locked) { string p = Ink.N(Math.Ceiling(g.CostOf(b.D.Id))); if (b.P.text != p) b.P.text = p; b.P.parent.style.backgroundColor = st == UpState.Open ? Ink.Gold : Ink.Paper; b.P.style.unityFontStyleAndWeight = FontStyle.Normal; } }
        }
        public void On(Game g, in Ev e) { if (IsOpen && e.K == EvKind.Bought) { slow = 0; foreach (var b in buds) if (b.D.Id == e.S) { var el = b.B; if (!Prefs.Calm) { el.style.scale = new Scale(new Vector2(1.5f, 1.5f)); el.schedule.Execute(() => el.style.scale = new Scale(Vector2.one)).ExecuteLater(60); } } } }
        public void DeviceChanged() { }

        // ---------------------------------------------------------------- without the cutaway: a printed one
        static readonly Rect[] Rooms = { new(.36f, .02f, .28f, .20f), new(.05f, .24f, .42f, .20f), new(.53f, .24f, .42f, .20f), new(.05f, .47f, .42f, .20f), new(.53f, .47f, .42f, .20f), new(.24f, .70f, .52f, .20f) };
        Rect Area => u.Narrow ? new Rect(10, 118, u.W - 20, u.H - 118 - 250) : new Rect(u.W * .03f, u.Low ? 60 : 96, u.W * .60f, u.H - (u.Low ? 70 : 130));
        bool Flat(UpDef d, out Vector2 at) { var a = Area; var r = Rooms[d.Chamber]; at = new Vector2(a.x + (r.x + r.width * (.06f + .88f * d.U)) * a.width, a.y + (r.y + r.height * (.10f + .80f * d.V)) * a.height); return true; }
        VisualElement Map()
        {
            var e = new Pic(-1, -1, (p, w, h) =>
            {
                Ink.Rect(p, new Color(.10f, .06f, .06f), 0, 0, w, h); var a = Area; Vector2 V(float x, float y) => new(a.x + x * a.width, a.y + y * a.height); Ink.Poly(p, new Color(.27f, .17f, .14f), V(.32f, -.03f), V(.68f, -.03f), V(1.04f, .5f), V(1.1f, 1.1f), V(-.1f, 1.1f), V(-.04f, .5f)); foreach (var r in Rooms) { var q = new Rect(a.x + r.x * a.width, a.y + r.y * a.height, r.width * a.width, r.height * a.height); Ink.Rect(p, new Color(.16f, .09f, .08f), q.x, q.y, q.width, q.height, 26); Ink.Rect(p, new Color(.72f, .28f, .16f, .7f), q.x, q.y, q.width, q.height, 26, 2); }
            }); e.Cls("fill"); return e;
        }
    }
}
