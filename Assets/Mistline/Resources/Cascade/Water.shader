Shader "Mistline/Cascade"
{
    Properties
    {
        [NoScaleOffset] _Fluid ("Billow, thread, glint, cell", 2D) = "gray" {}
        _Mode ("Layer", Float) = 3
        _Bias ("Film depth bias", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent-100" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Cull Off
        ZTest LEqual
        ColorMask RGB
        Offset [_Bias], [_Bias]

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #include "UnityCG.cginc"

            sampler2D _Fluid, _MLSky, _MLNoise, _MLCanopy;
            float4 _MLWeather, _MLEye, _MLDriver, _MLHeading, _MLUp;
            float _Mode;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            #include "../Rendering/Atmosphere.cginc"

            // Share the lens's depth-only contact kernel. The opaque depth behind
            // the veil is the rock face, never the position of the moving water.
            sampler2D _MainTex, _MLGlow;
            float4 _MLMotion;
            #define _MLFrameInfo float4(1. / _ScreenParams.xy, _ScreenParams.x / _ScreenParams.y, 1.)
            float ML_DEPTH(float2 uv)
            {
                return LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_LOD(_CameraDepthTexture, float4(saturate(uv), 0., 0.)));
            }
            #include "../Rendering/Optics.cginc"
            #undef _MLFrameInfo

            struct Input
            {
                float4 vertex : POSITION;
                float3 velocity : NORMAL;
                float2 uv : TEXCOORD0;
                float2 stage : TEXCOORD1;
                float2 data : TEXCOORD2;
                float4 color : COLOR;
            };

            struct Varying
            {
                float4 pos : SV_POSITION;
                float4 uvStage : TEXCOORD0;
                float4 controls : TEXCOORD1;
                float3 world : TEXCOORD2;
                float3 local : TEXCOORD3;
                float4 screen : TEXCOORD4;
            };

            Varying vert(Input v)
            {
                Varying o=(Varying)0;
                float3 pointOS = v.vertex.xyz;
                float opacity = v.color.a;
                float time = _MLWeather.z;
                float phase = 0.;
                float3 pointWS=float3(0.,0.,0.);
                if (_Mode > 3.5 && _Mode < 5.5)
                {
                    bool fog = _Mode > 4.5;
                    float duration = max(v.stage.y, .03);
                    phase = frac(time / duration + v.stage.x);
                    float age = phase * duration;
                    // The normal channel here contains launch velocity, in metres per second.
                    pointOS += v.velocity * age;
                    float3 travel = v.velocity;
                    if (!fog)
                    {
                        pointOS.y -= 4.905 * age * age;
                        travel.y -= 9.81 * age;
                    }
                    else
                    {
                        pointOS.x += .143 * sin(age * 2.15 + v.stage.x * 13.);
                        pointOS.z -= age * _MLWeather.y * .11;
                    }
                    float3 centerWS = mul(unity_ObjectToWorld, float4(pointOS,1.)).xyz;
                    float3 eye = mlSafe(_WorldSpaceCameraPos.xyz - centerWS);
                    float3 axis = fog ? float3(0.,1.,0.) : mul((float3x3)unity_ObjectToWorld,travel);
                    float3 side = mlSafe(cross(eye, axis));
                    float3 along = mlSafe(cross(side,eye));
                    float radius = v.data.x;
                    float halfSize = radius + length(travel) * v.data.y;
                    if (fog)
                    {
                        radius *= .46 + phase * .88;
                        halfSize = radius * v.data.y;
                    }
                    pointWS = centerWS + side * v.uv.x * radius + along * v.uv.y * halfSize;
                    opacity *= smoothstep(.0,fog ? .26 : .055,phase) * (1. - smoothstep(fog ? .48 : .81,1.,phase));
                }
                else
                {
                    if (_Mode > 1.5 && _Mode < 3.5)
                    {
                        float flight = v.uv.y - time;
                        float seed = v.data.x * 18.7;
                        float deflect = sin(flight * 6.1 + seed) * .61 + sin(flight * 16.4 + seed * .57) * .39;
                        if (_Mode > 2.5)
                        {
                            float free = smoothstep(0.,.22,v.stage.x);
                            float flutter = sin(3.81 * flight + 17.62 * v.data.x + v.uv.x * 3.1);
                            pointOS.x += free * (.022 + .074 * v.stage.x) * (deflect + .42*flutter);
                            pointOS.z += free * (.024 * sin(flight * 12. + seed) + .017 * deflect);
                        }
                        else pointOS.y += deflect * .012;
                    }
                    pointWS = mul(unity_ObjectToWorld, float4(pointOS,1.)).xyz;
                }
                o.world = pointWS;
                o.local = pointOS;
                o.uvStage = float4(v.uv,v.stage);
                o.controls = float4(v.data,opacity,phase);
                o.pos = UnityWorldToClipPos(pointWS);
                o.screen = ComputeScreenPos(o.pos);
                o.screen.z = -mul(UNITY_MATRIX_V,float4(pointWS,1.)).z;
                return o;
            }

            float4 stoneFilm(float3 p, float3 n, float3 view, float now)
            {
                float2 coord = float2(p.x,p.y+p.z*.27);
                float4 map = tex2D(_Fluid, coord * .108);
                float centre = p.x + .77 + .32*sin(p.y*1.17) + .11*(map.r-.5);
                float reach = 2.16 + 1.27*map.r + .22*map.b;
                float area = 1.-smoothstep(reach*.57,reach,abs(centre));
                area *= (1.-smoothstep(10.68,11.51,p.y)) * smoothstep(1.53,2.51,p.z);
                float vertical = p.y + now * 1.31;
                float4 wet = tex2D(_Fluid,float2(p.x*.48+map.r*.027,vertical*.15));
                float seep = smoothstep(.6,.94,wet.g) * (.55+.45*map.r);
                float rim = mlFresnel(abs(dot(view,n)));
                float3 base = float3(.016,.033,.037);
                float3 reflected = float3(.43,.59,.66)*(.21+rim*.48+seep*.22);
                float sheen = .14*rim+.6*seep;
                return float4(lerp(base,reflected,sheen),area*(.44+.2*map.r+.19*seep));
            }

            float4 falling(float4 uv, float2 data, float now, float rain, float d)
            {
                float u = uv.x, flight = uv.y - now;
                float seed = data.x, stray = data.y;
                float width = max(.091,uv.w);
                float depth = uv.z;
                // The longitudinal coordinate is flight time. Equal texture speeds produce
                // short filaments at the lip and long streaks at the bottom of the drop.
                float transverse = (u-.5)*width;
                float2 base = float2(seed+transverse*.31, seed*.61+flight*.43);
                float4 broad = tex2D(_Fluid,base);
                float2 curl = (broad.rr-.5)*float2(.048,.12);
                float4 large = tex2D(_Fluid,base+curl*.27);
                float2 fineUV = float2(seed*3.+transverse*1.26,flight*1.18+seed);
                float4 fine = tex2D(_Fluid,fineUV+curl*.63);
                float4 lace = tex2D(_Fluid,float2(transverse*.68+seed,flight*.83+seed*2.)+curl);
                float fibre = large.g*.38+fine.g*.34+lace.r*.18+broad.r*.1;
                float turbulence = .18+.56*depth+.10*rain;
                float eyelet = lace.r*.45+large.r*.15+fine.r*.40;
                float breakage = smoothstep(.19+.21*depth,.42+.19*depth,eyelet+.26*(fibre-.5));
                float edge = abs(u*2.-1.) + (large.g-.5)*(.34+.41*turbulence);
                float water = 1.-smoothstep(.39,1.03,edge+.19*(lace.r-.5));
                float wash = smoothstep(.16,.86,depth) * .17 + .12*stray;
                float foam = saturate(.09+.78*smoothstep(.21,.79,fibre)+wash+
                                      .24*(fine.b-.5)+lace.a*.12);
                float3 sky = float3(.667,.763,.766);
                float3 clear = float3(.103,.174,.197);
                float3 body = lerp(clear,sky,foam*(.65+.21*large.r));
                body += float3(.122,.134,.13) * smoothstep(.72,.94,fine.b)*foam;
                float alpha = (.29+.56*foam)*lerp(.96,.58,stray);
                alpha *= lerp(.91,.12+.88*breakage,.43+.53*depth) * water;
                alpha *= .86+.14*rain;
                return float4(body,alpha);
            }

            float4 runnel(float4 uv, float2 data, float now)
            {
                float u=uv.x;
                float gutter=data.y;
                float2 q=float2(data.x+(u-.5)*uv.w*.68,(uv.y-now)*.63+data.x);
                float4 ripple=tex2D(_Fluid,q);
                float4 cells=tex2D(_Fluid,q*float2(.74,.57)+float2((ripple.g-.5)*.06,.0));
                float crest=saturate(ripple.g*.47+cells.a*.32+ripple.r*.4+.06);
                float foam=smoothstep(.28,.88,crest);
                float rim=1.-smoothstep(.41,1.01,abs(2.*u-1.)+.21*(cells.r-.5));
                float3 color=lerp(float3(.044,.098,.105),float3(.69,.79,.81),foam*(.91-gutter*.67));
                color+=smoothstep(.68,.94,ripple.b)*.12;
                return float4(color,rim*(.43+.45*foam)*lerp(1.,.71,gutter));
            }

            float4 spindrift(float4 uv, float4 control, float now)
            {
                float2 q=uv.xy;
                float radius=dot(q,q);
                float drop=saturate(1.-radius);
                float4 shade=float4(.74,.859,.91,drop*drop*(.82+.18*sin(uv.z*41.+control.w*13.)));
                if (_Mode > 4.5)
                {
                    float2 drift=float2(uv.z*2.81+q.x*.175,uv.z+q.y*.18-now*.047);
                    float4 cloud=tex2D(_Fluid,drift);
                    float eddies=tex2D(_Fluid,drift*1.48+cloud.r*.067).r;
                    float density=saturate(1.-radius+(.53-cloud.r)*.29);
                    float alpha=density*density*(.32+cloud.r*.83+eddies*.57);
                    shade=float4(.631,.732,.756,alpha);
                }
                return shade;
            }

            float4 impact(float4 uv, float now)
            {
                float2 q=uv.xy;
                float r=length(q);
                float4 white=tex2D(_Fluid,q*.31+float2(uv.z,.13*now));
                float phase=frac(now*2.65+uv.z);
                float ring=1.-smoothstep(.0,.31,abs(r-phase+white.r*.1));
                float coverage=(1.-smoothstep(.29,.99,r))*(.32+ring*.61+white.a*.32);
                return float4(float3(.72,.81,.83)*(.77+.33*white.g),coverage);
            }

            half4 frag(Varying i) : SV_Target
            {
                float3 delta=_WorldSpaceCameraPos.xyz-i.world;
                float dist=length(delta);
                float3 eye=delta/max(.001,dist);
                float4 water=0.;
                float now=_MLWeather.z;
                float coverage=1.-smoothstep(119.,183.,dist);
                if (_Mode<1.5)
                {
                    float3 normal=mlSafe(cross(ddx(i.world),ddy(i.world)));
                    water=stoneFilm(i.local,normal,eye,now);
                }
                else if (_Mode<2.5) water=runnel(i.uvStage,i.controls.xy,now);
                else if (_Mode<3.5) water=falling(i.uvStage,i.controls.xy,now,_MLWeather.y,dist);
                else if (_Mode<5.5)
                {
                    water=spindrift(i.uvStage,i.controls,now);
                    float sceneZ=LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture,UNITY_PROJ_COORD(i.screen)));
                    float soft=saturate((sceneZ-i.screen.z)*(_Mode>4.5?1.9:13.));
                    coverage*=soft*saturate(i.screen.z-.24);
                    coverage*=1.-smoothstep(57.,_Mode>4.5?113.:81.,dist);
                }
                else water=impact(i.uvStage,now);
                float alpha=saturate(water.a*i.controls.z*coverage);
                clip(alpha-.001);
                float3 color=water.rgb*(.80+.16*_MLWeather.w+.055*mlCanopy(i.world));
                color=mlAerial(color,i.world,eye,dist);
                // Remove the cliff's projected contact shadows from the airborne
                // water contribution alone. The sky probe and road mirror skip
                // the lens pass, so their unmodified colour is already correct.
                float3 displacement=_WorldSpaceCameraPos.xyz-_MLEye.xyz;
                UNITY_BRANCH
                if (_Mode>2.5 && _Mode<3.5 && dist<33. && dot(displacement,displacement)<.0001)
                {
                    float2 screen=i.screen.xy/max(i.screen.w,.0001);
                    float backing=ML_DEPTH(screen);
                    float veil=smoothstep(.01,.24,backing-i.screen.z)*(1.-smoothstep(18.,33.,dist));
                    float occlusion=optOcclusion(screen,backing);
                    color*=lerp(1.,rcp(max(.49,occlusion)),.84*veil);
                }
                return half4(color,alpha);
            }
            ENDCG
        }
    }
    FallBack Off
}
