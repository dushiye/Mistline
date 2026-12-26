Shader "Mistline/Watershed"
{
    Properties
    {
        _Kind ("Survey material",Float)=0
        _MLBase ("Base color", 2D) = "white" {}
        _MLNormal ("Raw normal", 2D) = "bump" {}
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull Off
            ZWrite On
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local ML_GROUND ML_ROAD ML_PROPS
            #pragma multi_compile_fwdbase nolightmap nodirlightmap nodynlightmap novertexlight
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "AutoLight.cginc"
            #include "Lighting.cginc"
            #define ML_MUL(a,b) mul(a,b)
            sampler2D _MLBase, _MLNormal, _MLSky, _MLNoise, _MLCanopy;
            float4 _MLWeather, _MLEye, _MLDriver, _MLHeading, _MLUp;
            float _Kind;
            #include "Atmosphere.cginc"
            #if defined(ML_ROAD)
                #define ML_RIVAL 1
                float4 _MLRival, _MLRivalHeading, _MLRivalUp;
                sampler2D _MLMirror, _MLPines, _MLMacro, _MLRough;
                float4x4 _MLMirrorVP;
                #include "Tarmac.cginc"
            #else
                sampler2D _MLStone, _MLStoneNormal, _MLSoil, _MLSoilNormal;
                #include "Highland.cginc"
            #endif
            struct Vertex {
                float4 vertex: POSITION;
                float3 normal: NORMAL;
                float4 color: COLOR;
                float2 uv: TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Vary {
                float4 pos: SV_POSITION;
                float3 positionWS: TEXCOORD0;
                float3 normal: TEXCOORD1;
                float4 color : TEXCOORD2;
                float2 uv : TEXCOORD3;
                SHADOW_COORDS(4)
            };
            Vary vert(Vertex v) {
                UNITY_SETUP_INSTANCE_ID(v);
                Vary o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.positionWS=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.normal=UnityObjectToWorldNormal(v.normal);
                o.color=v.color;
                o.uv=v.uv;
                TRANSFER_SHADOW(o);
                return o;
            }
            float4 frag(Vary i):SV_Target {
                float3 n=normalize(i.normal);
                float3 delta=_WorldSpaceCameraPos.xyz-i.positionWS;
                float d=length(delta);
                float3 view=delta/max(.0001,d);
                float shadow=.15+.85*SHADOW_ATTENUATION(i);
                float3 result=0;
                #if defined(ML_ROAD)
                    result=mlRoad(i.positionWS,n,i.uv,i.color,view,d,shadow);
                #elif defined(ML_GROUND)
                    if(_Kind>1.5)
                        result=mlReservoir(i.positionWS,view,d);
                    else
                        result=mlGround(i.positionWS,n,i.uv,i.color,view,d,shadow,_Kind);
                #else
                    if(dot(n,view)<0.)n=-n;
                    if(_Kind>12.5) {
                        float4 crown=tex2D(_MLBase,i.uv);
                        clip(crown.a-.249);
                        result=mlAerial(crown.rgb*i.color.rgb*.75,i.positionWS,view,d);
                    } else result=mlFixture(i.positionWS,n,i.uv,i.color,view,d,shadow,_Kind);
                #endif
                return float4(result,1.);
            }
            ENDCG
        }
        Pass
        {
            Tags { "LightMode"="ShadowCaster" }
            ZWrite On ZTest LEqual Cull Off
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex shadowVert
            #pragma fragment shadowFrag
            #pragma multi_compile_shadowcaster
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct ShadowInput {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct ShadowOutput {V2F_SHADOW_CASTER;};
            ShadowOutput shadowVert(ShadowInput v) {
                UNITY_SETUP_INSTANCE_ID(v);
                ShadowOutput o;
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }
            float4 shadowFrag(ShadowOutput i):SV_Target {SHADOW_CASTER_FRAGMENT(i)}
            ENDCG
        }
    }
}
