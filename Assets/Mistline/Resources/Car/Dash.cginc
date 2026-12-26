// Small electroluminescent cluster behind the rim. Layout is in millimetres.
float mlLine(float2 p,float2 halfSize,float aa)
{
    float2 d=abs(p)-halfSize;
    return saturate(.5-max(d.x,d.y)/aa);
}
float mlLED(float2 p, int d, float aa)
{
    int mask=d==0?63:d==1?6:d==2?91:d==3?79:d==4?102:d==5?109:d==6?125:d==7?7:d==8?127:d==9?111:80;
    p.x-=.08*p.y;
    float2 w=float2(7.9,1.95), h=w.yx;
    float k=0.;
    if(mask&1) k=max(k,mlLine(p-float2(0,19.5),w,aa));
    if(mask&2) k=max(k,mlLine(p-float2(9.6,9.75),h,aa));
    if(mask&4) k=max(k,mlLine(p-float2(9.6,-9.75),h,aa));
    if(mask&8) k=max(k,mlLine(p+float2(0,19.5),w,aa));
    if(mask&16)k=max(k,mlLine(p+float2(9.6,9.75),h,aa));
    if(mask&32)k=max(k,mlLine(p+float2(9.6,-9.75),h,aa));
    if(mask&64)k=max(k,mlLine(p,w,aa));
    return k;
}
float3 mlReadouts(float3 p)
{
    float2 q=(p.xy-float2(.0051,.763))*float2(1000.,1061.);
    float aa=clamp(length(fwidth(q))*.725,.48,5.);
    if(abs(q.x)>159. || abs(q.y)>50. || abs(p.z-1.0492-.36*(p.y-.763))>.0035)return 0.;
    float v=floor(abs(_CabinDials.x)*3.6+.5);
    float tens=floor(.1*v), hundreds=floor(.01*v);
    float readout=mlLED(q+float2(-13.,2.),(int)(v-tens*10.),aa);
    if(v>=10)readout+=mlLED(q+float2(16.,2.),(int)(tens-hundreds*10.),aa);
    if(v>=100)readout+=mlLED(q+float2(45.,2.),(int)hundreds,aa);
    float gear=mlLED((q-float2(78.,-2.))*1.07,(int)_CabinDials.y,aa);
    float f=mlLine(q-float2(48.,-2.),float2(.83,24.),aa);
    float outline=mlLine(q-float2(0.,34.),float2(103.,4.),aa);
    float cell=floor((q.x+103.)/9.85);
    float unit=(cell+.5)/21.;
    float bars=outline*mlLine(float2(frac((q.x+103.)/9.85)-.5,0),float2(.39,1),aa*.091);
    float3 lcd=lerp(float3(.18,.86,.88),float3(1.72,.132,.015),smoothstep(.66,.89,unit));
    float active=saturate(1.+(_CabinDials.z-unit*7700.)*.005);
    float light=mlLine(q-float2(-90.,-2.),float2(13.,1.05),aa);
    light+=mlLine(q-float2(-90.,-8.),float2(16.,1.05),aa);
    light+=mlLine(q-float2(-90.,-14.),float2(19.,1.05),aa);
    return float3(.876,1.09,1.23)*(readout+f*.34)+float3(1.23,.36,.058)*gear +
           bars*lcd*(.097+active*.94)+light*float3(.093,.236,.26);
}
float mlGrain(float2 p)
{
    float3 u=frac(p.xyx*float3(.1031,.103,.0973));
    u+=dot(u,u.yzx+33.33);
    return frac((u.x+u.y)*u.z);
}
float3 mlLeather(float3 col,float3 p,float3 n,float kind)
{
    float2 q=float2(abs(p.x)-.56*p.z,p.y+.59*p.z)*1000.;
    float aa=max(.34,length(fwidth(q))*.58);
    float micro=mlGrain(floor(q*.791));
    float macroVariation=mlGrain(floor(q*.29));
    float fade=saturate(1.8-aa*.58);
    col*=1.+((micro-.5)*.23+(macroVariation-.5)*.094)*fade;
    if(kind>9.5 && kind<10.5)
    {
        // A rolled edge with two lines of recessed stitching, above a
        // perforated graphite inset on both sides of the console.
        float side=abs(p.x);
        float y=1000.*(p.y-.741+.157*(side-.59)+.099*(p.z-1.03));
        float edge=abs(y);
        float mm=clamp(fwidth(y),.43,4.);
        float inset=1.-smoothstep(-.9,1.9,y);
        float2 cells=float2(q.x*.27,q.y*.27);
        cells.x+=.5*floor(cells.y);
        float dots=(1.-smoothstep(.05,.33,length(frac(cells)-.5)))*fade;
        float3 suede=col*float3(.11,.57,.64)+float3(.003,.005,.007);
        col=lerp(col*.70,suede*(1.-.52*dots),inset);
        col*=.57+.43*smoothstep(.4,3.7,edge);
        float stitches=(1.-smoothstep(.165,mm+.51,abs(edge-4.8)))*
                      smoothstep(.05,.28,abs(frac(q.x*.136)-.5));
        col+=float3(.10,.059,.043)*stitches*fade;
        col+=float3(.024,.032,.038)*(1.-smoothstep(.45,mm+.7,abs(y-1.15)));
    }
    return col;
}
