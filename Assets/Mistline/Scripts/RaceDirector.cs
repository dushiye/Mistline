using UnityEngine;

namespace Mistline
{
    /// <summary>Map the race clock to the grid, second driver and post-finish runout.</summary>
    public sealed partial class MistlineGame
    {
        public bool Versus {get;private set;}
        public Duel Match {get;private set;}
        public int DuelLevel {get;private set;}=1;
        public static readonly string[] PaceLabels={"新秀","挑战","专家"};
        public static readonly string[] PaceNotes={
            "提前刹车，留出更多追赶空间。",
            "连续弯里保持速度，把握出弯的超车机会。",
            "紧贴制动极限，发夹弯决定胜负。"
        };
        public static float RawTime(Drive d)=>Mathf.Max(0,d.Elapsed-d.Penalty);
        public bool Leading => Eight?Field.PlayerRank==1:!Versus||(Car.Finished?Match.PlayerWon:Car.Distance>=Match.Rival.Distance);
        public Vector3 RivalPose=>Versus&&!Eight?opponent.position:Vector3.zero;
        public float RivalGap => Versus&&!Eight ? Car.Distance-Match.Rival.Distance : 0;
        Transform opponent;
        RivalVisual otherVisual;
        TyreWake otherWake;
        PassByAudio otherSound;
        float finishSeconds,otherFinishSeconds;
        int pairTouches;
        void PrepareOpponent()
        {
            if(Match!=null)return;
            Match=new Duel(Route,Car);
            if(otherVisual)return;
            opponent=new GameObject("Aster GT-12 • challenger"){layer=Mountain.CarLayer}.transform;
            opponent.SetParent(transform,false);
            otherVisual=opponent.gameObject.AddComponent<RivalVisual>();
            otherVisual.Build(visual);
            otherWake=new GameObject("Tyre spray • challenger").AddComponent<TyreWake>();
            otherWake.transform.SetParent(transform,false);
            otherWake.Build();otherWake.Gravel=Bayan;
            otherSound=new PassByAudio(opponent);
        }
        void HideOpponent()
        {
            if(Eight)HideField();
            if(otherVisual)
            {
                otherVisual.Hide();otherWake.Clear();otherSound.Stop();
            }
            Lens.Secondary(null,Vector3.up,0);
        }
        void ResetDuel()
        {
            PrepareOpponent();Match.Reset(DuelLevel,Weather.Wet);
            otherWake.Clear();otherFinishSeconds=0;pairTouches=0;
        }
        public void ChooseDuel(int change=0)
        {
            if(Eight)HideOpponent();
            DuelLevel=(DuelLevel+PaceLabels.Length+change)%PaceLabels.Length;
            Versus=true;KeysShown=HideHud=DriverAid=Touring=Cinema=false;
            Phase=GamePhase.DuelEntry;practiceStart=-1;TestLens=-1;
            finishSeconds=0;throttle=0;Message="";LastGate=0;SplitEnd=0;latestHit=0;
            Car.Restart(Book());wake.Clear();ghost.Hide();Rig.Cut();
            ResetDuel();
        }
        public void BeginDuel(bool assist)
        {
            if(Eight)HideOpponent();
            Versus=true;
            if(!IsTesting)PlayerPrefs.SetInt("mistline.duel",DuelLevel);
            StartLine(assist,-1);
        }
        void GridCamera()
        {
            RoadPoint q=Route.At(0);
            float sway=Mathf.Sin(Clock*.32f);
            float wide=Mathf.Clamp(View.aspect/1.7778f,.78f,1.24f);
            var eye=q.Offset(2.69f+.62f*sway,2.04f+.15f*sway)-q.forward*(7.32f/wide);
            var aim=q.Offset(-2.14f*wide,.828f)+q.forward*.45f;
            Rig.Frame(eye,aim,Vector3.up,38.5f);
        }
        // The survey includes 42 m beyond the beam. A short slow-motion coast
        // is presentation only. It cannot add time, gates or samples to the run.
        void Coast(Drive d,float seconds,bool other,out RoadPoint road,out Vector3 point,
            out Quaternion rotation,out float speed,out float brake,out float steer)
        {
            float start=Mathf.Max(0,d.Speed);
            float ramp=1f-Mathf.Exp(-seconds*2.46f);
            float roll=Mathf.Min(30f,start*.711f);
            float cover=roll*(.52f*ramp+.48f*(1f-Mathf.Exp(-seconds*.855f)));
            road=Route.At(Mathf.Min(Route.LastStation-4,d.Distance+cover));
            float park=Eight?Mathf.Clamp(d.Lateral,-2f,2f):Versus?(other?-1.81f:1.81f):d.Lateral*.74f;
            float a=Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(0f,14f,cover));
            point=road.Offset(Mathf.Lerp(d.Lateral,park,a),Drive.RideHeight);
            rotation=Quaternion.Slerp(d.Rotation,Quaternion.LookRotation(road.forward,road.up),ramp);
            speed=roll*(1.2792f*(1-ramp)+.4104f*Mathf.Exp(-seconds*.855f));
            brake=Mathf.Lerp(d.Brake01,.84f,Mathf.Clamp01(seconds*4.2f));
            steer=d.SteerDegrees*(1-ramp);
        }
        void PresentOther(bool frozen,bool rolling,float dt,float rain)
        {
            if(!Versus)return;
            if(Eight){PresentField(frozen,rolling,dt,rain);return;}
            var c=Match.Rival;
            bool end=Phase==GamePhase.Finish || Phase==GamePhase.Photo&&photoFrom==GamePhase.Finish;
            var q=c.Road;var p=c.Position;var rot=c.Rotation;
            float brake=c.Brake01,steer=c.SteerDegrees,speed=c.Speed;
            if((c.Finished||end)&&!c.Falling)
            {
                if(!frozen)otherFinishSeconds+=dt;
                Coast(c,otherFinishSeconds,true,out q,out p,out rot,out speed,out brake,out steer);
            }
            if(Phase==GamePhase.DuelEntry)brake=.29f;
            opponent.SetPositionAndRotation(p,rot);
            float range=Vector3.Distance(View.transform.position,p);
            float step=!frozen&&(rolling||end)?dt:0;
            otherVisual.Pose(speed,steer,brake,step,Weather.Wet,q.up,range);
            otherVisual.Sweep(steer,Weather.Rain,Clock);
            if(range<137f)
            {
                Lens.Secondary(opponent,q.up,brake);
                if(c.Falling)otherWake.Clear();
                else otherWake.Tick(opponent,speed,Weather.Wet,brake,c.Slip01,step);
            }
            else
            {
                otherWake.Clear();
                Lens.Secondary(null,Vector3.up,0);
            }
            otherSound.Frame(c,speed,range,rain,dt,SoundOff,frozen||Phase==GamePhase.DuelEntry,end);
        }
        void BayanCinema(Vector3 position,RoadPoint q,float velocity)
        {
            float s=q.s, beat=Mathf.Sin(s*.018f);
            bool rim=Route.OpenRight(s);
            int cycle=IsTesting&&TestLens>=4&&TestLens<=12 ? TestLens-4 : (int)(s/119)%7;
            Vector3 subject=position+q.up*.72f;
            float widen=0;
            if(Versus&&!Eight&&!Match.Rival.Falling)
            {
                float gap=Match.Rival.Distance-s;
                float near=Mathf.InverseLerp(19,4,Mathf.Abs(gap));
                subject=Vector3.Lerp(subject,Match.Rival.Position+q.up*.72f,near*.43f);
                widen=near*(2.42f+.32f*Mathf.Abs(gap));
            }
            if(cycle==7||cycle==8)
            {
                var air=Route.At(s-(cycle==7?13:30));
                Vector3 eye=air.Offset(cycle==7?-5.8f:3.4f,cycle==7?8f:47f);
                eye.y=Mathf.Max(eye.y,mountain.Height(eye.x,eye.z)+3.5f);
                Rig.Frame(eye,subject+q.forward*(cycle==7?6:21)+q.right*(cycle==7?5:20),Vector3.up,cycle==7?51:54);
            }
            else if(cycle==3||cycle==6 && rim)
            {
                var air=Route.At(s-18-widen);
                Vector3 eye=air.Offset(rim?25.21f+beat*9:6,cycle==6?14:33);
                eye.y=Mathf.Max(eye.y,mountain.Height(eye.x,eye.z)+5);
                Rig.Frame(eye,subject+q.forward*6,Vector3.up,47f);
            }
            else if(cycle==1)
                Rig.Frame(Route.At(s+6.4f+widen).Offset(-1.84f+beat*.26f,1.31f),subject,Vector3.up,41.5f);
            else if(cycle==5&&rim)
                Rig.Frame(Route.At(s-9.23f-widen).Offset(10.46f+beat*2.37f,2.8f),subject+q.forward*2.9f,Vector3.up,44);
            else
            {
                var behind=Route.At(s-6.61f-.9f*beat-widen);
                float x=cycle==2||cycle==4?-2.36f:1.92f;
                Rig.Frame(behind.Offset(x+.21f*beat,cycle==4?3.65f:1.49f+widen*.2f),subject+q.forward*.92f+q.right*(cycle==4?1.68f:0),Vector3.up,43f);
            }
        }
        void FilmDuel(Vector3 position,RoadPoint q,float velocity)
        {
            var rival=Match.Rival;
            float gap=rival.Distance-q.s;
            float scale=Mathf.SmoothStep(0,1,Mathf.InverseLerp(34f,7f,Mathf.Abs(gap)));
            int lens=DrivingCinema.At(q.s);
            // Landmark shots retain a wide, fixed heading. On a close race the
            // second car stays in the frame through the lead change.
            if(lens==DrivingCinema.Hairpin||lens==DrivingCinema.Crossing||lens==DrivingCinema.Switchback||lens==DrivingCinema.Falls)
            {
                DrivingCinema.Present(Rig,Route,q,position,lens,velocity);return;
            }
            float direction=lens==DrivingCinema.Front?-1f:1f;
            float centre=q.s+Mathf.Clamp(.45f*gap,-5f,5f)*scale;
            var platform=Route.At(centre-direction*(7.65f+scale*Mathf.Min(5f,.36f*Mathf.Abs(gap))));
            float slide=direction*(2.24f+.39f*Mathf.Sin(.018f*q.s));
            var cam=platform.Offset(slide,Mathf.Lerp(1.61f,2.66f,scale));
            var focus=Vector3.Lerp(position,rival.Position,Mathf.InverseLerp(20f,5f,Mathf.Abs(gap))*.48f);
            Rig.Frame(cam,focus+Vector3.up*.79f+q.forward*(direction*1.1f),Vector3.up,44f+scale*6f);
        }
    }
}
