// The sky and the light: a colour script with four times of day for every act, one sun that hands over to one moon, and everything the shaders need to know about both.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Scripting;

namespace NLS
{
    [Preserve]
    public sealed class Sky : MonoBehaviour, IView
    {
        public static Sky I;
        /// <summary>One moment of the colour script. Colours are linear and may be brighter than 1.</summary>
        public struct Key
        {
            public Vector3 Zenith, Horizon, Ground, Sun, Glow, Fog, CloudLit, CloudDark, Shallow, Deep;
            public float FogMix, Density, Falloff, Shaft, Cover, Stars, Ev, Ambient, Contrast, Saturation, Rim;
        }
        public Key Now;                                     // what is on screen this frame, already mixed
        public Vector3 SunDir = Vector3.up;                 // towards the sun, or towards the moon at night
        public float Night, Under;                          // 0..1; Under is 1 while the picture is under water
        public Light Light;
        /// <summary>For the title, the lab and test pictures: a fixed time of day (0..1) instead of the game's, or below 0 for the game's own.</summary>
        public float FixedDay = -1;

        static Vector3 C(uint hex, float k = 1) { var c = new Color32((byte)(hex >> 16), (byte)(hex >> 8), (byte)hex, 255); Color l = ((Color)c).linear; return new Vector3(l.r, l.g, l.b) * k; }
        static Key K(uint zen, uint hor, uint gnd, uint sun, float sunK, uint glow, float glowK, uint lit, uint dark, uint shallow, uint deep, float density, float cover, float stars, float ev, float amb) => new()   // the film response eats shadows, so sky light and exposure are raised for all of them here, most of all at night
        {
            Zenith = C(zen), Horizon = C(hor), Ground = C(gnd), Sun = C(sun, sunK), Glow = C(glow, glowK), Fog = C(hor), CloudLit = C(lit), CloudDark = C(dark), Shallow = C(shallow), Deep = C(deep), Density = density, Falloff = .045f, Shaft = .9f, Cover = cover, Stars = stars, Ev = ev + (stars > .5f ? .75f : .25f), Ambient = amb * (stars > .5f ? 1.75f : 1.35f), Contrast = 12, Saturation = 12, Rim = 1
        };

