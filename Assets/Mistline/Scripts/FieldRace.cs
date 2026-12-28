using System;
using static System.Math;

namespace Mistline
{
    // All eight entrants use the very same fixed-step drivetrain and contact solver as a duel.
    // Index 0 belongs to the player. Grid slots and classification are separate permutations.
    public sealed class FieldRace
    {
        public const int Count = 8;
        public enum State { Running, Finished, Cliff, Stopped }
        public enum Style { AllRound, Follow, Rain, LateBrake, Sprint, Pass, Hairpin }
        public sealed class Entry
        {
            public readonly int Number, Skill;
            public readonly string Name;
            public readonly Style Specialty;
            public readonly Drive Car;
            public int Slot {get;internal set;}
            public State Status {get;internal set;}
            public bool Active => Status == State.Running;
            public bool Retired => Status == State.Cliff || Status == State.Stopped;
            public double Time {get;internal set;}
            public float Metres {get;internal set;}
            internal readonly Drive.RacePilot Pilot=new Drive.RacePilot();
            internal float LastProgress;
            internal double LastMove;
            internal Entry(Drive car,int number,string name,int skill,Style specialty=Style.AllRound)
            {
                Car=car;Number=number;Name=name;Skill=skill;Specialty=specialty;
            }
        }

        readonly Entry[] cars=new Entry[Count];
        readonly int[] slots=new int[Count], order=new int[Count];
        readonly Drive.Pedals[] input=new Drive.Pedals[Count];
        readonly double[,] lastContact=new double[Count,Count];
        readonly Stage route;
        double tickDebt;
        bool demo,ready;
        float wet;
        public int Contacts {get;private set;}
        public int FieldContacts {get;private set;}
        public int Completed {get;private set;}
        public int Retired {get;private set;}
        public int PlayerRank {get;private set;}
        public int Heat {get;private set;}
        public bool Hard {get;private set;}
        public bool Classified => Completed==Count;
        public bool Out => cars[0].Retired;
        public bool PlayerDone => !cars[0].Active;
        public bool ShowResults => PlayerDone && (!Out || cars[0].Car.FallOver || cars[0].Car.FallTime>=3.38f);
        public Entry Player => cars[0];
        public Entry At(int index) => cars[index];
        public Entry InSlot(int zeroBasedSlot) => cars[slots[zeroBasedSlot]];
        public Entry InPlace(int zeroBasedRank) => cars[order[zeroBasedRank]];

        public FieldRace(Stage route,Drive player)
        {
            this.route=route??throw new ArgumentNullException(nameof(route));
            if(player==null || !player.SameStage(route))throw new ArgumentException("Stage mismatch");
            cars[0]=new Entry(player,7,"你",0);
            cars[1]=new Entry(new Drive(route),12,"林川",4,Style.Sprint);
            cars[2]=new Entry(new Drive(route),21,"夏禾",1,Style.Follow);
            cars[3]=new Entry(new Drive(route),33,"陆遥",6,Style.Hairpin);
            cars[4]=new Entry(new Drive(route),46,"唐野",3,Style.LateBrake);
            cars[5]=new Entry(new Drive(route),58,"云舟",7);
            cars[6]=new Entry(new Drive(route),64,"白露",2,Style.Rain);
            cars[7]=new Entry(new Drive(route),91,"程峰",5,Style.Pass);
        }

        public void Reset(float wetness,int heat,bool hard=false)
        {
            Hard=hard;
            Heat=Max(0,heat);
            wet=float.IsNaN(wetness)?0:Max(0f,Min(1f,wetness));
            Contacts=FieldContacts=Completed=Retired=0;
            tickDebt=0;demo=false;ready=true;
            // The launch apron extends 36 m behind the line on Wuling and 56 m on Bayan.
            // Shorten the rows in hard races but keep a standing gap of over two metres.
            // Every rematch rotates the opposition. Restarts keep the original arrangement.
            for(int i=0;i<Count;i++)
            {
                int id=i==Count-1?0:1+(i+Heat%7*3)%7;
                order[i]=slots[i]=id;
                var e=cars[id];
                e.Slot=i+1;e.Status=State.Running;e.Time=0;
                int side=(i&1)==0?-1:1;
                double start=-(i/2)*(hard?6.65:8.15)-(i%2)*1.45;
                if(start<route.FirstStation+5)throw new InvalidOperationException("Short grid");
                e.Car.Grid(side*1.48,wet,start,true);
                e.Metres=e.LastProgress=e.Car.Distance;e.LastMove=0;
                e.Pilot.StartField(side,e.Car.Lateral,e.Skill,Heat,hard);
                for(int j=0;j<Count;j++)lastContact[i,j]=-1;
            }
            PlayerRank=Count;
        }

