using System;
using System.Collections;
using System.IO;
using UnityEngine;

namespace Mistline
{
    /// <summary>Each combination of vehicle, stage and weather owns its time and replay files.</summary>
    [DisallowMultipleComponent,DefaultExecutionOrder(-50)]
    public sealed partial class MistlineGame : MonoBehaviour
    {
        public GamePhase Phase {get;private set;}=GamePhase.Loading;
        public float Clock {get;private set;}
        public float Countdown {get;private set;}
        public float LoadProgress {get;private set;}
        public string Message {get;private set;}="";
        public float MessageUntil {get;private set;}
        public bool DriverAid {get;private set;}
        public bool Cinema {get;private set;}
        public int TestLens {get;set;}=-1;
        public bool SoundOff {get;private set;}
        public bool HideHud {get;private set;}
        public bool KeysShown {get;private set;}
        public bool GhostEnabled {get;private set;}=true;
        public bool Comparing {get;private set;}
        public PaceComparison Pace {get;private set;}
        public bool GhostVisible => ghost!=null && ghost.Visible;
        public int Quality {get;private set;}=1;
        public float LiveFPS {get;private set;}
        public int LastGate {get;private set;}
        public float Gap {get;private set;}
        public float SplitEnd {get;private set;}
        public int PaintIndex {get;private set;}
        public int SiteIndex {get;private set;}
        public bool Bayan {get;private set;}
        public string CourseName=>Bayan?"巴音布鲁克":"雾岭峠";
        public Lookouts.Site[] Sites=>Bayan?Lookouts.Grassland:Lookouts.Places;
        public Lookouts.Site CurrentSite=>Sites[SiteIndex];
        public bool Touring {get;private set;}
        public bool InPractice => practiceStart>=0;
        public float TourTime {get;private set;}
        float practiceStart=-1;
        public int ReplayGear {get;private set;}=1;
        public float PlaybackTime {get;private set;}
        public float PlaybackTotal => lastLap ? Car.Book.LastTime : Car.Book.BestTime;
        public bool IsBestPlayback => !lastLap;
        public GhostFrame PlaySample {get;private set;}
        public bool IsPlayback => Phase==GamePhase.Playback || Phase==GamePhase.Pause&&resume==GamePhase.Playback;
        public float DisplaySpeed => IsPlayback ? PlaySample.speed:Car.Speed;
        public float DisplayDistance => IsPlayback ? PlaySample.distance:Car.Distance;
        public Stage Route {get;private set;}
        public Drive Car {get;private set;}
        public Conditions Weather {get;private set;}
        public CameraRig Rig {get;private set;}
        public Camera View {get;private set;}
        public MistLens Lens {get;private set;}
        public string Error {get;private set;}
        public bool IsTesting => !string.IsNullOrEmpty(TestFolder);
        public string TestFolder {get;private set;}
        public int TreeCount => forest==null ? 0:forest.PlacedInstances;

        GamePhase resume=GamePhase.Drive,photoFrom=GamePhase.Drive;
        readonly RunBook[] times=new RunBook[VehicleSpec.Count*6];
        readonly int[] presets={0,2};
        Cascade falls;
        int lastRescue, lastRock;
        bool wasFalling;
        Mountain mountain;
        Forest forest;
        MistlineHUD hud;
        CarVisual visual;
        Transform model;
        MotorAudio motor;
        TyreWake wake;
        PaceCar ghost;
        float throttle, raceSince, fpsAccum;
        int fpsCount;
        bool lastLap, showStats, pendingShot;
        public float Gas => throttle;
        string shot;
        int latestHit;
        public bool Stats=>showStats;
        public float SinceGo=>Time.unscaledTime-raceSince;
        public bool UsePointer => KeysShown || Phase==GamePhase.Start || Phase==GamePhase.Garage || Phase==GamePhase.Finish || Phase==GamePhase.Pause||RaceEntry;
        public static string Cli(string flag)
        {
            string[] args=Environment.GetCommandLineArgs();
            for(int i=0;i<args.Length-1;i++)if(args[i]==flag)return args[i+1];
            return "";
        }
        void Awake()
        {
            TestFolder=Cli("-mistlineCheck");
            Application.runInBackground=IsTesting;
            if(IsTesting)
            {
                Directory.CreateDirectory(TestFolder);
                int size=Int32.TryParse(Cli("-mistlineWidth"),out int userWidth)?Mathf.Clamp(userWidth,768,2880):1344;
                Screen.SetResolution(size,Mathf.RoundToInt(size*9f/16f),FullScreenMode.Windowed);
            }
            View=Camera.main;
            if(!View)
            {
                var o=new GameObject("Main Camera"){tag="MainCamera"};
                View=o.AddComponent<Camera>();
            }
            if(!View.TryGetComponent<AudioListener>(out _)) View.gameObject.AddComponent<AudioListener>();
            View.clearFlags=CameraClearFlags.SolidColor;
            View.backgroundColor=new Color(.035f,.054f,.063f);
            hud=new MistlineHUD(this);
            // Only the dedicated garage test writes records, always to a fresh
            // directory beneath the capture folder. Other checks stay in memory.
            if(!IsTesting)RecordRoot=Conditions.SaveRoot;
            else if(Cli("-mistlineGarage")=="full")
                RecordRoot=Path.Combine(TestFolder,"records-"+Guid.NewGuid().ToString("N"));
            ReadGarage();
            Quality=IsTesting?1:Mathf.Clamp(PlayerPrefs.GetInt("mistline.quality",1),0,2);
            DuelLevel=IsTesting?1:Mathf.Clamp(PlayerPrefs.GetInt("mistline.duel",1),0,2);
            HardField=!IsTesting && PlayerPrefs.GetInt(FieldDifficultyKey,0)==1;
            SoundOff=IsTesting||PlayerPrefs.GetInt("mistline.mute",0)==1;
            Bayan=IsTesting?Cli("-mistlineCourse")=="bayan":PlayerPrefs.GetInt("mistline.course",1)==1;
            Weather=new Conditions(presets[Bayan?1:0]);
        }

