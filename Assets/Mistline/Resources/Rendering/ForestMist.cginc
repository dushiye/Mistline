#ifndef MISTLINE_FOREST_MIST
#define MISTLINE_FOREST_MIST
// The four channels store cumulative extinction to four distances along each
// camera ray. Full-res scene depth selects and interpolates the two bounding
// slices, keeping foreground needles, cable stays and tail lamps in focus.
sampler2D _MLHeight, _MLNoise, _MLMistField;
float4 _MLMistEye, _MLMistRight, _MLMistUp, _MLMistForward;
float _MLSteppe;
float mistSquare(float x){return x*x;}
float mistAt(float3 p, float t)
{
    float2 uv=(p.xz+float2(768.5,384.5))/1537.;
    float edge=max(abs(uv.x-.5),abs(uv.y-.5));
    float terrain=tex2Dlod(_MLHeight,float4(uv,0,2.28)).r;
    float h=p.y-terrain;
    // Two advected fields with different velocities give the edges a little
    // shear. Filtering in world space keeps them steady as the camera turns.
    float2 wind=float2(.962,-.345)*t;
    float2 a=(p.xz+wind*.74)*.00142+p.y*float2(.0019,.0023);
    float2 b=(p.zx+wind.yx*1.51)*float2(.00374,.0025)+p.y*float2(.0011,-.0037);
    float2 cloud=tex2Dlod(_MLNoise,float4(a,0,1.26)).rg;
    float2 swirls=tex2Dlod(_MLNoise,float4(b,0,2.51)).gr;
    float drift=.51*cloud.y+.29*cloud.x+.20*swirls.x;
    if(_MLSteppe>.5){
        float group=smoothstep(.313,.729,drift+.048*sin(p.y*.12+t*.15));
        return .108+group*(.47+.38*exp2(-mistSquare((p.y-315.-114.*cloud.r)/52.)));
    }
    float lo=2.46+cloud.x*6.54+4.4*(swirls.y-.5);
    float depth=6.7+cloud.y*9.1;
    float veil=exp2(-mistSquare((h-lo)/depth));
    float banks=exp2(-mistSquare((h-26.-13.*cloud.y)*.054));
    float inForest=smoothstep(-.17,5.23,h);
    float patches=smoothstep(.36,.704,drift);
    float summit=smoothstep(248.,376.,p.y);
    float density=veil*patches+.34*banks*smoothstep(.438,.714,swirls.y*.42+cloud.x*.58);
    return density*inForest*(1.-smoothstep(.469,.50,edge))*(.89+.59*summit);
}
float4 mistField(float2 uv)
{
    float3 ray=_MLMistForward.xyz+(uv.x*2.-1.)*_MLMistRight.xyz+(uv.y*2.-1.)*_MLMistUp.xyz;
    float3 start=_MLMistEye.xyz;
    float clock=_MLMistEye.w;
    float4 total=0.;
    // Depths along the optical axis, in metres. Sample where the gradient
    // matters most. Farther ranges already have mountain and reservoir fog.
    int samples=(int)_MLMistUp.w;
    [loop] for(int j=0;j<samples;j++)
    {
        float u=(j+.5)/samples;
        total.x+=mistAt(start+ray*(9.+u*25.),clock);
        total.y+=mistAt(start+ray*(34.+u*32.),clock);
        total.z+=mistAt(start+ray*(66.+u*49.),clock);
        total.w+=mistAt(start+ray*(115.+u*70.),clock);
    }
    total*=float4(25.,32.,49.,70.)*(.00292*length(ray)*_MLMistForward.w/samples);
    total.y+=total.x;
    total.z+=total.y;
    total.w+=total.z;
    return total;
}
float3 mistComposite(float3 c,float2 uv,float z)
{
    if(_MLMistForward.w<.001||z<=9.)return c;
    float4 layers=tex2D(_MLMistField,uv);
    float4 a=saturate((z-float4(9.,34.,66.,115.))/float4(25.,32.,49.,70.));
    float amount=dot(layers,float4(a.x-a.y,a.y-a.z,a.z-a.w,a.w));
    float3 light=lerp(float3(.246,.317,.354),float3(.426,.496,.543),
        saturate(.461+uv.y*.48+_MLMistForward.y*.5));
    return lerp(c,light,1.-exp2(-amount));
}
#endif
