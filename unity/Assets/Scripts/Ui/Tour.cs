#if UNITY_EDITOR
// Opens pages for pictures:   tools/shot.sh x.png -act 2 -t 3,5 -each NLS.Tour.Each -ui "1 open sound; 3.2 open lab"
// Each step is a time in seconds and a command: open <page> | shut | inside [id] | up | room <n> | review <stars> <who>: <text> | card <feat 0..7> | letter | asksleep | say <text> | deep <text> | hint <id>
//   dev mouse|touch|keys|pad | first | go <x> <y> | use | hc 0|1 | text <k> | calm 0|1 | cues 0|1 | inset <l> <t> <r> <b> | run <Dev command>
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace NLS
{
    public static class Tour
    {
        static List<(float t, string s)> steps; static int next; static float last = -1; static string of;
        static string Arg(string n) { var a = (Environment.GetEnvironmentVariable("NLS_ARGS") is string s && s.Length > 0 ? s.Split('\x1f') : Environment.GetCommandLineArgs()); int i = Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : null; }
        static float F(string s, float d = 0) => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : d;
        public static void Each(float t)
        {
            string src = Arg("-ui") ?? ""; if (steps == null || t < last || src != of)
            {
                of = src; next = 0; steps = new(); foreach (var raw in src.Split(';')) { var a = raw.Trim(); if (a == "") continue; int i = a.IndexOf(' '); steps.Add((F(i < 0 ? a : a[..i]), i < 0 ? "" : a[(i + 1)..].Trim())); } steps.Sort((a, b) => a.t.CompareTo(b.t));
            }
            last = t; while (next < steps.Count && t >= steps[next].t) { var s = steps[next++].s; try { Do(s); } catch (Exception e) { Debug.LogError("TOUR " + s + ": " + e); } }
        }
        static void Do(string s)
        {
            int i = s.IndexOf(' '); string c = i < 0 ? s : s[..i], r = i < 0 ? "" : s[(i + 1)..].Trim(); var w = r.Split(' '); var u = Ui.I; var g = Main.G; float V(int k) => k < w.Length ? F(w[k]) : 0;
            switch (c)
            {
                case "open": u.Open(r); break; case "shut": u.Close(); break; case "back": u.Cards.Back(); break; case "inside": u.OpenInside(r == "" ? null : r); break; case "up": u.CloseInside(); break; case "room": Inside.I?.Focus((int)V(0)); break;
                case "review": { int k = r.IndexOf(':'); g.Reviews.Add(new ReviewLine { Stars = (int)V(0), Who = r[1..k].Trim(), Text = r[(k + 1)..].Trim() }); u.Hud.On(g, new Ev { K = EvKind.Review }); break; }
                case "card": u.Cards.Try((int)V(0)); break; case "letter": u.Cards.Letter(new OfflineReport { Seconds = 27000, Offerings = 48213, NewPeople = 3, Lines = new[] { "The goats found the new terrace and are pleased with it.", "Somebody left a pineapple. Somebody else left half a pineapple.", "It rained twice. Things grew." } }); break;
                case "asksleep": u.Cards.AskSleep(); break; case "say": u.Say(r); break; case "deep": u.Cards.On(g, new Ev { K = EvKind.ElderSpeaks, S = r }); break; case "hint": u.Hud.Force(r); break;
                case "dev": u.Dev = r switch { "touch" => Device.Touch, "keys" => Device.Keys, "pad" => Device.Pad, _ => Device.Mouse }; u.Hud.DeviceChanged(); break;
                case "first": u.First(); break; case "go": u.Move((int)V(0), (int)V(1)); break; case "use": u.UseNow(); break; case "hc": Prefs.Contrast = V(0) > 0; u.Again(); break; case "text": Prefs.TextSize = V(0); u.Again(); break; case "calm": Prefs.Calm = V(0) > 0; u.Again(); break; case "cues": Prefs.Cues = V(0) > 0; u.Again(); break;
                case "inset": u.Inset = new Rect(V(0), V(1), V(2), V(3)); u.Again(); break; case "act": u.Cards.On(g, new Ev { K = EvKind.ActStart, I = (int)V(0) }); break; case "run": Dev.Run(r); break;
                default: Debug.LogError("TOUR what is " + c); break;
            }
        }
    }
}
#endif
