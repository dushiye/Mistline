using UnityEngine;

namespace Mistline
{
    public sealed partial class MistlineHUD
    {
        // Deterministic measurements from Tests/Garage on the
        // shipping 120 Hz model. Each row uses the same start state and inputs.
        static readonly float[,] data={
            {3.905f,4.222f,56.83f,10.73f},
            {5.646f,5.627f,61.17f,14.10f},
            {3.657f,4.601f,46.57f,11.86f},
            {4.218f,2.927f,66.94f,11.44f}};
        static readonly string[] Axle={"四驱","前驱","四驱","后驱"};
        static readonly string[] Views={"后侧","前侧","侧面"};

        void GarageEntry()
        {
            var box=new Rect(w-387,h-151,328,52);
            bool hover=!game.IsTesting&&box.Contains(Event.current.mousePosition);
            RectFill(w-387,h-151,328,105,A(Ink,.70f));
            RectFill(w-387,h-151,3,52,Orange);
            if(hover)RectFill(w-384,h-151,325,52,A(Orange,.95f));
            Badge(w-367,h-138,30,"Z",hover);
            Glyph(w-325,h-151,82,52,"车库",20,hover?Ink:Orange,UI);
            Glyph(w-249,h-152,172,52,game.Vehicle.Name,26,hover?Ink:White,Figure,R);
            if(Click(box))game.OpenGarage();
        }

        void Stat(float x,float y,string label,string number,float value)
        {
            Glyph(x,y,219,34,label,18,Fog,UI);
            RectFill(x+201,y+15,119,5,A(White,.21f));
            RectFill(x+201,y+15,119*Mathf.Clamp01(value),5,Orange);
            Glyph(x+326,y-1,112,34,number,24,White,Label,R);
        }