        static double Unit(float n)=>float.IsNaN(n)?0:Max(0,Min(1,n));
        public void Step(float dt,float gas,float brake,float steer,bool handbrake,bool auto)
        {
            if(!ready || !(dt>0) || float.IsInfinity(dt) || ShowResults)return;
            if(auto&&!demo)cars[0].Pilot.Rejoin(cars[0].Car.Lateral);
            demo=auto;
            var manual=new Drive.Pedals(Unit(gas),Unit(brake),float.IsNaN(steer)?0:Max(-1f,Min(1f,steer)),handbrake);
            tickDebt+=Min(.25f,dt);
            while(tickDebt+1e-10>=Drive.RaceTick&&!ShowResults)
            {
                tickDebt-=Drive.RaceTick;
                Tick(manual);
            }
            Publish();
        }

        // Continue the remaining AI race off-camera in short CPU slices. Never extrapolate
        // a finishing time from a driver's skill or freeze the field when the player exits.
        public void Settle(int ticks)
        {
            if(!ready||!ShowResults||Classified)return;
            for(int i=0;i<ticks&&!Classified;i++)Tick(default);
            Publish();
        }

        void Mark(Entry e,State state)
        {
            e.Status=state;
            e.Time=e.Car.RaceClock;
            e.Metres=e.Car.Distance;
            Completed++;
            if(e.Retired)Retired++;
        }

        void Tick(Drive.Pedals manual)
        {
            // All decisions see the same instant, including cars approaching from behind.
            for(int i=0;i<Count;i++)
            {
                var e=cars[i];
                if(!e.Active)continue;
                input[i]=(i==0&&!demo)?manual:e.Pilot.FieldInput(e,cars,wet);
            }
            for(int i=0;i<Count;i++)
            {
                var e=cars[i];var d=e.Car;
                if(!e.Active)
                {
                    // A car outside the timing order still tumbles for the crash camera.
                    if(e.Status==State.Cliff&&!d.FallOver&&d.FallTime<3.38f)
                        d.RaceStep(default,wet);
                    continue;
                }
                d.RaceStep(input[i],wet,i==0&&!demo&&d.KeyboardSteering);
                if(d.Falling)Mark(e,State.Cliff);
                else if(d.Finished)Mark(e,State.Finished);
                else if(i!=0)
                {
                    if(d.Distance>e.LastProgress+1){e.LastMove=d.RaceClock;e.LastProgress=d.Distance;}
                    // An irretrievably blocked competitor cannot hold the results page open.
                    else if(d.RaceClock-e.LastMove>65)Mark(e,State.Stopped);
                }
            }
            // A two-body correction can push one car into a third, or over an open lip.
            // Retire it on that very tick, before the next pair can make contact with it.
            // Alternating sweep order propagates compression in both directions.
            // One pass is enough for separated cars. Dense contacts may need more.
            for(int pass=0;pass<12;pass++)
            {
                bool changed=false;
                for(int row=0;row<Count-1;row++)
                {
                    int i=(pass&1)==0?row:Count-2-row;
                    var a=cars[i];
                    if(!a.Active)continue;
                    for(int col=i+1;col<Count;col++)
                    {
                        int j=(pass&1)==0?col:Count+i-col;
                        var b=cars[j];
                        if(!b.Active||Abs(a.Car.Distance-b.Car.Distance)>7.1f)continue;
                        if(!Drive.Resolve(a.Car,b.Car,wet))continue;
                        changed=true;
                        if(a.Car.RaceClock-lastContact[i,j]>.32)
                        {
                            FieldContacts++;
                            if(i==0)Contacts++;
                        }
                        lastContact[i,j]=a.Car.RaceClock;
                        if(b.Car.Falling)Mark(b,State.Cliff);
                        if(a.Car.Falling){Mark(a,State.Cliff);break;}
                    }
                }
                if(!changed)break;
            }
        }

