// The ground and the lava on it. One height field, eight skins of rock, sand and green chosen per pixel, and molten rock over the top.
Shader "NLS/Land"
{
    Properties { _Fine("Full quality", Float) = 1 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry-10" }
        HLSLINCLUDE
        #pragma target 3.5
        #include "Nls.hlsl"
        #include "Lava.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float _Fine;
        CBUFFER_END
        float4 _Swell;                          // the ground rises while pressure builds: x z of the vent, height, radius squared

        // Smooth reading of the field: four bilinear looks make a cubic curve through the cells, so no cell ever shows.
        void CubicAt(float2 uv, out float4 q, out float2 g)
        {
            float2 p = uv*256-.5, i = floor(p), f = p-i, f2 = f*f, f3 = f2*f, w0 = (1-f)*(1-f)*(1-f)/6, w1 = (4-6*f2+3*f3)/6, w3 = f3/6; g = w0+w1;
            q = float4(i-.5+w1/g, i+1.5+w3/(1-g))/256;
        }
        #define CUBIC(T, uv) CubicOf(TEXTURE2D_ARGS(T, sampler_LinearClamp), uv)
        float4 CubicOf(TEXTURE2D_PARAM(tex, smp), float2 uv)
        {
            float4 q; float2 g; CubicAt(uv, q, g);
            return lerp(lerp(SAMPLE_TEXTURE2D_LOD(tex, smp, q.zw, 0), SAMPLE_TEXTURE2D_LOD(tex, smp, q.xw, 0), g.x), lerp(SAMPLE_TEXTURE2D_LOD(tex, smp, q.zy, 0), SAMPLE_TEXTURE2D_LOD(tex, smp, q.xy, 0), g.x), g.y);
        }
        float Beyond(float2 xz) { float2 a = abs(xz)-64; return max(a.x, a.y); }       // > 0 outside the field: the seabed or the mainland simply goes on there
        float3 Lift(float3 ws)
        {
            float2 uv = FieldUV(ws.xz); float4 a = CUBIC(_FieldA, clamp(uv, .002, .998)); float h = a.x+a.y, d = Beyond(ws.xz);
            if (d > 0)
            {
                float n = SAMPLE_TEXTURE2D_LOD(_Noise, sampler_LinearRepeat, ws.xz*.0047, 0).r, m = SAMPLE_TEXTURE2D_LOD(_Noise, sampler_LinearRepeat, ws.xz*.019, 0).r, dry = smoothstep(-.6, 1.6, a.x-_SeaY), k = saturate(d*.03);
                h += dry*((n-.36)*46*k+(m-.5)*9*saturate(d*.08))+(1-dry)*((m-.5)*3-6*k)*saturate(d*.05);
            }
            float2 s = ws.xz-_Swell.xy; h += _Swell.z*exp(-dot(s, s)/max(_Swell.w, .01)); return float3(ws.x, h, ws.z);
        }
        half3 Up(float2 xz) { float2 g = SAMPLE_TEXTURE2D_LOD(_FieldG, sampler_LinearClamp, FieldUV(xz), 0).rg; return normalize(half3(-g.x, 1, -g.y)); }
        ENDHLSL

        Pass
        {
            Name "ForwardLit" Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            TEXTURE2D_ARRAY(_LandA); TEXTURE2D_ARRAY(_LandN); SAMPLER(sampler_LandA);
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; };
            V vert(float3 p : POSITION) { V o; o.ws = Lift(TransformObjectToWorld(p)); o.cs = TransformWorldToHClip(o.ws); return o; }

            //                               pahoehoe  aa  basalt sand soil turf litter coral
            static const float TILE[8] =    { 5.6,    4.6,  7.0,  3.4, 3.8, 3.9, 3.6,  5.5 };
            static const half  RISE[8] =    { 1.0,    1.35, 1.0,  .7,  .8,  .85, .9,   .9 };
            struct Skin { half4 a, b; };
            // Two looks at the same picture at far-apart places, mixed where a slow noise says so: it never repeats, and costs two looks instead of nine.
            Skin Look(int k, float2 u, float2 dx, float2 dy, float slow)
            {
                float t = _Fine > .5 ? slow*9+k*.37 : 0, i = floor(t), f = t-i; float s = 1/TILE[k]; u *= s; dx *= s; dy *= s; float2 o0 = sin(float2(3.1, 7.7)*(i+k*3)), o1 = sin(float2(3.1, 7.7)*(i+1+k*3)); Skin r;
                r.a = SAMPLE_TEXTURE2D_ARRAY_GRAD(_LandA, sampler_LandA, u+o0, k, dx, dy); r.b = SAMPLE_TEXTURE2D_ARRAY_GRAD(_LandN, sampler_LandA, u+o0, k, dx, dy);
                [branch] if (f > .22)
                {
                    half4 a = SAMPLE_TEXTURE2D_ARRAY_GRAD(_LandA, sampler_LandA, u+o1, k, dx, dy), b = SAMPLE_TEXTURE2D_ARRAY_GRAD(_LandN, sampler_LandA, u+o1, k, dx, dy);
                    half m = smoothstep(.40, .60, f+(b.a-r.b.a)*.35); m *= smoothstep(.22, .30, f); r.a = lerp(r.a, a, m); r.b = lerp(r.b, b, m);
                }
                return r;
            }

            half4 frag(V i) : SV_Target
            {
                float3 ws = i.ws; float2 xz = ws.xz, uv = FieldUV(xz); float3 v = normalize(_WorldSpaceCameraPos-ws); float t = _T, out0 = Beyond(xz); float2 cuv = clamp(uv, .002, .998);
                float4 A = CUBIC(_FieldA, cuv), G = CUBIC(_FieldG, cuv);
                half4 n0 = Noise(xz/61), n1 = Noise(xz/14.3+.31), n2 = Noise(xz/4.1); half2 wob = half2(n1.g, n2.r)-.5;
                half4 B = SAMPLE_TEXTURE2D(_FieldB, sampler_LinearClamp, cuv+wob*.006), C = SAMPLE_TEXTURE2D(_FieldC, sampler_LinearClamp, cuv+wob*.005);
                float2 s0 = xz-_Swell.xy; half3 N = normalize(half3(-G.x, 1, -G.y)); if (out0 > 0) { float3 e = cross(ddy(ws), ddx(ws)); e *= sign(e.y+1e-6); N = normalize(e); }
                half up = N.y, slope = 1-up; float above = ws.y-_SeaY; half rag = (n1.g-.5)+(n2.g-.5)*.6;    // the ragged edge every border gets

                // ---- what lies here
                half life = B.r, wet = B.g, ash = B.b, pool = B.a*4;
                half cover = smoothstep(.012, .07, A.y+rag*.05)*step(out0, 0), heat = saturate(max(A.z, cover*G.a)), fresh = saturate(max(A.w, cover));
                half dry = smoothstep(-.35, .15, above+rag*.25), young = smoothstep(.22, .55, fresh+rag*.55);
                half steep = smoothstep(.17, .30, slope+rag*.16+(n0.r-.5)*.10);
                half4 wa = half4(1, 0, 0, 0), wb = 0; half m;
                #define PAINT(W, c, mm) m = mm; wa *= 1-m; wb *= 1-m; W.c += m
                PAINT(wa, z, (1-young)*smoothstep(.46, .56, n0.r+rag*.30)*.96);
                PAINT(wa, y, saturate(steep*.95+(1-young)*smoothstep(.60, .68, n0.g+rag*.35))*(1-.75*young));
                half glass = smoothstep(.35, .65, C.r+rag*.5), pumice = smoothstep(.35, .65, C.g+rag*.5), old = smoothstep(.35, .65, C.a+rag*.4);
                PAINT(wa, x, glass); PAINT(wa, y, pumice);
                PAINT(wb, w, old*smoothstep(.12, .26, slope+rag*.12+saturate(-above*.02)*.1+(n0.b-.5)*.10));
                PAINT(wa, w, old*(1-smoothstep(.12, .26, slope+rag*.12+(n0.b-.5)*.10))*smoothstep(3.5, 1.2, above+rag*3));
                half tide = smoothstep(.62, .30, above+rag*.55)*smoothstep(-3.2, -.7, above+rag)*(1-smoothstep(.10, .20, slope+rag*.10));
                PAINT(wa, w, max(tide*(1-young), smoothstep(.32, .60, C.b+rag*.5)*(1-steep*.8)));
                half grow = dry*(1-cover)*(1-ash*.6), green = life+rag*.34-steep*.16;
                PAINT(wb, x, grow*smoothstep(.09, .16, green)); PAINT(wb, y, grow*smoothstep(.20, .27, green)*(1-steep*.75)); PAINT(wb, z, grow*smoothstep(.60, .70, life+rag*.45+(n0.a-.5)*.1)*(1-steep*.8)*smoothstep(.36, .52, n0.g+.12*life+rag*.4));
                // the two that matter most here
                int k0 = 0, k1 = 0; half m0 = -1, m1 = -1; [unroll] for (int k = 0; k < 8; k++) { half w = k < 4 ? wa[k & 3] : wb[k & 3]; if (w > m0) { m1 = m0; k1 = k0; m0 = w; k0 = k; } else if (w > m1) { m1 = w; k1 = k; } }

                // ---- look at them: from above, or from the side on cliffs
                half side = step(.52, slope*1.25+rag*.12); float2 pu = xz; half3 T = half3(1, 0, 0), U = half3(0, 0, 1); if (side > .5) { if (abs(N.x) > abs(N.z)+wob.x*.2) { pu = ws.zy; T = half3(0, 0, 1); } else pu = ws.xy; U = half3(0, 1, 0); }
                float3 px = ddx(ws), py = ddy(ws); float2 dx = side > .5 ? (T.z > .5 ? px.zy : px.xy) : px.xz, dy = side > .5 ? (T.z > .5 ? py.zy : py.xy) : py.xz;
                Skin s = Look(k0, pu, dx, dy, n0.r); half mix = 0; 
                half4 a1 = s.a, b1 = s.b; half rise = RISE[k0];
                [branch] if (m1 > .03) { Skin q = Look(k1, pu, dx, dy, n0.r); mix = smoothstep(-.10, .10, (m1+q.b.a*.55)-(m0+s.b.a*.55)); a1 = q.a; b1 = q.b; }
                half kk[2] = { (half)k0, (half)k1 }; half4 ab[2] = { s.a, a1 }; half3 alb = 0; half rough = 0, trans = 0, sheen = 0, porous = 0;
                [unroll] for (int j = 0; j < 2; j++)
                {   // the same picture serves for several things: dyed by age, by what it is made of, by how lush it is
                    half g = j == 0 ? 1-mix : mix; half3 c = ab[j].rgb; half r = ab[j].a, l = Luma(c), kj = kk[j], th = 0, sh = 0, po = 1;
                    if (kj < .5) { half3 aged = lerp(l.xxx, c, .8)*half3(2.0, 1.9, 1.75), new0 = lerp(l.xxx, c, .25)*half3(.62, .64, .70); c = lerp(aged, new0, young); r = lerp(saturate(r+.16), r*.62+.02, young); sh = young; po = 1-young*.7;
                        c = lerp(c, half3(.006, .009, .008)+l*.08, glass); r = lerp(r, .07+.10*n2.r, glass); sh *= 1-glass; }
                    else if (kj < 1.5) { c = lerp(c*lerp(1.75, .9, young), (.35+l*17)*half3(.40, .37, .335), pumice); }
                    else if (kj < 2.5) { c = lerp(l.xxx, c, .55)*.72; }
                    else if (kj < 3.5) { c = lerp(c*1.25, (l*20+.35)*half3(.62, .50, .335)*.92, old); }
                    else if (kj < 4.5) { c *= 1.15; }
                    else if (kj < 5.5) { half lush = smoothstep(.22, .55, life+rag*.2+(n0.g-.5)*.3); c = lerp(lerp(l.xxx, c, .8)*half3(1.35, 1.02, .55)*.85, c*half3(.72, .82, .75), lush); r = saturate(r+.12); th = .45; }
                    else if (kj < 6.5) { c *= half3(.62, .66, .60); }
                    else { c *= .72; }
                    alb += g*c; rough += g*r; trans += g*th; sheen += g*sh; porous += g*po;
                }
                half4 b = lerp(s.b, b1, mix); half2 tn = (b.xy*2-1)*rise;
                // the same rock again, four times as large: shapes you can read from far away
                float big = 1/(TILE[k0]*3.7); half4 shape = SAMPLE_TEXTURE2D_ARRAY_GRAD(_LandN, sampler_LandA, pu*big+.4, k0, dx*big, dy*big); tn += (shape.xy*2-1)*.65; alb *= .72+.56*shape.a;
                alb *= (.66+.68*n0.b)*(.80+.40*n1.r); alb *= lerp(half3(1.06, 1, .93), half3(.95, 1, 1.06), n0.g);

                // ---- hollows are dark and wet, edges are worn and pale
                half4 hg = SAMPLE_TEXTURE2D_LOD(_HeatGlow, sampler_LinearClamp, cuv, 0); half deep = saturate((hg.a-ws.y)*.20-.03), cav = saturate(G.b*1.1), edge = saturate(-G.b*1.3);
                half ao = lerp(1, b.b, .9)*(1-.55*deep)*(1-.45*cav); alb *= 1+edge*.45*(1-young);

                // ---- ash, reef, water
                half dust = smoothstep(.40, .62, ash*1.25*saturate(up*2.4-1.2)+(b.a-.5)*.45+rag*.2)*(1-cover); alb = lerp(alb, half3(.235, .222, .232)*(.75+.5*n2.r), dust*.93); rough = lerp(rough, .96, dust); tn *= 1-.6*dust; trans *= 1-dust;
                half reef = saturate(-above*2-.4)*smoothstep(.18, .5, life+rag*.7); half3 cc = frac(n1.b*3+n0.g) > .5 ? half3(.50, .13, .20) : half3(.52, .33, .08); cc = lerp(cc, half3(.10, .34, .30), smoothstep(.45, .55, n1.r)); alb = lerp(alb, cc*(.45+b.a), reef*.8);
                half wash = .16+.10*sin(t*.55+n0.r*9), shore = smoothstep(.55+wash, .12+wash, above+rag*.30); half damp = saturate(max(max(wet*(.6+.8*n1.g), shore*(1-heat)), step(.02, pool)));
                damp *= 1-young*.4; alb *= lerp(1, .52, damp*porous); rough = lerp(rough, rough*.32+.03, damp*smoothstep(.1, .5, damp+.35-b.a*.5)); if (above < -.05) rough = max(rough, .7);
                half ring = smoothstep(.0, .06, pool)*smoothstep(.30, .10, pool); alb = lerp(alb, lerp(half3(.55, .27, .07), half3(.60, .50, .30), n1.g), ring*.7);

                // ---- fire
                half3 glow = 0; half metal = 0; half3 n = normalize(N+(T*tn.x+U*tn.y)*_LabA.y*lerp(1, .55, damp));
                half press = _Swell.z*exp(-dot(s0, s0)/max(_Swell.w*1.6, .01)); float2 fd = xz-_Finger.xz; float fr = length(fd); half pull = _Finger.w*exp(-fr*fr*.05);
                [branch] if (max(heat, press) > .008)
                {
                    half h = saturate(max(heat, press*.9)+pull*cover*.10); half4 rp = Ropes(xz, 8.5, t*.55, n1.g*.8+n0.g*2);
                    h *= lerp(1, lerp(.66, 1, smoothstep(0, .75, A.y))*lerp(.80, 1, smoothstep(.2, .75, dot(N, v))), cover);      // thin rims and turned-away sides are cooler: that is what makes it look round
                    Melt z = Molten(xz, h, A.y, G.xy, 1-cover, n0.r*.6+n1.r*.4, t, rp, px.xz, py.xz); half skin = cover*(1-z.open);
                    half2 rip = fd/max(fr, .2)*cos(fr*3.2-t*7)*pull*.25;
                    n = normalize(lerp(n, N, cover*(.35+.65*z.open))+(half3(rp.x, 0, rp.y)*.34*skin+half3(rip.x, 0, rip.y)*cover)*_LabA.y);
                    half silver = saturate(1.25-h*1.5)*(.45+.55*rp.z); alb = lerp(alb, half3(.020, .019, .020)+half3(.055, .055, .060)*silver*(.5+z.fine*.8), skin*.85); metal = skin*.55*silver; rough = lerp(lerp(rough, .30+.26*z.fine, skin*.8), .8, z.open);
                    alb *= 1-z.open*.9; glow = z.glow*(1+pull*.5)*lerp(1, lerp(.84, 1.08, rp.z), cover); ao = lerp(ao, 1, z.open);
                }
                sheen *= 1-damp; metal = max(metal, sheen*.22*b.a); alb += sheen*b.a*b.a*half3(.05, .052, .058);

                half3 c = Surface(alb, n, rough, metal, ao, alb*half3(1.5, 1.6, .5), trans, ws, v); c += alb*Caustic(ws, n); c += glow; return half4(Haze(c, ws), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" } ZWrite On ZTest LEqual ColorMask 0
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 vert(float3 p : POSITION) : SV_POSITION { float3 w = Lift(TransformObjectToWorld(p)); return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(w, Up(w.xz), _LightDirection))); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(float3 p : POSITION) : SV_POSITION { return TransformWorldToHClip(Lift(TransformObjectToWorld(p))); }
            half4 frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode"="DepthNormals" } ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct V { float4 cs : SV_POSITION; float2 xz : TEXCOORD0; };
            V vert(float3 p : POSITION) { V o; float3 w = Lift(TransformObjectToWorld(p)); o.cs = TransformWorldToHClip(w); o.xz = w.xz; return o; }
            half4 frag(V i) : SV_Target { return half4(Up(i.xz), 0); }
            ENDHLSL
        }
    }
}
