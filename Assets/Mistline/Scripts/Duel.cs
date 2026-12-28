// Head-to-head hillclimb. Both drivers share the original Drive.Tick tyre model.
// This optional file adds the two-car scheduler, traffic decisions and contact solver.
using System;
using static System.Math;
using UnityEngine;

namespace Mistline
{
    public sealed class Duel
    {
        readonly Drive player;
        readonly Drive.RacePilot left = new Drive.RacePilot();
        readonly Drive.RacePilot right = new Drive.RacePilot();
        double budget, contactDelay;
        int playerResets,rivalResets;
        bool wasDemo, ready;

        public Drive Rival { get; }
        public int Contacts { get; private set; }
        public float RaceTime => (float)player.RaceClock;
        public bool PlayerWon => player.Finished && (!Rival.Finished || player.RaceClock <= Rival.RaceClock);

        public Duel(Stage stage, Drive player)
        {
            if (stage==null) throw new ArgumentNullException(nameof(stage));
            this.player = player ?? throw new ArgumentNullException(nameof(player));
            if (!player.SameStage(stage)) throw new ArgumentException("The two cars need the same survey.",nameof(player));
            Rival = new Drive(stage);
        }

        /// <summary>Level 0, 1 or 2. Place the two cars on the same starting beam.</summary>
        public void Reset(int level, float wetness)
        {
            level = Max(0,Min(2,level));
            wetness = Clamp01(wetness);
            player.Grid(1.48,wetness);
            Rival.Grid(-1.48,wetness);
            right.Reset(level,1,player.Lateral);
            left.Reset(level,-1,Rival.Lateral);
            budget = contactDelay = 0;
            Contacts = playerResets = rivalResets = 0;
            wasDemo = false;
            ready = true;
        }

        static float Clamp01(float value) => float.IsNaN(value) ? 0f : Max(0f,Min(1f,value));

        void CheckRecovery()
        {
            if(Rival.Resets!=rivalResets)
            {
                Rival.ClearReset(player); left.Rejoin(Rival.Lateral); rivalResets=Rival.Resets;
            }
            if (player.Resets==playerResets) return;
            // Recovery is an explicit player action. Keep the other car moving
            // and put a reset car safely behind it if their footprints coincide.
            player.ClearReset(Rival);
            right.Rejoin(player.Lateral);
            playerResets = player.Resets;
        }

        public void Step(float dt, float throttle, float brake, float steer, bool handbrake,
                         float wetness, bool playerDemo)
        {
            if (!ready || player.Finished || !(dt>0) || float.IsInfinity(dt)) return;
            wetness = Clamp01(wetness);
            var manual = new Drive.Pedals(Clamp01(throttle),Clamp01(brake),
                float.IsNaN(steer)?0:Max(-1f,Min(1f,steer)),handbrake);
            if (playerDemo && !wasDemo) right.Rejoin(player.Lateral);
            wasDemo = playerDemo;
            CheckRecovery();
            budget += Min(.25f,dt);
            while (budget+1e-10 >= Drive.RaceTick && !player.Finished)
            {
                budget -= Drive.RaceTick;
                // Read both commands against the same state before moving either car.
                var a = playerDemo ? right.Decide(player,Rival,wetness) : manual;
                var b = Rival.Finished ? default : left.Decide(Rival,player,wetness);
                player.RaceStep(a,wetness,player.KeyboardSteering && !playerDemo);
                if (!Rival.Finished) Rival.RaceStep(b,wetness);
                CheckRecovery();
                if (contactDelay>0) contactDelay -= Drive.RaceTick;
                if (!player.Finished && !Rival.Finished && Drive.Resolve(player,Rival,wetness))
                {
                    if (contactDelay<=0) Contacts++;
                    contactDelay=.32;
                }
            }
            player.Publish();
            Rival.Publish();
        }
    }

