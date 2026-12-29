#ifndef NLS_HLSL
#define NLS_HLSL
/* The light, the air and the switches that every shader of the game shares. In every lit pass, before this include:
     #pragma target 3.5
     #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE          (every tier has at least two cascades, so this one is enough)
     #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION     (opaque passes only)
   A lit pixel is:  c = Surface(...); c += alb*Caustic(ws, n); c += glow; return half4(Haze(c, ws), 1);
   Normal maps: multiply their strength by _LabA.y (or use Bump). Noise, roughness, AO, SSS and rim switches are handled in here.
   All textures use the shared samplers, because WebGL2 has only 16 of them per shader. */
#if defined(_MAIN_LIGHT_SHADOWS_CASCADE)
#define NLS_SHADOWS 1
#endif
#if defined(_SCREEN_SPACE_OCCLUSION)
#define NLS_SSAO 1
#endif
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// Land
TEXTURE2D(_FieldA); TEXTURE2D(_FieldB); TEXTURE2D(_FieldC); TEXTURE2D(_HeatGlow);
float4 _Finger, _Vent0;                    // xyz, strength
// Sea, Sky, Air
TEXTURE2D(_Mirror); TEXTURE2D(_Caustics); TEXTURE2D(_Noise);
float _SeaY, _T, _MirrorOn, _Under;
float4 _SunDir, _SunCol, _Zenith, _Horizon, _Ground, _FogCol; // _SunDir.w: 1 day, 0 night; _FogCol.a: how much of it replaces the colour of the horizon
float4 _FogP;                              // density, falloff with height, base height, light scattered from the sun
float4 _SunGlow;                           // rgb: the sky around the sun, a: how tight
float4 _Look;                              // x ambient strength, y rim strength, z soft shadow width in texels, w number of quality tier
float4 _DeepP;                             // the deep act: x depth 0..1, y 1 while under water, z strength of the shafts, w how much of the surface can be seen from below
float4 _SeaA, _SeaB, _SeaP;                // water: shallow colour, deep colour, (wave height, wind 0..1, depth of the open sea, roughness added)
float4 _LabA, _LabB, _LabC;                // see CONTRACT.md: noise, normals, roughness, AO | soft shadows, SSS, mirror, caustics | rim, fog, bloom, ACES

float2 FieldUV(float2 xz) { return xz*(1.0/128)+.5; }
float  Luma(float3 c) { return dot(c, float3(.2126, .7152, .0722)); }
float4 Noise(float2 uv) { return lerp(.5, SAMPLE_TEXTURE2D(_Noise, sampler_LinearRepeat, uv), _LabA.x); }                  // tileable, four channels
float4 NoiseLod(float2 uv, float l) { return lerp(.5, SAMPLE_TEXTURE2D_LOD(_Noise, sampler_LinearRepeat, uv, l), _LabA.x); } // for vertex shaders and loops
float  Hash(float2 p) { float3 q = frac(p.xyx*.1031); q += dot(q, q.yzx+33.33); return frac((q.x+q.y)*q.z); }
half3  Bump(half3 n, half2 t, half k) { half3 a = abs(n.y) < .99 ? normalize(cross(half3(0, 1, 0), n)) : half3(1, 0, 0), b = cross(n, a); return normalize(n+(a*t.x+b*t.y)*k*_LabA.y); } // t = rg*2-1

// ---- the sky as light: a cheap gradient that Sky.shader paints on and that haze and reflections fade into, so there is never a seam at the horizon
float3 SkyBase(float3 d)
{
    float h = saturate(d.y), s = saturate(dot(d, _SunDir.xyz)), low = exp(-abs(d.y)*6);
    float3 c = lerp(_Horizon.rgb, _Zenith.rgb, pow(h, .45)); c += _SunGlow.rgb*(pow(s, 4)*.35*(.25+.75*low)+pow(s, max(_SunGlow.a, 1))*.8);
    return lerp(c, _Ground.rgb, smoothstep(0, -.3, d.y)*.85);
}
half3 Ambient(half3 n)
{
    half3 side = _Horizon.rgb+_SunGlow.rgb*.18*saturate(dot(n.xz, _SunDir.xz)*.6+.4), up = _Zenith.rgb*1.05+_Horizon.rgb*.3;
    half3 c = lerp(side*.72, up, saturate(n.y)); return lerp(c, _Ground.rgb, saturate(-n.y))*_Look.x;
}

