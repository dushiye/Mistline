Shader "Mistline/TyreWake"
{
    Properties { _Mist ("Cloud texture", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent+20" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask RGB
        Cull Off ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            sampler2D _Mist;
            struct V {float4 pos:SV_POSITION;float2 uv:TEXCOORD0;float4 screen:TEXCOORD1;float4 tint:COLOR;};
            V vert(appdata_full v) {
                V o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.uv=v.texcoord.xy;
                o.tint=v.color;
                o.screen=ComputeScreenPos(o.pos);
                COMPUTE_EYEDEPTH(o.screen.z);
                return o;
            }
            half4 frag(V i):SV_Target {
                float2 d=i.uv*2.-1.;
                float soft=max(0.,1.-dot(d,d));
                half mist=tex2D(_Mist,i.uv*.79).g;
                float surfaceZ=LinearEyeDepth(SAMPLE_DEPTH_TEXTURE_PROJ(_CameraDepthTexture,UNITY_PROJ_COORD(i.screen)));
                float visibility=saturate((surfaceZ-i.screen.z)*3.2)*saturate((i.screen.z-.36)*1.42);
                return half4(i.tint.rgb,soft*soft*(.42+mist)*i.tint.a*visibility);
            }
            ENDCG
        }
    }
}
