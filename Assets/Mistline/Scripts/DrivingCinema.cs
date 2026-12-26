using UnityEngine;

namespace Mistline
{
    /// <summary>Distance-based cuts stay in sync on a live demo and on a player's own saved run.</summary>
    public static class DrivingCinema
    {
        // 0..3 are the driving views. The tracking vehicles move along the surveyed
        // road, independent of body roll, with enough clearance from archways and walls.
        public const int Track=4, Front=5, Crossing=6, Switchback=7, Spray=8, Falls=9,
                         Valley=10, Hairpin=11, Chase=12;
        static readonly int[] cycle={Track,Chase,Front,Valley,Spray,Chase,Track,Front};
        public static int At(float s)
        {
            if(s<92)return Track;
            if(s<195)return Front;
            if(s<327)return Chase;
            if(s<425)return Spray;
            if(s<552)return Valley;
            if(s<594)return Track;
            if(s<657)return Crossing;
            if(s<800)return Chase;
            if(s<873)return Hairpin;
            if(s<986)return Track;
            if(s<1108)return Valley;
            if(s<1205)return Spray;
            if(s<1328)return Chase;
            if(s<1456)return Front;
            if(s<1568)return Switchback;
            if(s>=1965 && s<2053)return Chase;
            if(s>=2053 && s<2112)return Falls;
            if(s>=2112 && s<2174)return Front;
            if(s>=2174 && s<2310)return Track;
            if(s>=3600 && s<3721)return Chase;
            if(s>=3721 && s<3863)return Spray;
            if(s>=3863 && s<3991)return Front;
            if(s>=4900 && s<4996)return Chase;
            if(s>=4996 && s<5120)return Track;
            if(s>=5500 && s<5650)return Front;
            if(s>=5650 && s<5746)return Track;
            if(s>=5746)return Chase;
            return cycle[Mathf.Abs(Mathf.FloorToInt((s-1568)/118f))%cycle.Length];
        }
        public static void Present(CameraRig camera, Stage stage, RoadPoint q, Vector3 body, int lens, float velocity)
        {
            float s=q.s;
            float side=Mathf.Clamp(Vector3.Dot(body-q.pos,q.right),-2.6f,2.6f);
            float speed=Mathf.Clamp01(Mathf.Abs(velocity)/45);
            var up=Vector3.Lerp(Vector3.up,q.up,.26f);
            Vector3 p=body+q.up*.744f;
            switch(lens)
            {
                case Front:
                    camera.Frame(stage.At(s+6.08f+.41f*speed).Offset(-2.24f+side*.31f,1.32f),
                        p-q.forward*.24f,up,40.3f);
                    break;
                case Crossing:
                    // Start high looking over the reservoir, then descend to a three-quarter tracking shot.
                    float reveal=Mathf.SmoothStep(0,1,Mathf.InverseLerp(605,654,s));
                    var aim=body+Vector3.up*.71f+q.right*(9.88f-2.43f*reveal)+q.forward*4.3f;
                    var seat=stage.At(s-8.15f).Offset(-3.28f,4.17f-1.70f*reveal);
                    camera.Frame(seat,aim,Vector3.up,48.1f);
                    break;
                case Switchback:
                case Hairpin:
                    // A stationary heading allows a full hairpin to be read in one uninterrupted shot.
                    float centre=lens==Switchback?1527f:843f;
                    var turn=stage.At(centre);
                    var dir=stage.At(centre-38).forward;
                    var mid=turn.pos-dir*16f;
                    float slide=Mathf.Clamp((s-centre)/58f,-1.25f,1.25f);
                    var eye=mid+Vector3.up*(64-12*slide)-dir*(20-8*slide)+turn.forward*12f*slide;
                    camera.Frame(eye,Vector3.LerpUnclamped(mid,body,.54f),dir,52.2f);
                    break;
                case Falls:
                    float angle=Mathf.SmoothStep(0,1,Mathf.InverseLerp(2054,2091,s));
                    camera.Frame(stage.At(s-7.3f).Offset(1.91f+side*.19f,1.73f),
                        body+q.up*(1.25f+.9f*angle)+q.forward*5.2f-q.right*(2.6f*angle),up,53f);
                    break;
                case Spray:
                    camera.Frame(stage.At(s-5.86f).Offset(-1.526f+side*.26f,.956f),
                        p+q.forward*.43f,up,42.9f+speed*2);
                    break;
                case Valley:
                    camera.Frame(stage.At(s-8.65f).Offset(-2.65f+side*.14f,3.46f),
                        p+q.up*.36f+q.forward*2.6f+q.right*2.33f,Vector3.up,52f);
                    break;
                case Chase:
                    camera.Frame(stage.At(s-7.13f).Offset(side*.53f,2.5f),
                        p+q.up*.18f+q.forward*4.75f,up,47.6f+speed*4);
                    break;
                default:
                    camera.Frame(stage.At(s-5.785f).Offset(2.57f+side*.245f,1.46f),
                        p+q.forward*.76f,up,39.65f+speed*1.6f);
                    break;
            }
        }
    }
}
