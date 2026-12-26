#ifndef MISTLINE_WET_COACHWORK
#define MISTLINE_WET_COACHWORK
#include "UnityCG.cginc"

half _Wetness;

inline float3 AsterUnit(float3 value)
{
    return value * rsqrt(max(dot(value,value),1e-10));
}

inline half AsterFresnel(half nv)
{
    half edge = 1.0h - saturate(nv);
    return edge * edge * edge * edge * edge;
}

inline half3 AsterReflections(half3 normal, half3 eye, half rough)
{
    half3 ray = reflect(-eye, normal);
    half mip = rough * (1.7h - .7h * rough) * 6.0h;
    half4 probe = UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, ray, mip);
    return DecodeHDR(probe, unity_SpecCube0_HDR);
}

// A single irregular 3-D droplet field in the vehicle's own metric space.
// A pixel footprint cutoff fades subpixel drops to keep the highlights stable.
inline half3 AsterWetNormal(float3 local, half3 normal, half coat)
{
    float3 grid = local * 89.0;
    float3 footprint = fwidth(grid);
    half resolved = saturate(1.5 - 1.9 * max(footprint.x, max(footprint.y,footprint.z)));
    float3 random = frac(floor(grid) * float3(.1031,.11369,.13787));
    random += dot(random,random.yzx + 19.19);
    random = frac((random.xxy + random.yxx) * random.zyx);
    float3 offset = frac(grid) - .5 - (random - .5) * .4;
    float radiusSq = lerp(.0225,.081,random.z);
    half dome = 1.0h - smoothstep(radiusSq*.48, radiusSq, dot(offset,offset));
    half3 worldOffset = mul((float3x3)unity_ObjectToWorld,offset);
    half3 bump = worldOffset - normal * dot(worldOffset,normal);
    return AsterUnit(normal + bump * (1.4h * resolved * dome * _Wetness * coat));
}
#endif
