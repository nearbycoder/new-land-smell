// Picture quality, 0 low to 3 ultra: which pipeline asset, how edges are smoothed, and shadows that always fit the island in view.
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace NLS
{
    public static class Tiers
    {
        public static int Now { get; private set; } = -1;
        public const float Reach = 74;              // the diorama's radius with some sea around it

        /// <summary>Call when Prefs.Tier changes, with the game's camera.</summary>
        public static void Apply(int tier, Camera cam)
        {
            Now = Mathf.Clamp(tier, 0, 3); if (QualitySettings.GetQualityLevel() != Now) QualitySettings.SetQualityLevel(Now, true);
            if (!cam) return; var d = cam.GetUniversalAdditionalCameraData();
            // Low has no multisampling, so a post filter smooths the edges; the others keep crisp silhouettes from MSAA.
            d.antialiasing = Now == 0 ? AntialiasingMode.FastApproximateAntialiasing : AntialiasingMode.None; d.renderShadows = true; d.dithering = true; last = -1;
        }

        static Volume vol; static ShadowsVolumeOverride sh; static float last = -1;
        /// <summary>Every frame, with the camera's distance to what it looks at: cascades cover the island and nothing else, so shadows stay sharp from 40 units and from 200.</summary>
        public static void Fit(float distance)
        {
            if (last > 0 && Mathf.Abs(distance - last) < last * .04f) return; last = distance;   // in steps, or the shadow edges would crawl while zooming
            if (!vol)
            {
                var g = new GameObject("Shadows") { hideFlags = HideFlags.DontSave }; if (Application.isPlaying) Object.DontDestroyOnLoad(g); vol = g.AddComponent<Volume>(); vol.isGlobal = true; vol.priority = 100;
                vol.profile = ScriptableObject.CreateInstance<VolumeProfile>(); sh = vol.profile.Add<ShadowsVolumeOverride>(false);
            }
            float far = distance + Reach, near = Mathf.Max(1, distance - Reach * .7f), f = near / far; int n = Now <= 1 ? 2 : 4;
            sh.maxShadowDistance.Override(far); sh.cascadeCount.Override(n);
            if (n == 2) sh.cascadeSplit0.Override(Mathf.Clamp(Mathf.Lerp(f, 1, .38f), .1f, .8f));
            else { sh.cascadeSplit0.Override(Mathf.Clamp(Mathf.Lerp(f, 1, .16f), .05f, .85f)); sh.cascadeSplit1.Override(Mathf.Clamp(Mathf.Lerp(f, 1, .38f), .1f, .9f)); sh.cascadeSplit2.Override(Mathf.Clamp(Mathf.Lerp(f, 1, .66f), .2f, .95f)); }
            sh.lastCascadeBorder.Override(.12f);
        }
    }
}