        // Use the sub-tick crossing clock, not rounded display milliseconds. A DNF is
        // always behind a finisher, ordered by furthest distance at the instant of exit.
        static bool Ahead(Entry a,Entry b)
        {
            if(a.Retired!=b.Retired)return !a.Retired;
            if(a.Status!=b.Status&&!a.Retired)return a.Status==State.Finished;
            if(a.Status==State.Finished && a.Time!=b.Time)return a.Time<b.Time;
            if(a.Metres!=b.Metres)return a.Metres>b.Metres;
            if(a.Retired&&a.Time!=b.Time)return a.Time<b.Time;
            return a.Slot<b.Slot;
        }
        void Publish()
        {
            for(int i=0;i<Count;i++)
            {
                Entry e=cars[i];
                if(e.Active){e.Metres=e.Car.Distance;e.Time=e.Car.RaceClock;}
                e.Car.Publish();
            }
            for(int i=1;i<Count;i++)
            {
                int id=order[i],k=i;
                while(k>0&&Ahead(cars[id],cars[order[k-1]]))
                {order[k]=order[k-1];k--;}
                order[k]=id;
            }
            for(int i=0;i<Count;i++)if(order[i]==0){PlayerRank=i+1;break;}
        }
    }

    public sealed partial class Drive
    {
        internal sealed partial class RacePilot
        {
            // Index zero is the optional player autopilot. No engine or tyre bonuses.
            static readonly double[] paceBySkill={.867,.635,.697,.751,.806,.862,.921,.973};
            int grade;
            bool hardField;
            double phase,passCooldown,caution;
            internal void StartField(int sidePreference,double startLane,int skill,int race,bool hardMode)
            {
                hardField=hardMode;caution=0;
                grade=skill;phase=skill*2.19+(race%29)*.71;
                passCooldown=0;
                Reset(1,sidePreference,startLane);
            }

