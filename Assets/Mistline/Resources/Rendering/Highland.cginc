#ifndef MISTLINE_HIGHLAND
#define MISTLINE_HIGHLAND
float3 mlTriRock(float3 p,float3 n) {
    float3 w=abs(n); w=w*w*w*w; w/=max(.00001,w.x+w.y+w.z);
    float2 side=p.zy*float2(.171,.189)+p.x*.027;
    float2 front=p.xy*float2(.187,.203)-p.z*.029;
    return tex2D(_MLStone,side).rgb*w.x+tex2D(_MLStone,p.xz*.174).rgb*w.y+tex2D(_MLStone,front).rgb*w.z;
}
float3 mlGround(float3 p,float3 n,float2 uv,float4 attr,float3 view,float d,float shadow,float farLand) {
    float canopy=mlCanopy(p);
    float3 noise=tex2D(_MLNoise,p.xz*.0021).rgb;
    float3 more=tex2D(_MLNoise,p.xz*.0277+p.y*.0003).rgb;
    float slope=mlRamp(.64,.893,n.y+.21*(more.x-.5)+.12*(attr.b-.5));
    float3 rock=mlTriRock(p,n);
    float3 earth=tex2D(_MLSoil,uv).rgb;
    float3 green=lerp(float3(.016,.042,.027),float3(.089,.115,.058),noise.x*noise.y);
    green*=.63+more.g*.6+more.b*.24;
    float3 soil=earth*float3(.397,.471,.409);
    soil=lerp(soil,green,mlRamp(.24,.98,attr.b+more.x*.5)*.82);
    soil=lerp(soil,earth*.257,attr.g);
    rock*=float3(.268,.298,.304)*(.53+.86*attr.b)*(.53+more.b*.9);
    rock*=lerp(float3(.76,.89,.81),float3(1.,.953,.916),noise.g);
    float3 col=lerp(rock,soil,slope);
    float high=mlRamp(432.,880.,p.y+noise.g*126.);
    float3 forest=lerp(float3(.014,.039,.033),float3(.056,.086,.062),noise.g);
    forest*=.54+.8*more.g+.17*more.b;
    float3 distant=lerp(rock,forest,slope*(1.-high));
    col=lerp(col,distant,mlRamp(152.,426.,d));
    float frost=mlRamp(990.,1460.,p.y+210.*noise.y+190.*n.y);
    col=lerp(col,float3(.64,.72,.77),frost*mlRamp(.38,.93,n.y+.25*noise.r));
    float3 mapped=tex2D(_MLSoilNormal,uv).rgb;
    float2 stoneUV=(abs(n.x)>abs(n.z)?p.zy:p.xy)*.187;
    float3 stoneN=tex2D(_MLStoneNormal,stoneUV).rgb;
    float3 nearN=mlNorm(p,n,uv,mapped,.55);
    float3 faceN=mlNorm(p,n,stoneUV,stoneN,.78);
    float3 bent=mlSafe(lerp(n,lerp(faceN,nearN,slope),mlRamp(120.,18.,d)));
    float ao=attr.r*canopy;
    float3 lights=mlLight(bent,shadow*canopy,ao);
    col*=lights+mlHeadlight(p);
    col+=.013*mlSpec(bent,view,.5)*shadow*ao;
    return mlAerial(col,p,view,d);
}
float3 mlReservoir(float3 p,float3 view,float d) {
    float t=_MLWeather.z;
    float2 warp=tex2D(_MLNoise,p.xz*float2(.003,.018)+t*.0028).gb-.5;
    warp+=(tex2D(_MLNoise,p.xz*float2(.009,.06)-t*.00575).bg-.5)*.4;
    float3 n=mlSafe(float3(warp.x*.15,1.,warp.y*.25));
    float3 refl=reflect(-view,n);
    float3 sky=mlSky(refl);
    float fresnel=mlFresnel(dot(n,view));
    float3 c=lerp(float3(.009,.043,.055),sky,.059+.34*fresnel);
    // Resolve the bridge's reflection against its vertical span. This remains
    // independent of the road's planar capture and follows the reservoir ripples.
    float2 bank=float2(.230704,-.973024);
    float2 side=float2(-bank.y,bank.x);
    float2 basePos=float2(39.,-10.);
    float denominator=dot(refl.xz,side);
    float r=dot(basePos-p.xz,side)/(abs(denominator)<.00001?.00001:denominator);
    float3 onBridge=p+refl*r;
    float along=dot(onBridge.xz-basePos,bank)/836.592;
    float piers=mlRamp(11.,3.,min(abs(along-.24),abs(along-.76))*836.);
    float under=mlRamp(6.4,1.08,abs(onBridge.y-62.));
    float shadow=max(piers*mlRamp(172.,146.,onBridge.y),under);
    shadow*=mlRamp(.0,.02,along)*mlRamp(1.,.964,along)*mlRamp(.0,6.,r)*mlRamp(1230.,130.,r);
    c=lerp(c,c*.44+float3(.043,.008,.004),shadow*.83);
    c*=.78+.12*warp.x+.22*mlRamp(160.,940.,d);
    float sparkle=pow(mlSat(dot(mlSun(),refl)),23.)*(.28+warp.y*.63);
    c+=sparkle*float3(1.,.844,.65)*_MLWeather.w;
    return mlAerial(c,p,view,d);
}
float3 mlFixture(float3 p,float3 n,float2 uv,float4 attr,float3 eye,float d,float shadow,float kind) {
    // 4 aggregate 5 masonry 6 and 7 scans, 8 galvanised metal 9 concrete 10 prism 11 light 12 sign.
    float3 tint=mlFromSRGB(attr.rgb);
    float visible=mlCanopy(p);
    float3 head=mlHeadlight(p);
    float3 c=tint;
    float3 ruff=tex2D(_MLNoise,uv*.218).rgb;
    float rough=.48;
    float gloss=.17;
    if(kind<7.5) {
        float3 base=tex2D(_MLBase,uv).rgb;
        float3 relief=tex2D(_MLNormal,uv).rgb;
        n=mlNorm(p,n,uv,relief,kind<4.5?.58:.89);
        c=base*tint*(.69+.37*ruff.g);
        if(kind>5.5) {
            float moss=mlRamp(.34,.94,n.y+.48*(ruff.r-.43));
            c=lerp(c,c*float3(.364,.594,.27)+float3(.013,.018,.006),moss*.85);
            c*=.76;
        }
        else if(kind<4.5) c=lerp(c,float3(mlLuma(c),mlLuma(c),mlLuma(c)),.66)*.88;
        gloss=.2+.13*ruff.r;
    } else if(kind<8.5) {
        c*=.368+.23*ruff.g+.095*ruff.b;
        rough=.37; gloss=.54;
    } else if(kind<9.5) {
        c*=.42+.262*ruff.r+.13*ruff.b;
    }
    float3 result=c;
    if(kind<9.5) {
        float3 lighting=mlLight(n,shadow*visible,visible);
        float3 ray=reflect(-eye,n);
        float f=mlFresnel(dot(n,eye));
        float3 env=lerp(float3(.058,.083,.103),float3(.721,.812,.861),mlRamp(.03,.54,ray.y));
        result=c*(lighting+head)+gloss*visible*(env*(.057+f*.36)+.096*mlSpec(n,eye,rough)*shadow);
    } else if(kind<10.5) {
        result=c*(.93+1.29*head+mlRamp(61.,15.,d)*.66);
    } else if(kind<11.5) {
        result=c*4.12;
    } else {
        float3 panel=tex2D(_MLBase,uv).rgb;
        result=panel*(.64+.21*ruff.b)*(.82+.55*shadow+head*.85);
    }
    return mlAerial(result,p,eye,d);
}
#endif
