Shader "Mistline/CarGlass"
{
    Properties { _Wetness ("Wetness", Range(0,1)) = 1 }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent" "DisableBatching"="True" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #include "CarWet.cginc"
            #include "GlassRain.cginc"
            half _Cabin;
            struct Attributes { float4 vertex : POSITION; float3 normal : NORMAL; };
            struct Varyings
            {
                float4 pos : SV_POSITION;
                float3 world : TEXCOORD0;
                float3 localPos : TEXCOORD1;
                half3 normal : TEXCOORD2;
                float4 screen : TEXCOORD4;
                UNITY_FOG_COORDS(3)
            };
            Varyings vert(Attributes v)
            {
                Varyings o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.screen=ComputeScreenPos(o.pos);
                o.world = mul(unity_ObjectToWorld,v.vertex).xyz;
                o.localPos = v.vertex.xyz;
                o.normal = UnityObjectToWorldNormal(v.normal);
                UNITY_TRANSFER_FOG(o,o.pos);
                return o;
            }
            half4 frag(Varyings i) : SV_Target
            {
                half3 eye = AsterUnit(_WorldSpaceCameraPos.xyz-i.world);
                half3 n = AsterUnit(i.normal);
                n = dot(n,eye) < 0 ? -n : n;
                if(_Cabin>.5h)return glCanopy(i.localPos,i.screen.xy/i.screen.w,AsterFresnel(dot(n,eye)));
                n = AsterWetNormal(i.localPos,n,.79h);
                half f = AsterFresnel(dot(n,eye));
                half3 reflected = AsterReflections(n,eye,.049h);
                half3 tint = half3(.013,.027,.039);
                half4 result = half4(lerp(tint,reflected,.22h+.74h*f),.54h+.44h*f);
                UNITY_APPLY_FOG(i.fogCoord,result);
                return result;
            }
            ENDCG
        }
    }
    Fallback Off
}
