Shader "Mistline/Forest"
{
    Properties
    {
        _MainTex ("Vegetation and rock atlas", 2D) = "white" {}
        [NoScaleOffset] _Relief ("Linear tangent detail", 2D) = "bump" {}
        _Kind ("Material family", Float) = 0
        _StaticCover ("World-space leaves and twigs", Float) = 0
        _CarCentred ("Road and paint reflections", Float) = 0
        _FineMinScale ("Keep saplings on standard geometry", Float) = 0
        _Cutoff ("Cutout threshold", Range(0,1)) = 0.34
        _WindScale ("Branch movement in metres", Float) = 0.085
        _LodRange ("Incoming and outgoing overlap", Vector) = (-2,-1,570,640)
    }

    SubShader
    {
        Tags { "Queue"="AlphaTest" "RenderType"="TransparentCutout" "IgnoreProjector"="True" }
        Cull Off
        ZWrite On

        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex, _Relief;
        float _Kind, _WindScale, _Cutoff, _StaticCover, _FineMinScale, _CarCentred;
        float4 _LodRange, _MistlineForestEye;
        float4 _MLWeather, _MLDriver;

        struct PlantInput
        {
            float4 vertex : POSITION;
            float3 normal : NORMAL;
            float4 tangent : TANGENT;
            float2 uv : TEXCOORD0;
            half4 color : COLOR;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        float3 WindOffset(float3 world, float3 anchor, half bend)
        {
            float wave = _MLWeather.z * 1.34 + dot(anchor.xz, float2(.219, .066));
            float gust = sin(wave) * .76 + sin(world.x * .65 + world.z * .38 + _MLWeather.z * 1.86) * .24;
            return float3(gust, -.06 * abs(gust), gust * .36) * (bend * _WindScale * (.70 + .52 * _MLWeather.y));
        }

        float2 PlantFade(float3 anchor, float3 world)
        {
            float scaleXZ = length(unity_ObjectToWorld._m00_m10_m20);
            float scale = abs(_Kind - 2.0) < .5 ? min(1., .24 + .94 * scaleXZ) : 1.;
            if (_Kind < .5 || abs(_Kind - 3.) < .5) scale = min(1., .28 + 1.2 * scaleXZ);
            float3 centre = lerp(_MistlineForestEye.xyz, _MLDriver.xyz, _CarCentred);
            float d = distance(centre, lerp(anchor, world, _StaticCover)) / max(.001, scale);
            float2 fade = saturate((d - _LodRange.xz) / max(_LodRange.yw - _LodRange.xz, .001));
            if (scaleXZ <= _FineMinScale) fade.x = 1.;
            return fade;
        }

        float PlantCoverage(float2 pixel, float2 fade)
        {
            // The same threshold on adjacent LODs yields complementary coverage
            // in either a main-camera or a shadow-map pass.
            float grain = frac(52.9829189 * frac(dot(floor(pixel), float2(.06711056,.00583715))));
            return min(fade.x - grain, grain - fade.y);
        }
        ENDCG

        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex ForestVertex
            #pragma fragment ForestFragment
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #pragma multi_compile_instancing
            #include "Lighting.cginc"
            #include "AutoLight.cginc"
            sampler2D _MLSky, _MLNoise, _MLCanopy;
            float4 _MLHeading, _MLUp, _MLEye;
            #include "../Resources/Rendering/Atmosphere.cginc"

            struct Varying
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 world : TEXCOORD1;
                half3 normal : TEXCOORD2;
                half4 tangent : TEXCOORD3;
                half3 tint : TEXCOORD4;
                float2 fade : TEXCOORD5;
                SHADOW_COORDS(6)
            };

            Varying ForestVertex(PlantInput v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                Varying o;
                float3 anchor = unity_ObjectToWorld._m03_m13_m23;
                float3 world = mul(unity_ObjectToWorld, v.vertex).xyz;
                world += WindOffset(world, anchor, v.color.a);
                o.world = world;
                o.pos = UnityWorldToClipPos(world);
                o.normal = UnityObjectToWorldNormal(v.normal);
                o.tangent = half4(mul((float3x3)unity_ObjectToWorld, v.tangent.xyz),
                                  v.tangent.w * unity_WorldTransformParams.w);
                o.uv = v.uv;
                // Subtle shared colour across an individual crown, plus the baked per-branch occlusion.
                float seed = frac(dot(anchor.xz, float2(.1618, .7199)));
                half3 variation = lerp(half3(.83h,.94h,1.04h), half3(1.15h,1.05h,.91h), seed);
                o.tint = v.color.rgb * variation;
                o.fade = PlantFade(anchor, world);
                TRANSFER_SHADOW(o);
                return o;
            }

            half4 ForestFragment(Varying i) : SV_Target
            {
                half4 tex = tex2D(_MainTex, i.uv);
                clip(tex.a - _Cutoff);
                clip(PlantCoverage(i.pos.xy, i.fade));
                bool stone = abs(_Kind - 2.) < .5;
                bool bark = _Kind < .5 && i.uv.x < .5 && i.uv.y > .5;
                bool distant = _Kind > 2.5;
                half leaf = (stone || bark) ? 0.h : 1.h;
                half3 n = normalize(i.normal);
                if (stone || bark)
                {
                    half3 tangent = i.tangent.xyz - n * dot(i.tangent.xyz, n);
                    tangent *= rsqrt(max(1.e-5h, dot(tangent, tangent)));
                    half3 bitangent = cross(n,tangent) * i.tangent.w;
                    float2 detailUV = bark ? i.uv * 2. - float2(0.,1.) : i.uv;
                    half3 bump = tex2D(_Relief,detailUV).xyz * 2.h - 1.h;
                    n = normalize(n * max(bump.z,.32h) + (tangent * bump.x + bitangent * bump.y) * .78h);
                }

                float3 delta = _WorldSpaceCameraPos.xyz - i.world;
                float dist = length(delta);
                half3 eyeDir = delta / max(dist, .0001);
                if (!distant && dot(n, eyeDir) < 0.h) n = -n;
                half3 albedo = tex.rgb * i.tint;
                half canopy = mlCanopy(i.world);
                half3 lit;
                if (distant)
                {
                    lit = albedo * half3(.84h, .945h, .967h) * (.80h + .2h * canopy);
                }
                else
                {
                    half nl = dot(n, mlSun());
                    half through = saturate(-nl) * leaf;
                    half visibility = SHADOW_ATTENUATION(i);
                    half sky = saturate(.49h + .51h * n.y);
                    half3 ambient = lerp(half3(.226h,.234h,.274h), half3(.731h,.81h,.86h), sky)
                                    * (.61h + .39h * canopy);
                    half3 sun = (.17h + .73h * _MLWeather.w) * half3(1.h,.92h,.78h) * visibility;
                    half3 direct = sun * (saturate(nl) + .48h * through);
                    lit = albedo * (ambient + direct * .8h + mlHeadlight(i.world));
                    lit *= .82h + .18h * canopy;
                    // Wet rock catches the sky at glancing angles, with a rougher film on bark and foliage.
                    half fresnel = .024h + .24h * mlFresnel(abs(dot(n, eyeDir)));
                    half wet = (stone ? .88h : bark ? .40h : .16h) * _MLWeather.x;
                    lit += wet * fresnel * ambient * (.12h + .22h * sky);
                    if (stone) lit += .026h * mlSpec(n, eyeDir, lerp(.74h,.56h, wet)) * visibility;
                }
                return half4(mlAerial(lit, i.world, eyeDir, dist), 1.h);
            }
            ENDCG
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode"="ShadowCaster" }
            ZTest LEqual
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex CastVertex
            #pragma fragment CastFragment
            #pragma multi_compile_shadowcaster
            #pragma multi_compile_instancing

            struct ShadowVertex
            {
                V2F_SHADOW_CASTER;
                float2 uv : TEXCOORD1;
                float2 fade : TEXCOORD2;
            };

            ShadowVertex CastVertex(PlantInput v)
            {
                UNITY_SETUP_INSTANCE_ID(v);
                ShadowVertex o;
                float3 anchor = unity_ObjectToWorld._m03_m13_m23;
                float3 p = mul(unity_ObjectToWorld,v.vertex).xyz;
                float3 shift = WindOffset(p, anchor, v.color.a);
                v.vertex.xyz += mul((float3x3)unity_WorldToObject,shift);
                o.uv = v.uv;
                o.fade = PlantFade(anchor, p + shift);
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }

            float4 CastFragment(ShadowVertex i) : SV_Target
            {
                clip(tex2D(_MainTex,i.uv).a - _Cutoff);
                clip(PlantCoverage(i.pos.xy, i.fade));
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }
    FallBack Off
}
