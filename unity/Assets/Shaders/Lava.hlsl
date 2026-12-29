// Molten rock: what it looks like, given how hot it is and which way it runs. Used by Land.shader; Ember() is good for anything that glows from heat.
#ifndef NLS_LAVA
#define NLS_LAVA
TEXTURE2D(_Crack);           // r crack mask, g plate number, b how far to the nearest crack (0 in it, 1 middle of a plate), a fine noise
TEXTURE2D(_FieldG);          // rg slope of the top surface, b curvature (+ hollow, - ridge), a heat of the lava here or right beside here

/// Colour of light from hot rock. t 0..1: dull red, red, orange, yellow, near white. Far above 1 only when really hot, so only that blooms.
half3 Ember(half t)
{
    t = saturate(t);
    half3 c = lerp(half3(1, .022, .0015), half3(1, .125, .006), saturate(t*2.6));
    c = lerp(c, half3(1, .31, .035), saturate(t*2.6-1.05)); c = lerp(c, half3(1, .60, .17), saturate(t*4-2.9));
    return c*(t*t*(.60+t*t*5.2));
}

/// Ropes: the skin wrinkles across the flow. Every tile has its own direction and its neighbours fade into it, so they bend with the slope and never swim.
half4 Ropes(float2 p, float freq, float run, half wob)      // xy slope of the skin, z height 0..1, w streaks along the flow 0..1
{
    const float S = 1.35; float2 q = p/S, c = floor(q), f = q-c; f = f*f*(3-2*f); half4 o = 0;
    [unroll] for (int k = 0; k < 4; k++)
    {
        float2 e = float2(k & 1, k >> 1), g = (c+e)*S; float2 d = SAMPLE_TEXTURE2D_LOD(_FieldG, sampler_LinearClamp, g/128+.5, 0).rg; float l = length(d); d = l > .004 ? -d/l : float2(.8, .6);
        float2 r = p-g; float side = dot(r, float2(-d.y, d.x)), ph = (dot(r, d)+side*side*.55)*freq+wob*5+dot(c+e, float2(2.7, 4.3))-run, s = sin(ph), cs = cos(ph);
        half w = (e.x ? f.x : 1-f.x)*(e.y ? f.y : 1-f.y); half a = saturate(l*3+.35); o += w*half4(d*(cs*(1-.5*abs(s)))*a, .5+.5*s, .5+.3*sin(side*4.65+wob*8)+.2*sin(side*9.3-wob*11));
    }
    return o;
}

struct Melt { half3 glow; half open, plate, dist, fine; };
/// heat 0..1, thick = lava depth, grad = slope of its surface. still = 1 on rock that has set and only glows on in its cracks.
Melt Molten(float2 p, half heat, half thick, float2 grad, half still, half big, float t, half4 rope, float2 px, float2 py)
{
    Melt m; float g = length(grad); half speed = saturate(g*2.2+.08)*saturate(heat*1.7-.35)*(1-still);
    float2 run = -grad/max(g, .02)*speed*3.4; float a = t*.21, p0 = frac(a), p1 = frac(a+.5); half w = abs(p0*2-1)*saturate(speed*9);
    // How far the skin has torn: threads between plates when dull, dark rafts on a bright river when hot. The hotter, the softer the picture is read: melt has no fine grain.
    half tear = smoothstep(.22, 1.0, heat+(big-.5)*.30*(1-still))*(1-still); float2 u = p/6.5, dx = px/6.5, dy = py/6.5; dx *= max(1, tear*.075/max(length(dx), 1e-5)); dy *= max(1, tear*.075/max(length(dy), 1e-5));
    half4 c0 = SAMPLE_TEXTURE2D_GRAD(_Crack, sampler_LinearRepeat, u-run*(p0-.5)/6.5, dx, dy);
    #ifndef NLS_LOW
    half4 c1 = SAMPLE_TEXTURE2D_GRAD(_Crack, sampler_LinearRepeat, u+float2(.37, .71)-run*(p1-.5)/6.5, dx, dy);
    half k = smoothstep(.36, .64, w+(c0.b-c1.b)*.22); half4 c = lerp(c0, c1, k);
    #else
    half4 c = c0;
    #endif
    m.plate = c.g; m.fine = c.a; m.dist = c.b;
    half d = c.b+(c.a-.5)*.04*tear, wide = tear*.66; m.open = saturate(max(c.r*(1-tear*.85), 1-smoothstep(wide-.16, wide+.05, d)*step(.001, tear+c.b)))*saturate(heat*9);
    half beat = .93+.07*sin(t*1.1+c.g*9+big*14), deep = smoothstep(0, 1, 1-d/max(wide+.05, .08));
    half hot = (.32+.38*heat+.30*deep*heat*heat)*lerp(.90, 1.03, c.a)*lerp(1, lerp(.80, 1.10, rope.w)*lerp(.95, 1.03, rope.z), 1-still)*beat*saturate(heat*3.4+.05), skin = heat*heat*.34*(.5+.8*c.a)*(1-still);
    m.glow = Ember(lerp(skin, hot, m.open));
    return m;
}
#endif
