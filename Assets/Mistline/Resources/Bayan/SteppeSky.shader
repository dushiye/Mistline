Shader "Mistline/SteppeSky"
{
    SubShader
    {
        Tags {"Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox"}
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            #include "Tianshan.cginc"
            struct V {float4 pos:SV_POSITION;float3 ray:TEXCOORD0;};
            V vert(float4 v:POSITION){V o; o.pos=UnityObjectToClipPos(v);o.ray=v.xyz;return o;}
            float4 frag(V i):SV_Target{return float4(bpSky(normalize(i.ray)),1.);}
            ENDCG
        }
    }
}
