using UnityEngine;

namespace Mistline
{
    /// <summary>The driver can slide across the road while the horizon and look-ahead remain stable.</summary>
    public sealed class CameraRig
    {
        readonly Camera camera;
        readonly Stage stage;
        readonly Mountain mountain;
        Vector3 follow, smoothUp;
        bool needsCut=true;
        float photoYaw=27, elevation=10.2f, radius=6.13f, photoFov=40, vertical=.66f;
        public int Mode {get;private set;}
        public float PhotoFov => photoFov;
        public float PhotoRadius => radius;
        public string Name => new[]{"跟车","近追","引擎盖","前杠","座舱"}[Mode];
        int lastOutside;
        public bool Inside { get; private set; }
        public CameraRig(Camera camera,Stage stage,Mountain mountain)
        {
            this.camera=camera;this.stage=stage;this.mountain=mountain;
        }
        public void Cut(){needsCut=true;}
        public void Cycle(){Choose(Mode+1);}
        public void Choose(int value){Mode=(value+5)%5;if(Mode!=4)lastOutside=Mode;Cut();}
        public void ToggleCabin(){Choose(Mode==4?lastOutside:4);}
        public static float Shelter(float s)
        {
            float a=Mathf.Min(s-1125f,1197f-s), b=Mathf.Min(s-3734f,3824f-s);
            return Mathf.SmoothStep(0,1,Mathf.InverseLerp(-1.5f,2.2f,Mathf.Max(a,b)));
        }
        public void Frame(Vector3 eye,Vector3 target,Vector3 up,float fov)
        {
            Inside=false;
            camera.transform.SetPositionAndRotation(eye,Quaternion.LookRotation((target-eye).normalized,up));
            camera.fieldOfView=fov;
        }
        public void Cabin(Transform hero,float speed=0)
        {
            float h=1.066f,z=.142f,fov=55.5f+speed*2.2f,tilt=.044f;
            var eye=hero.position+hero.up*h+hero.forward*z;
            Frame(eye,eye+hero.forward*20f-hero.up*(20f*tilt),hero.up,fov);
            Inside=true;
        }
        public void Menu(Transform car,float t)
        {
            if(stage.IsBayan)
            {
                float sway=.44f*Mathf.Sin(.221f*t);
                Vector3 targetB=car.position+car.forward*.88f+Vector3.up*1.05f-car.right*(1.43f*camera.aspect/1.778f);
                Vector3 eyeB=car.position-car.forward*(6.88f+.26f*sway)-car.right*(2.54f+sway)+Vector3.up*(1.98f+.117f*Mathf.Sin(.25f*t));
                Frame(eyeB,targetB,Vector3.up,42f);
                return;
            }
            Vector3 shoulder = car.right;
            Vector3 front=car.forward;
            Vector3 point=car.position;
            float spin=.34f*Mathf.Sin(.223f*t+.13f);
            // Offset the composition so that the start control never obscures the car.
            Vector3 eye=point-front*(5.79f+spin)+shoulder*(2.26f-.65f*spin)+Vector3.up*(1.51f+.13f*Mathf.Sin(t*.26f));
            Vector3 target=point+front*.25f+Vector3.up*.82f-shoulder*(1.448f*camera.aspect/1.77778f);
            Frame(eye,target,Vector3.up,38.4f);
        }
        // An exterior safety cut keeps a level horizon, even during a cockpit crash.
        // Track the moving centre of mass from the valley side, never from inside the bank.
        public void ChaseFall(Transform car,RoadPoint takeoff)
        {
            Vector3 body=car.position+car.up*.566f;
            float drop=Mathf.Max(0,takeoff.pos.y-body.y);
            float d=Mathf.Clamp01(drop*.059f);
            var eye=body+Vector3.up*(3.7f+d*2.48f)-takeoff.forward*(6.23f+3.48f*d)+takeoff.right*(4.63f+3.76f*d);
            for(int i=1;i<=8;i++)
            {
                float t=i*.125f;
                Vector3 sample=body+(eye-body)*t;
                float floor=mountain.Height(sample.x,sample.z)+.36f;
                if(floor>sample.y)eye.y+=(floor-sample.y)/t;
            }
            Frame(eye,body+takeoff.forward*.46f,Vector3.up,47.4f);
            Cut();
        }
        public void EnterPhoto()
        {
            photoYaw=25;radius=6.44f;elevation=9.4f;photoFov=39f;vertical=.72f;
        }
        static int Keys(KeyCode pos,KeyCode neg) { return (Input.GetKey(pos)?1:0)-(Input.GetKey(neg)?1:0); }
        public void Photo(Transform car,RoadPoint road,float dt,bool demo)
        {
            float move=dt*(Input.GetKey(KeyCode.LeftShift)?2.8f:1f);
            if(!demo)
            {
                photoYaw+=Keys(KeyCode.D,KeyCode.A)*65*move;
                elevation+=Keys(KeyCode.W,KeyCode.S)*41*move;
                vertical+=Keys(KeyCode.E,KeyCode.Q)*1.6f*move;
                photoFov+=Keys(KeyCode.RightBracket,KeyCode.LeftBracket)*30*move;
                radius-=Input.mouseScrollDelta.y*.44f;
                radius+=Keys(KeyCode.Minus,KeyCode.Equals)*6*move;
                if(Input.GetMouseButton(0))
                {
                    photoYaw+=Input.GetAxisRaw("Mouse X")*2.15f;
                    elevation-=Input.GetAxisRaw("Mouse Y")*1.8f;
                }
            }
            elevation=Mathf.Clamp(elevation,-6f,82f);
            radius=Mathf.Clamp(radius,3.27f,58f);
            vertical=Mathf.Clamp(vertical,.21f,5f);
            photoFov=Mathf.Clamp(photoFov,19f,86f);
            float yaw=photoYaw*Mathf.Deg2Rad,pitch=elevation*Mathf.Deg2Rad;
            Vector3 heading=Vector3.ProjectOnPlane(car.forward,Vector3.up).normalized;
            Vector3 bearing=Vector3.Cross(Vector3.up,heading)*Mathf.Sin(yaw)-heading*Mathf.Cos(yaw);
            bool inside=!stage.IsBayan&&InGallery(road.s,1.25f);
            Vector3 target=car.position+Vector3.up*(inside?Mathf.Min(vertical,2.65f):vertical);
            Vector3 eye,up=Vector3.up;
            if(inside)
            {
                // Do not let an orbit through a concrete pier take the lens outside the gallery.
                float boom=Mathf.Min(10.7f,radius);
                eye=target+bearing*(boom*Mathf.Cos(pitch))+Vector3.up*(boom*Mathf.Sin(pitch));
                eye=Corridor(eye,road,.4f);
                float horizontal=Plan(eye-car.position).magnitude;
                if(horizontal<3.22f)
                {
                    // At the wall the boom can collapse almost vertically above the roof.
                    // Retain its requested azimuth so looking down cannot flip the horizon.
                    eye.y=Mathf.Max(eye.y,car.position.y+1.13f+(3.22f-horizontal)*.72f);
                    eye=Corridor(eye,road,.4f);
                    up-=bearing*Mathf.SmoothStep(0f,1f,(1.85f-horizontal)/1.45f);
                }
            }
            else
            {
                // Preserve the spherical orbit when lifting over a rail or mountainside.
                // There is no lateral limit in the open, even at full 58 m extension.
                float reach=radius*Mathf.Cos(pitch);
                int steps=Mathf.Max(1,Mathf.CeilToInt(reach/.38f));
                float stride=reach/steps;
                for(int i=1;i<=steps;i++)
                {
                    float d=i*stride;
                    if(d>reach+.001f)break;
                    Vector3 sample=target+bearing*d;
                    sample.y+=d*Mathf.Tan(pitch);
                    float floor=PhotoFloor(sample,Mathf.Lerp(.04f,.52f,Mathf.InverseLerp(.7f,3.2f,d)));
                    if(sample.y>=floor)continue;
                    float angle=Mathf.Atan2(floor-target.y,d);
                    pitch=Mathf.Max(pitch,Mathf.Min(angle,86f*Mathf.Deg2Rad));
                    reach=radius*Mathf.Cos(pitch);
                }
                eye=target+bearing*reach+Vector3.up*(radius*Mathf.Sin(pitch));
                eye.y=Mathf.Max(eye.y,PhotoFloor(eye,.52f));
            }
            Frame(eye,target,up,photoFov);
        }