// ---- shadow of the sun or the moon, 0 in the dark. Bilinear taps on a disc: soft, stable, no grain
float Shadow(float3 ws)
{
#if defined(NLS_SHADOWS)
    int k = (int)ComputeCascadeIndex(ws); if (k > 3) return 1;
    float3 s = mul(_MainLightWorldToShadow[k], float4(ws, 1)).xyz; if (s.z <= 0 || s.z >= 1) return 1;
    float2 px = _MainLightShadowmapSize.xy*_Look.z; float a;
    #define NLS_TAP(x, y) SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, float3(s.xy+px*float2(x, y), s.z))
    if (_LabB.x < .5) { float2 z = _MainLightShadowmapSize.zw; a = SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, float3((floor(s.xy*z*.5)*2+1)/z, s.z)); a = step(.5, a); }
    else
    {
        a = (NLS_TAP(-.38, -.92)+NLS_TAP(.92, -.38)+NLS_TAP(.38, .92)+NLS_TAP(-.92, .38))*.25;
        UNITY_BRANCH if (_Look.w > 1.5) a = a*.5+(NLS_TAP(0, 0)+NLS_TAP(-1.7, -.7)+NLS_TAP(.7, -1.7)+NLS_TAP(1.7, .7)+NLS_TAP(-.7, 1.7))*.1;
    }
    return lerp(1, a, _MainLightShadowParams.x*(1-GetMainLightShadowFade(ws)));
#else
    return 1;
#endif
}
half Ssao(float3 ws)
{
#if defined(NLS_SSAO)
    if (_LabA.w < .5) return 1; float4 c = mul(UNITY_MATRIX_VP, float4(ws, 1)); float2 u = c.xy/c.w*.5+.5;
    #if UNITY_UV_STARTS_AT_TOP
    u.y = 1-u.y;
    #endif
    return SampleAmbientOcclusion(u);
#else
    return 1;
#endif
}

// ---- how much sunlight is left at some depth: red goes first
half3 SunUnder(float3 ws) { float d = max(_SeaY-ws.y, 0)*(1-_Under); return exp(-d*half3(.20, .075, .055)); }
// Sunlight gathered into bright threads by the waves. Under water it lies on the bottom, just above the tide line it shimmers on wet rock.
half3 Caustic(float3 ws, half3 n)
{
    float d = _SeaY-ws.y; if (_LabB.w < .5 || d < -1.6 || d > 14 || _Under > .5) return 0;
    float2 q = ws.xz+_SunDir.xz/max(_SunDir.y, .3)*max(d, 0)+n.xz*.4; q *= .115; float t = _T*.022; float2 w = NoiseLod(ws.xz*.03+t*.6, 0).rg*.05;
    float2 a = q+w+float2(t, t*.6), b = q.yx*1.27+w.yx-float2(t*.8, -t*.9)+.37; float e = .0035+.0012*max(d, 0);
    half3 A, B; A.r = SAMPLE_TEXTURE2D(_Caustics, sampler_LinearRepeat, a+e).r; A.g = SAMPLE_TEXTURE2D(_Caustics, sampler_LinearRepeat, a).r; A.b = SAMPLE_TEXTURE2D(_Caustics, sampler_LinearRepeat, a-e).r;
    B.r = SAMPLE_TEXTURE2D(_Caustics, sampler_LinearRepeat, b+e).r; B.g = SAMPLE_TEXTURE2D(_Caustics, sampler_LinearRepeat, b).r; B.b = SAMPLE_TEXTURE2D(_Caustics, sampler_LinearRepeat, b-e).r;
    half3 c = min(A, B); c = c*c*4.5; half amt = d > 0 ? saturate(d*2.2)*exp(-d*.13)*saturate(n.y*.8+.3) : saturate(1+d/1.6)*.4*saturate(1.2-n.y);
    return c*amt*_SunCol.rgb*SunUnder(ws);
}

