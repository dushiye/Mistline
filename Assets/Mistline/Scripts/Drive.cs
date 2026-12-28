// Mistline hillclimb. The stage and dynamics have a standalone reference in Tools/Stage/drive.py.
using System;
using static System.Math;
using UnityEngine;

namespace Mistline
{
    /// <summary>
    /// Single-track dynamics integrated in a banked road coordinate system at 120 Hz.
    /// The car cannot jump between the stacked switchbacks. Station changes are a
    /// consequence of velocity, never the result of snapping to a global nearest point.
    /// Positive steering turns right. Hold the service brake at rest to select reverse.
    /// </summary>
    public sealed partial class Drive
    {
        const double H = 1.0 / 120.0;
        const double Front = 1.284, Rear = 1.599, Wheelbase = Front + Rear;
        const double Guard = 0.55;
        internal const float RideHeight = .002f; // Aster tyres compress slightly at rest.
        public VehicleSpec Spec { get; private set; }
        bool Stock=>Spec==VehicleSpec.Aster;
        internal static int GearAt(float speed,int last)=>VehicleSpec.Aster.GearAt(speed,last);
        internal static float RpmAt(float speed,int gear)=>VehicleSpec.Aster.RpmAt(speed,gear);

        readonly Stage stage;
        double clock, budget, penalty, station, lateral;
        double u, v, yaw, rate, ax, roll, pitch, delta;
        double hold, shift, contact, rpm, brake01, slip01, impact01;
        bool reverse, demoUsed;
        internal bool CliffEliminates { get; private set; }
        float weather;

        public RunBook Book { get; private set; }
        public bool Ranked { get; private set; }
        // Input device, independent of the run. Keep the last device on release
        // so an analog stick and a keyboard each use their own return rate.
        public bool KeyboardSteering { get; set; }

        public Vector3 Position { get; private set; }
        public Vector3 Velocity { get; private set; }
        public Quaternion Rotation { get; private set; }
        public RoadPoint Road { get; private set; }
        public float Speed { get { return (float)u; } } // Signed, metres per second
        public float Distance { get { return (float)station; } }
        public float Lateral { get { return (float)lateral; } }
        public float SteerDegrees { get { return (float)(delta * 180 / PI); } }
        public float Brake01 { get { return (float)brake01; } }
        public float Slip01 { get { return (float)slip01; } }
        public float Impact01 { get { return (float)impact01; } }
        public float Rpm { get { return (float)rpm; } }
        public float Elapsed { get { return (float)(clock + penalty); } }
        public float Penalty { get { return (float)penalty; } }
        public float[] Splits { get; private set; }
        public int Gear { get; private set; }
        public int PassedGates { get; private set; }
        public int Hits { get; private set; }
        public int Resets { get; private set; }
        public bool Finished { get; private set; }
        public bool WrongWay { get; private set; }
        public bool OffRoad { get; private set; }
        public float AppliedThrottle { get; private set; }

        public Drive(Stage stage, RunBook book = null, VehicleSpec vehicle = null)
        {
            this.stage = stage ?? throw new ArgumentNullException(nameof(stage));
            Spec = vehicle ?? VehicleSpec.Aster;
            Splits = new float[stage.Gates.Length];
            Restart(book);
        }

        public void Restart(RunBook book)
        {
            Book = book;
            Restart();
        }

        public void Disqualify() { if (!Finished) Ranked = false; }

        public void Restart()
        {
            Ranked = true;
            CliffEliminates = false;
            demoUsed = false;
            weather = -1f;
            budget = clock = penalty = 0;
            Array.Clear(Splits, 0, Splits.Length);
            PassedGates = Hits = Resets = RockImpacts = 0;
            Finished = false;
            Place(0);
            if (Book != null) Book.Begin(this);
        }

        // An unranked sector start can never create or replace a full-distance replay.
        internal void Practice(float start)
        {
            Ranked=false;
            demoUsed=true;
            Place(Max(0,Min(stage.Length-8,start)));
            PassedGates=0;
            while(PassedGates<Splits.Length&&stage.Gates[PassedGates]<=station)PassedGates++;
        }

        void Place(double distance)
        {
            tumble = null;
            FallOver = false;
            KeyboardSteering = false;
            station = distance;
            Road = stage.At((float)station);
            lateral = u = v = yaw = rate = ax = roll = pitch = delta = 0;
            hold = shift = contact = 0;
            Gear = 1;
            rpm = 980;
            reverse = WrongWay = OffRoad = false;
            brake01 = slip01 = impact01 = 0;
            AppliedThrottle=0;
            Pose();
        }

