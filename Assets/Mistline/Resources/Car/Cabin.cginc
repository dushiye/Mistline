#ifndef MISTLINE_COCKPIT
#define MISTLINE_COCKPIT
// Measured in the same local metric space as the Aster mesh. The first two
// components are cosine/sine for the wheel; the second pair drives the wiper.
float4 _CabinMotion;
float4 _CabinDials;
float3 mlCanopy(float2 p)
{
    float x=p.x, z=p.y, x2=x*x;
    float a=1.16377715+z*(-.13859886+z*(-.10028517+z*.03204596));
    float b=-.05564202+z*(-.14967924+z*.10323259);
    float c=-.04695023+z*.09728421;
    float dyDz=-.13859886+z*(-.20057034+z*.09613788)+x2*(-.14967924+z*.20646518+x2*.09728421);
    return float3(a+x2*(b+x2*c),2.*x*(b+2.*x2*c),dyDz);
}
float2 mlTurn(float2 v, float2 cs)
{
    return float2(v.x*cs.x+v.y*cs.y, v.y*cs.x-v.x*cs.y);
}
float3 mlRim(float3 v)
{
    float3 axis=float3(0,-.340,.940425);
    return v*_CabinMotion.x + cross(axis,v)*_CabinMotion.y + axis*dot(axis,v)*(1.-_CabinMotion.x);
}
void mlInterior(inout float4 p,inout float3 n,float id)
{
    if(id>6.5 && id<7.5)
    {
        const float3 hub=float3(-.00040,.6603,.7215);
        p.xyz=hub+mlRim(p.xyz-hub);
        n=mlRim(n);
    }
    if(id>7.5 && id<8.5)
    {
        // Follow the arched screen. The inverse transpose corrects normals on
        // the rubber and all of the original linkage, cap and spring meshes.
        const float2 pivot=float2(-.587,1.226);
        float3 a=mlCanopy(p.xz);
        p.xz=pivot+mlTurn(p.xz-pivot,_CabinMotion.zw);
        float3 b=mlCanopy(p.xz);
        p.y+=b.x-a.x;
        n.xz=mlTurn(n.xz+n.y*a.yz,_CabinMotion.zw)-n.y*b.yz;
    }
}
#endif
