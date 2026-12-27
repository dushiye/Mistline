using UnityEngine;

namespace Mistline
{
    public sealed partial class MistlineHUD
    {
        static readonly string[] Grades={"","入门","新秀","进阶","熟练","高手","精英","专家"};
        void FieldSide(float solid)
        {
            RectFill(0,0,solid,h,A(Ink,.92f));
            RectFill(solid,0,Mathf.Min(w-solid,480),h,A(Ink,.92f),fade);
        }
        void EntryNumber(float x,float y,FieldRace.Entry e,float row)
        {
            Color tag=game.TeamColour(e.Number);
            RectFill(x,y+(row-23)*.5f,6,23,tag);
            Glyph(x+15,y-1,44,row,e.Number.ToString("00"),23,White,Figure,L,true);
        }
        void FieldEntry()
        {
            var race=game.Field;
            float x=Mathf.Max(48,w*.054f),y=(h-900)*.5f;
            FieldSide(x+385);
            Flag(x,y+51);
            Glyph(x-2,y+89,408,85,"八车竞速",54,White,UI,L,true);
            Glyph(x+265,y+115,190,40,"GRID   /   08",26,Orange,Figure);
            Glyph(x+1,y+175,535,36,game.CourseName+"     /     "+game.Weather.Label+"     /     "+(game.Bayan?"10.031 km":"5.903 km"),20,Fog);
            Glyph(x+1,y+225,142,38,"发车顺序",18,Orange);
            Badge(x+102,y+232,31,"←");Badge(x+176,y+232,31,"→");
            Glyph(x+131,y+223,48,42,(race.Heat%7+1).ToString("00"),21,White,Label,C);
            if(Click(new Rect(x+94,y+225,43,42))){game.SelectFieldGrid(-1);return;}
            if(Click(new Rect(x+170,y+225,52,42))){game.SelectFieldGrid(1);return;}
            Glyph(x+267,y+225,145,38,"车手水平",18,Fog,UI,R);
            for(int i=0;i<FieldRace.Count;i++)
            {
                var e=race.InSlot(i);
                float top=y+274+i*42;
                bool me=e==race.Player;
                RectFill(x,top,422,1,A(White,.153f));
                if(me){RectFill(x,top,422,42,A(Orange,.18f));RectFill(x,top,3,42,Orange);}
                Glyph(x+11,top,38,42,(i+1).ToString("00"),20,me?Orange:Fog,Label);
                EntryNumber(x+65,top,e,42);
                Glyph(x+131,top,114,42,me?"你  /  GT-07":e.Name,20,me?Orange:White);
                if(me)Glyph(x+243,top,169,42,"玩家",18,Orange,UI,R);
                else
                {
                    for(int j=0;j<7;j++)RectFill(x+260+j*13,top+18,10,6,j<e.Skill?Orange:A(White,.18f));
                    Glyph(x+354,top,58,42,Grades[e.Skill],17,Fog,UI,R);
                }
            }
            Glyph(x,y+624,484,37,game.Bayan?"坠崖立即退赛，全场无救援。":"按冲线先后排名，全场无救援。",20,Orange,UI,L,true);
            Item(x,y+679,422,"ENTER","开始比赛",()=>game.BeginField(false),true);
            Item(x,y+741,209,"N","天气   "+game.Weather.Label,game.CycleWeather);
            Item(x+222,y+741,200,"T","自动试跑",()=>game.BeginField(true));
            Glyph(x,y+814,521,42,"F  电影跟拍       J  车漆       Esc  返回",18,Fog,UI,L,true);
            if(Click(new Rect(x,y+810,125,49)))game.SwitchFilm();
            else if(Click(new Rect(x+126,y+810,93,49)))game.NextPaint();
            else if(Click(new Rect(x+219,y+810,146,49)))game.Home();
        }

