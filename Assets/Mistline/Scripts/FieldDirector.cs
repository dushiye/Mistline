using UnityEngine;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Mistline
{
    public sealed partial class MistlineGame
    {
        const string FieldDifficultyKey="mistline.field.hard";
        public FieldRace Field {get;private set;}
        public bool HardField {get;private set;}
        public string FieldLevel => HardField?"困难":"普通";
        public bool Eight => Field!=null;
        public bool FullStandings {get;private set;}
        public bool RaceEntry => Phase==GamePhase.DuelEntry || Phase==GamePhase.FieldEntry;
        public int FieldVisible {get;private set;}
        int fieldHeat,reportedRetirements;
        readonly EntrantView[] fieldModels=new EntrantView[FieldRace.Count];
        readonly Transform[] fieldVoices=new Transform[2];
        readonly PassByAudio[] fieldSound=new PassByAudio[2];
        readonly int[] voiceCars={-1,-1};
        sealed class EntrantView
        {
            internal RivalVisual skin;
            internal Transform body;
            internal TyreWake wake;
            internal float coast;
            internal void Hide()
            {
                skin.Hide();wake.Clear();
            }
        }
        // The same team swatches appear on the grid, minimap and timing tower.
        public Color TeamColour(int number)
        {
            switch(number)
            {
                case 12:return new Color32(49,101,179,255);
                case 21:return new Color32(13,164,131,255);
                case 33:return new Color32(255,170,18,255);
                case 46:return new Color32(202,33,88,255);
                case 58:return new Color32(116,72,205,255);
                case 64:return new Color32(225,232,241,255);
                case 91:return new Color32(173,216,35,255);
                default:return CarVisual.Finishes[PaintIndex];
            }
        }
        void BuildField()
        {
            PrepareOpponent();
            Field=new FieldRace(Route,Car);
            if(fieldModels[1]!=null)return;
            fieldModels[1]=new EntrantView{skin=otherVisual,body=opponent,wake=otherWake};
            for(int id=2;id<FieldRace.Count;id++)
            {
                int number=Field.At(id).Number;
                var body=new GameObject("Aster GT-"+number){layer=Mountain.CarLayer}.transform;
                body.SetParent(transform,false);
                var skin=body.gameObject.AddComponent<RivalVisual>();
                skin.Build(visual,otherVisual);
                bool pale=number==33||number==64||number==91;
                Color stripe=pale?new Color32(26,37,55,255):new Color32(244,235,204,255);
                skin.Team(number,TeamColour(number),stripe,pale);
                var dust=new GameObject("Tyres • "+number).AddComponent<TyreWake>();
                dust.transform.SetParent(transform,false);
                dust.Build();
                fieldModels[id]=new EntrantView{skin=skin,body=body,wake=dust};
            }
            // Only the nearest two rivals need a full spatial engine mix at once.
            for(int k=0;k<fieldSound.Length;k++)
            {
                fieldVoices[k]=new GameObject("Field engine "+k).transform;
                fieldVoices[k].SetParent(transform,false);
                fieldSound[k]=new PassByAudio(fieldVoices[k]);
            }
        }
        void HideField()
        {
            FieldVisible=0;
            if(fieldModels[1]!=null)
            {
                for(int i=1;i<fieldModels.Length;i++)fieldModels[i].Hide();
                for(int i=0;i<fieldSound.Length;i++){fieldSound[i].Stop();voiceCars[i]=-1;}
                otherVisual.SetDetailRange(32f);
            }
            FullStandings=false;
            Field=null;
        }
        void ResetField()
        {
            Field.Reset(Weather.Wet,fieldHeat,HardField);
            pairTouches=reportedRetirements=0;FullStandings=false;
            for(int i=1;i<fieldModels.Length;i++)
            {
                fieldModels[i].Hide();
                fieldModels[i].coast=0;
                fieldModels[i].wake.Gravel=Bayan;
            }
            for(int i=0;i<fieldSound.Length;i++){fieldSound[i].Stop();voiceCars[i]=-1;}
        }
        public void ChooseField()
        {
            HideOpponent();
            BuildField();
            Versus=true;KeysShown=HideHud=DriverAid=Touring=Cinema=false;
            Phase=GamePhase.FieldEntry;practiceStart=-1;TestLens=-1;
            finishSeconds=0;throttle=0;Message="";LastGate=0;SplitEnd=0;latestHit=0;
            Car.Restart(Book());wake.Clear();ghost.Hide();Rig.Cut();
            ResetField();
        }
        public void BeginField(bool automatic)
        {
            if(!Eight)ChooseField();
            if(Phase==GamePhase.Finish)fieldHeat=(fieldHeat+1)%7;
            StartLine(automatic,-1);
        }
        // Only a fresh grid may change the rules. Tab shows standings once racing.
        public void SelectFieldDifficulty(bool hard)
        {
            if(Phase!=GamePhase.FieldEntry||!Eight||hard==HardField)return;
            HardField=hard;
            ResetField();
            if(!IsTesting)PlayerPrefs.SetInt(FieldDifficultyKey,hard?1:0);
        }
        public void SelectFieldGrid(int direction)
        {
            if(Phase!=GamePhase.FieldEntry)return;
            fieldHeat=(fieldHeat+direction+7)%7;
            ResetField();
        }
        public void ToggleStandings()
        {
            if(Eight&&(Phase==GamePhase.Drive||Phase==GamePhase.Countdown))FullStandings=!FullStandings;
        }
        void NotifyFieldExit()
        {
            if(Field.Out||Field.Retired==0||Cinema)return;
            for(int i=1;i<FieldRace.Count;i++)
            {
                int bit=1<<i;
                var e=Field.At(i);
                if(!e.Retired||(reportedRetirements&bit)!=0)continue;
                reportedRetirements|=bit;
                Notify(e.Number.ToString("00")+"    "+e.Name+
                    (e.Status==FieldRace.State.Cliff?"    坠崖退赛":"    未完赛"));
                break;
            }
        }
        void CloseField()
        {
            Phase=GamePhase.Finish;
            HideHud=Cinema=FullStandings=false;
            Message="";SplitEnd=0;finishSeconds=0;
            if(!Field.Out)motor.Cue("finish");
            Rig.Cut();wake.Clear();
            for(int i=1;i<fieldModels.Length;i++)fieldModels[i].Hide();
            foreach(var sound in fieldSound)sound.Stop();
            Lens.Secondary(null,Vector3.up,0);
        }
        void SimulateRemainingField()
        {
            if(Field.Classified)return;
            // Keep the results interactive even if the player retired early on a slow machine.
            long stop=Stopwatch.GetTimestamp()+Stopwatch.Frequency/139;
            do Field.Settle(120);
            while(!Field.Classified&&Stopwatch.GetTimestamp()<stop);
        }
        void FieldCamera()
        {
            float drift=.38f*Mathf.Sin(Clock*.265f);
            var q=Route.At(-25);
            float narrow=Mathf.InverseLerp(1.77f,1.34f,View.aspect);
            var eye=q.Offset(3.64f+drift,7.46f+drift*.64f)-q.forward*13.55f;
            var aim=q.Offset(-4.88f-narrow*.49f+drift*.31f,.18f)+q.forward*7.31f;
            Rig.Frame(eye,aim,Vector3.up,41.4f+4.5f*narrow);
        }
        void ExitCamera()
        {
            var q=Car.Road;
            var eye=q.Offset(15.6f,9.2f)-q.forward*(18.2f+Mathf.Sin(finishSeconds*.3f));
            var target=q.Offset(1.6f,-2.7f)+q.forward*8;
            Rig.Frame(eye,target,Vector3.up,46);
        }
        void PresentField(bool frozen,bool rolling,float dt,float rain)
        {
            FieldVisible=0;
            if(Phase==GamePhase.Finish || Phase==GamePhase.Photo && photoFrom==GamePhase.Finish)return;
            int closest=-1,second=-1;
            float d1=100,d2=100;
            for(int i=1;i<fieldModels.Length;i++)
            {
                var e=Field.At(i);var c=e.Car;var v=fieldModels[i];
                if(c.Finished&&v.coast>1.9f || e.Retired&&(!c.Falling || c.FallTime>=3.37f || c.FallOver))
                {if(v.skin.Visible)v.Hide();continue;}
                var road=c.Road;var pos=c.Position;var rot=c.Rotation;
                float brake=c.Brake01,steer=c.SteerDegrees,speed=c.Speed;
                if(c.Finished)
                {
                    if(!frozen)v.coast+=dt;
                    Coast(c,v.coast,true,out road,out pos,out rot,out speed,out brake,out steer);
                }
                float distance=Vector3.Distance(View.transform.position,pos);
                if(distance>=145){if(v.skin.Visible)v.Hide();continue;}
                float step=rolling&&!frozen?dt:0;
                v.body.SetPositionAndRotation(pos,rot);
                v.skin.SetDetailRange(Quality==0?8:Quality==1?14:22);
                v.skin.Pose(speed,steer,RaceEntry?.29f:brake,step,Weather.Wet,road.up,distance);
                if(!v.skin.Visible)continue;
                FieldVisible++;
                v.skin.Sweep(steer,Weather.Rain,Clock+i*.32f);
                if(c.Falling||distance>74)v.wake.Clear();
                else v.wake.Tick(v.body,speed,Weather.Wet,brake,c.Slip01,step);
                if(!e.Active)continue;
                float gap=Vector3.Distance(Car.Position,pos);
                if(i==voiceCars[0]||i==voiceCars[1])gap-=1.7f;
                if(gap<d1){d2=d1;second=closest;d1=gap;closest=i;}
                else if(gap<d2){d2=gap;second=i;}
            }
            if(closest>0)
            {
                var c=Field.At(closest).Car;
                Lens.Secondary(fieldModels[closest].body,c.Road.up,c.Brake01);
            }
            else Lens.Secondary(null,Vector3.up,0);
            if(second>=0&&(second==voiceCars[0]||closest==voiceCars[1]))
            {int swap=closest;closest=second;second=swap;}
            for(int k=0;k<fieldSound.Length;k++)
            {
                int id=k==0?closest:second;
                if(id!=voiceCars[k]){fieldSound[k].Stop();voiceCars[k]=id;}
                if(id<0)continue;
                var car=Field.At(id).Car;
                fieldVoices[k].SetPositionAndRotation(car.Position,car.Rotation);
                fieldSound[k].Frame(car,car.Speed,Vector3.Distance(Car.Position,car.Position),
                    rain,dt,SoundOff,frozen||RaceEntry,false,.67f);
            }
        }
    }
}