    public sealed partial class Drive
    {
        double pairMotion;
        internal const double RaceTick = H;
        internal double RaceClock => clock;
        internal bool SameStage(Stage value) => ReferenceEquals(stage,value);

        internal void Grid(double side, float wetness, double start = 0, bool knockout = false)
        {
            // Keep the UI's handle, but never open or append to the timed-run book.
            var book = Book;
            Restart(null);
            Book = book;
            demoUsed = true;
            Ranked = false;
            pairMotion = 0;
            CliffEliminates = knockout;
            station = start;
            Road = stage.At((float)station);
            lateral = side;
            weather = wetness;
            Pose();
        }

        internal void ClearReset(Drive other)
        {
            pairMotion=0;
            if (other.Finished || other.Falling || Abs(station-other.station)>6.4) return;
            if (Overlaps(this,other,out _,out _,out _,out _))
                Place(Max(stage.FirstStation+5.5,Min(station,other.station-6.3)));
        }

        internal void Publish() => Pose();
        internal void RaceStep(Pedals p,float wetness,bool keyboard=false)
        {
            bool dynamic=pairMotion>0;
            if (!dynamic && Abs(u)<4.5 && Abs(lateral)>1.5)
            {
                double reach=Reach(Cos(yaw),Sin(yaw));
                dynamic=Abs(lateral)+reach>Road.halfWidth+Guard-.06;
            }
            Tick(Sat(p.gas),Sat(p.brake),Clip(p.steer,-1,1),p.handbrake,wetness,false,dynamic,keyboard);
            pairMotion=Max(0,pairMotion-H);
        }

        internal readonly struct Pedals
        {
            internal readonly double gas, brake, steer;
            internal readonly bool handbrake;
            internal Pedals(double g,double b,double s,bool h=false)
            {
                gas=g; brake=b; steer=s; handbrake=h;
            }
        }

        /// <summary>All pace differences act through steering, accelerator and brake.</summary>
        internal sealed partial class RacePilot
        {
            int level, preferredSide, side;
            double lane, stuck, backing, gearHold;
            bool boxed;

            internal void Reset(int difficulty,int preference,double startLane)
            {
                level=difficulty;
                preferredSide=preference;
                Rejoin(startLane);
            }

            internal void Rejoin(double current)
            {
                side=Abs(current)>.35 ? Sign(current) : preferredSide;
                lane=current;
                stuck=backing=gearHold=0;
                boxed=false;
            }

            static double Smooth(double x)
            {
                x=Sat(x);
                return x*x*(3-2*x);
            }

            // Keep a side through the whole pass. Move to the roomier lane
            // before reaching a slower car. Never swap sides while alongside.
            double Line(Drive me,Drive other,double speed,out double trafficLimit)
            {
                trafficLimit=60;
                double gap=other.station-me.station;
                double apex=Clip(me.Road.curvature*10,-.38,.38);
                if (other.Falling || other.Finished || gap < -38 || gap > 106) return apex;
                double sn=Sin(other.yaw),cs=Cos(other.yaw);
                double along=other.u*cs-other.v*sn;
                double across=other.u*sn+other.v*cs;
                double closing=Max(0,speed-along);
                double warning=Min(98,32+2.5*closing);
                double presence=Smooth((warning-gap)/(16+1.2*closing))*Smooth((gap+36)/23);
                if (presence<.001) return apex;
                double projected=other.lateral+Clip(across*.5,-1.05,1.05);
                double relative=me.lateral-other.lateral;
                if (Abs(gap)<6.4 && Abs(relative)>.38) side=Sign(relative);
                else if (gap>7.5 && Abs(projected)>.48) side=-Sign(projected);
                else if (gap < -8 && Abs(me.lateral)>.48) side=Sign(me.lateral);
                double otherWidth=Abs(sn)*other.Spec.HalfLength+Abs(cs)*other.Spec.HalfWidth;
                double safe=Min(me.Road.halfWidth-(otherWidth>1.8?.66:1.01),3.55);
                double goal=side*Clip(side*projected+otherWidth+1.60,1.43,safe);
                if (gap>3.7 && gap<warning)
                {
                    // Brake while the passing lane is occupied. At walking speed
                    // leave enough torque to steer around a stopped car.
                    double width=Abs(Sin(me.yaw))*me.Spec.HalfLength+Abs(Cos(me.yaw))*me.Spec.HalfWidth;
                    double space=side*(me.lateral-projected)-otherWidth-width;
                    double free=Smooth((space-.04)/.42);
                    double braking=Max(0,gap-6.5);
                    double cap=Sqrt(Max(0,along)*Max(0,along)+8.2*braking);
                    trafficLimit=Mix(Max(2.8,cap),60,free);
                }
                return Mix(apex,goal,presence);
            }

