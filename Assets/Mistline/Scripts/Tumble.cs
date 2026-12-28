using System;
using UnityEngine;
using static System.Math;
using V3=UnityEngine.Vector3;

namespace Mistline
{
    public sealed partial class Drive
    {
        // A chassis in free motion uses world-space linear and angular momentum.
        // The road coordinate remains at the departure point until rescue.
        sealed class BodyFlight
        {
            public V3 centre,velocity,angularMomentum,right,up,front;
            public double time, sinceImpact;
            public V3 Axis(V3 p)=>right*p.x+up*p.y+front*p.z;
            public readonly V3[] hull;
            public readonly float height;
            readonly float pitch=.61f,yaw=.53f,roll=2.27f,drag=.00053f;
            public BodyFlight(VehicleSpec spec)
            {
                height=CentreHeight;
                hull=Hull;
                if(spec==VehicleSpec.Aster)return;
                // Resize the contact hull once on release. Preserve the original
                // car's ground plane and use the actual wheel stations and roof.
                height+=(float)(spec.CentreHeight-VehicleSpec.Aster.CentreHeight);
                hull=new V3[Hull.Length];
                double w=spec.HalfWidth,l=spec.HalfLength,h=spec.Roof*.5;
                double refW=VehicleSpec.Aster.HalfWidth,refL=VehicleSpec.Aster.HalfLength,refH=VehicleSpec.Aster.Roof*.5;
                for(int i=0;i<hull.Length;i++)
                {
                    var p=Hull[i];
                    p.x*=(float)(w/refW);
                    p.z=i<2?(float)spec.Front:i<4?-(float)spec.Rear:p.z*(float)(l/refL);
                    float y=p.y+CentreHeight;
                    if(i>=12)y+=(float)((h-refH)*(i<14?.3:2));
                    else if(i>=4)y+=height-CentreHeight;
                    p.y=y-height;
                    hull[i]=p;
                }
                // Scale the measured inverse inertias by the corresponding
                // squared spans. Mass cancels in the per-kilogram impulse solver.
                pitch*=(float)((refH*refH+refL*refL)/(h*h+l*l));
                yaw*=(float)((refW*refW+refL*refL)/(w*w+l*l));
                roll*=(float)((refW*refW+refH*refH)/(w*w+h*h));
                drag*=(float)Math.Sqrt(spec.AirDrag/VehicleSpec.Aster.AirDrag);
            }
            public V3 Spin(V3 l)=>right*(V3.Dot(right,l)*pitch)+up*(V3.Dot(up,l)*yaw)+front*(V3.Dot(front,l)*roll);
            public void Advance(float step)
            {
                velocity.y-=9.81f*step;
                velocity*=1-drag*step*velocity.magnitude;
                centre+=velocity*step;
                angularMomentum*=1-.026f*step;
                V3 angle=Spin(angularMomentum)*step;
                front=(front+V3.Cross(angle,front)).normalized;
                up+=V3.Cross(angle,up);
                right=V3.Cross(up,front).normalized;
                up=V3.Cross(front,right);
            }
            float Effective(V3 arm,V3 normal)
            {
                var twist=V3.Cross(arm,normal);
                return 1f/(1f+V3.Dot(twist,Spin(twist)));
            }
            public float Strike(V3 arm,V3 normal,float depth,float friction)
            {
                var v=velocity+V3.Cross(Spin(angularMomentum),arm);
                float entering=-V3.Dot(v,normal);
                if(entering<0 && depth<.004f)return 0;
                float restitution=entering>2.4f?.235f:0;
                float amount=Max(0,entering*(1+restitution)+Min(2.4f,depth*15))*Effective(arm,normal);
                V3 impulse=normal*amount;
                velocity+=impulse;
                angularMomentum+=V3.Cross(arm,impulse);
                v=velocity+V3.Cross(Spin(angularMomentum),arm);
                V3 sliding=v-normal*V3.Dot(v,normal);
                float speed=sliding.magnitude;
                if(speed>.0001f)
                {
                    var tangent=sliding*(1f/speed);
                    var brake=tangent*(-Min(speed*Effective(arm,tangent),amount*friction));
                    velocity+=brake;
                    angularMomentum+=V3.Cross(arm,brake);
                }
                centre+=normal*Min(.034f,.30f*depth);
                return entering;
            }
        }
        // Tyre patches, lower sills and front/rear bodywork, roof and both roof rails.
        // Patches are expressed relative to the centre of mass, not the wheel origin.
        const float CentreHeight=.566f;
        static readonly V3[] Hull={
            new V3(-.86f,-.566f,1.284f),new V3(.86f,-.566f,1.284f),
            new V3(.86f,-.566f,-1.599f),new V3(-.86f,-.566f,-1.599f),
            new V3(-.96f,-.408f,2.07f),new V3(.96f,-.408f,2.07f),
            new V3(.96f,-.395f,-2.13f),new V3(-.96f,-.395f,-2.13f),
            new V3(-1.00f,.167f,1.7f),new V3(1.00f,.167f,1.7f),
            new V3(1.00f,.344f,-1.98f),new V3(-1.00f,.344f,-1.98f),
            new V3(-.71f,.71f,.35f),new V3(.71f,.71f,.35f),
            new V3(.71f,.734f,-1.09f),new V3(-.71f,.734f,-1.09f)
        };
        BodyFlight tumble;
        internal bool FallOver { get; private set; }
        public bool Falling=>tumble!=null;
        public float FallTime=>Falling?(float)tumble.time:0f;
        public int RockImpacts {get;private set;}
        public V3 RockPoint {get;private set;}
        public V3 RockNormal {get;private set;}
        internal V3 FallFront=>Falling?tumble.front:default;
        internal V3 FallUp=>Falling?tumble.up:default;
        void LeaveRoad()
        {
            FallOver=false;
            Pose();
            RockImpacts=0;
            float c=(float)Cos(yaw),s=(float)Sin(yaw);
            V3 heading=Road.forward*c+Road.right*s;
            V3 side=Road.right*c-Road.forward*s;
            V3 front=(heading+Road.up*(float)pitch).normalized;
            V3 right=V3.Cross(Road.up-side*(float)roll,front).normalized;
            V3 up=V3.Cross(front,right);
            // The inboard tyres are still loaded between the outer wheel's release
            // and the centre reaching the lip. Estimate the accrued tipping impulse.
            double outward=Max(0,u*s+v*c);
            float duration=(float)Min(.25,(.65*Abs(c)+1.1*Abs(s))/Max(.1,outward));
            V3 tippingAxis=V3.Cross(up,Road.right);
            // The last loaded corner releases as it clears the broken gravel shelf.
            // Resolve the suspension impulse about the actual unloaded side and axle.
            float release=(float)(Sat(outward/5)*(.44+.45*Sat(outward/21)));
            V3 momentum=tippingAxis*(duration*4.86f+release)
                        -front*(release*.43f*Abs(s))+up*(float)(1.89*rate);
            tumble=new BodyFlight(Spec){velocity=Velocity,
                angularMomentum=momentum,front=front,right=right,up=up,sinceImpact=1};
            tumble.centre=Position+up*tumble.height;
            OffRoad=true;WrongWay=false;AppliedThrottle=0;
        }