        static Vector3 Plan(Vector3 v) => new Vector3(v.x,0f,v.z);
        static bool InGallery(float s,float margin) =>
            (s>=1125f-margin&&s<=1197f+margin)||(s>=3734f-margin&&s<=3824f+margin);

        // The road banks in both directions. Evaluate its plane at the actual
        // horizontal position instead of assuming the centreline elevation.
        static float Deck(RoadPoint q,Vector3 eye)
        {
            return q.pos.y-((eye.x-q.pos.x)*q.up.x+(eye.z-q.pos.z)*q.up.z)/q.up.y;
        }

        float PhotoFloor(Vector3 sample,float margin)
        {
            float ground=mountain.Height(sample.x,sample.z)+margin;
            float station=stage.Nearest(sample,out float lateral);
            var q=stage.At(station);
            float edge=Mathf.Abs(lateral)-q.halfWidth;
            if(edge>1.93f)return ground;
            float deck=Deck(q,sample);
            ground=Mathf.Max(ground,deck+margin);
            // Metal rails, taller reflector studs and masonry shoulders.
            if(edge>.15f&&edge<1.5f)ground=Mathf.Max(ground,deck+1.33f);
            bool arch=Mathf.Min(Mathf.Abs(station),Mathf.Abs(station-stage.Length))<.87f;
            bool gallery=!stage.IsBayan&&InGallery(station,1f);
            if(arch||gallery)
            {
                // Low shots down the clear span remain possible. Raise the ray
                // over supports, beams or a roof approached from the outside.
                if(edge>-.15f||Mathf.Max(ground,sample.y)>deck+3.75f)
                    ground=Mathf.Max(ground,deck+(gallery?7.02f:6.32f));
            }
            return ground;
        }

