// The score. One eight-bar tune, five places, one key family (D major and its neighbours G, A and B minor).
// The tune: a hop up a fifth, an answer below, a climb, a rest; the same hop reaching the octave, a tumble down, and home.
using System;
using System.Collections.Generic;

sealed class Piece
{
    public string Name; public float Bpm, Swing = .5f; public int Bars, Tonic = 62; public bool Minor; public (string n, float lufs, Verb room, float wet, Action<Pen> play)[] Stems; public bool Loops = true; public float Tail = 4;
    public float Len => Bars * 4 * 60f / Bpm;
}

/// <summary>Writes notes for one stem of one piece.</summary>
sealed class Pen
{
    public Piece P; public Stem S; public Rng G; public int Tonic; public bool Minor;
    public static readonly (float n, float b)[] Tune = { (0, .5f), (2, .5f), (7, 2), (4, 1), (2, .5f), (4, .5f), (0, 2), (-3, 1), (0, .5f), (2, .5f), (4, 1.5f), (7, .5f), (9, 1), (7, 3), (-99, 1), (0, .5f), (2, .5f), (7, 2), (12, 1), (9, 1.5f), (7, .5f), (4, 1), (0, 1), (2, 1), (4, .5f), (5, .5f), (2, 1), (-5, 1), (0, 3), (-99, 1) };
    static readonly Dictionary<string, int[]> Ch = new() { ["1"] = new[] { 0, 4, 7 }, ["1+"] = new[] { 0, 4, 7, 14 }, ["1/3"] = new[] { 4, 0, 7 }, ["2"] = new[] { 2, 5, 9 }, ["2+"] = new[] { 2, 5, 9, 12 }, ["4"] = new[] { 5, 9, 12 }, ["4+"] = new[] { 5, 9, 12, 7 }, ["5"] = new[] { 7, 11, 14 }, ["5s"] = new[] { 7, 12, 14 }, ["6"] = new[] { 9, 12, 16 }, ["6+"] = new[] { 9, 12, 16, 7 }, ["1m"] = new[] { 0, 3, 7 }, ["1m+"] = new[] { 0, 3, 7, 14 }, ["3b"] = new[] { 3, 7, 10 }, ["4m"] = new[] { 5, 8, 12 }, ["5m"] = new[] { 7, 10, 14 }, ["6b"] = new[] { 8, 12, 15 }, ["7b"] = new[] { 10, 14, 17 } };
    public float T(float bar, float beat = 0) { float b = beat, w = MathF.Floor(b), f = b - w, s = P.Swing; f = f < .5f ? f * 2 * s : s + (f - .5f) * 2 * (1 - s); return (bar * 4 + w + f) * 60 / P.Bpm; }
    public float Beat => 60 / P.Bpm;
    float Hum(float ms = 7) => G.R(-ms, ms) / 1000 + .012f;
    public float Deg(float n) => Tonic + (Minor ? n == 4 ? 3 : n == 9 ? 8 : n == 11 ? 10 : n == -3 ? -4 : n == -1 ? -2 : n == 16 ? 15 : n : n);
    public delegate float[] Voice(Rng r, float midi, float v);
    public void Note(Voice v, float midi, float t, float vel, float gain, float pan, float send, float ms = 7) { t += Hum(ms); if (t < 0) t = 0; S.Put(v(G, midi, D.Clamp(vel * G.R(.88f, 1.08f), .05f, 1)), t, gain, pan, send); }
    /// <summary>The tune, bars `from` to `to`, on any instrument. `sung` instruments get the note length.</summary>
    public void Theme(float bar0, int from, int to, Voice v, int oct, float vel, float gain, float pan, float send, float stretch = 1, int harmony = 0, Func<float, Voice> sung = null)
    {
        float b = 0; foreach (var (n, len) in Tune) { float bar = MathF.Floor(b / 4), be = b - bar * 4; if (bar >= from && bar < to && n > -90) { float at = (b - from * 4) * stretch, bb = MathF.Floor(at / 4); float t = T(bar0 + bb, at - bb * 4), acc = be == 0 ? 1 : be == 1 ? .95f : .8f; float m = Deg(harmony == 0 ? n : Third(n, harmony)) + oct * 12; Note(sung != null ? sung(len * stretch * Beat) : v, m, t, vel * acc, gain, pan, send); } b += len; }
    }
    /// <summary>The scale note a third or a sixth away, so harmony stays inside the key.</summary>
    static float Third(float n, int steps) { int[] sc = { 0, 2, 4, 5, 7, 9, 11 }; int o = (int)MathF.Floor(n / 12), k = Array.IndexOf(sc, (int)(n - o * 12)); if (k < 0) return n; k += steps; while (k < 0) { k += 7; o--; } while (k > 6) { k -= 7; o++; } return sc[k] + o * 12; }
    public int[] Chord(string c) => Ch[c];
    public float BassOf(string c, float low = 38) { float m = Tonic + Ch[c][0]; while (m >= low + 12) m -= 12; while (m < low) m += 12; return m; }
    public List<float> Voicing(string c, float low, int max = 4) { var l = new List<float>(); foreach (var n in Ch[c]) { float m = Tonic + n; while (m >= low + 12) m -= 12; while (m < low) m += 12; if (!l.Contains(m) && l.Count < max) l.Add(m); } l.Sort(); return l; }
    /// <summary>Choir chords. "|" splits a bar in two.</summary>
    public void Pads(float bar0, string prog, float barsEach, float low, float vowel, float gain, float att = 1.4f, float send = .8f, int voices = 5) { float b = bar0; foreach (var c in prog.Split(' ')) { var two = c.Split('|'); float each = barsEach / two.Length; foreach (var x in two) { foreach (var m in Voicing(x, low)) Inst.Choir(S, m, T(b), each * 4 * Beat, gain, vowel, MathF.Min(att, each * 2 * Beat), 1.8f, voices, send); b += each; } } }
    public void BassLine(float bar0, string prog, float barsEach, string pat, float gain, float low = 38) { float b = bar0; foreach (var c in prog.Split(' ')) { var two = c.Split('|'); float each = barsEach / two.Length; foreach (var x in two) { float root = BassOf(x, low), fifth = root + 7 > low + 13 ? root - 5 : root + 7; int steps = (int)(each * 8); for (int i = 0; i < steps; i++) { char q = pat[i % pat.Length]; if (q == '.') continue; float m = q == '5' ? fifth : q == '8' ? root + 12 : root; int hold = 1; while (i + hold < steps && pat[(i + hold) % pat.Length] == '.') hold++; Note((r, mm, v) => Inst.Bass(r, mm, v, MathF.Min(3.5f, hold * .5f * Beat * .92f)), m, T(b + MathF.Floor(i / 8f), i % 8 * .5f), q == 'o' ? .45f : .75f, gain, 0, .08f, 4); } b += each; } } }
    /// <summary>Broken chords: digits are chord notes from low up, "." is silence; eight steps to a bar (sixteen with fine).</summary>
    public void Arp(float bar0, string prog, float barsEach, string pat, Voice v, float low, float vel, float gain, float pan, float send, bool fine = false, float keep = 1) { float b = bar0; int per = fine ? 16 : 8; foreach (var c in prog.Split(' ')) { var two = c.Split('|'); float each = barsEach / two.Length; foreach (var x in two) { var l = Voicing(x, low); int k = l.Count; int steps = (int)(each * per); for (int i = 0; i < steps; i++) { char q = pat[(int)(i + (b - bar0) * per) % pat.Length]; if (q == '.' || !G.P(keep)) continue; int d = q - '0'; float m = l[d % k] + 12 * (d / k); Note(v, m, T(b + MathF.Floor(i / (float)per), i % per * (4f / per)), vel * (i % (per / 2) == 0 ? 1 : .75f), gain, pan + G.R(-.12f, .12f), send); } b += each; } } }
    /// <summary>A drum part: x loud, o soft, "." rest, sixteen steps a bar. Soft strokes come and go, so that no two bars are the same.</summary>
    public void Beat16(float bar0, int bars, string pat, Func<float, float[]> hit, float gain, float pan, float send, float keep = .85f) { for (int b = 0; b < bars; b++) for (int i = 0; i < 16; i++) { char q = pat[(b * 16 + i) % pat.Length]; if (q == '.' || q == 'o' && !G.P(keep)) continue; S.Put(hit((q == 'x' ? .85f : .42f) * G.R(.85f, 1.1f)), MathF.Max(0, T(bar0 + b, i * .25f) + Hum(5)), gain, pan + G.R(-.05f, .05f), send); } }
    /// <summary>Uke strum: d down, u up, "." rest, eight steps a bar.</summary>
    public void Strum(float bar0, string prog, string pat, float low, float gain, float pan, float send, float sustain = .7f) { float b = bar0; foreach (var c in prog.Split(' ')) { var two = c.Split('|'); for (int h = 0; h < two.Length; h++) { var l = Voicing(two[h], low); if (l.Count == 3) l.Add(l[0] + 12); int a = h * 8 / two.Length, z = (h + 1) * 8 / two.Length; for (int i = a; i < z; i++) { char q = pat[(int)((b - bar0) * 8 + i) % pat.Length]; if (q == '.') continue; float t = T(b, i * .5f) + Hum(4); for (int s = 0; s < l.Count; s++) { int k = q == 'd' || q == 'D' ? s : l.Count - 1 - s; if (q == 'u' && s == l.Count - 1) continue; float v = (q == 'D' ? .7f : q == 'd' ? .5f : .36f) * G.R(.85f, 1.1f); S.Put(Inst.Uke(G, l[k], v, sustain), t + s * .013f, gain, pan + (k - 1.5f) * .08f, send); } } } b += 1; } }
    /// <summary>Loose drops of a pentatonic scale, with rests: the small lights and birds of the music.</summary>
    public void Drops(float bar0, int bars, Voice v, float low, float perBar, float vel, float gain, float send) { int[] pent = { 0, 2, 4, 7, 9, 12, 14, 16 }; int last = 3; for (int b = 0; b < bars; b++) { if (!G.P(perBar)) continue; int n = 1 + G.I(4), at = G.I(5); for (int i = 0; i < n; i++) { last = Math.Clamp(last + G.I(5) - 2, 0, 7); Note(v, Deg(pent[last]) - Tonic + low, T(bar0 + b, (at + i * (G.P(.3f) ? 2 : 1)) * .5f), vel * (1 - i * .12f), gain, G.R(-.7f, .7f), send); } } }
    public void Swell(float bar, float beats, string c, float low, float v, float gain, float bright = 1) { var l = Voicing(c, low, 3); for (int i = 0; i < l.Count; i++) S.Put(Inst.Brass(G, l[i], v, beats * Beat, beats * Beat * .55f, bright), T(bar), gain, (i - 1) * .35f, .5f); }
}

