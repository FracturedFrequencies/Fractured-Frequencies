// Soft glow around the player, shared by the village shaders (StylizedSurface, Grass, StylizedWater).
// The values are set every frame by PlayerGlow.cs; without that component they are zero and nothing glows.
#ifndef FF_PLAYER_GLOW_INCLUDED
#define FF_PLAYER_GLOW_INCLUDED

float4 _PlayerGlowPos;    // xyz = player's feet, w = radius (m)
float4 _PlayerGlowColor;  // rgb = colour * intensity
float4 _PlayerGlowRing;   // x = rings per second, y = ring width (m), z = ring strength

// Returns the glow light reaching a surface point: a warm pool of light around the player
// plus a faint ring that keeps expanding outwards from the feet.
half3 PlayerGlow(float3 positionWS)
{
    float radius = _PlayerGlowPos.w;
    if (radius <= 0.001) return half3(0, 0, 0);

    float3 d = positionWS - _PlayerGlowPos.xyz;
    float dist = length(d.xz);
    float vertical = saturate(1.0 - abs(d.y) / 2.5);   // fades on surfaces far above / below the feet

    float pool = saturate(1.0 - dist / radius);
    pool *= pool;

    float ringRadius = frac(_Time.y * _PlayerGlowRing.x) * radius;
    float ring = 1.0 - smoothstep(0.0, max(_PlayerGlowRing.y, 0.01), abs(dist - ringRadius));
    ring *= (1.0 - ringRadius / radius) * _PlayerGlowRing.z;

    return _PlayerGlowColor.rgb * (pool + ring) * vertical;
}

#endif