        void PublishFall()
        {
            Position=tumble.centre-tumble.up*tumble.height;
            Velocity=tumble.velocity;
            Rotation=Quaternion.LookRotation(tumble.front,tumble.up);
        }
        void AdvanceFall()
        {
            if (FallOver) return;
            var b=tumble;
            clock+=H;
            b.time+=H;b.sinceImpact+=H;
            impact01*=Exp(-H*5.2);
            slip01=brake01=0;
            WrongWay=false;
            rpm+=(1080-rpm)*(1-Exp(-H*2.2));
            delta*=Exp(-H*3.7);
            u*=Exp(-H*.74);
            float friction=(float)(.56-.17*weather);
            var sample=stage.TerrainHeight;
            float hardest=0;
            // Small independent contact steps keep wheels from tunnelling through narrow rock ledges.
            for(int sub=0;sub<2;sub++)
            {
                b.Advance((float)H*.5f);
                if(sample==null)continue;
                for(int j=0;j<b.hull.Length;j++)
                {
                    var arm=b.Axis(b.hull[sub==0?j:b.hull.Length-1-j]);
                    var p=b.centre+arm;
                    float penetration=sample(p.x,p.z)-p.y;
                    if(penetration<=0)continue;
                    const float r=.17f;
                    var normal=new V3(sample(p.x-r,p.z)-sample(p.x+r,p.z),r+r,
                        sample(p.x,p.z-r)-sample(p.x,p.z+r)).normalized;
                    float strike=b.Strike(arm,normal,penetration*normal.y,friction);
                    if(strike>hardest){hardest=strike;RockPoint=p;RockNormal=normal;}
                }
            }
            if(hardest>2.3 && b.sinceImpact>.16)
            {
                b.sinceImpact=0;RockImpacts++;impact01=Sat(hardest*.092);
            }
            PublishFall();
            if(b.time>=4.35 || b.centre.y<Road.pos.y-87 || (b.centre-Road.pos).magnitude>133 ||
               b.time>2.7 && b.velocity.magnitude<1.25f)
            {
                if (CliffEliminates) FallOver=true;
                else Recover();
            }
        }
    }
}
