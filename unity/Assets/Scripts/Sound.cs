// Everything you hear. Three layers: music in synchronised stems that come in as the island grows, beds (sea, wind, lava, pressure) that follow the state of the world,
// and single shots that answer events, placed left and right by where they are on the screen.
// Other parts may call Sound.I.Play(id, where or null, volume, pitch); most sounds need no call, they listen to the game's events. All files come from audio/make.sh.
// Web: Unity has no filters or stereo pan there and its codec pads the ends of a file. So: brightness is a second bed laid over the first, pan is a direction in front of the camera,
// and nothing relies on a gapless loop: beds overlap themselves, and a stem's next pass is started on the audio clock while the last one rings out.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Scripting;

namespace NLS
{
    [Preserve]
    public sealed class Sound : MonoBehaviour, IView
    {
        public static Sound I;
        public static bool Mute;                                        // captures and tests
        /// <summary>What plays now, for tests: song, pass, stems with their levels.</summary>
        public string Now => deck.song == null ? "silence" : $"{deck.song.Id} pass {deck.pass} [{string.Join(" ", Array.ConvertAll(deck.stems, s => s.name + ":" + s.vol.ToString("0.00")))}] dsp {AudioSettings.dspTime:0.00}";

        // ---------------------------------------------------------------- single shots
        sealed class Set { public string id; public AudioClip[] c; public int last = -1; public float ready, heat, heatAt; public Rule r; }
        struct Rule { public float vol, gap, jit; public int pri; public bool ui; }
        sealed class Shot { public AudioSource a; public int pri; public float until, vol; public bool ui, music; }
        readonly Dictionary<string, Set> sets = new(); readonly List<Shot> pool = new(); readonly List<(float at, string id, Vector3? p, float vol, float pitch)> later = new(); readonly System.Random rng = new(5); Transform ear;

        static readonly Dictionary<string, string> Alias = new() { ["ui_tap"] = "tap", ["ui_back"] = "tap", ["ui_open"] = "paper", ["ui_close"] = "paper", ["ui_move"] = "hover", ["ui_glint"] = "glint", ["ui_card"] = "card", ["ui_stamp"] = "stamp", ["ui_no"] = "nope", ["click"] = "tap", ["whistle"] = "bomb_whistle", ["thud"] = "bomb_thud", ["erupt"] = "erupt_m", ["lightning"] = "bolt", ["fireworks"] = "firework", ["canoe"] = "paddle", ["ferry"] = "horn", ["pop"] = "buy" };
        // volume, shortest time between two, pitch spread, priority (higher wins a voice), belongs to the hand and not to the world
        static Rule R(float vol, float gap, float jit = .05f, int pri = 3, bool ui = false) => new() { vol = vol, gap = gap, jit = jit, pri = pri, ui = ui };
        static readonly Dictionary<string, Rule> Rules = new()
        {
            ["tick"] = R(.55f, .075f, 0, 2), ["steam"] = R(.5f, .16f, .12f, 2), ["burn"] = R(.5f, .3f, .1f, 2), ["crust"] = R(.4f, .5f, .15f, 1), ["splash"] = R(.6f, .12f, .1f, 2), ["splash_big"] = R(.8f, .6f, .06f, 5), ["bubble"] = R(.5f, .2f, .12f, 1), ["grow"] = R(.5f, .5f, .02f, 1),
            ["erupt_s"] = R(.9f, .16f, .07f, 7), ["erupt_m"] = R(.95f, .2f, .06f, 8), ["erupt_l"] = R(1, .3f, .05f, 9), ["erupt_h"] = R(1, .5f, .04f, 10), ["debris"] = R(.6f, .3f, .1f, 3), ["press"] = R(.6f, .3f, .05f, 5), ["full"] = R(.55f, .8f, 0, 6), ["justright"] = R(.75f, .3f, 0, 9), ["firstrock"] = R(1, 2, 0, 10),
            ["bomb_whistle"] = R(.45f, .22f, .1f, 3), ["bomb_thud"] = R(.8f, .09f, .1f, 5), ["geyser"] = R(.8f, .8f, .06f, 5), ["thunder"] = R(.85f, .7f, .08f, 6), ["bolt"] = R(.8f, .4f, .08f, 7), ["ash"] = R(.6f, 1, .08f, 2), ["rainbow"] = R(.6f, 5, 0, 5), ["firework"] = R(.7f, .15f, .08f, 4),
            ["gull"] = R(.4f, 2.2f, .06f, 1), ["bird"] = R(.4f, .9f, .08f, 1), ["parrot"] = R(.35f, 3, .08f, 1), ["goat"] = R(.4f, 4, .06f, 1), ["whale"] = R(.6f, 9, .05f, 2), ["turtle"] = R(.4f, 6, .06f, 1), ["paddle"] = R(.4f, .7f, .08f, 1), ["hammer"] = R(.4f, .14f, .05f, 1), ["hello"] = R(.4f, 1.5f, .06f, 1), ["luggage"] = R(.55f, .5f, .08f, 3),
            ["cheer"] = R(.6f, 2.5f, .04f, 4), ["ooh"] = R(.55f, 3, .04f, 4), ["horn"] = R(.5f, 14, .02f, 3), ["bell"] = R(.45f, 3, 0, 3), ["offer"] = R(.42f, .13f, 0, 2), ["offer_big"] = R(.6f, .7f, 0, 5), ["feature"] = R(.8f, 1, 0, 7),
            ["buy"] = R(.9f, .08f, .02f, 9, true), ["nope"] = R(.6f, .15f, .04f, 6, true), ["tap"] = R(.6f, .04f, .04f, 6, true), ["hover"] = R(.5f, .06f, .05f, 1, true), ["glint"] = R(.5f, .5f, .02f, 3, true), ["paper"] = R(.6f, .08f, .06f, 5, true), ["card"] = R(.8f, .4f, 0, 7, true), ["stamp"] = R(.8f, .12f, .04f, 7, true), ["pen"] = R(.5f, 1.5f, .05f, 3, true), ["request"] = R(.7f, 1, 0, 6, true), ["request_done"] = R(.8f, .6f, 0, 8, true), ["inside_open"] = R(.8f, .4f, .02f, 7, true), ["inside_close"] = R(.7f, .4f, .02f, 7, true),
            ["sleep"] = R(.9f, 5, 0, 10, true), ["dawn"] = R(.5f, 20, 0, 4, true), ["biolum"] = R(.5f, .35f, 0, 2), ["elder"] = R(1, 1.2f, .03f, 10), ["breakthrough"] = R(1, 8, 0, 11, true), ["hiccup"] = R(.95f, .5f, .02f, 10), ["little_glow"] = R(.6f, 1.2f, .02f, 8), ["float"] = R(.6f, .4f, .08f, 3),
            ["sting_goal"] = R(.8f, 3, 0, 10, true), ["sting_act"] = R(.9f, 6, 0, 11, true), ["sting_memory"] = R(.8f, 3, 0, 11, true), ["sting_break"] = R(1, 20, 0, 12, true)
        };

