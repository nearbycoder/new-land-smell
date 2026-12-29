// An island you made long ago, seen across the water: its real shape, grown over with forest.
Shader "NLS/LandOld"
{
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" "Queue"="Geometry" }
        HLSLINCLUDE
        #pragma target 3.5
        #include "Nls.hlsl"
        struct A { float3 pos : POSITION; float3 nor : NORMAL; half4 col : COLOR; };
        ENDHLSL
        Pass
        {
            Name "ForwardLit" Tags { "LightMode"="UniversalForward" }
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct V { float4 cs : SV_POSITION; float3 ws : TEXCOORD0; float3 os : TEXCOORD1; half3 n : TEXCOORD2; half2 k : TEXCOORD3; };
            V vert(A v) { V o; o.ws = TransformObjectToWorld(v.pos); o.cs = TransformWorldToHClip(o.ws); o.os = v.pos; o.n = TransformObjectToWorldNormal(v.nor); o.k = v.col.rg; return o; }
            half4 frag(V i) : SV_Target
            {
                half4 a = Noise(i.os.xz/27), b = Noise(i.os.xz/7+i.os.y*.05); half3 n = normalize(i.n); half life = i.k.x+(a.g-.5)*.5+(b.g-.5)*.3, y = i.ws.y-_SeaY;
                half wood = smoothstep(.42, .56, life)*smoothstep(.42, .62, n.y+(b.r-.5)*.2), grass = smoothstep(.14, .24, life)*smoothstep(.55, .72, n.y+(b.r-.5)*.2);
                half3 c = lerp(half3(.075, .062, .054), half3(.13, .105, .08), b.g)*(.6+.8*b.r); c = lerp(c, half3(.085, .12, .03)*(.7+.6*b.g), grass); c = lerp(c, half3(.022, .055, .016)*(.45+1.3*b.b), wood);
                c = lerp(c, half3(.30, .26, .19), smoothstep(.9, .35, y+(b.g-.5)*.8)*smoothstep(.75, .9, n.y));
                n = normalize(n+half3(b.r-.5, 0, b.g-.5)*(.5+1.1*wood)); half3 v = normalize(_WorldSpaceCameraPos-i.ws);
                half3 sun = _SunCol.rgb*saturate(dot(n, _SunDir.xyz)); c = c*(sun+Ambient(n)*i.k.y*i.k.y); return half4(Haze(c, i.ws), 1);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ZWrite On ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            float4 vert(A v) : SV_POSITION { return TransformWorldToHClip(TransformObjectToWorld(v.pos)); }
            half4 frag(float4 p : SV_POSITION) : SV_Target { return p.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode"="DepthNormals" } ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            struct V { float4 cs : SV_POSITION; half3 n : TEXCOORD0; };
            V vert(A v) { V o; o.cs = TransformWorldToHClip(TransformObjectToWorld(v.pos)); o.n = TransformObjectToWorldNormal(v.nor); return o; }
            half4 frag(V i) : SV_Target { return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}