static class Score
{
    const string A = "1 4 6 5 1 4 2|5 1", B = "4+ 1/3 2+ 6 4+ 1/3 2 5s", C = "4 5 6 6+ 4 5s 1+ 1+", Am = "1m 6b 1m 5m 1m 6b 4m|5m 1m", Bm = "6b 7b 1m+ 1m 6b 7b 3b 5m";
    static Verb Room() => new(1.6f, 1, 5200, 14); static Verb Hall() => new(3.2f, 1.35f, 4200, 28); static Verb Sea() => new(6.5f, 1.9f, 2800, 45);
    static Pen.Voice Fl(float len) => (r, m, v) => Inst.Flute(r, m, v, len * .92f);
    static Pen.Voice BellV(float t) => (r, m, v) => Inst.Bell(r, m, v, t);
    static Pen.Voice Uk(float s) => (r, m, v) => Inst.Uke(r, m, v, s);

    public static List<Piece> All() => new()
    {
        new Piece { Name = "title", Bpm = 72, Bars = 20, Stems = new (string, float, Verb, float, Action<Pen>)[] {
            ("base", -25.5f, Hall(), .55f, p => { p.Pads(0, "1+ 1+ 4+ 6 5s", 2, 57, .7f, .5f, 2.2f); p.Pads(10, "4+ 1 4+ 2|5s 1", 2, 57, .8f, .5f, 2.2f); p.BassLine(0, "1 1 4 6 5 4 1 4 2|5 1", 2, "1...............", .5f, 38); }),
            ("melody", -24, Hall(), .5f, p => { p.Theme(2, 0, 8, Inst.Kalimba, 0, .5f, .7f, -.05f, .6f); p.Theme(12, 0, 4, Inst.Kalimba, 1, .32f, .5f, .1f, .8f); p.Theme(18, 6, 8, Inst.Kalimba, 0, .45f, .65f, -.05f, .7f); }),
            ("sparkle", -30, Sea(), .5f, p => { p.Drops(0, 20, BellV(3.5f), 74, .55f, .35f, .4f, .9f); p.Drops(4, 14, Uk(1.2f), 62, .3f, .4f, .5f, .6f); }) } },

        new Piece { Name = "act1", Bpm = 84, Bars = 24, Stems = new (string, float, Verb, float, Action<Pen>)[] {
            ("base", -26.5f, Hall(), .5f, p => { p.Pads(0, A, 1, 57, .8f, .5f, 1.1f); p.Pads(8, B, 1, 57, .95f, .5f, 1.1f); p.Pads(16, A, 1, 57, .8f, .5f, 1.1f); p.BassLine(0, A + " " + B + " " + A, 1, "1.....5.", .55f, 38); }),
            ("rhythm", -28, Room(), .45f, p => { p.Beat16(0, 24, "x.......x.......x.....o.x.......", v => Inst.Hand(p.G, v, 88), .7f, -.05f, .25f); p.Beat16(0, 24, "..o...x...o...x.", v => Inst.Shaker(p.G, v), 1.5f, .35f, .2f); p.Beat16(0, 24, "....o.........o.....x.....o.....", v => Inst.Bamboo(p.G, p.G.P(.5f) ? 74 : 69, v), .75f, -.4f, .5f, .7f); p.Beat16(8, 8, "............o.o.", v => Inst.Bamboo(p.G, 81, v), .55f, .5f, .6f, .7f); }),
            ("melody", -24, Hall(), .42f, p => { p.Theme(0, 0, 8, Inst.Kalimba, 0, .62f, .7f, 0, .5f); p.Theme(9, 0, 1, Inst.Kalimba, 1, .3f, .5f, .3f, .9f); p.Theme(13, 1, 2, Inst.Kalimba, 1, .3f, .5f, -.3f, .9f); p.Theme(16, 0, 8, Inst.Kalimba, 0, .6f, .65f, -.1f, .5f); p.Theme(20, 4, 8, Inst.Marimba, -1, .4f, .5f, .2f, .5f, 1, 2); }),
            ("sparkle", -30, Hall(), .5f, p => { p.Arp(0, A, 1, "0.2.3.1...3.2...", Uk(1.3f), 62, .34f, .6f, .35f, .4f, false, .85f); p.Theme(11, 2, 4, null, 1, .3f, .4f, -.35f, .8f, 1, 0, Fl); p.Drops(8, 8, BellV(3), 86, .5f, .3f, .35f, .9f); p.Arp(16, A, 1, "0...3.1.....2...", Uk(1.3f), 62, .34f, .6f, .35f, .4f, false, .85f); p.Drops(16, 8, Inst.Kalimba, 86, .45f, .3f, .35f, .8f); }) } },

        new Piece { Name = "act2", Bpm = 104, Bars = 32, Tonic = 67, Stems = new (string, float, Verb, float, Action<Pen>)[] {
            ("base", -26.5f, Room(), .45f, p => { string all = A + " " + B + " " + A + " " + C; p.Strum(0, A, "d...d.u...u.d.u.", 62, .55f, -.2f, .3f); p.Strum(8, B, "d.....u.d.......", 62, .5f, -.2f, .4f, 1.1f); p.Strum(16, A, "D..ud.u...ud.u..", 62, .55f, -.2f, .3f); p.Strum(24, C, "d.......d...u...", 62, .5f, -.2f, .4f, 1.2f); p.BassLine(0, all, 1, "1..5..1.", .6f, 40); p.Pads(8, B, 1, 59, .9f, .32f, .9f); p.Pads(24, C, 1, 59, 1.05f, .36f, .9f); }),
            ("rhythm", -27.5f, Room(), .4f, p => { p.Beat16(0, 32, "x.....o.x.....o.x.....o.x...o.o.", v => Inst.Hand(p.G, v, 96), .7f, -.1f, .2f); p.Beat16(0, 32, "....x.......x..o", v => Inst.Hand(p.G, v, 96, true), .65f, .12f, .3f); p.Beat16(0, 32, "o.x.o.x.o.x.o.x.", v => Inst.Shaker(p.G, v, .07f), 1.3f, .4f, .15f, .9f); p.Beat16(0, 32, "x..o..x...x.o...", v => Inst.Block(p.G, p.G.P(.6f) ? 79 : 84, v), .36f, -.45f, .4f, .8f); for (int b = 7; b < 32; b += 8) p.Beat16(b, 1, "........x.xoxooo", v => Inst.Bamboo(p.G, 67 + p.G.I(4) * 3, v), .4f, .2f, .4f, 1); }),
            ("melody", -23.5f, Room(), .45f, p => { p.Theme(0, 0, 8, Inst.Marimba, 0, .7f, .7f, 0, .35f); p.Theme(10, 0, 2, Inst.Marimba, 0, .4f, .5f, .25f, .7f); p.Theme(16, 0, 8, Inst.Marimba, 0, .68f, .65f, -.06f, .35f); p.Theme(16, 0, 8, Inst.Marimba, 0, .42f, .5f, .14f, .35f, 1, -2); p.Theme(28, 6, 8, Inst.Marimba, 0, .4f, .5f, 0, .6f); }),
            ("sparkle", -29, Hall(), .42f, p => { p.Arp(0, A, 1, "..3.4.5...4.3...", Inst.Kalimba, 67, .32f, .5f, .4f, .5f, false, .8f); p.Theme(12, 4, 6, null, 0, .4f, .45f, -.35f, .7f, 1, 0, Fl); p.Drops(8, 8, Inst.Kalimba, 79, .5f, .3f, .4f, .7f); p.Arp(16, A, 1, "0.1.3.2.4...3...", Inst.Kalimba, 67, .32f, .5f, .4f, .5f, false, .8f); p.Theme(24, 0, 4, null, 0, .38f, .45f, -.3f, .7f, 1, 0, Fl); }) } },

        new Piece { Name = "act3", Bpm = 92, Bars = 24, Tonic = 69, Swing = .64f, Stems = new (string, float, Verb, float, Action<Pen>)[] {
            ("base", -26.5f, Hall(), .4f, p => { string all = A + " " + C + " " + A; p.Arp(0, all, 1, "0.2.1.2.0.2.3.2.", Inst.Marimba, 50, .42f, .6f, -.25f, .35f, false, .93f); p.BassLine(0, all, 1, "1..1..5.", .55f, 40); p.Pads(0, A, 1, 57, .8f, .34f, .9f); p.Pads(8, C, 1, 57, 1.15f, .42f, .9f); p.Pads(16, A, 1, 57, .8f, .34f, .9f); }),
            ("rhythm", -28, Room(), .4f, p => { p.Beat16(0, 24, "x...o.x...x.o...", v => Inst.Hand(p.G, v, 84), .7f, 0, .25f); p.Beat16(0, 24, "......o.....x.o.", v => Inst.Hand(p.G, v, 104, true), .65f, .3f, .3f); p.Beat16(0, 24, "o.o.x.o.o.o.x.o.", v => Inst.Shaker(p.G, v, .08f), 1.3f, -.4f, .2f, .85f); p.Beat16(0, 24, "................x...............", v => Inst.Seeds(p.G, v, .8f), .8f, .5f, .5f); p.Beat16(0, 24, "..x...o.....o...", v => Inst.Bamboo(p.G, p.G.P(.5f) ? 76 : 71, v), .7f, .45f, .45f, .7f); }),
            ("melody", -24, Hall(), .4f, p => { p.Theme(0, 0, 8, Inst.Pan, 0, .55f, .65f, .05f, .45f); p.Theme(12, 2, 4, Inst.Pan, 0, .35f, .5f, -.2f, .8f); p.Theme(16, 0, 8, Inst.Pan, 0, .55f, .6f, .1f, .45f); p.Theme(16, 0, 8, null, 0, .4f, .4f, -.25f, .6f, 1, -2, Fl); }),
            ("sparkle", -29.5f, Hall(), .45f, p => { p.Arp(0, A, 1, "0.1.2.3.2.1.....", Uk(1.1f), 57, .36f, .6f, .4f, .4f, false, .85f); p.Drops(8, 8, BellV(3), 81, .6f, .3f, .4f, .9f); p.Theme(8, 0, 2, null, 0, .35f, .45f, -.3f, .8f, 1, 0, Fl); p.Arp(16, A, 1, "..3.4.3.....2.1.", Uk(1.1f), 57, .36f, .6f, .4f, .4f, false, .85f); }) } },

        new Piece { Name = "act4", Bpm = 88, Bars = 24, Tonic = 59, Minor = true, Stems = new (string, float, Verb, float, Action<Pen>)[] {
            ("base", -26.5f, Hall(), .5f, p => { p.Pads(0, Am, 1, 54, .45f, .5f, 1); p.Pads(8, Bm, 1, 54, .8f, .5f, 1); p.BassLine(0, Am + " " + Bm, 1, "1.o.1.5.", .5f, 35); foreach (int b in new[] { 3, 7, 9, 13, 15 }) p.Swell(b, 4, b == 9 || b == 13 ? "7b" : b == 7 ? "1m" : "5m", 47, .5f, .4f, .8f); p.Tonic = 62; p.Minor = false; p.Pads(16, A, 1, 57, .9f, .5f, 1); p.BassLine(16, A, 1, "1.o.1.5.", .5f, 35); p.Swell(19, 4, "5", 50, .55f, .4f, .8f); p.Swell(22, 4, "2", 50, .5f, .35f, .8f); }),
            ("rhythm", -27, Hall(), .35f, p => { p.Beat16(0, 24, "x.....x...o.....x.....x...o.o.o.", v => Inst.Tom(p.G, 62, v), .42f, -.12f, .35f); p.Beat16(0, 24, "....o.......o...", v => Inst.Tom(p.G, 116, v), .4f, .3f, .4f); p.Beat16(0, 24, "..o...o.x.....o.", v => Inst.Bamboo(p.G, p.G.P(.5f) ? 66 : 71, v), .6f, -.45f, .45f, .75f); p.Beat16(0, 24, "o.o.o.o.o.o.o.o.", v => Inst.Shaker(p.G, v, .06f), 1.2f, .4f, .2f, .8f); p.Beat16(0, 24, "........x.......", v => Inst.Hand(p.G, v, 110, true), .8f, .05f, .5f); p.Beat16(7, 1, "........o.o.xoxx", v => Inst.Tom(p.G, 78, v), .5f, .2f, .4f, 1); p.Beat16(15, 1, "....o.o.xoxoxxxx", v => Inst.Tom(p.G, 78, v), .5f, -.2f, .4f, 1); }),
            ("melody", -24, Hall(), .45f, p => { p.Theme(0, 0, 8, null, 0, .62f, .6f, .05f, .5f, 1, 0, Fl); p.Theme(10, 0, 1, null, 1, .4f, .45f, -.25f, .8f, 1, 0, Fl); p.Theme(14, 1, 2, null, 1, .4f, .45f, .25f, .8f, 1, 0, Fl); p.Tonic = 62; p.Minor = false; p.Theme(16, 0, 8, null, 0, .6f, .55f, .05f, .5f, 1, 0, Fl); p.Theme(16, 0, 8, Inst.Marimba, 0, .5f, .5f, -.15f, .4f); }),
            ("sparkle", -30, Hall(), .5f, p => { p.Arp(0, Am, 1, "0.1.2.3.2.1.2.1.0.1.3.2...1.....", Inst.Kalimba, 71, .28f, .5f, .35f, .5f, true, .75f); p.Drops(8, 8, BellV(3), 83, .55f, .3f, .4f, .9f); p.Tonic = 62; p.Minor = false; p.Arp(16, A, 1, "0.1.2.3.2.1.2.1.0.1.3.2...1.....", Inst.Kalimba, 74, .28f, .5f, .35f, .5f, true, .75f); }) } },

        new Piece { Name = "act5", Bpm = 60, Bars = 20, Tonic = 62, Tail = 6, Stems = new (string, float, Verb, float, Action<Pen>)[] {
            ("base", -26.5f, Sea(), .5f, p => { p.Pads(0, "1+ 1 4+ 6 5s 4+ 1 4+ 2 1+", 2, 50, .15f, .55f, 3); p.Pads(0, "1 1 4 6 5 4 1 4 2 1", 2, 38, 0, .4f, 3, .6f, 3); p.BassLine(0, "1 1 4 6 5 4 1 4 2 1", 2, "1.......o.......", .5f, 33); }),
            ("rhythm", -30, Sea(), .4f, p => { p.Beat16(0, 20, "x..o............................", v => Inst.Tom(p.G, 46, v), .7f, 0, .5f); p.Beat16(0, 20, "....................o.....o.....", v => Inst.Marimba(p.G, 38 + (p.G.P(.4f) ? 7 : 0), v), .5f, -.35f, .7f, .8f); p.Beat16(0, 20, "............o...................", v => Inst.Marimba(p.G, 50, v), .4f, .35f, .8f, .8f); }),
            ("melody", -25, Sea(), .7f, p => { Sing(p, 2, 0, 4, -.15f); Sing(p, 12, 4, 8, .15f); }),
            ("sparkle", -29.5f, Sea(), .55f, p => { p.Drops(0, 20, BellV(5), 74, .8f, .36f, .5f, .9f); p.Theme(10, 0, 1, BellV(5), 1, .3f, .4f, .3f, .9f, 2); p.Drops(2, 18, BellV(4), 86, .4f, .22f, .35f, 1); }) } },

        new Piece { Name = "sleep", Bpm = 66, Bars = 20, Tail = 5, Stems = new (string, float, Verb, float, Action<Pen>)[] {
            ("base", -26.5f, Sea(), .5f, p => { p.Pads(0, "1+ 4+ 6+ 5s 1+ 4+ 2+ 5s 1+ 1+", 2, 57, 1.05f, .5f, 2.6f); p.BassLine(0, "1 4 6 5 1 4 2 5 1 1", 2, "1.......5.......", .45f, 38); }),
            ("melody", -25, Hall(), .5f, p => { p.Theme(0, 0, 8, Inst.Kalimba, 1, .4f, .6f, 0, .7f, 2); p.Theme(17, 7, 8, Inst.Kalimba, 0, .35f, .5f, 0, .7f); }),
            ("sparkle", -29, Hall(), .5f, p => { for (int k = 0; k < 4; k++) p.Arp(k * 4, k % 2 == 0 ? "1+ 4+" : "6+ 5s", 2, k < 1 ? "0...2...3...1..." : k < 2 ? "0.2.3.1.4.2.3..." : "01324354", Uk(1), 62, .28f + k * .03f, .5f, (k & 1) == 0 ? -.4f : .4f, .5f, k >= 2, .9f); p.Drops(0, 20, BellV(4), 86, .6f, .3f, .4f, 1); }) } },

        new Piece { Name = "credits", Bpm = 96, Bars = 40, Stems = new (string, float, Verb, float, Action<Pen>)[] { ("all", -20, Hall(), .42f, Credits) } },

        // Short pieces that mark a moment, all in D.
        new Piece { Name = "sting_goal", Bpm = 100, Bars = 2, Loops = false, Tail = 2.5f, Stems = new (string, float, Verb, float, Action<Pen>)[] { ("", -21, Room(), .5f, p => { float[] n = { 0, 2, 7, 12 }; for (int i = 0; i < 4; i++) { p.Note(Inst.Marimba, 62 + n[i], p.T(0, i * .5f), .7f, .7f, -.1f, .4f); p.Note(Inst.Kalimba, 74 + n[i], p.T(0, i * .5f), .5f, .4f, .2f, .6f); } p.Strum(0, "1", "....D...", 62, .5f, -.2f, .4f, 1.4f); p.Pads(.5f, "1+", 1, 62, 1.2f, .3f, .3f); }) } },
        new Piece { Name = "sting_act", Bpm = 76, Bars = 4, Loops = false, Tail = 4, Stems = new (string, float, Verb, float, Action<Pen>)[] { ("", -21, Hall(), .55f, p => { p.Pads(0, "1+ 4+ 5s 1+", 1, 57, 1.2f, .5f, 1); p.BassLine(0, "1 4 5 1", 1, "1.......", .6f, 38); p.Theme(0, 0, 2, Inst.Kalimba, 0, .6f, .7f, 0, .6f); p.Theme(2, 6, 8, Inst.Kalimba, 0, .6f, .7f, 0, .6f); p.Theme(0, 0, 2, BellV(4), 1, .3f, .35f, .2f, .9f); p.Swell(0, 7, "1", 50, .5f, .3f, .7f); }) } },
        new Piece { Name = "sting_break", Bpm = 80, Bars = 8, Loops = false, Tail = 5, Stems = new (string, float, Verb, float, Action<Pen>)[] { ("", -18, Hall(), .5f, p => { Grand(p, 0); p.Beat16(0, 1, "x...............", v => Inst.Tom(p.G, 46, 1), 1, 0, .6f); }) } },
        new Piece { Name = "sting_memory", Bpm = 66, Bars = 2, Loops = false, Tail = 5, Stems = new (string, float, Verb, float, Action<Pen>)[] { ("", -22, Sea(), .55f, p => { float[] n = { 0, 7, 12, 14, 19 }; for (int i = 0; i < 5; i++) p.Note(BellV(5), 74 + n[i], p.T(0, i * .5f), .4f, .5f, i * .3f - .6f, .9f); p.Pads(0, "4+ 1+", 1, 57, 1, .45f, 1.2f); }) } },
    };

