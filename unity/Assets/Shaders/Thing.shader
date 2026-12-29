// One shader for everything solid that is not ground: plants, rocks, people, animals, houses, boats, gifts.
// What a surface is made of comes from the mesh (a material row, see Models.Table), who it is comes from the instance (tint, birth, fire, death).
Shader "NLS/Thing"
{
    Properties { [HideInInspector] _Cull("Cull", Float) = 2 }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        HLSLINCLUDE
        #pragma target 3.5
        #pragma multi_compile_instancing
        #pragma instancing_options assumeuniformscaling maxcount:250
        #include "Nls.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float _Cull;
        CBUFFER_END
        #define ROWS 36
        float4 _MA[ROWS], _MB[ROWS], _MC[ROWS], _MD[ROWS];  // colour+rough | light through+how thin | metal, glow, texture layer, bump | texture tile, texture strength, sheen, flutter
        float4 _LvWind;                                     // xz direction, y how hard, w the clock of everything alive
        float4 _LvShock;                                    // xy where, z how far the push has come, w how strong
        float4 _LvLight;                                    // x night 0..1 (lanterns), y flat light for menus, z rain
        UNITY_INSTANCING_BUFFER_START(Who)
            UNITY_DEFINE_INSTANCED_PROP(float4, _IA)        // tint, birth
            UNITY_DEFINE_INSTANCED_PROP(float4, _IB)        // fire start, seed, extra glow, death
        UNITY_INSTANCING_BUFFER_END(Who)
        struct A { float3 p : POSITION; float4 n : NORMAL; float4 dye : COLOR; float4 m : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
        // Pictures drawn without instance values (the shop's thumbnails) hand in zeros: that means white, unburnt and alive.
        void Who4(out float4 a, out float4 b) { a = UNITY_ACCESS_INSTANCED_PROP(Who, _IA); b = UNITY_ACCESS_INSTANCED_PROP(Who, _IB); if (a.r+a.g+a.b < .001) { a.rgb = 1; a.w = -1000; } if (b.x == 0) b.x = 1e9; if (b.w == 0) b.w = 1e9; }
        // A plant springs up (past its size and back), is blown about, ducks from the pressure of an eruption, curls up in fire and sinks when its time is over.
        float3 Move(A v, float4 ia, float4 ib, out float3 n)
        {
            float t = _LvWind.w, age = t-ia.w; int r = (int)(v.m.x*255+.5); float3 p = v.p; float g = 1;
            if (age < 2.2) { age = max(age, 0); float k = 1-exp(-5.5*age)*cos(8.5*age); g = max(k, .001); p.y *= g; p.xz *= lerp(g*g, 1, saturate(age*.6)); p.xz += p.y*(1-saturate(age*.7))*.55*float2(sin(ib.y*40+age*7), cos(ib.y*40+age*7))*saturate(1-g+.35); }
            float fire = saturate((t-ib.x)*.45); p.xz *= 1-.45*fire*v.m.y; p.y *= 1-.28*fire*v.m.y;
            float dead = saturate((t-ib.w)*1.5); p *= 1-dead*dead;
            float3 ws = TransformObjectToWorld(p); n = TransformObjectToWorldNormal(v.n.xyz);
            float s = v.m.y*(1-fire);
            if (s > .001)
            {
                float2 d = _LvWind.xz; float along = dot(ws.xz, d), gust = .5+.5*sin(along*.16-t*1.15+sin(ws.x*.07-ws.z*.05+t*.2)*2); float w = _LvWind.y*(.25+gust*.9);
                float3 o = float3(d.x, -.18, d.y)*w*(.55+.45*sin(t*1.7+ib.y*20+along*.4))*.34; o += _MD[r].w*w*.10*float3(sin(t*4.3+ws.x*2.1+ws.y*1.7), .6*sin(t*5.1+ws.z*2.3+ib.y*9), cos(t*3.9+ws.z*1.9+ws.y*1.3));
                float2 q = ws.xz-_LvShock.xy; float l = length(q)+.01, e = l-_LvShock.z; o.xz += q/l*_LvShock.w*exp(-e*e*.035)*.9; o.y -= .3*_LvShock.w*exp(-e*e*.035); ws += o*s;
            }
            return ws;
        }
        ENDHLSL
        Pass
        {
            Name "ForwardLit" Tags { "LightMode"="UniversalForward" } Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fragment _ _LITE
            TEXTURE2D_ARRAY(_ThingA); TEXTURE2D_ARRAY(_ThingN);
            struct V
            {
                float4 cs : SV_POSITION; centroid float3 ws : TEXCOORD0; float3 os : TEXCOORD1; half3 on : TEXCOORD2; centroid half4 n : TEXCOORD3; half4 alb : TEXCOORD4; half4 sss : TEXCOORD5;
                nointerpolation half4 mc : TEXCOORD6; nointerpolation float4 md : TEXCOORD7; half4 st : TEXCOORD8; /* fire, char, extra glow, ash */ half4 avg : TEXCOORD9; /* mean colour of the texture, row */ float2 seed : TEXCOORD10;
            };
            half3 Lin(half3 c) { return c*(c*(c*.305306011+.682171111)+.012522878); }
            V vert(A v)
            {
                V o; UNITY_SETUP_INSTANCE_ID(v); float4 ia, ib; Who4(ia, ib); float3 n; o.ws = Move(v, ia, ib, n); o.cs = TransformWorldToHClip(o.ws);
                int r = (int)(v.m.x*255+.5); float4 a = _MA[r]; o.os = v.p; o.on = v.n.xyz; o.n = half4(n, v.n.w); o.alb = half4(lerp(a.rgb, Lin(v.dye.rgb), v.dye.a)*ia.rgb, a.a); o.sss = _MB[r]; o.mc = _MC[r]; o.md = _MD[r]; o.seed = float2(ib.y, v.p.y);
                float t = _LvWind.w-ib.x; o.st = half4(t > 0 ? saturate(t*3)*saturate(1.6-t*.55) : 0, saturate(t*.9), ib.z, 0); if (o.ws.y > -60) { float4 f = SAMPLE_TEXTURE2D_LOD(_FieldB, sampler_LinearClamp, FieldUV(o.ws.xz), 0); o.st.w = f.b; }
                o.avg = half4(1, 1, 1, r); if (o.mc.z >= 0) o.avg.rgb = max(SAMPLE_TEXTURE2D_ARRAY_LOD(_ThingA, sampler_LinearRepeat, float2(.5, .5), o.mc.z, 12).rgb, .02); return o;
            }
            void Detail(float3 p, half3 on, float layer, out half4 a, out half4 b)
            {
                half3 w = TriW(on); a = 0; b = 0; float3 dx = ddx(p), dy = ddy(p);
                #if defined(_LITE)
                float2 u = p.xy, ux = dx.xy, uy = dy.xy; if (w.x > w.y && w.x > w.z) { u = p.zy; ux = dx.zy; uy = dy.zy; } else if (w.y > w.z) { u = p.xz; ux = dx.xz; uy = dy.xz; }
                a = SAMPLE_TEXTURE2D_ARRAY_GRAD(_ThingA, sampler_LinearRepeat, u, layer, ux, uy); b = SAMPLE_TEXTURE2D_ARRAY_GRAD(_ThingN, sampler_LinearRepeat, u, layer, ux, uy);
                #else
                w = saturate(w-.06); w /= w.x+w.y+w.z;
                UNITY_BRANCH if (w.x > 0) { a += w.x*SAMPLE_TEXTURE2D_ARRAY_GRAD(_ThingA, sampler_LinearRepeat, p.zy, layer, dx.zy, dy.zy); b += w.x*SAMPLE_TEXTURE2D_ARRAY_GRAD(_ThingN, sampler_LinearRepeat, p.zy, layer, dx.zy, dy.zy); }
                UNITY_BRANCH if (w.y > 0) { a += w.y*SAMPLE_TEXTURE2D_ARRAY_GRAD(_ThingA, sampler_LinearRepeat, p.xz, layer, dx.xz, dy.xz); b += w.y*SAMPLE_TEXTURE2D_ARRAY_GRAD(_ThingN, sampler_LinearRepeat, p.xz, layer, dx.xz, dy.xz); }
                UNITY_BRANCH if (w.z > 0) { a += w.z*SAMPLE_TEXTURE2D_ARRAY_GRAD(_ThingA, sampler_LinearRepeat, p.xy, layer, dx.xy, dy.xy); b += w.z*SAMPLE_TEXTURE2D_ARRAY_GRAD(_ThingN, sampler_LinearRepeat, p.xy, layer, dx.xy, dy.xy); }
                #endif
            }
            half4 frag(V i, bool front : SV_IsFrontFace) : SV_Target
            {
                half3 n = normalize(i.n.xyz), on = normalize(i.on); if (!front) { n = -n; on = -on; } float3 v = normalize(_WorldSpaceCameraPos-i.ws); half3 alb = max(i.alb.rgb, 0); half rough = i.alb.a, ao = saturate(i.n.w), row = i.avg.a; half3 sss = i.sss.rgb; float t = _LvWind.w;
                float2 big2 = i.os.xz*.35+i.os.y*.21+i.seed.x*7; half4 nz = Noise(big2);
                if (i.mc.z >= 0)
                {   // real bark, thatch, rope and stone, laid on in the thing's own space so it moves with it
                    half4 a, b; Detail(i.os*i.md.x+i.seed.x*3, on, i.mc.z, a, b); half k = i.md.y; alb *= lerp(1, min(a.rgb/i.avg.rgb, 2.4), k*_LabA.x); rough = lerp(rough, saturate(rough+(a.a-.6)*.7), k); ao *= lerp(1, b.b, k); n = Bump(n, b.rg*2-1, i.mc.w);
                }
                else { half4 f = Noise(i.os.xz*2.3+i.os.yy*float2(1.7, 2.9)+i.seed.x*5); rough = saturate(rough+(f.r-.5)*.22); n = Bump(n, f.gb*2-1, i.mc.w*.5); alb *= .86+.28*f.a; }
                alb *= .82+.36*nz.g; half glow = i.mc.y; half3 emit = 0;
                if (row > 25.5 && row < 30.5)
                {   // the things that shine
                    half nv = saturate(dot(n, v));
                    if (row < 26.5) { half fl = .88+.12*sin(t*7+i.seed.x*30)*sin(t*4.3+i.seed.x*11); emit = alb*glow*lerp(.22, 1, _LvLight.x)*fl*(.55+.6*nv); }
                    else if (row < 27.5) emit = alb*glow*(.62+.38*sin(t*1.6+i.seed.x*20+i.os.y*3))*(.4+.9*nv);
                    else if (row < 28.5) { half a = Noise(i.os.xz*.8+i.os.yy*.5+float2(t*.03, -t*.05)).r, b = Noise(i.os.xy*1.3-float2(t*.04, t*.02)).g; half h = smoothstep(.25, .75, a*.6+b*.5); emit = lerp(half3(.55, .035, .004), half3(5.5, 1.5, .18), h*h)*glow*(.75+.25*sin(t*2+i.seed.x*9)); alb *= .25; }
                    else { half core = pow(nv, 2.2); emit = alb*glow*(core*.9+.12)*(.8+.2*sin(t*1.1+i.seed.x*17)); }
                }
                // what weather does: the splash zone is dark and shiny, ash lies on what looks up, rain wets it all
                half wet = saturate(1-(i.ws.y-_SeaY-.10-nz.r*.35)*3)*(1-_Under); wet = max(wet, _LvLight.z*.7*saturate(n.y+.4)); alb *= 1-.42*wet*(1-i.sss.a); rough = lerp(rough, min(rough, .24), wet*.8);
                half ash = saturate(i.st.w*1.5-.15)*smoothstep(.15, .65, n.y+(nz.b-.5)*.5); alb = lerp(alb, half3(.20, .185, .18)*(.8+.4*nz.g), ash*.88); rough = lerp(rough, .95, ash);
                if (i.st.y > 0) { half c = i.st.y; alb = lerp(alb, half3(.012, .010, .009)+alb*.06, c); sss *= 1-c; half f = Noise(i.os.xy*1.4+float2(0, -t*.9)+i.seed.x).r; emit += i.st.x*half3(4.8, 1.35, .16)*smoothstep(.42, .78, f+i.st.x*.22)*2; }
                half3 c = Surface(alb, n, rough, i.mc.x, ao, sss*(.45+.55*sqrt(max(alb, 1e-4))), i.sss.a*(1-ash*.7), i.ws, v);
                if (i.md.z > 0 && _LabC.x > .5) { half e = pow(1-saturate(dot(n, v)), 3); c += e*i.md.z*(_SunCol.rgb*.20*saturate(dot(n, _SunDir.xyz)*.5+.7)+_Horizon.rgb*.35+_Zenith.rgb*.15)*(.3+.7*sqrt(max(alb, 1e-4)))*lerp(.5, 1, ao); } // a soft edge on fur, cloth and skin, so small people stand out from the ground
                c += alb*Caustic(i.ws, n); c += emit+alb*i.st.z; return half4(min(Haze(c, i.ws), 60), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "ShadowCaster" Tags { "LightMode"="ShadowCaster" } ZWrite On ZTest LEqual ColorMask 0 Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
            float3 _LightDirection;
            float4 vert(A v) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(v); float4 a, b; Who4(a, b); float3 n, p = Move(v, a, b, n); return ApplyShadowClamping(TransformWorldToHClip(ApplyShadowBias(p, n, _LightDirection))); }
            half4 frag() : SV_Target { return 0; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ZWrite On ColorMask R Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(A v) : SV_POSITION { UNITY_SETUP_INSTANCE_ID(v); float4 a, b; Who4(a, b); float3 n; return TransformWorldToHClip(Move(v, a, b, n)); }
            half4 frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode"="DepthNormals" } ZWrite On Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct V { float4 cs : SV_POSITION; half3 n : TEXCOORD0; };
            V vert(A v) { V o; UNITY_SETUP_INSTANCE_ID(v); float4 a, b; Who4(a, b); float3 n; o.cs = TransformWorldToHClip(Move(v, a, b, n)); o.n = n; return o; }
            half4 frag(V i, bool front : SV_IsFrontFace) : SV_Target { half3 n = normalize(i.n); return half4(front ? n : -n, 0); }
            ENDHLSL
        }
    }
}
