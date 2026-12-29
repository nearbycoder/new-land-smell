// Hot air over the vent: bends what is behind it. Tier 2 and 3 only (it needs the opaque texture), drawn before the sea and the smoke: neither is in that texture.
Shader "NLS/Haze2"
{
    Properties { _Billow("Billow", 2D) = "gray" {} _P("Strength", Float) = 0 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent-150" "IgnoreProjector"="True" }
        Pass
        {
            Name "Haze" Tags { "LightMode"="UniversalForward" } Blend SrcAlpha OneMinusSrcAlpha, Zero One ZWrite Off Cull Off ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Nls.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float4 _Billow_ST; float _P;
            CBUFFER_END
            TEXTURE2D(_Billow);
            struct A { float3 p : POSITION; float2 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; };
            V vert(A v) { V o; o.cs = TransformObjectToHClip(v.p); o.uv = v.uv; return o; }
            half4 frag(V i) : SV_Target
            {
                half2 q = i.uv*2-1; half a = saturate(1-dot(q, q)); a *= a; half2 n = SAMPLE_TEXTURE2D(_Billow, sampler_LinearRepeat, i.uv*float2(.5, .34)-float2(0, _T*.33)).gb-.5; n += SAMPLE_TEXTURE2D(_Billow, sampler_LinearRepeat, i.uv*float2(.9, .5)-float2(.3, _T*.52)).gb-.5;
                float2 u = i.cs.xy/_ScaledScreenParams.xy+n*a*_P*.022; return half4(SampleSceneColor(u), saturate(a*4));
            }
            ENDHLSL
        }
    }
}