// ---- warm light of the vent and of hot lava nearby
half3 LavaLight(float3 ws, half3 n)
{
    float2 u = FieldUV(ws.xz); float in0 = saturate(8-16*max(abs(u.x-.5), abs(u.y-.5)));
    float2 o = float2(.028, 0); half4 c = SAMPLE_TEXTURE2D_LOD(_HeatGlow, sampler_LinearClamp, u, 0);
    half4 x1 = SAMPLE_TEXTURE2D_LOD(_HeatGlow, sampler_LinearClamp, u+o, 0), x0 = SAMPLE_TEXTURE2D_LOD(_HeatGlow, sampler_LinearClamp, u-o, 0), z1 = SAMPLE_TEXTURE2D_LOD(_HeatGlow, sampler_LinearClamp, u+o.yx, 0), z0 = SAMPLE_TEXTURE2D_LOD(_HeatGlow, sampler_LinearClamp, u-o.yx, 0);
    half4 a = (c*2+x1+x0+z1+z0)/6; float2 g = float2(Luma(x1.rgb)-Luma(x0.rgb), Luma(z1.rgb)-Luma(z0.rgb)); float gl = length(g), k = saturate(gl/(Luma(a.rgb)+.02));
    float3 dir = normalize(float3(g/max(gl, 1e-4)*k*1.4, lerp(.9, .35, k)*sign(a.a-ws.y+.6))); half3 r = a.rgb*(saturate(dot(n, dir))*.8+.2)*exp(-abs(ws.y-a.a)*.10)*in0;
    float3 v = _Vent0.xyz-ws; float d2 = dot(v, v); r += half3(1, .33, .07)*_Vent0.w*22*saturate(dot(n, v*rsqrt(d2+.01))*.6+.4)/(d2+9)*(1+.12*sin(_T*11)*sin(_T*7.3)); return r;
}

// ---- everything light does to a solid thing. alb linear, rough perceptual 0..1, sss = colour of the light that comes through, trans 0..1 = how thin it is (leaves .6, skin .25, glass .5)
half3 Surface(half3 alb, half3 n, half rough, half metal, half ao, half3 sss, half trans, float3 ws, float3 v)
{
    rough = clamp(lerp(.62, rough, _LabA.z), .06, 1); ao = lerp(1, ao, _LabA.w); trans *= _LabB.y; half3 L = _SunDir.xyz; half nl = dot(n, L), nv = saturate(dot(n, v));
    half sh = Shadow(ws+n*.06), scr = Ssao(ws); half occ = min(ao, scr), so = lerp(1, occ, .35); half3 sun = _SunCol.rgb*SunUnder(ws)*sh*so;
    half3 f0 = lerp(half3(.04, .04, .04), alb, metal), dif = alb*(1-metal); half3 c = dif*sun*saturate(nl);
    { half a = rough*rough, a2 = a*a; half3 h = normalize(L+v); half nh = saturate(dot(n, h)), lh = saturate(dot(L, h)); float d = nh*nh*(a2-1)+1.00001; c += min(a2/(d*d*max(.1, lh*lh)*(a*4+2)), 40)*f0*sun*saturate(nl); }
    if (trans > .001) { half wrap = saturate((nl+.5)/1.5)-saturate(nl), back = pow(saturate(dot(-v, normalize(L+n*.35))), 3); c += sss*_SunCol.rgb*lerp(.35, 1, sh)*so*trans*(wrap*.55+back*1.6+.12); }
    half3 amb = Ambient(n); c += dif*amb*occ;
    float3 r = reflect(-v, n); half fr = Pow4(1-nv)*(1-rough*.75); half3 env = lerp(SkyBase(r), amb, saturate(rough*1.5-.15)); c += env*(f0+(1-f0)*fr*.6)*occ*(1-rough*.45);
    if (_LabC.x > .5) { half e = pow(1-nv, 3.5); c += e*_Look.y*occ*(_SunCol.rgb*.35*(.3+.7*sh)*saturate(nl*.6+.55)+_Horizon.rgb*.35)*(.3+.7*sqrt(max(alb, 1e-4))); }
    half3 hot = LavaLight(ws, n); c += hot*(dif*occ+.045*Pow4(1-nv)+sss*trans*.2); return c;
}

