Shader "Mistline/PaceCar"
{
    Properties { _Opacity ("Opacity",Float)=1 }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Blend SrcAlpha OneMinusSrcAlpha
        Cull Back ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct O { float4 pos:SV_POSITION; float3 normal:TEXCOORD0; float3 world:TEXCOORD1;};
            O vert(appdata_base v) {
                O o; o.pos=UnityObjectToClipPos(v.vertex);
                o.normal=UnityObjectToWorldNormal(v.normal);
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;return o;
            }
            float _Opacity;
            half4 frag(O i):SV_Target {
                float3 eye=normalize(_WorldSpaceCameraPos-i.world);
                float rim=1.-saturate(dot(eye,normalize(i.normal)));
                return half4(.054,.529,.655,_Opacity*(.033+.313*rim*rim));
            }
            ENDCG
        }
    }
}
