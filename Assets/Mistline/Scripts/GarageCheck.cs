using System;
using System.Collections;
using System.IO;
using System.Collections.Generic;
using UnityEngine;

namespace Mistline
{
    public sealed partial class RuntimeCheck
    {
        void CheckRecordLocations()
        {
            var seen=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for(int i=0;i<VehicleSpec.Count;i++)
            foreach(bool gravel in new[]{false,true})
            for(int w=0;w<3;w++)
            {
                var car=VehicleSpec.At(i);
                var weather=new Conditions(w);
                var dir=weather.ForVehicle(gravel,car,game.RecordRoot);
                Require(!string.IsNullOrEmpty(dir)&&seen.Add(dir),"Distinct save folders");
                if(i!=0)continue;
                string expected=Path.Combine(game.RecordRoot,"Times");
                if(gravel)expected=Path.Combine(expected,"bayan");
                Require(dir==Path.Combine(expected,Conditions.Id[w]),"Legacy path");
            }
            Line("Records: "+seen.Count+" distinct locations, all six legacy paths unchanged");
        }
        void CheckArchive(VehicleSpec spec,RunBook current)
        {
            string dir=game.Weather.ForVehicle(game.Bayan,spec,game.RecordRoot);
            string format=game.Bayan?"MLG3":"MLG2";
            foreach(string file in new[]{"best.mlg","last.mlg"})
                using(var reader=new BinaryReader(File.OpenRead(Path.Combine(dir,file))))
                    Require(new string(reader.ReadChars(4))==format,"Archive signature");
            var copy=new RunBook(game.Route,dir);
            Require(string.IsNullOrEmpty(current.SaveError)&&copy.HasBest&&copy.HasLast&&copy.LastRanked&&
                copy.BestTime==current.BestTime&&copy.LastTime==current.LastTime&&
                copy.TryGhost(3,out var before)&&current.TryGhost(3,out var after)&&
                (before.position-after.position).magnitude<.002f,"Replay readback "+spec.Id);
            Line("Reload "+spec.Id+" "+format+" best + last OK");
        }

