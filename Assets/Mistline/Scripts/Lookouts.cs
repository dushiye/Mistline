using UnityEngine;

namespace Mistline
{
    /// <summary>All compositions run in the same world, with the active weather and road tangent.</summary>
    public static class Lookouts
    {
        public readonly struct Site
        {
            public readonly string name,english,view;
            public readonly float station,lateral;
            public Site(string name, string english, float station, string view, float lateral=0)
            {
                this.name=name;this.english=english;this.station=station;this.view=view;this.lateral=lateral;
            }
        }
        public static readonly Site[] Places={
            new Site("镜湖吊桥","THE CROSSING",633f,"vista",1.48f),
            new Site("杉林高岸","LAKESHORE",633f,"spur",1.48f),
            new Site("雾口","RIVER BEND",58f,"hero"),
            new Site("青石回头弯","SLATE HAIRPIN",825f,"chase"),
            new Site("云中折返","THE SWITCHBACK",1500f,"aerial"),
            new Site("临崖弯","CLIFFSIDE",1545f,"nose"),
            new Site("落水岩","THE FALLS",2090f,"waterfall"),
            new Site("风雨廊","THE GALLERY",3757f,"chase"),
            new Site("暮色杉道","SILVER FIRS",5038f,"hero"),
            new Site("山顶直道","SUMMIT RUN",5750f,"chase")
        };
        public static readonly Site[] Grassland={
            new Site("天山断崖","THE PRECIPICE",3278f,"rim",.75f),
            new Site("开都河曲","RIVER OF LIGHT",4164f,"kaidu",1.05f),
            new Site("夏牧场","SUMMER CAMP",1044f,"camp"),
            new Site("草坡折返","SADDLE TURN",1397f,"aerial"),
            new Site("上崖入口","THE APPROACH",2762f,"chase"),
            new Site("碎石发夹弯","SHALE HAIRPIN",4230f,"chase"),
            new Site("高山牧道","SHEPHERD'S ROAD",4560f,"low"),
            new Site("雪峰山口","SNOW RIDGE",5410f,"kaidu"),
            new Site("风口","CROSSWIND",6515f,"aerial"),
            new Site("河谷长弯","THE MEANDER",6314f,"valley"),
            new Site("回头坡","THE DESCENT",8660f,"chase"),
            new Site("冲线直道","FLYING FINISH",9989f,"hero")
        };
        public static void Frame(CameraRig rig,RoadPoint q,string kind,float slide=0)
        {
            var p=q.pos;var f=q.forward;var r=q.right;var u=q.up;
            p+=r*slide*.34f;
            switch(kind)
            {
                case "rim":rig.Frame(p-f*10.8f+r*(8.61f+slide)+u*3.06f,p+u*.36f+f*3.65f,Vector3.up,43f);break;
                case "kaidu":rig.Frame(p-f*5.77f-r*4.8f+u*3.04f,p+r*2.35f+f*1.33f,Vector3.up,53f);break;
                case "camp":rig.Frame(p-f*8.56f+r*3.57f+u*1.56f,p+u*.64f+f*3.72f-r*2.5f,Vector3.up,45);break;
                case "summit":rig.Frame(p+u*17.3f-f*21.2f+r*(19+slide*4),p+u*2.2f+f*11.65f,Vector3.up,54);break;
                case "vista":rig.Frame(new Vector3(217.671f,119.364f,44.230f)+new Vector3(slide*.73f,slide*.21f,0),
                    new Vector3(215.928f,116.784f,24.306f)-Vector3.right*slide*.15f,Vector3.up,45.577f);break;
                case "spur":rig.Frame(new Vector3(213.436f,127.336f,55.390f)+new Vector3(.81f*slide,.34f*slide,.38f*slide),
                    new Vector3(214.134f,122.257f,35.402f),Vector3.up,56.61f);break;
                case "rill":rig.Frame(new Vector3(-179.97f,189.6f,320.22f),new Vector3(-183.9f,192.1f,311.3f),Vector3.up,60f);break;
                case "waterfall":rig.Frame(p-f*7.52f+u*1.68f+r*2.2f,p+u*2.25f+f*5.21f-r*2.9f,Vector3.up,53f);break;
                case "hero":rig.Frame(p-f*5.55f+r*2.718f+u*1.468f,p+u*.79f+f*.76f,Vector3.up,39);break;
                case "nose":rig.Frame(p+f*6.35f+u*1.413f-r*1.93f,p+u*.7f,u,39);break;
                case "valley":rig.Frame(p+u*4.96f-f*7-r*2.44f,p+u*1.15f+f*2+r*3,Vector3.up,53);break;
                case "aerial":rig.Frame(p+u*102-f*45+r*14+r*slide*7,p+f*22,Vector3.up,57);break;
                case "low":rig.Frame(p-f*5.78f+u*1.214f+r*1.87f,p+f*.91f+u*.67f,Vector3.up,40);break;
                default:rig.Frame(p-f*6.86f+u*2.49f,p+f*4.9f+u*.83f,Vector3.up,47);break;
            }
        }
    }
}
