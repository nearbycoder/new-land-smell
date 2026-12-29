// The few big shapes that are not particles. _Kind 0 the pressure ring, 1 the dome of water, 2 a rainbow, 3 numbers in the world, 4 a wall of mist running outwards.
Shader "NLS/Glow"
{
    Properties { _Kind("Kind", Float) = 0 _MainTex("Glyphs", 2D) = "white" {} _Billow("Billow", 2D) = "gray" {} _P("P", Vector) = (0,0,0,0) _Q("Q", Vector) = (0,0,0,0) _Tint("Tint", Color) = (1,1,1,1) [HideInInspector] _ZT("ZTest", Float) = 4 [HideInInspector] _Cull("Cull", Float) = 0 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+70" "IgnoreProjector"="True" }
        Pass
        {
            Name "Glow" Tags { "LightMode"="UniversalForward" } Blend One OneMinusSrcAlpha, Zero OneMinusSrcAlpha ZWrite Off Cull [_Cull] ZTest [_ZT]
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Nls.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _MainTex_ST, _Billow_ST, _P, _Q; half4 _Tint; float _Kind, _ZT, _Cull;
            CBUFFER_END
            TEXTURE2D(_MainTex); TEXTURE2D(_Billow);
            struct A { float3 p : POSITION; float3 n : NORMAL; half4 c : COLOR; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; half4 c : COLOR; float2 uv : TEXCOORD0; float3 ws : TEXCOORD1; float3 n : TEXCOORD2; };
            V vert(A v)
            {
                V o; if (_Kind > .5 && _Kind < 1.5) { float4 n = SAMPLE_TEXTURE2D_LOD(_Billow, sampler_LinearRepeat, v.uv*float2(2, .8)+float2(0, -_T*.35), 0); v.p *= 1+(n.r-.5)*_P.z; }
                o.ws = _Kind > 2.5 && _Kind < 3.5 ? v.p : TransformObjectToWorld(v.p); o.cs = TransformWorldToHClip(o.ws); o.n = TransformObjectToWorldNormal(v.n); o.c = v.c; o.uv = v.uv; return o;
            }
            half4 frag(V i) : SV_Target
            {
                if (_Kind < .5)
                {   // uv.x round the ring, uv.y across. _P: filled 0..1, band start, band end, how visible. _Q.x: 1 while inside the band, _Q.y: flash
                    half x = i.uv.x, y = i.uv.y*2-1, w = fwidth(i.uv.y)*2+.001, aa = fwidth(x)*1.5; half body = smoothstep(1, 1-w*2-.08, abs(y));
                    half fill = smoothstep(_P.x+aa, _P.x-aa, x), band = smoothstep(_P.y-aa, _P.y+aa, x)*smoothstep(_P.z+aa, _P.z-aa, x); half inb = _Q.x;
                    half line0 = smoothstep(.62, .5, abs(y)); half3 cold = half3(.02, .012, .01), hot = lerp(half3(1, .16, .02)*1.5, half3(1, .52, .10)*2.6, x);
                    half3 c = lerp(cold, hot, fill*line0); half a = lerp(.45, .95, fill*line0)*body; half3 gold = half3(1, .80, .42)*(1.3+.5*sin(_T*5)); c = lerp(c, gold*(fill > .5 ? 2.6 : 1), band*smoothstep(.95, .75, abs(y))); a = max(a, band*body*.95);
                    half head = exp(-abs(x-_P.x)*90)*step(.01, _P.x)*step(x, _P.x+.02); c += half3(1, .8, .5)*head*3; c += half3(1, .75, .35)*(inb*.8*fill+_Q.y*2.5)*body; a *= _P.w; return half4(c*a, a*.85);
                }
                if (_Kind < 1.5)
                {   // _P: x opacity, y height of the tear, z lumps
                    float3 v = normalize(_WorldSpaceCameraPos-i.ws); half3 n = normalize(i.n); half nv = saturate(abs(dot(n, v))), fr = pow(1-nv, 3); half4 f = SAMPLE_TEXTURE2D(_Billow, sampler_LinearRepeat, i.uv*float2(3, 1.2)+float2(0, -_T*.5));
                    n = normalize(n+half3(f.g-.5, 0, f.b-.5)*.9); half foam = smoothstep(.50, .74, f.r+(1-i.uv.y)*.34+_P.y*.4); float3 r = reflect(-v, n); half3 deep = _Tint.rgb*(_SunCol.rgb*.30+Ambient(n)*.8); half3 c = lerp(deep, SkyBase(r), .12+fr*.7);
                    half3 h = normalize(_SunDir.xyz+v); c += _SunCol.rgb*pow(saturate(dot(n, h)), 90)*3; c = lerp(c, (_SunCol.rgb*saturate(dot(n, _SunDir.xyz)*.6+.4)+Ambient(n))*.85, foam); c += LavaLight(i.ws, -n)*(.6+foam)*.8+half3(1, .25, .04)*_Q.x*pow(nv, 2)*(1.2-foam);
                    half a = _P.x*lerp(.72+fr*.25, .96, foam)*smoothstep(-.02, .1, i.uv.y)*step(_P.y*1.1-.15, 1-f.a*.5); return half4(Haze(c, i.ws)*a, a);
                }
                if (_Kind < 2.5)
                {
                    half y = i.uv.y; half3 c = saturate(half3(1.6-abs(y-.86)*7, 1.25-abs(y-.52)*5.5, 1.35-abs(y-.2)*6)); c.r += saturate(1-abs(y-.06)*12)*.45; c *= smoothstep(0, .14, y)*smoothstep(1, .88, y); half a = _P.x*smoothstep(0, .16, i.uv.x)*smoothstep(1, .84, i.uv.x);
                    return half4(c*c*a*(_SunCol.rgb*.10+.10), 0);
                }
                if (_Kind < 3.5) { half g = SAMPLE_TEXTURE2D(_MainTex, sampler_LinearClamp, i.uv).a*i.c.a; return half4(i.c.rgb*g, g); }
                {   // uv.x round, uv.y up
                    half4 n = SAMPLE_TEXTURE2D(_Billow, sampler_LinearRepeat, i.uv*float2(9, .6)+float2(_T*.02, -_P.y*.4)); half4 m = SAMPLE_TEXTURE2D(_Billow, sampler_LinearRepeat, i.uv*float2(3, .25)+.3); half y = i.uv.y; half e = (1-y)*1.1+(n.r-.5)*1.1+(m.a-.5)*.9-.25; half a = smoothstep(0, .6, e)*smoothstep(0, .16, y)*_P.x;
                    half3 c = (_SunCol.rgb*(.35+.5*n.r)+Ambient(half3(0, 1, 0)))*_Tint.rgb+LavaLight(i.ws, half3(0, -1, 0))*.6; return half4(Haze(c, i.ws)*a, a);
                }
            }
            ENDHLSL
        }
    }
}
