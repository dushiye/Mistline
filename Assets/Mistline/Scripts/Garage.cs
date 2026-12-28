using System;
using UnityEngine;

namespace Mistline
{
    public sealed partial class MistlineGame
    {
        const string SelectionKey="mistline.vehicle";
        readonly int[] paints=new int[VehicleSpec.Count];
        int selection,preview;
        public VehicleSpec Vehicle=>VehicleSpec.At(selection);
        public VehicleSpec Preview=>VehicleSpec.At(preview);
        internal float PreviewBest {get;private set;}
        public int GarageAngle {get;private set;}
        public int PreviewPaint {get;private set;}
        internal bool ActiveBodyMatches=>visual.Vehicle==Vehicle;
        static string PaintKey(VehicleSpec spec)=>spec==VehicleSpec.Aster?"mistline.finish":"mistline.finish."+spec.Id;

        void ReadGarage()
        {
            selection=IsTesting?0:VehicleSpec.At(PlayerPrefs.GetInt(SelectionKey,0)).Index;
            for(int i=0;i<paints.Length;i++)
            {
                var spec=VehicleSpec.At(i);
                paints[i]=IsTesting?spec.DefaultPaint:Mathf.Clamp(PlayerPrefs.GetInt(PaintKey(spec),spec.DefaultPaint),0,CarVisual.Finishes.Length-1);
            }
            PaintIndex=paints[selection];
        }
        void RememberPaint()
        {
            paints[selection]=PaintIndex;
            if(!IsTesting)PlayerPrefs.SetInt(PaintKey(Vehicle),PaintIndex);
        }
        public void OpenGarage()
        {
            if(Phase!=GamePhase.Start)return;
            Phase=GamePhase.Garage;KeysShown=false;HideHud=false;
            GarageAngle=0;Message="";Rig.Cut();
            ShowVehicle(selection);
        }
        public void ShowVehicle(int index)
        {
            if(Phase!=GamePhase.Garage)return;
            preview=((index%VehicleSpec.Count)+VehicleSpec.Count)%VehicleSpec.Count;
            PreviewPaint=paints[preview];
            PreviewBest=Book(Preview).BestTime;
            visual.Configure(Preview);
            visual.Finish(PreviewPaint);
        }
        public void PaintPreview(int colour=-1)
        {
            if(Phase!=GamePhase.Garage)return;
            PreviewPaint=colour>=0?Mathf.Clamp(colour,0,CarVisual.Finishes.Length-1):(PreviewPaint+1)%CarVisual.Finishes.Length;
            visual.Finish(PreviewPaint);
        }
        public void AnglePreview()
        {
            if(Phase==GamePhase.Garage)GarageAngle=(GarageAngle+1)%3;
        }
        public void CloseGarage(bool apply)
        {
            if(Phase!=GamePhase.Garage)return;
            if(apply)
            {
                bool changed=selection!=preview;
                selection=preview;PaintIndex=PreviewPaint;
                RememberPaint();
                if(!IsTesting)PlayerPrefs.SetInt(SelectionKey,selection);
                if(changed)
                {
                    Match=null;
                    model.name=Vehicle.Name;
                    Car=new Drive(Route,Book(),Vehicle);
                    motor.Profile=Vehicle;
                }
            }
            else visual.Configure(Vehicle);
            visual.Finish(PaintIndex);
            // Even a cancelled preview can have disposed the old variant mesh.
            ghost.Release();
            ghost=new PaceCar(model,transform);
            Home();
        }
        void GarageKeys(bool cancel)
        {
            if(cancel||Down(KeyCode.B)||Down(KeyCode.JoystickButton1))CloseGarage(false);
            else if(Enter||Down(KeyCode.JoystickButton0))CloseGarage(true);
            else if(Down(KeyCode.LeftArrow)||Down(KeyCode.A)||Down(KeyCode.JoystickButton4))ShowVehicle(preview-1);
            else if(Down(KeyCode.RightArrow)||Down(KeyCode.D)||Down(KeyCode.JoystickButton5))ShowVehicle(preview+1);
            else if(Down(KeyCode.C)||Down(KeyCode.JoystickButton3))AnglePreview();
            else if(Down(KeyCode.J)||Down(KeyCode.JoystickButton2))PaintPreview();
            else if(Down(KeyCode.M))Sound();
            else if(Down(KeyCode.Q))SetQuality(Quality+1);
        }

        // The selected vehicle stays parked on the current stage. Frame the car
        // to the right of the specification column in every aspect ratio.
        void GarageCamera()
        {
            var up=Vector3.up;
            float sway=.19f*Mathf.Sin(Clock*.37f);
            Vector3 eyeDir;
            if(GarageAngle==1)eyeDir=model.forward*6.48f-model.right*(3.84f+sway);
            else if(GarageAngle==2)eyeDir=model.right*(7.52f+sway)-model.forward*.65f;
            else eyeDir=-model.forward*6.15f+model.right*(4.22f+sway);
            float fit=1.093f*Mathf.Max(1,1.73f/View.aspect);
            var target=model.position+up*.70f;
            var eye=target+eyeDir*fit+up*(GarageAngle==2?.69f:1.04f);
            const float fov=33.8f;
            var look=(target-eye).normalized;
            var side=Vector3.Cross(up,look).normalized;
            float height=(target-eye).magnitude*Mathf.Tan(fov*.5f*Mathf.Deg2Rad);
            Rig.Frame(eye,target-side*(height*Mathf.Min(1.87f,View.aspect)*.331f)-up*(height*.183f),up,fov);
        }
    }
}
