Shader "Mistline/PaceCar"
{
    Properties
    {
        _Opacity ("Opacity",Float)=1
        _Brake ("Brake",Range(0,1))=0
        _Window ("Glass",Float)=0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" }
        Cull Back
        // Only shade the nearest panel. Blending every interior triangle
        // turns the translucent shell into a bright solid mass at a distance.
        Pass
        {
            ColorMask 0
            ZWrite On
            CGPROGRAM
            #pragma vertex depthPosition
            #pragma fragment depthOnly
            #include "UnityCG.cginc"
            float4 depthPosition(float4 p:POSITION):SV_POSITION { return UnityObjectToClipPos(p); }
            half4 depthOnly():SV_Target { return 0; }
            ENDCG
        }
        Pass
        {
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"
            struct Vertex { float4 vertex:POSITION; float3 normal:NORMAL; float4 color:COLOR; };
            struct Varyings { float4 pos:SV_POSITION; float3 normal:TEXCOORD0; float3 world:TEXCOORD1; half kind:TEXCOORD2; };
            Varyings vert(Vertex v)
            {
                Varyings o;
                o.pos=UnityObjectToClipPos(v.vertex);
                o.normal=UnityObjectToWorldNormal(v.normal);
                o.world=mul(unity_ObjectToWorld,v.vertex).xyz;
                o.kind=v.color.a*255;
                return o;
            }
            half _Opacity,_Brake,_Window;
            half4 frag(Varyings i):SV_Target
            {
                half3 eye=normalize(_WorldSpaceCameraPos-i.world);
                half3 n=normalize(i.normal);
                half edge=1.-saturate(dot(eye,n));
                edge*=edge;
                half coat=saturate(1.-abs(i.kind-1.))*(1.-_Window);
                half light=saturate(n.y*.54+.46);
                half sky=smoothstep(-.12,.18,reflect(-eye,n).y);
                half3 color=lerp(half3(.005,.071,.12),half3(.017,.475,.675),coat)*(.5+light);
                color+=half3(.04,.16,.19)*sky+half3(.24,1.02,1.20)*edge;
                half alpha=.30+.09*coat+.36*edge;
                // The same tagged lamp geometry and brake input as the player.
                if(i.kind>1.5 && i.kind<3.5 && _Window<.5)
                {
                    color=lerp(half3(.21,1.56,1.82),half3(2.7,.09,.027),saturate(_Brake*2.2));
                    alpha=.88;
                }
                return half4(color,alpha*_Opacity);
            }
            ENDCG
        }
    }
}
