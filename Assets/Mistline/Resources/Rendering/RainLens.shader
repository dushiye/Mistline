Shader "Hidden/Mistline/RainLens"
{
    Properties { _MainTex ("Frame", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        CGINCLUDE
        #include "UnityCG.cginc"
        sampler2D _MainTex,_MLGlow;
        float4 _MainTex_TexelSize;
        UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
        float4 _MLFrameInfo,_MLMotion;
        float _MLStability;
        #define ML_STABILITY _MLStability
        float ML_DEPTH(float2 uv) {
            #if UNITY_UV_STARTS_AT_TOP
            if(_MainTex_TexelSize.y<0.)uv.y=1.-uv.y;
            #endif
            return LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture,saturate(uv)));
        }
        #include "ForestMist.cginc"
        #include "Optics.cginc"
        ENDCG
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment blur
            half4 blur(v2f_img i):SV_Target {return half4(optBloomPass(i.uv),1.);}
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment finish
            half4 finish(v2f_img i):SV_Target {return half4(optComposite(i.uv),1.);}
            ENDCG
        }
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment valley
            half4 valley(v2f_img i):SV_Target {return mistField(i.uv);}
            ENDCG
        }
    }
}