        /// <summary>Reset behind the car, preserving awarded splits and never skipping a gate.</summary>
        public void Recover()
        {
            if (Finished || CliffEliminates) return;
            penalty += 3;
            Resets++;
            Place(Max(0, station - (Falling ? 9 : 5)));
            if (Book != null && !demoUsed) Book.Capture(this, 0f, 0f, 0f, weather, true);
        }

        /// <summary>Call once per gameplay frame. Pausing and the starting countdown belong to the caller.</summary>
        public void Step(float dt, float throttle, float brake, float steer, bool handbrake,
                         float wetness, bool demo = false)
        {
            if (Finished || dt <= 0 || float.IsNaN(dt) || float.IsInfinity(dt)) return;
            // Bound catch-up after tab switches, debugger suspends or window drags.
            wetness = (float)Sat(wetness);
            if (weather < 0) weather = wetness;
            if (Abs(weather - wetness) > .01) Disqualify();
            if (demo) { demoUsed = true; Disqualify(); }
            budget += Min(dt, .25f);
            while (budget + 1e-10 >= H && !Finished)
            {
                budget -= H;
                Tick(Sat(throttle), Sat(brake), Clip(steer, -1, 1), handbrake, wetness, demo, keyboard: KeyboardSteering && !demo);
                if (Book != null && !demoUsed)
                    Book.Capture(this, (float)yaw, (float)roll, (float)pitch, weather, false);
            }
            Pose();
        }

        static double Clip(double n, double lo, double hi)
        {
            return n < lo ? lo : n > hi ? hi : n;
        }
        static double Sat(double n) { return Clip(n, 0, 1); }
        static double Mix(double a, double b, double t) { return a + (b - a) * t; }

        // Automatic drivers plan acceleration from the *driven* axle reserve.
        // A rear-drive car cannot spend the full four-tyre grip budget on drive.
        internal double PilotThrottle(double requested,double speed,double mu)
        {
            if(Stock || requested<=0 || speed<3)return requested;
            double g=mu*(9.81+Spec.Downforce*speed*speed);
            double front=Clip(Spec.Rear/Spec.Wheelbase-ax*Spec.CentreHeight/(Spec.Wheelbase*9.81),.3,.74);
            double drive=Spec.TorqueFront==0?1-front:Spec.TorqueFront==1?front:
                Min(front/Spec.TorqueFront,(1-front)/(1-Spec.TorqueFront));
            double load=Max(Abs(rate)*speed,Abs(Road.curvature*speed*speed+9.81*Road.right.y));
            double used=Sat(load/Max(1,g));
            double slip=Abs(Atan2(Spec.Rear*rate-v,Max(3.2,speed)));
            double safety=Spec.TorqueFront==0?.82:.92;
            double budget=safety*g*drive*Sqrt(Max(.018,1-used*used));
            double limit=budget/Max(.1,Spec.DriveForce(speed,Gear))*(1-.94*Sat((slip-.04)/.056));
            return Min(requested,limit);
        }

        // Feed-forward curvature and cross-track correction. The pilot only supplies
        // the same three controls available to a player, including on the wet course.
        void Pilot(double wetness, double steerLock, out double gas, out double brake, out double steer)
        {
            double speed = Max(u, 0);
            double look = 6.5 + speed * .38;
            RoadPoint ahead = stage.At((float)(station + 1.6 + speed * .12));
            double beta = Atan2(v, Max(3, speed));
            double desired = ahead.curvature - (2.35 * (yaw + beta) / look + 2 * lateral / (look * look));
            desired += .20 * (ahead.curvature - rate / Max(speed, 3));
            steer = Clip(Atan(Spec.Wheelbase * desired) * (1 + speed * speed * .00052) / steerLock, -1, 1);

            // Estimate a braking envelope over the next 210 metres of the survey.
            double targetSq = 44 * 44;
            RoadPoint[] points = stage.Points;
            double inverseStep = (points.Length - 1) / (double)(stage.LastStation - stage.FirstStation);
            int i = Max(0, (int)((station - stage.FirstStation) * inverseStep));
            double mu = stage.IsBayan ? stage.Grip((float)wetness) : 1.15 - .36 * wetness;
            mu *= Spec.Tyres(wetness,stage.IsBayan);
            for (int j = i; j < Min(i + 105, points.Length); j += 2)
            {
                double d = Max(0, points[j].s - station - 2.5);
                double k = Abs(points[j].curvature);
                if (k > .0005) targetSq = Min(targetSq, mu * (6.68 / k + 7.35 * d));
            }
            double accel = (Sqrt(targetSq) - speed) * 2.4 + Road.forward.y * 9.81 + Spec.AirDrag * speed * speed + .16;
            gas = PilotThrottle(Sat(accel / Max(.1, Spec.DriveForce(speed,Gear))),speed,mu);
            brake = Sat(-accel / (9.5 * mu));
        }