        // [act][dawn, day, dusk, night]. Acts 1 to 4; the deep has its own scale by depth, and the ending is the first dawn again.
        static readonly Key[][] script =
        {
            new[]
            {   // First Rock: pearl dawn into a clear morning
                K(0x6A90C4, 0xF2C2AA, 0x4A5560, 0xFFCB9A, 2.3f, 0xFFA878, .75f, 0xFFE6D4, 0x9E9FBC, 0x46B4AE, 0x1A5F86, .0014f, .46f, .05f, .20f, .95f),
                K(0x2F78C8, 0xBFE3EE, 0x3E5560, 0xFFF0D8, 2.9f, 0xFFF3DC, .30f, 0xFFFFFF, 0x9FB6CC, 0x3FC4BC, 0x0C527E, .0013f, .42f, 0, .35f, .92f),
                K(0x5A6CAE, 0xF9B58C, 0x494652, 0xFFA468, 2.3f, 0xFF8A52, .95f, 0xFFD0A8, 0x8C7C9C, 0x58B4BC, 0x23608C, .0019f, .48f, .06f, .50f, .95f),
                K(0x0E2148, 0x345583, 0x152238, 0xA9C6FF, .62f, 0x8FB0FF, .10f, 0x5F7EAE, 0x1B2C4E, 0x2A8C9C, 0x0E3E6C, .0024f, .36f, 1, 1.05f, 1.35f)
            },
            new[]
            {   // The Island: trade-wind day, cobalt and lime, amber evenings
                K(0x5C8ACB, 0xFFCFA0, 0x4A5358, 0xFFC78C, 2.3f, 0xFFA868, .80f, 0xFFE3C4, 0x98A2BE, 0x4CC4B6, 0x1A5C88, .0016f, .50f, .04f, .42f, .95f),
                K(0x1A5FC6, 0xA6DBEC, 0x3C5650, 0xFFEFCF, 3.1f, 0xFFF0D0, .28f, 0xFFFFFF, 0x93AFCB, 0x2FC9BE, 0x094E90, .0011f, .50f, 0, .32f, .90f),
                K(0x46569E, 0xFF9E48, 0x4C4146, 0xFF8E3A, 2.6f, 0xFF7A28, 1.15f, 0xFFC27E, 0x86688A, 0x58B8BE, 0x265A90, .0018f, .52f, .08f, .48f, .92f),
                K(0x0A1E4C, 0x2E568C, 0x132438, 0xA6C6FF, .66f, 0x8AAEFF, .10f, 0x587CB2, 0x182A50, 0x268EA4, 0x0D3C70, .0020f, .40f, 1, 1.05f, 1.35f)
            },
            new[]
            {   // The Archipelago: late gold over turquoise shoals
                K(0x6C8CC4, 0xFFC795, 0x54524C, 0xFFC07C, 2.5f, 0xFFA45C, .90f, 0xFFE0B8, 0xA595AE, 0x50CCB8, 0x1C6888, .0018f, .44f, .05f, .40f, .95f),
                K(0x2C80C6, 0xEFE2B8, 0x55604E, 0xFFE2A6, 3.1f, 0xFFDFA0, .50f, 0xFFF8E4, 0xA8B2BC, 0x35D6C4, 0x08627E, .0014f, .40f, 0, .30f, .92f),
                K(0x5A4C94, 0xFF8748, 0x4E3E48, 0xFF8440, 2.6f, 0xFF6A2C, 1.25f, 0xFFB27C, 0x7E5C88, 0x58BEC0, 0x2E5C92, .0019f, .50f, .10f, .48f, .94f),
                K(0x141C50, 0x46568C, 0x1A2238, 0xB4C4FF, .66f, 0x9AAAFF, .12f, 0x6C7CB4, 0x222850, 0x2A98A6, 0x123F74, .0022f, .38f, 1, 1.05f, 1.35f)
            },
            new[]
            {   // The Coast: storm slate, brass light, violet ash
                K(0x5E6A80, 0xD9B99A, 0x46464C, 0xFFC68E, 1.7f, 0xF0A468, .60f, 0xE8CDB0, 0x70728A, 0x5AA4A4, 0x225266, .0028f, .72f, .02f, .50f, 1.0f),
                K(0x4E6276, 0xC6BE9E, 0x474C4C, 0xFFE2A8, 2.2f, 0xF4D48C, .45f, 0xEFE6CC, 0x6C7884, 0x54AEA8, 0x1B566C, .0023f, .74f, 0, .42f, 1.0f),
                K(0x4C4468, 0xDE8C58, 0x443A44, 0xFF9450, 2.1f, 0xF07038, .90f, 0xE8A884, 0x5C4E74, 0x5C9CA6, 0x2C4A74, .0030f, .74f, .04f, .55f, 1.0f),
                K(0x141634, 0x443E66, 0x1C1C2E, 0xB8B4F0, .50f, 0x9A90E0, .12f, 0x645E90, 0x201E3C, 0x30808E, 0x162F58, .0024f, .66f, .55f, 1.15f, 1.45f)
            }
        };
        // The deep, by metres of water over the summit: black, ember and cyan, then blue, then light.
        static readonly (float depth, Key k)[] deep =
        {
            (4000, D(0x12344C, 0x071724, 0x4CA8B8, .55f, .026f, 1.45f, .25f)), (2400, D(0x124468, 0x091F32, 0x4CACC8, .6f, .023f, 1.3f, .35f)), (1000, D(0x0F5078, 0x082A44, 0x60B8DC, .8f, .020f, 1.15f, .5f)),
            (350, D(0x126C98, 0x0B4062, 0x7CD0EC, 1.2f, .017f, .95f, .75f)), (80, D(0x1C94B4, 0x0E5C7C, 0xB4ECF4, 1.9f, .013f, .75f, 1)), (0, D(0x48C2CC, 0x1A7490, 0xE8FBF0, 2.8f, .010f, .5f, 1))
        };
        static Key D(uint fog, uint below, uint sun, float sunK, float density, float ev, float shaft) { var c = C(fog); return new Key { Zenith = c * 1.5f, Horizon = c * .9f, Ground = C(below), Sun = C(sun, sunK), Glow = c, Fog = c, CloudLit = c, CloudDark = c, Shallow = C(0x35BFC4), Deep = C(below), FogMix = 1, Density = density, Falloff = .001f, Shaft = shaft, Ev = ev, Ambient = 1.7f, Contrast = 3, Saturation = 8, Rim = 1.3f }; }

