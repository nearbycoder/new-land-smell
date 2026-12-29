// The inside of the volcano: cut rock, magma, rock buds, crystals, props, the wet mirror floor, the slab of sea at the top, sparks and the dive.
// Self-contained on purpose: the lights here are magma and crystals, never the sun, so nothing of the island's lighting is needed.
Shader "NLS/Inside"
{
    Properties
    {
        _P("bud: open, grow, glow, shake", Vector) = (0,0,0,0)
        _Q("bud: seed, hot, focus, dim", Vector) = (0,0,0,1)
        _Tint("tint", Color) = (1,1,1,1)
        _M("crystal: 1 = molten core, height", Vector) = (0,1,0,0)
        [HideInInspector] _Src("", Float) = 1 
        [HideInInspector] _Dst("", Float) = 0 
        [HideInInspector] _ZW("", Float) = 1 
        [HideInInspector] _ZT("", Float) = 4 
        [HideInInspector] _Cull("", Float) = 2
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "RenderPipeline"="UniversalPipeline" }
        HLSLINCLUDE
        #pragma target 3.5
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        CBUFFER_START(UnityPerMaterial)
        float4 _P, _Q; half4 _Tint, _M; float _Src, _Dst, _ZW, _ZT, _Cull;
        CBUFFER_END
        float4 _InO, _InLamp, _InLampC, _InSky, _InSea, _InSun, _InPar;       // origin; gallery lamp; colours of the world outside; par: time, surge, flow, veil
        float4 _InA[8], _InC[8], _InLife[8], _InBurst[4], _InBurstC[4]; float4 _InMirrorP; float4 _MA[36], _MB[36], _MC[36], _MD[36];         // _M*: what the workshop's materials are made of (Models.cs)
        TEXTURE2D(_InNoise); SAMPLER(sampler_InNoise); TEXTURE2D_ARRAY(_InTexA); SAMPLER(sampler_InTexA); TEXTURE2D_ARRAY(_InTexN); SAMPLER(sampler_InTexN); TEXTURE2D(_InMirror); SAMPLER(sampler_InMirror);
        #define INSIDE_T _InPar.x
        #define CY0 -6.2
        #define STEP 11.0
        struct InA { float3 pos : POSITION; float4 nor : NORMAL; float4 col : COLOR; float4 uv : TEXCOORD0; };
        struct InV { float4 cs : SV_POSITION; float3 p : TEXCOORD0; half3 n : TEXCOORD1; float4 uv : TEXCOORD2; float3 os : TEXCOORD3; half4 col : TEXCOORD4; float4 uv1 : TEXCOORD5; };
        float4 Nz(float2 u) { return SAMPLE_TEXTURE2D(_InNoise, sampler_InNoise, u); }
        float4 NzL(float2 u) { return SAMPLE_TEXTURE2D_LOD(_InNoise, sampler_InNoise, u, 0); }
        float H1(float n) { return frac(sin(n*91.345+3.1)*4375.85); }
        float3 H3(float2 c) { float3 q = float3(dot(c, float2(127.1, 311.7)), dot(c, float2(269.5, 183.3)), dot(c, float2(419.2, 371.9))); return frac(sin(q)*4375.85); }
        // The course of the vent pipe: it swings from one side of each chamber to the other side of the next. The same words are in Inside.cs.
        float Pipe(float y) { float u = y-CY0, c = cos(u*PI/STEP), s = -5.5*c*(1.5-.5*c*c)*(1-smoothstep(1.5, 7, u)); return lerp(s, 0, smoothstep(-STEP*4.22, -STEP*4.64, u)); }
        float PipeD(float2 p, out float slope) { float a = Pipe(p.y); slope = (Pipe(p.y+.05)-a)*20; float d = (p.x-a)/sqrt(1+slope*slope); float below = max(CY0-STEP*4.68-p.y, 0); return sqrt(d*d+below*below)*(d < 0 ? -1 : 1); }

        // Rock buds: six petals of stone on hinges at the foot, opened here in the vertex shader. A petal is a sixth of the circle, so its own middle is all it needs to know.
        void BudMove(inout float3 p, inout float3 n)
        {
            #if defined(IN_BUD)
            float an = (floor(atan2(p.x, p.z)/1.0472)+.5)*1.0472, s = sin(an), c = cos(an); float3 q = float3(p.x*c-p.z*s, p.y-.02, p.x*s+p.z*c-.26), m = float3(n.x*c-n.z*s, n.y, n.x*s+n.z*c);
            float w = (_P.x*(1+.22*sin(an*3.7+_Q.x*9))+.16*sin(saturate(_P.x)*3.14))*(.45+.55*smoothstep(-.1, .98, p.y))*smoothstep(.0, .06, length(p.xz)*1.2-.12*step(p.y, .12)+.2*p.y)+_P.w*.10*sin(INSIDE_T*47+an*7)+.02*_P.z*sin(INSIDE_T*2.1+an); float sw = sin(w), cw = cos(w);
            q = float3(q.x, .02+q.y*cw-q.z*sw, .26+q.y*sw+q.z*cw); m = float3(m.x, m.y*cw-m.z*sw, m.y*sw+m.z*cw); p = float3(q.x*c+q.z*s, q.y, -q.x*s+q.z*c); n = float3(m.x*c+m.z*s, m.y, -m.x*s+m.z*c);
            #elif defined(IN_CRYSTAL)
            p *= _P.y*(1+.02*sin(INSIDE_T*1.7+_Q.x*9)); 
            #endif
            #if defined(IN_BUD) || defined(IN_CRYSTAL)
            p.xz += _P.w*.05*float2(sin(INSIDE_T*61), sin(INSIDE_T*53+2)); 
            #endif
        }
        // A straight length of throat follows the course of the pipe. _P: from y, to y, width; _Q.y: metres already run
        void Bend(inout float3 p, inout float3 n)
        {
            #if defined(IN_THING)
            if (_P.w > .5) { float t = p.y/4, y = lerp(_P.x, _P.y, t), a = Pipe(y), s = (Pipe(y+.05)-Pipe(y-.05))*10, l = rsqrt(1+s*s); float2 d = float2(s, 1)*l, r = float2(d.y, -d.x); p = float3(float2(a, y)+r*p.x*_P.z, (p.z-.35)*_P.z+.14); n = float3(d*n.y+r*n.x, n.z); }
            #endif
        }
        InV Vert(InA v)
        {
            InV o; float3 p = v.pos, n = v.nor.xyz; BudMove(p, n); Bend(p, n); o.os = v.pos; float3 w = TransformObjectToWorld(p); o.p = w-_InO.xyz; o.n = TransformObjectToWorldNormal(n); o.uv = v.uv; o.col = v.col; o.uv1 = 0;
            #if defined(IN_BUD) || defined(IN_CRYSTAL) || defined(IN_THING)
            int r = (int)(v.uv.x*255+.5); float3 k = v.col.rgb; k *= k*(k*.3+.7); o.col = half4(lerp(_MA[r].rgb, k, v.col.a), saturate(v.nor.w*1.004)); o.uv = float4(_MA[r].a, _MC[r].x, _MC[r].y, _MB[r].a); o.uv1 = float4(_MC[r].z, _MC[r].w, _MD[r].x, _MD[r].y);
            #endif
            o.cs = TransformWorldToHClip(w); return o;
        }
        ENDHLSL

        Pass
        {
            Name "Inside" Tags { "LightMode"="UniversalForward" }
            Blend [_Src] [_Dst] 
            ZWrite [_ZW] 
            ZTest [_ZT] 
            Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex VertF
            #pragma fragment Frag
            #pragma multi_compile_local IN_WALL IN_MAGMA IN_BUD IN_CRYSTAL IN_THING IN_POOL IN_SEA IN_SPARK IN_VEIL
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            half3 Fire(half h) { h = max(h, 0); return half3(1.0, .30, .045)*h*1.5+half3(1.0, .62, .18)*h*h*1.5+half3(.5, .55, .5)*h*h*h; }
            float3 Seen(float y) { float k = clamp((CY0-y)/STEP, 0, 5); int a = (int)min(k, 4.0); float f = smoothstep(.3, .7, k-a); return lerp(_InLife[a].xyz, _InLife[a+1].xyz, f); }

            // All light down here. ao keeps the caves deep; wrap lets rock glow at its thin edges.
            half3 Lit(float3 p, half3 n, half3 v, half3 alb, half rough, half f0, half ao, half3 thru)
            {
                half3 seen = Seen(p.y); half up = n.y*.5+.5, top = saturate(exp(min(p.y+1.5, 0)*.17)); half nv = saturate(dot(n, v)), a2 = max(rough*rough, .004); a2 *= a2; half fr = pow(1-nv, 5);
                half3 c = alb*ao*(lerp(half3(.020, .017, .024), half3(.030, .038, .062), up)+top*_InSky.rgb*(.10+.34*up));
                // gallery lamp: rakes across the cut so every ledge has a lit and a dark side
                { half3 l = normalize(_InLamp.xyz); half nl = saturate(dot(n, l)); half3 h = normalize(l+v); half nh = saturate(dot(n, h)); half q = nh*nh*(a2-1)+1; float2 s = p.xy-_InLampC.xy; half k = _InLamp.w*exp(-dot(s, s)*.0052)*(.25+.75*ao); c += (alb*(nl+.06)+min(a2/(q*q)*.08, 5)*f0*nl*8)*k*_InSun.rgb*(.14+.86*seen.y); }
                // the pipe is one long lamp
                { float sl; float d = PipeD(p.xy, sl); half3 l = float3(-d, d*sl, .55-p.z)/sqrt(d*d*(1+sl*sl)+(.55-p.z)*(.55-p.z)+.02); half dist = d*d+(p.z-.3)*(p.z-.3); half nl = saturate(dot(n, l)*.72+.28); half3 h = normalize(l+v); half nh = saturate(dot(n, h)); half q = nh*nh*(a2-1)+1; half on = step(p.y, 4.5); half k = (1+_InPar.y*1.1)*3.1/(1+dist*1.05)*exp(-dist*.028)*on*(.35+.65*seen.y); c += half3(1, .31, .065)*k*ao*(alb*nl+min(a2/(q*q)*.08, 4)*f0*5*saturate(dot(n, l)+.1)+thru*.4); }
                [unroll] for (int i = 0; i < 8; i++)
                {
                    float3 d = _InA[i].xyz-p; half dd = dot(d, d), R = _InA[i].w; half at = saturate(1-dd/(R*R)); at = at*at/(1+dd*.42); half3 l = d*rsqrt(max(dd, .01)); half nl = saturate(dot(n, l)*.8+.2); half3 h = normalize(l+v); half nh = saturate(dot(n, h)); half q = nh*nh*(a2-1)+1;
                    c += _InC[i].rgb*at*lerp(ao, 1, .15)*(alb*nl+min(a2/(q*q)*.08, 6)*(f0+fr*.4)*6*saturate(dot(n, l)+.05)+thru*pow(saturate(dot(-l, n)*.6+.4), 2));
                }
                return c;
            }
            // Light hanging in the air. For a lamp in even haze the sum along a line of sight has an exact answer, so there is nothing to march.
            half3 Air(half3 c, float3 p)
            {
                float3 e = _WorldSpaceCameraPos-_InO.xyz, d = p-e; float L = length(d); d /= L; half3 a = 0;
                [unroll] for (int i = 0; i < 6; i++) { float3 q = _InA[i].xyz-e; float b = dot(q, d); float h = sqrt(max(dot(q, q)-b*b, .10)); float s = (atan((L-b)/h)+atan(b/h))/h; a += _InC[i].rgb*max(s-.20, 0)*_InC[i].a*saturate(1.25-h/_InA[i].w); }
                float sl; float g = abs(PipeD(p.xy, sl)); a += half3(1, .27, .05)*.075*exp(-g*.75)*(1+_InPar.y*1.5)*(.3+.7*Seen(p.y).y)*step(p.y, 5);
                half drift = .75+.5*NzL(p.xy*.045+float2(INSIDE_T*.006, -INSIDE_T*.018)).g; return c+a*drift;
            }
            half4 End(half3 c, float3 p) { return half4(min(max(c, 0), 60), 1); }

            void Rock(float3 p, half3 n0, float layer, float scale, out half4 a, out half3 bump, out half occ)
            {
                float3 q = p*scale; half3 w = abs(n0); w = pow(w, 4); half s = max(w.x, w.y); half k = w.z/(w.z+s+1e-4); float2 d1x = ddx(q.xy), d1y = ddy(q.xy); bool X = w.x > w.y; float2 u2 = X ? q.zy : q.xz; float3 dx = ddx(q), dy = ddy(q); float2 d2x = X ? dx.zy : dx.xz, d2y = X ? dy.zy : dy.xz;
                half4 a1 = SAMPLE_TEXTURE2D_ARRAY_GRAD(_InTexA, sampler_InTexA, q.xy, layer, d1x, d1y), a2 = SAMPLE_TEXTURE2D_ARRAY_GRAD(_InTexA, sampler_InTexA, u2, layer, d2x, d2y), b1 = SAMPLE_TEXTURE2D_ARRAY_GRAD(_InTexN, sampler_InTexN, q.xy, layer, d1x, d1y), b2 = SAMPLE_TEXTURE2D_ARRAY_GRAD(_InTexN, sampler_InTexN, u2, layer, d2x, d2y);
                a = lerp(a2, a1, k); half2 t1 = b1.xy*2-1, t2 = b2.xy*2-1; bump = half3(t1, 0)*k+(X ? half3(0, t2.y, t2.x) : half3(t2.x, 0, t2.y))*(1-k); occ = lerp(b2.b, b1.b, k);
            }
            // Nearest cell of a jittered grid: x distance, y id, zw towards its middle.
            float4 Cells(float2 u) { float2 c = floor(u), f = u-c; float4 b = float4(9, 0, 0, 0); [unroll] for (int j = -1; j <= 1; j++) [unroll] for (int i = -1; i <= 1; i++) { float2 g = float2(i, j); float3 h = H3(c+g); float2 d = g+h.xy-f; float k = dot(d, d); if (k < b.x) b = float4(k, h.z, d); } b.x = sqrt(b.x); return b; }
            // Moving magma: bright streams between dark rafts of crust. u across -1..1, v metres along
            half3 Melt(float2 u, float heat, float speed, float3 p, half3 n, half3 v)
            {
                float fl = _InPar.z*speed, w = 1-u.x*u.x*.55; float2 q = float2(u.x*.13, (u.y+fl*w)*.10); float4 a = Nz(q+.013*sin(u.y*2+INSIDE_T)), b = Nz(q*float2(2.3, 1.9)+(a.rg-.5)*.22+float2(.3, fl*.04));
                half crust = smoothstep(.44, .60, a.r*.55+b.g*.5+abs(u.x)*.10*speed-.12*_InPar.y), seam = smoothstep(.10, 0, abs(b.r-.5))*.6; half hot = heat*(1.12-.74*crust+.40*seam*crust+.35*(b.b-.5))+_InPar.y*.35; hot *= .92+.16*sin(INSIDE_T*2.3+u.y*.7);
                half3 c = Fire(hot)*1.35; n = normalize(n+half3(b.r-.5, b.g-.5, 0)*1.1*crust); c = lerp(c, c*.55+Lit(p, n, v, half3(.045, .032, .030), .38, .06, 1, 0), crust*.9); return c*(.68+.5*saturate(dot(n, v)))*lerp(.16, 1, Seen(p.y).y);
            }
            half3 Hue(float i) { return i < .5 ? half3(1.0, .62, .16) : i < 1.5 ? half3(1.0, .30, .20) : i < 2.5 ? half3(.10, .86, .62) : i < 3.5 ? half3(.30, .50, 1.0) : i < 4.5 ? half3(.95, .36, .78) : half3(1.0, .42, .12); }

            #if defined(IN_WALL)
            half4 Shade(InV i)
            {
                float3 p = i.p; half3 n0 = normalize(i.n), v = normalize(_WorldSpaceCameraPos-_InO.xyz-p); half cave = i.col.g, soil = i.col.a; float r = i.uv.x, ci = i.uv.y; half ao = i.col.r;
                float4 A = Nz(p.xy*.031), B = Nz(p.xy*.17+p.z*float2(.13, .09)), C = Nz(p.xy*.083+p.z*.05+.37);
                // the layers: folded, slipped along two faults, thick and thin
                float s = p.y+2.6*(A.r-.5)+.5*(B.g-.5)+.45*sin(p.x*.23+1); s += .85*step(0, p.x-9.5-p.y*.22)-.6*step(0, -p.x-10.5+p.y*.12); float b = s*.95+.30*sin(s*1.1)+.10*sin(s*2.9), id = floor(b), f = b-id, h = H1(id), h2 = H1(id+17.3);
                float layer = h < .42 ? 2.0 : h < .72 ? 1.0 : 0.0; if (soil > .5) layer = 4; half4 a; half3 bump; half occ; Rock(p, n0, layer, .26, a, bump, occ);
                half3 tint = h2 < .30 ? half3(.60, .62, .70) : h2 < .52 ? half3(1.0, .50, .32) : h2 < .66 ? half3(1.35, .98, .58) : h2 < .82 ? half3(.62, .54, .74) : half3(.42, .46, .54); half g = dot(a.rgb, .3333);
                half3 alb = lerp(a.rgb, g.xxx, .4)*tint*1.35+.012; alb *= .70+.65*B.r; half rough = saturate(a.a*.9+.05), f0 = .04;
                half fine = Nz(float2(p.x*.05, s*1.35)).b; alb *= .72+.6*fine; half line_ = smoothstep(.07, .0, f)+.7*smoothstep(.05, .0, abs(f-.55-.2*(B.b-.5))); alb = lerp(alb, alb*half3(.30, .24, .22), saturate(line_)*(1-cave)); 
                if (soil > .5) { alb = a.rgb*half3(.75, .52, .34)*(.6+.7*B.g)+.008; rough = .92; }
                half3 n = normalize(n0+bump*lerp(.85, .6, cave)); half3 emit = 0, thru = 0; ao *= lerp(1, occ, .7); half face = saturate(n0.z*1.6-.5)*(1-cave);
                // agate rings follow the outline of each chamber where the saw went through it
                float e = r-1; float ring = e*46+(B.r-.5)*5+(C.g-.5)*7; half ag = smoothstep(.004, .018, e)*smoothstep(.17, .145, e+.11*(C.r-.5)+.03*(B.g-.5))*face;
                if (ag > .01) { half3 hu = Hue(ci); half q = frac(ring*.5), w = frac(ring*.13+.3); half3 k = lerp(half3(.36, .26, .20), half3(.74, .66, .56), smoothstep(.1, .45, q)*smoothstep(.95, .6, q)); k = lerp(k, hu*.55+.06, smoothstep(.35, .7, w)*.75); k = lerp(k, half3(.09, .05, .04), smoothstep(.93, 1, q)+smoothstep(.06, 0, q)); k *= .75+.5*Nz(p.xy*1.3).b; alb = lerp(alb, k*.8, ag); rough = lerp(rough, .13+.12*q, ag); f0 = lerp(f0, .06, ag); n = normalize(lerp(n, normalize(n0+bump*.07), ag)); thru = k*hu*.55*ag; ao = lerp(ao, 1, ag*.6); }
                // sliced nodules, vesicles, and the crystal lining of the caves share one cell search
                float sc = cave > .5 ? 3.1 : h2 > .55 ? 2.4 : .30; float2 cu = cave > .5 ? (abs(n0.x) > max(abs(n0.y), abs(n0.z)) ? p.zy : abs(n0.y) > abs(n0.z) ? p.xz : p.xy) : p.xy; float4 ce = Cells(cu*sc+(B.rg-.5)*.35);
                if (cave > .5)
                {
                    half dr = smoothstep(.40, .56, C.r+.16*(1-saturate(r))+.1*(B.b-.5)); half3 fh = frac(ce.y*float3(17.1, 31.7, 57.3)); half3 fn = normalize(n0+(fh-.5)*1.5+half3(ce.zw, 0)*.5); half3 hu = Hue(ci); half3 k = lerp(half3(.16, .13, .14), hu*.45+.10, .35+.5*fh.x)*(.5+.8*smoothstep(.62, .1, ce.x)); 
                    alb = lerp(alb*.9, k, dr); n = normalize(lerp(n, fn, dr*.85)); rough = lerp(rough, .16+.2*fh.y, dr); f0 = lerp(f0, .08, dr); thru = hu*k*.8*dr; ao *= lerp(1, smoothstep(.75, .35, ce.x)*.5+.5, dr);
                    half gl = step(.86, fh.z)*dr*pow(saturate(sin(INSIDE_T*(.5+fh.x)+fh.y*40+dot(v.xy, 60))), 12); emit += hu*gl*1.6*Seen(p.y).y*(.25+Seen(p.y).x);
                }
                else if (h2 > .55 && soil < .5) { half m = step(.38, ce.y)*face*(1-ag), R = .16+.26*frac(ce.y*7.7); half pit = smoothstep(R, R-.07, ce.x)*m; half rim = smoothstep(.06, 0, abs(ce.x-R))*m; n = normalize(n-half3(ce.zw/max(ce.x, .05), 0)*rim*1.1); alb *= 1-.72*pit; ao *= 1-.6*pit; if (frac(ce.y*13.7) > .72) { alb = lerp(alb, half3(.62, .60, .56), pit*.8); rough = lerp(rough, .25, pit); } }
                else if (soil < .5) { half R = .13+.17*frac(ce.y*5.3), wob = .05*(B.r+Nz(p.xy*.6).g-1); half m = step(.45, ce.y)*face*(1-ag)*step(1.22, r+cave); half in_ = smoothstep(R+.012, R, ce.x+wob)*m; if (in_ > .01) { float q = (ce.x+wob)*72; half b1 = frac(q*.5+ce.y*3), b2 = frac(q*.17+ce.y*9); half3 hu = Hue(floor(ce.y*31)%5); half3 k = lerp(half3(.33, .22, .16), half3(.80, .74, .64), smoothstep(.1, .5, b1)*smoothstep(.95, .7, b1)); k = lerp(k, hu*.5, step(.6, b2)*.7); half core = smoothstep(R*.42, R*.30, ce.x+wob); k = lerp(k, half3(.03, .03, .04)+hu*.12*step(.5, H3(floor(p.xy*9)).x), core); alb = lerp(alb, k*.8, in_); rough = lerp(rough, .12, in_); n = normalize(lerp(n, n0, in_*.9*(1-core))); thru += k*hu*.3*in_; } }
                // hairline cracks near the heat glow from behind, more of them as the chamber wakes
                float sl; float pd = abs(PipeD(p.xy, sl)); half3 seen = Seen(p.y); float2 cu2 = p.xy*.21+p.z*.17; half cr = abs(Nz(cu2+(B.rg-.5)*.05).r-.5); half crk = smoothstep(.030, .0, cr+.02*B.b); half heat = saturate(1.15-pd*.42)+.55*seen.x*saturate(1.6-r)*(1-cave*.4); half pulse = .75+.25*sin(INSIDE_T*1.3+p.y*.8)+_InPar.y*1.2; emit += Fire(crk*heat*.62*pulse)*(1-ag)*(.2+.8*seen.y); alb *= 1-.5*crk;
                half scorch = smoothstep(2.1, .85, pd)*(1-cave); alb = lerp(alb, alb*half3(.30, .24, .24), scorch); rough = lerp(rough, .30, scorch*.8); f0 = lerp(f0, .06, scorch); emit += Fire(smoothstep(1.02, .70, pd)*.38*(1+_InPar.y))*(1-cave)*(.3+.7*seen.y)*step(p.y, 4.5);
                // sea water finds its way in: dark shining runs that creep down
                half run = Nz(float2(p.x*.47+.04*B.r, p.y*.035+INSIDE_T*.006)).g; half wet = saturate(i.col.b*1.5*smoothstep(.45, .62, run)+i.col.b*.35)*(1-scorch); alb *= 1-.42*wet; rough = lerp(rough, .10+.10*Nz(p.xy*.7+float2(0, INSIDE_T*.05)).r, wet*.9); f0 = lerp(f0, .05, wet); n = normalize(lerp(n, normalize(n0+bump*.35), wet*.6));
                half gli = H3(floor(p.xy*17)).z; emit += step(.9965, gli)*face*half3(1, .85, .6)*pow(saturate(sin(gli*9000+dot(v, half3(37, 29, 11)))), 24)*1.4*(.2+.8*seen.y);
                #if defined(_SCREEN_SPACE_OCCLUSION)
                ao *= GetScreenSpaceAmbientOcclusion(GetNormalizedScreenSpaceUV(i.cs)).indirectAmbientOcclusion;
                #endif
                half3 c = Lit(p, n, v, alb, rough, f0, ao, thru*ao)+emit; half rim = pow(1-saturate(dot(n0, v)), 4)*ao; c += rim*alb*half3(.5, .30, .2)*.5*seen.y;
                c *= lerp(.10, 1, saturate(seen.y+saturate(.8-pd*.4)*.4)); return End(Air(c, p), p);
            }
            #elif defined(IN_MAGMA)
            half4 Shade(InV i) { float3 p = i.p; half3 v = normalize(_WorldSpaceCameraPos-_InO.xyz-p); return End(Air(Melt(i.uv.xy, i.uv.z, i.uv.w, p, normalize(i.n), v), p), p); }
            #elif defined(IN_BUD)
            // The shell: dark stone outside, amber lining inside. The broken edges sit in the seams, so when they glow the light leaks out between the petals.
            half4 Shade(InV i, half ff)
            {
                float3 p = i.p; half3 n0 = normalize(i.n), v = normalize(_WorldSpaceCameraPos-_InO.xyz-p); half in_ = step(i.uv1.x, -.5); float3 o = i.os+_Q.x*7; half3 hu = _Tint.rgb; half4 a; half3 bump; half occ; Rock(o, normalize(abs(i.os)+.01), 2, .62, a, bump, occ); half ao = i.col.a*lerp(1, occ, .6);
                float4 B = Nz(o.xy*.9+o.z*.7); half g = dot(a.rgb, .3333); half3 alb = i.col.rgb*(.55+1.7*g)*(.7+.7*B.r)*2.1; half rough = saturate(a.a*.75+.02), f0 = .045; half3 n = normalize(n0+bump*.8), thru = 0, emit = 0; half pulse = .74+.26*sin(INSIDE_T*2.2+_Q.x*30), glow = _P.z, y = saturate(i.os.y);
                half vein = smoothstep(.040, 0, abs(Nz(o.xy*.55+o.z*.4).r-.5))*(1-in_); half3 warm = lerp(hu, half3(1, .50, .13), .45);
                if (in_ > .5) { alb = i.col.rgb*lerp(half3(1, 1, 1), hu*1.6, .45)*.85; rough = .22; f0 = .06; n = normalize(n0+bump*.2); thru = hu*.5; emit += warm*glow*pulse*(lerp(2.6, .16, saturate(_P.x))+.55*saturate(_P.x)*pow(1-y, 3)); }
                emit += warm*vein*.8*glow*pulse*(1-.7*saturate(_P.x))+Fire(vein*_Q.y*1.3+in_*_Q.y);
                half3 c = Lit(p, n, v, alb, rough, f0, ao, thru)+emit; half rim = pow(1-saturate(dot(n0, v)), 3); c += rim*(1-in_)*(hu*.30*glow+.02+_Q.z*half3(1, .72, .38)*.9); c *= _Q.w; return End(Air(c, p), p);
            }
            #elif defined(IN_CRYSTAL)
            // Clear stone with a lamp in its root: bright where light travels lengthwise, edges catch the room. _M.x: 1 the molten core of a sleeping bud
            half4 Shade(InV i, half ff)
            {
                float3 p = i.p; half3 n0 = normalize(i.n), v = normalize(_WorldSpaceCameraPos-_InO.xyz-p); half3 hu = _Tint.rgb; float3 o = i.os; float4 B = Nz(o.xy*.8+o.z*.6+_Q.x), F = Nz(o.xy*2.1-o.z*1.7); half nv = saturate(dot(n0, v)); half3 n = normalize(n0+(B.rgb-.5)*.10); half L = dot(i.col.rgb, half3(.3, .5, .2));
                if (_M.x > .5 || i.uv.z > 1) { half3 c = lerp(hu, half3(1, .5, .12), .5)*(_P.z*(1.6+1.4*L)+_Q.y*4)*(.7+.6*B.r); return End(Air(c*_Q.w, p), p); }
                float3 rd = refract(-v, n, .66); half inner = Nz((o.xy+rd.xy*.55+rd.z*.3)*.9+_Q.x).g; half flaw = smoothstep(.54, .72, inner)+.5*smoothstep(.05, 0, abs(F.r-.5)); half y = saturate(o.y/max(_M.y, .1)); half g = _P.z*(.85+.15*sin(INSIDE_T*1.6+_Q.x*20));
                half3 body = lerp(hu*hu, hu, .3)*(.06+.5*L); half3 emit = hu*g*(.70*pow(1-y, 1.5)+.36*flaw+.10+.30*L)+lerp(hu, 1, .6)*g*(pow(1-y, 5)*.55+pow(nv, 6)*.30*flaw+.25*smoothstep(.75, 1, L)); half fr = pow(1-nv, 3);
                half3 c = Lit(p, n, v, body, .10, .09, .5+.5*i.col.a, hu*.45)+emit; half3 rf = reflect(-v, n); c += fr*(lerp(half3(.05, .035, .04), half3(.34, .30, .34), saturate(rf.y*.5+.5))+half3(1, .4, .12)*.35*saturate(-rf.y))*(.5+g); c += half3(1, .8, .5)*fr*_Q.z*.6+lerp(hu, 1, .7)*_Q.y*2.5; c *= _Q.w; return End(Air(c, p), p);
            }
            #elif defined(IN_THING)
            // Models from the workshop, and the throat. uv: roughness, metal, glow, translucency; uv1: texture layer (-1 none), bump, tile, how much of the texture shows
            half4 Shade(InV i, half ff)
            {
                float3 p = i.p; half3 n0 = normalize(i.n), v = normalize(_WorldSpaceCameraPos-_InO.xyz-p); half seen = Seen(p.y).y, glow = i.uv.z; bool melt = glow > 1 && glow < 1.6; if (melt && _P.w > .5) return End(Air(Melt(float2(i.os.x*3.2, _Q.y+i.os.y*_P.z), 1.12, 1, p, n0, v), p), p);
                half4 a; half3 bump; half occ; Rock(i.os+_Q.x*5, normalize(abs(i.os)+.01), i.uv1.x < 0 ? 2 : i.uv1.x, .55, a, bump, occ); half tx = i.uv1.x < 0 ? .25 : .8; half3 alb = i.col.rgb*_Tint.rgb*lerp(1, .5+1.9*dot(a.rgb, .3333), tx)*1.25; half3 n = normalize(n0+bump*(i.uv1.x < 0 ? .12 : .7)); half rough = saturate(lerp(i.uv.x, i.uv.x*(.5+.8*a.a), tx)*.9), ao = i.col.a*lerp(1, occ, tx);
                half4 B = Nz(i.os.xy*.35+i.os.z*.2+float2(INSIDE_T*.006, -INSIDE_T*.011)); half nv = saturate(dot(n, v)); half3 c = Lit(p, n, v, alb, rough, lerp(.05, .4, i.uv.y), ao, alb*i.uv.w*.6);
                if (melt) c = Fire((.35+.95*dot(i.col.rgb, half3(.35, .6, .1)))*(.70+.75*B.r+.18*sin(INSIDE_T*1.9+i.os.y*2))*(1+_InPar.y*.7)*_Tint.a)*1.5+c*.2; else c += i.col.rgb*glow*(.55+.6*B.g)*_Tint.a*(1+pow(1-nv, 2));
                c += pow(1-nv, 3)*alb*(.2+i.uv.w)*seen; c *= lerp(.10, 1, seen); return End(Air(c, p), p);
            }
            #elif defined(IN_POOL)
            // The floor of a chamber: magma on one side, on the other a sheet of still water over black glass that doubles the room.
            half4 Shade(InV i)
            {
                float3 p = i.p; float2 q = p.xz; half3 v = normalize(_WorldSpaceCameraPos-_InO.xyz-p); float4 a = Nz(q*.10+float2(INSIDE_T*.004, -INSIDE_T*.003)), b = Nz(q*.31+float2(-INSIDE_T*.012, INSIDE_T*.009)), w = Nz(q*float2(.35, .8)+INSIDE_T*.017); half shore = i.uv.x+(a.r-.5)*.5+(b.g-.5)*.22; clip(i.uv.y+(a.g-.5)*.35+.02);
                half3 n = normalize(half3((w.r-.5)*.05, 1, (w.g-.5)*.05)); half3 rf = reflect(-v, n); half nv = saturate(dot(n, v)); half fr = .10+.90*pow(1-nv, 4); half3 sky = 0; half3 seen = Seen(p.y+1);
                float2 su = GetNormalizedScreenSpaceUV(i.cs); if (_InMirrorP.w > .5 && abs(p.y-_InMirrorP.y) < .1) sky = SAMPLE_TEXTURE2D(_InMirror, sampler_InMirror, float2(1-su.x, su.y)+n.xz*.35).rgb*1.05;
                else [unroll] for (int k = 0; k < 8; k++) { float3 d = _InA[k].xyz-p; float t = max(dot(d, rf), 0); float m = length(d-rf*t); sky += _InC[k].rgb*(.10*exp(-m*m*.5)+.32*exp(-m*m*4)); }
                half3 c = Lit(p, n, v, half3(.012, .013, .016), .18, .05, 1, 0)*.6+sky*fr; half edge = smoothstep(.0, .22, i.uv.y+(a.g-.5)*.35); c *= edge;
                half melt = smoothstep(-.02, .10, shore); half hot = 1.0-.62*smoothstep(.44, .60, a.b*.5+b.r*.5)+.30*smoothstep(.07, 0, abs(b.b-.5)); hot *= smoothstep(-.05, .30, shore)*.75+.25; half3 m = Fire(hot*(1+_InPar.y*.35))*1.35+sky*fr*.3; c = lerp(c, m, melt); c += Fire(smoothstep(.16, 0, abs(shore+.02))*.40)*(1-melt); c *= lerp(.08, 1, seen.y); return End(Air(c, p), p);
            }
            #elif defined(IN_SEA)
            // The world outside, only a sliver: a slab of cut sea with light falling through it, and behind it the sky with the island's own outline. uv.z 1 = sky
            half4 Shade(InV i)
            {
                float3 p = i.p; if (i.uv.z > .5)
                {
                    half y = saturate((p.y+3)/34); half3 c = lerp(_InSun.rgb*.10+_InSky.rgb*1.5, _InSky.rgb*.62, sqrt(y)); float2 d = (p.xy-float2(17, 9))/float2(1.35, 1); half g = length(d); c += _InSun.rgb*(1.1*smoothstep(1.9, 1.7, g)+.35*exp(-g*.22)); half cl = Nz(float2(p.x*.006+INSIDE_T*.0006, p.y*.022)).r*.6+Nz(float2(p.x*.017, p.y*.05)).g*.4; c = lerp(c, _InSun.rgb*.55+_InSky.rgb*.7, smoothstep(.5, .72, cl)*.65);
                    float x = p.x+16; float m = 8*exp(-x*x*.012)+2.4*exp(-(x+11)*(x+11)*.03)+1.4*(Nz(float2(p.x*.03, .3)).r-.5)-2.6; c = lerp(c, _InSky.rgb*half3(.34, .40, .46)+_InSea.rgb*.12, smoothstep(.1, -.1, p.y-m)); return half4(c, 1);
                }
                float wv = .10*sin(p.x*1.1+INSIDE_T*.9)+.06*sin(p.x*2.7-INSIDE_T*1.4)+.03*sin(p.x*6.1+INSIDE_T*2.1); float d = wv-p.y; clip(d); half3 c = _InSea.rgb*exp(-d*half3(.55, .26, .20))*1.25; float2 l = p.xy+float2(d*.35, 0); half ray = smoothstep(.46, .78, Nz(float2(l.x*.075+INSIDE_T*.006, .2)).r*.6+Nz(float2(l.x*.23-INSIDE_T*.010, .7)).g*.4); c += _InSun.rgb*_InSea.rgb*ray*exp(-d*.30)*1.4; half ca = abs(Nz(p.xy*.23+float2(INSIDE_T*.02, INSIDE_T*.013)).r-.5)+abs(Nz(p.xy*.31-float2(INSIDE_T*.017, -INSIDE_T*.011)).g-.5); c += _InSun.rgb*half3(.25, .7, .65)*pow(saturate(1-ca*5), 3)*.35*exp(-d*.45);
                float2 bu = float2(p.x*1.3, p.y*1.3-INSIDE_T*.7); float3 bh = H3(floor(bu)); float bd = length(frac(bu)-.25-.5*bh.xy); c += step(.78, bh.z)*smoothstep(.022, 0, abs(bd-.07))*.35*_InSun.rgb; c += (_InSun.rgb*.5+_InSky.rgb*.8)*smoothstep(.10, 0, d); return End(c, p);
            }
            #elif defined(IN_SPARK)
            half4 Shade(InV i)
            {
                float2 q = i.uv.xy; half r = dot(q, q); half g; if (i.uv.z < .5) { g = saturate(1-r); g = g*g*g*.5+smoothstep(.12, .02, r)*2; } else if (i.uv.z < 1.5) { g = saturate(1-r); g = g*g*(.6+.4*g); } else g = smoothstep(1, .55, abs(q.x)*1.5+abs(q.y))*(.6+1.2*saturate(q.x+q.y+.3)); return half4(i.col.rgb*i.col.a*g, 1);
            }
            #else
            // The dive: rock rushing past.
            half4 Shade(InV i)
            {
                float2 q = i.uv.xy; half k = _InPar.w; float z = INSIDE_T*2.6; half a = Nz(float2(q.x*.21, q.y*.035+z*.35)).r*.6+Nz(float2(q.x*.63, q.y*.07+z*.62)).g*.4; half e = 1-saturate(length(q*float2(.7, .45))); half3 c = lerp(half3(.012, .008, .008), half3(.12, .075, .055), smoothstep(.42, .7, a))+Fire(smoothstep(.62, .80, a)*.55)*e; half m = smoothstep(0, 1, k*1.7-(1-e)*.0-.7*a*(1-k)); return half4(c*(1-.4*k), m*step(.001, k));
            }
            #endif

            InV VertF(InA v)
            {
                #if defined(IN_VEIL)
                InV o = (InV)0; o.cs = float4(v.pos.xy*2, UNITY_NEAR_CLIP_VALUE*.999+(UNITY_NEAR_CLIP_VALUE < .5 ? .001 : 0), 1); o.uv = float4(v.pos.xy*2, 0, 0); return o;
                #elif defined(IN_SPARK)
                // One mesh of quads for everything small that moves: uv corner, uv.z seed, uv.w kind: 0 ember, 1 drip, 2 dust, 3 shard of a burst, 4 halo of a bud (uv1 = place in the bud's own object)
                InV o = (InV)0; float s = v.uv.z, k = v.uv.w; float3 h = H3(float2(s*173.1, s*37.7+1)), h2 = H3(float2(s*91.7+3, s*11.3)); float3 p = v.pos; half4 c = 0; float2 cn = v.uv.xy; float size = .05, kind = 0; float2 st = 1; float3 up = UNITY_MATRIX_V[1].xyz, rt = UNITY_MATRIX_V[0].xyz;
                if (k < .5) { float life = 5+5*h.x, t = frac(INSIDE_T/life+h.y); p.y += t*(3.4+2.5*h.z)*(1+_InPar.y); p = TransformObjectToWorld(p); p.x += sin(t*9+h.x*20)*.35*t+(h2.x-.5)*.6*t; p.z += .5*t; float3 se = Seen(p.y-_InO.y); c = half4(lerp(half3(1, .55, .15), half3(1, .22, .03), t)*5, saturate(t*8)*(1-t)*(.35+.65*sin(INSIDE_T*9+s*400))*se.y*(1+_InPar.y*2)); size = .055+.05*h2.y; }
                else if (k < 1.5) { float t = frac(INSIDE_T/(3+4*h.x)+h.y); float f = saturate((t-.6)*2.5); p = TransformObjectToWorld(p); p.y -= f*f*5.2; st = float2(.55, 1+f*2.5); c = half4(half3(.55, .85, 1), (t < .6 ? smoothstep(.2, .6, t) : 1)*step(t, .985)*.9*Seen(p.y-_InO.y).y); size = .045; }
                else if (k < 2.5) { p = TransformObjectToWorld(p)+float3(sin(INSIDE_T*.11+h.x*40), sin(INSIDE_T*.07+h.y*40), sin(INSIDE_T*.09+h.z*40))*1.4; c = half4(half3(1, .72, .45), .10*Seen(p.y-_InO.y).y*(.5+.5*sin(INSIDE_T*.8+s*90))); size = .035+.05*h.x; }
                else if (k > 3.5) { p = TransformObjectToWorld(float3(0, .45, .1)); kind = 1; size = _P.x; c = half4(_Tint.rgb, _P.y); }
                else { int b = (int)min(floor(h.z*3.999), 3.0); float t = _InBurst[b].w; float3 d = normalize(h2-.5+float3(0, .25, .45)); float q = 1-exp(-t*2.6); p = _InBurst[b].xyz+_InO.xyz+d*q*(1.2+3.6*h.x)+float3(0, -3.2*t*t, 0); kind = h.y > .55 ? 2 : 0; c = half4(_InBurstC[b].rgb*(kind > 1 ? 1.6 : 4), saturate(1.5-t)*step(0, t)*step(t, 1.5)); size = (kind > 1 ? .13 : .07)*(1-.5*saturate(t/1.5)); float w = t*(6+9*h.x)+s*50; cn = float2(cn.x*cos(w)-cn.y*sin(w), cn.x*sin(w)+cn.y*cos(w)); if (kind > 1) cn.x *= .35+.65*abs(cos(w*1.3)); }
                float3 w = p+(rt*cn.x*st.x+up*cn.y*st.y)*size; o.p = w-_InO.xyz; o.uv = float4(v.uv.xy, kind, 0); o.col = c; o.cs = TransformWorldToHClip(w); if (c.a < .003) o.cs = float4(0, 0, -5, 1); return o;
                #else
                return Vert(v);
                #endif
            }
            half4 Frag(InV i, half ff : VFACE) : SV_Target
            {
                #if defined(IN_BUD) || defined(IN_THING) || defined(IN_CRYSTAL)
                return Shade(i, ff > 0 ? 1 : -1);
                #else
                return Shade(i);
                #endif
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly" Tags { "LightMode"="DepthOnly" } ZWrite On ColorMask R Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment F
            #pragma multi_compile_local _ IN_BUD IN_CRYSTAL IN_THING
            half4 F(InV i) : SV_Target { return i.cs.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals" Tags { "LightMode"="DepthNormals" } ZWrite On Cull [_Cull]
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment F
            #pragma multi_compile_local _ IN_BUD IN_CRYSTAL IN_THING
            half4 F(InV i) : SV_Target { return half4(normalize(i.n), 0); }
            ENDHLSL
        }
    }
}