        void Tick(double throttle, double brake, double steer, bool handbrake, double wetness, bool demo,
                  bool contactMotion = false, bool keyboard = false)
        {
            if(Falling){AdvanceFall();return;}
            RoadPoint p = Road;
            double speed = Abs(u);
            double steerLock = Spec.LockAt(speed);
            if (demo)
            {
                Pilot(wetness, steerLock, out throttle, out brake, out steer);
                handbrake = false;
            }
            // Same attack and return rates preserve the impulse of a short tap.
            // Faster countersteer applies only while the wheels face the old direction.
            double response = demo ? 15 : 9.5;
            // Ease in at high speed, retaining the original speed-dependent lock.
            if (keyboard) response = steer * delta < 0 ? 22 : 17 - 4 * Sat((speed - 16) / 17);
            delta += (steer * steerLock - delta) * (1 - Exp(-H * (response * Spec.Response)));
            contact = Max(0, contact - H);
            impact01 *= Exp(-H * 5.8);
            shift = Max(0, shift - H);

            if (reverse)
            {
                if (throttle > .05 && u > -.4) { reverse = false; hold = 0; }
            }
            else if (brake > .35 && throttle < .05 && speed < .4 && !handbrake && !demo)
            {
                hold += H;
                if (hold > .38) reverse = true;
            }
            else hold = 0;

            double gas = reverse ? brake : throttle;
            double pedal = reverse ? throttle : brake;
            if (pedal > .10) gas = 0;
            AppliedThrottle=(float)gas;
            brake01 = Max(pedal, handbrake ? .88 : 0);
            if (reverse) Gear = -1;
            else
            {
                Gear = Max(1, Gear);
                if (Gear < Spec.GearCount && speed > Spec.RatioLimit(Gear) && shift <= 0) { Gear++; shift = Spec.ShiftTime; }
                else if (Gear > 1 && speed < .77 * Spec.RatioLimit(Gear - 1) && shift <= 0) { Gear--; shift = .085; }
            }
            double redline = reverse ? 12 : Spec.RatioLimit(Gear);
            double targetRpm = Clip(speed * Spec.Redline / redline, 980 + gas * 1450, Spec.Redline + 280);
            rpm += (targetRpm - rpm) * (1 - Exp(-H * 18));

            // Gravity, load transfer and the available grip on wet asphalt or the gravel edge.
            double c = Cos(yaw), s = Sin(yaw);
            double gx = -9.81 * (p.forward.y * c + p.right.y * s);
            double gy = -9.81 * (p.right.y * c - p.forward.y * s);
            double track=Stock?.863:.863*Spec.HalfWidth/1.035;
            double shoulder = Sat((Abs(lateral) + .126 + track * Abs(c) + Max(Spec.Front,Spec.Rear) * Abs(s) - p.halfWidth) * 2);
            OffRoad = shoulder > .08;
            double mu = (stage.IsBayan ? stage.Grip((float)wetness) : 1.15 - .36 * wetness) * (1 - .30 * shoulder) * (1 - .10 * wetness * Sat((speed - 30) / 20));
            mu *= Spec.Tyres(wetness,stage.IsBayan);
            // Aero adds tyre load with speed. Pitch transfers weight between axles
            // independently of the engine's torque split.
            double vertical = 9.81 + Spec.Downforce * speed * speed;
            double load = vertical * Spec.Rear / Spec.Wheelbase - Clip(ax * Spec.CentreHeight / Spec.Wheelbase, -1.6, 1.6);
            double capF = mu * load;
            double capR = mu * (vertical - load);

            // Per-unit-mass forces. A shared friction circle couples power, braking and turning.
            double power = reverse ? -gas * 3.7 * Sat((12 - speed) * .8) : gas * Spec.DriveForce(speed,Gear);
            if (shift > 0) power *= .38;
            if (handbrake) power *= .28;
            double fade = Clip(u / .35, -1, 1);
            double braking = fade * pedal * mu * vertical;
            // At full throttle a key can saturate the front tyres. Ease only the
            // positive front torque limit as steering builds. Nothing adds grip:
            // the same friction circles still bound both axles, including in rain.
            double frontLimit = .91;
            if (keyboard && !reverse && !handbrake && gas > 0 && pedal == 0)
                frontLimit -= .08 * Sat((u - 2) / 5) * Sat(Abs(delta) / steerLock);
            // A single driven axle can reach its tyre limit much earlier. Reserve
            // lateral headroom for a keyboard driver as lock increases. Handbrake
            // and rear slip still use the same friction circles.
            double rearLimit=.92;
            if(!Stock && !handbrake && !reverse && gas>0 && pedal==0)
            {
                double demand=Sat(Abs(delta)/steerLock)*Sat((speed-2)/6);
                if(Spec.TorqueFront==1)frontLimit-=.105*demand;
                if(Spec.TorqueFront==0)
                {
                    // Traction control trims drive under sustained rear slip. It
                    // cannot recover a slide caused by speed or late braking.
                    double rearSlip=Abs(Atan2(Spec.Rear*rate-v,Max(3.2,speed)));
                    rearLimit-=(keyboard?.18:.13)*demand;
                    rearLimit*=1-.81*Sat((rearSlip-.055)/.080);
                }
            }
            double fxF = Clip(power * Spec.TorqueFront - braking * Spec.FrontBrake, -.93 * capF, frontLimit * capF);
            double fxR = Clip(power * (Stock?.58:1-Spec.TorqueFront) - braking * (Stock?.36:1-Spec.FrontBrake), -.89 * capR, rearLimit * capR);
            if (handbrake) fxR = -fade * .87 * capR;
            double latF = Sqrt(Max(.01, capF * capF - fxF * fxF));
            double latR = Sqrt(Max(.01, capR * capR - fxR * fxR)) * (handbrake ? .37 : 1);
            double cd = Cos(delta), sd = Sin(delta);
            double vf = v + Spec.Front * rate;
            double alphaF = Atan2(u * sd - vf * cd, Max(3.2, Abs(u * cd + vf * sd)));
            double alphaR = Atan2(Spec.Rear * rate - v, Max(3.2, speed));
            double fyF = latF * Tanh(Spec.FrontStiffness * alphaF / latF);
            double fyR = latR * Tanh(Spec.RearStiffness * alphaR / latR);
            double bodyX = fxF * cd - fyF * sd + fxR;
            double frontY = fyF * cd + fxF * sd;
            double bodyY = frontY + fyR;
            double yawAccel = Spec.Yaw * (Spec.Front * frontY - Spec.Rear * fyR);
            // Mild stability assistance gives way to intentional handbrake oversteer.
            if (!handbrake) yawAccel -= (.32 + 1.8 * Sat((Abs(v) - 1.6) / 3)) * rate * Spec.Stability;
            double drag = Spec.AirDrag * u * speed + fade * (.16 + Spec.LiftOff * (1 - gas) + shoulder * .7 + (stage.IsBayan ? .12 : 0));
            double du = bodyX + gx - drag + v * rate;
            double dv = bodyY + gy - u * rate;
            ax += (bodyX - ax) * (1 - Exp(-H * 11));

            double u2 = Clip(u + H * du, -12, 76);
            if (gas == 0 && (speed < .08 || u * u2 < 0) && Abs(v) < .4) u2 = 0;
            // Blend on total speed to retain sideways momentum through a spin.
            // A second car can push this one sideways even at walking speed.
            double blend = contactMotion ? 1 : Sat((Sqrt(speed * speed + v * v) - 1.4) / 3);
            double kinR = u2 * Tan(delta) / Spec.Wheelbase;
            double v2 = Mix(Spec.Rear * kinR, v + H * dv, blend);
            double r2 = Mix(kinR, rate + H * yawAccel, blend);
            double ds = (u2 * c - v2 * s) / Max(.57, 1 - p.curvature * lateral);
            double de = u2 * s + v2 * c;
            double previous = station;
            station += ds * H;
            lateral += de * H;
            yaw += (r2 - p.curvature * ds) * H;
            if (yaw > PI) yaw -= 2 * PI;
            else if (yaw < -PI) yaw += 2 * PI;
            u = u2;
            v = v2;
            rate = r2;
            Road = stage.At((float)station);
            Collide(contactMotion);
            WrongWay = ds < -1.4 || Abs(yaw) > 1.80;
            slip01 = Sat((Abs(alphaR) - .035) * 4.2 + Max(0, Abs(alphaF) - .08) * 1.5 + .32 * shoulder);
            roll += (bodyY * .0021 * Spec.BodyRoll - roll) * (1 - Exp(-H * 8));
            pitch += (bodyX * .00145 * Spec.BodyRoll - pitch) * (1 - Exp(-H * 7));

            // Split times are interpolated within the exact tick of the forward crossing.
            if (PassedGates < Splits.Length)
            {
                double gate = stage.Gates[PassedGates];
                if (previous < gate && gate <= station)
                {
                    double fraction = (gate - previous) / (station - previous);
                    Splits[PassedGates++] = (float)(clock + H * fraction + penalty);
                    if (PassedGates == Splits.Length)
                    {
                        Finished = true;
                        station = stage.Length;
                        Road = stage.At(stage.Length);
                        clock += H * fraction;
                    }
                }
            }
            if (!Finished) clock += H;
            if (station < stage.FirstStation + 5)
            {
                if (!CliffEliminates) Recover();
                else
                {
                    // The eight-car grid uses the negative part of the survey.
                    // Stop at its back edge instead of warping through another row.
                    station = stage.FirstStation + 5;
                    Road = stage.At((float)station);
                    u = v = rate = 0;
                }
            }
        }