        static string RaceGap(FieldRace.Entry e,FieldRace.Entry driver)
        {
            if(e.Retired)return "退赛";
            if(e==driver)return "GT-07";
            if(!e.Active)return "冲线";
            float dist=e.Metres-driver.Metres;
            return Mathf.Abs(dist)<.5f?"并排":dist.ToString("+0;-0;0")+" m";
        }
        void FieldTower()
        {
            var f=game.Field;
            if(f.Out)return;
            int shown=game.FullStandings?8:3;
            int first=Mathf.Clamp(f.PlayerRank-2,0,FieldRace.Count-shown);
            float x=w-310,y=39,height=77+shown*32+(game.DriverAid?32:0);
            RectFill(w,0,-412,height+100,A(Ink,.52f),corner);
            RectFill(x,y,265,height,A(Ink,.68f));
            RectFill(x,y,3,65,Orange);
            Glyph(x+16,y+1,155,34,f.Retired==0?"八车竞速":("退赛  "+f.Retired+" 辆"),19,f.Retired==0?White:Orange,UI,L,true);
            Glyph(x+16,y+29,160,34,game.FullStandings?"Tab   收起":"Tab   全部排名",15,Fog);
            Glyph(x+133,y-2,72,65,f.PlayerRank.ToString(),52,Orange,Figure,R,true);
            Glyph(x+211,y+10,46,49,"/ 8",29,White,Label,L,true);
            for(int i=0;i<shown;i++)
            {
                int rank=first+i;
                var e=f.InPlace(rank);
                bool me=e==f.Player;
                float row=y+68+i*32;
                if(me)RectFill(x,row,265,32,A(Orange,.22f));
                Glyph(x+13,row,28,32,(rank+1).ToString(),18,me?Orange:Fog,Label);
                RectFill(x+37,row+8,5,16,game.TeamColour(e.Number));
                Glyph(x+51,row,33,32,e.Number.ToString("00"),18,White,Figure);
                Glyph(x+93,row,62,32,e.Name,17,me?Orange:White);
                Glyph(x+153,row,99,32,RaceGap(e,f.Player),16,me?Orange:e.Retired?Flame:Fog,UI,R,true);
            }
            if(game.DriverAid)Glyph(x+16,y+height-39,241,33,"自动试跑     T  接管     F  跟拍",16,Fog);
        }
        void Classify()
        {
            var f=game.Field;
            float x=Mathf.Max(49,w*.054f),y=(h-900)*.5f;
            FieldSide(x+569);
            Flag(x,y+49);
            Glyph(x+275,y+47,320,32,"八车竞速    /    "+game.Weather.Label,18,Fog,UI,R,true);
            string big=f.Out?"DNF":f.PlayerRank==1?"VICTORY":"P"+f.PlayerRank.ToString("00");
            Glyph(x-3,y+74,438,114,big,f.PlayerRank==1&&!f.Out?93:107,White,Figure,L,true);
            string headline=f.Out?"坠崖退赛":"第 "+f.PlayerRank+" 名";
            Glyph(x+357,y+95,238,51,headline,33,Orange,UI,R,true);
            Glyph(x+306,y+145,289,41,f.Out?"出界   "+(f.Player.Metres*.001f).ToString("0.000")+" km":TimeText((float)f.Player.Time),23,White,UI,R,true);
            Glyph(x,y+195,441,42,game.CourseName+"    /    "+(game.DriverAid?"自动试跑":"比赛结果"),20,White);
            Glyph(x+341,y+196,254,40,f.Classified?"完赛  "+(FieldRace.Count-f.Retired)+"     退赛  "+f.Retired:"其余车手比赛中   "+f.Completed+" / 8",17,f.Classified?Mint:Orange,UI,R);
            RectFill(x,y+247,601,2,A(White,.48f));
            Glyph(x+8,y+254,70,39,"排名",16,Fog);
            Glyph(x+81,y+254,121,39,"车号   车手",16,Fog);
            Glyph(x+233,y+254,72,39,"发车位",16,Fog,UI,C);
            Glyph(x+305,y+254,142,39,"用时",16,Fog,UI,R);
            Glyph(x+448,y+254,143,39,"差距  /  秒",16,Fog,UI,R);
            for(int i=0;i<FieldRace.Count;i++)
            {
                var e=f.InPlace(i);
                bool me=e==f.Player;
                float row=y+294+i*47;
                var tint=me?Orange:White;
                RectFill(x,row,601,1,A(White,.16f));
                if(me){RectFill(x,row,601,47,A(Orange,.18f));RectFill(x,row,4,47,Orange);}
                Glyph(x+15,row,45,47,(i+1).ToString("00"),25,me?Orange:i==0&&!e.Retired?Mint:Fog,Figure);
                EntryNumber(x+81,row,e,47);
                Glyph(x+135,row,97,47,e.Name,20,tint);
                Glyph(x+233,row,72,47,e.Slot.ToString("00"),20,me?Orange:Fog,Label,C);
                if(e.Retired)
                {
                    Glyph(x+282,row,165,47,e.Status==FieldRace.State.Cliff?"坠崖退赛":"未完赛",18,me?Orange:Flame,UI,R);
                    Glyph(x+456,row,135,47,(e.Metres*.001f).ToString("0.000")+" km",20,Fog,Label,R);
                }
                else if(e.Active)
                {
                    Glyph(x+301,row,146,47,"比赛中",17,Fog,UI,R);
                    Glyph(x+456,row,135,47,Mathf.FloorToInt(100*e.Metres/game.Route.Length)+" %",20,Fog,Label,R);
                }
                else
                {
                    Glyph(x+304,row,143,47,TimeText((float)e.Time),24,tint,Label,R);
                    string delta=i==0?"LEADER":"+"+(e.Time-f.InPlace(0).Time).ToString("0.000");
                    Glyph(x+450,row,141,47,delta,20,me?Orange:i==0?Mint:Fog,Label,R);
                }
            }
            RectFill(x,y+670,601,1,A(White,.2f));
            Glyph(x,y+686,682,39,f.Retired>0?"退赛车辆按出界前的里程排在完赛车辆之后。":"按冲线时间排名       与其他车辆接触   "+f.Contacts+" 次",17,Fog);
            Item(x,y+747,285,"ENTER","再跑一场",()=>game.BeginField(false),true);
            Item(x+309,y+747,292,"8","查看发车阵容",game.ChooseField);
            Glyph(x,y+814,475,42,"B  返回主菜单        T  自动试跑",18,White);
            if(Click(new Rect(x,y+810,143,49)))game.Home();
            else if(Click(new Rect(x+146,y+810,150,49)))game.BeginField(true);
        }
    }
}
