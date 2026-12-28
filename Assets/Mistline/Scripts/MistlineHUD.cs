// Race UI is drawn over the final colour transform. Pixel density follows the drawable height.
using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace Mistline
{
    public sealed partial class MistlineHUD
    {
        readonly MistlineGame game;
        readonly Font chinese, sport, compact;
        readonly Dictionary<int,GUIStyle> textStyles = new Dictionary<int,GUIStyle>();
        readonly Texture2D fade, corner,stroke;
        float w,h,scale;
        bool paint;
        static readonly Color Ink = new Color(.017f,.034f,.044f,1);
        static readonly Color Fog = new Color(.802f,.854f,.855f,1);
        static readonly Color White = new Color(.986f,.991f,.964f,1);
        static readonly Color Orange = new Color(1f,.651f,.18f,1);
        static readonly Color Mint = new Color(.481f,1f,.83f,1);
        static readonly Color Flame = new Color(1f,.328f,.198f,1);
        static readonly Color Shadow = new Color(.005f,.012f,.018f,.69f);
        static Color A(Color c,float a){c.a=a;return c;}
        const TextAnchor L=TextAnchor.MiddleLeft,R=TextAnchor.MiddleRight,C=TextAnchor.MiddleCenter;
        const int UI=0,Label=1,Figure=2;
        public MistlineHUD(MistlineGame owner)
        {
            game=owner;
            chinese=Mountain.Asset<Font>("Type/WulingUI");
            sport=Mountain.Asset<Font>("Type/BarlowCondensed-ExtraBoldItalic");
            compact=Mountain.Asset<Font>("Type/BarlowCondensed-SemiBold");
            fade=Ramp(256,1,(x,y)=>1-Mathf.SmoothStep(0,1,x));
            corner=Ramp(128,128,(x,y)=>1-Mathf.SmoothStep(0,1,Mathf.Sqrt(x*x+y*y)));
            stroke=Ramp(1,24,(x,y)=>Mathf.SmoothStep(0,1,Mathf.Min(y,1-y)*6));
        }
        static Texture2D Ramp(int width,int height,Func<float,float,float> curve)
        {
            var tex=new Texture2D(width,height,TextureFormat.RGBA32,false,true);
            tex.wrapMode=TextureWrapMode.Clamp;tex.filterMode=FilterMode.Bilinear;
            var pixels=new Color[width*height];
            for(int y=0;y<height;y++)for(int x=0;x<width;x++)pixels[y*width+x]=new Color(1,1,1,curve(x/(float)Math.Max(1,width-1),y/(float)Math.Max(1,height-1)));
            tex.SetPixels(pixels);tex.Apply(false,true);
            return tex;
        }
        static string TimeText(float t)
        {
            int ms=Mathf.Max(0,Mathf.RoundToInt(t*1000));
            return string.Format(CultureInfo.InvariantCulture,"{0:00}:{1:00}.{2:000}",ms/60000,ms/1000%60,ms%1000);
        }
        void Glyph(float x,float y,float width,float height,string value,int size,Color tint,int type=UI,TextAnchor align=L,bool shade=false)
        {
            if(!paint||string.IsNullOrEmpty(value))return;
            int key=size*128+type*16+(int)align;
            GUIStyle style;
            if(!textStyles.TryGetValue(key,out style))
            {
                style=new GUIStyle{font=type==UI?chinese:type==Figure?sport:compact,fontSize=size,alignment=align,
                    richText=false,clipping=TextClipping.Overflow,wordWrap=false};
                style.normal.textColor=Color.white;
                textStyles.Add(key,style);
            }
            if(shade)
            {
                GUI.color=Shadow;
                GUI.Label(new Rect(x+1,y+2,width,height),value,style);
            }
            GUI.color=tint;
            GUI.Label(new Rect(x,y,width,height),value,style);
            GUI.color=Color.white;
        }
        void RectFill(float x,float y,float width,float height,Color tint,Texture tex=null)
        {
            if(!paint||width==0||height==0)return;
            GUI.color=QualitySettings.activeColorSpace==ColorSpace.Linear?tint.linear:tint;
            bool flipX=width<0,flipY=tex==corner ? height>0:height<0;
            var target=new Rect(Mathf.Min(x,x+width),Mathf.Min(y,y+height),Mathf.Abs(width),Mathf.Abs(height));
            var uv=new Rect(flipX?1f:0f,flipY?1f:0f,flipX?-1f:1f,flipY?-1f:1f);
            GUI.DrawTextureWithTexCoords(target,tex?tex:Texture2D.whiteTexture,uv,true);
            GUI.color=Color.white;
        }
        void Segment(Vector2 a,Vector2 b,float width,Color color)
        {
            if(!paint)return;
            Vector2 delta=b-a;
            if(delta.sqrMagnitude<.002f)return;
            var saved=GUI.matrix;
            // Keep the pivot in logical UI space, including when the window is scaled or letterboxed.
            var orient=Quaternion.Euler(0f,0f,Mathf.Atan2(delta.y,delta.x)*Mathf.Rad2Deg);
            GUI.matrix=saved*Matrix4x4.TRS(new Vector3(a.x,a.y,0),orient,Vector3.one);
            RectFill(-width*.38f,-.5f*width,delta.magnitude+.76f*width,width,color,stroke);
            GUI.matrix=saved;
        }
        void Slash(float x,float y,float height,float width,Color tint)
        {
            Segment(new Vector2(x,y+height),new Vector2(x+height*.33f,y),width,tint);
        }
        void Badge(float x,float y,float width,string key,bool dark=false)
        {
            var c=dark?Ink:White;
            RectFill(x,y,width,27,A(c,.16f));
            RectFill(x,y+25,width,2,A(c,.51f));
            Glyph(x,y-1,width,27,key,17,c,key=="←"||key=="→"?UI:Label,C);
        }
        bool Click(Rect rect)
        {
            if(game.IsTesting)return false;
            var e=Event.current;
            if(e.type==EventType.MouseUp&&e.button==0&&rect.Contains(e.mousePosition)) {e.Use();return true;}
            return false;
        }
        void Item(float x,float y,float width,string key,string text,Action action,bool primary=false)
        {
            var box=new Rect(x,y,width,54);
            bool active=primary||(!game.IsTesting&&box.Contains(Event.current.mousePosition));
            if(active)RectFill(x,y,width,54,Orange);
            if(!active)RectFill(x,y+53,width,1,A(White,.24f));
            float bw=key.Length>=5?53f:key.Length>=3?43f:28f;
            if(primary||active)Slash(x+11,y+14,26,5,Ink);
            Badge(x+width-bw-14,y+14,bw,key,active);
            Glyph(x+(active?34:12),y+1,width-90,52,text,21,active?Ink:White,UI);
            if(Click(box))action();
        }
        public void Draw()
        {
            paint=Event.current.type==EventType.Repaint;
            if(!paint&&Event.current.type!=EventType.MouseUp)return;
            var save=GUI.matrix;
            var old=GUI.color;
            scale=Mathf.Min(Screen.width/1280f,Screen.height/900f);
            if(scale<.01f)return;
            w=Screen.width/scale;h=Screen.height/scale;
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            GUI.depth=-20;
            try
            {
                if(game.Phase==GamePhase.Loading)Loading();
                else if(game.KeysShown)Help();
                else
                {
                    switch(game.Phase)
                    {
                        case GamePhase.Start:Start();break;
                        case GamePhase.Garage:Garage();break;
                        case GamePhase.DuelEntry:DuelEntry();break;
                        case GamePhase.FieldEntry:FieldEntry();break;
                        case GamePhase.Pause:Paused();break;
                        case GamePhase.Finish:if(game.Eight)Classify();else Finish();break;
                        case GamePhase.Photo:if(!game.HideHud)Photo();break;
                        case GamePhase.Lookout:if(!game.HideHud)Lookout();break;
                        default:
                            if(!game.HideHud)Telemetry();
                            if(game.Phase==GamePhase.Countdown)Count();
                            break;
                    }
                    if(!game.HideHud&&Time.unscaledTime<game.MessageUntil&&!string.IsNullOrEmpty(game.Message)&&game.Phase!=GamePhase.Start)
                        Glyph(w*.5f-370,h-110,740,44,game.Message,21,White,UI,C,true);
                    if(game.Stats)Glyph(w-285,6,266,26,$"{game.LiveFPS:0} FPS     {Screen.width} x {Screen.height}",16,Mint,Label,R,true);
                }
            }
            finally{GUI.matrix=save;GUI.color=old;}
        }
        void Loading()
        {
            RectFill(0,0,w,h,Ink);
            Glyph(w*.5f-390,h*.5f-92,780,128,"MISTLINE",100,White,Figure,C);
            RectFill(w*.5f-140,h*.5f+49,280,3,A(White,.19f));
            RectFill(w*.5f-140,h*.5f+49,280*game.LoadProgress,3,Orange);
            Glyph(w*.5f-570,h*.5f+79,1140,39,game.Error??(game.CourseName+"   /   正在载入赛道"),18,Fog,UI,C);
        }
        void Background(float alpha=.976f)
        {
            RectFill(0,0,w*.24f,h,A(Ink,alpha));
            RectFill(w*.24f,0,w*.395f,h,A(Ink,alpha),fade);
        }
        void Flag(float x,float y)
        {
            Slash(x+4,y+3,19,8,Orange);Slash(x+16,y+3,19,8,Orange);Slash(x+28,y+3,19,8,Orange);
            Glyph(x+56,y-1,420,26,game.Bayan?"TIAN  SHAN      /      GRAVEL    STAGE     08":"EASTERN  RANGE      /      HILLCLIMB     07",20,White,Label);
        }
        void Start()
        {
            float margin=w*.059f, start=h*.195f;
            RectFill(0,0,w*.66f,h,A(Ink,.985f),fade);
            RectFill(0,0,w*.53f,h,A(Ink,.36f),fade);
            Flag(margin,62);
            Glyph(margin-4,start-27,604,150,"MISTLINE",149,White,Figure);
            float title=start+117;
            Glyph(margin+2,title,312,58,game.CourseName,43,White,UI,L,true);
            float change=margin+(game.Bayan?247:165);
            Badge(change,title+19,29,"←");Badge(change+38,title+19,29,"→");
            Glyph(change+80,title+12,150,39,"切换赛道",19,Fog,UI,L,true);
            if(Click(new Rect(margin,title,445,58))){game.ChangeStage();return;}
            float row=start+186;
            Glyph(margin+2,row,530,32,game.Bayan?"10.031 KM      /      +243 M      /      9 HAIRPINS":"5.903 KM      /      +264 M      /      9 HAIRPINS",22,Orange,Label);
            Glyph(margin+2,row+39,566,36,game.Bayan?"高山砂石路     /     右侧临崖  4.6 km":"山林公路     /     水库与连续折返",20,Fog,UI,L,true);
            float y=start+279;
            Item(margin,y,310,"ENTER","单人计时",()=>game.Begin(false),true);
            if(game.Car.Book.HasBest)PaceToggle(margin+329,y);
            else
            {
                RectFill(margin+329,y+14,3,26,Ice);
                Glyph(margin+344,y,250,54,"首次完赛后记录最佳影车",17,Ice,UI,L,true);
            }
            Item(margin,y+57,310,"X","双车对决",()=>game.ChooseDuel());
            Item(margin,y+114,310,"8","八车竞速",game.ChooseField);
            Color fieldTint=game.HardField?Hot:Orange;
            RectFill(margin+329,y+128,3,26,fieldTint);
            Glyph(margin+344,y+114,250,54,"7 位对手   /   "+game.FieldLevel,17,fieldTint,UI,L,true);
            Item(margin,y+171,310,"F","电影跟拍",game.SwitchFilm);
            Badge(margin+329,y+185,29,"T");
            Glyph(margin+369,y+171,150,54,"自动试跑",18,White,UI,L,true);
            if(Click(new Rect(margin+323,y+171,151,54)))game.Begin(true);
            Item(margin,y+228,310,"TAB","沿途观景  /  路段练习",()=>game.Explore());
            Item(margin,y+285,310,"N","天气     "+game.Weather.Label,game.CycleWeather);
            if(game.Car.Book.HasLast||game.Car.Book.HasBest)
            {
                var saved=game.Car.Book;
                RectFill(w,0,-493,252,A(Ink,.71f),corner);
                if(saved.HasBest)
                {
                    Glyph(w-364,45,292,30,"PERSONAL  BEST",18,Fog,Label,R,true);
                    Glyph(w-384,68,313,57,TimeText(saved.BestTime),42,White,Figure,R,true);
                    Glyph(w-174,127,102,32,"Y  最快回放",17,Orange,UI,R,true);
                    if(Click(new Rect(w-177,121,114,42)))game.Playback(false);
                }
                if(saved.HasLast)
                {
                    Glyph(w-306,127,114,32,"B  上次回放",17,White,UI,R,true);
                    if(Click(new Rect(w-310,121,122,42)))game.Playback(true);
                }
            }
            float baseY=h-79;
            Badge(margin,baseY,34,"F1");
            Glyph(margin+48,baseY-2,118,29,"操作说明",16,White);
            if(Click(new Rect(margin,baseY-8,134,44)))game.Help();
            Badge(margin+152,baseY,28,"Q");
            Glyph(margin+192,baseY-2,112,29,"画质 "+Conditions.QualityTitle[game.Quality],16,White);
            if(Click(new Rect(margin+150,baseY-8,139,44)))game.SetQuality(game.Quality+1);
            Badge(margin+309,baseY,41,"ESC");
            Glyph(margin+362,baseY-2,116,29,"退出",16,Fog);
            if(Click(new Rect(margin+306,baseY-8,119,44)))game.Exit();
            GarageEntry();
            Badge(w-290,h-77,28,"J");
            Glyph(w-251,h-80,91,33,CarVisual.Colours[game.PaintIndex],17,White,UI,L,true);
            for(int i=0;i<CarVisual.Finishes.Length;i++)
            {
                float x=w-176+i*18;
                RectFill(x,h-72,14,14,CarVisual.Finishes[i]);
                if(i==game.PaintIndex)RectFill(x,h-54,14,3,White);
            }
            if(Click(new Rect(w-300,h-93,251,65)))game.NextPaint();
        }
        void DuelEntry()
        {
            float x=w*.059f,y=h*.17f;
            RectFill(0,0,w*.66f,h,A(Ink,.99f),fade);
            RectFill(0,0,w*.49f,h,A(Ink,.48f),fade);
            Flag(x,62);
            Glyph(x,y-27,592,140,"DUEL",137,White,Figure);
            Glyph(x+3,y+111,343,49,"双车对决",39,White);
            Glyph(x+4,y+171,460,35,"07    /    "+game.Vehicle.Name+"     VS     12    /    ASTER GT-12",20,Orange,Label,L,true);
            Glyph(x+4,y+210,459,33,"你在右侧发车。先冲过终点线就获胜。",19,White,UI,L,true);
            Glyph(x+4,y+268,160,36,"对手难度",21,Fog);
            Badge(x+175,y+273,35,"←");
            Glyph(x+211,y+261,113,45,MistlineGame.PaceLabels[game.DuelLevel],25,White,UI,C,true);
            Badge(x+326,y+273,35,"→");
            if(Click(new Rect(x+168,y+260,54,48)))game.ChooseDuel(-1);
            if(Click(new Rect(x+317,y+260,54,48)))game.ChooseDuel(1);
            for(int i=0;i<3;i++)RectFill(x+5+i*121,y+315,114,4,i<=game.DuelLevel?Orange:A(White,.23f));
            Glyph(x+5,y+330,523,36,MistlineGame.PaceNotes[game.DuelLevel],18,Fog,UI,L,true);
            Item(x,y+402,361,"ENTER","开始对决",()=>game.BeginDuel(false),true);
            Item(x,y+465,361,"N","天气     "+game.Weather.Label,game.CycleWeather);
            Item(x,y+528,361,"F","电影跟拍",game.SwitchFilm);
            Glyph(x,h-82,554,39,"T  自动试跑      J  车漆      Esc  返回",18,White,UI,L,true);
            if(Click(new Rect(x,h-90,126,57)))game.BeginDuel(true);
            if(Click(new Rect(x+130,h-90,94,57)))game.NextPaint();
            if(Click(new Rect(x+226,h-90,126,57)))game.Home();
            Glyph(w-470,h-87,400,43,(game.Bayan?"10.031":"5.903")+" KM     /     FIRST TO THE LINE",23,White,Label,R,true);
        }
        void Paused()
        {
            RectFill(0,0,w,h,A(Ink,.41f));Background(.81f);
            float x=w*.068f,y=h*.215f;
            Flag(x,62);
            Glyph(x,y-54,590,124,"PAUSED",98,White,Figure);
            float raceTime=game.IsPlayback?game.PlaybackTime:game.Versus?MistlineGame.RawTime(game.Car):game.Car.Elapsed;
            Glyph(x+3,y+72,500,40,"已暂停     /     "+(game.Eight?game.FieldLevel+"     /     ":"")+game.Weather.Label+"     ·     "+TimeText(raceTime),19,Fog);
            Item(x,y+154,330,"ESC","继续",game.Resume,true);
            Item(x,y+220,330,"BACK","重新起跑",game.RestartLine);
            Item(x,y+282,330,"P","摄影模式",game.Photo);
            Item(x,y+344,330,"F1","操作说明",game.Help);
            Item(x,y+406,330,"B","返回主菜单",game.Home);
            if(game.Eight)Item(x,y+468,330,"8","调整难度与阵容",game.ChooseField);
            else if(game.Versus)Item(x,y+468,330,"X","调整对手难度",()=>game.ChooseDuel());
            else if(!game.IsPlayback&&game.Car.Ranked&&game.Car.Book.HasBest)
                Item(x,y+468,330,"G",game.GhostEnabled?"关闭最佳影车":"开启最佳影车",game.ToggleGhost);
            Glyph(x,h-83,600,40,"Q    画质 "+Conditions.QualityTitle[game.Quality]+"        M    声音"+(game.SoundOff?"关":"开")+(game.Versus||game.IsPlayback?"":"        N    天气"),17,Fog);
        }
        void Count()
        {
            float s=w*.5f;
            int n=Mathf.Clamp(Mathf.CeilToInt(game.Countdown),1,3);
            Glyph(s-180,h*.253f-12,360,170,n.ToString(),147,White,Figure,C,true);
            for(int i=0;i<3;i++)RectFill(s-82+i*57,h*.253f+151,48,6,i<4-n?Orange:A(White,.36f));
            if(!game.DriverAid)Glyph(s-380,h-95,760,43,"W  加速       S  制动       A  D  转向       空格  手刹",19,White,UI,C,true);
        }
        void Telemetry()
        {
            var car=game.Car;
            float dist=game.DisplayDistance,speed=game.DisplaySpeed;
            float timer=game.IsPlayback?game.PlaybackTime:game.Eight?(float)game.Field.Player.Time:game.Versus?MistlineGame.RawTime(car):car.Elapsed;
            int passed=game.IsPlayback?0:car.PassedGates;
            if(game.IsPlayback)foreach(float s in game.Route.Gates)if(dist>=s)passed++;
            float x=55,y=38;
            RectFill(0,0,440,250,A(Ink,.47f),corner);
            RectFill(0,0,390,182,A(Ink,.32f),corner);
            Glyph(x,y-1,125,28,game.Bayan?"STAGE  08":"STAGE  07",21,Orange,Label,L,true);
            Glyph(x+106,y,306,27,game.CourseName+"   /   "+game.Weather.Label+"   /   "+game.Vehicle.Name,16,White,UI,L,true);
            Glyph(x-2,y+21,385,61,TimeText(timer),53,White,Figure,L,true);
            RectFill(x,y+90,231,4,A(White,.28f));
            RectFill(x,y+90,231*Mathf.Clamp01(dist/game.Route.Length),4,Orange);
            Glyph(x,y+101,131,30,"CP   "+passed.ToString("00")+" / "+game.Route.Gates.Length,19,White,Label,L,true);
            Glyph(x+115,y+101,116,30,Mathf.Max(0f,(game.Route.Length-dist)*.001f).ToString("0.00")+" KM",19,White,Label,R,true);
            if(game.Eight)FieldTower();
            else if(game.Versus)
            {
                RectFill(w,0,-482,226,A(Ink,.77f),corner);
                RectFill(w-353,y-8,315,game.DriverAid?116:80,A(Ink,.47f));
                RectFill(w-353,y-8,3,game.DriverAid?116:80,Orange);
                bool ahead=game.Leading;
                string order=game.Phase==GamePhase.Countdown?"GRID":ahead?"1 / 2":"2 / 2";
                string delta=game.Match.Rival.Finished?"对手已冲线":
                    Mathf.Abs(game.RivalGap)<.7f?"并排":(ahead?"领先  ":"落后  ")+Mathf.Abs(game.RivalGap).ToString("0.0")+" m";
                Glyph(w-213,y-5,157,62,order,49,White,Figure,R,true);
                Glyph(w-469,y+1,280,31,"双车对决   /   "+MistlineGame.PaceLabels[game.DuelLevel],17,Orange,UI,R,true);
                Glyph(w-470,y+33,281,32,delta,20,ahead?Mint:White,UI,R,true);
                if(game.DriverAid)Glyph(w-440,y+73,384,32,"自动试跑       F  跟拍       T  接管",17,Fog,UI,R,true);
            }
            else if(game.IsPlayback||game.DriverAid||!car.Ranked)
            {
                RectFill(w,0,-452,164,A(Ink,.67f),corner);
                string title=game.IsPlayback?(game.IsBestPlayback?"最佳回放":"上次回放")+"     F  跟拍":game.DriverAid?"自动试跑     F  跟拍     T  接管":"练习    不计最佳";
                Glyph(w-395,y,338,36,title,19,Orange,UI,R,true);
            }
            else PersonalBest();
            if(car.Penalty>.001f&&!game.IsPlayback&&!game.Versus)Glyph(w-390,game.Comparing?145:y+43,333,29,"累计罚时    +"+car.Penalty.ToString("0.00")+" s",17,Flame,UI,R,true);
            if(game.Bayan&&dist>=Stage.RimStart-135&&dist<Stage.RimEnd)
            {
                bool danger=dist>=Stage.RimStart;
                string info=danger?"右侧临崖   /   无护栏":"前方临崖   "+Mathf.CeilToInt(Stage.RimStart-dist)+" m";
                RectFill(x,y+143,201,34,A(Ink,.67f));
                RectFill(x,y+143,4,34,danger?Orange:White);
                Glyph(x+12,y+143,207,34,info,17,danger?Orange:White,UI,L,true);
            }
            if(game.IsPlayback?game.PlaySample.falling:car.Falling)
            {
                if(!game.IsPlayback)
                {
                    RectFill(w*.5f-150,h-115,300,49,A(Ink,.84f));
                    Glyph(w*.5f-150,h-115,300,49,game.Eight?"坠崖退赛    /    DNF":"驶出赛道     R  立即救援",21,Orange,UI,C,true);
                }
                return;
            }
            Turn turn=game.Route.NextTurn(dist);
            if(turn.Valid&&turn.InBend(dist)&&dist>turn.apex+2)turn=game.Route.NextTurn(dist,1);
            if(turn.Valid&&turn.DistanceTo(dist)<208)Pace(turn,dist,speed);
            if(!game.Rig.Inside)Tachometer(speed);
            if(game.Versus&&game.Phase==GamePhase.Drive)Proximity();
            Navigation(dist);
            if(car.WrongWay&&!game.IsPlayback)
                Glyph(w*.5f-300,h*.31f,600,62,"方向错误",34,Orange,UI,C,true);
            if(Time.unscaledTime<game.SplitEnd&&game.LastGate>0&&!game.IsPlayback)
            {
                int k=game.LastGate-1;
                string split=game.Versus?TimeText(car.Splits[k]-car.Penalty):car.Book.HasBest?game.Gap.ToString("+0.000;-0.000;0.000"):TimeText(car.Splits[k]);
                Glyph(w*.5f-275,154,550,42,"CP "+game.LastGate.ToString("00")+"      "+split,31,game.Gap>0?Orange:Mint,Figure,C,true);
            }
            if(game.SinceGo>=0&&game.SinceGo<.73f)
                Glyph(w*.5f-180,h*.25f,360,152,"GO",113,A(White,Mathf.Clamp01((.73f-game.SinceGo)*4)),Figure,C,true);
        }
        void Proximity()
        {
            if(!paint)return;
            var rear=game.Lens.RearFeed;
            if(rear)
            {
                float x=w-383,y=h-174;
                RectFill(x-8,y-8,346,126,A(Ink,.92f));
                GUI.color=Color.white;
                GUI.DrawTextureWithTexCoords(new Rect(x,y,330,110),rear,new Rect(1,0,-1,1),false);
                RectFill(x,y+82,90,28,A(Ink,.63f));
                Glyph(x+10,y+82,80,26,"REAR",16,White,Label);
            }
            if(game.Eight)
            {
                for(int k=1;k<FieldRace.Count;k++)
                {
                    var e=game.Field.At(k);
                    if(e.Active)BlindSpot(e.Car,e.Car.Position);
                }
            }
            else BlindSpot(game.Match.Rival,game.RivalPose);
        }
        void BlindSpot(Drive other,Vector3 position)
        {
            float lead=game.Car.Distance-other.Distance;
            float side=Vector3.Dot(position-game.Car.Position,game.Car.Road.right);
            if(lead>=6.8f||lead<= -4.45f||Mathf.Abs(side)<=1.37f||Mathf.Abs(side)>=6.2f)return;
            var warning=Mathf.Abs(side)<2.69f?Flame:Orange;
            if(game.Lens.RearFeed)RectFill(side<0?w-390:w-52,h-174,6,110,warning);
            float sign=Mathf.Sign(side);
            var point=new Vector2(side<0?37:w-37,h*.564f+Mathf.Clamp(lead*7,-30,47));
            RectFill(side<0?0:w,point.y-56,sign<0?126:-126,112,A(Ink,.48f),fade);
            for(int i=0;i<2;i++)
            {
                var elbow=point-Vector2.right*sign*i*17;
                var end=elbow-Vector2.right*sign*12;
                Segment(elbow,end+Vector2.up*17,6,warning);
                Segment(elbow,end-Vector2.up*17,6,warning);
            }
        }
        void Pace(Turn turn,float dist,float speed)
        {
            float remain=turn.DistanceTo(dist);
            int limit=turn.RecommendedKph(game.Weather.Wet,game.Bayan);
            float excess=speed*3.6f-limit;
            Color cue=excess>9 && remain<Mathf.Max(27,speed*2.1f)?Flame:turn.hairpin?Orange:White;
            float x=w*.5f-100,y=39;
            RectFill(x-15,y-10,229,87,A(Ink,.652f));
            RectFill(x-15,y-10,4,87,cue);
            float mid=x+29;
            var turnEnd=Vector2.zero;
            float radius=turn.hairpin?18f:24f;
            float angle=turn.hairpin?Mathf.PI*.98f:Mathf.Clamp(turn.angle*.016f,.74f,1.81f);
            Vector2 dir=Vector2.zero;
            Vector2 prev=new Vector2(mid-turn.side*radius*.8f,y+39);
            Segment(prev+Vector2.up*21,prev,6,cue);
            Vector2 center=prev+Vector2.right*radius*turn.side;
            for(int j=1;j<=16;j++)
            {
                float a=j/16f*angle;
                turnEnd=center+new Vector2(-Mathf.Cos(a)*turn.side,-Mathf.Sin(a))*radius;
                Segment(prev,turnEnd,6,cue);prev=turnEnd;
            }
            dir=new Vector2(Mathf.Sin(angle)*turn.side,-Mathf.Cos(angle));
            var extension=turnEnd+dir*12;
            Segment(turnEnd,extension,6,cue);
            var perp=new Vector2(-dir.y,dir.x);
            for(int sign=-1;sign<=1;sign+=2)Segment(extension,extension-dir*9+sign*perp*7,5.5f,cue);
            Glyph(x+80,y-2,126,39,remain<1?"TURN":Mathf.RoundToInt(remain)+" M",33,White,Figure,L,true);
            Glyph(x+80,y+37,126,26,limit+"  KM/H",21,cue,Label,L,true);
        }
        void Tachometer(float speed)
        {
            float right=w-57,bottom=h-47;
            RectFill(w,h,-525,-273,A(Ink,.655f),corner);
            int shown=Mathf.RoundToInt(Mathf.Abs(speed)*3.6f);
            float rpm=game.IsPlayback?Mathf.Clamp01(game.Vehicle.RpmAt(speed,game.ReplayGear)/(game.Vehicle.Redline+80f)):Mathf.Clamp01(game.Car.Rpm/(game.Vehicle.Redline+80f));
            int ratio=game.IsPlayback?game.ReplayGear:game.Car.Gear;
            var gear=ratio<0?"R":ratio.ToString();
            Glyph(right-322,bottom-165,239,139,shown.ToString(),133,White,Figure,R,true);
            Glyph(right-67,bottom-143,58,68,gear,54,rpm>.88?Flame:Orange,Figure,C,true);
            Glyph(right-65,bottom-80,65,34,"KM/H",21,White,Label,C,true);
            for(int j=0;j<23;j++)
            {
                float f=j/23f;
                Color tint=f>rpm?A(White,.316f):f>.841f?Flame:f>.64f?Orange:White;
                Slash(right-265+11.3f*j,bottom-20,15,8.4f,tint);
            }
        }
        void Navigation(float distance)
        {
            Vector2 at=new Vector2(152,h-98);
            RectFill(0,h,406,-350,A(Ink,.62f),corner);
            var q=game.Route.At(distance);
            float offset=game.IsPlayback?game.PlaySample.lateral:game.Car.Lateral;
            Vector3 centre=q.Offset(offset);
            Vector2 previous=Vector2.zero;
            for(int pass=0;pass<2;pass++)
            {
                for(int i=-5;i<=46;i++)
                {
                    float t=distance+i*4.6f;
                    var a=game.Route.At(Mathf.Clamp(t,game.Eight?game.Route.FirstStation:0,game.Route.Length)).pos-centre;
                    Vector2 xy=at+new Vector2(Vector3.Dot(a,q.right),-Vector3.Dot(a,q.forward))*1.196f;
                    if(i>-5)
                    {
                        float opacity=Mathf.Clamp01((46-i)/9f)*Mathf.Clamp01((xy.x-15)/32f)*Mathf.Clamp01((h-19-xy.y)/40f);
                        Color color=pass==0?A(Shadow,opacity*.8f):A(i<=0?Fog:White,opacity*(i<=0?.56f:.94f));
                        Segment(previous,xy,pass==0?9.2f:5.2f,color);
                        if(pass==1&&game.Route.OpenRight(t))
                        {
                            Vector2 dir=xy-previous;
                            Vector2 shift=new Vector2(-dir.y,dir.x).normalized*5.4f;
                            Segment(previous+shift,xy+shift,2.18f,A(Orange,opacity*.9f));
                        }
                    }
                    previous=xy;
                }
            }
            foreach(float gate in game.Route.Gates)
            {
                if(gate<distance || gate>distance+170)continue;
                Vector3 diff=game.Route.At(gate).pos-centre;
                Vector2 pt=at+new Vector2(Vector3.Dot(diff,q.right),-Vector3.Dot(diff,q.forward))*1.196f;
                Segment(pt+new Vector2(-7,-6),pt+new Vector2(7,6),7,Orange);
            }
            if(game.Eight)
            {
                for(int i=1;i<FieldRace.Count;i++)
                {
                    var e=game.Field.At(i);
                    float gap=e.Metres-distance;
                    if(!e.Active||gap< -24||gap>194)continue;
                    Vector3 diff=e.Car.Position-centre;
                    var p=at+new Vector2(Vector3.Dot(diff,q.right),-Vector3.Dot(diff,q.forward))*1.196f;
                    if(gap<28)p.x+=Mathf.Sign(e.Car.Lateral-offset)*10;
                    if(p.x<=10||p.x>=340||p.y>=h-58)continue;
                    Segment(p-Vector2.up*1.4f,p+Vector2.up*1.4f,14,Shadow);
                    Segment(p-Vector2.up*1.2f,p+Vector2.up*1.2f,10,game.TeamColour(e.Number));
                }
            }
            else if(game.Versus&&game.RivalGap<24&&game.RivalGap>-194)
            {
                Vector3 diff=game.Match.Rival.Position-centre;
                var p=at+new Vector2(Vector3.Dot(diff,q.right),-Vector3.Dot(diff,q.forward))*1.196f;
                if(Mathf.Abs(game.RivalGap)<13f)p.x+=Mathf.Sign(game.Match.Rival.Lateral-offset)*11;
                if(p.x>10&&p.x<340&&p.y<h-58)
                {
                    Segment(p-Vector2.up*1.9f,p+Vector2.up*1.9f,20,Shadow);
                    Segment(p-Vector2.up*1.5f,p+Vector2.up*1.5f,14,Mint);
                }
            }
            if(game.Comparing)PaceOnMap(at,q,centre);
            Segment(at+new Vector2(-8,9),at+new Vector2(0,-9),9,Orange);
            Segment(at+new Vector2(8,9),at+new Vector2(0,-9),9,Orange);
            Glyph(29,h-63,248,27,"ALT   "+Mathf.RoundToInt(q.pos.y+(game.Bayan?2500f:0f))+" M",18,White,Label,C,true);
        }
        void Finish()
        {
            Background(.929f);
            float x=w*.063f,y=h*.19f;
            Flag(x,56);
            var car=game.Car;
            Glyph(x+5,y-71,522,34,game.Vehicle.Name+"     /     "+game.Vehicle.DriveType,22,Fog,Label,L,true);
            if(game.Versus)
            {
                var rival=game.Match.Rival;
                Glyph(x,y-40,661,117,game.Leading?"VICTORY":"FINISH",97,White,Figure);
                string caption=(game.Leading?"率先冲线":"第二名")+"     /     "+MistlineGame.PaceLabels[game.DuelLevel]+(game.DriverAid?"    自动试跑":"");
                Glyph(x+5,y+79,590,45,caption,26,Orange);
                Glyph(x,y+123,602,109,TimeText(MistlineGame.RawTime(car)),86,White,Figure);
                string gap=rival.Finished?"对手用时    "+TimeText(MistlineGame.RawTime(rival)):"冲线时领先    "+Mathf.Abs(game.RivalGap).ToString("0.0")+" m";
                Glyph(x+4,y+239,625,39,gap,21,White);
                Glyph(x+4,y+278,625,39,$"接触    {game.Match.Contacts}       擦碰护栏    {car.Hits}       回正    {car.Resets}",18,Fog);
                Item(x,y+356,333,"ENTER","再跑一次",()=>game.BeginDuel(false),true);
                Item(x,y+421,333,"X","更换对手难度",()=>game.ChooseDuel());
                Item(x,y+481,333,"B","返回主菜单",game.Home);
                return;
            }
            Glyph(x,y-40,532,117,"FINISH",97,White,Figure);
            string summary=game.InPractice?"路段练习完成":game.DriverAid?"自动试跑完成":!car.Ranked?"练习完成":car.Book.NewBest?"个人新纪录":"赛段完成";
            if(!game.InPractice&&!game.DriverAid&&car.Ranked)
            {
                float before=car.Book.BestAtStart;
                float change=car.Elapsed-before;
                if(before>0)
                {
                    string diff=Mathf.Abs(change)<.0005f?"持平":(change<0?"快 ":"慢 ")+Mathf.Abs(change).ToString("0.000")+" s";
                    summary+="     /     "+diff+"     原最佳  "+TimeText(before);
                }
                else if(car.Book.NewBest)summary="首次完赛     /     已记录最佳影车";
            }
            Glyph(x+5,y+79,680,45,summary,25,Orange);
            Glyph(x,y+123,602,109,TimeText(car.Elapsed),86,White,Figure);
            Glyph(x+4,y+239,611,39,$"检查点   {car.PassedGates} / {game.Route.Gates.Length}       碰撞   {car.Hits}       回正   {car.Resets}",19,Fog);
            Glyph(x+4,y+278,612,39,"累计罚时   +"+car.Penalty.ToString("0.00")+" s      "+(!string.IsNullOrEmpty(car.Book.SaveError)?"未能保存成绩":car.Book.HasBest?"最佳   "+TimeText(car.Book.BestTime):""),18,Fog);
            Item(x,y+356,333,"ENTER","再跑一次",()=>{if(game.InPractice)game.RestartLine();else game.Begin(false);},true);
            Item(x,y+421,333,"B","返回主菜单",game.Home);
            if(car.Book.HasLast)Item(x,y+481,333,"Y","上次驾驶回放",()=>game.Playback(true));
        }
        void Lookout()
        {
            var site=game.CurrentSite;
            RectFill(0,0,610,236,A(Ink,.73f),corner);
            RectFill(0,h,w,-164,A(Ink,.51f),fade);
            string counter=(game.SiteIndex+1).ToString("00")+"   /   "+game.Sites.Length.ToString("00");
            Slash(57,48,18,7,Orange);
            Slash(69,48,18,7,Orange);
            Glyph(96,37,405,37,counter+"      "+site.english,22,White,Label,L,true);
            Glyph(55,76,590,57,site.name,34,White,UI,L,true);
            Glyph(57,133,520,35,(site.station*.001f).ToString("0.000")+"  KM    /    "+game.Weather.Label,18,Fog,UI,L,true);
            Glyph(56,h-84,w-112,44,"←  →  换景       空格  "+(game.Touring?"停留":"轮播")+"       N  天气       P  自由摄影       K  拍照       H  隐藏",19,White,UI,L,true);
            Glyph(w-430,h-84,373,44,"Enter  从此段练习       Tab  返回",19,Orange,UI,R,true);
        }
        void Photo()
        {
            Glyph(56,38,550,33,game.Bayan?"PHOTO    /    08":"PHOTO    /    07",26,White,Figure,L,true);
            Glyph(w-570,38,516,33,$"{game.Rig.PhotoFov:0}°     /     {game.Rig.PhotoRadius:0.0} M     /     EXP   {game.Lens.Exposure:0.00}",23,White,Label,R,true);
            Glyph(w*.5f-620,h-72,1240,36,"拖动环绕     滚轮变焦     ,  .  曝光     L  水滴     H  隐藏     K  拍照     P  返回",18,White,UI,C,true);
        }
        void Help()
        {
            RectFill(0,0,w,h,A(Ink,.9f));
            float x=w*.5f-504,y=h*.5f-340;
            Glyph(x,y,765,93,"DRIVER   GUIDE",74,White,Figure);
            Glyph(x+1,y+100,760,46,"驾驶说明    /    "+game.CourseName+"         主菜单 ← → 切换赛道",26,Orange);
            string[,] left={{"W   /   ↑","加速"},{"S   /   ↓","制动，停稳后按住倒车"},{"A   D","左转与右转"},{"SPACE","手刹"},{"C   I   V","切换视角、座舱、按住回头"},{"R","救援，八车赛不可用"},{"BACKSPACE","重新起跑"}};
            string[,] right={{"T","自动试跑或接管"},{"N","切换天气"},{"P   /   K","摄影模式与无界面截图"},{"Q   /   M","切换画质与声音"},{"G   /   H","最佳影车和实时差距 / 界面"},{"F3","帧率和分辨率"},{"ESC","暂停或返回"}};
            for(int col=0;col<2;col++)for(int k=0;k<7;k++)
            {
                var list=col==0?left:right;
                float a=x+col*536,b=y+176+k*53;
                RectFill(a,b,463,1,A(White,.223f));
                Glyph(a,b,148,49,list[k,0],22,Orange,Label);
                Glyph(a+145,b,316,49,list[k,1],19,White);
            }
            Glyph(x,y+554,1100,34,"8  八车竞速      X  双车对决      Tab  观景      J  车漆      F  跟拍      B  上次回放      Y  最快回放      ←  →  跳转",17,Fog);
            Glyph(x,y+595,1100,32,"主菜单按 Z 选车。八车赛按 Tab 切难度，起跑后按 Tab 看排名。坠崖退赛。练习、中途换天气和自动试跑不计最佳。",17,Fog);
            Item(x,y+642,245,"F1","返回",game.Help,true);
        }
        public void Release()
        {
            UnityEngine.Object.Destroy(fade);UnityEngine.Object.Destroy(corner);UnityEngine.Object.Destroy(stroke);
        }
    }
}
