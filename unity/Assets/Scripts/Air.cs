// The camera's side of the picture: film response, bloom, colour per act, light shafts in the haze and the shallow focus of a model photographed close.
// Both full-screen effects are handed to the renderer from here each frame, so no renderer asset has to list them.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;
using UnityEngine.Scripting;

namespace NLS
{
    [Preserve]
    public sealed class Air : MonoBehaviour, IView
    {
        public static Air I;
        /// <summary>Distance from the camera to what should be sharp. Below 0: worked out from where the camera looks.</summary>
        public float Focus = -1;
        /// <summary>Strength of the shallow focus, 0..1 (settings, cards and close-ups may change it).</summary>
        public float Tilt = .75f;
        /// <summary>Added exposure in stops, for flashes and fades. Goes back to 0 by itself.</summary>
        public float Flash;
        /// <summary>Off while another place is on screen that has its own light (the Inside).</summary>
        public bool Shafts = true;

        Volume vol; Bloom bloom; Tonemapping tone; Vignette vig; ColorAdjustments col; Camera cam; Material fog, tilt; Walk walk; Lens lens; int tier = 2; float focus = 80;
        static readonly int TiltId = Shader.PropertyToID("_Tilt");

        void Awake() { I = this; }
        void OnEnable() => RenderPipelineManager.beginCameraRendering += Hand; void OnDisable() => RenderPipelineManager.beginCameraRendering -= Hand;
        public void Begin(Game g)
        {
            cam = Camera.main; if (cam) { cam.allowHDR = true; cam.GetUniversalAdditionalCameraData().renderPostProcessing = true; }
            vol = gameObject.AddComponent<Volume>(); vol.isGlobal = true; vol.priority = 10; var p = ScriptableObject.CreateInstance<VolumeProfile>(); vol.profile = p;
            tone = p.Add<Tonemapping>(); tone.mode.Override(TonemappingMode.ACES); bloom = p.Add<Bloom>(); bloom.scatter.Override(.66f); bloom.tint.Override(new Color(1, .93f, .85f)); bloom.clamp.Override(40); bloom.intensity.Override(.5f); bloom.threshold.Override(1.1f); bloom.highQualityFiltering.Override(true);
            vig = p.Add<Vignette>(); vig.intensity.Override(.21f); vig.smoothness.Override(.55f); vig.color.Override(new Color(.02f, .03f, .06f)); col = p.Add<ColorAdjustments>(); col.postExposure.Override(0); col.contrast.Override(8); col.saturation.Override(6); col.colorFilter.Override(Color.white);
            fog = CoreUtils.CreateEngineMaterial(Refs.Shader("NLS/Fog")); tilt = CoreUtils.CreateEngineMaterial(Refs.Shader("NLS/PostTilt")); walk = new Walk { M = fog, renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing - 5 }; lens = new Lens { M = tilt, renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing - 1 }; walk.ConfigureInput(ScriptableRenderPassInput.Depth); lens.ConfigureInput(ScriptableRenderPassInput.Depth);
            OnQuality(tier); Frame(g, 0, 0);
        }
        public void OnEvents(Game g, List<Ev> evs) { } public void OnReset(Game g) { }
        public void OnQuality(int t) { tier = Mathf.Clamp(t, 0, 3); if (!bloom) return; bloom.highQualityFiltering.Override(tier >= 2); bloom.maxIterations.Override(tier == 0 ? 4 : 6); bloom.downscale.Override(tier == 0 ? BloomDownscaleMode.Quarter : BloomDownscaleMode.Half); }
        public void Frame(Game g, float dt, float alpha)
        {
            if (!cam) cam = Camera.main; if (!vol || !cam || !Sky.I) return; var k = Sky.I.Now; Flash = Mathf.MoveTowards(Flash, 0, dt * 3);
            tone.mode.Override(Lab.On(Lab.Aces) ? TonemappingMode.ACES : TonemappingMode.None); col.postExposure.Override(k.Ev + Flash); col.contrast.Override(k.Contrast); col.saturation.Override(k.Saturation);
            // Bloom looks at the light before exposure: at night, when the film is more sensitive, the same lantern has to count as brighter.
            bloom.intensity.Override(Lab.On(Lab.Bloom) ? .55f : 0); bloom.threshold.Override(2.6f * Mathf.Pow(2, .75f - k.Ev));      // above sunlit foam and cloud, below lava, sun and lanterns
            // What the camera looks at: the island's middle height along the line of sight.
            var t = cam.transform; float want = Focus; if (want <= 0) { float y = t.position.y - ((g.F != null ? g.F.SeaY : 0) + 2), dy = -t.forward.y; want = dy > .08f ? Mathf.Clamp(y / dy, 6, 260) : 90; } focus = dt <= 0 ? want : Mathf.Lerp(focus, want, 1 - Mathf.Exp(-dt * 6));
            Shader.SetGlobalVector(TiltId, new Vector4(focus, .26f, Tilt * (Sky.I.Under > .5f ? .6f : 1), .35f));
        }
        void Hand(ScriptableRenderContext _, Camera c)
        {
            if (c != cam || walk == null) return; var r = c.GetUniversalAdditionalCameraData().scriptableRenderer; if (r == null) return; bool under = Sky.I && Sky.I.Under > .5f;
            if (Shafts && Lab.On(Lab.Fog) && (tier >= 2 || under && tier == 1)) { walk.Div = tier >= 3 ? 2 : under ? 4 : 3; walk.Under = under; r.EnqueuePass(walk); } if (tier >= 2 && Tilt > .02f) r.EnqueuePass(lens);
        }
        void OnDestroy() { CoreUtils.Destroy(fog); CoreUtils.Destroy(tilt); if (vol && vol.profile) CoreUtils.Destroy(vol.profile); if (I == this) I = null; }

