// The dome: gradient, sun or moon, stars, a high painted deck of cloud and heaped clouds standing on the horizon. Under water it is the water.
Shader "NLS/Sky"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" } Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Nls.hlsl"
            float4 _CloudLit, _CloudDark, _SkyP; float _SkyFine; // _SkyP: stars, cloud cover, turn of the stars, 1 at night
            struct V { float4 cs : SV_POSITION; float3 d : TEXCOORD0; };
            V vert(float4 p : POSITION) { V o; o.cs = TransformObjectToHClip(p.xyz); o.d = p.xyz; return o; }
            float4 N(float2 u, float l) { return SAMPLE_TEXTURE2D_LOD(_Noise, sampler_LinearRepeat, u, l); }

            float3 Stars(float3 d)
            {
                float a = _SkyP.z, s, c; sincos(a, s, c); float3 p = float3(d.x, d.y*.82-d.z*.57, d.y*.57+d.z*.82); p.xz = float2(p.x*c-p.z*s, p.x*s+p.z*c); float3 sum = 0;
                [unroll] for (int k = 0; k < 2; k++)
                {
                    float n = k ? 74 : 31; float3 q = p*n, i = floor(q); float h = Hash(i.xy+i.z*17.3), h2 = Hash(i.yz+i.x*9.1+4), h3 = Hash(i.zx+i.y*5.7+8); if (h3 < (k ? .55 : .62)) continue;
                    float3 at = normalize((i+.2+.6*float3(h, h2, frac(h*7.7+h2)))); float r = length(p-at), big = (h3-.5)*2, w = (k ? .0011 : .0021)*(.6+big); float tw = .75+.25*sin(_T*(1.5+3*h)+h2*40);
                    sum += lerp(float3(1, .82, .62), float3(.70, .84, 1), h2)*(exp(-r*r/(w*w))*(k ? 1.1 : 2.6)*big*big+(k ? 0 : .05*exp(-r/(w*4))*big))*tw;
                }
                float band = exp(-pow(dot(p, normalize(float3(.5, .25, .83)))*3.4, 2)); float m = N(p.xy*.7+p.z*.31, 0).r*N(p.yz*2.1+p.x*.4, 0).g; return sum+band*m*m*float3(.16, .19, .34)*1.7;
            }
            // Heaps of cloud on the horizon: x goes once round for every whole number, so there is no seam behind you
            float Puff(float2 u) { return (1-N(u, 0).b)*.62+(1-N(u*float2(2, 2.3)+.31, 0).b)*.26+N(u*float2(3, 3.1), 0).g*.24; }
            void Heaps(float3 d, float ring, float high, float low, float drift, float s, inout float3 c)
            {
                float u = atan2(d.x, d.z)*.15915494+drift, y = d.y-low; float cover = _SkyP.y; float2 q = float2(u*ring, y*ring*1.35/6.2831853*3.2);
                float hill = N(float2(u*2, .37+ring*.07), 0).r*.65+N(float2(u*5, .71), 0).r*.35; float top = high*saturate((hill-.62+cover*.55)*2.6); float p = Puff(q); float den = top*(.55+.75*p)-y; den += (p-.62)*high*.28;
                float a = smoothstep(0, high*.10, den)*smoothstep(-.006, .02, d.y+low*.2); if (a <= .001) return;
                float side = dot(normalize(float2(d.z, -d.x)+1e-5), _SunDir.xz); float2 L = float2(side*.05, .06+.05*_SunDir.y); float p2 = Puff(q+L); float lit = saturate((p-p2)*2.3+.42+.55*saturate(y/max(top, .001)-.35)); lit = lerp(lit, smoothstep(.2, .8, lit), .6);
                float3 cc = lerp(_CloudDark.rgb, _CloudLit.rgb, lit); cc = lerp(cc, _Horizon.rgb, saturate(1-y/(high*.55))*.55); cc += _SunGlow.rgb*(pow(s, 6)*.7+pow(s, 60)*1.5)*(1-smoothstep(0, high*.4, den)*.85); c = lerp(c, cc, a*.93);
            }
            half4 frag(V i) : SV_Target
            {
                float3 d = normalize(i.d); if (_Under > .5) return half4(DeepWater(d), 1);
                float3 c = SkyBase(d); float s = saturate(dot(d, _SunDir.xyz)), veil = 0; if (d.y < -.02) return half4(HazeColour(d), 1);
                if (_SkyP.x > .01) c += Stars(d)*_SkyP.x*smoothstep(.0, .22, d.y);
                float3 r = normalize(cross(float3(0, 1, 0), _SunDir.xyz)), up = cross(_SunDir.xyz, r); float2 m = float2(dot(d, r), dot(d, up)); bool front = dot(d, _SunDir.xyz) > 0;
                if (_SkyP.w > .5)
                {   // the moon: large, as in a picture book, a few days before full
                    m /= .036; float l = length(m); if (front && l < 1.02) { float3 n = float3(m, sqrt(saturate(1-l*l))); float ph = saturate(dot(n, normalize(float3(.55, .25, .8)))*1.5+.03); float sea = N(m*.11+.3, 0).r*.6+N(m*.31+.1, 0).g*.4; c = lerp(c, (_SunCol.rgb*5.2+.2)*ph*lerp(.45, 1.05, smoothstep(.32, .62, sea))+c*.6, smoothstep(1.02, .97, l)); }
                    if (front) c += _SunCol.rgb*(exp(-l*.55)*.30+.05*exp(-l*.12));
                }
                else if (front) { float l = length(m); c += _SunCol.rgb*(smoothstep(.0285, .0245, l)*11+exp(-l*34)*.9); }
                // The high deck: two sheets of the same noise pulled apart, brighter where it thins towards the sun
                if (d.y > .02)
                {
                    float2 u = d.xz/(d.y+.24)*.085+_T*float2(.0011, .0004); float2 w = N(u*1.7+.2, 0).rg-.5; float k = N(u+w*.10, 0).r*.60+N(u*2.7+w*.2, 0).g*.27+(1-N(u*5.1, 0).b)*.13; float2 v = u+_SunDir.xz*.022; float k2 = N(v+w*.10, 0).r*.60+N(v*2.7+w*.2, 0).g*.27+(1-N(v*5.1, 0).b)*.13;
                    float lo = .80-_SkyP.y*.62, a = smoothstep(lo, lo+.20, k), lit = saturate((k-k2)*3.6+.58); float3 cc = lerp(_CloudDark.rgb, _CloudLit.rgb, lit)+_SunGlow.rgb*pow(s, 7)*1.2*(1-a*.6); c = lerp(c, cc, a*.88*smoothstep(.03, .22, d.y));
                    float ci = smoothstep(.55, .9, N(float2(u.x*.5+u.y*.2, u.y*2.6-u.x*.4)+w*.05+.4, 0).r)*.35*(1-a)*smoothstep(.05, .3, d.y); c = lerp(c, _CloudLit.rgb, ci);
                }
                Heaps(d, 7, .13, .018, _T*.00022, s, c); if (_SkyFine > .5) Heaps(d, 11, .062, .004, _T*.00012+.4, s, c);
                c = lerp(HazeColour(d), c, smoothstep(-.004, .035, d.y)); return half4(min(c, 60), 1);
            }
            ENDHLSL
        }
    }
}