            internal Pedals FieldInput(FieldRace.Entry self,FieldRace.Entry[] field,double wetness)
            {
                var me=self.Car;
                double speed=Max(0,me.u);
                // Don't try to squeeze through stopped traffic like a moving pack.
                // Leave time for the following rows to clear before tightening the line.
                if(hardField)
                {
                    caution=Max(0,caution-H);
                    for(int i=0;i<field.Length;i++)
                    {
                        var other=field[i];
                        if(other==self||!other.Active)continue;
                        var car=other.Car;
                        double gap=car.station-me.station;
                        if(car.station>12&&gap> -5&&gap<72&&Abs(car.u)<3.2)
                        {
                            caution=3;
                            break;
                        }
                    }
                }
                bool hard=hardField&&caution<=0;
                double skill=grade==0?5.5:grade;
                // Each driver's strong sectors are fixed for the heat. They do not
                // depend on the player's progress, the running order or a catch-up bonus.
                double pace,attack,braking,rim=0;
                var style=self.Specialty;
                if(hard)
                {
                    // Keep the pack close, giving room for a pass at each change of sector.
                    if(me.stage.IsBayan)
                        rim=Smooth((me.station-Stage.RimStart+95)/95)*Smooth((Stage.RimEnd+50-me.station)/50);
                    double strength=(grade==0?5.3:grade)-4;
                    double paceWave=Sin(me.station*.0084+phase)+.55*Sin(me.station*.019-phase);
                    // The optional demonstration attempts passes from P8. This
                    // branch is never used for manual throttle, braking or steering.
                    double targetPace=grade==0?1.070:1.046;
                    pace=targetPace+strength*.001+.012*paceWave;
                    double bend=Abs(me.Road.curvature);
                    if(style==FieldRace.Style.Rain)pace+=.005*wetness;
                    if(style==FieldRace.Style.Sprint)pace+=.009*Smooth((.007-bend)/.005);
                    if(style==FieldRace.Style.Hairpin)pace+=.011*Smooth((bend-.016)/.019);
                    // Enter exposed corners with some grip in reserve for a side-by-side exit.
                    pace=Max(1.005,pace-rim*.046);
                    braking=7.95-.46*rim+(style==FieldRace.Style.LateBrake?.23:0);
                    attack=1;
                }
                else
                {
                    double sector=.062*Sin(me.station*.0064+phase)+.036*Sin(me.station*.0131-phase);
                    pace=Min(.995,paceBySkill[grade]*(1+sector));
                    attack=Sat(skill/7);
                    braking=6.9+.49*attack;
                }
                double threat=0,nearest=200,frontGap=200,frontSpeed=0,obstacle=0;
                double leftRoom=200,rightRoom=200;
                double lineGap=200,lineSide=0;
                double distanceToRear=200;
                bool boxedIn=false;
                passCooldown=Max(0,passCooldown-H);
                for(int j=0;j<field.Length;j++)
                {
                    var e=field[j];
                    if(e==self||!e.Active)continue;
                    Drive o=e.Car;
                    double gap=o.station-me.station;
                    if(gap< -47||gap>111)continue;
                    double c=Cos(o.yaw),s=Sin(o.yaw),forward=Max(0,o.u*c-o.v*s);
                    double predicted=o.lateral+Clip((o.u*s+o.v*c)*.38,-.85,.85);
                    double room=gap>=0?gap-Max(0,speed-forward)*.83:
                        -gap-Max(0,forward-speed)*1.38;
                    if(predicted<.87)leftRoom=Min(leftRoom,room);
                    if(predicted>-.87)rightRoom=Min(rightRoom,room);
                    if(gap<0&&Abs(o.lateral-me.lateral)<2.28)distanceToRear=Min(distanceToRear,-gap);
                    if(Abs(gap)<Abs(nearest))nearest=gap;
                    if(gap> -4&&gap<6.6&&Abs(o.lateral-me.lateral)<2.21)boxedIn=true;
                    if(gap<frontGap&&gap>1&&side*predicted>-.8)
                    {frontGap=gap;frontSpeed=forward;}
                    double warn=Min(103,36+2.2*Max(0,speed-forward));
                    threat=Max(threat,Smooth((warn-gap)/21)*Smooth((gap+34)/20));
                    obstacle=Max(obstacle,Smooth((11-forward)/8)*Smooth((28-Abs(gap))/17));
                    if(Abs(gap)<Abs(lineGap)&&Abs(gap)<6.1&&Abs(o.lateral-me.lateral)>1.8)
                    {lineGap=gap;lineSide=me.lateral-o.lateral;}
                }

                // Commit to a pass at a smaller headway on hard, but stay in lane
                // once paired or carrying substantial lateral load through a bend.
                if(lineGap<100)side=Sign(lineSide);
                else if(frontGap<Min(72,22+1.55*speed)&&passCooldown<=0)
                {
                    double otherRoom=side>0?leftRoom:rightRoom;
                    double margin=hard?5.85+speed*.075:8.2+speed*(.23-.096*attack);
                    if(hard&&style==FieldRace.Style.Pass)margin-=.7;
                    if((!hard||speed<10||Abs(me.Road.curvature)*speed*speed<3.45)&&otherRoom>margin && (frontSpeed<speed-(hard?.24:.68)||frontSpeed<3.1||frontGap<(hard?8.85:6.35))
                        && frontGap>4.35 && (frontGap>(hard?5.75:8.5) || speed<6 || speed>frontSpeed+4))
                    {side=-side;passCooldown=hard?(style==FieldRace.Style.Pass?1.15:1.55):2.35-.54*attack;}
                }

                // The hard field accepts door-to-door running. Only command inputs
                // change here. Chassis size, impulses and contact counting are shared.
                double apex=Clip(me.Road.curvature*9,-.36,.36);
                double target=side*(hard?1.21:1.49+.09*attack);
                double limit=60;
                for(int j=0;j<field.Length;j++)
                {
                    var e=field[j];
                    if(e==self||!e.Active)continue;
                    var o=e.Car;
                    double gap=o.station-me.station;
                    if(gap< -16||gap>104)continue;
                    double sn=Sin(o.yaw),cs=Cos(o.yaw);
                    double along=Max(0,o.u*cs-o.v*sn);
                    double projected=o.lateral+Clip((o.u*sn+o.v*cs)*.44,-.92,.92);
                    double width=o.Spec.HalfWidth*Abs(cs)+o.Spec.HalfLength*Abs(sn);
                    double safe=Min(me.Road.halfWidth-1.04,3.20);
                    if(gap> -9&&gap<30&&side*projected<.45)
                    {
                        double room=Clip(side*projected+width+(hard?1.16:1.52),hard?1.04:1.42,safe);
                        target=side*Max(Abs(target),room);
                    }
                    if(gap<2.4)continue;
                    double across=Abs(projected-me.lateral);
                    double free=hard?Smooth((across-width-me.Spec.HalfWidth+.147)/.295):Smooth((across-width-me.Spec.HalfWidth-.035)/.36);
                    double brakeRoom=1.85*Smooth((speed-4)/7)*Smooth((4-along)/4);
                    double space=hard
                        ?gap-(4.68+(style==FieldRace.Style.Follow?.046:.060)*speed+brakeRoom)
                        :gap-(5.34+.103*speed+.93*(1-attack)+brakeRoom);
                    double cap=Sqrt(Max(0,along*along+(7.3+1.4*attack)*Max(0,space)));
                    cap=Min(cap,Max(0,along+space*.86));
                    double minSpeed=Abs(target-projected)>2.15?2.64:0;
                    limit=Min(limit,Mix(Max(minSpeed,cap),60,free));
                }
                target=Mix(apex,target,threat);
                if(hard)
                {
                    double boundary=me.Road.halfWidth-(speed>9?1.68:1.09);
                    target=Clip(target,-boundary,boundary);
                    target-=rim*.24;
                }
                if(distanceToRear<5&&backing>0)backing=0;
                double throttle=.60+.40*attack;
                if(hard)
                {
                    // Reserve tyre force for cornering under power. On a wet climb, trying
                    // to accelerate with the wheel wound on can push the car very wide.
                    double grip=me.stage.Grip((float)wetness)*9.81*me.Spec.Tyres(wetness,me.stage.IsBayan);
                    double turn=Abs(me.Road.curvature*speed*speed+9.81*me.Road.right.y);
                    double used=Sat(Max(turn,Abs(me.rate)*speed*.88)/grip);
                    double power=Max(.1,me.Spec.DriveForce(speed,me.Gear));
                    double budget=Sqrt(Max(.104,1-used*used));
                    throttle=Min(1,.82*grip*budget/power);
                    if(speed>7)
                    {
                        double slip=Abs(Atan2(me.Spec.Rear*me.rate-me.v,speed));
                        throttle*=1-.78*Smooth((slip-.055)/.10);
                    }
                }
                var command=Control(me,wetness,target,limit,obstacle,nearest,boxedIn,pace,throttle,braking,hard);
                // Do not reverse blindly into a queue or swing the tail over a cliff.
                // Switch pedals early enough to let the shared gearbox and tyres stop the car.
                if(me.reverse && me.u< -1.5 && me.stage.OpenRight(me.Distance))
                {
                    double stop=me.u*me.u/(13-4*wetness)+1.4;
                    if(me.lateral+Max(0,-Sin(me.yaw))*stop>me.Road.halfWidth-1.22 || me.u< -3.38)
                    {
                        backing=0;gearHold=.84;
                        return new Pedals(.96,0,command.steer);
                    }
                }
                if(!me.reverse && me.u>1.1 && me.stage.OpenRight(me.Distance))
                {
                    // A shunt can spin the nose towards the drop even in first gear.
                    // Compare estimated stopping distance to actual remaining road.
                    double drift=me.u*Sin(me.yaw)+me.v*Cos(me.yaw);
                    double room=me.Road.halfWidth+.575-me.lateral;
                    double need=1.45+.35*Max(drift,0)+drift*drift/(12.5-4.2*wetness);
                    if(drift>.85 && room<need)
                    {
                        double ease=Sat((need-room)*.71+.19);
                        double steer=me.yaw>.04?Min(command.steer,-.49-.51*ease):command.steer;
                        return new Pedals(0,Max(command.brake,.28+.53*ease),steer);
                    }
                }
                return command;
            }
        }
    }
}
