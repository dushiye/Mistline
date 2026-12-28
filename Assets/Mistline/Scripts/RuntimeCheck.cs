// Opt in from a built desktop player with -mistlineCheck <empty output folder>.
// No player records or saved preferences are touched. Uses the gameplay renderer and normal UI.
using System;
using System.Collections;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using Object=UnityEngine.Object;

namespace Mistline
{
    public sealed partial class RuntimeCheck
    {
        readonly MistlineGame game;
        readonly WaitForEndOfFrame end=new WaitForEndOfFrame();
        readonly StringBuilder report=new StringBuilder();
        int errors;
        readonly string folder;
        public RuntimeCheck(MistlineGame owner){game=owner;folder=owner.TestFolder;}
        void Line(string text){report.AppendLine(text);Debug.Log("MIST_TEST "+text);}
        void Log(string message,string stack,LogType type)
        {
            if(type==LogType.Error||type==LogType.Exception||type==LogType.Assert)
            {
                if(++errors<=12)report.AppendLine(message+"\n"+stack);
            }
        }
        void Require(bool value,string reason)
        {
            if(!value)throw new InvalidOperationException(reason);
        }
        public IEnumerator Run()
        {
            Application.logMessageReceived+=Log;
            string scouting=MistlineGame.Cli("-mistlineScout");
            string timing=MistlineGame.Cli("-mistlineProfile");
            var job=!String.IsNullOrEmpty(MistlineGame.Cli("-mistlineGarage"))?CheckGarage():
                !String.IsNullOrEmpty(MistlineGame.Cli("-mistlinePace"))?CheckPace():
                !String.IsNullOrEmpty(MistlineGame.Cli("-mistlineField"))?CheckField():
                MistlineGame.Cli("-mistlineDuel")=="1"?CheckDuel():
                MistlineGame.Cli("-mistlineSustain")=="1"?Endurance():
                !String.IsNullOrEmpty(timing)?Profile(timing):
                !String.IsNullOrEmpty(scouting)?Scout(scouting):
                !String.IsNullOrEmpty(MistlineGame.Cli("-mistlineReel")) ? Reel() : game.Bayan?CheckBayan():Verify();
            bool success=true;
            for(;;)
            {
                object instruction;
                try
                {
                    if(!job.MoveNext())break;
                    instruction=job.Current;
                }
                catch(Exception ex)
                {
                    success=false;Debug.LogException(ex);break;
                }
                yield return instruction;
                if(errors>10){success=false;break;}
            }
            if(job is IDisposable disposable)disposable.Dispose();
            Application.logMessageReceived-=Log;
            success&=errors==0;
            Line(success?"PASS":"FAIL");
            try{File.WriteAllText(Path.Combine(folder,"report.txt"),report.ToString());}
            finally{Application.Quit(success?0:4);}
        }
        // Render every step at the normal 60 Hz target from green to finish.
        // Player time never substitutes for wall time in the frame statistics.
        IEnumerator Endurance()
        {
            game.Home();game.SetQuality(1,false);
            while(game.Weather.Index!=0)game.CycleWeather();
            game.TestDt=1f/60;game.TestSteps=1;
            game.Rig.Choose(0);game.ChooseDuel();
            int.TryParse(MistlineGame.Cli("-mistlineGate"),out int goal);
            goal=Mathf.Clamp(goal,0,game.Route.Gates.Length);
            if(goal>1)
            {
                float from=game.Route.Gates[goal-2];
                game.TestSeek((int)from-57,0,1);
                while(game.Car.Distance<from) {
                    if(InCabin(game.Car.Distance)!=(game.Rig.Mode==4))game.Rig.ToggleCabin();
                    yield return end;
                }
            }
            else
            {
                for(int i=0;i<92;i++)yield return end;
                game.BeginDuel(true);
                while(game.Phase==GamePhase.Countdown)yield return end;
            }
            Line($"{SystemInfo.graphicsDeviceName} / {SystemInfo.graphicsDeviceType} / {Screen.width}x{Screen.height} / Unity {Application.unityVersion} / wet / duel / chase + cockpit / Q1 / 60 fps cap");
            int capacity=60*(game.Bayan?720:520);
            var elapsed=new double[capacity];
            double t0=Time.realtimeSinceStartupAsDouble,t=t0,window=t0;
            int count=0,gate=game.Car.PassedGates,startFrame=0,slow=0,focus=0,cabin=0;
            double sum=0,max=0;
            int inFocus=0,cockpit=0;
            var details=new StringBuilder(32000);
            details.AppendLine("frame,station_m,mean_fps,maximum_ms,focused_frames,cockpit_frames");
            while(!game.Car.Finished&&count<capacity)
            {
                float current=game.Car.Distance;
                bool seats=InCabin(current);
                if(seats!=(game.Rig.Mode==4))game.Rig.ToggleCabin();
                yield return end;
                double now=Time.realtimeSinceStartupAsDouble;
                elapsed[count]=(now-t)*1000;
                if(elapsed[count]>33.334)slow++;
                if(Application.isFocused)focus++;
                if(game.Rig.Inside&&game.Lens.RearFeed)cabin++;
                sum+=elapsed[count];max=Math.Max(max,elapsed[count]);
                if(Application.isFocused)inFocus++;
                if(game.Rig.Inside)cockpit++;
                t=now;count++;
                if(count%60==0)
                {
                    details.AppendLine(FormattableString.Invariant($"{count},{game.Car.Distance:F3},{60000/sum:F2},{max:F2},{inFocus},{cockpit}"));
                    sum=max=0;inFocus=cockpit=0;
                }
                if(game.Car.PassedGates>gate)
                {
                    gate=game.Car.PassedGates;
                    Line(FormattableString.Invariant($"Gate {gate,2}   {game.Car.Distance,7:F2} m   {(count-startFrame)/(t-window):F2} fps   {count-startFrame} frames"));
                    window=t;startFrame=count;
                    if(goal>0&&gate==goal)break;
                }
            }
            File.WriteAllText(Path.Combine(folder,"segments.csv"),details.ToString());
            if(goal==0)Require(gate==game.Route.Gates.Length&&game.Car.Finished&&game.Phase==GamePhase.Finish&&cabin>3000,"Continuous duel failed");
            else Require(gate==goal&&count>0,"Did not reach selected gate");
            Array.Sort(elapsed,0,count);
            Line(FormattableString.Invariant($"Duel {MistlineGame.RawTime(game.Car):F3} s. Rendered {count} frames in {t-t0:F3} s. {count/(t-t0):F2} fps. Median {elapsed[count/2]:F2} ms / p95 {elapsed[count*95/100]:F2} ms / p99 {elapsed[count*99/100]:F2} ms. Over 33.33 ms: {slow}. In focus: {focus}. Dashboard and mirror: {cabin}."));
            for(int i=0;i<80;i++)yield return end;
            Capture(goal==0?"finish":"gate-"+goal);
        }
        static bool InCabin(float s)=>(s>400&&s<942)||(s>=1880&&s<2310)||
                                    (s>3410&&s<3950)||(s>4670&&s<5320)||
                                    (s>6250&&s<7310)||(s>8370&&s<9350);
        // A warm, moving sample at each location, using the same car, HUD, renderer
        // and frame cap as normal play. No pixel readback inside the timed windows.
        IEnumerator Profile(string levels)
        {
            const int settle=34,frames=120;
            if(game.Bayan&&MistlineGame.Cli("-mistlineWeather")=="rain")
                while(game.Weather.Index!=0)game.CycleWeather();
            bool cockpit=MistlineGame.Cli("-mistlineCabin")=="1",two=MistlineGame.Cli("-mistlineTwo")=="1";
            Line($"{SystemInfo.graphicsDeviceName} / {SystemInfo.graphicsDeviceType} / {Screen.width}x{Screen.height} / Unity {Application.unityVersion} / {game.Weather.Label} / {(cockpit?"cockpit":"chase")} / {(two?"duel":"solo")} / 60 fps cap");
            var dt=new double[frames];
            game.TestDt=1f/60;game.TestSteps=1;
            foreach(var token in levels.Split(','))
            {
                if(!int.TryParse(token,out int quality)||quality<0||quality>2)continue;
                game.SetQuality(quality,false);
                foreach(var s in game.Bayan?new[]{5,550,1545,3210,4185,5780,7015,7860,9690}:new[]{0,595,1496,2064,3741,4989,5772})
                {
                    game.TestSeek(s,cockpit?13:0,two?1:-1);
                    for(int i=0;i<settle;i++)yield return end;
                    double begin=Time.realtimeSinceStartupAsDouble,t=begin;
                    int active=0;
                    for(int i=0;i<frames;i++)
                    {
                        yield return end;
                        double next=Time.realtimeSinceStartupAsDouble;
                        dt[i]=1000*(next-t);t=next;
                        if(Application.isFocused)active++;
                    }
                    Array.Sort(dt);
                    Require(t>begin&&game.Car.Distance>s,"Timed drive stalled");
                    Line(FormattableString.Invariant($"Q{quality}  {s,4} m   {frames} frames   {frames/(t-begin),5:F1} fps   median {dt[frames/2],5:F2} ms   p95 {dt[frames*95/100-1],5:F2} ms   max {dt[frames-1],6:F2} ms   focus {active}/{frames}"));
                }
            }
        }
        // A separate, low-speed feedback controller exercises normal steering,
        // transmission, recording and ghost playback with no writes to disk.
        public static void Trial(Stage stage, Drive d, out float gas, out float stop, out float steer)
        {
            double angle=Math.Atan2(Vector3.Dot(d.Velocity,d.Road.right),Math.Max(1,Vector3.Dot(d.Velocity,d.Road.forward)));
            double k=stage.At(d.Distance+3f).curvature-.235*angle-.02*d.Lateral;
            double limit=d.Spec.LockAt(Math.Abs(d.Speed));
            gas=Mathf.Clamp01(((stage.IsBayan?10.4f:12f)-d.Speed)*.5f);
            stop=0;steer=(float)(Math.Atan(d.Spec.Wheelbase*k)/limit);
        }
        void Capture(string name,bool photo=false,int width=2560)
        {
            var tex=photo?game.Lens.Photograph(width):ScreenCapture.CaptureScreenshotAsTexture();
            Require(tex,"No frame available for "+name);
            try
            {
                File.WriteAllBytes(Path.Combine(folder,name+".png"),tex.EncodeToPNG());
                Line("frame "+name+" "+tex.width+"x"+tex.height);
            }
            finally{Object.Destroy(tex);}
        }
        IEnumerator Scout(string shots)
        {
            game.SetQuality(2,false);game.SuppressUi=true;
            foreach(var spec in shots.Split(','))
            {
                string[] ui=spec.Split(':');
                if(ui.Length<2||!float.TryParse(ui[0],NumberStyles.Float,CultureInfo.InvariantCulture,out float station))continue;
                game.TestStation=Mathf.Clamp(station,0,game.Route.Length);
                game.TestView=ui[1];
                if(ui.Length>2 && int.TryParse(ui[2],out int next))
                    for(int i=0;i<3 && game.Weather.Index!=next;i++)game.CycleWeather();
                for(int j=0;j<25;j++)yield return end;
                Capture("view-"+spec.Replace(':','-'));
            }
        }
        IEnumerator Verify()
        {
            for(int i=0;i<26;i++)yield return end;
            Line($"{SystemInfo.graphicsDeviceName} / {SystemInfo.graphicsDeviceType} / Unity {Application.unityVersion} / {QualitySettings.activeColorSpace}");
            Line($"Stage {game.Route.Length:F2} m | {game.Route.Turns.Length} corners | {game.Route.Gates.Length} gates | {game.TreeCount} forest instances");
            Require(game.Phase==GamePhase.Start && game.Route.Length>5890 && game.TreeCount>100000,"Stage did not load");
            foreach (var shader in Resources.FindObjectsOfTypeAll<Shader>())
                if (shader.name.Contains("Mistline/"))
                {
                    Require(shader.isSupported,"Unsupported shader: "+shader.name);
                    Line("shader "+shader.name);
                }
            Capture("01-menu");
            game.Help();yield return end;yield return end;Capture("02-controls");game.Help();
            game.Explore();
            game.SetQuality(2,false);
            for(int i=0;i<24;i++)yield return end;
            Capture("02-vista");Capture("scenery-633-vista",true,3840);
            game.NextPaint();yield return end;Capture("02-silver");
            for(int c=1;c<CarVisual.Finishes.Length;c++)game.NextPaint();
            game.Explore(1);
            for(int i=0;i<12;i++)yield return end;
            Capture("scenery-633-spur",true);
            game.Photo();yield return end;game.Photo();yield return end;
            Require(game.Phase==GamePhase.Lookout,"Return to lookout");
            game.BeginPractice();yield return end;
            Require(!game.Car.Ranked&&game.Car.Distance>512&&game.Car.PassedGates==1,"Practice sector entry");
            game.Home();game.SwitchFilm();yield return end;
            Require(game.Cinema&&game.DriverAid&&game.HideHud,"Film mode from home");
            game.SwitchDemo();
            Require(!game.Cinema&&!game.DriverAid&&!game.HideHud,"Taking over should restore chase");
            game.SetQuality(1,false);game.Home();
            game.Begin(false);yield return end;yield return end;Capture("03-countdown");
            Require(game.Car.Ranked,"Manual mode must be ranked");
            game.SwitchDemo();Require(!game.Car.Ranked,"Takeover eligible for record");
            game.TestStart();
            for(int i=0;i<45;i++)yield return end;
            var start=Time.realtimeSinceStartupAsDouble;
            const int frames=120;
            for(int i=0;i<frames;i++)yield return end;
            double real=Time.realtimeSinceStartupAsDouble-start;
            Line($"First straight at Q1 over {frames} player frames, cap 60: {frames/real:F2} fps in {real:F3} seconds.");
            game.TestDt=1f/30;
            for(int i=0;i<103;i++)yield return end;
            Capture("04-chase");
            game.Pause();float t=game.Car.Elapsed;
            yield return end;yield return end;Capture("05-pause");
            Require(game.Car.Elapsed==t,"Race clock advanced on pause");
            game.Resume();game.Photo();
            for(int i=0;i<6;i++)yield return end;
            Capture("06-photography"); Capture("06-photograph",true);
            Require(game.Car.Elapsed==t,"Race clock advanced in photo mode");
            game.Photo();
            for(int i=1;i<5;i++)
            {
                game.Rig.Choose(i);
                for(int j=0;j<12;j++)yield return end;
                Capture("07-camera-"+i);
                if(i==4)
                {
                    Require(game.Rig.Inside,"Driver view did not initialize");
                    Capture("cabin",true);
                    game.Rig.ToggleCabin();yield return end;
                    Require(!game.Rig.Inside&&game.Rig.Mode==3,"Driver view return");
                }
            }
            game.Rig.Choose(0);
            game.SwitchFilm();
            Require(game.Cinema&&game.DriverAid,"Follow camera in demo");
            game.TestDt=.25f;game.TestSteps=8;
            for(int i=0;i<250&&!game.Car.Finished;i++)
            {
                yield return end;
                Require(!float.IsNaN(game.View.transform.position.sqrMagnitude)&&!float.IsInfinity(game.View.transform.position.sqrMagnitude),"Non-finite camera position");
                if(game.Car.Distance>=3734&&game.Car.Distance<=3820)Capture("08-race-gallery");
            }
            yield return end;yield return end;
            var car=game.Car;
            Line($"Wet demo | {car.Distance:F2} m | {car.Elapsed:F3} s | {car.PassedGates} gates | {car.Hits} impacts | {car.Penalty:F2} penalty");
            Require(car.Finished&&game.Phase==GamePhase.Finish&&car.PassedGates==game.Route.Gates.Length&&car.Hits==0,"Full rain run");
            Require(!car.Book.HasBest&&!car.Book.HasLast,"Demo wrote a player time");
            Capture("09-finish");
            game.Home();game.TestStart(false);
            game.TestDt=1f/30f;game.TestSteps=150;
            for(int i=0;i<170&&!game.Car.Finished;i++)yield return end;
            Require(car.Finished&&car.Book.HasLast&&car.Book.HasBest&&car.Book.NewBest&&car.Hits==0,"Eligible non-demo input failed");
            Line($"Control trial | {car.Elapsed:F3} s | {car.PassedGates} gates | {car.Hits} impacts | in-memory best");
            Capture("10-record");
            game.TestSteps=1;game.TestDt=1f/30;
            game.Playback(false);
            for(int j=0;j<58;j++)yield return end;
            Require(game.IsPlayback&&game.PlaySample.distance>2f,"Best playback");
            Capture("11-replay");
            game.SwitchFilm();
            Require(game.Cinema&&game.IsPlayback,"Film mode in replay");
            game.Pause();game.Photo();yield return end;
            game.Photo();game.Resume();yield return end;
            Require(game.IsPlayback,"Playback state lost in photo mode");
            game.Home();game.TestStart(false);
            for(int j=0;j<68;j++)yield return end;
            car.Recover();
            for(int j=0;j<37;j++)yield return end;
            Capture("12-ghost");
            game.Home();
            game.TestSteps=1;game.TestDt=1f/60;
            game.SetQuality(2,false);
            game.SuppressUi=true;
            game.TestSeek(2033,13);
            for(int j=0;j<121;j++)yield return end;
            Capture("cabin-falls",true);
            game.TestSeek(610,13);
            for(int j=0;j<57;j++)yield return end;
            Capture("cabin-crossing",true);
            game.Home();
            foreach(var place in new[]{"58:hero","3757:chase","20:valley","635:valley","1545:nose","825:chase","2090:waterfall","2078:chase","5038:hero","5750:chase","1500:aerial"})
            {
                var parts=place.Split(':');
                game.TestStation=Int32.Parse(parts[0]);game.TestView=parts[1];
                for(int j=0;j<23;j++)yield return end;
                Capture("scenery-"+place.Replace(':','-'),true);
            }
            game.TestStation=58;game.TestView="hero";
            for(int i=0;i<3;i++)
            {
                game.CycleWeather();
                for(int j=0;j<22;j++)yield return end;
                Capture("weather-"+Conditions.Id[game.Weather.Index]);
            }
            Require(game.Weather.Index==0,"Weather cycle failed");
            game.SetQuality(0,false);
            for(int j=0;j<10;j++)yield return end;
            Capture("quality-0");
            game.TestView="";game.SuppressUi=false;game.Home();
            game.Begin(false);
            car.Step(.22f,1,0,0,false,1);
            Require(car.Speed>0&&car.Ranked,"Throttle test");
            car.Recover();Require(car.Resets==1&&car.Penalty>=3,"Recovery test");
            game.CycleWeather();Require(!car.Book.HasBest,"Weather switch did not change book");
            Line("Loaded all weather and detail modes, ran camera, countdown, pause, recovery, photo, steering and record checks.");
            game.Home();game.CycleWeather();game.CycleWeather();
            var challenge=CheckDuel();
            while(challenge.MoveNext())yield return challenge.Current;
        }
        IEnumerator CheckDuel()
        {
            game.Home();game.SetQuality(1,false);
            game.Rig.Choose(0);
            game.TestDt=1f/30;game.TestSteps=1;
            var book=game.Car.Book;
            float best=book.BestTime,last=book.LastTime;
            game.ChooseDuel(1);
            for(int j=0;j<35;j++)yield return end;
            Require(game.Phase==GamePhase.DuelEntry&&game.DuelLevel==2&&!game.Car.Ranked,"Challenger menu");
            Require(game.Car.Lateral>1f&&game.Match.Rival.Lateral< -1f,"Starting lanes");
            Capture("duel-01-grid");Capture("duel-grid-photo",true);
            game.ChooseDuel(-1);game.CycleWeather();game.CycleWeather();game.CycleWeather();
            Require(game.Car.Book==book&&game.DuelLevel==1,"Select difficulty and weather");
            game.BeginDuel(false);
            for(int j=0;j<15;j++)yield return end;
            Capture("duel-02-countdown");
            game.TestDuel();game.CycleWeather();
            Require(game.Car.Book==book&&game.Weather.Index==0,"Mid-race weather changed");
            game.TestDuel();
            for(int j=0;j<94;j++)yield return end;
            Require(game.Car.Speed>7&&game.Match.Rival.Speed>7,"One car did not start");
            Capture("duel-03-chase");Capture("duel-03-road",true);
            game.Pause();float t=game.Car.Elapsed,u=game.Match.Rival.Elapsed;
            for(int j=0;j<4;j++)yield return end;
            Require(t==game.Car.Elapsed&&u==game.Match.Rival.Elapsed,"Duel clock advanced while paused");
            game.Photo();yield return end;game.Photo();game.Resume();
            game.SwitchFilm();
            for(int j=0;j<50;j++)yield return end;
            Require(game.Cinema&&game.Versus,"Duel film");
            Capture("duel-04-tracking");
            game.SwitchDemo();yield return end;
            Require(!game.Cinema&&!game.DriverAid&&!game.HideHud&&game.Versus,"Duel takeover");
            game.Car.Recover();yield return end;
            Require(game.Car.Resets==1,"Recovery");
            game.RestartLine();yield return end;
            Require(game.Versus&&game.Car.Resets==0&&game.Match.Rival.Distance<.1f,"Duel restart");
            game.TestDuel();
            game.TestDt=.25f;game.TestSteps=9;
            int changes=0;bool ahead=game.Leading;
            for(int i=0;i<245&&!game.Car.Finished;i++)
            {
                yield return end;
                if(game.Leading!=ahead){changes++;ahead=!ahead;}
                float norm=game.Match.Rival.Position.sqrMagnitude;
                Require(!float.IsNaN(norm)&&!float.IsInfinity(norm),"Bad rival pose");
            }
            Require(game.Car.Finished&&game.Phase==GamePhase.Finish&&game.Car.PassedGates==13,"Double run not completed");
            Line($"Duel / rain / level {game.DuelLevel} | driver {MistlineGame.RawTime(game.Car):F3} s | rival at {game.Match.Rival.Distance:F2} m | {changes} lead changes sampled | {game.Match.Contacts} contacts");
            float final=game.Car.Elapsed;
            game.TestSteps=1;game.TestDt=1f/30;
            for(int j=0;j<44;j++)yield return end;
            Capture("duel-05-finish");
            Require(game.Car.Elapsed==final&&game.Leading==game.Match.PlayerWon,"Post-finish coast changed result");
            game.TestDuel(false);
            game.TestSteps=110;
            for(int j=0;j<175&&!game.Car.Finished;j++)yield return end;
            Require(game.Car.Finished&&game.Match.Rival.Finished&&!game.Match.PlayerWon,"Trailing driver did not finish");
            Capture("duel-06-second");
            Require(!game.Car.Ranked&&game.Car.Book==book&&book.BestTime==best&&book.LastTime==last,"Duel overwrote the solo leaderboard");
            game.TestSteps=1;
            game.TestSeek(0,13,1);game.TestDt=1f/30f;
            for(int j=0;j<91;j++)yield return end;
            Require(game.Lens.RearFeed&&game.Lens.RearFeed.IsCreated(),"Duel mirror inactive");
            Capture("duel-cabin");
            for(int j=0;j<480;j++)
            {
                if(game.RivalGap>8f)break;
                yield return end;
            }
            Capture("duel-rearview");
            game.Rig.Choose(0);yield return end;
            Require(!game.Lens.RearFeed,"Rear display still running outside cabin");
            game.Home();for(int j=0;j<28;j++)yield return end;
            Require(!game.Versus&&game.Phase==GamePhase.Start,"Return from duel");
            Capture("duel-07-return");
            Line("Duel grid, difficulty, weather lock, two-car audio rig, camera, recovery, restart, two full races and record isolation passed.");
        }
        // RGB24, lower-left origin, fixed-time capture. Frame-accurate telemetry drives the offline WAV mix.
        IEnumerator Reel()
        {
            game.SetQuality(2,false);
            Time.captureFramerate=30;
            game.TestDt=1f/30f;game.TestSteps=1;
            var name=MistlineGame.Cli("-mistlineReel");
            var cuts=File.ReadAllLines(name);
            for(int i=0;i<32;i++)yield return end;
            int w=Screen.width,h=Screen.height;
            RenderTexture canvas=null;
            if(int.TryParse(MistlineGame.Cli("-mistlineCanvas"),out int wide))
            {
                w=Mathf.Clamp(wide/32,30,120)*32;h=w*9/16;
                canvas=new RenderTexture(w,h,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
                canvas.Create();
                game.TestCanvas=game.View.targetTexture=canvas;
            }
            var frame=new Texture2D(w,h,TextureFormat.RGB24,false,false);
            var raw=new byte[w*h*3];
            int number=0;
            try
            {
                using var events=new StreamWriter(Path.Combine(folder,"drive.csv"));
                using var bytes=new FileStream(Path.Combine(folder,"drive.rgb"),FileMode.Create,FileAccess.Write);
                events.WriteLine("frame,run,time,s,d,speed,rpm,gear,brake,slip,gas,rain,quality,gates,finished,rill,pan,lens,vrpm,vspeed,vgas,vdist,vpan,clock,cabin,gravel,flight,rock,airspeed");
                foreach(var line in cuts)
                {
                    if(String.IsNullOrWhiteSpace(line)||line[0]=='#')continue;
                    string[] vals=line.Split(',');
                    int station=int.Parse(vals[0]),mode=int.Parse(vals[1]),count=int.Parse(vals[2]);
                    bool hud=vals[3]=="1";
                    Require(!(hud&&canvas),"Select a windowed capture to include the race overlay");
                    if(vals.Length>5)
                    {
                        game.Home();
                        int weather=int.Parse(vals[5]);
                        Require(weather>=0&&weather<Conditions.Id.Length,"Invalid weather index");
                        while(game.Weather.Index!=weather)game.CycleWeather();
                    }
                    game.TestCliffExit=false;
                    bool depart=game.Bayan&&mode==14;
                    game.TestSeek(station,depart?0:mode,vals.Length>4?int.Parse(vals[4]):-1);
                    game.SuppressUi=!hud;
                    var c=game.Car;
                    for(int j=-22;j<count;j++)
                    {
                        yield return end;
                        if(j<0)continue;
                        if(game.Bayan&&j==14&&(depart||mode==15))
                        {
                            if(game.DriverAid)game.SwitchDemo();
                            game.TestCliffExit=true;
                        }
                        if(c.Falling)game.TestCliffExit=false;
                        var prev=RenderTexture.active;
                        try
                        {
                            if(canvas)RenderTexture.active=canvas;
                            frame.ReadPixels(new Rect(0,0,w,h),0,0,false);
                        }
                        finally{RenderTexture.active=prev;}
                        frame.GetRawTextureData<byte>().CopyTo(raw);
                        bytes.Write(raw,0,raw.Length);
                        float rain=game.Weather.Rain*(game.Bayan?1:1-CameraRig.Shelter(c.Distance)*.74f);
                        var eye=game.View.transform;
                        var water=MotorAudio.CascadePool-eye.position;
                        float rill=game.Bayan?0:Mathf.InverseLerp(62f,7f,water.magnitude);
                        float pan=Vector3.Dot(eye.right,water.normalized);
                        var rival=game.Versus?game.Match.Rival:null;
                        var separation=game.RivalPose-eye.position;
                        float otherPan=Vector3.Dot(eye.right,separation.normalized);
                        float otherRPM=rival==null?0f:rival.Finished||c.Finished?980f:rival.Rpm;
                        events.WriteLine(FormattableString.Invariant($"{number},{station},{c.Elapsed:F4},{c.Distance:F4},{c.Lateral:F3},{c.Speed:F4},{c.Rpm:F1},{c.Gear},{c.Brake01:F4},{c.Slip01:F4},{game.Gas:F4},{rain:F4},{game.Quality},{c.PassedGates},{(c.Finished?1:0)},{rill:F4},{pan:F4},{mode},{otherRPM:F1},{rival?.Speed??0:F4},{rival?.AppliedThrottle??0:F4},{separation.magnitude:F3},{otherPan:F3},{game.Clock:F5},{(game.Rig.Inside?1:0)},{(game.Bayan?1:0)},{(c.Falling?1:0)},{c.RockImpacts},{c.Velocity.magnitude:F4}"));
                        number++;
                    }
                    game.TestCliffExit=false;
                    Line($"Cut {station}m / camera {mode} / {count}f");
                }
            }
            finally
            {
                Time.captureFramerate=0;
                game.TestCanvas=game.View.targetTexture=null;
                if(canvas){canvas.Release();Object.Destroy(canvas);}
                Object.Destroy(frame);
            }
            Line($"Saved {number} frames {w}x{h} @ 30fps");
        }
    }
}
