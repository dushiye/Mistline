// The view through the curved part of the Aster canopy. The refraction
// lookup is made from opaque colour before any transparent surface is drawn.
sampler2D _MLCabinScene;
float4 _Blade; // normalized phase, rain, time, speed

float2 glRand(float2 p)
{
    float3 a=frac(float3(p.x,p.y,p.x)*float3(.1031,.103,.0973));
    a+=dot(a,a.yzx+33.33);
    return frac((a.xx+a.yz)*a.zy);
}
float4 glBead(float2 xy,float grid,float salt,float since,float wet,float shear)
{
    float2 p=(xy+salt)*grid;
    float2 cell=floor(p);
    float2 e=glRand(cell);
    float2 k=glRand(cell*1.17+4.);
    float time=_Blade.z*(.36+.64*e.x)+k.x*3.68;
    float cycle=frac(time);
    float2 q=frac(p)-.5+(e-.5)*.58;
    q.y+=.128*(cycle*cycle-.5)*shear;
    q.x+=(k.y-.5)*.062*sin(q.y*7.42+time);
    q.y*=.83+.31*k.x;
    float radius=.045+.156*e.y*e.y;
    float d=length(q)/radius;
    float growth=smoothstep(.0,.107,cycle)*(1.-smoothstep(.85,.995,cycle));
    float available=smoothstep(.008,.179,since-(.024+k.y*.818)*(1.1-wet*.32));
    float presence=available*growth*(1.-smoothstep(.50,.89,k.x));
    float surface=(1.-smoothstep(.71,1.24,d))*presence;
    float rim=(1.-smoothstep(.0,.51,abs(d-.914)))*presence;
    float2 slopes=q/max(.02,radius);
    // Glass is raked towards the driver. One edge catches the sky, the
    // opposite edge is a darker image of the instrument cowl.
    float gleam=(.4+.6*slopes.y)*rim+.41*surface*(.51+slopes.x);
    return float4(slopes*surface*(.53+e.y*.61),surface+.39*rim,gleam);
}
half4 glCanopy(float3 p,float2 screen,float fresnel)
{
    float2 q=float2(p.x+.587,1.226-p.z);
    float r=length(q);
    float angle=atan2(q.y,q.x);
    // The blade has a small dogleg in its parked position.
    float low=(r<.536?.094:.166)-.203*r;
    float offset=angle-low;
    float travel=acos(1.-2.*saturate(offset/1.542))*(.87/6.2831853);
    float age=min(frac(_Blade.x-travel),frac(_Blade.x-.87+travel));
    float swept=smoothstep(.177,.204,r)*(1.-smoothstep(1.078,1.105,r))
        *smoothstep(-.014,.013,offset)*(1.-smoothstep(1.52,1.559,offset));
    float wet=_Blade.y;
    float since=lerp(1.4,age,swept);
    float wind=lerp(-.52,1.,saturate(_Blade.w*.043));
    float2 at=float2(p.x,-p.z);
    float4 lens=glBead(at,36.,.734,since,wet,wind);
    lens+=glBead(at,62.,.583,since,wet,wind)*.77;
    lens+=glBead(at,109.,.013,since+.052,wet,wind)*.48;
    lens*=saturate(wet*1.52);
    float sweepTrace=exp2(-age*12.)*swept*(.55+.45*sin(723.*r+sin(r*39.)*5.));
    float2 delta=float2(.011,.019)*lens.xy;
    float3 sky=tex2D(_MLCabinScene,clamp(screen+delta,.001,.999)).rgb;
    float alpha=saturate(lens.z*.93);
    float3 dim=float3(.037,.054,.071);
    float3 wetSky=sky*(.822+.296*lens.y)+float3(.132,.167,.189)*max(0.,lens.w);
    float soft=.028+.019*fresnel+.108*sweepTrace*wet;
    float3 color=lerp(dim,wetSky,alpha/(alpha+soft));
    return half4(color,saturate(alpha+soft));
}
