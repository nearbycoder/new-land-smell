// Every particle of the game, in one sorted mesh: smoke and steam that the sun, the sky and the lava light, and things that glow.
// Blend One OneMinusSrcAlpha: alpha 0 adds light, alpha 1 covers. Fx.cs writes the corners. Kinds: see Fx.K.
Shader "NLS/Particle"
{
    Properties { _Billow("Billow", 2D) = "gray" {} _Soft("Soft against depth", Float) = 0 _Gain("Glow", Float) = 1 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+60" "IgnoreProjector"="True" }
        Pass
        {
            Name "Fx" Tags { "LightMode"="UniversalForward" } Blend One OneMinusSrcAlpha, Zero OneMinusSrcAlpha ZWrite Off Cull Off ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
            #include "Nls.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Billow_ST; float _Soft, _Gain;
            CBUFFER_END
            TEXTURE2D(_Billow); float4 _FxFlash, _FxFlashCol;   // a flash inside the smoke: place and reach, colour
            struct A { float3 p : POSITION; half4 c : COLOR; float4 uv : TEXCOORD0; float4 par : TEXCOORD1; };
            struct V { float4 cs : SV_POSITION; half4 c : COLOR; float4 uv : TEXCOORD0; nointerpolation half4 par : TEXCOORD1; float3 ws : TEXCOORD2; half4 warm : TEXCOORD3; float eye : TEXCOORD4; };

            V vert(A v)
            {
                V o; o.ws = v.p; o.cs = TransformWorldToHClip(v.p); o.eye = -TransformWorldToView(v.p).z; o.c = half4(SRGBToLinear(v.c.rgb), v.c.a); o.uv = v.uv; o.par = v.par; o.warm = 0;
                int k = (int)(v.par.x*16+.5);
                if (k == 6) { float3 e = _WorldSpaceCameraPos-v.p; float4 z = TransformWorldToHClip(v.p+e*(.9/max(length(e), 1))); o.cs.z = z.z/z.w*o.cs.w; } // rings lie on waves: hold them just in front of the crests
                if (k > 1 && k != 5 && k != 7) { o.warm.a = 1; return o; }
                half3 w = LavaLight(v.p, half3(0, -1, 0)); float3 f = _FxFlash.xyz-v.p; w += _FxFlashCol.rgb*saturate(1-dot(f, f)/(_FxFlash.w*_FxFlash.w+.01)); o.warm = half4(min(w, 6), Shadow(v.p)); return o;
            }
            half3 Hot(half t) { t = saturate(t); half3 c = lerp(half3(1, .045, .004), half3(1, .26, .03), smoothstep(.15, .55, t)); c = lerp(c, half3(1, .66, .24), smoothstep(.5, 1, t)); return c*(t*t*5.5+.02); }
            half2 Turn(half2 q, float a) { float s, c; sincos(a, s, c); return half2(q.x*c-q.y*s, q.x*s+q.y*c); }

            half4 frag(V i) : SV_Target
            {
                half2 q = i.uv.xy*2-1; half age = i.uv.z, seed = i.uv.w; int k = (int)(i.par.x*16+.5); half heat = i.par.y, em = i.par.z*i.par.z*32*_Gain; float size = i.par.w*i.par.w*20;
                half3 alb = i.c.rgb; half a = i.c.a, r = length(q); float lod = log2(max(max(abs(ddx(i.uv.x)), abs(ddy(i.uv.y))), 1e-5)*512);   // by hand, so that the branches below stay real branches
                if (r > 1 && k != 7 && k != 10 && k != 11) discard;
                // Soft where it meets the ground (depth texture) and the sea, whose surface is not in the depth texture.
                half fade = 1; UNITY_BRANCH if (_Soft > .5 && k != 4 && k != 10)
                {
                    float z = LinearEyeDepth(LoadSceneDepth(uint2(i.cs.xy)), _ZBufferParams); fade = saturate((z-i.eye)/max(size*.6, .05)+(k == 6 ? .9 : k > 1 ? .4 : 0));
                }
                UNITY_BRANCH if (k <= 1)
                {   // smoke and steam: a cloud of cauliflower lumps on a ball
                    if (_Under < .5) fade *= saturate(abs(i.ws.y-_SeaY)/max(size*.35, .05)+.25);
                    float ang = seed*37+(seed-.5)*age*2.6; half2 g = Turn(q, ang); float2 uv = g*(k == 0 ? .17 : .13)+float2(seed*7.31, seed*3.17)+float2(0, age*.045); half4 n = SAMPLE_TEXTURE2D_LOD(_Billow, sampler_LinearRepeat, uv, lod-2.8);
                    half h = k == 0 ? n.r : n.a, body = 1-r*r, e = body*1.25+(h-.5)*(k == 0 ? 1.25 : 1.7)-.16-age*(k == 0 ? .22 : .3);
                    half cov = (k == 0 ? smoothstep(.02, .42, e) : smoothstep(0, 1.1, e))*saturate((1-r)*5)*a*fade; if (cov < .004) discard;
                    half2 dn = Turn((n.gb*2-1), -ang)*(k == 0 ? 1.15 : .45)*_LabA.y; half3 nv = normalize(half3(q*.85-dn, sqrt(saturate(1-r*r))*.8+.22));
                    float3 R = UNITY_MATRIX_V[0].xyz, U = UNITY_MATRIX_V[1].xyz, F = UNITY_MATRIX_V[2].xyz; half3 N = normalize(R*nv.x+U*nv.y+F*nv.z);
                    float3 vd = normalize(_WorldSpaceCameraPos-i.ws); half nl = dot(N, _SunDir.xyz), lit = saturate(nl*.68+.32); lit *= lit*(.6+.55*h);
                    half back = pow(saturate(dot(-vd, _SunDir.xyz)), 5)*(1-cov*.75)*_LabB.y; half ao = lerp(.5, 1.05, saturate(h*1.3-.1))*lerp(1, .8, saturate(-N.y));
                    half3 c = alb*(_SunCol.rgb*(lit*.95+back*1.1)*lerp(.25, 1, i.warm.a)+Ambient(N)*ao*1.05);
                    half low = saturate(.62-.62*N.y); c += (alb*.8+.12)*i.warm.rgb*low*(.4+h*.9);                  // lava light comes from below
                    c += Hot(heat)*em*low*low*(.35+smoothstep(.75, .3, h)*1.2);                                       // and the fire inside shows between the lumps
                    return half4(Haze(c, i.ws)*cov, cov);
                }
                if (k == 2) { half s = saturate(1-r); s = lerp(s*s*(3-2*s)*s, pow(s, 6)*3+s*s*.35, heat); return half4(alb*em*s*a*fade, 0); }                              // glow
                if (k == 3)
                {   // ember and spark: a white-hot thread in a soft coat
                    half y = max(abs(q.y)-.55, 0)/.45, d = saturate(1-length(half2(q.x, y))); half core = smoothstep(.55, .9, d); return half4((alb*(d*d*d*.8)+lerp(alb, half3(1, .92, .8), .35)*core*1.5)*em*a*fade, core*a*.4);
                }
                if (k == 4)
                {   // a lump of lava: crust that tears open over what is still bright inside
                    half4 n = SAMPLE_TEXTURE2D_LOD(_Billow, sampler_LinearRepeat, Turn(q, seed*29+age*5)*.12+seed*float2(5.1, 9.7), lod-3); half e = 1-r*(1.02+.5*(n.a-.5))-.12; half cov = smoothstep(0, .10, e)*a;
                    half z = saturate(1-r*r), t = heat*(.62+z*.45)+(n.r-.55)*.55*(1.15-heat); half3 N = normalize(half3(q*.9+(n.gb*2-1)*.6, z+.15)); N = UNITY_MATRIX_V[0].xyz*N.x+UNITY_MATRIX_V[1].xyz*N.y+UNITY_MATRIX_V[2].xyz*N.z;
                    half3 c = half3(.035, .03, .03)*(_SunCol.rgb*saturate(dot(N, _SunDir.xyz))+Ambient(N))+Hot(t)*em; return half4(Haze(c, i.ws)*cov, cov);
                }
                if (k == 5)
                {   // water in the air: a bright rim, a glint, mostly the sky behind it
                    half cov = smoothstep(1, .55, r)*a*fade; half rim = smoothstep(.2, .95, r); half2 gl = q-half2(-.28, .34); half3 c = alb*(Ambient(half3(0, 1, 0))*(.75+rim*.7)+_SunCol.rgb*(.22+.25*rim))+_SunCol.rgb*exp(-dot(gl, gl)*22)*1.6+i.warm.rgb*.4; return half4(Haze(c, i.ws)*cov, cov*.8);
                }
                if (k == 6)
                {   // a ring lying flat: foam on the sea, a shock in the mist, or light when heat is 1
                    half an = atan2(q.y, q.x); half4 n = SAMPLE_TEXTURE2D_LOD(_Billow, sampler_LinearRepeat, float2(an*.31831+seed*3, r*1.6-age*.4)*float2(2, .5), max(lod-.5, 0)); half4 m = SAMPLE_TEXTURE2D_LOD(_Billow, sampler_LinearRepeat, i.ws.xz*.052+seed, max(lod-2, 0)); half cold = 1-heat; r += ((m.r-.5)*.10+(n.g-.5)*.05)*cold; // the sea bends it and tears it into foam
                    half big = saturate(3/max(size, .01)), w = lerp(.05, .16, age)*(.16+.84*big), d = abs(r-.84)/w, inner = saturate((r-.35)/.5)*saturate((.86-r)*12);
                    half b = saturate(1-d*d)*lerp(.55+n.r*.75, 1, heat)+inner*n.r*n.r*.35*big*(1-heat); b *= lerp(1, smoothstep(.34, .70, m.a*.62+n.r*.50-age*.16), cold*(1-big*.45)); b = saturate(b)*a*fade; half3 c = lerp(alb*(_SunCol.rgb*.75+Ambient(half3(0, 1, 0))), alb*em, heat); return half4(Haze(c, i.ws)*b, b*(1-heat));
                }
                if (k == 7)
                {   // leaf, petal, feather: heat 0 leaf, 1 paper square
                    half y = abs(q.y), w = heat > .5 ? step(r, 2) : (1-y*y)*.52; half cov = heat > .5 ? step(max(abs(q.x)*1.5, y), .8) : smoothstep(0, .08, w-abs(q.x)); if (cov*a < .02) discard; half rib = 1-.35*smoothstep(.06, 0, abs(q.x))*(1-heat);
                    half3 c = alb*rib*(_SunCol.rgb*(.45+.3*q.x*(seed-.5))*lerp(.3, 1, i.warm.a)+Ambient(half3(0, 1, 0)))+alb*i.warm.rgb*.5; cov *= a; return half4(Haze(c, i.ws)*cov, cov);
                }
                if (k == 8) { half2 p = abs(Turn(q, seed*.9)); half s = saturate(1-r), ray = saturate(1-p.x*22*(p.y+.08))*s*s+saturate(1-p.y*22*(p.x+.08))*s*s; half c = ray*1.2+pow(s, 9)*4+s*s*s*.25; return half4(alb*em*c*a, 0); }        // glint
                if (k == 9)
                {   // a tongue of fire
                    half4 n = SAMPLE_TEXTURE2D_LOD(_Billow, sampler_LinearRepeat, float2(q.x*.2+seed*3.3, q.y*.11-age*.35+seed), lod-2.5); half y = i.uv.y, w = lerp(.85, .12, y*y)*(.75+n.a*.5); half f = saturate(1-abs(q.x+(n.g-.5)*y*1.3)/w)*saturate(y*5)*saturate((1-y)*1.6); f = saturate(f*1.5+(n.r-.6)*.9*y)*fade; f *= saturate((1-r)*4);
                    return half4(Hot(f*.8*heat+.12)*em*f*a*alb, f*a*.25);
                }
                if (k == 10) { half s = saturate(1-abs(q.x)), y = i.uv.y; half c = (s*s*.45+pow(s, 8)*1.1)*saturate(y*6)*(1-y)*(1-y); return half4(alb*em*c*a, 0); }                      // a pillar of light
                if (k == 11) { half s = saturate(1-abs(q.x))*saturate((1-abs(q.y))*1.6)*a; half3 c = Ambient(half3(0, 1, 0))*1.15+_SunCol.rgb*.18; return half4(Haze(c, i.ws)*s, s*.6); }   // rain
                if (k == 12) { half n = SAMPLE_TEXTURE2D_LOD(_Billow, sampler_LinearRepeat, q*.09+seed*5, lod-3.5).a; half c = smoothstep(.95, .35, r+(n-.5)*.8)*a*fade; half3 l = alb*(_SunCol.rgb*.5+Ambient(half3(0, 1, 0)))+alb*em; return half4(Haze(l, i.ws)*c, c); }              // flake
                { half rim = smoothstep(.62, .9, r)*smoothstep(1, .92, r); half2 gl = q-half2(-.35, .4); half c = (rim*.8+.06+exp(-dot(gl, gl)*30))*a*fade; half3 l = alb*(Ambient(half3(0, 1, 0))+_SunCol.rgb*.3+.05)+alb*em; return half4(Haze(l, i.ws)*c, c*.4); }       // bubble
            }
            ENDHLSL
        }
    }
}
