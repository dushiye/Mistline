// Shared linear-light material functions. Unity coordinates with Y up. All time in seconds.
// _MLWeather = wetness, rain strength, seconds, sun strength
// _MLDriver = position.xyz, brake; _MLHeading.xyz and .w = signed speed
// _MLEye.xyz, .w = reflection enabled; _MLUp is the road normal.
#ifndef MISTLINE_ATMOSPHERE
#define MISTLINE_ATMOSPHERE
float mlSat(float t) { return clamp(t,0.0,1.0); }
float mlSq(float t) { return t*t; }
float mlRamp(float a,float b,float t) { float q=mlSat((t-a)/(b-a)); return q*q*(3.0-2.0*q); }
float mlLuma(float3 c) { return dot(c,float3(.2126,.7152,.0722)); }
float3 mlSafe(float3 v) { return v*rsqrt(max(dot(v,v),0.0000001)); }
float2 mlLatLong(float3 d) {
    return float2(atan2(d.z,d.x)*.159154943+.246,asin(clamp(d.y,-.99999,.99999))*.318309886+.5);
}
float3 mlSun() { return float3(.69191,.48373,-.53601); }
float3 mlCloudLight(float3 d) {
    float sun=mlSat(dot(d,mlSun()));
    float3 cold=float3(.445,.549,.644);
    float3 warm=float3(.914,.775,.601);
    return lerp(cold,warm,.03+.43*sun*sun*sun*sun*_MLWeather.w);
}
float3 mlSky(float3 d) {
    float2 uv=mlLatLong(d);
    uv.x+=_MLWeather.z*.00039;
    float3 tex=tex2D(_MLSky,uv).rgb;
    float sun=mlSat(dot(d,mlSun()));
    float2 sweep=d.xz/(abs(d.y)+.13)*.115+_MLWeather.z*float2(.00066,-.00157);
    float billow=tex2D(_MLNoise,sweep).g;
    float detail=tex2D(_MLNoise,sweep*.374+float2(.41,.51)).r;
    float n=lerp(.55,billow*.38+detail*.62,mlRamp(-.045,.206,d.y));
    float3 zenith=tex*float3(.532,.582,.618)*lerp(1.32,.84,_MLWeather.x);
    zenith*=lerp(.65,1.18,n);
    zenith+=float3(1.0,.8,.59)*(.21*pow(sun,8.0)+.35*pow(sun,88.0))*_MLWeather.w;
    float3 horizon=mlCloudLight(d)*lerp(1.25,1.0,_MLWeather.x);
    return lerp(horizon,zenith,mlRamp(.009,.35,d.y));
}
// The cool layer over the reservoir occupies real metres. Integrate the denser
// ribbons near the far shore, so a passing bridge pier cuts cleanly through them.
float mlLowCloud(float3 q) {
    float time=_MLWeather.z;
    float2 st=q.xz*float2(.000354,.000248)+q.y*float2(.00017,.00133);
    float3 w=tex2D(_MLNoise,st+time*float2(-.00094,.00031)).rgb;
    float stratus=tex2D(_MLNoise,st*2.47+float2(-.161,.16)-time*.00126).g;
    float lo=55.+(w.r-.5)*27.+(stratus-.5)*11.;
    float layer=exp2(-mlSq((q.y-lo)/(15.+w.g*25.)));
    float secondary=exp2(-mlSq((q.y-106.-w.g*28.)/(12.+w.r*22.)))*.28;
    float structure=mlRamp(.16,.822,w.g*.46+stratus*.23+w.r*.31);
    return mlRamp(-204.,-634.,q.z)*(layer+.31*secondary)*(.28+structure);
}
float3 mlAerial(float3 rgb,float3 pos,float3 view,float d) {
    float rain=_MLWeather.y;
    float humid=.5*_MLWeather.x+.5*rain;
    // Three scales of extinction: wet air near the road, valley cloud and distant ridges.
    float horizontal=exp2(-max(0.,d-7.)*(.000338+.000513*humid));
    float nearby=(.043+.131*humid)*(1.-exp2(-.011*d));
    float3 ray=-view;
    float2 drift=pos.xz*float2(.000893,.00144)+_MLWeather.z*float2(.00052,.00029);
    float a=tex2D(_MLNoise,drift+pos.y*float2(.00013,.00201)).g;
    float b=tex2D(_MLNoise,drift*2.53+float2(.23,-.071)-_MLWeather.z*.00019).r;
    float valley=exp2(-mlSq((pos.y-125.-a*117.)/81.));
    float wrap=exp2(-mlSq((pos.y-378.-b*160.)/69.));
    float bank=.8*valley+.75*wrap+.29;
    float patch=mlRamp(.34,.88,a*.65+b*.35)*bank;
    float fog=mlSat((nearby+.355*patch*mlRamp(30.,625.,d))*humid);
    float farClear=mlRamp(425.,1490.,pos.y)*.18*mlRamp(700.,2410.,d);
    float trans=mlSat(horizontal*(1.-fog)+farClear*exp2(-d*.00025));
    float3 scattering=mlCloudLight(ray)*lerp(1.25,1.,_MLWeather.x);
    scattering*=.82+.18*mlRamp(240.,2100.,d);
    float3 result=lerp(scattering,rgb,trans);
    // The ray is marched only for landscape behind the reservoir. Leave the pass,
    // roadside signs and road paint at their own, much shorter, extinction depth.
    if (pos.z< -204. && d>118.) {
        float rayLength=min(d,1580.);
        float3 startP=pos+view*d;
        float stepM=rayLength*.2;
        float3 stepVec=view*stepM;
        float3 nearSample=startP-stepVec*.63;
        float fogSum=mlLowCloud(nearSample)+mlLowCloud(nearSample-stepVec)
                    +mlLowCloud(nearSample-stepVec*2.)+mlLowCloud(nearSample-stepVec*3.)
                    +mlLowCloud(nearSample-stepVec*4.);
        float cloud=1.-exp2(-fogSum*stepM*(.00055+.00317*humid));
        float3 silvery=lerp(float3(.493,.536,.558),float3(.773,.787,.745),.24+mlSat(dot(ray,mlSun()))*.27);
        result=lerp(result,silvery,cloud*.85);
    }
    return result;
}
float mlCanopy(float3 p) {
    float2 uv=(p.xz+float2(768.,384.))/1536.;
    float2 border=abs(uv-.5);
    return lerp(tex2D(_MLCanopy,clamp(uv,.001,.999)).r,1.,mlRamp(.445,.5,max(border.x,border.y)));
}
float3 mlBodySpace(float3 p) {
    float3 rel=p-_MLDriver.xyz;
    float3 side=mlSafe(cross(_MLUp.xyz,_MLHeading.xyz));
    return float3(dot(rel,side),dot(rel,_MLUp.xyz),dot(rel,_MLHeading.xyz));
}
float3 mlHeadlight(float3 p) {
    float3 q=mlBodySpace(p);
    float along=q.z-1.68;
    float width=1.65+max(0.,along)*.36;
    float x=abs(q.x)-.67;
    float cone=mlSat(.97-mlSq(x/width)-mlSq((q.y-.68+along*.098)/(.5+max(0.,along)*.19)));
    float fade=mlRamp(.33,2.2,along)*mlRamp(42.,14.,along);
    float strength=cone*cone*fade*2.65;
    return float3(.805,.919,1.)*strength;
}
float3 mlLight(float3 n,float hide,float ao) {
    float diff=mlSat(dot(n,mlSun())*.68+.32);
    float3 ambient=lerp(float3(.13,.148,.156),float3(.596,.685,.743),n.y*.5+.5);
    float3 sun=float3(.957,.865,.722)*(.32+.62*_MLWeather.w)*diff*hide;
    return (ambient+sun)*ao;
}
float3 mlFromSRGB(float3 c) {return c*(c*(c*.305306011+.682171111)+.012522878);}
float mlSpec(float3 n,float3 v,float rough) {
    float3 h=mlSafe(mlSun()+v);
    float nh=mlSat(dot(n,h));
    float a2=mlSq(mlSq(rough));
    float f=nh*nh*(a2-1.)+1.;
    return min(4.,a2/(3.141593*f*f+.00001));
}
float mlFresnel(float nv) { float t=1.-mlSat(nv);return t*t*t*t*t; }
float3 mlNorm(float3 p,float3 n,float2 texCoord,float3 rgb,float strength) {
    float3 dx=ddx(p);
    float3 dy=ddy(p);
    float2 u=ddx(texCoord);
    float2 v=ddy(texCoord);
    float3 r=cross(dy,n);
    float3 s=cross(n,dx);
    float3 t=r*u.x+s*v.x;
    float3 b=r*u.y+s*v.y;
    float scale=rsqrt(max(max(dot(t,t),dot(b,b)),1.e-16));
    float2 m=(rgb.xy*2.-1.)*strength;
    return mlSafe(n+(t*m.x+b*m.y)*scale);
}
#endif
