// Lens, contact shading, rain and colour transform. All calculations prior to the film response use scene-linear RGB.
// _MLFrameInfo: inverse size, width/height, exposure, _MLMotion: m/s, rain, time, screen droplets.
#ifndef ML_STABILITY
#define ML_STABILITY 0.
#endif
float optSat(float x) { return clamp(x,0.,1.); }
float optSmooth(float a,float b,float v) { float t=optSat((v-a)/(b-a));return t*t*(3.-2.*t); }
float optLuma(float3 c) { return dot(c,float3(.236,.684,.08)); }
float3 optLinear(float2 uv) { return tex2D(_MainTex,clamp(uv,.0001,.9999)).rgb; }
float optHash(float2 p) {
    float3 a=frac(float3(p.x,p.y,p.x)*float3(.1031,.103,.0973));
    a+=dot(a,a.yzx+33.33);
    return frac((a.x+a.y)*a.z);
}
float2 optHash2(float2 p) {
    float3 a=frac(float3(p.x,p.y,p.x)*float3(.1031,.103,.0973));
    a+=dot(a,a.yzx+33.33);
    return frac((a.xx+a.yz)*a.zy);
}
float3 optBright(float2 uv){
    float3 c=optLinear(uv);
    float intensity=max(max(c.r,c.g),c.b);
    return c*optSmooth(.597,1.69,intensity)*min(1.,5./(.1+intensity));
}
float3 optBloomPass(float2 uv) {
    float2 s=_MLFrameInfo.xy*1.33;
    float3 glow=optBright(uv+s)+optBright(uv-s)+optBright(uv+float2(s.x,-s.y))+optBright(uv+float2(-s.x,s.y));
    glow+=optBright(uv)*2.;
    return glow/6.;
}
float3 optBloom(float2 uv) {
    float2 texel=_MLFrameInfo.xy;
    float3 c=tex2D(_MLGlow,uv).rgb*1.68;
    float3 scatter=float3(0.,0.,0.);
    for(int j=0;j<6;j++) {
        float a=float(j)*2.39996;
        float2 dir=float2(cos(a),sin(a));
        float2 off=texel*dir*(4.56+float(j)*.743);
        c+=tex2D(_MLGlow,uv+off).rgb;
        scatter+=tex2D(_MLGlow,uv+off*2.67).rgb;
    }
    return c*.088+scatter*.055;
}
float optOccPair(float2 uv,float2 dir,float depth,float range) {
    float z1=ML_DEPTH(uv+dir);
    float z2=ML_DEPTH(uv-dir);
    float e1=(depth-z1)/range;
    float e2=(depth-z2)/range;
    float h1=optSat(e1*7.)*optSmooth(1.83,.11,e1);
    float h2=optSat(e2*7.)*optSmooth(1.83,.11,e2);
    return (h1+h2)*.68*optSmooth(.0027,.135,e1+e2);
}
float optOcclusion(float2 uv,float z) {
    float radius=clamp(.38/max(.2,z)*.66,.002,.057);
    float2 scale=radius*float2(1./_MLFrameInfo.z,1.);
    float range=.47+.011*z;
    float n=frac(52.9829189*frac(dot(floor(uv/_MLFrameInfo.xy),float2(.06711056,.00583715))));
    float a=6.283185*n;
    float2 dir=float2(cos(a),sin(a));
    float hits=0.;
    for(int j=0;j<6;j++) {
        float r=(float(j)+.61)*.16;
        hits+=optOccPair(uv,dir*scale*r,z,range*(.36+r));
        dir=float2(-.7374*dir.x+.6755*dir.y,-.6755*dir.x-.7374*dir.y);
    }
    return 1.-min(.57,hits*.115)*optSmooth(68.,20.,z);
}
float3 optDroplet(float2 p,float grid,float speed,float seed) {
    float t=_MLMotion.z;
    p+=seed;
    float2 scale=float2(grid,grid*.91);
    p*=scale;
    p.y+=speed*t;
    float2 id=floor(p);
    float2 rnd=optHash2(id+seed);
    float age=frac(t*(.086+rnd.x*.12)+rnd.y*12.62);
    float alpha=optSmooth(.0,.13,age)*optSmooth(.95,.55,age);
    float2 q=frac(p)-.5+(rnd-.5)*.74;
    q.x+=.023*sin(q.y*11.+rnd.x*15.+t*.82);
    q.y+=.087*age*age;
    float radius=.045+pow(rnd.x,3.)*.108;
    q.y*=.81+.33*rnd.y;
    float d=length(q)/radius;
    float dropAlpha=optSmooth(1.07,.76,d)*alpha*optSmooth(.51,.12,rnd.y);
    return float3(q*(dropAlpha*.143),dropAlpha*(.32+q.y*.596));
}
float optRainSheet(float2 screen,float cellX,float cellY,float speed,float phase,float wider) {
    float t=_MLMotion.z;
    float velocity=clamp(_MLMotion.x/43.,0.,1.);
    float2 slope=float2(-.084+velocity*(.51-screen.x)*.39,.978);
    float2 q=float2((screen.x-.5)*_MLFrameInfo.z,screen.y);
    q.x+=slope.x*q.y;
    q*=float2(cellX,cellY);
    q.x+=phase;
    float lane=optHash(float2(floor(q.x),phase));
    q.y+=t*speed*(.792+.41*lane)+lane*29.711;
    float2 id=floor(q);
    float2 rnd=optHash2(id);
    float2 g=frac(q)-.5+(rnd-.5)*float2(.849,.54);
    float h=abs(g.y);
    float lengthScale=.079+.192*rnd.x;
    float w=wider*(.65+.42*rnd.y);
    float core=optSmooth(w+.024,.0,abs(g.x))*optSmooth(lengthScale,.0,h);
    return core*optSmooth(.48,.984,rnd.y);
}
float3 optAA(float2 uv,float3 center) {
    float2 dx=float2(_MLFrameInfo.x,0.);
    float2 dy=float2(0.,_MLFrameInfo.y);
    float3 a=optLinear(uv+dy),b=optLinear(uv-dy),c=optLinear(uv+dx),d=optLinear(uv-dx);
    float e=optLuma(center);
    float north=optLuma(a),south=optLuma(b),east=optLuma(c),west=optLuma(d);
    float lowest=min(e,min(min(north,south),min(east,west)));
    float highest=max(e,max(max(north,south),max(east,west)));
    float gradient=(highest-lowest)/(highest+.018);
    float2 edge=float2(north-south,west-east);
    edge/=max(.001,max(abs(edge.x),abs(edge.y)));
    float2 shift=edge*_MLFrameInfo.xy*.648;
    float3 linearPair=(optLinear(uv-shift)+optLinear(uv+shift))*.5;
    float3 crossPair=(a+b+c+d)*.25;
    float blend=optSmooth(.115,.74,gradient);
    return lerp(center,linearPair*.78+crossPair*.22,blend*(.72-.335*ML_STABILITY));
}
float3 optFinish(float3 c,float2 uv) {
    c=max(c,float3(0.,0.,0.));
    float weather=_MLMotion.y;
    float luminance=optLuma(c);
    float bias=1.-optSmooth(.042,.52,luminance);
    float3 cool=float3(.836,.984,1.099);
    float3 tone=lerp(float3(1.,1.,1.),cool,(.38+.62*weather)*(.45+.55*bias));
    c*=tone;
    c=lerp(float3(luminance,luminance,luminance),c,.924-.057*weather);
    c+=float3(.0015,.0024,.0033)*bias;
    float2 q=uv-.5;
    c*=_MLFrameInfo.w*(1.-.41*optSmooth(.042,.598,dot(q,q)));
    // Fitted shoulder and toe; preserve the hue of luminous taillights.
    float3 f=(c*(2.51*c+.03))/(c*(2.43*c+.59)+.14);
    float3 neutral=c/(1.+c);
    float3 result=lerp(f,neutral,.132);
    return clamp(result,0.,1.);
}
float3 optComposite(float2 uv) {
    float wet=_MLMotion.y;float speed=abs(_MLMotion.x);
    float2 delta=uv-.5;
    float2 film=delta*float2(_MLFrameInfo.z,1.);
    float fringe=optSmooth(.16,.69,length(film));
    float3 beads=optDroplet(film,17.,.075,7.45)+optDroplet(film,28.,.008,33.696)+optDroplet(film,53.,.11,4.12)*.6;
    beads*=wet*fringe*max(0.,_MLMotion.w);
    float2 pos=uv+beads.xy;
    float z=ML_DEPTH(pos);
    float3 center=optLinear(pos);
    float3 scene=optAA(pos,center);
    float2 motion=(pos-float2(.5,.545))*optSmooth(8.,47.,speed)*fringe*.013;
    float3 drag=(optLinear(pos-motion)+optLinear(pos+motion)+optLinear(pos+motion*.35)+optLinear(pos-motion*.35))*.25;
    scene=lerp(scene,drag,optSmooth(11.,41.,speed)*fringe*.57*(_MLMotion.w<0.?optSmooth(1.7,3.,z):1.));
    scene*=optOcclusion(pos,z);
    #ifdef MISTLINE_FOREST_MIST
        scene=mistComposite(scene,pos,z);
    #endif
    float3 glow=optBloom(pos);
    float drops=optRainSheet(uv,96.,6.84,7.17,1.77,.037);
    drops+=optRainSheet(uv,174.,13.62,10.99,12.29,.058)*.67;
    drops+=optRainSheet(uv,51.54,4.46,6.97,2.671,.016)*1.18;
    float3 streak=float3(.667,.821,.963)*wet*drops*(.194+optLuma(scene)*.29)*optSmooth(_MLMotion.w<0.?1.63:.31,8.,z);
    scene+=glow*.392+streak;
    scene+=float3(.232,.264,.283)*beads.z;
    scene=lerp(scene,float3(.397,.471,.533),optSmooth(8.,211.,z)*.045*wet);
    float3 response=optFinish(scene,uv);
    float grain=(optHash(floor(uv/_MLFrameInfo.xy)+frac(_MLMotion.z)*17.211)-.5)*.0027;
    return max(float3(0.,0.,0.),response+grain);
}
