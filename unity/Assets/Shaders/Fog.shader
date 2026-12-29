// Light you can see in the air. Pass 0 walks from the eye through the shadow map (or, under water, through bands of light from above), 1 rubs out the grain, 2 lays it over the picture without crossing edges.
Shader "NLS/Fog"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" } ZWrite Off ZTest Always Cull Off
        HLSLINCLUDE
        #pragma target 3.5
        #include "Nls.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        // The ray through this pixel and how far it goes: to the ground, or to the sea, which is not in the depth picture
        float Ray(float2 uv, out float3 v)
        {
            float raw = SampleSceneDepth(uv);
            #if !UNITY_REVERSED_Z
            raw = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
            #endif
            v = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP)-_WorldSpaceCameraPos; float len = length(v); v /= len; if (_Under < .5 && v.y < -.001) len = min(len, (_SeaY-_WorldSpaceCameraPos.y)/v.y); return max(len, .01);
        }
        ENDHLSL
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
            float2 frag(Varyings i) : SV_Target
            {
                float3 v, eye = _WorldSpaceCameraPos; float len = Ray(i.texcoord, v), jit = InterleavedGradientNoise(i.positionCS.xy, 0), sum = 0; const int N = 20;
                if (_Under > .5)
                {   // curtains of light: a pattern on the surface, carried down along the sun's direction
                    float reach = min(len, 90); [loop] for (int k = 0; k < N; k++) { float at = reach*(k+jit)/N; float3 p = eye+v*at; float2 q = (p.xz-_SunDir.xz/_SunDir.y*p.y); float a = NoiseLod(q*.012+_T*.0022, 0).g, b = NoiseLod(q.yx*.031-_T*.0035, 0).g; float r = smoothstep(.50, .80, a*.62+b*.45); sum += r*r*exp(-at*_FogP.x*1.1); } return float2(sum*reach/N, len);
                }
                // Only the air near the island is worth the walk: start where the ray comes under the haze's roof, and take even steps.
                float roof = _SeaY+34, a0 = 0; if (eye.y > roof) a0 = v.y < -.001 ? (roof-eye.y)/v.y : 1e5; float a1 = min(len, a0+150); if (a0 >= a1) return float2(0, len); float st = (a1-a0)/N;
                [loop] for (int k = 0; k < N; k++) { float at = a0+st*(k+jit); float3 p = eye+v*at; float n = NoiseLod(p.xz*.013+p.y*.011+_T*float2(.004, .0025), 0).r; float hgt = max(p.y-_SeaY, 0);
                #if defined(NLS_SHADOWS)
                    int c = (int)ComputeCascadeIndex(p); float lit = 1; if (c < 4) { float3 s = mul(_MainLightWorldToShadow[c], float4(p, 1)).xyz; lit = s.z <= 0 || s.z >= 1 ? 1 : SAMPLE_TEXTURE2D_SHADOW(_MainLightShadowmapTexture, sampler_LinearClampCompare, s); }
                #else
                    float lit = 1;
                #endif
                    sum += lit*st*(.45+1.1*n*n)*exp(-hgt*.055)*saturate((roof-p.y)*.1); }
                return float2(sum, len);
            }
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            float2 frag(Varyings i) : SV_Target
            {
                float2 px = _BlitTexture_TexelSize.xy, m = SAMPLE_TEXTURE2D_LOD(_BlitTexture, sampler_LinearClamp, i.texcoord, 0).xy; float s = 0, w = 0;
                [unroll] for (int y = -2; y <= 2; y++) [unroll] for (int x = -2; x <= 2; x++) { float2 q = SAMPLE_TEXTURE2D_LOD(_BlitTexture, sampler_LinearClamp, i.texcoord+px*float2(x, y), 0).xy; float k = exp(-abs(q.y-m.y)/(.05*m.y+.3)); s += q.x*k; w += k; } return float2(s/w, m.y);
            }
            ENDHLSL
        }
        Pass
        {
            Blend One One ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            half4 frag(Varyings i) : SV_Target
            {
                float3 v; float len = Ray(i.texcoord, v), s = 0, w = 1e-4; float2 px = _BlitTexture_TexelSize.xy, f = i.texcoord*_BlitTexture_TexelSize.zw-.5, b = floor(f); f -= b;
                [unroll] for (int y = 0; y < 2; y++) [unroll] for (int x = 0; x < 2; x++) { float2 q = SAMPLE_TEXTURE2D_LOD(_BlitTexture, sampler_PointClamp, (b+float2(x, y)+.5)*px, 0).xy; float k = (x ? f.x : 1-f.x)*(y ? f.y : 1-f.y)*(exp(-abs(q.y-len)/(.05*len+.3))+1e-3); s += q.x*k; w += k; } s /= w;
                float c = dot(v, _SunDir.xyz); if (_Under > .5) return half4((_SunCol.rgb*.02+_FogCol.rgb*.035)*s*_DeepP.z*(.55+.9*pow(saturate(c*.5+.5), 3)), 0);
                float g = .58, ph = (1-g*g)/pow(max(1+g*g-2*g*c, .02), 1.5)*.25; return half4(_SunCol.rgb*s*_FogP.x*_FogP.w*10*min(ph+.10, 1.2)*.55, 0);
            }
            ENDHLSL
        }
    }
}
