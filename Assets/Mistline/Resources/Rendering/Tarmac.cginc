#ifndef MISTLINE_TARMAC
#define MISTLINE_TARMAC
float2 mlRandom(float2 cell) {
    float3 p=frac(float3(cell.x,cell.y,cell.x)*float3(.1031,.1030,.0973));
    p+=dot(p,p.yzx+33.33);
    return frac((p.xx+p.yz)*p.zy);
}
float2 mlRipple(float2 uv) {
    float2 tile=floor(uv);
    float2 rnd=mlRandom(tile);
    float2 delta=frac(uv)-.5-(rnd-.5)*.39;
    float t=frac(rnd.y+_MLWeather.z*1.93);
    float r=length(delta);
    float ring=r-t*.316;
    float wave=cos(ring*154.)*mlRamp(.047,.002,abs(ring));
    return delta*(wave*(1.-t)*mlRamp(.9,.18,rnd.x))/(.01+r);
}
float mlStripe(float width,float x,float aa) {
    return 1.-smoothstep(width-aa,width+aa,abs(x));
}
float3 mlRoad(float3 p,float3 n,float2 uv,float4 attr,float3 eye,float d,float shadow) {
    float wet=_MLWeather.x;
    float2 microUV=uv*float2(.425,.411);
    float3 tar=tex2D(_MLBase,microUV).rgb;
    float3 aggregate=tex2D(_MLNormal,microUV).rgb;
    float3 macro=tex2D(_MLMacro,uv*float2(.063,.041)+.22).rgb;
    float roughMap=tex2D(_MLRough,microUV).r;
    float3 creases=tex2D(_MLNoise,uv*float2(.157,.064)).rgb;
    float3 patches=tex2D(_MLNoise,uv*.036).rgb;
    float3 grit=tex2D(_MLNoise,uv*.486).rgb;
    float radius=abs(uv.x);
    float edge=attr.g*8.0-radius;
    float grooves=mlRamp(.32,.04,abs(abs(radius-2.)-.77)+(creases.b-.5)*.1);
    float camber=mlRamp(1.1,.07,edge);
    float variation=mlSat(.55*creases.r+.45*patches.r+.1*(roughMap-.5));
    float liquid=mlRamp(.566,.716,variation+.103*camber-.059*grooves+.038*(grit.b-.45))*wet;
    float damp=mlSat(.28+.65*wet+.11*patches.g-.13*grooves);
    float visibility=mlCanopy(p);
    float inside=attr.r;
    // Roofed sections receive spray carried in by tyres. Open edges keep a
    // thin film, while the protected lane centre dries between tyre tracks.
    float covered=mlRamp(.96,.29,inside);
    float shelter=covered*mlRamp(-.21,1.66,edge+.41*(patches.g-.5));
    liquid*=1.-shelter*.79;
    damp*=1.-shelter*.34;
    float3 base=tar*lerp(float3(.934,.958,1.),float3(.341,.423,.509),damp);
    base*=clamp(.49+2.41*mlLuma(macro),.43,1.35)*(.795+.31*patches.g)*(1.-.21*grooves);
    base*=.92+.17*grit.b;
    // Narrow centre double ochre and solid white fog lines. Their chips and worn margins
    // are locked to the aggregate UV, so they remain stable as the car moves.
    float aa=clamp(fwidth(uv.x)*.69,.003,.125);
    float chip=(grit.z-.5)*.012;
    float centreLine=mlStripe(.052,abs(uv.x)-.109+chip,aa);
    float edgeLine=mlStripe(.076,edge-.252+chip,aa);
    float timing=max(mlStripe(.133,uv.y-.25,aa),mlStripe(.22,uv.y-5902.82,aa));
    float erode=mlRamp(.11,.38,.57*grit.b+.29*creases.b+.21*aggregate.z);
    float paint=mlSat(max(max(centreLine,edgeLine),timing)*erode);
    float3 marking=lerp(float3(.558,.597,.585),float3(.886,.455,.081),centreLine*(1.-timing));
    marking*=.64+.35*grit.b+.15*mlLuma(tar);
    base=lerp(base,marking,paint*.83);
    float2 ring=(mlRipple(uv*1.5)+mlRipple(uv*1.9+6.09))*(_MLWeather.y*.077*mlRamp(20.,3.,d)*(1.-covered));
    float3 roughN=mlNorm(p,n,microUV,aggregate,lerp(.59,.094,liquid)*(.91-.21*paint));
    roughN=mlSafe(roughN+float3(ring.x,0.,ring.y));
    float3 filmN=mlSafe(lerp(n,roughN,(.14+.112*grooves)*wet)+float3(creases.y-.5,0.,creases.z-.5)*.018);
    float3 reflected=reflect(-eye,filmN);
    float3 bare=tex2D(_MLPines,mlLatLong(reflected)).rgb;
    float3 fallback=lerp(min(bare*.132,float3(.73,.81,.85)),mlSky(reflected),.27+.45*mlRamp(.08,.84,reflected.y));
    fallback*=visibility*.75+.25;
    float4 clipP=ML_MUL(_MLMirrorVP,float4(p,1.));
    float2 screen=clipP.xy/max(.0001,clipP.w)*.5+.5;
    float mask=mlRamp(.5,.45,max(abs(screen.x-.5),abs(screen.y-.5)))*mlRamp(82.,18.,d)*_MLEye.w;
    float grain=roughMap*.24+grit.b*.26+creases.g*.45-.488;
    float2 bend=(aggregate.xy-.5)*float2(.017,.081)+grain*float2(.009,.038);
    screen+=bend*(1.23-.972*liquid+grooves*.128)+ring*.085;
    screen=clamp(screen,.005,.995);
    float3 mirror=tex2D(_MLMirror,screen).rgb;
    float2 blur=float2(.0014,.0091)*(.926-.814*liquid);
    mirror=mirror*.5+.25*(tex2D(_MLMirror,screen+blur).rgb+tex2D(_MLMirror,screen-blur).rgb);
    float3 environment=lerp(fallback,mirror,mask);
    float3 vehicle=mlBodySpace(p);
    float floorShadow=(1.-mlRamp(.8,1.59,abs(vehicle.x)))*(1.-mlRamp(1.7,2.91,abs(vehicle.z)))*mlRamp(.96,.1,abs(vehicle.y));
    float tyreShadow=mlRamp(.36,.074,abs(abs(vehicle.x)-.835))*mlRamp(.67,.07,min(abs(vehicle.z+1.60),abs(vehicle.z-1.28)));
    float occlusion=mlSat(1.-.77*floorShadow-.23*tyreShadow);
    float3 head=mlHeadlight(p);
    float tail=mlRamp(0.,.311,-vehicle.z-1.91)*exp2(-.624*abs(vehicle.z+2.254)-1.09*mlSq(abs(vehicle.x)-.653))*(.15+1.49*_MLDriver.w);
    float3 rear=float3(1.,.0086,.00411)*tail;
    #ifdef ML_RIVAL
    if(_MLRivalUp.w>.5) {
        float3 rel=p-_MLRival.xyz;
        float3 rv=float3(dot(rel,mlSafe(cross(_MLRivalUp.xyz,_MLRivalHeading.xyz))),dot(rel,_MLRivalUp.xyz),dot(rel,_MLRivalHeading.xyz));
        float ao=(1.-mlRamp(.8,1.59,abs(rv.x)))*(1.-mlRamp(1.7,2.91,abs(rv.z)))*mlRamp(.96,.1,abs(rv.y));
        float ty=mlRamp(.36,.074,abs(abs(rv.x)-.835))*mlRamp(.67,.07,min(abs(rv.z+1.60),abs(rv.z-1.28)));
        occlusion*=mlSat(1.-.77*ao-.23*ty);
        float lamp=mlRamp(0.,.311,-rv.z-1.91)*exp2(-.624*abs(rv.z+2.254)-1.09*mlSq(abs(rv.x)-.653))*(.15+1.49*_MLRival.w);
        rear+=float3(1.,.0086,.00411)*lamp;
        float along=rv.z-1.68;
        float cone=mlSat(.97-mlSq((abs(rv.x)-.67)/(1.65+max(0.,along)*.36))-mlSq((rv.y-.68+along*.098)/(.5+max(0.,along)*.19)));
        head+=float3(.805,.919,1.)*cone*cone*mlRamp(.33,2.2,along)*mlRamp(42.,14.,along)*2.65;
    }
    #endif
    float3 illumination=mlLight(roughN,shadow*visibility,visibility)*inside+head+rear;
    float3 direct=base*illumination*(1.-liquid*.41);
    float lamp=.45+.37*sin(uv.y*.7065);
    direct+=(1.-inside)*float3(.069,.052,.035)*lamp*(.17+base*8.3);
    float fresnel=mlFresnel(dot(filmN,eye));
    float weight=(.041+fresnel*.84)*(.087+.913*wet)*(.41+.655*liquid+.16*creases.r-.109*grooves);
    float reflectivity=mlSat(weight*(1.-paint*.44)*(1.-shelter*.28));
    float3 c=lerp(direct,environment,reflectivity);
    c+=mlSpec(roughN,eye,.486-liquid*.166)*.016*shadow*visibility*inside;
    c+=wet*(head*.017+rear*(.081+liquid*.11))*(.5+grit.g);
    c*=occlusion;
    return mlAerial(c,p,eye,d);
}
#endif
