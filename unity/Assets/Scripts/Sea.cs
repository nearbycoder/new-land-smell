// The water: one sheet that reaches the horizon, the picture of the island upside down in it, warm pools inland, and specks adrift in the deep. All the looks are in Sea.shader.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Scripting;

namespace NLS
{
    [Preserve, DefaultExecutionOrder(500)]              // after the camera has moved, shaken and settled
    public sealed class Sea : MonoBehaviour, IView
    {
        public static Sea I;
        public const int Layer = 4, InsideLayer = 6, MirrorOnlyLayer = 7;
        /// <summary>0 glassy to 1 rough. The view sets it from act and rain; add to Gust for a moment of wind (an eruption, a canoe race).</summary>
        public float Wind = .3f, Gust;
        /// <summary>Height of the water's surface at a place, waves included: what boats, rafts and floating things ride on. Same sums as the shader.</summary>
        public static float Height(float x, float z)
        {
            if (I == null) return 0; float r = 0, t = Mathf.Repeat(Time.time, 7200);
            for (int i = 0; i < 6; i++) { var w = W[i]; float s = Mathf.Sin((x * w.x + z * w.y) * w.z + t * Mathf.Sqrt(w.z * 4.2f) + i * 1.7f + .6f * Mathf.Sin(x * .05f * (i + 1) + z * .04f)) * .5f + .5f; r += (s * s * 1.5f - .55f) * w.w; }
            float d = I.f == null ? 5 : I.seaY - I.f.Ground(x, z); return I.seaY + r * I.wave * Mathf.Clamp01(d * .42f + .12f);
        }
        static readonly Vector4[] W = { new(.93f, .37f, .30f, .34f), new(-.42f, .91f, .47f, .24f), new(.71f, -.70f, .73f, .17f), new(-.88f, -.47f, 1.05f, .11f), new(.20f, .98f, 1.55f, .08f), new(.99f, -.12f, 2.15f, .06f) };

        Field f; float seaY, wave = .2f, open = 12; int tier = 2; Material sea, pool, snow; MeshRenderer seaR, poolR, snowR; Camera eye, mir; RenderTexture rt; int row; bool pools, seen; float wind = .3f;
        static readonly int Mirror = Shader.PropertyToID("_Mirror"), MirrorOn = Shader.PropertyToID("_MirrorOn"), SeaP = Shader.PropertyToID("_SeaP");
        readonly UniversalRenderPipeline.SingleCameraRequest rq = new();

        void Awake() { I = this; }
        public void Begin(Game g)
        {
            f = g.F; seaY = f.SeaY; eye = Camera.main;
            sea = new Material(Refs.Shader("NLS/Sea")) { name = "Sea" }; pool = new Material(sea) { name = "Pool" }; pool.EnableKeyword("_POOL"); snow = new Material(Refs.Shader("NLS/PostSnow")) { name = "Snow" };
            seaR = Make("Water", null, sea); poolR = Make("Pools", Grid(128, 128, 128, 64), pool); snowR = Make("Specks", Quads(1100), snow); poolR.enabled = snowR.enabled = false;
            Shader.SetGlobalFloat(MirrorOn, 0); Look(g); OnQuality(tier);
        }
        public void OnReset(Game g) { f = g.F; Look(g); pools = false; }
        public void OnEvents(Game g, List<Ev> evs) { foreach (var e in evs) if (e.K is EvKind.Erupt or EvKind.Breakthrough) Gust = Mathf.Min(1, Gust + .25f + .3f * e.A); else if (e.K is EvKind.ActStart or EvKind.Wake) Look(g); }
        public void OnQuality(int t)
        {
            tier = Mathf.Clamp(t, 0, 3); if (!sea) return; Set(sea, "_LITE", tier == 0 || UniversalRenderPipeline.asset is { supportsCameraOpaqueTexture: false }); Set(pool, "_LITE", tier == 0 || UniversalRenderPipeline.asset is { supportsCameraOpaqueTexture: false });
            var mf = seaR.GetComponent<MeshFilter>(); if (mf.sharedMesh) Destroy0(mf.sharedMesh); mf.sharedMesh = Horizon(new[] { 90, 140, 190, 230 }[tier]); if (rt) { rt.Release(); Destroy0(rt); rt = null; }
        }
        static void Set(Material m, string k, bool on) { if (on) m.EnableKeyword(k); else m.DisableKeyword(k); }
        static void Destroy0(Object o) { if (Application.isPlaying) Destroy(o); else DestroyImmediate(o); }
        // The open sea is as deep as the edge of the field.
        void Look(Game g) { float s = 0; int n = Field.N; for (int i = 0; i < n; i += 4) s += f.H[i] + f.H[(n - 1) * n + i] + f.H[i * n] + f.H[i * n + n - 1]; open = Mathf.Clamp(f.SeaY - s / n, 6, 60); }

