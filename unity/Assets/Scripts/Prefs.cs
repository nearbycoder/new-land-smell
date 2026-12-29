// Settings: static values kept in PlayerPrefs, apart from the save so that starting over does not turn the music back on.
// Change a value, then call Prefs.Set(): it is stored and everybody hears Changed. For the picture quality call Prefs.SetTier(0..3, or -1 for automatic).
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Scripting;

namespace NLS
{
    [Preserve]
    public sealed class Prefs : MonoBehaviour, IView
    {
        public static Prefs I;
        /// <summary>Raised after any change. Listeners stay until they take themselves off.</summary>
        public static event Action Changed;

        public static float Master = .9f, Music = .75f, Sound = .9f;    // 0..1, linear on the slider; use Gain() for the loudness
        public static int Tier { get; private set; } = 2;               // 0 low 1 medium 2 high 3 ultra, what is on now
        public static bool TierAuto { get; private set; } = true;
        public static float TextSize = 1;                               // .85 .. 1.5
        public static bool Calm;                                        // reduced motion
        public static float ShakeAmount = 1;                            // 0..1
        public static bool Flashes = true;                              // lightning and bright bursts
        public static bool Cues;                                        // colour-blind-safe: shapes and patterns next to every colour that means something
        public static bool Contrast;                                    // solid panels, heavier outlines
        public static int Numbers;                                      // 0 "1.24 million", 1 "1.24M", 2 "1.24e6"
        public static bool Hints = true;                                // the little reminders of keys and gestures
        public static string Gpu => SystemInfo.graphicsDeviceName;

        const string K = "nls."; static int rung; static float bad, hold = 10; static int frames; static float window;    // rung: how far below the tier the picture had to go, in pixels only
        static int guess;

        void Awake() { I = this; Read(); }

        public static float Gain(float slider) => slider <= .001f ? 0 : slider * slider * (.35f + .65f * slider);   // ears are not linear
        public static float MusicGain => Gain(Master) * Gain(Music);
        public static float SoundGain => Gain(Master) * Gain(Sound);

        static float F(string k, float d) { float v = PlayerPrefs.GetFloat(K + k, d); return float.IsNaN(v) || float.IsInfinity(v) ? d : v; }
        static bool B(string k, bool d) => PlayerPrefs.GetInt(K + k, d ? 1 : 0) != 0;
        static void Read()
        {
            Changed = null; Master = Mathf.Clamp01(F("master", .9f)); Music = Mathf.Clamp01(F("music", .75f)); Sound = Mathf.Clamp01(F("sound", .9f)); TextSize = Mathf.Clamp(F("text", 1), .8f, 1.6f);
            Calm = B("calm", WantsCalm()); ShakeAmount = Mathf.Clamp01(F("shake", 1)); Flashes = B("flash", true); Cues = B("cues", false); Contrast = B("contrast", false); Numbers = Mathf.Clamp(PlayerPrefs.GetInt(K + "numbers", 0), 0, 2); Hints = B("hints", true);
            guess = Guess(); TierAuto = B("auto", true); rung = 0; hold = 10; window = 0; frames = 0; bad = 0;
            // What this machine managed last time is a better guess than its name, unless it has a new graphics chip.
            bool same = PlayerPrefs.GetString(K + "gpu", "") == Gpu; int kept = PlayerPrefs.GetInt(K + "tier", -1);
            Tier = Dev.Tier >= 0 ? Dev.Tier : !TierAuto && kept >= 0 ? Mathf.Clamp(kept, 0, 3) : same && kept >= 0 ? Mathf.Clamp(Mathf.Min(kept, guess), 0, 3) : guess;
            if (Dev.Tier >= 0) TierAuto = false; else if (TierAuto && same) rung = Mathf.Clamp(PlayerPrefs.GetInt(K + "rung", 0), 0, 2);
        }
        public static void Set()
        {
            PlayerPrefs.SetFloat(K + "master", Master); PlayerPrefs.SetFloat(K + "music", Music); PlayerPrefs.SetFloat(K + "sound", Sound); PlayerPrefs.SetFloat(K + "text", TextSize); PlayerPrefs.SetFloat(K + "shake", ShakeAmount);
            PlayerPrefs.SetInt(K + "calm", Calm ? 1 : 0); PlayerPrefs.SetInt(K + "flash", Flashes ? 1 : 0); PlayerPrefs.SetInt(K + "cues", Cues ? 1 : 0); PlayerPrefs.SetInt(K + "contrast", Contrast ? 1 : 0); PlayerPrefs.SetInt(K + "numbers", Numbers); PlayerPrefs.SetInt(K + "hints", Hints ? 1 : 0);
            Keep(); try { Changed?.Invoke(); } catch (Exception e) { Main.Oops("Prefs.Changed", e); }
        }
        static void Keep() { if (Dev.Tier < 0) { PlayerPrefs.SetInt(K + "auto", TierAuto ? 1 : 0); PlayerPrefs.SetInt(K + "tier", Tier); PlayerPrefs.SetInt(K + "rung", rung); PlayerPrefs.SetString(K + "gpu", Gpu); } PlayerPrefs.Save(); }

