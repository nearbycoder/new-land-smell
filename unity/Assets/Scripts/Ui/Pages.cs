// The brochure you can open at any time: pause, settings, the guest book, the graphics lab, saves, and a choice of seas once the story is over.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace NLS
{
    public sealed class Pages
    {
        readonly Ui u; public Pages(Ui ui) { u = ui; }
        public string Name { get; private set; } public bool Open => Name != null; string from; VisualElement scrim, sheet, body; TextField text_; ScrollView scroll; bool wide;
        public bool Typing => text_?.panel != null && text_.focusController?.focusedElement is VisualElement f && (f == text_ || text_.Contains(f));
        static readonly (string id, string name)[] Tabs = { ("sound", "Sound"), ("picture", "Picture"), ("comfort", "Comfort"), ("controls", "Controls"), ("lab", "Graphics lab"), ("save", "Save") };

        public void Build(string page)
        {
            scrim = Ink.Box("fill mid scrim fade gone").Hit(); scrim.See(false); u.LPage.Add(scrim); Name = null; if (page != null) Show(page, true);
        }
        public void Show(string page, bool quiet = false)
        {
            bool was = Open; if (page == Name && !quiet) return; bool same = quiet && page == shown_; Vector2 off = same && scroll != null ? scroll.scrollOffset : Vector2.zero; int nav = same ? u.NavIndex() : -1; shown_ = page; if (!was) from = page; Name = page; Main.Paused = true; if (!quiet) Link.Snd(was ? "ui_tap" : "ui_open"); scrim.Clear(); text_ = null; var e = u.Edges; wide = u.W >= 760; bool tab = Array.Exists(Tabs, t => t.id == page), full = u.Narrow || u.Low;
            sheet = Ink.Box("paper"); float w = page switch { "pause" => 400, "seas" => 620, "book" => 880, _ => 860 }; sheet.style.width = Mathf.Min(u.W - (full ? 12 : 48), w); sheet.style.maxHeight = u.H - Mathf.Max(12, e.y) - Mathf.Max(12, e.w) + (full ? 8 : 0); if (tab || page == "book") { sheet.style.height = Mathf.Min(u.H - 16 - (full ? Mathf.Max(0, e.y - 10) + Mathf.Max(0, e.w - 10) : 40), 690); } sheet.Pad(full ? 16 : 30, full ? 12 : 24); scrim.Add(sheet);
            // heading
            string head = page switch { "pause" => "A quiet moment", "book" => "Guest book", "seas" => "Stay awake", _ => "Settings" }; var close = new Btn(null, "quiet round", () => u.Close(), "close", 14, 24).Wh(48, 48); var top = Ink.Row(Ink.T(head, full ? 28 : 38, "d", Ink.Hc ? Color.black : Ink.Red).Grow(), close); top.style.flexShrink = 0; sheet.Add(top);
            if (tab)
            {
                var tabs = Ink.Box(); foreach (var (id, name) in Tabs) { string k = id; var b = new Btn(name, "tab" + (id == page ? " on first" : ""), () => Show(k), null, 16); b.style.minHeight = 46; if (wide) { b.style.justifyContent = Justify.FlexStart; b.Gap(0, 0, 0, 3); } else b.Pad(11, 2); tabs.Add(b); }
                body = Scroll(); if (wide) { tabs.style.width = 168 * Mathf.Lerp(1, Ink.K, .6f); tabs.style.flexShrink = 0; tabs.style.marginRight = 28; var row = Ink.Row(tabs, scroll).Gap(0, 12); row.style.alignItems = Align.Stretch; row.style.flexGrow = 1; row.style.flexShrink = 1; row.style.minHeight = 0; sheet.Add(row); }
                else { tabs.style.flexDirection = FlexDirection.Row; tabs.style.flexWrap = Wrap.Wrap; tabs.style.flexShrink = 0; tabs.style.marginTop = 4; tabs.style.marginBottom = 4; sheet.Add(tabs); sheet.Add(scroll); }
            }
            else { body = Scroll(); scroll.style.flexGrow = page == "book" ? 1 : 0; scroll.style.marginTop = 10; sheet.Add(scroll); }
            switch (page) { case "pause": Pause(); break; case "book": Book(); break; case "seas": Seas(); break; case "sound": SoundP(); break; case "picture": Picture(); break; case "comfort": Comfort(); break; case "controls": Controls(); break; case "lab": LabP(); break; case "save": Save(); break; }
            if (!was || quiet) { scrim.Show(true); } if (!quiet) u.FocusIfKeys(); if (same) { var sv = scroll; u.Root.schedule.Execute(() => { if (sv != scroll || sv.panel == null) return; u.NavTo(nav); sv.scrollOffset = off; }).ExecuteLater(60); }
        }
        string shown_; /// <summary>The next tab, for the shoulder buttons.</summary>
        public void Step(int d) { int i = Array.FindIndex(Tabs, t => t.id == Name); if (i >= 0) Show(Tabs[(i + d + Tabs.Length) % Tabs.Length].id); }
        VisualElement Scroll() { scroll = new ScrollView(ScrollViewMode.Vertical) { horizontalScrollerVisibility = ScrollerVisibility.Hidden, touchScrollBehavior = ScrollView.TouchScrollBehavior.Elastic }; scroll.mouseWheelScrollSize = 60; scroll.style.flexGrow = 1; scroll.style.flexShrink = 1; scroll.style.minHeight = 0; scroll.contentContainer.style.paddingRight = 12; return scroll.contentContainer; }
        public void Hide() { if (!Open) return; Name = null; text_ = null; Main.Paused = false; scrim.Show(false); Link.Snd("ui_close"); Prefs.Set(); }
        public void Back() { if (Typing) { text_.Blur(); return; } if (from == "pause" && Name != "pause") Show("pause"); else u.Close(); }
        public void Frame(Game g, float dt) { }

        // ---------------------------------------------------------------- rows
        static readonly Color Txt = Ink.Dark;
        VisualElement Set(string name, string note, VisualElement ctl)
        {
            var l = Ink.Box("", Ink.T(name, 17, "b wrap"), note == null ? null : Ink.T(note, 14, "wrap", Ink.Soft)).Grow(); l.style.minWidth = 0; bool stack = (ctl is Slide || ctl.childCount > 2) && (u.Narrow || Ink.K > 1.3f); var r = Ink.Box("set", l, ctl); if (stack) { r.style.flexDirection = FlexDirection.Column; r.style.alignItems = Align.Stretch; l.style.flexBasis = StyleKeyword.Auto; l.style.flexGrow = 0; l.style.flexShrink = 0; r.style.paddingTop = 8; if (ctl is Slide) { ctl.style.maxWidth = StyleKeyword.None; ctl.style.flexGrow = 0; ctl.style.flexShrink = 0; } } else { l.style.marginRight = 16; if (ctl is Slide) ctl.style.flexBasis = 0; } body.Add(r); return r;
        }
        /// <summary>A few words side by side, one of them chosen.</summary>
        VisualElement Pick(string[] names, Func<int> get, Action<int> set)
        {
            var row = Ink.Row(); row.style.flexWrap = Wrap.Wrap; row.style.flexShrink = 0; var all = new Btn[names.Length]; void Look() { for (int i = 0; i < all.Length; i++) all[i].EnableInClassList("on", get() == i); }
            for (int i = 0; i < names.Length; i++) { int k = i; all[i] = new Btn(names[i], "tab line", () => { set(k); Look(); }, null, 15); all[i].style.minHeight = 46; all[i].Pad(12, 2); all[i].Gap(0, 2, 5, 2); row.Add(all[i]); } Look(); return row;
        }
        void Note(string s) => body.Add(Ink.T(s, 15, "wrap", Ink.Soft).Gap(0, 6, 0, 8));

        void Pause()
        {
            void B(string t, string cls, Action a, string icon = null) { var b = new Btn(t, cls, a, icon, 19); b.Gap(0, 0, 0, 10); b.style.minHeight = u.Low ? 46 : 54; body.Add(b); }
            B("Back to the island", "red first", () => u.Close()); B("Guest book", "quiet", () => Show("book"), "book"); if (u.G.Phase == Phase.Free || PlayerPrefs.GetInt("ui.seas", 0) == 1) B("Choose a sea", "quiet", () => Show("seas"), "moon"); B("Settings", "quiet", () => Show("sound"), "gear"); if (Screen.fullScreen || !Application.isMobilePlatform) B(Screen.fullScreen ? "Leave full screen" : "Full screen", "quiet", () => { Screen.fullScreen = !Screen.fullScreen; u.Close(); }, "pic");
            if (Application.platform is RuntimePlatform.LinuxPlayer or RuntimePlatform.WindowsPlayer or RuntimePlatform.OSXPlayer) B("Save and leave", "quiet", () => { Main.SaveNow("quit"); Application.Quit(); }, "door"); Note("Everything is saved as you go.");
        }

        void Book()
        {
            var rs = u.G.Reviews; float sum = 0; foreach (var r in rs) sum += r.Stars; if (rs.Count == 0) { body.Add(Ink.T("Nobody has written anything yet.", 24, "d wrap", Ink.Soft).Gap(0, 20)); Note("People write in it after a good show, a warm pool, or being evacuated."); return; }
            float av = sum / rs.Count; body.Add(Ink.Row(Ink.T(av.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture), u.Low ? 34 : 52, "d", Ink.Hc ? Color.black : Ink.Red), Ink.Box("", Ink.Stars(Mathf.RoundToInt(av), 24, Ink.Hc ? Color.black : Ink.Red), Ink.T(rs.Count == 1 ? "from one visitor" : $"from {rs.Count} visitors", 15, "", Ink.Soft).Gap(0, 3)).Gap(16)).Gap(0, 0, 0, 12));
            bool two = u.W > 900; VisualElement a = Ink.Box().Grow(), b = Ink.Box().Grow(); if (two) { b.Gap(34); var row = Ink.Row(a, b); row.style.alignItems = Align.FlexStart; body.Add(row); } else { a.style.flexBasis = StyleKeyword.Auto; body.Add(a); } int n = 0; for (int i = rs.Count - 1; i >= 0 && n < 60; i--, n++) { var r = rs[i]; var line = Ink.Box("", Ink.T(r.Text, 17, "wrap"), Ink.Row(Ink.Stars(r.Stars, 14, Ink.Hc ? Color.black : Ink.Red), Ink.T(r.Who, 14, "b", Ink.Soft).Gap(10)).Gap(0, 4)).Pad(0, 11); line.style.borderBottomWidth = 1; line.style.borderBottomColor = new Color(.17f, .13f, .11f, .16f); (two && n % 2 == 1 ? b : a).Add(line); }
        }

        void Seas()
        {
            Note("The story is told. Every sea is open, with everything you learned, and nobody is asking for anything."); PlayerPrefs.SetInt("ui.seas", 1); for (int i = 0; i < Data.Acts.Length; i++) { int k = i + 1; var d = Data.Acts[i]; var b = new Btn(null, "quiet" + (i == 0 ? " first" : ""), () => { u.Close(); u.G.StayAwake(k); }); b.style.alignItems = Align.Stretch; b.style.flexDirection = FlexDirection.Column; b.Pad(16, 9); b.Gap(0, 0, 0, 10); b.Add(Ink.T(d.Name, 23, "d", Ink.Hc ? Color.black : Ink.Red)); b.Add(Ink.T(d.Line, 15, "wrap")); body.Add(b); }
        }

        void SoundP()
        {
            Set("Everything", null, new Slide(() => Prefs.Master, v => { Prefs.Master = v; Prefs.Set(); })); Set("Music", null, new Slide(() => Prefs.Music, v => { Prefs.Music = v; Prefs.Set(); })); Set("The island", "Lava, sea, birds and people", new Slide(() => Prefs.Sound, v => { Prefs.Sound = v; Prefs.Set(); }));
        }
        void Picture()
        {
            Set("Quality", Prefs.TierAuto ? $"Automatic, now {new[] { "low", "medium", "high", "ultra" }[Mathf.Clamp(Prefs.Tier, 0, 3)]}" : "You chose this", Pick(new[] { "Auto", "Low", "Medium", "High", "Ultra" }, () => Prefs.TierAuto ? 0 : Prefs.Tier + 1, i => { Prefs.SetTier(i - 1); u.Root.schedule.Execute(() => { if (Name == "picture") Show("picture", true); }).ExecuteLater(30); }));
            Set("Camera shake", null, new Slide(() => Prefs.ShakeAmount, v => { Prefs.ShakeAmount = v; Prefs.Set(); })); Set("Flashes", "Lightning and bright bursts", new Switch(() => Prefs.Flashes, v => { Prefs.Flashes = v; Prefs.Set(); })); body.Add(new Btn("Open the graphics lab", "quiet", () => Show("lab"), "pic", 16).Gap(0, 14));
        }
        void Comfort()
        {
            Set("Text size", null, new Slide(() => Prefs.TextSize, v => { Prefs.TextSize = v; }, 1, 1.6f, .1f)); Set("Reduced motion", "Things fade instead of flying, and the camera keeps still", new Switch(() => Prefs.Calm, v => { Prefs.Calm = v; Prefs.Set(); })); Set("High contrast", "Black on white, hard edges", new Switch(() => Prefs.Contrast, v => { Prefs.Contrast = v; })); Set("Colour-blind cues", "Shapes and patterns next to every colour that means something", new Switch(() => Prefs.Cues, v => { Prefs.Cues = v; })); Set("Hints", "One short line when something is new", new Switch(() => Prefs.Hints, v => { Prefs.Hints = v; Prefs.Set(); }));
            Set("Big numbers", null, Pick(new[] { "4.56M", "4.56 million", "4.56e6" }, () => Prefs.Numbers, i => { Prefs.Numbers = i; Prefs.Set(); }));
        }
        void Controls()
        {
            string[] what = { "Hold and let go", "Where the lava goes", "Turn the island", "Closer, further", "The Inside", "Recipe", "Temperament", "Side door", "Guest book", "Pause, back", "Walk the buttons" }; (string who, string[] how)[] all = {
                ("Mouse", new[] { "Left button", "Point", "Drag with the right button", "Wheel", "Inside, bottom right", "Bottom left", "Bottom left", "Button, bottom left", "Book, top right", "Gear, top right", "" }), ("Touch", new[] { "Press and hold", "Your finger", "Two fingers, turn", "Two fingers, pinch", "Inside, bottom right", "Bottom left", "Bottom left", "Button, bottom left", "Book, top right", "Gear, top right", "" }),
                ("Keyboard", new[] { "Space", "W A S D or arrows", "Q and E", "+ and -", "I", "R, or 1 to 5", "T", "V", "G", "Esc, or P", "Tab, Enter" }), ("Gamepad", new[] { "A", "Left stick", "Right stick", "Triggers", "X", "Right shoulder", "Left shoulder", "D-pad, then A", "Y", "Start, B", "D-pad" }) };
            Device d = u.Dev; int first = d == Device.Keys ? 2 : d == Device.Pad ? 3 : d is Device.Touch or Device.Pen ? 1 : 0; for (int o = 0; o < 4; o++) { int k = o == 0 ? first : o <= first ? o - 1 : o; body.Add(Ink.T(all[k].who, 23, "d", Ink.Hc ? Color.black : Ink.Red).Gap(0, o == 0 ? 4 : 20, 0, 4)); for (int i = 0; i < what.Length; i++) if (all[k].how[i] != "") { var r = Ink.Box("set", Ink.T(what[i], 16, "wrap").Grow(), Ink.T(all[k].how[i], 16, "b wrap", null, TextAnchor.MiddleRight).Grow()); r.style.minHeight = 38; body.Add(r); } }
        }
        void LabP()
        {
            Note("Twelve things that make the picture. Turn one off, look at the island, turn it on again."); for (int i = 0; i < Lab.Count; i++) { int k = i; Set(Lab.Names[i], Lab.Notes[i], new Switch(() => Lab.On(k), v => Lab.Set(k, v))); } body.Add(Ink.Row(new Btn("All on", "teal", () => { Lab.All(true); Show("lab", true); }, null, 16), new Btn("Look at the island", "quiet", () => u.Close(), null, 16).Gap(10)).Gap(0, 14)); var note = scroll;
        }
        void Save()
        {
            string ago = Store.SavedAt == default ? "Saved as you go." : $"Last saved {Math.Max(0, (int)(DateTime.UtcNow - Store.SavedAt).TotalSeconds)} seconds ago."; Note(string.IsNullOrEmpty(Store.Problem) ? ago : ago + " There was a problem: " + Store.Problem + "."); var said = Ink.T("", 15, "b wrap", Ink.Hc ? Color.black : Ink.Teal).Gap(0, 8);
            text_ = new TextField { multiline = true, maxLength = 4000000 }; text_.style.height = 96; text_.style.fontSize = 14; text_.Cls("nav-skip"); text_.verticalScrollerVisibility = ScrollerVisibility.Auto; text_.textEdition.placeholder = "Your island as text appears here. To bring one in, paste it here."; text_.RegisterCallback<KeyDownEvent>(e => e.StopPropagation());
            var r = Ink.Row(new Btn("Write my island out", "teal", () => { string t = Main.Export(); text_.value = t; GUIUtility.systemCopyBuffer = t; text_.Focus(); text_.SelectAll(); said.text = "Copied. Keep it somewhere safe."; }, null, 16), new Btn("Bring this one in", "quiet", () => { string t = text_.value?.Trim(); if (string.IsNullOrEmpty(t)) t = GUIUtility.systemCopyBuffer?.Trim(); string why = string.IsNullOrEmpty(t) ? "There is nothing to bring in yet. Paste the text first." : Main.Import(t); if (why != null) said.text = why; }, null, 16)); r.style.flexWrap = Wrap.Wrap; foreach (var c in r.Children()) c.Gap(0, 0, 10, 10); body.Add(r); body.Add(text_); body.Add(said);
            body.Add(Ink.T("Start again", 23, "d", Ink.Hc ? Color.black : Ink.Red).Gap(0, 22, 0, 2)); Note("A new sea, and nothing in it. The islands you have made will be gone. Hold the button if you are sure."); var h = new HoldBtn("Hold to start again", () => { u.Hud.Forget(); PlayerPrefs.DeleteKey("ui.seas"); u.Close(); Main.Reset(); }); h.style.alignSelf = Align.FlexStart; body.Add(h);
        }
    }
}
