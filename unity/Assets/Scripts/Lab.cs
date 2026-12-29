// The graphics lab: twelve switches, one for each technique in the picture. The settings page flips them; the shaders read them as three vectors.
using System;
using UnityEngine;

namespace NLS
{
    public static class Lab
    {
        public const int Count = 12, Noise = 0, Normals = 1, Rough = 2, Occlusion = 3, Shadows = 4, Scatter = 5, Mirror = 6, Caustics = 7, Rim = 8, Fog = 9, Bloom = 10, Aces = 11;
        /// <summary>In the order of the switches: what to call them, and one line on what they do.</summary>
        public static readonly string[] Names = { "Procedural noise", "Normal maps", "Roughness maps", "Ambient occlusion", "Soft shadows", "Subsurface scattering", "Planar reflection", "Water caustics", "Fresnel rim light", "Volumetric fog", "Emissive bloom", "ACES tone mapping" };
        public static readonly string[] Notes =
        {
            "Stains, drifts and speckle, so no surface is one flat colour", "Cracks and ropes in the rock that are not in the mesh", "Wet, dull and glassy within one stone", "Dark in the corners, where light has trouble getting in", "The sun behind palms and huts, with edges that blur", "Light through leaves, wings, wax and wave crests",
            "The island, upside down in the sea", "Sunlight knitted into bright threads by the waves", "A thin edge of light that lifts things off the background", "Haze, depth and shafts of light", "Hot things glow past their edges", "Film-like contrast and gentle highlights"
        };
        static readonly bool[] on = { true, true, true, true, true, true, true, true, true, true, true, true };
        public static event Action Changed;
        public static bool On(int technique) => technique < 0 || technique >= Count || on[technique];
        /// <summary>Technique 0..11 in the order of Names.</summary>
        public static void Set(int technique, bool value) { if (technique < 0 || technique >= Count || on[technique] == value) return; on[technique] = value; Push(); Changed?.Invoke(); }
        public static void All(bool value) { for (int i = 0; i < Count; i++) on[i] = value; Push(); Changed?.Invoke(); }

        static readonly int A = Shader.PropertyToID("_LabA"), B = Shader.PropertyToID("_LabB"), C = Shader.PropertyToID("_LabC");
        static Vector4 V(int i) => new(on[i] ? 1 : 0, on[i + 1] ? 1 : 0, on[i + 2] ? 1 : 0, on[i + 3] ? 1 : 0);
        public static void Push() { Shader.SetGlobalVector(A, V(0)); Shader.SetGlobalVector(B, V(4)); Shader.SetGlobalVector(C, V(8)); }
#if UNITY_EDITOR
        // For docs/graphics:  tools/shot.sh out.png -act 2 -each NLS.Lab.Pairs -from 4 -pairs "6 12 20 60 0 1 0 .3; 7 ..." -t 4.4,4.9,5.4 ...
        // Stops the world at that second and shows each listed technique on, then off, half a second each, from its own camera (yaw elevation distance x y z) and at its own hour. "6 .3" keeps the game's camera. Technique 99: everything on.
        static string[][] plan; static float from;
        public static void Pairs(float t)
        {
            if (plan == null)
            {
                var a = (Environment.GetEnvironmentVariable("NLS_ARGS") ?? "").Split('\x1f'); string G(string n) { int i = Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length ? a[i + 1] : ""; }
                plan = Array.ConvertAll(G("-pairs").Split(';', StringSplitOptions.RemoveEmptyEntries), x => x.Split(' ', StringSplitOptions.RemoveEmptyEntries)); from = F(G("-from"));
            }
            if (t < from - .001f || plan.Length == 0) return; Time.captureDeltaTime = 1e-6f; int s = Mathf.Clamp((int)((t - from) * 2 + .01f), 0, plan.Length * 2 - 1); var p = plan[s / 2]; int k = (int)F(p[0]);
            if (p.Length > 6) { Rig.Pose = new Vector3(F(p[1]), F(p[2]), F(p[3])); Rig.PoseAt = new Vector3(F(p[4]), F(p[5]), F(p[6])); } if (p.Length is 2 or 8 && Sky.I) Sky.I.FixedDay = F(p[^1]);
            for (int i = 0; i < Count; i++) on[i] = i != k || s % 2 == 0; Push(); Changed?.Invoke();
        }
        static float F(string s) => float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v) ? v : 0;
#endif
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Fresh() { for (int i = 0; i < Count; i++) on[i] = true; Changed = null; Push();
#if UNITY_EDITOR
            plan = null;
#endif
        }
    }
}
