using System.Collections;
using UnityEngine;

namespace Mistline
{
    // Invoked only by -mistlineCheck <dir> -mistlineCourse bayan.
    // Exercises the shipping UI and fixed stepper in a memory-only game.
    public sealed partial class RuntimeCheck
    {
        IEnumerator CheckBayan()
        {
            for(int i=0;i<35;i++)yield return end;
            var route=game.Route;
            Line($"{SystemInfo.graphicsDeviceName} / {SystemInfo.graphicsDeviceType} / Unity {Application.unityVersion}");
            Require(route.IsBayan&&route.Turns.Length==51&&route.Gates.Length==20&&route.TerrainHeight!=null,"Grassland load");
            Line($"Bayan | {route.Length:F2} m | {route.Turns.Length} bends | {route.Gates.Length} gates");
            foreach(var shader in Resources.FindObjectsOfTypeAll<Shader>())
                if(shader.name.Contains("Mistline/"))Require(shader.isSupported,shader.name);
            Capture("00-menu");
            game.Help();yield return end;Capture("01-keys");game.Help();
            game.Explore();for(int i=0;i<21;i++)yield return end;
            Capture("02-cliff");
            game.SetQuality(2,false);game.SuppressUi=true;
            for(int i=0;i<14;i++)yield return end;
            Capture("02-photo",true,1920);
            game.SuppressUi=false;game.BeginPractice();yield return end;
            Require(game.InPractice&&!game.Car.Ranked&&game.Car.Distance>=3100,"Cliff practice");
            game.Home();game.ChooseDuel();for(int i=0;i<19;i++)yield return end;
            Require(game.Versus&&game.Match.Rival!=null,"Rival");
            Capture("03-duel-grid");
            game.Home();game.TestSeek(3231,0,1);
            for(int i=0;i<25;i++)yield return end;
            Capture("04-duel-cliff");
            game.Home();
            while(game.Weather.Index!=0)game.CycleWeather();
            game.TestSeek(3198,13,1);
            for(int i=0;i<36;i++)yield return end;
            Capture("05-duel-rain-cabin");
            game.Home();game.SetQuality(1,false);
            game.TestStart(false);
            game.TestDt=1/30f;game.TestSteps=66;
            for(int frame=0;frame<220&&game.Car.Distance<3175;frame++)yield return end;
            var d=game.Car;
            Line($"Leaving road from {d.Distance:F1} m, {d.Speed*3.6f:F1} km/h");
            Require(d.Distance>=3175&&!d.Falling&&d.Resets==0,"approach");
            int gates=d.PassedGates;
            game.Rig.Choose(4);
            game.TestSteps=1;game.TestCliffExit=true;
            for(int i=0;i<100&&!d.Falling;i++)yield return end;
            game.TestCliffExit=false;
            Require(d.Falling,"Departing through the right edge");
            float departure=d.Distance;
            float t=d.Elapsed;
            int impacts=0;
            float minY=1;
            for(int i=0;i<170&&d.Falling;i++)
            {
                if(i==0||i==12||i==26||i==42||i==65||i==90||i==115)Capture($"06-fall-{i:000}");
                if(i==45)
                {
                    game.Pause();float time=d.FallTime;
                    yield return end;yield return end;
                    Require(d.FallTime==time,"Pause in flight");
                    game.Resume();
                }
                var eye=game.View.transform.position;
                float ground=route.TerrainHeight(eye.x,eye.z);
                Require(eye.y>=ground-.05f&&!game.Rig.Inside,"Flight camera");
                Require(d.PassedGates==gates&&Mathf.Abs(d.Distance-departure)<.001f,"Flight advanced the course");
                minY=Mathf.Min(minY,d.FallUp.y);
                impacts=Mathf.Max(impacts,d.RockImpacts);
                yield return end;
            }
            Line($"Cliff at {departure:F2} m | min roof normal {minY:F3} | {impacts} impacts | resets {d.Resets} | penalty {d.Penalty:F2}s");
            Require(!d.Falling&&d.Resets==1&&d.Distance<departure&&d.Penalty==3,"automatic rescue");
            Require(minY<-.70f&&impacts>0,"Roof rollover and terrain collision");
            yield return end;Capture("07-return");
            game.Rig.Choose(0);
            game.TestSteps=143;
            for(int i=0;i<208&&!d.Finished;i++)yield return end;
            game.TestSteps=1;
            Line($"Wet manual trial {d.Distance:F2} m | {d.PassedGates} gates | time {d.Elapsed:F3} | rescues {d.Resets}");
            Require(d.Finished&&d.PassedGates==20&&d.Book.HasLast&&d.Book.HasBest&&d.Resets==1,"manual finish after rescue");
            Capture("08-splits");
            Require(d.Book.TryLastGhost(t+1.2f,out var air)&&air.falling&&air.position.y<d.Road.pos.y+100,"free-pose replay");
            game.Playback(true);
            game.SeekReplay(t-.5f);
            for(int i=0;i<60&&game.PlaybackTime<t+.91f;i++)yield return end;
            Require(game.IsPlayback&&game.PlaySample.falling,"crash recorded");
            Capture("09-replay");
            game.TestDt=1/60f;game.Home();
            var record=d.Book;
            game.CycleWeather();
            Require(!game.Car.Book.HasBest,"Weather isolation");
            game.ChangeStage();
            for(int i=0;i<300&&game.Phase==GamePhase.Loading;i++)yield return end;
            Require(!game.Bayan&&game.TreeCount>100000&&game.Phase==GamePhase.Start&&!game.Car.Book.HasBest,"original pass load");
            for(int i=0;i<24;i++)yield return end;
            Capture("10-wuling");
            game.TestSeek(640,0,1);
            for(int i=0;i<17;i++)yield return end;
            Capture("11-wuling-duel");
            game.Rig.Choose(4);
            for(int i=0;i<4;i++)yield return end;
            Require(game.Rig.Inside&&game.Lens.RearFeed,"Rebuild Wuling mirror after course change");
            game.Home();game.ChangeStage();
            for(int i=0;i<300&&game.Phase==GamePhase.Loading;i++)yield return end;
            Require(game.Bayan&&game.Route.TerrainHeight!=null&&game.Phase==GamePhase.Start,"Reload grassland");
            while(game.Weather.Index!=0)game.CycleWeather();
            Require(game.Car.Book==record&&record.HasBest,"Per-stage book");
            game.Home();game.TestSeek(4124,0,2);
            for(int i=0;i<28;i++)yield return end;
            Capture("12-return-duel");
            game.Rig.Choose(4);
            for(int i=0;i<4;i++)yield return end;
            Require(game.Rig.Inside&&game.Lens.RearFeed,"Rebuild grassland mirror after course change");
            game.Home();game.SwitchFilm();
            game.TestDt=.25f;game.TestSteps=9;
            for(int i=0;i<280&&!game.Car.Finished;i++)yield return end;
            Require(game.Car.Finished&&game.Car.Resets==0&&game.Car.Hits==0&&game.Car.Book==record,"wet film run");
            Line("Full input trial, flight, recovery, replay, route switching, weather, duel and film passed");
        }
    }
}
