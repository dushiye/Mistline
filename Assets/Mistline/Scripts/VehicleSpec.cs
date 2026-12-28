using System;
using static System.Math;

namespace Mistline
{
    // All figures describe these fictional cars in the simulation. Power is
    // delivered at the wheels. Each gear threshold is the speed in m/s at redline.
    public sealed class VehicleSpec
    {
        public const int Count=4;
        public readonly string Id, Name, DriveType, Engine, Character, Tip;
        public readonly int Index, Mass, Power, DefaultPaint;
        public readonly double TorqueFront, Launch, AirDrag, Downforce, LiftOff, ShiftTime;
        public readonly double Front, Rear, Wheelbase, CentreHeight, Yaw, FrontStiffness, RearStiffness;
        public readonly double FrontBrake, Steering, Response, Stability, HalfLength, HalfWidth;
        public readonly double GripDry, GripWet, Gravel, BodyRoll, EngineTone;
        public readonly int Redline;
        readonly double[] gears;
        public int GearCount=>gears.Length-1;
        public double RatioLimit(int gear)=>gears[Max(1,Min(gear,GearCount))];
        // Approximate full-throttle wheel power through the selected gear.
        // Curve samples at 25/50/75/90/100% of redline include induction
        // response. The launch clutch slips below the first sample. Only the
        // final gear cuts power at the limiter. Coasting downhill is possible.
        static double Band(double rpm,double a,double b,double c,double d)
        {
            if(rpm<.50)return a+(b-a)*(Max(.25,rpm)-.25)*4;
            if(rpm<.75)return b+(c-b)*(rpm-.50)*4;
            if(rpm<.90)return c+(1-c)*(rpm-.75)/.15;
            return 1+(d-1)*Min(1,(rpm-.90)*10);
        }
        public double DriveForce(double speed,int gear)
        {
            double maxPower=Power*1000.0/Mass/Max(1,speed);
            if(this==Aster)return Min(Launch,maxPower);
            double rpm=speed/RatioLimit(gear);
            double curve=this==Finch?Band(rpm,.195,.46,.79,.978):
                         this==Ridge?Band(rpm,.224,.616,.891,.922):
                         Band(rpm,.273,.555,.846,.968);
            if(gear==GearCount)curve*=Max(0,Min(1,(1.011-rpm)/.025));
            return Min(Launch,maxPower*curve);
        }
        public string Badge=>this==Aster?"GT-07":Name;
        public double Tyres(double wet,bool gravel)=> (GripDry+(GripWet-GripDry)*wet)*(gravel?Gravel:1);
        public double LockAt(double speed)=>(.7+31/(1+Pow(speed/9,1.55)))*PI/180*Steering;
        public double MassRatio=>1500.0/Mass;
        // Roof height above the tyre contact patch, matching the three
        // coachwork profiles. The flight solver uses this to fit its roof rails.
        public double Roof=>this==Finch?1.62:this==Ridge?1.49:this==Velox?1.24:1.30;
        public double DragArea=>AirDrag*Mass/.6125;
        public int GearAt(float speed,int last)
        {
            if(speed<-.25f)return -1;
            int gear=Min(GearCount,Max(1,last));
            while(gear<GearCount&&speed>gears[gear])gear++;
            while(gear>1&&speed<.77*gears[gear-1])gear--;
            return gear;
        }
        public float RpmAt(float speed,int gear)=>
            (float)Max(980,Min(Redline+280,Abs(speed)*Redline/(gear<0?12:RatioLimit(gear))));
        VehicleSpec(int index,string id,string name,string driveType,string engine,string character,string tip,
            int paint,int mass,int power,double frontShare,double launch,int redline,double shiftTime,double[] limits,
            double dry,double wet,double gravel,double front,double rear,double height,double yaw,
            double stiffnessF,double stiffnessR,double brakeF,double steering,double response,double stability,
            double airDrag,double downforce,double liftOff,double halfLength,double halfWidth,double roll,double tone)
        {
            Index=index;Id=id;Name=name;DriveType=driveType;Engine=engine;Character=character;Tip=tip;
            DefaultPaint=paint;Mass=mass;Power=power;TorqueFront=frontShare;Launch=launch;
            Redline=redline;ShiftTime=shiftTime;gears=limits;
            GripDry=dry;GripWet=wet;Gravel=gravel;Front=front;Rear=rear;Wheelbase=front+rear;
            CentreHeight=height;Yaw=yaw;FrontStiffness=stiffnessF;RearStiffness=stiffnessR;FrontBrake=brakeF;
            Steering=steering;Response=response;Stability=stability;
            AirDrag=airDrag;Downforce=downforce;LiftOff=liftOff;HalfLength=halfLength;HalfWidth=halfWidth;
            BodyRoll=roll;EngineTone=tone;
        }

        // Preserve the 1.4.0 calibration exactly. In particular no new aero load
        // or engine braking is applied to an old run or an existing AI opponent.
        public static readonly VehicleSpec Aster=new VehicleSpec(
            0,"aster","ASTER GT-07","AWD","3.0T  V6","均衡旅行跑车","四驱稳定。弯前收油，过弯心后逐渐加速。",
            0,1500,264,.42,7.9,7420,.120,new[]{0.0,15.9,25.4,36,47,58.5,71},
            1,1,1,1.284,1.599,.48,.59,78,84,.64,1,1,1,
            .00046,0,.31,2.305,1.035,1,1);
        public static readonly VehicleSpec Finch=new VehicleSpec(
            1,"finch","FINCH S","FWD","2.0  I4","轻量弯道车","短轴距，入弯灵巧。推头时收油，让前轮恢复抓地。",
            3,1120,166,1,6.70,7680,.149,new[]{0.0,14.6,23.2,32.7,43.6,54.5,64},
            1.065,.974,.936,1.019,1.551,.489,.76,99,79,.715,1.089,1.23,1.09,
            .000405,.000074,.36,2.05,.963,.94,1.145);
        public static readonly VehicleSpec Ridge=new VehicleSpec(
            2,"ridge","RIDGE R4","AWD","2.0T  I4","砂石拉力车","四驱短齿比，雨天和砂石出弯强。高速直道风阻大。",
            2,1340,246,.495,9.45,6950,.079,new[]{0.0,13.9,21.9,30.8,40.2,49.6,59.5},
            .972,1.115,1.107,1.223,1.493,.568,.662,83,89,.637,1.032,1.06,1.16,
            .000662,.000103,.40,2.193,1.037,1.32,.928);
        public static readonly VehicleSpec Velox=new VehicleSpec(
            3,"velox","VELOX V8","RWD","4.8  V8","高速后驱车","低风阻，后段加速强。雨中先回正方向，再深踩油门。",
            4,1540,396,0,10.30,7530,.089,new[]{0.0,20.2,31.9,42.8,52.6,61.6,69.9,75.7},
            1.068,.909,.916,1.538,1.428,.421,.554,85,102,.576,.975,.925,.93,
            .000319,.00055,.265,2.391,1.063,.76,.805);
        public static VehicleSpec At(int i)
        {
            switch(i)
            {
                case 1:return Finch;
                case 2:return Ridge;
                case 3:return Velox;
                default:return Aster;
            }
        }
    }
}
