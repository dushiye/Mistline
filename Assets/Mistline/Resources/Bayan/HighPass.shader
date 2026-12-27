Shader "Mistline/HighPass"
{
    Properties
    {
        _MLBase ("Aggregate", 2D) = "white" {}
        _MLNormal ("Aggregate normal", 2D) = "bump" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull Off ZWrite On
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local BP_UPLAND BP_GRAVEL BP_KAIDU BP_FIXTURES BP_FESCUE BP_SHALE
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"
            #include "Tianshan.cginc"
            sampler2D _MLBase,_MLNormal,_MLStone,_MLStoneNormal,_MLSoil,_MLSoilNormal;
            sampler2D _MLMirror;
            float4x4 _MLMirrorVP;
            float4 _MLRival,_MLRivalHeading,_MLRivalUp;
            struct Vtx {
                float4 vertex:POSITION;float3 normal:NORMAL;float4 color:COLOR;
                float3 uv:TEXCOORD0;UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Vary {
                float4 pos:SV_POSITION;float3 p:TEXCOORD0;float3 n:TEXCOORD1;
                float4 c:TEXCOORD2;float3 uv:TEXCOORD3;SHADOW_COORDS(4)
            };
            Vary vert(Vtx v) {
                UNITY_SETUP_INSTANCE_ID(v);
                Vary o;
                float3 p=mul(unity_ObjectToWorld,v.vertex).xyz;
                #if defined(BP_FESCUE)
                    float top=v.uv.y;
                    float phase=dot(p.xz,float2(.61,.577))+_MLWeather.z*2.328;
                    float blow=sin(phase)+.61*sin(phase*.326-_MLWeather.z*.94);
                    p.xz-=float2(.038+.028*blow,.019*blow)*top;
                    p.y-=mlRamp(59.,92.,distance(p,_WorldSpaceCameraPos.xyz))*top*.55;
                    o.pos=UnityWorldToClipPos(p);
                    o.n=UnityObjectToWorldNormal(v.normal);
                #elif defined(BP_FIXTURES)
                    if(v.uv.z>.9 && v.uv.z<2.1) {
                        float phase=dot(p.xz,float2(.612,.31))+_MLWeather.z*3.26+p.y*1.3;
                        p.xz+=v.uv.x*.114*float2(sin(phase),cos(phase*1.32));
                    }
                    o.pos=UnityWorldToClipPos(p);
                    o.n=UnityObjectToWorldNormal(v.normal);
                #else
                    o.pos=UnityObjectToClipPos(v.vertex);
                    o.n=UnityObjectToWorldNormal(v.normal);
                #endif
                o.p=p;o.c=v.color;o.uv=v.uv;
                TRANSFER_SHADOW(o);
                return o;
            }
            float3 country(float3 p,float3 n,float4 dyes,float shade,float3 eye,float d){
                float steep=1.-saturate(n.y);
                float2 st=p.xz;
                float2 up=st*.0182;
                float4 stain=tex2D(_MLNoise,up*.0941);
                float3 grit=tex2D(_MLNoise,bpRotate(up)*1.733+float2(.12,.49)).rgb;
                float3 grain=tex2D(_MLSoil,bpRotate(st)*.107).rgb;
                float3 lower=tex2D(_MLSoil,st*.0174).rgb;
                // Differentiate each projection independently to avoid stretched seams at rock folds.
                float2 uv1=bpRotate(p.zy)*.147;
                float2 uv2=float2(.94*p.x-.342*p.y,.342*p.x+.94*p.y)*.132;
                float2 uv3=st*.168;
                float3 weights=pow(abs(n),float3(4.,4.,4.));
                weights/=max(.001,weights.x+weights.y+weights.z);
                float3 rock=tex2D(_MLBase,uv1).rgb*weights.x+
                            tex2D(_MLBase,uv2).rgb*weights.z+
                            tex2D(_MLBase,uv3).rgb*weights.y;
                float3 rockN=mlNorm(p,n,uv1,tex2D(_MLNormal,uv1).rgb,.67)*weights.x+
                              mlNorm(p,n,uv2,tex2D(_MLNormal,uv2).rgb,.67)*weights.z+
                              mlNorm(p,n,uv3,tex2D(_MLNormal,uv3).rgb,.67)*weights.y;
                // Bend the UVs with the slope, then break up repeated strata on the far bank.
                float2 vein=st+float2(.112,.513)*p.y+8.3*(stain.gb-.5)+1.06*(grit.rg-.5);
                float3 crags=tex2D(_MLStone,vein*.0065).rgb;
                float3 outcrop=tex2D(_MLStone,bpRotate(vein)*.0142).rgb;
                crags=lerp(crags,outcrop,mlRamp(.239,.758,stain.r)*.57);
                float face=lerp(mlLuma(rock),mlLuma(crags),mlRamp(13.,230.,d)*.75);
                float dirt=mlRamp(.018,.248,dyes.r);
                float bare=saturate(.54*stain.g+.27*grit.b+.21*grain.r);
                float strata=sin((p.y+p.x*.145-p.z*.25)*.836+5.4*stain.r+3.*grit.r)*
                             mlRamp(113.,22.,d)+.52*(outcrop.r-outcrop.b)+.52*(grit.b-.48);
                float coverage=mlRamp(.09,.352,steep+(.45-bare)*.51+(.5-stain.r)*.24);
                #ifdef BP_SHALE
                    coverage=1.;dirt=1.;
                #endif
                float3 stone=lerp(float3(.081,.076,.072),float3(.45,.388,.325),saturate(face*2.7+.136*strata));
                stone*=.46+1.987*face+.29*grit.g;
                stone*=lerp(.57,1.21,stain.r)*lerp(.69,1.,dirt);
                float3 broad=tex2D(_MLNoise,bpRotate(st)*.000437).rgb;
                float field=stain.r*.26+stain.g*.19+grit.g*.087+broad.r*.54+.14*(broad.g-.49)+.37*steep;
                float3 meadow=lerp(float3(.047,.086,.025),float3(.326,.245,.078),mlRamp(.284,.797,field));
                meadow=lerp(meadow,meadow*float3(.68,1.068,.80),1.-mlRamp(9.,127.,p.y));
                float shore=(1.-dyes.a)*(1.-mlRamp(5.,13.,p.y));
                meadow=lerp(meadow,float3(.057,.093,.052)*(.58+stain.r*1.19),shore);
                meadow=lerp(meadow,float3(.173,.135,.077),1.-mlRamp(.35,2.8,p.y));
                float plants=dot(grain,float3(.7,1.67,.43))+dot(lower,float3(.64,1.33,.42));
                meadow*=.38+plants*1.12;
                meadow=lerp(stone*.94,meadow,dirt);
                float3 base=lerp(meadow,stone,coverage);
                float mineral=mlRamp(509.,813.,p.y);
                base=lerp(base,lerp(float3(.023,.029,.041),float3(.234,.201,.163),saturate(2.86*mlLuma(crags))),mineral);
                // A windward snow line that picks out the long gullies and stops at rock buttresses.
                float drift=dot(tex2D(_MLNoise,st*.00079).rgb,float3(.37,.39,.24));
                float z=p.y+169.*(grit.b-.41)+309.*(drift-.46)+213.*(crags.r-.206);
                float cold=mlRamp(743.,1178.,z);
                float2 rockCoord=float2(p.x+.42*p.z,p.z*.3+p.y*.905)*.00241;
                float3 massif=tex2D(_MLStoneNormal,rockCoord).rgb;
                float ledge=dot(massif.xy-.5,float2(.46,.33));
                float cover=mlRamp(.464,.794,n.y+drift*.268+min(.123,(z-1274)*.00019)+stain.g*.179-.225+ledge);
                base*=1.+mineral*(.86*ledge+.32*(stain.g-.5));
                base=lerp(base,float3(.716,.773,.881)*(.59+.47*drift+.27*ledge),cold*cover);
                base*=1.-_MLWeather.x*.23*(1.-cold);
                float3 roughN=mlSafe(lerp(n,rockN,coverage*mlRamp(190.,23.,d)));
                float3 nearN=mlNorm(p,n,st*.24,tex2D(_MLSoilNormal,st*.24).rgb,.57);
                roughN=mlSafe(lerp(roughN,nearN,(1.-coverage)*mlRamp(67.,5.,d)));
                float3 fault=mlSafe(float3(massif.x-.5,0.,massif.y-.5)*1.12+roughN);
                roughN=mlSafe(lerp(roughN,fault,mineral));
                float3 faceN=mlSafe(cross(ddy(p),ddx(p)));
                faceN*=sign(dot(faceN,n));
                roughN=mlSafe(lerp(roughN,faceN,.195*mineral));
                float3 result=base*bpDirect(roughN,p,shade*lerp(.044,1.,dyes.b),dyes.g);
                result*=1.-.395*mineral*(1.-saturate(n.y*.9+ledge));
                result+=base*.64*mlHeadlight(p);
                return result;
            }
            float3 gravel(float3 p,float3 n,float3 uv,float3 view,float d,float shadow) {
                float wet=_MLWeather.x;
                float2 st=uv.xy;
                float2 A=st*float2(.286,.249)+.016*tex2D(_MLNoise,st*.029).rg;
                float3 a=tex2D(_MLBase,A).rgb;
                float3 b=tex2D(_MLBase,bpRotate(st)*.172).rgb;
                float3 grain=tex2D(_MLNormal,A).rgb;
                float3 dust=tex2D(_MLNoise,st*float2(.083,.047)).rgb;
                float3 pattern=tex2D(_MLNoise,st*float2(.416,.016)).rgb;
                float3 macro=tex2D(_MLNoise,p.xz*.008).rgb;
                float edge=mlRamp(.756,1.,abs(uv.z)+.135*(dust.r-.5));
                float rut=abs(abs(st.x+.154*sin(st.y*.12)+.085*sin(st.y*.41))-.87);
                float other=abs(abs(st.x+.16*sin(st.y*.069)+.53)-1.04);
                float track=mlRamp(.38,.066,rut)*.76+mlRamp(.34,.10,other)*.28;
                float stripes=tex2D(_MLNoise,st*float2(1.25,.0075)).r;
                float compaction=mlSat(.25+.36*stripes+.25*track+.21*pattern.r-edge*.48);
                float grey=mlLuma(a)*.69+mlLuma(b)*.31;
                float3 mat=lerp(a*.72+b*.28,float3(1.155,.851,.651)*grey,.62)*.67;
                mat=lerp(mat,float3(.217,.178,.14)*(.47+.73*grey),compaction*.52);
                float furrow=mlRamp(.415,.12,rut+(dust.b-.5)*.11);
                float grind=mlRamp(.31,.11,abs(abs(st.x)-2.592)+.16*(pattern.b-.36));
                mat*=lerp(.92,1.16,macro.g)*lerp(1.06,.736,furrow+.68*grind);
                mat*=.65+.66*saturate((grain.z-.81)*4.08);
                mat*=.841+.314*stripes;
                mat*=.82+.42*tex2D(_MLNoise,p.xz*.084).b;
                float breakup=mlRamp(.79,.922,abs(uv.z)+.127*(pattern.r-.53)+.164*(dust.r-.5));
                float3 gritRock=tex2D(_MLStone,p.xz*.5).rgb*.83+mat*.36;
                mat=lerp(mat,gritRock*.80,breakup*.78);
                mat*=.72+macro.r*.43+(.57-pattern.g)*.29;
                mat*=.88+.19*dust.g-.36*track*stripes;
                mat*=1.-edge*.13;
                float dash=1.-mlRamp(.117,.179,min(abs(st.y),abs(st.y-10030.74)));
                mat=lerp(mat,float3(.884,.82,.661),dash*.68*(1.-edge));
                float liquid=mlRamp(.482,.69,.35*dust.r+.28*pattern.g+.163*macro.g+.102*track+.093*grind+.12*dust.b)*wet;
                mat*=1.-.44*wet-.27*liquid;
                float3 N=mlNorm(p,n,A,grain,lerp(1.29,.79,compaction)*(1.-liquid*.91));
                float3 clr=mat*bpDirect(N,p,shadow,1.);
                float3 body=mlBodySpace(p);
                float footprint=1.-mlRamp(.64,1.35,abs(body.x));
                footprint*=1.-mlRamp(1.3,2.72,abs(body.z));
                footprint*=1.-mlRamp(.15,1.9,abs(body.y));
                if(_MLRivalUp.w>.5){
                    float3 e=p-_MLRival.xyz;
                    float a1=abs(dot(e,cross(_MLRivalUp.xyz,_MLRivalHeading.xyz)));
                    float a2=abs(dot(e,_MLRivalHeading.xyz));
                    footprint=max(footprint,(1.-mlRamp(.54,1.4,a1))*(1.-mlRamp(1.45,2.68,a2))*(1.-mlRamp(.156,1.87,abs(e.y))));
                }
                float3 halfDir=mlSafe(view+bpSun);
                float spec=pow(saturate(dot(halfDir,N)),34.)*(.062+.124*wet);
                clr+=float3(1.,.734,.441)*spec*shadow*(1.-.74*wet);
                clr+=mlHeadlight(p)*(.15+.56*wet)*mat;
                if(wet>.05){
                    float4 rp=mul(_MLMirrorVP,float4(p,1.));
                    float2 q=rp.xy/max(.0001,rp.w)*.5+.5;
                    float2 shift=(grain.xy-.5)*(.044-.038*liquid);
                    float3 image=tex2D(_MLMirror,saturate(q+shift)).rgb;
                    float bounds=mlRamp(.01,.11,min(min(q.x,1.-q.x),min(q.y,1.-q.y)));
                    float3 mirrored=lerp(float3(.312,.365,.409),image,_MLEye.w*bounds*mlRamp(135.,45.,d));
                    clr=lerp(clr,mirrored,wet*(.022+.76*mlFresnel(dot(view,N)))*(.21+.79*liquid));
                }
                return clr*(1.-footprint*.75);
            }
            float3 river(float3 p,float3 v,float d){
                float2 q=p.xz*.0053;
                float3 curl=tex2D(_MLNoise,q+_MLWeather.z*float2(.0053,.0032)).rgb;
                float3 n=mlSafe(float3(curl.r*.17-.085,1.,curl.g*.15-.075));
                float3 r=reflect(-v,n);
                float glint=pow(saturate(dot(bpSun,r)),161.);
                float3 ice=bpHorizon(r);
                float3 c=lerp(float3(.019,.084,.096),ice,.13+.67*mlFresnel(dot(v,n)));
                return c*(.68+.43*curl.r)+glint*float3(2.98,1.76,.821)*(1.-.8*_MLWeather.x);
            }
            float3 fixtures(float3 p,float3 n,float3 tag,float3 base,float shade){
                float2 uv=tag.xy;
                if(tag.z>1.75 && tag.z<2.5){
                    float t=frac(uv.y*4.+uv.x*.265);
                    base=lerp(base,float3(.046,.048,.043),.94*step(.69,t));
                }
                if(tag.z>2.75 && tag.z<3.5){
                    float checks=fmod(floor(uv.x*34)+floor(uv.y*3),2.);
                    if(abs(uv.x-.5)>.25)base=lerp(float3(.02,.022,.024),float3(.945,.916,.803),checks);
                    else {
                        float x=uv.x-.028*uv.y;
                        float stripeMask=step(.38,frac(x*15.))*step(.398,x)*step(x,.6);
                        base=lerp(base,float3(1.,.267,.036),stripeMask);
                    }
                }
                if(tag.z>3.75){
                    float x=uv.x-.77+abs(uv.y-.5)*.73;
                    float k=1.-mlRamp(.127,.148,abs(x+.095));
                    if(min(min(uv.x,1.-uv.x),min(uv.y,1.-uv.y))<.053)k=1.;
                    base=lerp(base,float3(.017,.011,.006),k);
                }
                float3 stain=tex2D(_MLNoise,p.xz*.138+p.y*.116).rgb;
                return base*(.78+.32*stain.r)*(bpDirect(n,p,shade,1)+mlHeadlight(p));
            }
            float4 frag(Vary i):SV_Target {
                float3 delta=_WorldSpaceCameraPos.xyz-i.p;
                float d=length(delta);
                float3 view=delta/max(.001,d);
                float3 n=mlSafe(i.n);
                float shadow=.13+.87*SHADOW_ATTENUATION(i);
                float3 c;
                #if defined(BP_GRAVEL)
                    c=gravel(i.p,n,i.uv,view,d,shadow);
                #elif defined(BP_KAIDU)
                    c=river(i.p,view,d);
                #elif defined(BP_FIXTURES)
                    c=fixtures(i.p,dot(n,view)<0?-n:n,i.uv,i.c.rgb,shadow);
                #elif defined(BP_FESCUE)
                    float3 n1=mlSafe(n*sign(dot(n,view))+float3(0.,1.45,0.));
                    float rim=pow(saturate(dot(-view,bpSun)),5.);
                    c=i.c.rgb*(.56+.56*i.uv.y)*(bpDirect(n1,i.p,shadow,.85)+float3(.88,.55,.14)*rim*i.uv.y);
                #elif defined(BP_SHALE)
                    if(dot(n,view)<0.)n=-n;
                    c=country(i.p,n,float4(1.,.87,1.,1.),shadow,view,d);
                #else
                    c=country(i.p,n,i.c,shadow,view,d);
                #endif
                return float4(bpAir(c,i.p,-view,d),1.);
            }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual Cull Off
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex sv
            #pragma fragment sf
            #pragma multi_compile_shadowcaster
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct V{float4 vertex:POSITION;float3 normal:NORMAL;UNITY_VERTEX_INPUT_INSTANCE_ID};
            struct O{V2F_SHADOW_CASTER;};
            O sv(V v){UNITY_SETUP_INSTANCE_ID(v);O o;TRANSFER_SHADOW_CASTER_NORMALOFFSET(o) return o;}
            float4 sf(O i):SV_Target{SHADOW_CASTER_FRAGMENT(i)}
            ENDCG
        }
    }
}
