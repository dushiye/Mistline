// Linear radiance. Sun direction is shared with the distant horizon shadow bake.
#ifndef ML_TIANS_H
#define ML_TIANS_H
sampler2D _MLSky, _MLNoise, _MLCanopy;
float4 _MLWeather, _MLEye, _MLDriver, _MLHeading, _MLUp;
#include "../Rendering/Atmosphere.cginc"
static const float3 bpSun=float3(.70688,.29495,.64389);
float2 bpRotate(float2 x) {return float2(x.x*.668-x.y*.744,x.x*.744+x.y*.668);}
float bpOcclusion(float3 p){
    float2 shift=p.xz*float2(.000172,.000209)+_MLWeather.z*float2(.00041,-.00023);
    float v=tex2D(_MLNoise,shift).r*.64+tex2D(_MLNoise,bpRotate(shift)*2.1).g*.36;
    return lerp(.43,1.0,mlRamp(.28,.61,v));
}
float3 bpHorizon(float3 dir){
    float a=pow(saturate(dot(dir,bpSun)),5.);
    float k=1.-_MLWeather.x;
    return lerp(float3(.449,.538,.643),float3(.61,.695,.774),k)+
        float3(.575,.201,.057)*k*(.089+.73*a);
}
float3 bpSky(float3 ray) {
    float humid=_MLWeather.x;
    float sun=saturate(dot(ray,bpSun));
    float2 uv=mlLatLong(ray)+float2(.2364,0);
    // Match the photographic sun to the ridge shadow direction.
    uv.y=.5+.318309886*lerp(asin(saturate(ray.y))+.728,atan2(max(0.,ray.y)*5.31,max(.0001,length(ray.xz))),mlRamp(.305,.652,ray.y));
    uv.x+=.00031*_MLWeather.z*mlRamp(.29,.73,ray.y);
    // atan2 wraps by a full revolution on the west meridian. Use the short
    // arc for the mip gradients, so HDR sun energy cannot leak into a seam.
    float2 dx=ddx(uv),dy=ddy(uv);
    dx.x-=round(dx.x);dy.x-=round(dy.x);
    float3 tex=min(18.,tex2Dgrad(_MLSky,uv,dx,dy).rgb);
    float2 clouds=ray.xz/(max(0.,ray.y)+.18)*.154+float2(.00077,-.0003)*_MLWeather.z;
    float n=tex2D(_MLNoise,clouds).g*.56+tex2D(_MLNoise,clouds*2.84).r*.44;
    float beam=mlLuma(tex);
    float3 glow=lerp(float3(1.,.737,.508),float3(.273,.558,.92),mlRamp(.026,.68,ray.y));
    float3 color=(tex*.58+glow*beam*.42)*(.51+.43*n);
    color=lerp(color,color*float3(.54,.703,1.15),mlRamp(.05,.53,ray.y)*mlRamp(.78,.11,beam));
    color*=lerp(1.05,.69,humid);
    color+=float3(.083,.119,.153)*mlRamp(.33,.05,beam)*(1.-humid);
    color+=float3(1.,.58,.215)*(.32*pow(sun,18.)+1.7*pow(sun,129.))*(1.-humid);
    color+=float3(8.,5.45,2.6)*mlRamp(.99989,.999982,sun)*(1.-humid);
    float3 storm=float3(.321,.405,.532)*(.53+.72*n)*(.64+.55*min(beam,1.36));
    color=lerp(color,storm,humid*.74);
    return lerp(bpHorizon(ray),color,mlRamp(-.019,.149,ray.y));
}
float3 bpAir(float3 c,float3 p,float3 ray,float d){
    float wet=_MLWeather.x;
    float sun=saturate(dot(ray,bpSun));
    float3 haze=bpHorizon(ray);
    float2 u=(p.xz+_MLWeather.z*float2(1.35,-.57))*float2(.000324,.000622)+p.y*float2(.000253,.00056);
    float bank=tex2D(_MLNoise,u).r*.61+tex2D(_MLNoise,u*2.12+float2(.11,.07)).g*.39;
    float fog=mlRamp(.31,.78,bank);
    float layer=exp2(-mlSq((p.y-242.-269.*bank)/(63.+45.*bank)));
    float river=exp2(-mlSq((p.y-56.)/77.));
    float optical=max(0.,d-17.)*(.000084+wet*.000152)*lerp(1.,.60,mlRamp(404.,1920.,p.y));
    optical+=.034*(1.-exp2(-d*.01))+.082*wet*mlRamp(12.,134.,d);
    optical+=(.079+.76*wet)*fog*(layer+.42*river)*mlRamp(60.,610.,d);
    optical+=.26*wet*mlRamp(84.,1670.,d)*fog;
    float transmission=exp2(-optical);
    float3 light=lerp(float3(.317,.413,.556),haze,mlRamp(500.,10800.,d));
    light+=float3(.307,.214,.093)*pow(sun,11.)*(1.-wet);
    return lerp(light,c,transmission*(1.-mlRamp(18000.,22000.,d)));
}
float3 bpDirect(float3 n,float3 p,float shade,float ao){
    float wet=_MLWeather.x;
    float diffuse=saturate(.81*dot(n,bpSun)+.19);
    float3 sky=lerp(float3(.169,.165,.16),float3(.416,.526,.69),saturate(n.y*.64+.36));
    float3 key=lerp(float3(1.98,1.462,.806),float3(.57,.581,.602),wet);
    return (sky*(.66+.11*wet)*ao+key*diffuse*shade*bpOcclusion(p))*ao;
}
#endif
