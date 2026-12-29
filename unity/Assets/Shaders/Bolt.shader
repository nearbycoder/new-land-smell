// Ribbons of light: lightning, the green vines of centuries passing. uv.x across, uv.y along, uv.z brightness.
Shader "NLS/Bolt"
{
    Properties { _Core("How white the middle is", Float) = 1 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+65" "IgnoreProjector"="True" }
        Pass
        {
            Name "Bolt" Tags { "LightMode"="UniversalForward" } Blend One One, Zero One ZWrite Off Cull Off ZTest LEqual
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Nls.hlsl"
            CBUFFER_START(UnityPerMaterial)
            float _Core;
            CBUFFER_END
            struct A { float3 p : POSITION; half4 c : COLOR; float3 uv : TEXCOORD0; };
            struct V { float4 cs : SV_POSITION; half4 c : COLOR; float3 uv : TEXCOORD0; };
            V vert(A v) { V o; o.cs = TransformWorldToHClip(v.p); o.c = v.c; o.uv = v.uv; return o; }
            half4 frag(V i) : SV_Target { half s = saturate(1-abs(i.uv.x*2-1)); half core = smoothstep(.72, .92, s); half3 c = i.c.rgb*(s*s*s*.55)+lerp(i.c.rgb, half3(1, 1, 1), _Core)*core*3; return half4(c*i.uv.z*i.c.a, 0); }
            ENDHLSL
        }
    }
}