        IEnumerator CheckGarage()
        {
            for(int i=0;i<18;i++)yield return end;
            var original=game.Car.Book;
            Line($"v{Application.version} {game.CourseName} {game.Weather.Label} {SystemInfo.graphicsDeviceName} {Screen.width}x{Screen.height}");
            var mode=MistlineGame.Cli("-mistlineGarage");
            Require(game.Vehicle==VehicleSpec.Aster&&game.Phase==GamePhase.Start,"Garage entry");
            if(mode=="full")CheckRecordLocations();
            Capture("home");
            var books=new RunBook[VehicleSpec.Count];
            var paint=new int[VehicleSpec.Count];
            for(int index=0;index<VehicleSpec.Count;index++)
            {
                var spec=VehicleSpec.At(index);
                game.OpenGarage();game.ShowVehicle(index);
                Require(game.Preview==spec&&game.Phase==GamePhase.Garage,"Preview");
                for(int a=0;a<3;a++)
                {
                    for(int j=0;j<5;j++)yield return end;
                    Capture(spec.Id+"-"+a);
                    game.AnglePreview();
                }
                game.CloseGarage(true);
                for(int j=0;j<6;j++)yield return end;
                Require(game.Vehicle==spec&&game.ActiveBodyMatches&&game.Car.Spec==spec,"Active model and physics");
                Capture(spec.Id+"-selected");
                books[index]=game.Car.Book;
                for(int k=0;k<index;k++)Require(books[index]!=books[k],"Records must be separate");
                Require(!books[index].HasBest&&game.PaintIndex==spec.DefaultPaint,"Fresh vehicle");
                if(mode=="views")continue;
                game.TestStart(true);game.TestDt=1f/30;game.TestSteps=4;
                for(int i=0;i<39;i++)yield return end;
                game.TestSteps=1;
                Require(game.Car.Speed>5&&game.Car.Spec==spec,"Start from rest");
                game.OpenGarage();Require(game.Phase==GamePhase.Drive,"No swaps during a run");
                Capture(spec.Id+"-road");
                game.Rig.Choose(4);
                for(int i=0;i<10;i++)yield return end;
                Require(game.Rig.Inside,"Cockpit");
                Capture(spec.Id+"-cockpit");
                game.Rig.Choose(0);
                game.Home();
                game.OpenGarage();game.PaintPreview();game.CloseGarage(true);
                paint[index]=game.PaintIndex;
                game.OpenGarage();game.ShowVehicle(index+1);game.PaintPreview();game.CloseGarage(false);
                Require(game.ActiveBodyMatches&&game.PaintIndex==paint[index]&&game.Vehicle==spec,"Cancel");
                Require(game.Car.Book==books[index]&&!game.Car.Book.HasBest,"Autopilot isolation");
                game.TestStart(false);
                game.TestSteps=180;
                for(int i=0;i<340&&!game.Car.Finished;i++)yield return end;
                Require(game.Car.Finished&&game.Car.Book.NewBest&&books[index].HasBest&&books[index].HasLast,"Manual PB");
                if(mode=="full")CheckArchive(spec,books[index]);
                Line($"{spec.Name} {spec.DriveType} ranked {books[index].BestTime:F3} s");
                game.TestSteps=1;
                if(index==2)Capture("finish");
                game.Home();game.Playback(false);
                for(int i=0;i<8;i++)yield return end;
                Require(game.IsPlayback&&game.IsBestPlayback&&game.Car.Spec==spec,"Replay");
                game.Home();game.OpenGarage();game.ShowVehicle(index-1);game.CloseGarage(false);
                game.TestStart(false);DelayStart(game.Car,42);game.TestSteps=8;
                for(int i=0;i<21;i++)yield return end;
                game.TestSteps=1;
                for(int i=0;i<9;i++)yield return end;
                Require(game.Comparing&&game.GhostVisible&&Math.Abs(game.Pace.delta-1.4)<.05,"Matching PB after cancel");
                Capture(spec.Id+"-pb");
                game.Home();game.CycleWeather();yield return end;
                Require(game.Car.Book!=books[index]&&!game.Car.Book.HasBest,"Weather record isolation");
                game.CycleWeather();game.CycleWeather();
                game.ChooseDuel();
                for(int i=0;i<4;i++)yield return end;
                if(index==1)Capture("duel-entry");
                game.TestDuel(true);
                for(int i=0;i<15;i++)yield return end;
                Require(game.Versus&&!game.Eight&&game.Car.Spec==spec&&game.Match.Rival.Spec==VehicleSpec.Aster,"Duel bindings");
                game.Home();game.ChooseField();game.SelectFieldDifficulty(index%2==1);
                for(int i=0;i<4;i++)yield return end;
                if(index==3)Capture("grid-entry");
                game.BeginField(true);game.TestDt=.1f;
                for(int i=0;i<56;i++)yield return end;
                Require(game.Eight&&game.Field.Player.Car==game.Car&&game.Car.Spec==spec&&game.FieldVisible>0,"Grid bindings");
                Capture(spec.Id+"-grid");
                game.Home();game.TestDt=1f/30;
                Require(game.Car.Book==books[index]&&books[index].HasBest,"Race isolation");
            }
            if(mode!="views")
            {
                for(int i=VehicleSpec.Count-1;i>=0;i--)
                {
                    game.OpenGarage();game.ShowVehicle(i);
                    Require(game.PreviewBest==books[i].BestTime,"Garage best");
                    if(i==2)
                    {
                        game.AnglePreview();
                        for(int j=0;j<6;j++)yield return end;
                        Capture("best");
                    }
                    game.CloseGarage(true);
                    Require(game.PaintIndex==paint[i]&&game.Car.Book==books[i]&&game.Car.Book.HasBest,"Restore car book");
                    yield return end;
                }
                Require(game.Car.Book==original,"Restore original record");
                game.OpenGarage();game.ShowVehicle(2);game.CloseGarage(true);
                game.ChangeStage();
                for(int t=0;t<600&&game.Phase==GamePhase.Loading;t++)yield return end;
                Require(game.Phase==GamePhase.Start&&game.Car.Spec==VehicleSpec.Ridge&&!game.Car.Book.HasBest,"Stage record isolation");
                game.ChangeStage();
                for(int t=0;t<600&&game.Phase==GamePhase.Loading;t++)yield return end;
                Require(game.Phase==GamePhase.Start&&game.Car.Spec==VehicleSpec.Ridge&&game.Car.Book==books[2],"Return to route");
                Line("Four vehicles, driving, paint, PB, cancellation, playback, weather, duel, grid and stage change passed");
            }
        }
    }
}