        // ---------------------------------------------------------------- mixing in Oklab: gold into blue goes through rose, never through grey
        static Vector3 Lab3(Vector3 c)
        {
            float l = Mathf.Pow(Mathf.Max(0, .4122215f * c.x + .5363325f * c.y + .0514460f * c.z), 1 / 3f), m = Mathf.Pow(Mathf.Max(0, .2119035f * c.x + .6806995f * c.y + .1073970f * c.z), 1 / 3f), s = Mathf.Pow(Mathf.Max(0, .0883025f * c.x + .2817188f * c.y + .6299787f * c.z), 1 / 3f);
            return new(.2104543f * l + .7936178f * m - .0040721f * s, 1.9779985f * l - 2.4285922f * m + .4505937f * s, .0259040f * l + .7827718f * m - .8086758f * s);
        }
        static Vector3 Rgb(Vector3 o)
        {
            float l = o.x + .3963378f * o.y + .2158038f * o.z, m = o.x - .1055613f * o.y - .0638542f * o.z, s = o.x - .0894842f * o.y - 1.2914855f * o.z; l = l * l * l; m = m * m * m; s = s * s * s;
            return Vector3.Max(Vector3.zero, new(4.0767417f * l - 3.3077116f * m + .2309699f * s, -1.2684380f * l + 2.6097574f * m - .3413194f * s, -.0041961f * l - .7034186f * m + 1.7076147f * s));
        }
        static Vector3 Mix(Vector3 a, Vector3 b, float t) => t <= 0 ? a : t >= 1 ? b : Rgb(Vector3.Lerp(Lab3(a), Lab3(b), t));
        static Key Mix(in Key a, in Key b, float t)
        {
            if (t <= 0) return a; if (t >= 1) return b; float L(float x, float y) => x + (y - x) * t;
            return new Key
            {
                Zenith = Mix(a.Zenith, b.Zenith, t), Horizon = Mix(a.Horizon, b.Horizon, t), Ground = Mix(a.Ground, b.Ground, t), Sun = Mix(a.Sun, b.Sun, t), Glow = Mix(a.Glow, b.Glow, t), Fog = Mix(a.Fog, b.Fog, t), CloudLit = Mix(a.CloudLit, b.CloudLit, t), CloudDark = Mix(a.CloudDark, b.CloudDark, t), Shallow = Mix(a.Shallow, b.Shallow, t), Deep = Mix(a.Deep, b.Deep, t),
                FogMix = L(a.FogMix, b.FogMix), Density = L(a.Density, b.Density), Falloff = L(a.Falloff, b.Falloff), Shaft = L(a.Shaft, b.Shaft), Cover = L(a.Cover, b.Cover), Stars = L(a.Stars, b.Stars), Ev = L(a.Ev, b.Ev), Ambient = L(a.Ambient, b.Ambient), Contrast = L(a.Contrast, b.Contrast), Saturation = L(a.Saturation, b.Saturation), Rim = L(a.Rim, b.Rim)
            };
        }
        static float S(float a, float b, float x) { x = Mathf.Clamp01((x - a) / (b - a)); return x * x * (3 - 2 * x); }
        static Key Hour(Key[] k, float d)
        {
            const int dawn = 0, day = 1, dusk = 2, night = 3;
            if (d < .5f) return d < .265f ? Mix(k[night], k[dawn], S(.205f, .262f, d)) : Mix(k[dawn], k[day], S(.285f, .37f, d));
            return d < .735f ? Mix(k[day], k[dusk], S(.625f, .715f, d)) : Mix(k[dusk], k[night], S(.745f, .81f, d));
        }
        static Key Deep(float depth)
        {
            for (int i = 1; i < deep.Length; i++) if (depth >= deep[i].depth) return Mix(deep[i].k, deep[i - 1].k, Mathf.Clamp01((depth - deep[i].depth) / (deep[i - 1].depth - deep[i].depth)));
            return deep[^1].k;
        }

        // ---------------------------------------------------------------- the view
        int from = 1, to = 1; float mood = 1; float stars, day = .3f, rain; bool forced; Material mat; Camera cam; static readonly Dictionary<string, int> ids = new();
        static int Id(string n) { if (!ids.TryGetValue(n, out var i)) ids[n] = i = Shader.PropertyToID(n); return i; }
        static void V(string n, Vector3 v, float w = 0) => Shader.SetGlobalVector(Id(n), new Vector4(v.x, v.y, v.z, w));