    /// <summary>The tune as one long whale line, at half speed, sliding between the notes.</summary>
    static void Sing(Pen p, int bar, int from, int to, float pan) { var l = new List<(float, float, float)>(); float b = 0, t0 = p.T(bar); foreach (var (n, len) in Pen.Tune) { float q = MathF.Floor(b / 4); if (q >= from && q < to) l.Add(((b - from * 4) * 2 * p.Beat, n < -90 ? l[^1].Item2 - 5 : p.Deg(n) - 12, n < -90 ? 0 : len < 1 ? .5f : .8f)); b += len; } p.S.Put(Inst.Whale(p.G, l.ToArray(), (to - from) * 8 * p.Beat + 1.5f, .08f), t0 + .05f, .7f, pan, .8f); }

    static void Grand(Pen p, int b)
    {
        p.Pads(b, A, 1, 57, 1.9f, .6f, .35f, .7f, 6); foreach (var (c, i) in new[] { ("1", 0), ("4", 1), ("6", 2), ("5", 3), ("1", 4), ("4", 5), ("5s", 6), ("1", 7) }) p.Swell(b + i, 3.8f, c, 45, .7f, .42f, 1); p.BassLine(b, A, 1, "1..1..5.", .7f, 38); p.Theme(b, 0, 8, null, 0, .8f, .42f, 0, .5f, 1, 0, l => (r, m, v) => Inst.Brass(r, m, v, l * .9f, .09f, .9f)); p.Theme(b, 0, 8, Inst.Marimba, 1, .7f, .5f, .15f, .4f);
        for (int i = 0; i < 8; i++) { float bb = b + i; p.Beat16(bb, 1, "x.....x.x...o.o.", v => Inst.Tom(p.G, 58, v), .6f, -.1f, .35f); p.Beat16(bb, 1, "....x.......x.oo", v => Inst.Tom(p.G, 92, v), .45f, .25f, .4f); }
    }
    static void Credits(Pen p)
    {
        p.Pads(0, "1+ 4+ 1+", 2, 57, .7f, .3f, 1.6f); p.Pads(6, "6 5 1 4 2|5 1", 1, 57, .8f, .32f, 1); p.Theme(2, 0, 8, Inst.Kalimba, 0, .55f, .6f, 0, .5f); p.Strum(6, "1 4 2|5 1", "d...d.u...u.d.u.", 62, .3f, -.3f, .3f);
        p.Strum(10, "1 1", "D..ud.u...ud.u..", 62, .38f, -.3f, .3f); int b = 12; p.Strum(b, A, "D..ud.u...ud.u..", 62, .38f, -.3f, .3f); p.BassLine(10, "1 1 " + A, 1, "1..5..1.", .5f, 38); p.Theme(b, 0, 8, Inst.Marimba, 0, .7f, .62f, 0, .35f); p.Theme(b, 0, 8, Inst.Marimba, 0, .42f, .4f, .2f, .35f, 1, -2); p.Beat16(10, 10, "x.....o.x.....o.x.....o.x...o.o.", v => Inst.Hand(p.G, v, 96), .5f, -.1f, .2f); p.Beat16(10, 26, "o.x.o.x.o.x.o.x.", v => Inst.Shaker(p.G, v, .07f), .8f, .4f, .15f); p.Beat16(12, 8, "x..o..x...x.o...", v => Inst.Block(p.G, 79, v), .14f, -.45f, .4f);
        b = 20; p.Pads(b, C, 1, 57, 1.2f, .5f, .8f); p.BassLine(b, C, 1, "1.....5.", .5f, 38); p.Theme(b, 2, 4, null, 0, .5f, .45f, -.3f, .7f, 1, 0, Fl); p.Theme(b + 4, 4, 6, Inst.Pan, 0, .5f, .5f, .3f, .6f); p.Arp(b, C, 1, "0.1.2.3.2.1.....", Uk(1.1f), 62, .4f, .4f, .4f, .4f); p.S.Put(Inst.Whale(p.G, new (float, float, float)[] { (0, 50, .5f), (1.2f, 57, .8f), (3, 54, .6f), (4.5f, 50, .3f), (5.4f, 50, 0) }, 6.4f, .1f), p.T(b + 2), .3f, .1f, .9f); p.Beat16(b, 8, "x.......x.......", v => Inst.Tom(p.G, 58, v), .4f, 0, .4f); p.Beat16(b + 7, 1, "....o.o.xoxoxxxx", v => Inst.Tom(p.G, 78, v), .42f, .1f, .4f, 1); p.Swell(b + 6, 8, "5s", 45, .7f, .35f, 1);
        Grand(p, 28); p.Strum(28, A, "D..ud.u...ud.u..", 62, .3f, -.35f, .3f); p.Pads(36, "1+ 1+", 2, 57, .6f, .32f, 1); p.Theme(37, 0, 1, Inst.Kalimba, 0, .45f, .55f, 0, .6f); p.Note(Inst.Kalimba, 74, p.T(38, 2), .35f, .5f, .1f, .8f);
    }
}