        Vector3 Corridor(Vector3 eye,RoadPoint origin,float minHeight)
        {
            float station=stage.Nearest(eye,out float lateral);
            float clipped=Mathf.Clamp(station,stage.FirstStation+.08f,stage.LastStation-.08f);
            bool relocate=Mathf.Abs(station-origin.s)>16f||Mathf.Abs(clipped-station)>.001f;
            RoadPoint q=Mathf.Abs(station-origin.s)>16f?origin:stage.At(clipped);
            float limit=q.halfWidth-.245f;
            if(relocate||Mathf.Abs(lateral)>limit)
            {
                // The barriers and piers stand upright. A correction along the
                // banked road normal would slide a high lens through the rail.
                Vector3 side=new Vector3(q.forward.z,0f,-q.forward.x).normalized;
                if(relocate)lateral=Vector3.Dot(eye-q.pos,side);
                Vector3 foot=q.pos+side*Mathf.Clamp(lateral,-limit,limit);
                eye.x=foot.x;eye.z=foot.z;
            }
            float deck=Deck(q,eye);
            if(q.s<stage.FirstStation+1.4f||q.s>stage.LastStation-1.4f)
                minHeight=Mathf.Max(minHeight,1.36f);
            float floor=Mathf.Max(deck+minHeight,mountain.Height(eye.x,eye.z)+.28f);
            // The lowest timing crossbeam is 4.57 m. Gallery bracing starts at 4.09 m.
            eye.y=Mathf.Clamp(eye.y,floor,deck+3.56f);
            return eye;
        }

        Vector3 ChaseEye(Vector3 desired,Vector3 anchor,RoadPoint road,bool rear)
        {
            Vector3 eye=Corridor(desired,road,1.28f);
            Vector3 tangent=Plan(road.forward).normalized;
            Vector3 side=Vector3.Cross(Vector3.up,tangent);
            // A sideways spin at the wall foreshortens a clamped boom. Swing it
            // along the tangent until the whole car fits back in the shot.
            for(int pass=0;pass<2;pass++)
            {
                Vector3 delta=Plan(eye-anchor);
                if(delta.sqrMagnitude>=4.73f*4.73f)break;
                float width=Vector3.Dot(delta,side);
                float along=Mathf.Sqrt(Mathf.Max(0f,4.91f*4.91f-width*width));
                float correction=(rear?along:-along)-Vector3.Dot(delta,tangent);
                eye=Corridor(eye+road.forward*correction,road,1.28f);
            }
            return eye;
        }