        // ---------------------------------------------------------------- the two effects
        class Data { public Material M; public TextureHandle Src; public int Pass; }
        static readonly Vector4 whole = new(1, 1, 0, 0);
        static void Step(RenderGraph g, string n, Material m, TextureHandle src, TextureHandle to, int p, UniversalResourceData res, bool shadow, bool add)
        {
            using var b = g.AddRasterRenderPass<Data>(n, out var d, "Air.cs", 0); d.M = m; d.Src = src; d.Pass = p; if (src.IsValid()) b.UseTexture(src); if (res.cameraDepthTexture.IsValid()) b.UseTexture(res.cameraDepthTexture); if (shadow && res.mainShadowsTexture.IsValid()) b.UseTexture(res.mainShadowsTexture); b.UseAllGlobalTextures(true); b.SetRenderAttachment(to, 0, add ? AccessFlags.ReadWrite : AccessFlags.Write);
            b.SetRenderFunc(static (Data q, RasterGraphContext x) => { if (q.Src.IsValid()) Blitter.BlitTexture(x.cmd, q.Src, whole, q.M, q.Pass); else Blitter.BlitTexture(x.cmd, whole, q.M, q.Pass); });
        }
        static TextureDesc Small(UniversalCameraData c, int div, GraphicsFormat f, string n) => new(Mathf.Max(8, c.cameraTargetDescriptor.width / div), Mathf.Max(8, c.cameraTargetDescriptor.height / div)) { format = f, filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = n };

        sealed class Walk : ScriptableRenderPass
        {
            public Material M; public int Div = 4; public bool Under;
            public override void RecordRenderGraph(RenderGraph g, ContextContainer f)
            {
                var res = f.Get<UniversalResourceData>(); if (!res.cameraDepthTexture.IsValid() || !Under && !res.mainShadowsTexture.IsValid()) return; var d = Small(f.Get<UniversalCameraData>(), Div, GraphicsFormat.R16G16_SFloat, "Shafts"); var a = g.CreateTexture(d); d.name = "Shafts soft"; var b = g.CreateTexture(d);
                Step(g, "Shafts walk", M, TextureHandle.nullHandle, a, 0, res, true, false); Step(g, "Shafts soften", M, a, b, 1, res, false, false); Step(g, "Shafts lay", M, b, res.activeColorTexture, 2, res, false, true);
            }
        }
        sealed class Lens : ScriptableRenderPass
        {
            public Material M;
            public override void RecordRenderGraph(RenderGraph g, ContextContainer f)
            {
                var res = f.Get<UniversalResourceData>(); if (!res.cameraDepthTexture.IsValid()) return; var d = Small(f.Get<UniversalCameraData>(), 2, GraphicsFormat.R16G16B16A16_SFloat, "Lens"); var a = g.CreateTexture(d); d.name = "Lens soft"; var b = g.CreateTexture(d);
                Step(g, "Lens halve", M, res.activeColorTexture, a, 0, res, false, false); Step(g, "Lens blur", M, a, b, 1, res, false, false); Step(g, "Lens mix", M, b, res.activeColorTexture, 2, res, false, true);
            }
        }
    }
}
