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
    c = lerp(c, half3(1, .36, .055), saturate(t*2.6-1.05)); c = lerp(c, half3(1, .70, .30), saturate(t*3.4-2.4));
    return c*(t*t*(.55+t*t*15));
}

/// Ropes: the skin wrinkles across the flow. Every tile has its own direction and its neighbours fade into it, so they bend with the slope and never swim.
half3 Ropes(float2 p, float freq, float run, half wob)      // xy slope of the skin, z height 0..1
{
    const float S = 1.35; float2 q = p/S, c = floor(q), f = q-c; f = f*f*(3-2*f); half3 o = 0;
    [unroll] for (int k = 0; k < 4; k++)
    {
        float2 e = float2(k & 1, k >> 1), g = (c+e)*S; float2 d = SAMPLE_TEXTURE2D_LOD(_FieldG, sampler_LinearClamp, g/128+.5, 0).rg; float l = length(d); d = l > .004 ? -d/l : float2(.8, .6);
        float2 r = p-g; float side = dot(r, float2(-d.y, d.x)), ph = (dot(r, d)+side*side*.55)*freq+wob*5+dot(c+e, float2(2.7, 4.3))-run, s = sin(ph), cs = cos(ph);
        half w = (e.x ? f.x : 1-f.x)*(e.y ? f.y : 1-f.y); half a = saturate(l*3+.35); o += w*half3(d*(cs*(1-.5*abs(s)))*a, .5+.5*s);
    }
    return o;
}

struct Melt { half3 glow; half open, plate, dist, fine; };
/// heat 0..1, thick = lava depth, grad = slope of its surface. still = 1 on rock that has set and only glows on in its cracks.
Melt Molten(float2 p, half heat, half thick, float2 grad, half still, half big, float t, float2 px, float2 py)
{
    Melt m; float g = length(grad); half speed = saturate(g*2.2+.08)*saturate(heat*1.7-.35)*(1-still);
    float2 run = -grad/max(g, .02)*speed*3.4; float a = t*.21, p0 = frac(a), p1 = frac(a+.5); half w = abs(p0*2-1)*saturate(speed*9);
    float2 u = p/6.5, dx = px/6.5, dy = py/6.5;
    half4 c0 = SAMPLE_TEXTURE2D_GRAD(_Crack, sampler_LinearRepeat, u-run*(p0-.5)/6.5, dx, dy);
    #ifndef NLS_LOW
    half4 c1 = SAMPLE_TEXTURE2D_GRAD(_Crack, sampler_LinearRepeat, u+float2(.37, .71)-run*(p1-.5)/6.5, dx, dy);
    half k = smoothstep(.36, .64, w+(c0.b-c1.b)*.22); half4 c = lerp(c0, c1, k);
    #else
    half4 c = c0;
    #endif
    m.plate = c.g; m.fine = c.a; m.dist = c.b;
    // How far the skin has torn: threads between plates when dull, a few dark rafts on a bright river when hot.
    half tear = smoothstep(.22, 1.0, heat+(big-.5)*.30*(1-still))*(1-still), d = c.b+(c.a-.5)*.10*tear;
    half wide = tear*1.02; m.open = saturate(max(c.r*(1-tear*.5), 1-smoothstep(wide-.16, wide+.05, d)*step(.001, tear+c.b)))*saturate(heat*9);
    half beat = .93+.07*sin(t*1.1+c.g*9+big*14), deep = saturate(1-d/max(wide+.05, .08));
    half hot = (.30+.52*heat+.20*deep*heat)*lerp(.72, 1.06, c.a)*beat*saturate(heat*3.4+.05), skin = heat*heat*.30*(.45+.9*c.a)*(1-still);
    m.glow = Ember(lerp(skin, hot, m.open));
    return m;
}
#endif