        IEnumerator Start()
        {
            yield return null;
            yield return LoadWorld();
            if(IsTesting&&Error==null)StartCoroutine(new RuntimeCheck(this).Run());
        }

        public void ChangeStage()
        {
            if(Phase!=GamePhase.Start)return;
            Phase=GamePhase.Loading;
            LoadProgress=0;
            presets[Bayan?1:0]=Weather.Index;
            Bayan=!Bayan;
            Weather=new Conditions(presets[Bayan?1:0]);
            SiteIndex=0;
            TestView="";
            HideOpponent();
            Match=null;
            StartCoroutine(ReplaceStage());
        }

        IEnumerator ReplaceStage()
        {
            yield return null;
            // Keep the car, paint, audio and controls. Drop only the outgoing world.
            // Wait a frame so materials, meshes and buffered instancing draws can expire.
            Lens.DetachWorld();
            if(forest)Destroy(forest.gameObject);
            if(falls)Destroy(falls.gameObject);
            falls=null;forest=null;
            mountain.Dispose();
            mountain=null;
            yield return null;
            yield return Resources.UnloadUnusedAssets();
            yield return LoadWorld();
            if(!IsTesting && Error==null)PlayerPrefs.SetInt("mistline.course",Bayan?1:0);
        }

        IEnumerator LoadWorld()
        {
            var factory=Prepare();
            while(true)
            {
                object step;
                try
                {
                    if(!factory.MoveNext())break;
                    step=factory.Current;
                }
                catch(Exception e)
                {
                    Error=e.Message;
                    Debug.LogException(e);
                    if(IsTesting)Application.Quit(3);
                    yield break;
                }
                yield return step;
            }
            Home();

        }
        IEnumerator Prepare()
        {
            Route=Stage.Load(Bayan);
            Car=new Drive(Route,Book(),Vehicle);
            LoadProgress=.13f;
            yield return null;
            mountain=new Mountain(transform,Route);
            mountain.SetWeather(Weather.Wet,Weather.Rain);
            Rig=new CameraRig(View,Route,mountain);
            LoadProgress=.31f;
            yield return null;
            mountain.LoadGeometry();
            LoadProgress=.63f;
            yield return null;
            if(!Bayan)
            {
                forest=new GameObject("Silver fir • groundcover").AddComponent<Forest>();
                forest.transform.SetParent(transform,false);
                forest.Build(Route,mountain,View.transform);
                falls=new GameObject("Silver cascade • 2.113 km").AddComponent<Cascade>();
                falls.transform.SetParent(transform,false);
                falls.Build(Route,mountain);
            }
            LoadProgress=.79f;
            yield return null;
            if(!model)
            {
                model=new GameObject(Vehicle.Name){layer=Mountain.CarLayer}.transform;
                model.SetParent(transform,false);
                visual=model.gameObject.AddComponent<CarVisual>();
                visual.Build();
                visual.Configure(Vehicle);
                visual.Finish(PaintIndex);
                ghost=new PaceCar(model,transform);
                wake=new GameObject("Tyre spray").AddComponent<TyreWake>();
                wake.transform.SetParent(transform,false);
                wake.Build();
                motor=gameObject.AddComponent<MotorAudio>();
                motor.Profile=Vehicle;
                motor.Build();
                motor.Mute(SoundOff);
                Lens=View.gameObject.AddComponent<MistLens>();
                Lens.Build(forest);
            }
            Lens.AttachWorld(forest,mountain.Grass,Bayan);
            motor.Gravel=Bayan;
            wake.Gravel=Bayan;
            if(otherWake)otherWake.Gravel=Bayan;
            SetQuality(Quality,false);
            LoadProgress=1;
            Debug.Log($"Mistline / {Route.Length:F2}m / {Route.Turns.Length} turns / {mountain.TriangleCount} baked triangles / {TreeCount} forest instances / {SystemInfo.graphicsDeviceName}");
            yield return null;
        }
        internal string RecordRoot {get;private set;}
        RunBook Book()=>Book(Vehicle);
        RunBook Book(VehicleSpec spec)
        {
            int i=spec.Index*6+Weather.Index+(Bayan?3:0);
            if(times[i]==null)times[i]=new RunBook(Route,Weather.ForVehicle(Bayan,spec,RecordRoot));
            return times[i];
        }
        public void Home()
        {
            Phase=GamePhase.Start;KeysShown=false;HideHud=false;DriverAid=false;practiceStart=-1;Touring=false;Cinema=false;TestLens=-1;
            Versus=false;finishSeconds=otherFinishSeconds=0;HideOpponent();
            Message="";SplitEnd=0;PlaybackTime=0;latestHit=LastGate=0;
            Car.Restart(Book());
            Rig.Cut();
            wake.Clear();ghost.Hide();
            throttle=0;Clock=5.67f;Countdown=0;
            if(Lens)Lens.Exposure=Bayan?.953f:.895f;
            Present(0);
        }
        public void Explore(int offset=0)
        {
            int n=Sites.Length;
            SiteIndex=(SiteIndex+n+offset)%n;
            Phase=GamePhase.Lookout;KeysShown=false;TourTime=0;
            DriverAid=false;throttle=0;Message="";
            wake.Clear();ghost.Hide();Rig.Cut();
        }
        public void ToggleGhost()
        {
            if(Versus||IsPlayback||DriverAid||InPractice||!Car.Ranked)return;
            if(Phase!=GamePhase.Start&&Phase!=GamePhase.Countdown&&Phase!=GamePhase.Drive&&Phase!=GamePhase.Pause)return;
            if(!Car.Book.HasBest){Notify("首次完赛后记录最佳影车");return;}
            GhostEnabled=!GhostEnabled;
            if(!GhostEnabled){Comparing=false;ghost.Hide();}
            Notify(GhostEnabled?"最佳影车开启":"最佳影车关闭");
        }
        public void BeginPractice()
        {
            StartLine(false,Mathf.Max(0,CurrentSite.station-48));
        }
        public void RestartLine()=>StartLine(DriverAid,practiceStart);
        public void Begin(bool auto)
        {
            if(Versus){Versus=false;HideOpponent();}
            StartLine(auto,-1);
        }
        void StartLine(bool auto,float station)
        {
            practiceStart=station;Touring=false;Cinema=false;TestLens=-1;
            Phase=GamePhase.Countdown;Countdown=3.02f;DriverAid=auto;
            KeysShown=false;HideHud=false;throttle=0;latestHit=LastGate=0;
            finishSeconds=0;lastRescue=lastRock=0;wasFalling=false;
            Car.Restart(Book());wake.Clear();ghost.Hide();Rig.Cut();
            if(Eight)ResetField();
            else if(Versus)ResetDuel();
            if(auto)Car.Disqualify();
            if(InPractice){Car.Practice(practiceStart);LastGate=Car.PassedGates;}
            Message="";SplitEnd=0;raceSince=-100f;
            motor.Tick(Car,0,Weather.Rain,false,.001f);motor.Cue("start");
        }
        public void Resume()
        {
            KeysShown=false;
            if(Phase==GamePhase.Pause)Phase=resume;
            Rig.Cut();
        }
        public void Pause()
        {
            if(Phase!=GamePhase.Drive&&Phase!=GamePhase.Countdown&&Phase!=GamePhase.Playback)return;
            resume=Phase;Phase=GamePhase.Pause;
        }
        public void Help()
        {
            KeysShown=!KeysShown;
            if(KeysShown)Pause();
        }
        public void CycleWeather()
        {
            if(Phase==GamePhase.Finish||IsPlayback)return;
            if(Versus&&!RaceEntry&&Phase!=GamePhase.Countdown)
            {
                Notify(Eight?"八车赛开始后天气锁定":"双车对决开始后天气锁定");return;
            }
            Weather.Cycle();
            mountain.SetWeather(Weather.Wet,Weather.Rain);
            if(Versus){Car.Restart(Book());if(Eight)ResetField();else ResetDuel();return;}
            if(Phase==GamePhase.Start||Phase==GamePhase.Lookout||Phase==GamePhase.Countdown)
            {
                Car.Restart(Book());
                if(DriverAid) Car.Disqualify();
                if(InPractice){Car.Practice(practiceStart);LastGate=Car.PassedGates;}
            }
            else
            {
                Car.Disqualify();Notify(Weather.Label+"  /  本次仅练习");
            }
        }
        public void SetQuality(int value,bool save=true)
        {
            Quality=(value%3+3)%3;
            Lens.Configure(Quality);mountain.SetQuality(Quality);if(forest)forest.SetQuality(Quality);
            if(save && !IsTesting)PlayerPrefs.SetInt("mistline.quality",Quality);
            if(save)Notify("画质   "+Conditions.QualityTitle[Quality]);
        }
        public void NextPaint()
        {
            PaintIndex=(PaintIndex+1)%CarVisual.Finishes.Length;
            visual.Finish(PaintIndex);
            RememberPaint();
            Notify("车漆   /   "+CarVisual.Colours[PaintIndex]);
        }
        public void Sound()
        {
            SoundOff=!SoundOff;motor.Mute(SoundOff);
            if(!IsTesting)PlayerPrefs.SetInt("mistline.mute",SoundOff?1:0);
            Notify(SoundOff?"声音关闭":"声音开启");
        }
        public void SwitchDemo()
        {
            if(Phase==GamePhase.Start||Phase==GamePhase.Finish){Begin(true);return;}
            if(Phase==GamePhase.Drive||Phase==GamePhase.Countdown)
            {
                DriverAid=!DriverAid;Car.KeyboardSteering=false;Car.Disqualify();
                if(!DriverAid&&Cinema){Cinema=false;HideHud=false;Rig.Cut();}
                Notify(DriverAid?"自动驾驶  /  T 接管":Versus?"已接管车辆":"已接管  /  本次仅练习");
            }
        }
        public void SwitchFilm()
        {
            if(Phase==GamePhase.Start)Begin(true);
            else if(Phase==GamePhase.FieldEntry)BeginField(true);
            else if(Phase==GamePhase.DuelEntry)BeginDuel(true);
            if(!IsPlayback&&(!DriverAid||(Phase!=GamePhase.Drive&&Phase!=GamePhase.Countdown)))return;
            Cinema=!Cinema;HideHud=Cinema;Rig.Cut();Message="";
        }
        public void Playback(bool last)
        {
            if(last?!Car.Book.HasLast:!Car.Book.HasBest){Notify("暂无回放");return;}
            if(Versus){Versus=false;HideOpponent();}
            lastLap=last;Phase=GamePhase.Playback;KeysShown=false;HideHud=false;DriverAid=false;Cinema=false;TestLens=-1;
            PlaybackTime=0;ReplayGear=1;Rig.Cut();wake.Clear();ghost.Hide();
            PlaybackTick(0);
        }
        public void SeekReplay(float seconds)
        {
            if(Phase!=GamePhase.Playback)return;
            PlaybackTime=Mathf.Clamp(seconds,0,PlaybackTotal);
            wake.Clear();Rig.Cut();
            PlaybackTick(0);
        }
        void PlaybackTick(float dt)
        {
            PlaybackTime+=dt;
            GhostFrame q;
            bool ok=lastLap ? Car.Book.TryLastGhost(PlaybackTime,out q) : Car.Book.TryGhost(PlaybackTime,out q);
            if(!ok||PlaybackTime>PlaybackTotal+.7f){Home();return;}
            ReplayGear=Vehicle.GearAt(q.speed,ReplayGear);
            float accel=dt>0 ? (Mathf.Abs(q.speed)-Mathf.Abs(PlaySample.speed))/dt : 0;
            throttle=Mathf.Clamp01(.21f+.13f*accel-q.brake01)*Mathf.Clamp01(Mathf.Abs(q.speed)*.6f);
            PlaySample=q;
        }
        public void Photo()
        {
            if(Phase==GamePhase.Photo){Phase=photoFrom;Rig.Cut();return;}
            if(Phase==GamePhase.Loading||Phase==GamePhase.Countdown)return;
            if(Phase==GamePhase.Pause) {photoFrom=GamePhase.Pause;}
            else photoFrom=Phase;
            Phase=GamePhase.Photo;KeysShown=false;Rig.EnterPhoto();
        }
        public void SavePhoto()
        {
            if(pendingShot)return;
            string folder=Path.Combine(Conditions.SaveRoot,"Photos");
            try{Directory.CreateDirectory(folder);}
            catch(Exception){Notify("照片保存失败");return;}
            pendingShot=true;
            shot=Path.Combine(folder,"Mistline-"+DateTime.Now.ToString("yyyyMMdd-HHmmss-fff")+".png");
            StartCoroutine(WriteShot());
        }
        IEnumerator WriteShot()
        {
            yield return new WaitForEndOfFrame();
            Texture2D frame=null;
            try
            {
                frame=Lens.Photograph(Quality==2?3840:2560);
                if(frame)
                {
                    File.WriteAllBytes(shot,frame.EncodeToPNG());
                    Debug.Log("Photo / "+shot);
                    Notify("照片已保存  /  Mistline · Photos");
                }
                else Notify("照片保存失败");
            }
            catch(Exception ex){Debug.LogWarning(ex.Message);Notify("照片保存失败");}
            finally{if(frame)Destroy(frame);pendingShot=false;}
        }
        public void Exit()
        {
            #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying=false;
            #else
            Application.Quit();
            #endif
        }
        void Notify(string text){Message=text;MessageUntil=Time.unscaledTime+2f;}
        static bool Down(KeyCode k)=>Input.GetKeyDown(k);
        static bool Held(KeyCode k)=>Input.GetKey(k);
        static bool Enter=>Down(KeyCode.Return)||Down(KeyCode.KeypadEnter)||Down(KeyCode.JoystickButton7);
        void Controls()
        {
            bool cancel=Down(KeyCode.Escape);
            if(Phase==GamePhase.Garage){GarageKeys(cancel);return;}
            if(Down(KeyCode.F1)){Help();return;}
            if(KeysShown){if(Enter||cancel)KeysShown=false;return;}
            if(Down(KeyCode.F12)||Down(KeyCode.K))SavePhoto();
            if(Down(KeyCode.M))Sound();
            if(Down(KeyCode.J))NextPaint();
            if(Down(KeyCode.F3))showStats=!showStats;
            if(Down(KeyCode.P)){Photo();return;}
            if(Down(KeyCode.H))HideHud=!HideHud;
            if(Phase==GamePhase.Photo)
            {
                if(cancel){Photo();return;}
                float bias=(Held(KeyCode.Period)?1:0)-(Held(KeyCode.Comma)?1:0);
                Lens.Exposure=Mathf.Clamp(Lens.Exposure+bias*Time.unscaledDeltaTime*.48f,.44f,1.68f);
                if(Down(KeyCode.L))Lens.Droplets=!Lens.Droplets;
                return;
            }
            if(Down(KeyCode.Q))SetQuality(Quality+1);
            if(Down(KeyCode.N))CycleWeather();
            if(Down(KeyCode.G))ToggleGhost();
            if(Phase==GamePhase.FieldEntry)
            {
                if(cancel||Down(KeyCode.B)||Down(KeyCode.Alpha8)||Down(KeyCode.Keypad8)){Home();return;}
                if(Enter||Down(KeyCode.JoystickButton0))BeginField(false);
                else if(Down(KeyCode.T))BeginField(true);
                else if(Down(KeyCode.F))SwitchFilm();
                else if(Down(KeyCode.Tab)||Down(KeyCode.JoystickButton3))SelectFieldDifficulty(!HardField);
                else if(Down(KeyCode.LeftArrow)||Down(KeyCode.A)||Down(KeyCode.JoystickButton4))SelectFieldGrid(-1);
                else if(Down(KeyCode.RightArrow)||Down(KeyCode.D)||Down(KeyCode.JoystickButton5))SelectFieldGrid(1);
                return;
            }
            if(Phase==GamePhase.DuelEntry)
            {
                if(cancel||Down(KeyCode.B)||Down(KeyCode.X)){Home();return;}
                if(Enter||Down(KeyCode.JoystickButton0))BeginDuel(false);
                else if(Down(KeyCode.T))BeginDuel(true);
                else if(Down(KeyCode.F))SwitchFilm();
                else if(Down(KeyCode.LeftArrow)||Down(KeyCode.A))ChooseDuel(-1);
                else if(Down(KeyCode.RightArrow)||Down(KeyCode.D))ChooseDuel(1);
                return;
            }
            if(Phase==GamePhase.Lookout)
            {
                if(Down(KeyCode.Tab)||cancel||Down(KeyCode.B)){Home();return;}
                if(Enter){BeginPractice();return;}
                if(Down(KeyCode.Space)){Touring=!Touring;TourTime=0;return;}
                if(Down(KeyCode.L))Lens.Droplets=!Lens.Droplets;
                if(Down(KeyCode.LeftArrow)||Down(KeyCode.A))Explore(-1);
                if(Down(KeyCode.RightArrow)||Down(KeyCode.D))Explore(1);
                return;
            }
            if(Phase==GamePhase.Start)
            {
                if(Down(KeyCode.LeftArrow)||Down(KeyCode.RightArrow)||Down(KeyCode.A)||Down(KeyCode.D)||Down(KeyCode.JoystickButton4)||Down(KeyCode.JoystickButton5))ChangeStage();
                else if(Down(KeyCode.Z)||Down(KeyCode.JoystickButton2))OpenGarage();
                else if(Enter||Down(KeyCode.JoystickButton0))Begin(false);
                else if(Down(KeyCode.X))ChooseDuel();
                else if(Down(KeyCode.Alpha8)||Down(KeyCode.Keypad8)||Down(KeyCode.JoystickButton6))ChooseField();
                else if(Down(KeyCode.Tab)){Explore();return;}
                else if(Down(KeyCode.T))Begin(true);
                else if(Down(KeyCode.F))SwitchFilm();
                else if(Down(KeyCode.B))Playback(true);
                else if(Down(KeyCode.Y))Playback(false);
                else if(cancel)Exit();
                return;
            }
            if(Phase==GamePhase.Pause)
            {
                if(cancel||Enter)Resume();
                else if(Down(KeyCode.B))Home();
                else if(Eight&&(Down(KeyCode.Alpha8)||Down(KeyCode.Keypad8)))ChooseField();
                else if(!Eight&&Versus&&Down(KeyCode.X))ChooseDuel();
                else if(Down(KeyCode.Backspace))RestartLine();
                return;
            }
            if(Phase==GamePhase.Finish)
            {
                if(Enter||Down(KeyCode.Backspace)){if(Eight)BeginField(false);else if(Versus)BeginDuel(false);else if(InPractice)RestartLine();else Begin(false);}
                else if(Down(KeyCode.B)||cancel)Home();
                else if(Eight&&(Down(KeyCode.Alpha8)||Down(KeyCode.Keypad8)))ChooseField();
                else if(!Eight&&Versus&&Down(KeyCode.X))ChooseDuel();
                else if(!Versus&&Down(KeyCode.Y))Playback(true);
                else if(Down(KeyCode.T)){if(Eight)BeginField(true);else if(Versus)BeginDuel(true);else Begin(true);}
                return;
            }
            if(Eight&&Field.Out)return;
            if(Eight&&Down(KeyCode.Tab))ToggleStandings();
            if(cancel||Enter){Pause();return;}
            if(Down(KeyCode.F))SwitchFilm();
            if(Down(KeyCode.I))
            {
                if(Cinema)SwitchFilm();
                Rig.ToggleCabin();Notify(Rig.Name);
            }
            else if(Down(KeyCode.C)||Down(KeyCode.JoystickButton3))
            {
                if(Cinema)SwitchFilm();else Rig.Cycle();
                Notify(Rig.Name);
            }
            if(Down(KeyCode.Backspace)){RestartLine();return;}
            if(IsPlayback)
            {
                if(Down(KeyCode.B))Home();
                else if(Down(KeyCode.LeftArrow)||Down(KeyCode.RightArrow))
                {
                    SeekReplay(PlaybackTime+(Down(KeyCode.LeftArrow)?-10:10));
                }
                return;
            }
            if(Down(KeyCode.T))SwitchDemo();
            if(Down(KeyCode.R))RequestRecovery();
        }
        internal void RequestRecovery()
        {
            if(Phase!=GamePhase.Drive)return;
            if(Eight)
            {
                if(!Field.Out)Notify("八车赛不提供救援");
                return;
            }
            Car.Recover();wake.Clear();Rig.Cut();Notify(Versus?"已回正":"已回正   +3.00 s");
        }
        void Update()
        {
            if(Phase==GamePhase.Loading)
            {
                if(!string.IsNullOrEmpty(Error)&&Down(KeyCode.Escape))Exit();
                return;
            }
            float dt=IsTesting ? Mathf.Min(TestDt,.1f) : Mathf.Min(Time.unscaledDeltaTime,.12f);
            fpsAccum+=Time.unscaledDeltaTime;fpsCount++;
            if(fpsAccum>=.49f){LiveFPS=fpsCount/fpsAccum;fpsCount=0;fpsAccum=0;}
            if(!IsTesting)Controls();
            if(Phase==GamePhase.Loading)return;
            bool mouse=UsePointer||Phase==GamePhase.Photo;
            if(!IsTesting&&Cursor.visible!=mouse)Cursor.visible=mouse;
            if(Phase!=GamePhase.Pause&&Phase!=GamePhase.Photo)Clock+=dt;
            if(Phase==GamePhase.Lookout&&!KeysShown)
            {
                TourTime+=dt;
                if(Touring&&TourTime>8.6f)Explore(1);
            }
            if(Phase==GamePhase.Countdown)
            {
                int before=Mathf.CeilToInt(Countdown);
                Countdown-=dt;
                if(Countdown<=0f){Phase=GamePhase.Drive;raceSince=Time.unscaledTime;motor.Cue("go");}
                else if(before>Mathf.CeilToInt(Countdown))motor.Cue("tick");
            }
            if(Phase==GamePhase.Drive)
            {
                throttle=Held(KeyCode.W)||Held(KeyCode.UpArrow)||Held(KeyCode.JoystickButton0)?1:0;
                float stop=Held(KeyCode.S)||Held(KeyCode.DownArrow)||Held(KeyCode.JoystickButton1)?1:0;
                bool left=Held(KeyCode.A)||Held(KeyCode.LeftArrow);
                bool right=Held(KeyCode.D)||Held(KeyCode.RightArrow);
                float steer=0;
                if(left||right)
                {
                    Car.KeyboardSteering=true;
                    steer=left==right?0:(right?1:-1);
                }
                else
                {
                    float axis=Input.GetAxisRaw("Horizontal");
                    if(Mathf.Abs(axis)>.11f){Car.KeyboardSteering=false;steer=axis;}
                }
                bool hand=Held(KeyCode.Space)||Held(KeyCode.JoystickButton2);
                int ticks=IsTesting?TestSteps:1;
                for(int j=0;j<ticks&&!Car.Finished;j++)
                {
                    if(IsTesting && !DriverAid)
                    {
                        Car.KeyboardSteering=false;
                        RuntimeCheck.Trial(Route,Car,out throttle,out stop,out steer);
                        if(TestCliffExit){throttle=1;stop=0;steer=1;Car.KeyboardSteering=true;}
                        hand=false;
                    }
                    if(Eight)
                    {
                        Field.Step(IsTesting?TestDt:dt,throttle,stop,steer,hand,DriverAid);
                        if(Field.ShowResults)break;
                    }
                    else if(Versus)Match.Step(IsTesting?TestDt:dt,throttle,stop,steer,hand,Weather.Wet,DriverAid);
                    else Car.Step(IsTesting?TestDt:dt,throttle,stop,steer,hand,Weather.Wet,DriverAid);
                }
                throttle=Car.AppliedThrottle;
                if(Car.PassedGates!=LastGate)
                {
                    LastGate=Car.PassedGates;SplitEnd=Time.unscaledTime+2.4f;
                    Gap=!Versus&&Car.Book.HasBest?Car.Splits[LastGate-1]-Car.Book.BestSplits[LastGate-1]:0f;
                    if(!Car.Finished)motor.Cue("gate");
                }
                if(Car.Falling)
                {
                    if(!wasFalling)
                    {
                        Rig.Cut();lastRock=0;Message="";
                        if(Eight){HideHud=Cinema=false;FullStandings=false;}
                        wake.GravelBurst(Car.Position,Car.Road.up,Weather.Wet,.43f);
                    }
                    if(Car.RockImpacts!=lastRock)
                    {
                        lastRock=Car.RockImpacts;motor.Cue("impact");
                        wake.GravelBurst(Car.RockPoint,Car.RockNormal,Weather.Wet,Car.Impact01);
                    }
                }
                if(Car.Resets!=lastRescue)
                {
                    lastRescue=Car.Resets;
                    if(wasFalling){Rig.Cut();wake.Clear();Notify(Versus?"已返回赛道":"已返回赛道    +3.00 s");}
                }
                wasFalling=Car.Falling;
                if(Car.Hits>latestHit)
                {
                    latestHit=Car.Hits;
                    if(!Cinema)Notify((Bayan?"擦碰路缘":"擦碰护栏")+(Versus?"":"   +"+Car.Penalty.ToString("0.00")+" s  累计"));
                }
                int touches=Eight?Field.Contacts:Versus?Match.Contacts:0;
                if(touches>pairTouches)
                {
                    pairTouches=touches;
                    motor.Cue("impact");
                }
                if(Eight)NotifyFieldExit();
                if(Eight&&Field.ShowResults)CloseField();
                else if(Car.Finished){Phase=GamePhase.Finish;motor.Cue("finish");}
            }
            else if(Phase==GamePhase.Playback)PlaybackTick(dt);
            else throttle=0;
            if(Phase==GamePhase.Finish&&Eight)SimulateRemainingField();
            Present(dt);
        }
        internal bool TestRear {get;set;}
        internal bool TestCliffExit { get; set; }
        public int TestSteps {get;set;}=1;
        public float TestDt {get;set;}=1f/60;
        public string TestView {get;set;}="";
        public float TestStation {get;set;}=0;
        public bool SuppressUi {get;set;}
        public RenderTexture TestCanvas {get;set;}
        public void TestStart(bool demonstration=true)
        {
            if(!IsTesting)return;
            Begin(demonstration);Phase=GamePhase.Drive;raceSince=-100;
        }
        public void TestDuel(bool automatic=true)
        {
            if(!IsTesting)return;
            BeginDuel(automatic);Phase=GamePhase.Drive;raceSince=-100;
        }
        public void TestSeek(int station,int lens,int challenger=-1)
        {
            if(!IsTesting)return;
            TestView="";Home();
            if(challenger>=0)
            {
                DuelLevel=Mathf.Clamp(challenger,0,2);TestDuel();
            }
            else TestStart(lens!=15);
            if(lens==15)Rig.Choose(0);
            else if(lens==13)Rig.Choose(4);
            else if(lens>=4)TestLens=lens;
            else if(lens<0)SwitchFilm();
            else Rig.Choose(lens);
            for(int i=0;Car.Distance<station&&!Car.Finished;i++)
            {
                if(i>24000)throw new InvalidOperationException("Automated vehicle stalled during seek");
                if(Versus)Match.Step(1f/30f,0f,0f,0f,false,Weather.Wet,true);
                else if(lens==15)
                {
                    RuntimeCheck.Trial(Route,Car,out float gas,out float brake,out float steer);
                    Car.Step(1f/30f,gas,brake,steer,false,Weather.Wet);
                }
                else Car.Step(1f/30f,0f,0f,0f,false,Weather.Wet,true);
            }
            LastGate=Car.PassedGates;SplitEnd=0;Clock+=Car.Elapsed;
            Rig.Cut();
        }
        void Present(float dt)
        {
            bool playback=IsPlayback||Phase==GamePhase.Photo&&(photoFrom==GamePhase.Playback||
                photoFrom==GamePhase.Pause&&resume==GamePhase.Playback);
            var road=playback?Route.At(PlaySample.distance):Car.Road;
            Vector3 position=playback?PlaySample.position:Car.Position;
            Quaternion rotation=playback?PlaySample.rotation:Car.Rotation;
            float brake=playback?PlaySample.brake01:Car.Brake01;
            float speed=playback?PlaySample.speed:Car.Speed;
            float steer=playback?PlaySample.steerDegrees:Car.SteerDegrees;
            bool frozen=Phase==GamePhase.Pause||Phase==GamePhase.Photo;
            bool rolling=Phase==GamePhase.Drive||Phase==GamePhase.Playback;
            if(Phase==GamePhase.Start||Phase==GamePhase.Garage||RaceEntry){brake=.19f;speed=0;}
            bool runoff=Phase==GamePhase.Finish||Phase==GamePhase.Photo&&photoFrom==GamePhase.Finish;
            if(runoff)
            {
                if(!frozen)finishSeconds+=dt;
                if(Eight&&Field.Out){speed=0;rolling=false;}
                else
                {
                    Coast(Car,finishSeconds,false,out road,out position,out rotation,out speed,out brake,out steer);
                    rolling=!frozen;
                }
            }
            bool landscape=Phase==GamePhase.Lookout||(Phase==GamePhase.Photo&&photoFrom==GamePhase.Lookout);
            var site=CurrentSite;
            bool showroom=Bayan&&(Phase==GamePhase.Start||Phase==GamePhase.Garage||Phase==GamePhase.Photo&&photoFrom==GamePhase.Start);
            if(showroom)
            {
                road=Route.At(3264);
                position=road.Offset(.49f,.009f);
                rotation=Quaternion.LookRotation(road.forward,road.up);
            }
            if(phasePreview||landscape)
            {
                road=Route.At(phasePreview?TestStation:site.station);
                float lateral=phasePreview?((TestView=="vista"||TestView=="spur")?1.48f:0):site.lateral;
                position=road.Offset(lateral,.002f);
                rotation=Quaternion.LookRotation(road.forward,road.up);
                steer=road.curvature*129f;speed=0;brake=lateral>0?.48f:.22f;
            }
            model.SetPositionAndRotation(position,rotation);
            visual.SetWetness(Weather.Wet);
            visual.Pose(speed,steer,brake,rolling?dt:0);
            visual.SetRoadNormal(road.up);
            bool airborne=playback?PlaySample.falling:Car.Falling;
            if(phasePreview&&TestView=="seat")Rig.Cabin(model);
            else if(phasePreview)Lookouts.Frame(Rig,road,TestView);
            else if(Phase==GamePhase.Lookout)Lookouts.Frame(Rig,road,site.view,Touring?Mathf.Sin(TourTime*.294f):0f);
            else if(Phase==GamePhase.Start)Rig.Menu(model,Clock);
            else if(Phase==GamePhase.Garage)GarageCamera();
            else if(Phase==GamePhase.DuelEntry)GridCamera();
            else if(Phase==GamePhase.FieldEntry)FieldCamera();
            else if(Phase==GamePhase.Photo)Rig.Photo(model,road,dt,IsTesting);
            else if(Phase==GamePhase.Finish&&Eight&&Field.Out)ExitCamera();
            else if(Phase==GamePhase.Finish)
            {
                var target=position+Vector3.up*.73f;
                float side=Versus?1.82f:1.60f;
                Rig.Frame(position-model.forward*5.96f+model.right*(2.19f+.58f*Mathf.Sin(finishSeconds*.37f))+Vector3.up*1.57f,
                    target-model.right*side,Vector3.up,Versus?44f:40f);
            }
            else if(airborne&&rolling)Rig.ChaseFall(model,road);
            else if((Cinema||IsTesting&&TestLens>=4)&&rolling&&(!Held(KeyCode.V)||IsTesting))
            {
                if(Bayan)BayanCinema(position,road,speed);
                else if(Versus&&!Eight&&TestLens<4)FilmDuel(position,road,speed);
                else DrivingCinema.Present(Rig,Route,road,position,TestLens>=4?TestLens:DrivingCinema.At(road.s),speed);
            }
            else if(Phase!=GamePhase.Pause)
                Rig.Follow(model,road,speed,playback?0:Car.Slip01,playback?0:Car.Impact01,dt,IsTesting?TestRear:Held(KeyCode.V));
            // Sample once on the scored clock. Scene, map and HUD use this same
            // snapshot, including when the two cars are on different hairpins.
            PaceComparison pace=default;
            Comparing=Phase==GamePhase.Drive&&!Versus&&!DriverAid&&!phasePreview&&
                      Car.Ranked&&GhostEnabled&&Car.Book.TryCompare(Car.Elapsed,Car.Distance,out pace);
            Pace=pace;
            if(Comparing&&!pace.finished&&!airborne&&Mathf.Abs(pace.metres)<220)
                ghost.Pose(pace.frame,position,View,Route.At(pace.frame.distance).up);
            else ghost.Hide();
            int dialGear=playback?ReplayGear:Car.Gear;
            Lens.DriverGlass(Rig.Inside);
            Lens.Backwards=Rig.Inside&&Versus&&!HideHud&&!SuppressUi&&!frozen?model:null;
            View.nearClipPlane=Rig.Inside?.035f:.087f;
            var eye=View.transform.position;
            mountain.Cull(eye);
            float focus=Route.Nearest(eye,out float offset);
            RoadPoint canopy=Route.At(focus);
            float roof=!Bayan&&Mathf.Abs(offset)<canopy.halfWidth+1.42f&&eye.y<canopy.pos.y+5.4f?
                CameraRig.Shelter(focus):0f;
            float phase=visual.SetCabin(Rig.Inside,steer,speed,dialGear,playback?Vehicle.RpmAt(speed,dialGear):Car.Rpm,
                Weather.Rain,Clock,Lens.Droplets?Weather.Rain*(1-roof*.965f):0);
            Lens.IsAirborne=airborne;
            Lens.Frame(position,model.forward,airborne?model.up:road.up,brake,speed,Weather.Wet,Weather.Rain,Weather.Rain*(1-roof),Clock);
            wake.Tick(model,airborne?0:speed,Weather.Wet,brake,Car.Slip01,rolling?dt:0);
            float rain=Weather.Rain*(1f-roof*.74f);
            PresentOther(frozen,rolling,dt,rain);
            motor.Cabin(Rig.Inside,Weather.Rain,phase,frozen,dt);
            if(playback)motor.Replay(PlaySample,ReplayGear,throttle,rain,frozen,dt);
            else motor.Tick(Car,throttle,rain,frozen||Eight&&Field.Out&&runoff,dt);
        }
        bool phasePreview=>IsTesting&&!string.IsNullOrEmpty(TestView);
        void OnApplicationFocus(bool focus)
        {
            if(!focus&&!IsTesting&&Phase==GamePhase.Drive&&!DriverAid)Pause();
        }
        void OnGUI()
        {
            if(TestCanvas&&Event.current.type==EventType.Repaint)
                GUI.DrawTexture(new Rect(0,0,Screen.width,Screen.height),TestCanvas,ScaleMode.ScaleToFit,false);
            if(!pendingShot&&!SuppressUi&&hud!=null)hud.Draw();
        }
        void OnDestroy()
        {
            if(!IsTesting)Cursor.visible=true;
            if(mountain!=null)mountain.Dispose();
            if(ghost!=null)ghost.Release();
            if(hud!=null)hud.Release();
        }
    }
}
