// The sea, seen from above and from below, and the warm pools inland (_POOL). One surface does everything: what lies under it, what stands over it, and what the shore does to it.
//   _LITE : no copy of the picture behind the water (Low), so it is laid over the bottom with alpha instead of bending it
Shader "NLS/Sea"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-100" "IgnoreProjector"="True" }
        Pass
        {
            Name "Sea" Tags { "LightMode"="UniversalForward" } Blend One OneMinusSrcAlpha ZWrite On Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_local _ _LITE
            #pragma multi_compile_local _ _POOL
            #include "Nls.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            TEXTURE2D(_FoamTex); TEXTURE2D(_WavesN);
            struct V { float4 cs : SV_POSITION; float4 ws : TEXCOORD0; float4 up : TEXCOORD1; }; // ws.w: distance along the view axis; up.x: height of the wave, y: depth of a pool, z: how far out

            // Six long waves. Each: direction, length, share of the height
            static const float4 W[6] = { float4(.93, .37, .30, .34), float4(-.42, .91, .47, .24), float4(.71, -.70, .73, .17), float4(-.88, -.47, 1.05, .11), float4(.20, .98, 1.55, .08), float4(.99, -.12, 2.15, .06) };
            float3 Waves(float2 p, float fine) // height, slope x, slope z
            {
                float3 r = 0; [unroll] for (int i = 0; i < 6; i++) { float k = W[i].z, a = W[i].w*(i < 3 ? 1 : fine); float s, c; sincos(dot(p, W[i].xy)*k+_T*sqrt(k*4.2)+i*1.7+.6*sin(p.x*.05*(i+1)+p.y*.04), s, c); float q = s*.5+.5; r += float3((q*q*1.5-.55)*a, W[i].xy*(1.5*q*c*k*a)); } return r;
            }
            float Ground0(float2 xz) { return SAMPLE_TEXTURE2D_LOD(_FieldA, sampler_LinearClamp, FieldUV(xz), 0).r; }
            // 0 over the diorama, 1 out at sea, with a wandering border so that the square of the field never shows
            float Outside(float2 p) { float2 a = abs(p); float r = sqrt(sqrt(dot(a*a, a*a))); return smoothstep(46, 63, r+(NoiseLod(p*.011, 0).r-.5)*16); }

            V vert(float3 p : POSITION)
            {
                V o; float3 ws = p; o.up = 0;
            #if _POOL
                float2 u = FieldUV(p.xz), e = float2(1.0/128, 0); float best = -999; 
                float2 off[5] = { float2(0, 0), e.xy, -e.xy, e.yx, -e.yx }; for (int i = 0; i < 5; i++) { float w = SAMPLE_TEXTURE2D_LOD(_FieldB, sampler_PointClamp, u+off[i], 0).a*4; float h = SAMPLE_TEXTURE2D_LOD(_FieldA, sampler_PointClamp, u+off[i], 0).r; if (w > .02) best = max(best, h+w); }
                ws.y = best < -900 ? -200 : best; o.up.y = best;
            #else
                float far = Outside(p.xz), d = _SeaY-Ground0(p.xz), r = length(p.xz); float3 w = Waves(p.xz, 1-smoothstep(70, 140, r)); float calm = lerp(saturate(d*.42+.12), 1, far)*(1-smoothstep(150, 420, r)); ws.y = _SeaY+w.x*_SeaP.x*calm; o.up = float4(w.x*calm, 0, far, calm);
            #endif
                o.ws.xyz = ws; o.cs = TransformWorldToHClip(ws); o.ws.w = -TransformWorldToView(ws).z;
                // The horizon lies far behind the end of the camera's range: hold it at the end instead of cutting it off.
            #if UNITY_REVERSED_Z
                o.cs.z = max(o.cs.z, o.cs.w*1e-6);
            #else
                o.cs.z = min(o.cs.z, o.cs.w*(1-1e-6));
            #endif
                return o;
            }
            float Eye(float2 uv) { return LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams); }

            half4 frag(V i) : SV_Target
            {
                float3 ws = i.ws.xyz, v = _WorldSpaceCameraPos-ws; float dist = length(v); v /= dist; bool below = _WorldSpaceCameraPos.y < _SeaY-.05; float2 p = ws.xz, scr = GetNormalizedScreenSpaceUV(i.cs); float near = exp(-dist*.0065);
                float4 A = SAMPLE_TEXTURE2D_LOD(_FieldA, sampler_LinearClamp, FieldUV(p), 0), B = SAMPLE_TEXTURE2D_LOD(_FieldB, sampler_LinearClamp, FieldUV(p), 0);
            #if _POOL
                float depth = ws.y-A.r, far = 0; clip(min(depth-.015, B.a*4-.004)); float shore = depth*1.6; half3 hot = LavaLight(ws, half3(0, 1, 0)); half warm = 1;
                half3 n1 = SAMPLE_TEXTURE2D(_WavesN, sampler_LinearRepeat, p*.21+_T*float2(.012, .008)).rgb*2-1, n2 = SAMPLE_TEXTURE2D(_WavesN, sampler_LinearRepeat, p.yx*.37-_T*float2(.010, .015)).rgb*2-1; half2 g = (n1.rg+n2.rg)*.055*_LabA.y; half rough = .10; float3 n = normalize(float3(-g.x, 1, -g.y));
                half3 sigma = half3(1.5, .55, .60), shallow = half3(.16, .62, .60), deepc = half3(.05, .40, .44); float body = 1;
            #else
                float far = i.up.z, depth = _SeaY-A.r; clip(depth+.45+far*9); depth = lerp(depth, max(depth, _SeaP.z), far);
                // How far it is to the shore: depth over steepness. The steepness is read a little way off, so one stone does not make a ring of its own.
                float2 e = float2(1.6, 0); float gx = Ground0(p+e.xy)-Ground0(p-e.xy), gz = Ground0(p+e.yx)-Ground0(p-e.yx); float steep = length(float2(gx, gz))/3.2; float shore = max(depth, 0)/max(steep, .16)+far*40;
                half3 heat = SAMPLE_TEXTURE2D_LOD(_HeatGlow, sampler_LinearClamp, FieldUV(p), 0).rgb*(1-far); half warm = saturate(Luma(heat)*2.2);
                // Slopes: the long waves again, exactly, then three sheets of ripples that slide over each other
                float3 w = Waves(p, near); float hs = _SeaP.x*lerp(.35, 1, i.up.w)*lerp(.45, 1, near); half2 g = w.yz*hs;
                half3 n1 = SAMPLE_TEXTURE2D(_WavesN, sampler_LinearRepeat, p*.043+_T*float2(.010, .006)).rgb*2-1, n2 = SAMPLE_TEXTURE2D(_WavesN, sampler_LinearRepeat, float2(p.y, -p.x)*.107+_T*float2(-.012, .016)).rgb*2-1, n3 = SAMPLE_TEXTURE2D(_WavesN, sampler_LinearRepeat, p*.29+_T*float2(.031, -.027)).rgb*2-1;
                half ripple = (.6+.9*_SeaP.y)*(1+1.6*warm)*_LabA.y; g += (n1.rg*.10+half2(-n2.g, n2.r)*.085+n3.rg*.05*near)*ripple*lerp(.45, 1, saturate(depth*.5+.15));
                float3 n = normalize(float3(-g.x, 1, -g.y)); half rough = saturate(lerp(.24, .085, near)+.10*_SeaP.y+.28*warm+_SeaP.w); rough = lerp(.4, rough, _LabA.z);
                half3 sigma = half3(.62, .155, .125), shallow = _SeaA.rgb, deepc = _SeaB.rgb; float body = 1;
            #endif
                half sh = Shadow(ws); half3 sun = _SunCol.rgb*sh, sky = _Zenith.rgb*.75+_Horizon.rgb*.45;

                if (below)
                {   // From below: the whole sky squeezed into a bright round window, and outside it a mirror of the dark
                    float3 q = float3(n.x*2.2, -1, n.z*2.2); q = normalize(q); float c1 = saturate(dot(-v, -q)), k = 1-1.77*(1-c1*c1); half win = smoothstep(-.05, .22, k); half2 cz = SAMPLE_TEXTURE2D(_Caustics, sampler_LinearRepeat, p*.06+g*.5+_T*.011).rr; cz.y = SAMPLE_TEXTURE2D(_Caustics, sampler_LinearRepeat, p.yx*.085-_T*.013).r;
                    float3 d = refract(-v, q, 1.33); half3 light = _FogCol.rgb*2.4+_SunCol.rgb*(.28+pow(saturate(dot(normalize(d+1e-4), _SunDir.xyz)), 40)*5+min(cz.x, cz.y)*2.2); half3 c = lerp(DeepWater(reflect(-v, q))*1.1, light, win); return half4(Haze(c, ws), 1)*_DeepP.w;
                }

                // ---- what lies under it
                half3 inside = lerp(shallow, deepc, saturate(1-exp(-depth*.34)))*(sun*.34*saturate(_SunDir.y*1.4+.25)+sky*.75);
                half murk = NoiseLod(p*.018+_T*.003, 0).r; inside *= .92+.16*murk; float path = max(depth, 0)/max(v.y, .3);
            #if _LITE
                half3 t = exp(-path*sigma*body); half see = t.g*(1-far); half3 under = inside*(1-see);
            #else
                float2 bend = mul((float3x3)UNITY_MATRIX_V, float3(n.x, 0, n.z)).xy*saturate(depth*.7)*.9/(dist*.08+1.5); float z0 = i.ws.w, z1 = Eye(scr+bend); if (z1 < z0) { bend = 0; z1 = Eye(scr); }
                path = min(max(z1-z0, 0)*dist/max(z0, .01), 60)+far*60; half3 t = exp(-path*sigma*body); half see = 0; half3 behind = SampleSceneColor(scr+bend); half3 under = lerp(inside, behind*lerp(half3(1, 1, 1), shallow*1.6+.2, saturate(path*.12)), t);
            #endif

                // ---- what stands over it
                float nv = saturate(dot(n, v)); float3 r = reflect(-v, n); r.y = abs(r.y)+.004; half F = .02+.98*pow(1-max(nv, .05), 5); F = lerp(F, min(F, .62), 1-near*.5)*(1-rough*.35); half3 over = SkyBase(normalize(float3(r.x, r.y*1.5+.07, r.z)));  // a little higher in the sky than the true mirror: deeper blue, less milk
            #if !_POOL
                if (_MirrorOn > .5 && _LabB.z > .5)
                {   // the camera under the sea was turned over, not mirrored, so its picture is read right to left
                    float2 m = float2(1-scr.x, scr.y)+mul((float3x3)UNITY_MATRIX_V, float3(n.x, 0, n.z)).xy*float2(-.55, .9)*(.16+3.2/(dist+14)); over = SAMPLE_TEXTURE2D_LOD(_Mirror, sampler_LinearClamp, clamp(m, .002, .998), rough*7-.3).rgb; F = saturate(F*1.2+.06);
                }
            #endif
                half3 c = lerp(under, over, F);

                // ---- light on it and through it
                float3 h = normalize(v+_SunDir.xyz); float nh = saturate(dot(n, h)), a2 = rough*rough; a2 *= a2; float D = nh*nh*(a2-1)+1.00001; half sp = min(a2/(D*D)*.05/max(.1, nv), 14)*F*(3.2+2*(1-_SunDir.w)*2); c += sun*sp/(1+sp*1.25);  // rolled off: a path of light, never a white sheet
            #if !_POOL
                if (_Look.w > .5)
                {   // glints: single facets that flash for a moment
                    half3 q1 = SAMPLE_TEXTURE2D(_WavesN, sampler_LinearRepeat, p*.61+_T*.05).rgb*2-1, q2 = SAMPLE_TEXTURE2D(_WavesN, sampler_LinearRepeat, p.yx*.83-_T*.043).rgb*2-1; float3 m = normalize(n+float3(q1.r+q2.g, 0, q1.g+q2.r)*.34*_LabA.y); float s = pow(saturate(dot(m, h)), 700); c += sun*s*9*near;
                }
                {
                    // the crests let the sun through, green
                    half lit = pow(saturate(dot(-v.xz, _SunDir.xz)*.5+.5), 2); half crest = saturate(i.up.x*1.5+.12+dot(g, _SunDir.xz)*.9); c += shallow*half3(.75, 1.15, .8)*sun*crest*(.12+.5*lit)*_LabB.y*(1-F)*(1-far*.4);
                    // lava under water lights it from inside, and hot ground close by lies on it as a red sheen
                    half4 hg = SAMPLE_TEXTURE2D_LOD(_HeatGlow, sampler_LinearClamp, FieldUV(p+n.xz*3), 0); half sunk = saturate((_SeaY-hg.a)*.8); c += hg.rgb*(1-far)*(sunk*exp(-max(depth, 0)*.16)*half3(1, .55, .32)*1.1+(1-sunk)*.10*(1-F));
                }

                // ---- foam: lines that walk to the shore and break up into lace, a seam where water meets rock, caps far out
                float lines = 0, wob = NoiseLod(p*.045, 0).r*5+NoiseLod(p*.17, 0).g*1.4; float ph = shore*1.25+wob-_T*.85; float s1 = frac(ph*.15915494), runs = smoothstep(.62, .93, s1)*smoothstep(1, .965, s1); lines = runs*exp(-shore*.20)*smoothstep(.15, 1.2, shore);
                float seam = exp(-shore*2.1)*(.75+.25*sin(_T*1.1+wob*2)), wash = exp(-shore*.55)*.42*(.6+.4*sin(_T*.85-shore*1.25-wob+1.2)); float caps = smoothstep(.66-.20*_SeaP.y, .92, NoiseLod(p*.021+_T*float2(.004, .002), 0).g)*smoothstep(.10, .42, i.up.x+n1.b*.12-.1)*(.25+.75*_SeaP.y)*smoothstep(3, 9, depth)*.55;
                half4 f1 = SAMPLE_TEXTURE2D(_FoamTex, sampler_LinearRepeat, p*.115+n.xz*.10+_T*float2(.006, .004)), f2 = SAMPLE_TEXTURE2D(_FoamTex, sampler_LinearRepeat, p.yx*.27-_T*.008); half lace = saturate(f1.a*1.1+f2.a*.45), bub = f2.g;
                float amt = saturate(seam+lines*1.25+wash+caps+warm*.12*exp(-shore*.4)); half foam = saturate(smoothstep(1-amt*1.05, 1.22-amt*.75, lace*.72+bub*.28)*(.35+.65*amt)+smoothstep(.5, 1.2, amt)*.8);
                half3 fc = half3(.90, .95, .95)*(sun*(.35+.55*saturate(_SunDir.y))+sky*.85)+heat*.5; c = lerp(c, fc, foam*.92); see *= 1-foam*.92;
            #else
                half edge = exp(-depth*14); c = lerp(c, half3(.8, .9, .85)*(sun*.5+sky*.8), edge*.35); c += hot*.05;
            #endif
                half al = 1-see*(1-F); return half4(lerp(c, Haze(c, ws), 1), al);
            }
            ENDHLSL
        }
    }
}
