Shader "Mistline/CarSurface"
{
    Properties
    {
        _BodyKit ("Player body", Float)=0
        _Wheel ("Wheel", Float)=0
        _Pigment ("Paint replacement", Vector)=(0,0,0,0)
        _TeamStripe ("Competition stripe", Vector)=(0,0,0,0)
        _RaceDigits ("Registration masks", Vector)=(0,0,0,0)
        _CabinMotion ("Wheel and wiper", Vector)=(1,0,1,0)
        _CabinDials ("Cluster", Vector)=(0,1,980,0)
        _Brake ("Brake", Range(0,1)) = 0
        _Wetness ("Wetness", Range(0,1)) = 1
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "DisableBatching"="True" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull Off
            ZWrite On
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ ASTER_RIVAL
            #pragma multi_compile_fog
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #include "CarWet.cginc"
            #include "Cabin.cginc"
            #include "Dash.cginc"
            #include "Lighting.cginc"
            #include "AutoLight.cginc"

            half _Brake;
            half4 _Pigment;
            half _BodyKit, _Wheel;
            struct Attributes
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 bodyColor : COLOR;
                float4 finish : TEXCOORD0;
            };
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 localPos : TEXCOORD1;
                half3 normal : TEXCOORD2;
                half4 bodyColor : TEXCOORD3;
                half4 finish : TEXCOORD4;
                UNITY_FOG_COORDS(5)
                SHADOW_COORDS(6)
            };

            Varyings vert(Attributes v)
            {
                Varyings o;
                mlInterior(v.vertex,v.normal,v.bodyColor.a*255.);
                #if defined(ASTER_RIVAL)
                // Sink only the two raised registration digits and the tiny
                // GT-07 badge into the shell. Keep the enamel, frame and ML.
                float3 p = v.vertex.xyz;
                if (v.bodyColor.a > .021 && p.z < -2.264 && p.y < .368 && p.x > .045)
                    v.vertex.z += .012;
                if (v.bodyColor.a < .001 && abs(v.bodyColor.r - .4) < .005 &&
                    abs(p.x - .675) < .056 && abs(p.y - .558) < .014 && abs(p.z + 2.204) < .016)
                    v.vertex.z += .04;
                #endif
                o.pos = UnityObjectToClipPos(v.vertex);
                o.world = mul(unity_ObjectToWorld,v.vertex).xyz;
                o.localPos = v.vertex.xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.bodyColor = v.bodyColor;
                #ifndef UNITY_COLORSPACE_GAMMA
                o.bodyColor.rgb = GammaToLinearSpace(v.bodyColor.rgb);
                #endif
                o.bodyColor.a *= 255.0h;
                o.finish = v.finish;
                UNITY_TRANSFER_FOG(o,o.pos);
                TRANSFER_SHADOW(o);
                return o;
            }

            #if defined(ASTER_RIVAL)
            float4 _RaceDigits;
            half4 _TeamStripe;
            float ribbon(float x, float centre, float width, float aa)
            {
                return saturate(.5 + (.5 * width - abs(x - centre)) / max(aa, .0001));
            }

            float foilBox(float2 p, float2 r)
            {
                float2 d = abs(p) - r;
                return max(d.x,d.y);
            }

            // Original forward-raked number, in cap-height units. Continuous
            // outlines keep the digits legible at oblique angles in the rain.
            float twelve(float2 p, float aa)
            {
                p.x -= .119 * p.y;
                float one = foilBox(p + float2(.302,0),float2(.088,.5));
                float flag = foilBox(p + float2(.418,-.356),float2(.118,.144));
                one = min(one,max(flag,.103 - p.y - .62*(p.x + .302)));
                float2 q = p - float2(.208,0);
                float cap = foilBox(q - float2(-.018,.416),float2(.284,.084));
                float top = foilBox(q - float2(.201,.259),float2(.092,.171));
                float diagonal = max(abs(q.y - .694*q.x + .036) - .105,abs(q.x) - .293);
                float heel = foilBox(q + float2(.201,.298),float2(.092,.129));
                float base = foilBox(q + float2(0,.416),float2(.293,.084));
                float two = min(min(cap,top),min(diagonal,min(heel,base)));
                two = max(two,q.x + q.y - .689);
                return saturate(.5 - min(one,two) / max(aa,.001)) * saturate(2.0 - 3.6*aa);
            }

            // A raked, seven-segment racing stencil. The two masks are uniform per car.
            float raceFoil(float2 p, float aa)
            {
                if(_RaceDigits.w < .5) return twelve(p,aa);
                p.x -= .119*p.y;
                int bits = (int)(p.x < 0. ? _RaceDigits.x : _RaceDigits.y);
                p.x += p.x < 0. ? .296 : -.296;
                float d=1.;
                if((bits&1)!=0) d=min(d,foilBox(p-float2(0., .431),float2(.209,.069)));
                if((bits&64)!=0)d=min(d,foilBox(p,float2(.209,.066)));
                if((bits&8)!=0) d=min(d,foilBox(p+float2(0., .431),float2(.209,.069)));
                if((bits&2)!=0) d=min(d,foilBox(p-float2( .165, .219),float2(.067,.206)));
                if((bits&4)!=0) d=min(d,foilBox(p-float2( .165,-.219),float2(.067,.206)));
                if((bits&16)!=0)d=min(d,foilBox(p-float2(-.165,-.219),float2(.067,.206)));
                if((bits&32)!=0)d=min(d,foilBox(p-float2(-.165, .219),float2(.067,.206)));
                return saturate(.5-d/max(aa,.001))*saturate(2.-3.6*aa);
            }

            half rivalFinish(float3 p, half enamel, half value, inout half3 albedo)
            {
                float3 aa = max(fwidth(p),float3(.0001,.0001,.0001));
                float side = abs(p.x);
                if (enamel > .5h)
                {
                    // Twin glacial bands continue from the nose across the
                    // deck and down the rear fascia. The rocker line sweeps
                    // upwards over the rear arch, with an ice-blue keyline.
                    float x = side - .022*saturate(p.z + .35);
                    float silver = ribbon(x,.299,.177,aa.x);
                    float trim = ribbon(x,.421,.016,aa.x);
                    float flank = smoothstep(.762,.87,side);
                    float edge = p.y + .152*p.z - .052*max(-p.z-.59,0.);
                    float edgeAA = aa.y + .203*aa.z;
                    silver = max(silver,flank*ribbon(edge,.392,.123,edgeAA));
                    trim = max(trim,flank*ribbon(edge,.478,.012,edgeAA));
                    float number = 0.;
                    if (side > .77 && abs(p.z) < .48)
                        number = raceFoil(float2((p.z+.017)*sign(p.x),p.y-.644)/.257,max(aa.z,aa.y)/.257);
                    else if (p.z < -2.136 && p.x > .5)
                        number = raceFoil(float2(p.x-.656,p.y-.566)/.108,max(aa.x,aa.y)/.108);
                    else if (p.z > 1.84 && p.y > .54)
                        number = raceFoil(float2(-p.x,2.01-p.z)/.255,max(aa.x,aa.z)/.255);
                    half3 ink = lerp(half3(.007,.039,.121),half3(.628,.747,.841),silver);
                    ink = lerp(ink,half3(.103,.486,.691),trim);
                    if (_RaceDigits.w > .5)
                    {
                        ink = lerp(_Pigment.rgb,_TeamStripe.rgb,silver);
                        ink = lerp(ink,_TeamStripe.rgb*.61h+.08h,trim);
                    }
                    half3 lettering=lerp(half3(.88,.929,.962),half3(.008,.013,.021),_RaceDigits.z);
                    albedo = lerp(ink,lettering,number) * value;
                }
                half registration = 0.0h;
                if (p.z < -2.265 && abs(p.x-.107) < .052 && abs(p.y-.33) < .046)
                {
                    registration = raceFoil(float2(p.x-.108,p.y-.33)/.066,max(aa.x,aa.y)/.066);
                    albedo = lerp(albedo,half3(.832,.816,.761),registration);
                }
                return registration;
            }
            #endif

            half3 optics(half kind, half idle)
            {
                if (kind < 1.5h) return half3(0,0,0);
                if (kind < 2.5h) return half3(1,.00335,.00121) * (idle + 3.0h * _Brake);
                if (kind < 3.5h) return half3(.991,.0075,.00243) * (idle + 17.0h * _Brake);
                if (kind < 4.5h) return half3(.584,.784,1) * idle;
                if (kind < 5.5h) return half3(1,.171,.00273) * idle;
                return half3(.982,.956,.823) * idle;
            }

            half4 frag(Varyings i) : SV_Target
            {
                half3 eye = AsterUnit(_WorldSpaceCameraPos.xyz - i.world);
                half3 n = AsterUnit(i.normal);
                n = dot(n,eye) < 0 ? -n : n;
                half metal = i.finish.x;
                half gloss = i.finish.y;
                half coat = i.finish.z;
                half3 albedo = i.bodyColor.rgb;
                half painted = saturate(1.0h - abs(i.bodyColor.a - 1.0h));
                half enamel = painted * smoothstep(.043h,.126h,albedo.r-albedo.g);
                half baseValue = clamp(albedo.r*1.69h,.12h,1.22h);
                albedo=lerp(albedo,_Pigment.rgb*baseValue,_Pigment.w*enamel);
                #if !defined(ASTER_RIVAL)
                if(_BodyKit>.5h)
                {
                    // Pinstripes and painted wheels are evaluated on the new
                    // local surfaces, without a texture atlas for each model.
                    float3 p=i.localPos;
                    if(_Wheel>.5h)
                    {
                        if(metal>.40h && length(p.yz)<.317 && abs(p.x)<.21)
                        {
                            half3 rim=_BodyKit<1.5h ? half3(.085,.10,.12) :
                                _BodyKit<2.5h ? half3(.83,.84,.79) : half3(.45,.245,.095);
                            albedo=lerp(albedo,rim,.79h);
                        }
                    }
                    else if(enamel>.5h)
                    {
                        float x=abs(p.x);
                        if(_BodyKit<1.5h)
                        {
                            if(p.y>1.18 || (p.y<.33 && x>.82))albedo=half3(.019,.023,.026);
                            if(p.y>.77 && p.z>1.13 && abs(p.x-.31)<.045)albedo=half3(.014,.021,.028);
                        }
                        else if(_BodyKit<2.5h)
                        {
                            float ribbon=p.z+.86*p.y-.16*x;
                            if(x>.83 && abs(ribbon-.58)<.456)albedo=half3(.86,.90,.89);
                            if(x>.83 && abs(ribbon-.045)<.049)albedo=half3(1.,.20,.026);
                            if(p.z>1.13 && p.y>.76 && x<.325)albedo=half3(.024,.038,.051);
                            if(p.z>1.12 && p.y>.76 && abs(x-.352)<.023)albedo=half3(.92,.91,.85);
                            if(p.y>1.20)albedo=half3(.82,.87,.86);
                        }
                        else
                        {
                            if(x<.147 && p.y>.63)albedo=half3(.022,.027,.031);
                            if(abs(x-.178)<.013 && p.y>.63)albedo=half3(.65,.36,.125);
                            if(p.y>1.052 && p.z<.22)albedo=half3(.021,.032,.041);
                        }
                    }
                }
                #endif
                #if defined(ASTER_RIVAL)
                half registration = rivalFinish(i.localPos,enamel,baseValue,albedo);
                #endif
                half3 outerN = AsterWetNormal(i.localPos,n,painted);
                half3 lightDir = AsterUnit(UnityWorldSpaceLightDir(i.world));
                half3 h = AsterUnit(lightDir + eye);
                half nv = saturate(dot(n,eye));
                half nl = saturate(dot(n,lightDir));
                half nh = saturate(dot(n,h));
                half shadow = SHADOW_ATTENUATION(i);
                half3 incident = _LightColor0.rgb * shadow * nl;
                half3 sky = max(ShadeSH9(half4(n,1)),half3(.012,.015,.019));

                // Roughness-dependent GGX lobe and a distinct top-coat reflection.
                float rough = max(.083,1.0 - gloss);
                float a2 = max(.0015,rough * rough * rough * rough);
                float denominator = nh * nh * (a2 - 1.0) + 1.0;
                float distribution = a2 / (3.14159 * denominator * denominator + .000001);
                float k = (rough + 1.0) * (rough + 1.0) * .125;
                float visibility = .25 / max((nl * (1.0-k) + k) * (nv * (1.0-k) + k),.02);
                half3 f0 = lerp(half3(.04,.04,.04),albedo,metal);
                half3 fLight = f0 + (1.0h - f0) * AsterFresnel(dot(h,eye));
                half3 fSky = f0 + (max(gloss.xxx,f0) - f0) * AsterFresnel(nv);
                half3 diffusivity = albedo * (1.0h - metal * .88h);
                half3 cloud=lerp(half3(.068,.076,.088),half3(.48,.524,.57),saturate(n.y*.63+.41));
                half3 skyBody=lerp(sky,cloud,.24h+.20h*enamel);
                half3 color = diffusivity * (skyBody + incident * .68h);
                color += fLight * incident * min(42.0,distribution*visibility);
                color += AsterReflections(n,eye,rough) * fSky * (.43h + gloss * .57h);

                half top = coat * (.063h + .028h*enamel + .735h*AsterFresnel(dot(outerN,eye)));
                top *= lerp(.84h,1.18h,_Wetness);
                half3 cleanReflection=AsterReflections(outerN,eye,.133h - .073h*_Wetness);
                half3 highlight=half3(.424,.493,.558)*smoothstep(.18h,.91h,reflect(-eye,outerN).y);
                color=lerp(color,cleanReflection*1.16h+highlight*.21h,top);
                color+=enamel*(outerN.y-n.y)*.046h*_Wetness;
                if(i.bodyColor.a<6.5h)color += optics(i.bodyColor.a,i.finish.w*16.0h);
                else if(i.bodyColor.a>8.5h && i.bodyColor.a<9.5h)
                    color=color*.56h+mlReadouts(i.localPos);
                else if(i.bodyColor.a<7.5h || i.bodyColor.a>9.5h)
                    color=mlLeather(color,i.localPos,n,i.bodyColor.a);
                #if defined(ASTER_RIVAL)
                color += registration * half3(.58,.561,.491);
                #endif
                half4 result = half4(color,1);
                UNITY_APPLY_FOG(i.fogCoord,result);
                return result;
            }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            Cull Off
            ZWrite On
            ZTest LEqual
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex shadowVert
            #pragma fragment shadowFrag
            #pragma multi_compile_shadowcaster
            #include "UnityCG.cginc"
            #include "Cabin.cginc"
            struct InputVertex { float4 vertex : POSITION; float3 normal : NORMAL; float4 bodyColor : COLOR; };
            struct Caster { V2F_SHADOW_CASTER; };
            Caster shadowVert(InputVertex v)
            {
                Caster o;
                mlInterior(v.vertex,v.normal,v.bodyColor.a*255.);
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }
            float4 shadowFrag(Caster i) : SV_Target
            {
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }
    Fallback Off
}
