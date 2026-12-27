using UnityEngine;

namespace Mistline
{
    public sealed partial class MistlineHUD
    {
        static readonly Color Ice=new Color(.319f,.903f,1f);
        void PaceToggle(float x,float y)
        {
            var area=new Rect(x-6,y,197,54);
            bool active=game.GhostEnabled;
            Badge(x,y+14,29,"G");
            var tint=active?Ice:Fog;
            if(!game.IsTesting&&area.Contains(Event.current.mousePosition))tint=White;
            Glyph(x+40,y,158,54,"最佳影车   "+(active?"开":"关"),17,tint,UI,L,true);
            if(Click(area))game.ToggleGhost();
        }

        void PersonalBest()
        {
            if(!paint)return;
            var book=game.Car.Book;
            float x=w-380,y=36;
            if(!game.Comparing)
            {
                if(book.HasBest||game.Phase==GamePhase.Countdown||game.Car.Elapsed<3)
                {
                    RectFill(w,0,-467,154,A(Ink,.67f),corner);
                    if(book.HasBest)
                    {
                        Glyph(x,y,325,36,"PB     "+TimeText(book.BestTime),26,White,Label,R,true);
                        if(game.Phase==GamePhase.Countdown)
                            Glyph(x,y+37,325,32,game.GhostEnabled?"G    最佳影车开启":"G    最佳影车关闭",17,game.GhostEnabled?Ice:Fog,UI,R,true);
                    }
                    else Glyph(x-69,y,394,36,"首次完赛后记录最佳影车",18,Fog,UI,R,true);
                }
                return;
            }
            var p=game.Pace;
            float metres=Mathf.Abs(p.metres);
            bool even=metres<.05f;
            Color tint=even?White:p.metres>0?Mint:Orange;
            RectFill(w,0,-500,250,A(Ink,.52f),corner);
            RectFill(x,y,331,102,A(Ink,.71f));
            RectFill(x,y,3,102,Ice);
            RectFill(x+16,y+12,35,22,Ice);
            Glyph(x+16,y+11,35,23,"PB",18,Ink,Figure,C);
            Glyph(x+62,y+5,124,34,p.finished?"影车已冲线":"个人最佳",17,Ice,UI,L,true);
            Glyph(x+177,y+2,138,38,TimeText(book.BestTime),24,White,Label,R,true);
            Glyph(x+16,y+41,60,47,even?"持平":p.metres>0?"领先":"落后",21,tint,UI,L,true);
            string distance=metres<999.95f?metres.ToString("0.0")+" m":(metres*.001f).ToString("0.000")+" km";
            Glyph(x+71,y+37,127,51,distance,32,White,Figure,L,true);
            float delta=p.delta;
            string gap=!p.hasTime?"--":Mathf.Abs(delta)<.005f?"0.00 s":delta.ToString("+0.00;-0.00;0.00")+" s";
            Glyph(x+180,y+38,135,50,gap,Mathf.Abs(delta)>999?24:29,tint,Label,R,true);

            // The moving bar is centred on a tie. It fills over the first two
            // seconds either way. The number continues beyond this range.
            RectFill(x+16,y+90,299,3,A(White,.22f));
            float middle=x+165.5f;
            if(p.hasTime)RectFill(middle,y+90,Mathf.Clamp(-delta*.5f,-1,1)*149.5f,3,tint);
            RectFill(middle-1,y+87,2,9,White);
            float onStage=Mathf.Clamp01(p.frame.distance/game.Route.Length);
            RectFill(55+231*onStage-2,124,4,12,Ink);
            RectFill(55+231*onStage-1.5f,124,3,12,Ice);
            if(game.GhostVisible&&game.Phase==GamePhase.Drive)PaceMarker(p.frame);
        }

        // Project the roof of the recorded car through the active camera. This
        // also tracks a faster player looking back, or the replay falling away.
        void PaceMarker(GhostFrame frame)
        {
            if(game.SinceGo>=0&&game.SinceGo<.73f)return;
            Vector3 top=frame.position+frame.rotation*Vector3.up*1.56f;
            Vector3 point=game.View.WorldToViewportPoint(top);
            float x=point.x*w,y=(1-point.y)*h;
            if(point.z<2||x<35||x>w-35||y<69||y>h-112)return;
            if(y<239&&(x<342||x>w-400||Mathf.Abs(x-w*.5f)<177))return;
            var tip=new Vector2(x,y-5);
            RectFill(x-23,y-50,46,25,A(Ink,.86f));
            Glyph(x-23,y-52,46,27,"PB",20,Ice,Figure,C,true);
            for(int side=-1;side<=1;side+=2)
            {
                var arm=tip+new Vector2(12*side,-10);
                Segment(tip,arm,7,Shadow);
                Segment(tip,arm,4.5f,Ice);
            }
        }

        void PaceOnMap(Vector2 at,RoadPoint road,Vector3 centre)
        {
            var p=game.Pace;
            if(!paint||!game.Comparing||p.metres>23||p.metres< -206)return;
            Vector3 diff=p.frame.position-centre;
            var pt=at+new Vector2(Vector3.Dot(diff,road.right),-Vector3.Dot(diff,road.forward))*1.196f;
            if(pt.x<=14||pt.x>=337||pt.y>=h-58)return;
            // The hollow diamond remains readable around the orange player arrow.
            float size=Mathf.Abs(p.metres)<11?14:9;
            for(int pass=0;pass<2;pass++)
            {
                float width=pass==0?7:4;
                Color c=pass==0?Shadow:Ice;
                Vector2 dx=Vector2.right*size,dy=Vector2.up*size;
                Segment(pt-dy,pt+dx,width,c);Segment(pt+dx,pt+dy,width,c);
                Segment(pt+dy,pt-dx,width,c);Segment(pt-dx,pt-dy,width,c);
            }
        }
    }
}