            internal Pedals Decide(Drive me,Drive other,double wetness)
            {
                double speed=Max(me.u,0);
                double target=Line(me,other,speed,out double limit);
                double gap=other.station-me.station;
                double obstacle=other.Finished||other.Falling?0:Smooth((12-Abs(other.u))/8)*Smooth((36-Abs(gap))/16);
                bool nearby=!other.Finished && !other.Falling && gap> -4 && gap<6.6;
                double pace=level==0?.760:level==1?.880:.986;
                double sector=.026*Sin(me.station*.0074+.63)+.009*Sin(me.station*.0197);
                pace*=1+preferredSide*sector;
                return Control(me,wetness,target,limit,obstacle,gap,nearby,pace,level==0?.72:level==1?.87:1);
            }

            // Two-car and field racing share steering, transmission and braking physics.
            Pedals Control(Drive me,double wetness,double target,double limit,double obstacle,
                double gap,bool nearby,double pace,double maxGas,double braking=7.35,bool racing=false)
            {
                double speed=Max(me.u,0);
                // Only the advanced field takes these tighter gaps. Ease the lane
                // transition at speed and damp yaw after side contact or a slide.
                double slew=racing?Mix(3.7,1.27,Smooth((speed-5)/13)):4.1;
                lane+=Clip((target-lane)*3.8,-slew,slew)*H;
                double look=(racing?6.25+speed*.46:6.5+speed*.38)*(1-.39*obstacle);
                var ahead=me.stage.At((float)(me.station+1.6+speed*.12));
                double k=ahead.curvature/Max(.72,1-ahead.curvature*lane);
                double beta=Atan2(me.v,Max(3,speed));
                if(racing)beta=Clip(beta,-.047,.047);
                double needed=k-2.35*(me.yaw+beta)/look-2*(me.lateral-lane)/(look*look);
                needed+=(racing?.58:.20)*(k-me.rate/Max(speed,3));
                double steerLock=me.Spec.LockAt(Abs(me.u));
                double steer=Clip(Atan(me.Spec.Wheelbase*needed)*(1+speed*speed*.00052)/steerLock,-1,1);

                // A shunt can leave a car pointing at the wall. Back away using
                // the actual transmission, then drive out at full steering lock.
                gearHold=Max(0,gearHold-H);
                bool pinned=Abs(me.u)<1.65 && (Abs(me.yaw)>.65 || Abs(me.lateral)>2.45 || nearby);
                stuck=pinned?stuck+H:0;
                if (backing<=0 && gearHold<=0 && stuck>.8)
                {
                    boxed=nearby&&Abs(me.yaw)<.85;
                    backing=boxed?3.32:1.88;
                    stuck=0;
                }
                // With the gearbox in reverse, a positive wheel angle rotates
                // the car to the left. Back toward the open lane, including
                // the braking distance before first gear engages again.
                double reverseAim=Clip((me.lateral-lane)*.30,-.55,.55);
                double reverseSteer=2.15*(me.yaw-reverseAim)+me.Road.curvature*5;
                if (backing>0)
                {
                    backing-=H;
                    if (me.reverse && (boxed?gap>13.4 || me.u< -7.65 :
                        Abs(me.yaw)<.52 || me.u< -3.75 || (me.lateral*Sin(me.yaw)<-1.27 && me.u < -.75))) backing=0;
                    if (backing>0) return new Pedals(0,1,boxed?reverseSteer:Sign(me.yaw));
                    gearHold=1.15;
                }
                if (me.reverse || me.u<-.3) return new Pedals(.88,0,reverseSteer);
                if (Abs(me.yaw)>1.03)
                    return new Pedals(speed<4?.60:0,speed>5?.86:0,-Sign(me.yaw));

                double mu=me.stage.IsBayan?me.stage.Grip((float)wetness):1.15-.36*wetness;
                mu*=me.Spec.Tyres(wetness,me.stage.IsBayan);
                double sq=44*44;
                RoadPoint[] points=me.stage.Points;
                int start=Max(0,(int)((me.station-me.stage.FirstStation)*(points.Length-1)/
                                      (me.stage.LastStation-me.stage.FirstStation)));
                for (int i=start;i<Min(start+105,points.Length);i+=2)
                {
                    double curve=points[i].curvature;
                    if (Abs(curve)<.0005) continue;
                    double radius=Max(10,1/Abs(curve)-Sign(curve)*lane);
                    double d=Max(0,points[i].s-me.station-2.5);
                    sq=Min(sq,mu*(6.68*radius+braking*d));
                }
                double desired=Min(limit,Sqrt(sq)*pace);
                if (Abs(me.yaw)>.42) desired=Min(desired,9);
                double accel=(desired-speed)*2.4+me.Road.forward.y*9.81+me.Spec.AirDrag*speed*speed+.16;
                double gas=Min(maxGas,Sat(accel/Max(.1,me.Spec.DriveForce(speed,me.Gear))));
                return new Pedals(me.PilotThrottle(gas,speed,mu),Sat(-accel/(9.5*mu)),steer);
            }
        }

