// The look of a small thing photographed close: sharp where you look, soft in front of it and behind it. Pass 0 halves the picture and notes how soft each spot should be, 1 blurs on a spiral, 2 mixes.
Shader "NLS/PostTilt"
{
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" } ZWrite Off ZTest Always Cull Off
        HLSLINCLUDE
        #pragma target 3.5
        #include "Nls.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
        #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
        float4 _Tilt; // distance in focus, sharp range as a share of it, strength, share taken from the screen's height
        float Soft(float2 uv)
        {
            float raw = SampleSceneDepth(uv);
            #if !UNITY_REVERSED_Z
            raw = lerp(UNITY_NEAR_CLIP_VALUE, 1, raw);
            #endif
            float3 v = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP)-_WorldSpaceCameraPos; float len = length(v); v /= len; if (_Under < .5 && v.y < -.001) len = min(len, (_SeaY-_WorldSpaceCameraPos.y)/v.y);
            float d = 1-_Tilt.x/len, z = d > 0 ? d : -d*.28, a = saturate((z-_Tilt.y)*1.9), y = saturate(abs(uv.y-.47)*2.3-.42); return saturate(max(a*(1-_Tilt.w), 0)+y*_Tilt.w)*_Tilt.z;
        }
        ENDHLSL
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            half4 frag(Varyings i) : SV_Target { float2 p = _BlitTexture_TexelSize.xy*.5; half3 c = 0; [unroll] for (int k = 0; k < 4; k++) c += min(SAMPLE_TEXTURE2D_LOD(_BlitTexture, sampler_LinearClamp, i.texcoord+p*float2(k & 1 ? 1 : -1, k & 2 ? 1 : -1), 0).rgb, 12); return half4(c*.25, Soft(i.texcoord)); }
            ENDHLSL
        }
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            half4 frag(Varyings i) : SV_Target
            {
                half4 m = SAMPLE_TEXTURE2D_LOD(_BlitTexture, sampler_LinearClamp, i.texcoord, 0); if (m.a < .02) return m; half3 s = m.rgb; float w = 1; float2 r = _BlitTexture_TexelSize.y*float2(_BlitTexture_TexelSize.x/_BlitTexture_TexelSize.y, 1)*8.5*m.a;
                [unroll] for (int k = 1; k < 22; k++) { float a = k*2.39996, d = sqrt(k/21.0); half4 q = SAMPLE_TEXTURE2D_LOD(_BlitTexture, sampler_LinearClamp, i.texcoord+r*d*float2(cos(a), sin(a)), 0); float g = saturate(q.a*3-m.a*d+.25)*(1+Luma(q.rgb)*.6); s += q.rgb*g; w += g; } return half4(s/w, m.a);
            }
            ENDHLSL
        }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha ColorMask RGB
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment frag
            half4 frag(Varyings i) : SV_Target { half4 c = SAMPLE_TEXTURE2D_LOD(_BlitTexture, sampler_LinearClamp, i.texcoord, 0); return half4(c.rgb, smoothstep(.04, .30, c.a)); }
            ENDHLSL
        }
    }
}