        public void Frame(Game g, float dt, float alpha)
        {
            f = g.F; seaY = f.SeaY; Gust = Mathf.Max(0, Gust - dt * .25f); float w = Mathf.Clamp01(Wind * new[] { .8f, .8f, 1.1f, .9f, 1.7f, .8f }[Mathf.Clamp(g.Act, 0, 5)] + g.Rain * .3f + Gust * .5f); wind = Mathf.Lerp(wind, w, 1 - Mathf.Exp(-dt * 1.2f)); if (dt <= 0) wind = w;
            wave = .16f + .34f * wind; Shader.SetGlobalVector(SeaP, new Vector4(wave, wind, open, g.Rain * .08f));
            bool under = Sky.I && Sky.I.Under > .5f; seaR.enabled = !under || g.Depth < 1800; seaR.transform.position = Vector3.zero; snowR.enabled = under && tier > 0;
            // Look for standing water a few rows at a time.
            for (int k = 0; k < 8; k++) { int z = row * Field.N; for (int x = 0; x < Field.N; x += 2) if (f.Pool[z + x] > .03f) { seen = true; break; } if (++row >= Field.N) { row = 0; pools = seen; seen = false; } }
            poolR.enabled = (pools || seen) && !under;
        }
        void LateUpdate() { if (!eye) eye = Camera.main; if (eye) Reflect(eye); }

        /// <summary>Takes the picture in the water for this camera: a second camera under the surface, looking up at the same island. Called after everything has moved.</summary>
        public void Reflect(Camera cam)
        {
            bool on = tier > 0 && Lab.On(Lab.Mirror) && cam.isActiveAndEnabled && cam.transform.position.y > seaY + .3f && cam.transform.position.y < seaY + 400 && (!Sky.I || Sky.I.Under < .5f); Shader.SetGlobalFloat(MirrorOn, on ? 1 : 0); if (!on) return;
            if (!mir)
            {
                mir = new GameObject("Mirror").AddComponent<Camera>(); mir.transform.SetParent(transform, false); mir.enabled = false; mir.clearFlags = CameraClearFlags.Skybox; mir.allowHDR = true; mir.allowMSAA = false; mir.cullingMask = ~(1 << Layer | 1 << 5 | 1 << InsideLayer) | 1 << MirrorOnlyLayer;
                var u = mir.GetUniversalAdditionalCameraData(); u.renderPostProcessing = false; u.renderShadows = false; u.antialiasing = AntialiasingMode.None; u.requiresColorOption = CameraOverrideOption.Off; u.requiresDepthOption = CameraOverrideOption.Off; if (UniversalRenderPipeline.asset && UniversalRenderPipeline.asset.rendererDataList.Length > 1) u.SetRenderer(1);
            }
            int pw = cam.targetTexture ? cam.targetTexture.width : cam.pixelWidth, ph = cam.targetTexture ? cam.targetTexture.height : cam.pixelHeight, k = tier >= 2 ? 2 : 3, w = Mathf.Clamp(pw / k, 64, 1280), h = Mathf.Clamp(ph / k, 64, 900);
            if (!rt || rt.width != w || rt.height != h)
            {
                if (rt) { rt.Release(); Destroy0(rt); } bool small = SystemInfo.IsFormatSupported(GraphicsFormat.B10G11R11_UFloatPack32, GraphicsFormatUsage.Render | GraphicsFormatUsage.Linear);
                rt = new RenderTexture(w, h, 24, small ? RenderTextureFormat.RGB111110Float : RenderTextureFormat.ARGBHalf) { name = "Mirror", useMipMap = true, autoGenerateMips = true, filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp }; rt.Create();
            }
            Vector3 p = cam.transform.position; static Vector3 M(Vector3 v) => new(v.x, -v.y, v.z); mir.transform.SetPositionAndRotation(new Vector3(p.x, 2 * seaY - p.y, p.z), Quaternion.LookRotation(M(cam.transform.forward), M(cam.transform.up)));
            mir.fieldOfView = cam.fieldOfView; mir.aspect = (float)pw / ph; mir.nearClipPlane = cam.nearClipPlane; mir.farClipPlane = cam.farClipPlane; mir.ResetProjectionMatrix();
            // Cut everything below the water off, exactly at the surface, or the seabed would stand in the reflection.
            var v2 = mir.worldToCameraMatrix; Vector3 n = v2.MultiplyVector(Vector3.up).normalized, o = v2.MultiplyPoint(new Vector3(p.x, seaY - .06f, p.z)); mir.projectionMatrix = mir.CalculateObliqueMatrix(new Vector4(n.x, n.y, n.z, -Vector3.Dot(o, n)));
            float lod = QualitySettings.lodBias; QualitySettings.lodBias = lod * .5f; rq.destination = rt; if (RenderPipeline.SupportsRenderRequest(mir, rq)) RenderPipeline.SubmitRenderRequest(mir, rq); else { mir.targetTexture = rt; mir.Render(); mir.targetTexture = null; } QualitySettings.lodBias = lod;
            Shader.SetGlobalTexture(Mirror, rt);
        }