        // Horizontal oriented rectangles. Solve in the world plane so that
        // different track tangents on either side of a hairpin stay consistent.
        const double InvInertia=.59;
        readonly struct Flat
        {
            internal readonly double x,z;
            internal Flat(double x,double z) { this.x=x;this.z=z; }
            public static Flat operator +(Flat a,Flat b)=>new Flat(a.x+b.x,a.z+b.z);
            public static Flat operator -(Flat a,Flat b)=>new Flat(a.x-b.x,a.z-b.z);
            public static Flat operator *(Flat a,double t)=>new Flat(a.x*t,a.z*t);
            internal double Dot(Flat b)=>x*b.x+z*b.z;
            internal Flat Right=>new Flat(z,-x);
            internal double Arm(Flat force)=>z*force.x-x*force.z;
        }

        readonly struct Body
        {
            internal readonly Flat p,f,r;
            internal readonly double halfLength,halfWidth;
            internal Body(Drive d)
            {
                halfLength=d.Spec.HalfLength;halfWidth=d.Spec.HalfWidth;
                var pos=d.Road.Offset((float)d.lateral);
                p=new Flat(pos.x,pos.z);
                double heading=Atan2(d.Road.forward.x,d.Road.forward.z)+d.yaw;
                f=new Flat(Sin(heading),Cos(heading));
                r=f.Right;
            }
            internal double Extent(Flat axis)=>halfLength*Abs(f.Dot(axis))+halfWidth*Abs(r.Dot(axis));
            internal Flat Velocity(Drive d,Flat arm)=>f*d.u+r*d.v+arm.Right*d.rate;
        }

        static bool Overlaps(Drive a,Drive b,out Body A,out Body B,out Flat normal,out double depth)
        {
            A=new Body(a);
            B=new Body(b);
            Flat gap=B.p-A.p;
            depth=double.MaxValue;
            normal=default;
            for(int i=0;i<4;i++)
            {
                Flat axis=i==0?A.f:i==1?A.r:i==2?B.f:B.r;
                double dot=gap.Dot(axis);
                double overlap=A.Extent(axis)+B.Extent(axis)-Abs(dot);
                if(overlap<=0) return false;
                if(overlap<depth)
                {
                    depth=overlap;
                    normal=dot>=0?axis:axis*(-1);
                }
            }
            return true;
        }