        /// <summary>Move to the colours of another act (1 to 5, 6 = the ending) over some seconds. The view follows the game by itself; call this only to run ahead of it.</summary>
        public void Mood(int act, float seconds = 6) { act = act >= 6 ? 1 : Mathf.Clamp(act, 1, 5); forced = true; Go(act, seconds); }
        float speed = 1; void Go(int act, float seconds) { if (act == to) return; from = mood > .5f ? to : from; to = act; mood = seconds <= 0 ? 1 : 0; speed = 1 / Mathf.Max(seconds, .01f); }

        void Awake() { I = this; Make(); }
        void Make()
        {
            if (Light) return; Light = new GameObject("Sun").AddComponent<Light>(); Light.transform.SetParent(transform, false); Light.type = LightType.Directional; Light.shadows = LightShadows.Soft; Light.shadowStrength = 1; Light.intensity = 1; Light.shadowBias = .6f; Light.shadowNormalBias = .5f;
            mat = new Material(Refs.Shader("NLS/Sky")); RenderSettings.skybox = mat; RenderSettings.sun = Light; RenderSettings.ambientMode = AmbientMode.Flat; RenderSettings.fog = false; RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom; RenderSettings.reflectionIntensity = 0;
            void Tex(string id, string n, Texture none) { var t = Resources.Load<Texture2D>("Tex/" + n); Shader.SetGlobalTexture(id, t ? t : none); }
            Tex("_Noise", "noise", Texture2D.grayTexture); Tex("_Caustics", "caustics", Texture2D.blackTexture); Tex("_FoamTex", "foam", Texture2D.blackTexture); Tex("_WavesN", "waves_n", Texture2D.normalTexture);
            // Until the land has spoken there is nothing hot and nothing above the water.
            foreach (var n in new[] { "_HeatGlow", "_FieldA", "_FieldB", "_FieldC", "_Mirror" }) if (!Shader.GetGlobalTexture(n)) Shader.SetGlobalTexture(n, Texture2D.blackTexture);
            Lab.Push();
        }
        public void Begin(Game g) { Make(); cam = Camera.main; if (cam) cam.clearFlags = CameraClearFlags.Skybox; forced = false; from = to = Act(g); mood = 1; day = Clock(g); Frame(g, 0, 0); }
        public void OnEvents(Game g, List<Ev> evs) { }
        public void OnQuality(int tier) { Shader.SetGlobalFloat("_SkyFine", tier); quality = Mathf.Clamp(tier, 0, 3); }
        public void OnReset(Game g) { forced = false; from = to = Act(g); mood = 1; day = Clock(g); }
        int quality = 2;
        static int Act(Game g) => g.Phase is Phase.Ending or Phase.Credits || g.Act >= 6 ? 1 : Mathf.Clamp(g.Act, 1, 5);
        // The ending is a dawn that does not end.
        float Clock(Game g) => FixedDay >= 0 ? Mathf.Repeat(FixedDay, 1) : g.Phase is Phase.Ending or Phase.Credits ? .272f : Mathf.Repeat(g.Day, 1);

        public void Frame(Game g, float dt, float alpha)
        {
            if (!cam) cam = Camera.main; if (!forced) Go(Act(g), g.Phase == Phase.Title ? 0 : 6); else if (Act(g) == to) forced = false; mood = Mathf.Min(1, mood + dt * speed);
            float want = Clock(g), gap = Mathf.DeltaAngle(day * 360, want * 360) / 360; day = Mathf.Abs(gap) > .25f ? want : Mathf.Repeat(day + gap * (1 - Mathf.Exp(-dt * 8)), 1); if (dt <= 0) day = want; rain = Mathf.Lerp(rain, g.Rain, 1 - Mathf.Exp(-dt * .8f)); stars += dt * .004f;
            Shade(g, S(0, 1, mood), g.F != null ? g.F.SeaY : 0);
        }

