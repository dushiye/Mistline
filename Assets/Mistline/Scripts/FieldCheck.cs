using System;
using System.Collections;
using UnityEngine;

namespace Mistline
{
    // Run from an isolated desktop player with -mistlineCheck <dir> -mistlineField race.
    public sealed partial class RuntimeCheck
    {
        void CheckStandings(bool crash)
        {
            var f=game.Field;
            Require(game.Phase==GamePhase.Finish && f.Classified && f.Out==crash,"Classification");
            Require(!f.Player.Car.Ranked && f.Player.Car.Resets==0,"Field result cannot change time trials");
            Require(f.Hard==game.HardField&&f.Contacts<=f.FieldContacts,"Difficulty or contact count");
            Line($"Field {game.FieldLevel} / contacts {f.Contacts}/{f.FieldContacts}");
            int mask=0;
            bool retired=false;
            double last=0;
            for(int i=0;i<FieldRace.Count;i++)
            {
                var e=f.InPlace(i);
                mask|=1<<(e.Slot-1);
                if(!e.Retired)
                {
                    Require(!retired&&e.Car.Finished && e.Time>=last && e.Car.PassedGates==game.Route.Gates.Length,"Finish order");
                    last=e.Time;
                }
                else retired=true;
                Line($"P{i+1}   {e.Number:00}   grid {e.Slot}   {e.Status}   {e.Time:F3}s    {e.Metres:F2} m");
            }
            Require(mask==255&&f.InPlace(f.PlayerRank-1)==f.Player,"Eight unique grid slots");
            Require(!crash||f.Player.Status==FieldRace.State.Cliff,"DNF type");
        }
        IEnumerator CheckField()
        {
            for(int i=0;i<24;i++)yield return end;
            string mode=MistlineGame.Cli("-mistlineField");
            bool hard=MistlineGame.Cli("-mistlineHard")=="1";
            Line($"v{Application.version} {game.CourseName} {SystemInfo.graphicsDeviceName} {Screen.width}x{Screen.height}");
            Capture("00-menu");game.Help();yield return end;Capture("01-help");game.Help();
            game.ChooseField();
            Require(!game.HardField&&!game.Field.Hard,"First run must start on normal");
            int originalGrid=game.Field.InSlot(0).Number;
            float distance=game.Field.Player.Metres;
            game.SelectFieldDifficulty(true);
            Require(game.HardField&&game.Field.Hard&&game.Field.Player.Metres>distance&&
                    originalGrid==game.Field.InSlot(0).Number,"Change to hard without shuffling grid");
            game.SelectFieldDifficulty(false);
            Require(!game.HardField&&!game.Field.Hard&&game.Field.Player.Metres==distance,"Return to normal");
            game.SelectFieldDifficulty(hard);
            for(int i=0;i<20;i++)yield return end;
            Require(game.Eight&&game.FieldVisible==7&&game.Field.PlayerRank==8,"All seven grid models");
            Capture("02-grid");
            int first=game.Field.InSlot(0).Number;
            game.SelectFieldGrid(1);yield return end;
            Require(game.Field.InSlot(0).Number!=first,"Shuffle");
            game.SelectFieldGrid(-1);
            for(int i=0;i<3&&game.Weather.Index!=0;i++)game.CycleWeather();
            Require(game.HardField==hard&&game.Field.Hard==hard&&game.Field.InSlot(0).Number==first,"Grid or weather changed difficulty");
            Line($"Grid {game.FieldLevel} / player {game.Field.Player.Metres:F2} m / switching both ways passed");
            var book=game.Car.Book;
            var original=book.BestTime;
            game.BeginField(true);game.TestDt=.1f;
            for(int i=0;i<15;i++)yield return end;
            game.SelectFieldDifficulty(!hard);
            Require(game.Field.Hard==hard&&game.HardField==hard,"Countdown difficulty lock");
            Capture("03-countdown");
            Require(game.FieldVisible==7&&game.Phase==GamePhase.Countdown,"Countdown vehicles");
            for(int i=0;i<30&&game.Phase==GamePhase.Countdown;i++)yield return end;
            game.TestDt=1f/60;game.ToggleStandings();
            game.SelectFieldDifficulty(!hard);
            Require(game.FullStandings&&game.Field.Hard==hard&&game.HardField==hard,"Standings and difficulty lock");
            if(mode=="profile")
            {
                for(int sample=0;sample<2;sample++)
                {
                    game.Rig.Choose(sample==0?0:4);
                    for(int i=0;i<28;i++)yield return end;
                    var wall=new float[170];
                    int full=0;
                    for(int i=0;i<wall.Length;i++)
                    {
                        yield return end;
                        if(game.FieldVisible==7)full++;
                        wall[i]=Time.unscaledDeltaTime*1000f;
                    }
                    float sum=0;
                    foreach(float value in wall)sum+=value;
                    Array.Sort(wall);
                    Line($"Wet 8-car test Q{game.Quality} / view {sample} / all seven active {full}/{wall.Length} frames / {1000*wall.Length/sum:F2} fps / P95 {wall[161]:F2} ms");
                    Capture("04-perf-"+sample);
                    game.RestartLine();
                    game.TestDt=.1f;
                    for(int j=0;j<40&&game.Phase==GamePhase.Countdown;j++)yield return end;
                    game.TestDt=1f/60;game.ToggleStandings();
                }
                yield break;
            }
            for(int i=0;i<53;i++)yield return end;
            Capture("04-standings");
            game.Pause();float s=game.Field.At(3).Car.Distance;
            yield return end;yield return end;
            Require(s==game.Field.At(3).Car.Distance,"Rival moved on pause");
            Capture("05-paused");game.Resume();
            game.Rig.Choose(4);game.CycleWeather();
            Require(game.Weather.Index==0,"Weather lock");
            for(int i=0;i<23;i++)yield return end;
            Require(game.Lens.RearFeed,"Traffic mirror");Capture("06-cockpit");
            game.SwitchDemo();yield return end;
            Require(!game.DriverAid,"Player takeover");
            game.SwitchDemo();game.Rig.Choose(0);game.ToggleStandings();
            game.TestDt=1/30f;
            for(int i=0;i<55;i++)yield return end;
            Capture("07-chase");
            if(mode=="views")yield break;
            game.TestSteps=90;game.TestDt=.085f;
            for(int i=0;i<205&&game.Phase==GamePhase.Drive;i++)yield return end;
            Require(game.Phase==GamePhase.Finish,"End race");
            double start=Time.realtimeSinceStartupAsDouble;
            for(int i=0;i<1200&&!game.Field.Classified;i++)yield return end;
            Line($"Result calculation after crossing {Time.realtimeSinceStartupAsDouble-start:F2} seconds");
            yield return end;CheckStandings(false);Capture("08-results");
            Require(!book.HasLast&&book.BestTime==original,"Track records");
            game.TestSteps=1;game.TestDt=.1f;
            game.BeginField(false);
            Require(game.Field.PlayerRank==8&&game.Field.InSlot(0).Number!=first&&!game.Car.Falling,"Fresh heat");
            int newFirst=game.Field.InSlot(0).Number;
            game.RestartLine();
            Require(game.Field.InSlot(0).Number==newFirst&&game.Field.Completed==0&&game.Field.Hard==hard&&
                    game.Field.FieldContacts==0&&game.Field.Contacts==0,"Restart heat");
            if(game.Bayan)
            {
                for(int i=0;i<40&&game.Phase==GamePhase.Countdown;i++)yield return end;
                game.TestSteps=153;game.TestDt=1/30f;
                for(int i=0;i<125&&game.Car.Distance<3170&&!game.Car.Falling;i++)yield return end;
                Require(game.Car.Distance>=3170&&!game.Car.Falling,"Manual approach");
                game.TestSteps=1;game.TestCliffExit=true;
                for(int i=0;i<115&&!game.Car.Falling;i++)yield return end;
                Require(game.Field.Out&&game.Car.Falling,"DNF must be immediate");
                game.TestCliffExit=false;
                float exit=game.Field.Player.Metres;
                game.RequestRecovery();game.Car.Recover();
                Require(game.Car.Falling&&game.Car.Resets==0,"No manual rescue");
                for(int i=0;i<175&&game.Phase==GamePhase.Drive;i++)
                {
                    if(i==32||i==75)Capture("09-fall-"+i);
                    yield return end;
                }
                Require(game.Car.Resets==0&&game.Field.Player.Metres==exit,"No auto rescue");
                start=Time.realtimeSinceStartupAsDouble;
                for(int i=0;i<1150&&!game.Field.Classified;i++)yield return end;
                Line($"Result calculation after retirement {Time.realtimeSinceStartupAsDouble-start:F2} seconds");
                yield return end;CheckStandings(true);
                Capture("10-dnf");game.BeginField(false);
                Require(!game.Car.Falling&&game.Car.Resets==0&&game.Field.PlayerRank==8&&game.Field.Completed==0,"Restart after cliff");
            }
            game.Home();game.ChooseDuel();yield return end;
            Require(!game.Eight&&game.Versus&&game.FieldVisible==0&&!game.Car.CliffEliminates,"Return to duel");
            game.Home();game.Begin(false);yield return end;
            Require(!game.Eight&&!game.Versus&&!game.Car.CliffEliminates&&game.Car.Ranked&&game.Car.Book==book,"Solo rules restored");
            game.Home();game.ChangeStage();
            for(int i=0;i<320&&game.Phase==GamePhase.Loading;i++)yield return end;
            game.ChooseField();
            for(int i=0;i<8;i++)yield return end;
            Require(game.FieldVisible==7&&game.Field.Player.Car==game.Car,"Switch courses");
            Require(game.Field.Hard==hard&&game.HardField==hard,"Course change lost difficulty");
            Capture("11-other-course");
            Line("Grid, overtakes, classified finish, record isolation, restarts and mode changes passed");
        }
    }
}
