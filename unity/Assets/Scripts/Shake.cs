// Camera shake, hit-stop and the short slow-down of huge moments. The view only: the rules never hear about any of it.
using System.Collections.Generic;
using UnityEngine;

namespace NLS
{
    public static class Shake
    {
        /// <summary>Add to the camera's position (in camera space, metres) and to its euler angles (degrees), after everything else.</summary>
        public static Vector3 Offset, Angles;
        /// <summary>Multiply view-only time by this. 1 except for at most .15 s after a huge moment.</summary>
        public static float View = 1;
        public static float Trauma { get; private set; }
        static float rumble, rumbleTo, t, slow; static readonly Dictionary<object, float> held = new(); static readonly List<object> done = new();

        /// <summary>Trauma 0..1 adds up and is clamped; what you see is its square, so small knocks stay small.</summary>
        public static void Add(float trauma) => Trauma = Mathf.Min(1, Trauma + Mathf.Max(0, trauma));
        /// <summary>A steady tremble (pressure building). Call every frame while it lasts.</summary>
        public static void Rumble(float a) => rumbleTo = Mathf.Max(rumbleTo, a);
        public static void Slow(float seconds) => slow = Mathf.Max(slow, Mathf.Min(seconds, .15f));
        /// <summary>Freeze one object for a few hundredths of a second when something hits it. Its owner asks Held(key) and skips its animation.</summary>
        public static void Hit(object key, float seconds) { if (key != null) held[key] = t + Mathf.Min(seconds, .12f); }
        public static bool Held(object key) => key != null && held.TryGetValue(key, out var u) && u > t;
        public static void Reset() { Trauma = rumble = rumbleTo = slow = 0; View = 1; Offset = Angles = Vector3.zero; held.Clear(); }

        static float N(float x, float seed) => Mathf.PerlinNoise(x, seed) * 2 - 1;
        /// <summary>Once a frame, with unscaled time (Fx does it).</summary>
        public static void Step(float dt, float scale)
        {
            t += dt; Trauma = Mathf.Max(0, Trauma - dt * (.55f + Trauma * .5f)); rumble = Mathf.Lerp(rumble, rumbleTo, 1 - Mathf.Exp(-dt * 9)); rumbleTo = 0;
            float a = (Trauma * Trauma + rumble * .10f) * scale, f = t * 19;
            Offset = new Vector3(N(f, 1.3f) * .55f, N(f, 7.7f) * .45f, N(f, 13.1f) * .2f) * a;
            Angles = new Vector3(N(f * .9f, 21.9f) * 1.5f, N(f * .9f, 29.3f) * 1.3f, N(f * .8f, 37.1f) * 1.9f) * a;
            if (slow > 0) { slow -= dt; View = Mathf.MoveTowards(View, .4f, dt * 14); } else View = Mathf.MoveTowards(View, 1, dt * 5);
            if (held.Count > 0) { done.Clear(); foreach (var h in held) if (h.Value <= t) done.Add(h.Key); foreach (var k in done) held.Remove(k); }
        }
    }
}
