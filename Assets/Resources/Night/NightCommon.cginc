// Shared by the night shaders. The light map covers the whole board, 96 x 54 world units at 0.2 units per texel:
// rgb = lights / 2, a = how much of the sky's light arrives (shadows). See Docs~/night/spec.md.
#ifndef NIGHT_COMMON_INCLUDED
#define NIGHT_COMMON_INCLUDED

sampler2D _NightLight;
float4 _NightGroundW, _NightGroundE, _NightActorW, _NightActorE;

float NightMax(float3 c) { return max(c.r, max(c.g, c.b)); }

// 0 at the left edge of the board, 1 at the right.
float NightSide(float2 world) { return saturate((world.x + 48.0) / 96.0); }

// Lights get a shoulder, so they never clip to white, and eight flat steps with a checkerboard between
// them, like the river bank and the bridge in the original art.
float3 NightLights(float2 world, out float sky)
{
    float2 cell = clamp(floor((world + float2(48.0, 27.0)) * 5.0), float2(0.0, 0.0), float2(479.0, 269.0));
    float4 s = tex2D(_NightLight, (cell + 0.5) / float2(480.0, 270.0));
    sky = s.a;
    float3 light = s.rgb * 2.0;
    float v = NightMax(light);
    float2 odd = cell - 2.0 * floor(cell * 0.5);
    float edge = odd.y > 0.5 ? (odd.x > 0.5 ? 0.70 : 0.20) : (odd.x > 0.5 ? 0.45 : 0.95);
    float q = floor((1.0 - exp(-v)) * 8.0 + edge) * 0.125;
    return light * (q / max(v, 0.0001));
}
#endif