// ---- the air. Under water in the last act it is the water
half3 DeepWater(float3 d) { half up = saturate(d.y*.5+.5); return lerp(_Ground.rgb, _FogCol.rgb, up*up*(.55+.9*up))+_SunCol.rgb*pow(saturate(dot(d, _SunDir.xyz)), 6)*.14*_DeepP.z; }
half3 HazeColour(float3 d) { if (_Under > .5) return DeepWater(d); half3 c = SkyBase(normalize(float3(d.x, max(d.y*.3, .012), d.z))); return lerp(c, _FogCol.rgb, _FogCol.a); }
half3 Haze(half3 c, float3 ws)
{
    if (_LabC.y < .5) return c; float3 v = ws-_WorldSpaceCameraPos; float len = length(v); float3 d = v/max(len, .001);
    if (_Under > .5) { half3 t = exp(-len*_FogP.x*half3(1.9, 1.0, .72)); return c*t+DeepWater(d)*(1-t); } // red is gone after a few metres, blue goes a long way
    float k = max(_FogP.y, 1e-3), eye = abs(_WorldSpaceCameraPos.y-_FogP.z), y0 = min(eye*k, 40), dy = (ws.y-_FogP.z-eye)*k; // the mirror's camera is below the sea: give it the air of the one above
    float od = _FogP.x*len*exp(-y0)*(abs(dy) > .001 ? (1-exp(-clamp(dy, -40, 40)))/dy : 1); half f = 1-exp(-max(od, 0));
    half s = saturate(dot(d, _SunDir.xyz)); half3 fc = HazeColour(d)+_SunCol.rgb*_FogP.w*(pow(s, 8)*.35+pow(s, 2)*.06); return lerp(c, fc, f*.97);
}

// ---- one texture seen along the three axes; plus the same for a normal map (rg normal, b AO, a height)
half3 TriW(half3 n) { half3 w = abs(n); w = w*w; w = w*w; return w/(w.x+w.y+w.z); }
half4 Tri4(TEXTURE2D_PARAM(tex, smp), float3 p, half3 n) { half3 w = TriW(n); return SAMPLE_TEXTURE2D(tex, smp, p.zy)*w.x+SAMPLE_TEXTURE2D(tex, smp, p.xz)*w.y+SAMPLE_TEXTURE2D(tex, smp, p.xy)*w.z; }
half3 Tri(TEXTURE2D_PARAM(tex, smp), float3 p, half3 n) { return Tri4(TEXTURE2D_ARGS(tex, smp), p, n).rgb; }
half3 TriBump(TEXTURE2D_PARAM(tex, smp), float3 p, half3 n, half k)
{
    half3 w = TriW(n); half2 x = SAMPLE_TEXTURE2D(tex, smp, p.zy).rg*2-1, y = SAMPLE_TEXTURE2D(tex, smp, p.xz).rg*2-1, z = SAMPLE_TEXTURE2D(tex, smp, p.xy).rg*2-1;
    return normalize(n+(half3(0, x.y, x.x)*w.x+half3(y.x, 0, y.y)*w.y+half3(z.x, z.y, 0)*w.z)*k*_LabA.y);
}
#endif