        public void Follow(Transform hero,RoadPoint road,float velocity,float slip,float impact,float dt,bool rear)
        {
            float speed=Mathf.Clamp01(Mathf.Abs(velocity)/51f);
            Vector3 ahead=stage.At(road.s+4.42f+6.33f*speed).forward;
            // Blend yaw on the road plane. In a spin two opposite headings do
            // not determine a unique 3D slerp, which can throw the lens overhead.
            float yaw=Mathf.Atan2(Vector3.Dot(hero.forward,road.right),Vector3.Dot(hero.forward,road.forward));
            float spin=Mathf.SmoothStep(0,1,Mathf.InverseLerp(1.6f,3.03f,Mathf.Abs(yaw)));
            yaw*= (.72f-.4f*Mathf.Clamp01(slip))*(1f-spin);
            Vector3 direction=road.forward*Mathf.Cos(yaw)+road.right*Mathf.Sin(yaw);
            Vector3 up=Vector3.LerpUnclamped(Vector3.up,road.up,.27f).normalized;
            float damping=1f-Mathf.Exp(-dt*12.45f);
            follow=needsCut?direction:Vector3.LerpUnclamped(follow,direction,damping).normalized;
            smoothUp=needsCut?up:Vector3.LerpUnclamped(smoothUp,up,damping).normalized;
            needsCut=false;
            Vector3 anchor=hero.position;
            if(rear)
            {
                Vector3 eye=ChaseEye(anchor+road.forward*5.68f+road.up*1.87f,anchor,road,true);
                Frame(eye,anchor+road.up*.76f-road.forward*2.89f,smoothUp,48f);
                return;
            }
            if(Mode==4){Cabin(hero,speed);return;}
            if(Mode>=2)
            {
                bool hood=Mode==2;
                var eye=anchor+hero.up*(hood?1.205f:.602f)+hero.forward*(hood?.615f:2.356f);
                eye=Corridor(eye,road,.43f);
                if(!hood&&Vector3.Dot(eye-anchor,hero.forward)<2.29f)
                {
                    // If the nose touches a rail the bumper lens has nowhere to
                    // sit in front of the car. Lift it clear of the bodywork.
                    eye.y=Mathf.Max(eye.y,anchor.y+1.18f);
                    eye=Corridor(eye,road,1.17f);
                }
                var facing=Vector3.LerpUnclamped(hero.forward,ahead,.17f).normalized;
                var aim=eye+facing*17f-hero.up*(hood?.91f:.22f);
                Frame(eye,aim,Vector3.LerpUnclamped(hero.up,road.up,.55f),hood?55f+speed*6:63f+speed*7f);
                return;
            }
            bool close=Mode==1;
            float back=close?5.442f+.32f*speed:6.946f+.53f*speed;
            float height=close?1.678f+.11f*speed:2.567f+.17f*speed;
            Vector3 focus=Vector3.LerpUnclamped(follow,ahead,.313f+speed*.097f).normalized;
            Vector3 desired=anchor-follow*back+road.up*height;
            float n=Mathf.Max(impact*.063f,speed*speed*.012f);
            desired+=road.right*(Mathf.Sin(Time.time*49f)*n)+road.up*(Mathf.Cos(Time.time*43f)*n);
            Vector3 eyePoint=ChaseEye(desired,anchor,road,false);
            Vector3 target=anchor+focus*(close?4.3f:5.2f)+road.up*(close?.86f:.9f);
            float shift=Plan(eyePoint-desired).magnitude;
            float compression=Mathf.InverseLerp(5.58f,4.88f,Plan(eyePoint-anchor).magnitude);
            float refocus=Mathf.Max(compression,Mathf.InverseLerp(.25f,2.85f,shift));
            target=Vector3.LerpUnclamped(target,anchor+road.up*.68f,Mathf.SmoothStep(0f,1f,refocus));
            Frame(eyePoint,target,smoothUp,(close?45.83f:46.6f)+speed*6.8f);
        }
    }
}