        /// <summary>0..3, or -1 for automatic.</summary>
        public static void SetTier(int t) { TierAuto = t < 0; rung = 0; hold = 6; window = 0; frames = 0; bad = 0; Go(t < 0 ? guess : Mathf.Clamp(t, 0, 3)); Set(); }
        static void Go(int t) { Tier = t; Apply(); foreach (var v in Main.Views) try { v.OnQuality(t); } catch (Exception e) { Main.Oops(v.GetType().Name + ".OnQuality", e); } }
        /// <summary>Pipeline asset, edge smoothing and the number of pixels. Main calls it once before the first OnQuality.</summary>
        public static void Apply() { Tiers.Apply(Tier, Rig.Cam); Pixels(); }

        // A 4K screen on a laptop chip asks for four times the work for a picture nobody can tell apart: cap the pixels by tier.
        static int pw, ph, ptier = -1, prung;
        static void Pixels()
        {
            pw = Screen.width; ph = Screen.height; ptier = Tier; prung = rung; if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset a || Application.isEditor && !Application.isPlaying) return;
            float most = Tier switch { 0 => 1.0e6f, 1 => 1.75e6f, 2 => 3.0e6f, _ => 8.3e6f } * (rung == 0 ? 1 : rung == 1 ? .72f : .5f), have = Mathf.Max(1, (float)pw * ph);
            float s = Mathf.Clamp(Mathf.Sqrt(most / have), .45f, 1); if (s > .94f) s = 1; if (Mathf.Abs(a.renderScale - s) > .01f) a.renderScale = s;
        }

        static bool WantsCalm()
        {
#if UNITY_WEBGL && !UNITY_EDITOR
            try { return NlsCalm() != 0; } catch { return false; }
#else
            return false;
#endif
        }
#if UNITY_WEBGL && !UNITY_EDITOR
        [System.Runtime.InteropServices.DllImport("__Internal")] static extern int NlsCalm();
#endif

        static int Guess()
        {
            string g = (Gpu ?? "").ToLowerInvariant(); bool Is(params string[] s) { foreach (var x in s) if (g.Contains(x)) return true; return false; }
            if (Is("swiftshader", "llvmpipe", "software", "basic render", "lavapipe")) return 0;
            bool web = Application.platform == RuntimePlatform.WebGLPlayer, phone = Application.isMobilePlatform || web && Is("adreno", "mali", "powervr", "apple gpu") && Input_Touch();
            int mb = SystemInfo.graphicsMemorySize, ram = SystemInfo.systemMemorySize;
            if (phone)
            {
                bool strong = Is("adreno (tm) 7", "adreno (tm) 8", "mali-g71", "mali-g72", "immortalis", "xclipse", "apple gpu", "apple a1"); return strong && (web || ram > 5500) ? 1 : 0;
            }
            int t;
            if (Is("rtx", "radeon rx 6", "radeon rx 7", "radeon rx 9", "arc(tm) a7", "arc(tm) b", "m1 max", "m2 max", "m3 max", "m4 max", "m5 max", "ultra")) t = Is("intel(r) uhd", "iris") ? 1 : 3;
            else if (Is("gtx", "radeon rx", "radeon pro", "quadro", "geforce", "arc", "m1 pro", "m2 pro", "m3 pro", "m4 pro", "m5 pro")) t = 2;
            else if (Is("apple m", "apple gpu")) t = 2;
            else if (Is("780m", "890m", "880m", "760m", "8060s")) t = 2;
            else t = 1;                                                                             // Intel UHD, Iris, small Radeons, anything unknown
            if (web) t = Mathf.Min(t, 2); else if (mb > 0 && mb < 1500) t = Mathf.Min(t, 1);
            if (ram > 0 && ram < 3500 && !web) t = Mathf.Min(t, 1); return t;
        }
        static bool Input_Touch() => UnityEngine.InputSystem.Touchscreen.current != null;

        public void Begin(Game g) { }
        public void OnEvents(Game g, List<Ev> evs) { } public void OnQuality(int tier) { } public void OnReset(Game g) { }

        public void Frame(Game g, float dt, float alpha)
        {
            if (Screen.width != pw || Screen.height != ph || ptier != Tier || prung != rung) Pixels();
            Watch(Time.unscaledDeltaTime);
        }
        // Gently down when it stays slow for five seconds. Never up by itself: a picture that keeps changing is worse than one step too plain.
        static void Watch(float dt)
        {
            if (!TierAuto || Main.Speed > 1 || Dev.Shooting || !Application.isFocused) { window = 0; frames = 0; bad = 0; return; }
            if (hold > 0) { hold -= dt; return; }
            if (dt > .25f) return;                                      // a load, a save, another window: not the picture's fault
            window += dt; frames++; if (window < 1) return;
            float ms = window / frames * 1000; window = 0; frames = 0; bad = ms > 20.5f ? bad + 1 : Mathf.Max(0, bad - 2); if (bad < 5) return;
            bad = 0; hold = 6; if (Tier > 0) { Debug.Log($"PREFS {ms:0} ms a frame: quality down to {Tier - 1}"); Go(Tier - 1); Keep(); Changed?.Invoke(); } else if (rung < 2) { rung++; Debug.Log($"PREFS {ms:0} ms a frame: fewer pixels {rung}"); Pixels(); Keep(); }
        }
    }
}
