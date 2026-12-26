Shader "Hidden/Mistline/TemporalResolve"
{
    Properties { _MainTex ("Current linear frame",2D)="black" {} }
    SubShader
    {
        Cull Off ZWrite Off ZTest Always
        Pass
        {
            CGPROGRAM
            #pragma target 3.5
            #pragma vertex vert_img
            #pragma fragment resolve
            #include "UnityCG.cginc"
            sampler2D _MainTex,_Previous;
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float4 _MainTex_TexelSize;
            float4 _Temporal, _Origin;
            float4x4 _Rays, _OldProjection, _PreviousBody;
            float4 _MLDriver,_MLHeading,_MLUp;
            float4 _MLRival,_MLRivalHeading,_MLRivalUp;
            float4x4 _MLPrevRival;
            float3 tap(float2 p)
            {
                return min(96.,max(0.,tex2D(_MainTex,saturate(p)).rgb));
            }
            float4 resolve(v2f_img i):SV_Target
            {
                float2 uv=i.uv;
                float2 depthUV=uv;
                #if UNITY_UV_STARTS_AT_TOP
                    if(_MainTex_TexelSize.y<0.)depthUV.y=1.-depthUV.y;
                #endif
                float z=LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture,depthUV));
                float3 c=tap(uv);
                if(_Temporal.x<.0001)return float4(c,z);
                // Repeated photographic samples share one frozen pose. In
                // particular the body and its wheels have no inter-frame motion.
                if(_Temporal.y>.5)return float4(lerp(c,tex2D(_Previous,uv).rgb,_Temporal.x),z);
                float3 ray=mul(_Rays,float4(uv*2.-1.,1.,0.)).xyz;
                float3 p=_Origin.xyz+ray*z;
                // Use the coachwork's motion inside the body volume. Ignore motion
                // of individual wheel spokes to avoid bringing a road pixel onto a rim.
                float3 local=p-_MLDriver.xyz;
                float3 q=float3(dot(local,cross(_MLUp.xyz,_MLHeading.xyz)),dot(local,_MLUp.xyz),dot(local,_MLHeading.xyz));
                float body=(abs(q.x)<1.11&&q.y>.044&&q.y<1.42&&abs(q.z)<2.4)?1.:0.;
                p=lerp(p,mul(_PreviousBody,float4(q,1.)).xyz,body);
                if(_MLRivalUp.w>.5 && body<.5) {
                    float3 b=p-_MLRival.xyz;
                    float3 r=float3(dot(b,cross(_MLRivalUp.xyz,_MLRivalHeading.xyz)),dot(b,_MLRivalUp.xyz),dot(b,_MLRivalHeading.xyz));
                    if(abs(r.x)<1.11&&r.y>.044&&r.y<1.42&&abs(r.z)<2.4)p=mul(_MLPrevRival,float4(r,1.)).xyz;
                }
                float4 prev=mul(_OldProjection,float4(p,1.));
                float2 oldUV=.5+.5*(prev.xy/max(.001,prev.w));
                float4 old=tex2D(_Previous,saturate(oldUV));
                float2 delta=abs(_MainTex_TexelSize.xy);
                float2 x=float2(delta.x,0.),y=float2(0.,delta.y);
                float3 a=tap(uv+x),b=tap(uv-x),e=tap(uv+y),f=tap(uv-y);
                float3 lo=min(c,min(min(a,b),min(e,f))),hi=max(c,max(max(a,b),max(e,f)));
                float3 range=max((hi-lo)*.5,float3(.00083,.00083,.00083));
                float3 centre=.5*(lo+hi);
                float3 offset=old.rgb-centre;
                float3 distanceToBox=abs(offset)/(range+.0004);
                float excursion=max(max(distanceToBox.x,distanceToBox.y),distanceToBox.z);
                float3 limited=centre+offset/max(1.,excursion);
                float2 drift=(oldUV-uv)/delta;
                float motion=saturate(length(drift)*.054);
                float mismatch=abs(old.a-prev.w)/(.057*z+.122);
                float weight=_Temporal.x*(1.-.29*motion)*(1.-.84*smoothstep(.29,1.5,mismatch));
                float contact=smoothstep(0.,.006,min(min(oldUV.x,oldUV.y),min(1.-oldUV.x,1.-oldUV.y)));
                weight*=contact*step(.001,prev.w);
                float3 mixed=lerp(c,limited,weight);
                return float4(mixed,z);
            }
            ENDCG
        }
    }
}
