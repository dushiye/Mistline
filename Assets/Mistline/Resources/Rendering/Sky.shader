Shader "Mistline/RainSky"
{
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" }
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MLSky, _MLNoise, _MLCanopy;
            float4 _MLWeather, _MLEye, _MLDriver, _MLHeading, _MLUp;
            #include "Atmosphere.cginc"
            struct Vary {float4 pos:SV_POSITION;float3 ray:TEXCOORD0;};
            Vary vert(float4 vertex:POSITION) {
                Vary o;
                o.pos=UnityObjectToClipPos(vertex);
                o.ray=vertex.xyz;
                return o;
            }
            half4 frag(Vary i):SV_Target {
                return half4(mlSky(normalize(i.ray)),1.);
            }
            ENDCG
        }
    }
}
