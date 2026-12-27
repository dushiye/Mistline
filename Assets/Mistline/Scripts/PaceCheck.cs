using System;
using System.Collections;
using UnityEngine;

namespace Mistline
{
    // An isolated standalone player. The reference is earned via normal driving
    // inputs in the in-memory book, never by changing the user's personal lap.
    public sealed partial class RuntimeCheck
    {
        void DelayStart(Drive car,int frames)
        {
            for(int i=0;i<frames;i++)car.Step(1f/30,0,0,0,true,game.Weather.Wet);
        }

        void CheckLive(string phase,int expected)
        {
            var c=game.Car;
            var p=game.Pace;
            Require(game.Comparing&&c.Ranked&&!game.DriverAid&&p.hasTime,phase+" comparison");
            Require(expected*p.metres>0&&expected*p.delta<0,phase+" relative times");
            Require(c.Book.TryGhost(c.Elapsed,out var f)&&Math.Abs(c.Distance-f.distance-p.metres)<.002f,
                    phase+" station on the same clock");
            Line($"{phase}  player {c.Distance:F2} m  PB {p.frame.distance:F2} m  lead {p.metres:F2} m  delta {p.delta:F3} s");
        }

        IEnumerator CheckPace()
        {
            for(int i=0;i<20;i++)yield return end;
            var car=game.Car;
            var book=car.Book;
            Line($"v{Application.version} {game.CourseName} {game.Weather.Label} {SystemInfo.graphicsDeviceName} {Screen.width}x{Screen.height}");
            Require(!book.HasBest&&!book.HasLast&&game.GhostEnabled,"Clean start");
            // Optional compatibility check. Only the explicitly supplied test
            // fixture is opened. The normal player save path is never consulted.
            if(MistlineGame.Cli("-mistlinePace")=="sample")
            {
                var sample=new RunBook(game.Route,System.IO.Path.Combine(folder,"sample"));
                Require(sample.HasBest,"Missing reference fixture");
                game.TestStart(false);car.Restart(sample);
                game.TestSteps=1;game.TestDt=1f/30;
                int visible=0;
                for(int i=1;i<=225;i++)
                {
                    yield return end;
                    Require(game.Comparing&&car.Ranked,"Saved reference");
                    if(game.GhostVisible)visible++;
                    if(i==118||i==138||i==154||i==180||i==221)
                    {
                        Line($"Fixture {car.Elapsed:F3} lead {game.Pace.metres:F2} m / delta {game.Pace.delta:F3} s");
                        Capture("sample-"+i);
                    }
                }
                Require(visible>0,"Reference never visible");
                Line($"Loaded PB {sample.BestTime:F3} s / visible {visible} frames");
                yield break;
            }
            Capture("00-menu");
            game.ToggleGhost();
            Require(game.GhostEnabled,"First run must not disable future comparisons");
            game.Begin(false);yield return end;
            Require(!game.Comparing&&!game.GhostVisible,"No reference on a first run");
            Capture("00-first");
            game.Home();

            var previous=new Drive(game.Route,book);
            DelayStart(previous,36);
            for(int k=0;k<60000&&!previous.Finished;k++)
            {
                Trial(game.Route,previous,out float g,out float b,out float s);
                previous.Step(1f/30,g,b,s,false,game.Weather.Wet);
            }
            Require(previous.Finished&&book.HasBest&&book.NewBest&&book.BestAtStart==0,"Reference run");
            float original=book.BestTime;
            Line($"First PB {original:F3} s");
            game.Home();yield return end;Capture("01-menu");
            game.Help();yield return end;Capture("01-help");game.Help();
            game.Begin(false);game.TestDt=1f/30;
            yield return end;Capture("02-ready");
            game.CycleWeather();yield return end;
            Require(!car.Book.HasBest&&car.Book!=book&&!game.Comparing,"Different weather book");
            game.CycleWeather();game.CycleWeather();yield return end;
            Require(car.Book==book&&book.BestTime==original,"Restore weather book");
            game.TestStart(false);
            game.TestSteps=1;
            yield return end;
            Require(game.Comparing&&!game.GhostVisible,"Close overlap must fade");
            game.TestSteps=12;
            for(int i=0;i<16;i++)yield return end;
            game.TestSteps=1;
            for(int i=0;i<13;i++)yield return end;
            CheckLive("Ahead",1);
            Require(Math.Abs(game.Pace.delta+1.2f)<.01f,"Early run delta");
            Capture("03-ahead");
            game.TestRear=true;
            for(int i=0;i<9;i++)yield return end;
            Require(game.GhostVisible,"Rear view");Capture("04-rear");
            game.TestRear=false;game.Rig.Cut();

            game.TestStart(false);DelayStart(car,49);
            game.TestSteps=8;
            for(int i=0;i<21;i++)yield return end;
            game.TestSteps=1;for(int i=0;i<9;i++)yield return end;
            CheckLive("Close",-1);Capture("04-close");
            // Run the same road 1.4 seconds later to see the reference just ahead.
            game.TestStart(false);DelayStart(car,78);
            game.TestSteps=9;
            for(int i=0;i<18;i++)yield return end;
            game.TestSteps=1;
            for(int i=0;i<26;i++)yield return end;
            CheckLive("Behind",-1);
            Require(Math.Abs(game.Pace.delta-1.4f)<.01f,"Delayed run delta");
            Require(game.GhostVisible,"Visible reference");
            Capture("05-chase");
            for(int i=1;i<=4;i++)
            {
                game.Rig.Choose(i);
                for(int j=0;j<8;j++)yield return end;
                Require(game.Comparing&&game.GhostVisible,"Visible reference in view "+i);
                Capture("06-view-"+i);
            }
            game.Rig.Choose(0);
            float paused=car.Elapsed;
            game.Pause();yield return end;
            Require(!game.Comparing&&car.Elapsed==paused,"Pause");Capture("07-pause");
            game.ToggleGhost();yield return end;
            Require(!game.GhostEnabled&&!game.GhostVisible&&car.Elapsed==paused,"Pause toggle");
            game.ToggleGhost();game.Resume();yield return end;
            CheckLive("Resumed",-1);
            game.ToggleGhost();yield return end;
            Require(!game.Comparing&&!game.GhostVisible&&car.Ranked,"G off");Capture("08-hidden");
            game.ToggleGhost();yield return end;
            CheckLive("Restored",-1);
            float old=game.Pace.delta;
            car.Recover();yield return end;
            CheckLive("Penalty",-1);
            Require(game.Pace.delta>old+2.95f,"Penalty in scored clock");
            Capture("09-penalty");
            if(MistlineGame.Cli("-mistlinePace")=="views")yield break;

            game.TestStart(false);DelayStart(car,1020);
            game.TestSteps=8;
            for(int i=0;i<30;i++)yield return end;
            CheckLive("Far",-1);
            Require(Mathf.Abs(game.Pace.metres)>220&&!game.GhostVisible,"Far reference");
            Capture("10-far");
            game.TestSteps=165;
            for(int i=0;i<320&&!game.Pace.finished&&!car.Finished;i++)yield return end;
            Require(game.Comparing&&game.Pace.finished&&!game.GhostVisible&&
                    Math.Abs(game.Pace.frame.distance-game.Route.Length)<.01f,"PB crossed before player");
            game.TestSteps=1;
            for(int i=0;i<10;i++)yield return end;
            Capture("11-pb-finished");
            game.TestSteps=165;
            for(int i=0;i<32&&!car.Finished;i++)yield return end;
            Require(car.Finished&&!book.NewBest&&book.BestTime==original&&book.LastTime>original&&
                    !game.Comparing&&book.BestAtStart==original,"Slower time must not replace the PB");
            Capture("12-slower");
            game.TestStart(false);
            for(int i=0;i<330&&!car.Finished;i++)yield return end;
            Require(car.Finished&&book.NewBest&&book.BestTime<original&&book.BestAtStart==original,"New PB and previous time");
            Line($"New PB {book.BestTime:F3} s / improved {original-book.BestTime:F3} s");
            Capture("13-record");

            game.TestSteps=1;game.TestStart(false);
            for(int i=0;i<95;i++)yield return end;
            Require(game.Comparing&&Math.Abs(game.Pace.metres)<.02f&&Math.Abs(game.Pace.delta)<.02f,"New PB used after restart");
            Capture("14-level");
            game.CycleWeather();yield return end;
            Require(!car.Ranked&&!game.Comparing&&!game.GhostVisible,"Weather changed mid-run");
            game.ToggleGhost();Require(game.GhostEnabled,"Practice toggle isolation");
            game.Home();game.CycleWeather();game.CycleWeather();
            game.TestStart(false);yield return end;
            Require(game.Comparing,"Restored after weather change");
            game.SwitchDemo();yield return end;
            Require(!game.Comparing&&!game.GhostVisible&&!car.Ranked,"Autopilot");
            game.SwitchDemo();yield return end;Require(!game.Comparing,"Unranked takeover");
            game.Home();game.Playback(false);yield return end;
            Require(game.IsPlayback&&!game.Comparing&&!game.GhostVisible,"Replay");
            game.Home();game.Explore();game.BeginPractice();yield return end;
            Require(!game.Comparing&&!car.Ranked,"Practice");
            game.Home();game.TestDuel(false);yield return end;
            Require(game.Versus&&!game.Comparing&&!game.GhostVisible,"Duel");
            game.Home();game.ChooseField();game.SelectFieldDifficulty(true);game.BeginField(false);
            game.TestDt=.1f;
            for(int i=0;i<38;i++)yield return end;
            Require(game.Phase==GamePhase.Drive&&game.Eight&&!game.Comparing&&!game.GhostVisible,"Eight cars");
            game.ToggleGhost();Require(game.GhostEnabled,"Race toggle isolation");
            game.Home();game.ChangeStage();
            for(int i=0;i<400&&game.Phase==GamePhase.Loading;i++)yield return end;
            Require(game.Phase==GamePhase.Start&&!game.Car.Book.HasBest&&game.Car.Book!=book,"Another stage");
            game.ChangeStage();
            for(int i=0;i<400&&game.Phase==GamePhase.Loading;i++)yield return end;
            Require(game.Phase==GamePhase.Start&&game.Car.Book==book&&book.BestTime<original,"PB restored after stage change");
            Line("Scored clock, map, chase, rear, cockpit, toggle, pause, recovery, finish, restart and mode isolation passed");
        }
    }
}
