// Specks that hang in the water and drift: marine snow in the deep, with a few that glow. One mesh of quads that wraps round the camera, so it never runs out.
Shader "NLS/PostSnow"
{
    SubShader
    {
        Tags { "RenderType"="Transparent" "RenderPipeline"="UniversalPipeline" "Queue"="Transparent+20" }
        Pass
        {
            Tags { "LightMode"="UniversalForward" } Blend One One ZWrite Off Cull Off
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "Nls.hlsl"
            struct V { float4 cs : SV_POSITION; float2 uv : TEXCOORD0; half3 c : TEXCOORD1; };
            V vert(float3 p : POSITION, float2 uv : TEXCOORD0, float4 r : TEXCOORD1)
            {
                V o; const float box = 70; float3 cam = _WorldSpaceCameraPos+(-UNITY_MATRIX_V[2].xyz)*26; float3 q = p*box; q.y -= _T*(.12+.25*r.x); q.xz += float2(sin(_T*.21+r.y*40), cos(_T*.17+r.x*50))*.9; q = frac((q-cam)/box+.5)-.5; float edge = saturate((.5-max(max(abs(q.x), abs(q.y)), abs(q.z)))*8); float3 ws = cam+q*box;
                float d = distance(ws, _WorldSpaceCameraPos), size = (r.z > .93 ? .10 : .035+.06*r.w)*(1+d*.012); float3 vs = TransformWorldToView(ws); vs.xy += (uv-.5)*size*2; o.cs = TransformWViewToHClip(vs); o.uv = uv*2-1;
                half3 lit = _FogCol.rgb*2.2+_SunCol.rgb*.10+LavaLight(ws, half3(0, 1, 0))*.55; half glow = r.z > .93 ? saturate(sin(_T*(.5+r.x)+r.y*30)*1.4-.2) : 0; o.c = (lit*.5+glow*half3(.08, .75, .85)*(.25+_DeepP.x))*edge*saturate(d*.12-.2)*exp(-d*_FogP.x*.9)*_DeepP.y; return o;
            }
            half4 frag(V i) : SV_Target { half a = saturate(1-dot(i.uv, i.uv)); return half4(i.c*a*a, 0); }
            ENDHLSL
        }
    }
}