        double RailSide=>Stock?.825:Spec.HalfWidth-.21;
        double RailEnd=>Stock?2.09:Spec.HalfLength-.215;
        double Reach(double c,double s)=>.21+RailSide*Abs(c)+RailEnd*Abs(s)+2.3*Abs(Road.curvature);

        void Collide(bool contactMotion = false)
        {
            // Outer tyres can hang over the unprotected edge. Once support is lost
            // there is no lateral clamp, rail impulse or station advance.
            if(stage.OpenRight((float)station) && lateral>0)
            {
                if(!Falling&&lateral>=Road.halfWidth+(Stock?.575:.575*Spec.HalfWidth/1.035))LeaveRoad();
                return;
            }
            // Rounded body envelope, including overhang on tight radii.
            double side = lateral >= 0 ? 1 : -1;
            double c = Cos(yaw), s = Sin(yaw);
            double reach = Reach(c,s);
            double limit = Road.halfWidth + Guard - reach;
            if (Abs(lateral) <= limit) return;
            lateral = side * limit;
            double vn = side * (u * s + v * c);
            if (vn <= 0) return;
            impact01 = Max(impact01, Sat(vn * .13));
            if (vn > 2.7 && contact <= 0)
            {
                Hits++;
                penalty += Min(2, .3 + vn * .075);
                contact = .72;
            }
            double tangential = u * c - v * s;
            tangential *= Max(.44, 1 - .018 * vn);
            double rebound = -side * Min(2, vn * .18);
            u = tangential * c + rebound * s;
            v = -tangential * s + rebound * c;
            if (contactMotion && Abs(tangential)<4.5)
            {
                // A low-speed corner of the body can be pinned by a second
                // car. The rail acts on the overhang, not the centre of mass.
                double arm=side*(RailEnd*Sign(s)*c-RailSide*Sign(c)*s);
                double impulse=(vn+Min(2,vn*.18))/(1+Spec.Yaw*arm*arm);
                rate=Clip(rate-side*Spec.Yaw*arm*impulse,-3.8,3.8);
            }
            else rate = rate * .45 - side * Clip(tangential * .09, -1, 1) * Min(1.45, .12 * vn);
        }

        void Pose()
        {
            if(Falling){PublishFall();return;}
            float c = (float)Cos(yaw), s = (float)Sin(yaw);
            Vector3 forward = Road.forward * c + Road.right * s;
            Vector3 right = Road.right * c - Road.forward * s;
            Position = Road.Offset((float)lateral, RideHeight);
            Velocity = forward * (float)u + right * (float)v;
            Rotation = Quaternion.LookRotation(forward + Road.up * (float)pitch, Road.up - right * (float)roll);
        }
    }
}