        float Rnd(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        static float Semi(float n) => Mathf.Pow(2, n / 12);

        /// <summary>Plays one of the takes of `id`. at = world place, null for sounds that belong to the hand. Too many too soon are left out, and a sound that repeats grows quieter.</summary>
        public void Play(string id, Vector3? at = null, float vol = 1, float pitch = 1) => Fire(id, at, vol, pitch, -1);
        public void Later(float seconds, string id, Vector3? at = null, float vol = 1, float pitch = 1) { if (later.Count < 24) later.Add((Time.unscaledTime + seconds, id, at, vol, pitch)); }

        void Fire(string id, Vector3? at, float vol, float pitch, int take)
        {
            if (id == null || !awake || hushed || Mute) return; if (id == "ui_back") pitch *= .8f; else if (id == "ui_close") pitch *= .85f; if (Alias.TryGetValue(id, out var real)) id = real; if (!sets.TryGetValue(id, out var s)) return;
            float t = Time.unscaledTime; if (t < s.ready) return; s.ready = t + s.r.gap; s.heat = Mathf.Max(0, s.heat - (t - s.heatAt) * .8f); s.heatAt = t; float v = vol * s.r.vol / (1 + s.heat * .16f); s.heat = Mathf.Min(8, s.heat + 1);
            float pan = 0; if (at is Vector3 p) { Place(p, out pan, out float near); v *= near; } if (!s.r.ui) v *= world; if (v < .012f) return;
            Shot best = null; foreach (var x in pool) { if (t >= x.until && !x.a.isPlaying) { best = x; break; } if (x.pri < s.r.pri && (best == null || x.pri < best.pri || x.pri == best.pri && x.until < best.until)) best = x; } if (best == null) return;
            int n = s.c.Length, k = take >= 0 ? take % n : n == 1 ? 0 : rng.Next(n); if (take < 0 && n > 1 && k == s.last) k = (k + 1) % n; s.last = k; var c = s.c[k]; if (c.loadState == AudioDataLoadState.Unloaded) c.LoadAudioData(); if (c.loadState != AudioDataLoadState.Loaded) return;
            var a = best.a; a.Stop(); a.clip = c; a.pitch = pitch * (s.r.jit > 0 ? Rnd(1 - s.r.jit, 1 + s.r.jit) : 1); best.vol = Mathf.Min(1.4f, v); best.pri = s.r.pri; best.ui = s.r.ui; best.music = id.StartsWith("sting"); best.until = t + c.length / Mathf.Max(.1f, a.pitch) + .02f; a.volume = Level(best); Aim(a, at == null ? 0 : pan, at != null); a.Play();
        }
        float Level(Shot s) => Mathf.Clamp01(s.vol * (s.music ? music * 1.7f : sound * 1.35f));

        /// <summary>Where on the screen and how close. The camera is far off, so nearness is measured against its usual distance.</summary>
        void Place(Vector3 p, out float pan, out float near)
        {
            pan = 0; near = 1; if (!ear) return; var l = ear.InverseTransformPoint(p); float d = l.magnitude; pan = Mathf.Clamp(l.x / Mathf.Max(8, Mathf.Abs(l.z) + 6) * 1.1f, -1, 1); near = Mathf.Clamp(62 / Mathf.Max(20, d), .22f, 1.35f); if (l.z < -4) near *= .6f;
        }
        static void Aim(AudioSource a, float pan, bool placed) { a.spatialBlend = placed ? 1 : 0; a.transform.localPosition = new Vector3(pan * .85f, 0, 1); }
        AudioSource Make(string n, int pri) { var g = new GameObject(n); g.transform.SetParent(ear ? ear : transform, false); g.transform.localPosition = Vector3.forward; var a = g.AddComponent<AudioSource>(); a.playOnAwake = false; a.loop = false; a.dopplerLevel = 0; a.rolloffMode = AudioRolloffMode.Linear; a.minDistance = 50; a.maxDistance = 5000; a.spatialBlend = 0; a.priority = pri; a.reverbZoneMix = 0; a.bypassReverbZones = true; return a; }

        // ---------------------------------------------------------------- beds
        sealed class Bed
        {
            public AudioClip c; public AudioSource a, b; public float vol, goal, pitch = 1, pan, fall = 1.2f, rise = 2.5f; public bool placed; float len, ask;
            const float Lap = 1.5f;                                     // the files fade in and out over this long, at equal power
            public void Run(float dt, float gain, float random)
            {
                if (c == null) return; vol = Mathf.MoveTowards(vol, goal, dt * (goal > vol ? rise : fall) * Mathf.Max(.25f, Mathf.Abs(goal - vol) * 2)); float v = Mathf.Clamp01(vol * gain);
                if (v < .002f && goal <= .002f) { if (a.isPlaying) a.Stop(); if (b.isPlaying) b.Stop(); return; }
                if (c.loadState != AudioDataLoadState.Loaded) { if (c.loadState == AudioDataLoadState.Unloaded) c.LoadAudioData(); return; }
                if (len <= 0) { if ((ask -= dt) > 0) return; ask = .4f; len = c.length; if (len < 5) { len = 0; return; } }     // a browser says loaded before it has unpacked the sound
                if (!a.isPlaying && !b.isPlaying) { Begin(a); a.time = Mathf.Min(len - 3, random * (len - 4)); }
                else { if (b.isPlaying && !a.isPlaying) (a, b) = (b, a); if (!b.isPlaying && a.time > len - Lap) { Begin(b); (a, b) = (b, a); } }
                a.volume = b.volume = v; a.pitch = b.pitch = pitch; if (placed) { Aim(a, pan, true); Aim(b, pan, true); }
            }
            void Begin(AudioSource s) { s.clip = c; s.pitch = pitch; s.volume = 0; s.time = 0; s.Play(); }
            public void Stop() { if (a) a.Stop(); if (b) b.Stop(); vol = 0; }
        }
        readonly Dictionary<string, Bed> beds = new(); static readonly string[] BedNames = { "rumble_lo", "rumble_hi", "lava", "steamloop", "fire", "waves_near", "waves_far", "wind", "rain", "crickets", "crowd", "deep", "smoker" };
        void Want(string id, float vol, float pitch = 1, float pan = 0) { if (beds.TryGetValue(id, out var b)) { b.goal = vol; b.pitch = pitch; b.pan = pan; } }

        // ---------------------------------------------------------------- music
        sealed class Song { public string Id; public double Len; public string[] Stems; public float Key; public bool Rests; }
        static Song S(string id, int bars, double bpm, float key, bool rests, params string[] stems) => new() { Id = id, Len = bars * 240 / bpm, Key = key, Rests = rests, Stems = stems };
        // Bars and tempo must match audio/synth/Score.cs. Key: how far the pentatonic of the new-land ticks moves from D.
        static readonly Song[] Songs =
        {
            S("title", 20, 72, 0, false, "base", "melody", "sparkle"), S("act1", 24, 84, 0, true, "base", "rhythm", "melody", "sparkle"), S("act2", 32, 104, 5, true, "base", "rhythm", "melody", "sparkle"), S("act3", 24, 92, -5, true, "base", "rhythm", "melody", "sparkle"),
            S("act4", 24, 88, 0, true, "base", "rhythm", "melody", "sparkle"), S("act5", 20, 60, 0, true, "base", "rhythm", "melody", "sparkle"), S("sleep", 20, 66, 0, false, "base", "melody", "sparkle"), S("credits", 40, 96, 0, false, "all")
        };
        sealed class Stem { public string name; public ResourceRequest load; public AudioClip clip; public float again; public AudioSource a, b; public float vol, goal; public int first = -1; /* the pass it joined on */ public bool wanted;
#if UNITY_WEBGL && !UNITY_EDITOR
            public UnityEngine.Networking.UnityWebRequest web; public bool Drop() { if (web == null) return false; web.Dispose(); web = null; if (clip) Destroy(clip); return true; }
#else
            public bool Drop() => false;      // no web class outside the browser: naming it is enough for Unity to ask Android for the internet
#endif
        }
        sealed class Deck { public Song song; public Stem[] stems = Array.Empty<Stem>(); public double start = -1; public int pass, queued = -1; public float fade; public bool leaving; }
        Deck deck = new(), old = new(); float quiet, songWait;

        void Open(Song s)
        {
            Close(old); old = deck; old.leaving = true; deck = new Deck { song = s, fade = 0 }; songWait = old.song == null ? .1f : 1.6f; if (s == null) return;
            deck.stems = new Stem[s.Stems.Length]; for (int i = 0; i < deck.stems.Length; i++) deck.stems[i] = new Stem { name = s.Stems[i], a = Make("music " + s.Id + " " + s.Stems[i], 0), b = Make("music " + s.Id + " " + s.Stems[i] + " b", 0) };
        }
        void Close(Deck d) { foreach (var s in d.stems) { if (s.a) { s.a.Stop(); Destroy(s.a.gameObject); } if (s.b) { s.b.Stop(); Destroy(s.b.gameObject); } if (!s.Drop() && s.clip) Resources.UnloadAsset(s.clip); s.clip = null; } d.stems = Array.Empty<Stem>(); d.song = null; }
        static bool Ready(Stem s) => s.clip && s.clip.loadState == AudioDataLoadState.Loaded;
        void Fetch(Stem s, string song)
        {
            if (s.clip) { if (s.clip.loadState == AudioDataLoadState.Unloaded) s.clip.LoadAudioData(); return; }
#if UNITY_WEBGL && !UNITY_EDITOR
            // The songs are not part of the first download: each one comes when its act does (tools/build.sh puts them beside the game).
            if (s.web == null) { if (Time.unscaledTime < s.again) return; s.web = UnityEngine.Networking.UnityWebRequestMultimedia.GetAudioClip(Application.streamingAssetsPath + "/Music/" + song + "_" + s.name + ".mp3?v=" + Application.version, AudioType.MPEG); s.web.SendWebRequest(); return; }
            if (!s.web.isDone) return; if (s.web.result == UnityEngine.Networking.UnityWebRequest.Result.Success) { s.clip = UnityEngine.Networking.DownloadHandlerAudioClip.GetContent(s.web); if (s.clip) return; }
            s.web.Dispose(); s.web = null; s.again = Time.unscaledTime + 30; return;       // no line just now: the sea is enough, ask again later
#else
            if (s.load == null) s.load = Resources.LoadAsync<AudioClip>("Audio/Music/" + song + "_" + s.name); else if (s.load.isDone) { s.clip = s.load.asset as AudioClip; if (s.clip) s.clip.LoadAudioData(); }
#endif
        }

        // What a pass of the loop is made of. The tune is not there every time and now and then there is only the sea: that is what keeps three hours pleasant.
        static float Plan(string stem, int pass, bool rests, int first)
        {
            if (!rests || pass == first) return 1;
            return (pass % 6) switch { 1 => stem == "melody" ? 0 : 1, 3 => stem == "base" ? .9f : stem == "sparkle" ? 1 : 0, 4 => stem == "rhythm" ? 0 : 1, 5 => 0, _ => 1 };
        }

        void RunMusic(Game g, float dt)
        {
            var want = SongFor(g); if (want != deck.song) Open(want);
            if (old.song != null) { old.fade = Mathf.MoveTowards(old.fade, 0, dt / 3.5f); foreach (var s in old.stems) { float v = s.vol * old.fade * music * MusicLift; s.a.volume = s.b.volume = Mathf.Clamp01(v); } if (old.fade <= 0) Close(old); }
            var d = deck; if (d.song == null) return; if ((songWait -= dt) > 0) return; double now = AudioSettings.dspTime; bool all = true;
            foreach (var s in d.stems) { s.wanted = s.first >= 0 || Stage(g, s.name) > 0; if (s.wanted) { Fetch(s, d.song.Id); if (!Ready(s)) all = false; } }
            if (d.start < 0) { if (!all) return; d.start = now + .25; d.pass = 0; d.queued = 0; foreach (var s in d.stems) if (s.wanted) Queue(s, 0, d); }
            double at = (now - d.start) / d.song.Len; int pass = Math.Max(0, (int)Math.Floor(at));
            if (pass > d.queued) { d.start = now + .1 - pass * d.song.Len; d.queued = pass; foreach (var s in d.stems) if (s.wanted && Ready(s)) Queue(s, pass, d); }     // the clock ran on without us (hidden page, long stall): begin this pass again, together
            d.pass = pass;
            if (d.queued == pass && now > d.start + pass * d.song.Len + 8) { d.queued = pass + 1; foreach (var s in d.stems) if (s.wanted && Ready(s)) Queue(s, pass + 1, d); }
            // A stem that finished loading after the others were queued still joins the next pass in time.
            else if (d.queued == pass + 1 && d.start + d.queued * d.song.Len - now > .3) foreach (var s in d.stems) if (s.first < 0 && s.wanted && Ready(s)) Queue(s, d.queued, d);
            d.fade = Mathf.MoveTowards(d.fade, 1, dt / 2.5f); float soft = night;
            foreach (var s in d.stems)
            {
                float v = s.first < 0 || pass < s.first ? 0 : Stage(g, s.name) * Plan(s.name, pass, d.song.Rests, s.first); v *= s.name switch { "rhythm" => 1 - .65f * soft, "melody" => 1 - .3f * soft, "base" => 1 - .15f * soft, _ => 1 };
                s.goal = v; s.vol = Mathf.MoveTowards(s.vol, v, dt * (v > s.vol ? .8f : .3f)); s.a.volume = s.b.volume = Mathf.Clamp01(s.vol * d.fade * duck * music * MusicLift);
            }
        }
        const float MusicLift = 1.9f;                                   // the files are at -20 LUFS and the sliders fall off steeply
        static void Queue(Stem s, int pass, Deck d) { var a = (pass & 1) == 0 ? s.a : s.b; a.Stop(); a.clip = s.clip; a.timeSamples = 0; a.volume = 0; a.PlayScheduled(d.start + pass * d.song.Len); if (s.first < 0) { s.first = pass; s.vol = 0; } }
        static Song SongFor(Game g) => g.Phase switch { Phase.Title => Songs[0], Phase.Dormant or Phase.Choose => Songs[6], Phase.Ending => Songs[0], Phase.Credits => Songs[7], _ => Songs[Mathf.Clamp(g.Act, 1, 5)] };

        /// <summary>How much of a stem the island has earned: land brings the sparkle, life the rhythm, people the tune.</summary>
        static float Stage(Game g, string stem)
        {
            if (stem is "base" or "all" || g.Phase is not (Phase.Play or Phase.Free)) return 1; float a = g.Act;
            if (a == 5) return stem switch { "sparkle" => g.Depth < 3850 ? 1 : 0, "rhythm" => g.Depth < 3000 ? 1 : 0, _ => g.ElderAwake > .03f || g.Depth < 2400 ? 1 : 0 };
            return stem switch { "sparkle" => g.Area > 25 * a ? 1 : 0, "rhythm" => g.Green > .05f && g.Area > 60 || g.Area > 260 * a ? 1 : 0, _ => g.People > 0 || g.Area > 340 * a ? 1 : 0 };
        }

        // ---------------------------------------------------------------- the world in sound
        float music = .5f, sound = .5f, world = 1, night, duck = 1, duckTo = 1, duckFor, hold, steamE, fireE, cheerE, lookIn = 2, lifeIn = 4, landAt = -9, typical = 1; int landStep; bool awake, hushed, web; double lastDsp = -1; float dspStill;
        static readonly int[] Pent = { 0, 2, 4, 7, 9 };

        void Awake() { I = this; web = Application.platform == RuntimePlatform.WebGLPlayer; }
        public void Begin(Game g)
        {
            ear = Rig.Cam ? Rig.Cam.transform : transform; if (!FindAnyObjectByType<AudioListener>()) ear.gameObject.AddComponent<AudioListener>();
            var by = new SortedDictionary<string, List<AudioClip>>(StringComparer.Ordinal); foreach (var c in Resources.LoadAll<AudioClip>("Audio/Sfx")) Sort(by, c); foreach (var n in new[] { "sting_goal", "sting_act", "sting_memory", "sting_break" }) { var c = Resources.Load<AudioClip>("Audio/Music/" + n); if (c) Sort(by, c); }
            foreach (var n in BedNames) if (by.TryGetValue(n, out var l)) { beds[n] = new Bed { c = l[0], a = Make("bed " + n, 40), b = Make("bed " + n + " b", 40), placed = n is "lava" or "rumble_lo" or "rumble_hi" or "steamloop" or "fire" or "waves_near" or "waves_far" }; by.Remove(n); }
            if (beds.TryGetValue("rumble_lo", out var r)) { r.rise = 5; r.fall = 4; } if (beds.TryGetValue("rumble_hi", out r)) { r.rise = 5; r.fall = 5; }
            foreach (var (n, l) in by) sets[n] = new Set { id = n, c = l.ToArray(), r = Rules.TryGetValue(n, out var q) ? q : R(.6f, .1f) };
            for (int i = 0; i < 20; i++) pool.Add(new Shot { a = Make("shot " + i, 90) }); if (sets.Count == 0) Debug.Log("SOUND no clips found in Resources/Audio");
        }
        static void Sort(IDictionary<string, List<AudioClip>> by, AudioClip c) { string n = c.name; int u = n.LastIndexOf('_'); if (u > 0 && int.TryParse(n.Substring(u + 1), out _)) n = n.Substring(0, u); if (!by.TryGetValue(n, out var l)) by[n] = l = new List<AudioClip>(); l.Add(c); }

        public void Frame(Game g, float dt, float alpha)
        {
            // A browser keeps its audio clock still until the first touch. Nothing is started before it moves, so nothing piles up.
            double dsp = AudioSettings.dspTime; if (dsp != lastDsp) { dspStill = 0; lastDsp = dsp; } else dspStill += dt; awake = dsp > 0 && dspStill < .5f; if (!awake || hushed) return;
            float cut = Mute ? 0 : focus; music = Mathf.MoveTowards(music, Prefs.MusicGain * cut, dt * 2); sound = Mathf.MoveTowards(sound, Prefs.SoundGain * cut, dt * 3);
            bool inside = Rig.I && Rig.I.Taken; world = Mathf.MoveTowards(world, inside ? .3f : Main.Paused ? .35f : 1, dt * 1.6f); float day = g.Day; night = Mathf.MoveTowards(night, g.Act == 5 || g.Phase == Phase.Dormant ? 0 : day < .21f || day > .82f ? 1 : 0, dt * .25f);
            if (duckFor > 0) duckFor -= dt; else duckTo = 1; duck = Mathf.MoveTowards(duck, duckTo, dt * (duckTo < duck ? 3 : .35f));
            RunMusic(g, dt); RunBeds(g, dt); Creatures(g, dt);
            float t = Time.unscaledTime; for (int i = later.Count - 1; i >= 0; i--) if (t >= later[i].at) { var x = later[i]; later.RemoveAt(i); Play(x.id, x.p, x.vol, x.pitch); }
            foreach (var s in pool) if (t < s.until) s.a.volume = Level(s);
        }
        void Duck(float to, float seconds) { duckTo = duckFor > 0 ? Mathf.Min(duckTo, to) : to; duckFor = Mathf.Max(duckFor, seconds); }

        void RunBeds(Game g, float dt)
        {
            bool deep = Deep(g); float close = Rig.I ? Rig.I.Closeness : .4f, flow = 0, glow = 0, vp = 0; Vector3 v = Vector3.zero;
            for (int i = 0; i < g.Vents.Count; i++) { var e = g.Vents[i]; if (!e.Open) continue; if (e.Flow > flow || i == 0) v = new Vector3(e.X, e.Y, e.Z); flow = Mathf.Max(flow, e.Flow); glow = Mathf.Max(glow, e.Glow); }
            Place(v, out vp, out float near); near *= world; float p = g.Holding ? Mathf.Clamp(g.Pressure, .04f, g.Act == 5 ? 3 : 1.15f) : 0; if (p > 1.2f) p = 1.15f + (p - 1.15f) * .15f; hold = Mathf.MoveTowards(hold, p, dt * (p > hold ? 3 : 2.2f));
            float er = g.Erupting ? Mathf.Clamp01(.2f + g.EruptPower * .5f) : 0;
            // The rising pitch is the sound of the verb: low and dark at first, a brighter layer opens towards the top.
            Want("rumble_lo", hold > .01f ? (.3f + .7f * hold) * near : er * .55f * near, .82f + .42f * hold, vp * .5f); Want("rumble_hi", (hold * hold * .75f + er * .25f) * near, .8f + .5f * hold, vp * .5f);
            Want("lava", Mathf.Clamp01(flow * .06f + glow * .22f) * (.45f + .55f * close) * near * .9f, deep ? .8f : 1, vp);
            steamE = Mathf.Max(0, steamE - dt * (.15f + steamE * .35f)); fireE = Mathf.Max(0, fireE - dt * (.1f + fireE * .25f)); Want("steamloop", Mathf.Clamp01(steamE * .35f) * near, deep ? .6f : 1, stPan); Want("fire", Mathf.Clamp01(fireE * .4f) * near, 1, fiPan);
            float sea = deep ? 0 : g.Phase == Phase.Dormant ? .4f : 1, green = Mathf.Clamp01(g.Green * 1.6f), W = world;
            Want("waves_near", sea * (.2f + .5f * close) * W, 1, -.45f); Want("waves_far", sea * (.5f - .2f * close) * W, 1, .45f); Want("wind", sea * (.12f + .22f * (1 - close) + .3f * g.Rain + (g.Act == 4 ? .15f : 0)) * W); Want("rain", deep ? 0 : g.Rain * .75f * W);
            Want("crickets", sea * night * green * (.25f + .5f * close) * W * (1 - g.Rain)); cheerE = Mathf.MoveTowards(cheerE, 0, dt * .2f); Want("crowd", sea * Mathf.Clamp01(g.People / 45f) * (.12f + .5f * close + .35f * cheerE) * (1 - .5f * night) * W);
            Want("deep", deep ? (.45f + .4f * Mathf.Clamp01(g.Depth / 2500)) * W : 0); Want("smoker", deep ? Mathf.Clamp01(glow) * (.15f + .35f * close) * W : 0);
            float r = Rnd(0, 1), S = sound * 1.35f; foreach (var b in beds) b.Value.Run(dt, S, r);
        }
        float stPan, fiPan;

        /// <summary>Now and then one of those who live here is heard, from where it is.</summary>
        void Creatures(Game g, float dt)
        {
            if (g.Phase is Phase.Dormant or Phase.Choose || Main.Paused || Rig.I && Rig.I.Taken) return; bool deep = Deep(g); float close = Rig.I ? Rig.I.Closeness : .4f;
            if ((lookIn -= dt) < 0)
            {
                lookIn = Rnd(.7f, 1.9f) * (1.4f - .7f * close); if (g.Folk.Count > 0) { var f = g.Folk[rng.Next(g.Folk.Count)]; var p = new Vector3(f.X, 1, f.Z); string m = f.Model ?? ""; float q = .45f + .55f * close;
                    if (Has(m, "gull") || Has(m, "bird")) { if (night < .5f) Play("gull", p, q); } else if (Has(m, "goat")) Play("goat", p, q); else if (Has(m, "parrot")) Play("parrot", p, q); else if (Has(m, "turtle")) Play("turtle", p, q); else if (Has(m, "whale")) Play("whale", p, q, deep ? 1 : 1.12f); else if (Has(m, "ferry") || Has(m, "ship")) { if (rng.Next(6) == 0) Play("horn", p, q * .8f); }
                    else if (deep) { if (rng.Next(3) == 0) Play("biolum", p, q); } else if (f.InBoat) Play("paddle", p, q); else if (f.Mood == 4) { float w = Rnd(.92f, 1.08f); Play("hammer", p, q, w); Later(.27f, "hammer", p, q * .85f, w); if (rng.Next(2) == 0) Later(.55f, "hammer", p, q * .95f, w); } else if (f.Mood == 3) { if (rng.Next(3) == 0) Play("hello", p, q, 1.1f); } else if (f.Mood == 0 && night < .5f && rng.Next(5) == 0) Play("hello", p, q * .8f); }
            }
            if ((lifeIn -= dt) < 0)
            {
                lifeIn = Rnd(5, 13); var p = new Vector3(Rnd(-30, 30), 4, Rnd(-24, 24)); if (deep) { int k = rng.Next(4); if (k == 0) Play("whale", p * 1.6f, .7f); else if (k < 3) Play("biolum", p, .8f, Semi(rng.Next(2) * -12)); else Play("bubble", p, .8f); return; }
                if (night > .5f) return; float green = g.Green; int c = rng.Next(5); if (green > .12f && c < 3) { Play("bird", p, .8f); if (c == 0) Later(Rnd(.6f, 1.4f), "bird", p, .5f, Rnd(.9f, 1.1f)); lifeIn = Rnd(3, 8); } else if (green > .4f && c == 3) Play("parrot", p, .7f); else Play("gull", p, g.Phase == Phase.Title ? .5f : .7f);
            }
        }
        static bool Has(string s, string part) => s.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;

        // ---------------------------------------------------------------- what just happened
        public void OnEvents(Game g, List<Ev> evs)
        {
            bool deep = Deep(g); float wet = deep ? .8f : 1;
            for (int i = 0; i < evs.Count; i++)
            {
                var e = evs[i]; var p = new Vector3(e.X, e.Y, e.Z);
                switch (e.K)
                {
                    case EvKind.PressStart: Play("press", p); break;
                    case EvKind.PressFull: Play("full", p, 1, deep ? .75f + .12f * e.I : 1); break;
                    case EvKind.JustRight: Play("justright", p, 1, Semi(Key)); break;
                    case EvKind.Encore: Later(.5f, "erupt_s", p, .7f); break;
                    case EvKind.Erupt: Erupt(g, e, p, wet); break;
                    case EvKind.BombLaunch: if (e.A > .8f && !deep) Later(Mathf.Max(0, e.A - 1.45f), "bomb_whistle", new Vector3(e.QX, e.QY, e.QZ), .5f + e.B * .3f, Mathf.Clamp(1.25f - e.B * .25f, .8f, 1.25f)); break;
                    case EvKind.BombLand: if (e.S != "wet") Play("bomb_thud", p, .55f + e.B * .4f, Mathf.Clamp(1.2f - e.B * .25f, .75f, 1.2f)); break;
                    case EvKind.Splash: Play(e.A > 14 ? "splash_big" : "splash", p, Mathf.Clamp(.4f + e.A * .05f, .4f, 1), Mathf.Clamp(1.2f - e.A * .02f, .8f, 1.2f)); break;
                    case EvKind.Steam: steamE = Mathf.Min(4, steamE + .15f + e.A * .03f); Place(p, out stPan, out _); Play("steam", p, Mathf.Clamp(.35f + e.A * .04f, .35f, .9f), wet); if (rng.Next(3) == 0) Later(Rnd(.8f, 2.5f), "crust", p, .8f); break;
                    case EvKind.Burn: fireE = Mathf.Min(4, fireE + .2f + e.A * .04f); Place(p, out fiPan, out _); Play("burn", p, .7f); break;
                    case EvKind.NewLand: Tick(p, e.A); break;
                    case EvKind.FirstRock: Play("firstrock", p); Duck(.45f, 3); if (g.Phase != Phase.Ending) Later(2.1f, "gull", p, 1.3f); else Later(3.2f, "gull", p, 1.2f); break;
                    case EvKind.Offering: typical = Mathf.Lerp(typical, Mathf.Max(.01f, e.A), .06f); if (e.A > typical * 9 && e.I == 0) Play("offer_big", p, .8f, Semi(Key)); else Play("offer", p, e.I == 1 ? .75f : 1, Semi(Key)); break;
                    case EvKind.Bought: Play("buy"); Duck(.7f, .7f); break;
                    case EvKind.CantAfford: Play("nope"); break;
                    case EvKind.Unlocked: if (e.S is "undersea" or "chimney") Play("feature", p, .8f, .8f); break;
                    case EvKind.Feature: Play("feature", p, 1, Semi(Key == 5 ? -2 : 0)); break;
                    case EvKind.FeatureUp: Play("grow", p, 1.4f); break;
                    case EvKind.Arrive: Play("paddle", p, 1); Later(1.2f, "hello", p); if (g.Act >= 3 && rng.Next(3) == 0) Later(.4f, "horn", p, .7f); break;
                    case EvKind.Build: { float w = Rnd(.92f, 1.06f); for (int k = 0; k < 5; k++) Later(.1f + k * .24f + (k > 2 ? .12f : 0), "hammer", p, .9f - k * .08f, w); if (Has(e.S ?? "", "bell") || Has(e.S ?? "", "chapel") || Has(e.S ?? "", "light")) Later(1.8f, "bell", p); break; }
                    case EvKind.Evacuate: Play("luggage", p); Later(.35f, "luggage", p, .7f); if (rng.Next(3) == 0) Later(.8f, "goat", p); break;
                    case EvKind.Return: Later(.2f, "hello", p); break;
                    case EvKind.Review: Play("pen"); if (e.A >= 5) Later(1.1f, "stamp", null, .5f); break;
                    case EvKind.RequestNew: Play("request"); break;
                    case EvKind.RequestDone: Play("request_done"); if (!deep) { cheerE = 1; Later(.4f, "cheer", p, .8f); } break;
                    case EvKind.RequestGone: Play("paper", null, .7f, .85f); break;
                    case EvKind.Goal: Play("sting_goal", null, 1, Semi(Key == 5 ? -7 : Key)); Duck(.35f, 2.6f); break;
                    case EvKind.ActStart: if (g.Act > 1) { Later(.6f, "sting_act"); Duck(.2f, 6); } break;
                    case EvKind.DormantReady: Later(.8f, "bell", null, .8f, .5f); break;
                    case EvKind.DormantStart: Play("sleep"); Duck(.3f, 3); later.RemoveAll(x => x.id != "sleep"); break;
                    case EvKind.MemoryChosen: Play("sting_memory"); Duck(.25f, 4); break;
                    case EvKind.Wake: Later(.2f, g.Act == 5 ? "whale" : "dawn", null, 1.2f); break;
                    case EvKind.Ash: Play("ash", p); break;
                    case EvKind.Lightning: { Play("bolt", new Vector3(e.QX, e.QY, e.QZ)); Later(Rnd(.25f, .7f), "thunder", p); Duck(.75f, 1.5f); if (g.People > 4 && rng.Next(3) == 0) Later(1.2f, "ooh", null, .6f); break; }
                    case EvKind.Geyser: Play("geyser", p, Mathf.Clamp(.5f + .5f * e.A, .5f, 1), deep ? .7f : 1); break;
                    case EvKind.Rainbow: Play("rainbow", null, 1, Semi(Key)); break;
                    case EvKind.Fireworks: Later(e.I % 6 * .42f + Rnd(0, .2f), "firework", p); cheerE = 1; if (e.I % 6 == 5) Later(2.6f, "cheer", p); break;
                    case EvKind.DayPart: if (e.I == 1 && g.Act < 5 && (g.Phase == Phase.Play || g.Phase == Phase.Free)) Play("dawn", null, .7f); break;
                    case EvKind.ElderSpeaks: Fire("elder", p, 1.2f, 1, Mathf.Clamp((e.S?.Length ?? 20) / 22, 0, 6)); if ((e.S?.Length ?? 0) > 70) Later(2.6f, "elder", p, 1.1f, .96f); Duck(.45f, 4.5f); break;
                    case EvKind.DepthMark: Play("biolum", null, 1.2f, Semi(Pent[Mathf.Abs(e.I) % 5] - 12)); break;
                    case EvKind.Breakthrough: Play("breakthrough"); Duck(.05f, 30); Later(2.6f, "sting_break"); cheerE = 1; Later(3.4f, "cheer"); Later(7.5f, "cheer", null, .8f); Later(5, "horn", null, .9f); break;
                    case EvKind.LittleOne: if (e.A >= 9) { Play("little_glow", p, 1.3f, 1.12f); break; } Later(.45f, "hiccup", p, 1.2f); Later(1.7f, "little_glow", p, .8f); Duck(.4f, 2.5f); break;
                    case EvKind.TheEnd: Duck(.1f, 2); break;
                }
            }
        }
        float Key => deck.song?.Key ?? 0;
        /// <summary>New land climbs a pentatonic scale in the key of the music for as long as it keeps coming, two octaves at most.</summary>
        void Tick(Vector3 p, float cells)
        {
            if (!sets.TryGetValue("tick", out var s) || Time.unscaledTime < s.ready) return; float t = Time.unscaledTime; if (t - landAt > 1.7f) landStep = 0; landAt = t; int n = landStep++; if (n > 9) n = 5 + (n - 5) % 5; Play("tick", p, Mathf.Clamp(.55f + cells * .03f, .55f, 1), Semi(Pent[n % 5] + 12 * (n / 5) + Key));
        }
        void Erupt(Game g, Ev e, Vector3 p, float wet)
        {
            float k = e.A, v = e.I == 0 || g.Vents.Count < 2 ? 1 : .75f; if (g.Phase == Phase.Ending) { Play("erupt_s", p, .7f); return; } string id = k < .35f ? "erupt_s" : k < .72f ? "erupt_m" : k < 1.12f ? "erupt_l" : "erupt_h"; Play(id, p, v * Mathf.Clamp(.75f + k * .3f, .75f, 1.1f), wet * Mathf.Lerp(1.08f, .95f, Mathf.Clamp01(k)));
            if (k > .6f) Later(.7f + .3f * k, "debris", p, .5f + .4f * k); if (k > .55f && Deep(g)) Later(.4f, "bubble", p, 1.2f, .7f); if (k >= 1.12f) Duck(.5f, 2.4f); else if (k > .8f) Duck(.72f, 1.2f);
            if (g.People > 2 && g.Act < 5 && Time.unscaledTime > crowdAt) { crowdAt = Time.unscaledTime + Rnd(9, 22); cheerE = 1; Later(.8f, k > .95f ? "cheer" : "ooh", null, Mathf.Clamp(.35f + g.People * .012f, .35f, .9f)); }
        }
        static bool Deep(Game g) => g.Act == 5 && g.Depth > 1 && g.Phase is not (Phase.Ending or Phase.Credits); float crowdAt;

        public void OnQuality(int tier) { }
        public void OnReset(Game g) { later.Clear(); landStep = 0; typical = 1; hold = 0; steamE = fireE = cheerE = 0; }

        // ---------------------------------------------------------------- hidden pages and other windows
        float focus = 1;
        void OnApplicationFocus(bool on) { if (web) Hush(!on); else focus = on || Application.isEditor ? 1 : .45f; }          // on a desktop somebody may well be listening while they work: quieter, not gone
        void OnApplicationPause(bool off) => Hush(off);
        /// <summary>Stops every voice at once; on return the music starts its loop again, together.</summary>
        void Hush(bool on)
        {
            if (hushed == on) return; hushed = on; if (!on) { lastDsp = -1; return; } foreach (var s in pool) { s.a.Stop(); s.until = 0; } foreach (var b in beds) b.Value.Stop(); later.Clear(); Close(old);
            foreach (var s in deck.stems) { if (s.a) s.a.Stop(); if (s.b) s.b.Stop(); s.first = -1; s.vol = 0; } deck.start = -1; deck.queued = -1; deck.fade = 0; music = sound = 0;
        }
        void OnDestroy() { if (I == this) I = null; }
    }
}
