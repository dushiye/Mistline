using UnityEngine;
using System;

namespace Mistline
{
    public sealed partial class Mountain
    {
        Vector3 OnSlope(float x,float z)=>new Vector3(x,Height(x,z),z);
        // Summer pasture camps. Peg the outside skirt into the sampled ground.
        void Ranches()
        {
            var cloth=new Loom();
            var rng=new System.Random(848);
            foreach(int s in new[]{75,425,1052,1981,7740,8548,9130,9670,9940})
            {
                var q=steppe.At(s);
                int side=s%3==0?1:-1;
                var v=q.Offset(side*23);
                for(int i=-1;i<=1;i++)
                {
                    Vector3 r=v+q.forward*i*14f+q.right*(i==0?14*side:0);
                    Vector3 p=OnSlope(r.x,r.z);
                    steppe.Nearest(p,out float offset);
                    if(Mathf.Abs(offset)<10)continue;
                    Ger(cloth,p,Mathf.Atan2(q.pos.x-p.x,q.pos.z-p.z),i==0?3.96f:3.12f,i);
                }
                for(int i=0;i<22;i++)
                {
                    float t=40+(float)rng.NextDouble()*39;
                    var r=q.Offset(side*(17+(float)rng.NextDouble()*28))+q.forward*t;
                    Vector3 p=OnSlope(r.x,r.z);
                    steppe.Nearest(p,out float offset);
                    if(Mathf.Abs(offset)<9||Normal(p.x,p.z).y<.94f)continue;
                    Ewe(cloth,p,(float)rng.NextDouble()*6.28f,i%5);
                }
                Submit(cloth,"Fixtures",RailLayer,1055,"Summer camp • felt and larch");
            }
            // Long pennant lines over the protected approaches to the saddle.
            foreach(float start in new[]{-31,228,2600,7455,9860,9990})
            {
                foreach(int side in Hands)
                {
                    Vector3 prev=Vector3.zero;
                    for(int i=0;i<=24;i++)
                    {
                        var q=steppe.At(start+1.66f*i);
                        var a=q.Offset(side*(q.halfWidth+3.1f));
                        var p=OnSlope(a.x,a.z);
                        float t=(i%8)*.125f;
                        var high=p+Vector3.up*(3.7f-2.34f*t*(1-t));
                        if(i%8==0)cloth.Beam(p-Vector3.up*.18f,high,.086f,Post);
                        if(i!=0)
                        {
                            cloth.Beam(prev,high,.017f,Cable);
                            var a1=Vector3.Lerp(prev,high,.34f);var b1=Vector3.Lerp(prev,high,.76f);
                            var c1=(a1+b1)*.5f-Vector3.up*.64f+q.right*.22f;
                            cloth.Panel(a1,b1,c1,c1,i%3==0?Canvas:i%3==1?Ochre:Red,1);
                        }
                        prev=high;
                    }
                }
                Submit(cloth,"Fixtures",RailLayer,459,"Wind markers");
            }
        }
        static Vector3 Across(float a)=>new Vector3(Mathf.Sin(a),0,Mathf.Cos(a));
        static void Ger(Loom b,Vector3 p,float bearing,float radius,int index)
        {
            const int count=32;
            var u=Vector3.up;
            var dir=Across(bearing);var right=Vector3.Cross(u,dir);
            Color cloth=index==0?Canvas:new Color(.739f,.695f,.583f);
            Color ribbon=index==1?new Color(.041f,.134f,.198f):new Color(.377f,.047f,.018f);
            float roof=1.87f+radius*.275f;
            for(int i=0;i<count;i++)
            {
                float inc=Mathf.PI*2/count;
                Vector3 v0=Across(bearing+i*inc),v1=Across(bearing+(i+1)*inc);
                Vector3 a=p+radius*v0,z=p+radius*v1;
                b.Panel(a-u*1.5f,a+1.88f*u,z+1.88f*u,z-u*1.5f,cloth);
                var top0=p+u*roof+v0*.74f;var top1=p+u*roof+v1*.74f;
                b.Panel(a+1.86f*u,top0,top1,z+1.86f*u,cloth);
                b.Panel(top0,top0+.2f*u,top1+.2f*u,top1,ribbon);
                b.Panel(p+(roof+.206f)*u,top0+.205f*u,top1+.205f*u,p+(roof+.206f)*u,Coal);
                foreach(float y in new[]{.27f,1.40f,1.75f})
                {
                    var ha=a+u*y+v0*.027f;var hz=z+u*y+v1*.027f;
                    float h=y>1.6f?.126f:.061f;
                    b.Panel(ha,ha+h*u,hz+h*u,hz,ribbon);
                }
                if(i%4==1)
                {
                    b.Beam(a+u*1.865f,top0,.047f,Post);
                    b.Beam(a+u*1.85f,a+v0*.91f-.42f*u,.03f,Cable);
                }
            }
            var door=p+dir*(radius+.052f);
            b.Panel(door-right*.63f-u*.49f,door-right*.63f+u*1.67f,door+right*.63f+u*1.67f,door+right*.63f-u*.49f,Post);
            foreach(int side in Hands)b.Beam(door+side*right*.614f-u*.3f,door+side*right*.614f+u*1.70f,.088f,ribbon);
            b.Beam(door+u*1.68f-right*.71f,door+u*1.68f+right*.71f,.11f,ribbon);
            if(index==0)b.Beam(p+u*roof-right*.45f,p+u*(roof+1.36f)-right*.45f,.16f,Coal);
        }
        static void Ewe(Loom b,Vector3 p,float bearing,int shade)
        {
            var u=Vector3.up;var f=Across(bearing);var r=Vector3.Cross(u,f);
            var fleece=shade==1?new Color(.12f,.065f,.04f):new Color(.753f,.688f,.556f);
            for(int i=0;i<10;i++)
            {
                float a=i*.62831853f;
                var t=r*(.24f*Mathf.Sin(a))+u*(.277f*Mathf.Cos(a));
                var s=r*(.24f*Mathf.Sin(a+.62831853f))+u*(.277f*Mathf.Cos(a+.62831853f));
                var mid=p+u*.611f;
                b.Panel(mid-f*.41f+t*.76f,mid+t,mid+s,mid-f*.41f+s*.76f,fleece);
                b.Panel(mid+t,mid+f*.39f+t*.7f,mid+f*.39f+s*.7f,mid+s,fleece);
                b.Panel(mid+f*.39f+t*.7f,mid+f*.52f,mid+f*.52f,mid+f*.39f+s*.7f,fleece);
                b.Panel(mid-f*.41f+t*.76f,mid-f*.5f,mid-f*.5f,mid-f*.41f+s*.76f,fleece);
            }
            foreach(int side in Hands)foreach(int foot in Hands)
            {
                var leg=p+side*r*.13f+foot*f*.31f;
                b.Beam(leg-u*.1f,leg+u*.48f,.074f,Post);
            }
            var head=p+f*.62f+u*(shade==0?.84f:.26f);
            b.Beam(p+f*.32f+u*.58f,head,.213f,fleece);
            b.Beam(head+.07f*u,head+.19f*f-u*.17f,.162f,Post);
        }
    }
}
