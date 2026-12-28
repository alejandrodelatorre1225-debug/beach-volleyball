#ifndef VOLLEYBALL_PLACE_SHARED
#define VOLLEYBALL_PLACE_SHARED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

// Set by PlaceView for the whole scene.
float4 _PlaceFog;           // color, and in W how strong it can get
float4 _PlaceFogRange;      // where it starts and ends, in metres
float4 _PlaceGust;          // which way the wind blows, and in W how hard

half3 AddFog(half3 color, float3 at)
{
    float range = saturate((distance(at, _WorldSpaceCameraPos) - _PlaceFogRange.x) / (_PlaceFogRange.y - _PlaceFogRange.x));
    return lerp(color, _PlaceFog.rgb, (1 - (1 - range) * (1 - range)) * _PlaceFog.w);
}

/// How far the wind has pushed something. Neighbours move together, and leaves flutter a little on top.
float3 Sway(float3 at, float amount)
{
    float gust = sin(_Time.y * 0.9 + at.x * 0.11 + at.z * 0.17) + 0.5 * sin(_Time.y * 1.7 + at.x * 0.31 - at.z * 0.23);
    float flutter = sin(_Time.y * 5.3 + at.x * 2.1 + at.z * 1.7 + at.y * 1.3) * 0.25;
    float3 push = _PlaceGust.xyz * (0.6 + gust * 0.7) + float3(0, flutter, flutter * 0.4);
    return push * (amount * _PlaceGust.w);
}

/// Turns a bump picture's direction into the world's, worked out from the picture's position on the surface.
float3 Bump(float3 bump, float3 normal, float3 at, float2 uv)
{
    float3 dx = ddx(at), dy = ddy(at);
    float2 ux = ddx(uv), uy = ddy(uv);
    float3 across = cross(dy, normal), along = cross(normal, dx);
    float3 right = across * ux.x + along * uy.x, up = across * ux.y + along * uy.y;
    float size = max(dot(right, right), dot(up, up));
    float scale = size > 0 ? rsqrt(size) : 0;
    return normalize(right * (bump.x * scale) + up * (bump.y * scale) + normal * bump.z);
}

#endif