        void Impulse(Body body,Flat arm,Flat impulse)
        {
            double inv=Spec.MassRatio;
            u+=inv*impulse.Dot(body.f);
            v+=inv*impulse.Dot(body.r);
            rate=Clip(rate+inv*Spec.Yaw*arm.Arm(impulse),-3.8,3.8);
        }

        static double EffectiveMass(Drive a,Drive b,double x,double y)
        {
            if(a.Stock && b.Stock)return 2+InvInertia*(x*x+y*y);
            return a.Spec.MassRatio*(1+a.Spec.Yaw*x*x)+b.Spec.MassRatio*(1+b.Spec.Yaw*y*y);
        }
        static void Exchange(Drive a,Drive b,Body A,Body B,Flat n,double wetness)
        {
            Flat gap=B.p-A.p,t=n.Right;
            double along=gap.Dot(n),side=gap.Dot(t);
            double x=.5*(A.Extent(n)+along-B.Extent(n));
            double z=.5*(Max(-A.Extent(t),side-B.Extent(t))+Min(A.Extent(t),side+B.Extent(t)));
            Flat armA=n*x+t*z,armB=armA-gap;
            Flat relative=B.Velocity(b,armB)-A.Velocity(a,armA);
            double closing=-relative.Dot(n);
            if(closing<=0)return;
            double an=armA.Arm(n),bn=armB.Arm(n);
            double at=armA.Arm(t),bt=armB.Arm(t);
            // Inverse masses are expressed in units of one stock car. Retain
            // the original arithmetic order for a stock versus stock contact.
            double push=1.16*closing/EffectiveMass(a,b,an,bn);
            double friction=(.31-.11*wetness)*push;
            double drag=Clip(-relative.Dot(t)/EffectiveMass(a,b,at,bt),-friction,friction);
            Flat impulse=n*push+t*drag;
            a.Impulse(A,armA,impulse*(-1));
            b.Impulse(B,armB,impulse);
            double impact=Sat(closing*.14);
            if(closing>.10)a.pairMotion=b.pairMotion=.25;
            a.impact01=Max(a.impact01,impact);
            b.impact01=Max(b.impact01,impact);
        }

        void Displace(Flat shift)
        {
            // Reproject only the penetration correction, keeping the physical
            // heading and leaving split/finish detection to the normal tyre tick.
            double ds=(shift.x*Road.forward.x+shift.z*Road.forward.z)/Max(.57,1-Road.curvature*lateral);
            if(PassedGates<Splits.Length)
                ds=Min(ds,stage.Gates[PassedGates]-station-.0001);
            lateral+=shift.x*Road.right.x+shift.z*Road.right.z;
            station+=ds;
            yaw-=Road.curvature*ds;
            if(yaw>PI)yaw-=2*PI;
            if(yaw< -PI)yaw+=2*PI;
            Road=stage.At((float)station);
            Collide();
        }

        internal static bool Resolve(Drive a,Drive b,double wetness)
        {
            if(a.Falling || b.Falling || Abs(a.station-b.station)>7) return false;
            bool collided=false;
            for(int i=0;i<10;i++)
            {
                if(!Overlaps(a,b,out var bodyA,out var bodyB,out var normal,out double depth))break;
                if(i==0)Exchange(a,b,bodyA,bodyB,normal,wetness);
                collided=true;
                double share=(double)b.Spec.Mass/(a.Spec.Mass+b.Spec.Mass);
                a.Displace(normal*(-(depth*share+.001)));
                b.Displace(normal*(depth*(1-share)+.001));
                if(a.Falling||b.Falling)break;
            }
            return collided;
        }
    }
}