        // ---------------------------------------------------------------- meshes
        MeshRenderer Make(string n, Mesh m, Material mat)
        {
            var o = new GameObject(n) { layer = Layer }; o.transform.SetParent(transform, false); o.AddComponent<MeshFilter>().sharedMesh = m; var r = o.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; return r;
        }
        static Mesh Grid(int nx, int nz, float size, float half) => Net(nx, nz, i => i / (float)nx * size - half);
        /// <summary>Close-set lines over the diorama, then wider and wider steps out past the horizon.</summary>
        static Mesh Horizon(int inner) { int outer = 22, n = inner + outer * 2; const float r = 84; return Net(n, n, i => { float s = i - n * .5f, a = Mathf.Abs(s), h = inner * .5f; return Mathf.Sign(s) * (a <= h ? a / h * r : r + (Mathf.Pow(1.29f, a - h) - 1) * 24); }); }
        static Mesh Net(int nx, int nz, System.Func<int, float> at)
        {
            var v = new Vector3[(nx + 1) * (nz + 1)]; var t = new int[nx * nz * 6]; for (int z = 0, i = 0; z <= nz; z++) for (int x = 0; x <= nx; x++) v[i++] = new Vector3(at(x), 0, at(z));
            for (int z = 0, i = 0; z < nz; z++) for (int x = 0; x < nx; x++) { int a = z * (nx + 1) + x, b = a + nx + 1; t[i++] = a; t[i++] = b; t[i++] = a + 1; t[i++] = a + 1; t[i++] = b; t[i++] = b + 1; }
            return new Mesh { name = "Net", indexFormat = v.Length > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16, vertices = v, triangles = t, bounds = new Bounds(Vector3.zero, Vector3.one * 20000) };
        }
        static Mesh Quads(int n)
        {
            var v = new Vector3[n * 4]; var u = new Vector2[n * 4]; var r = new List<Vector4>(n * 4); var t = new int[n * 6]; var rnd = new Random01(77);
            for (int i = 0; i < n; i++) { var p = new Vector3(rnd.Next(), rnd.Next(), rnd.Next()); var q = new Vector4(rnd.Next(), rnd.Next(), rnd.Next(), rnd.Next()); for (int k = 0; k < 4; k++) { v[i * 4 + k] = p; u[i * 4 + k] = new Vector2(k & 1, k >> 1); r.Add(q); } int a = i * 4, b = i * 6; t[b] = a; t[b + 1] = a + 2; t[b + 2] = a + 1; t[b + 3] = a + 1; t[b + 4] = a + 2; t[b + 5] = a + 3; }
            var m = new Mesh { name = "Specks", vertices = v, uv = u, triangles = t, bounds = new Bounds(Vector3.zero, Vector3.one * 20000) }; m.SetUVs(1, r); return m;
        }
        void OnDestroy() { if (rt) rt.Release(); foreach (var m in new[] { sea, pool, snow }) if (m) Destroy0(m); if (I == this) I = null; }
    }
}