        void Garage()
        {
            var car=game.Preview;
            int index=car.Index;
            float x=w*.052f;
            RectFill(0,0,Mathf.Max(732,w*.59f),h,A(Ink,.998f),fade);
            RectFill(0,0,Mathf.Max(665,w*.505f),h,A(Ink,.79f),fade);
            RectFill(0,h-242,w,242,A(Ink,.96f));
            RectFill(0,h-242,w,1,A(White,.24f));

            for(int i=0;i<3;i++)Slash(x+i*10,51,20,5,i==2?White:Orange);
            Glyph(x+48,43,200,35,"MISTLINE     /     GARAGE",21,White,Label);
            Glyph(x+271,44,174,36,"车型选择",19,Fog,UI,R);
            // Scope the displayed PB to this car, stage and weather.
            if(game.PreviewBest>0)
            {
                float left=w-x-347;
                RectFill(left,44,347,77,A(Ink,.83f));
                RectFill(left,44,3,77,Ice);
                Glyph(left+16,50,203,29,game.CourseName+"   /   "+game.Weather.Label,16,Fog,UI);
                Glyph(left+16,80,147,31,"个人最佳",19,Ice,UI);
                Glyph(left+151,55,180,54,TimeText(game.PreviewBest),37,White,Figure,R);
            }
            Glyph(x-2,87,535,96,car.Name,77,White,Figure);
            RectFill(x,192,65,29,Orange);
            Glyph(x,190,65,32,car.DriveType,20,Ink,Figure,C);
            Glyph(x+80,188,352,36,Axle[index]+"    /    "+car.Character,21,White,UI,L,true);
            Glyph(x,243,205,35,car.Engine+"    /    "+car.GearCount+" AT",23,White,Label);
            Glyph(x+178,243,121,35,car.Power+" kW",23,White,Label,C);
            Glyph(x+301,243,137,35,car.Mass+" kg",23,White,Label,R);
            RectFill(x,287,439,1,A(White,.30f));
            Glyph(x,300,216,29,"性能对比",17,Orange,UI);
            Glyph(x+185,300,254,29,"横条越长表现越好",15,Fog,UI,R);

            Stat(x,339,"干地   0 - 100 km/h",data[index,0].ToString("0.00")+" s",data[2,0]/data[index,0]);
            Stat(x,377,"干地   100 - 160 km/h",data[index,1].ToString("0.00")+" s",data[3,1]/data[index,1]);
            Stat(x,415,"湿砂石   刹停距离",data[index,2].ToString("0.0")+" m",data[2,2]/data[index,2]);
            Stat(x,453,"入弯   车头转角",data[index,3].ToString("0.0")+"°",data[index,3]/data[1,3]);
            Stat(x,491,"风阻面积   CdA",car.DragArea.ToString("0.00")+" m²",(float)(VehicleSpec.Finch.DragArea/car.DragArea));
            Glyph(x,537,538,28,"100 km/h 刹停   ·   65 km/h 同幅转向 0.6 秒",15,Fog,UI);
            RectFill(x,585,3,25,Orange);
            Glyph(x+13,577,526,42,car.Tip,17,White,UI,L,true);

            float paintX=w-x-270, paintY=h-314;
            RectFill(paintX-16,paintY-11,290,55,A(Ink,.82f));
            Badge(paintX,paintY+2,27,"J");
            Glyph(paintX+39,paintY-1,89,33,CarVisual.Colours[game.PreviewPaint],17,White,UI,L);
            for(int i=0;i<CarVisual.Finishes.Length;i++)
            {
                float px=paintX+122+24*i;
                RectFill(px,paintY+5,20,20,CarVisual.Finishes[i]);
                if(game.PreviewPaint==i)RectFill(px,paintY+29,20,3,White);
                if(Click(new Rect(px-1,paintY-1,23,36)))game.PaintPreview(i);
            }
            if(Click(new Rect(paintX-7,paintY-10,125,50)))game.PaintPreview();

            float span=(w-2*x)/VehicleSpec.Count;
            for(int i=0;i<VehicleSpec.Count;i++)
            {
                var option=VehicleSpec.At(i);
                float left=x+span*i;
                float top=h-212;
                var area=new Rect(left,top,span-9,92);
                bool chosen=index==i;
                bool over=!game.IsTesting&&area.Contains(Event.current.mousePosition);
                Color tint=chosen?Ink:White;
                RectFill(left,top,span-9,92,chosen?Orange:A(White,over?.18f:.074f));
                RectFill(left,top,span-9,3,chosen?White:A(White,.17f));
                Glyph(left+15,top+12,35,34,"0"+(i+1),22,chosen?Ink:Orange,Label);
                Glyph(left+55,top+7,209,43,option.Name,30,tint,Figure);
                Glyph(left+55,top+47,206,32,option.DriveType+"   /   "+option.Character,16,chosen?Ink:Fog,UI);
                if(game.Vehicle==option)
                {
                    RectFill(left+16,top+58,19,3,chosen?Ink:Mint);
                    RectFill(left+16,top+64,13,3,chosen?Ink:Mint);
                }
                if(Click(area))game.ShowVehicle(i);
            }

            float y=h-79;
            Badge(x,y,30,"←");Badge(x+39,y,30,"→");
            Glyph(x+84,y-4,136,35,"切换车型",18,White,UI);
            if(Click(new Rect(x-8,y-9,44,48)))game.ShowVehicle(index-1);
            if(Click(new Rect(x+36,y-9,48,48)))game.ShowVehicle(index+1);
            Badge(x+205,y,30,"C");
            Glyph(x+248,y-4,151,35,"视角   "+Views[game.GarageAngle],18,White,UI);
            if(Click(new Rect(x+195,y-12,176,53)))game.AnglePreview();
            Badge(x+393,y,30,"J");
            Glyph(x+435,y-4,105,35,"车漆",18,White,UI);
            if(Click(new Rect(x+384,y-12,111,53)))game.PaintPreview();
            float right=w-x-9;
            Item(right-471,y-13,191,"ESC","取消",()=>game.CloseGarage(false));
            Item(right-257,y-13,257,"ENTER","选用此车",()=>game.CloseGarage(true),true);
        }
    }
}