        Key At(int act, Game g) => act == 5 ? g.Depth > .5f ? Deep(g.Depth) : Mix(Hour(script[2], .27f), Hour(script[0], .3f), .35f) : Hour(script[act - 1], day);
        void Shade(Game g, float m, float seaY)
        {
            var k = m >= 1 ? At(to, g) : Mix(At(from, g), At(to, g), m); bool under = Act(g) == 5 && g.Depth > .5f && mood > .4f; Under = under ? 1 : 0; float d = under ? .45f : to == 5 ? .275f : day;

            // The sun rises to the right, stands behind the viewer at noon and sets to the left, so mornings and evenings are lit from the far side and days are full of colour. The moon goes across the far side.
            float up = Mathf.Sin((d - .25f) * 2 * Mathf.PI), az = Mathf.Lerp(58, 302, Mathf.InverseLerp(.22f, .78f, d)) * Mathf.Deg2Rad, el = Mathf.Max(up * 54, 7.5f) * Mathf.Deg2Rad; var sun = new Vector3(Mathf.Sin(az) * Mathf.Cos(el), Mathf.Sin(el), Mathf.Cos(az) * Mathf.Cos(el));
            float n = Mathf.Repeat(d + .5f, 1), maz = Mathf.Lerp(-38, 42, Mathf.InverseLerp(.25f, .75f, n)) * Mathf.Deg2Rad, mel = (17 + 20 * Mathf.Sin(Mathf.InverseLerp(.25f, .75f, n) * Mathf.PI)) * Mathf.Deg2Rad; var moon = new Vector3(Mathf.Sin(maz) * Mathf.Cos(mel), Mathf.Sin(mel), Mathf.Cos(maz) * Mathf.Cos(mel));
            bool isNight = up < -.12f; Night = 1 - S(-.30f, .02f, up); float hand = isNight ? S(-.12f, -.24f, up) : S(-.12f, .02f, up); SunDir = isNight ? moon : sun;
            if (under) { SunDir = new Vector3(.24f, .94f, .24f).normalized; hand = 1; Night = 0; }
            // Rain: the light goes flat and grey, the air thickens.
            if (rain > .01f && !under) { float grey(Vector3 c) => c.x * .3f + c.y * .5f + c.z * .2f; Vector3 G(Vector3 c, float a, float b) => Vector3.Lerp(c, Vector3.one * grey(c), rain * a) * (1 - rain * b); k.Sun = G(k.Sun, .4f, .38f); k.Zenith = G(k.Zenith, .55f, .25f); k.Horizon = G(k.Horizon, .5f, .15f); k.Glow *= 1 - .7f * rain; k.CloudLit = G(k.CloudLit, .6f, .35f); k.CloudDark = G(k.CloudDark, .5f, .3f); k.Cover = Mathf.Lerp(k.Cover, .92f, rain * .8f); k.Density *= 1 + .8f * rain; k.Stars *= 1 - rain; k.Fog = k.Horizon; }
            k.Sun *= hand; Now = k; Light.transform.rotation = Quaternion.LookRotation(-SunDir); var lc = new Color(k.Sun.x, k.Sun.y, k.Sun.z); float top = Mathf.Max(lc.maxColorComponent, .02f); Light.color = (lc / top).gamma; Light.intensity = top; Light.shadows = Lab.On(Lab.Shadows) ? LightShadows.Soft : LightShadows.Hard;

            float t = Mathf.Repeat(Time.time, 7200); Shader.SetGlobalFloat(Id("_T"), t); Shader.SetGlobalFloat(Id("_SeaY"), seaY); Shader.SetGlobalFloat(Id("_Under"), Under);
            V("_SunDir", SunDir, 1 - Night); V("_SunCol", k.Sun, 1); V("_Zenith", k.Zenith, 1); V("_Horizon", k.Horizon, 1); V("_Ground", k.Ground, 1); V("_FogCol", k.Fog, k.FogMix); V("_SunGlow", k.Glow * hand, isNight ? 260 : 60); V("_CloudLit", k.CloudLit, 1); V("_CloudDark", k.CloudDark, 1); V("_SeaA", k.Shallow, 1); V("_SeaB", k.Deep, 1);
            V("_FogP", new Vector3(k.Density, k.Falloff, seaY), k.Shaft * .10f); V("_Look", new Vector3(k.Ambient, k.Rim, quality >= 2 ? 1.5f : 1.15f), quality); V("_SkyP", new Vector3(k.Stars, k.Cover, stars), isNight ? 1 : 0);
            float dp = under ? g.Depth : 0; V("_DeepP", new Vector3(Mathf.Clamp01(dp / 4000), under ? 1 : 0, under ? k.Shaft : 0), under ? 1 - S(200, 1800, dp) * .6f : 0);
            RenderSettings.ambientLight = Color.black;
        }
        void OnDestroy() { if (mat) DestroyImmediate(mat); if (I == this) I = null; }
    }
}
