using UnityEngine;
using UnityEngine.Rendering;

namespace Mistline
{
    /// <summary>Follow the local camber for a wet planar reflection, and update a separate car environment probe.</summary>
    [RequireComponent(typeof(Camera)), DefaultExecutionOrder(930)]
    public sealed class MistLens : MonoBehaviour
    {
        Camera view, mirror;
        internal Camera ForestMirror => mirror;
        Forest vegetation;
        SteppeScatter grass;
        bool isBayan;
        public void AttachWorld(Forest forest,SteppeScatter scatter,bool bayan)
        {
            vegetation=forest;grass=scatter;isBayan=bayan;
            view.farClipPlane=bayan?26500f:9100f;
            probe.farClipPlane=bayan?7800f:820f;
            probe.cullingMask=(view.cullingMask|ReflectedForest)&~((1<<Mountain.CarLayer)|(1<<Mountain.FxLayer)|
                (1<<Mountain.RoadLayer)|(bayan?1<<Mountain.DetailLayer:0));
            Shader.SetGlobalFloat("_MLSteppe",bayan?1:0);
            forceProbe=true;frameBound=false;
            temporal.Restart();
        }
        public void DetachWorld()
        {
            vegetation=null;grass=null;frameBound=false;wet=false;
            Backwards=null;display.Dispose();
            temporal.Restart();ReleaseTexture();
        }
        CommandBuffer glassCapture,releaseGlass;
        bool cabin;
        readonly RearDisplay display=new RearDisplay();
        internal Transform Backwards {get;set;}
        internal RenderTexture RearFeed=>Backwards?display.Feed:null;
        public void DriverGlass(bool active)
        {
            if(active==cabin)return;
            cabin=active;
            temporal.Restart();
            if(!active)
            {
                view.RemoveCommandBuffer(CameraEvent.BeforeForwardAlpha,glassCapture);
                view.RemoveCommandBuffer(CameraEvent.AfterForwardAlpha,releaseGlass);
                return;
            }
            if(glassCapture==null)
            {
                int image=Shader.PropertyToID("_MLCabinScene");
                glassCapture=new CommandBuffer{name="Windshield • incident light"};
                glassCapture.GetTemporaryRT(image,-1,-1,0,FilterMode.Bilinear,RenderTextureFormat.ARGBHalf);
                glassCapture.Blit(BuiltinRenderTextureType.CameraTarget,image);
                glassCapture.SetRenderTarget(BuiltinRenderTextureType.CameraTarget);
                releaseGlass=new CommandBuffer{name="Windshield • resolve"};
                releaseGlass.ReleaseTemporaryRT(image);
            }
            view.AddCommandBuffer(CameraEvent.BeforeForwardAlpha,glassCapture);
            view.AddCommandBuffer(CameraEvent.AfterForwardAlpha,releaseGlass);
        }
        RenderTexture reflection;
        Material optics;
        TemporalFilter temporal;
        const int ReflectedForest=1<<17;
        Matrix4x4 otherBody=Matrix4x4.identity;
        bool hasRival;
        Vector3 forward=Vector3.forward;
        ReflectionProbe probe;
        Vector3 probePosition = Vector3.positiveInfinity;
        int probeTicket = -1;
        Vector3 carCentre, roadNormal=Vector3.up;
        float speed, time, visibleRain, air;
        bool useMist;
        int quality=1;
        bool ready, wet, forceProbe, frameBound;
        public float Exposure {get;set;} = .895f;
        public bool Droplets {get;set;} = true;
        public bool IsAirborne {get;set;}
        public bool MirrorEnabled => quality>0 && wet && !IsAirborne;
        public void Build(Forest forest)
        {
            vegetation=forest;
            view=GetComponent<Camera>();
            view.cullingMask&=~ReflectedForest;
            useMist=MistlineGame.Cli("-mistlineFog")!="0";
            temporal=new TemporalFilter(view);
            view.allowHDR=true;
            view.renderingPath=RenderingPath.Forward;
            view.allowMSAA=false;
            view.farClipPlane=9100f;
            view.nearClipPlane=.087f;
            view.depthTextureMode=DepthTextureMode.Depth;
            view.clearFlags=CameraClearFlags.Skybox;
            view.useOcclusionCulling=false;
            optics=new Material(Mountain.Asset<Shader>("Rendering/RainLens")) {name="Optical response"};
            var secondary = new GameObject("Rainwater • local reflection");
            secondary.transform.SetParent(transform,false);
            mirror=secondary.AddComponent<Camera>();
            mirror.enabled=false;
            var env=new GameObject("Paint • environment");
            probe=env.AddComponent<ReflectionProbe>();
            probe.mode=ReflectionProbeMode.Realtime;
            probe.refreshMode=ReflectionProbeRefreshMode.ViaScripting;
            probe.timeSlicingMode=ReflectionProbeTimeSlicingMode.IndividualFaces;
            probe.size=Vector3.one*160f;
            probe.resolution=128;
            probe.farClipPlane=820;
            probe.nearClipPlane=.12f;
            probe.shadowDistance=0;
            probe.importance=40;
            probe.hdr=true;
            probe.intensity=.842f;
            probe.clearFlags=ReflectionProbeClearFlags.Skybox;
            probe.cullingMask=(view.cullingMask|ReflectedForest)&~((1<<Mountain.CarLayer)|(1<<Mountain.FxLayer)|(1<<Mountain.RoadLayer));
            ready=true;
        }
        public void Configure(int level)
        {
            quality=level;
            temporal.Enabled=level>0&&MistlineGame.Cli("-mistlineTA")!="0";
            temporal.Restart();
            if(probe)
            {
                probe.resolution=level==2?256:128;
                probeTicket=-1;
                forceProbe=true;
            }
            QualitySettings.vSyncCount=0;
            Application.targetFrameRate=60;
            QualitySettings.anisotropicFiltering=AnisotropicFiltering.ForceEnable;
            QualitySettings.shadowDistance=quality==0?43f:quality==1?79f:119f;
            QualitySettings.shadowResolution=quality==0?ShadowResolution.Medium:quality==1?ShadowResolution.High:ShadowResolution.VeryHigh;
            QualitySettings.shadowCascades=quality==2?4:2;
            QualitySettings.shadows=quality==0?ShadowQuality.HardOnly:ShadowQuality.All;
            QualitySettings.shadowProjection=ShadowProjection.StableFit;
            QualitySettings.softParticles=false;
            QualitySettings.pixelLightCount=3;
            QualitySettings.realtimeReflectionProbes=true;
            QualitySettings.antiAliasing=0;
        }
        public void Frame(Vector3 car,Vector3 direction,Vector3 roadUp,float brake,float velocity,
                          float wetness,float rain,float lensRain,float clock)
        {
            frameBound=true;
            carCentre=car;
            forward=direction;
            roadNormal=roadUp;
            time=clock;
            speed=velocity;
            wet=wetness>.09f;
            visibleRain=lensRain;
            air=wetness* (1.0f-.62f*Mathf.InverseLerp(.15f,.60f,rain-lensRain));
            Shader.SetGlobalVector("_MLWeather",new Vector4(wetness,rain,clock,1f-wetness*.56f));
            Shader.SetGlobalVector("_MLDriver",new Vector4(car.x,car.y,car.z,brake));
            Shader.SetGlobalVector("_MLHeading",new Vector4(direction.x,direction.y,direction.z,velocity));
            Shader.SetGlobalVector("_MLUp",new Vector4(roadUp.x,roadUp.y,roadUp.z,0f));
            var eye=transform.position;
            Shader.SetGlobalVector("_MLEye",new Vector4(eye.x,eye.y,eye.z,MirrorEnabled?1f:0f));
        }
        public void Secondary(Transform other,Vector3 normal,float brake)
        {
            if(!other)
            {
                hasRival=false;
                Shader.SetGlobalVector("_MLRivalUp",Vector4.zero);
                return;
            }
            var p=other.position;
            var f=other.forward;
            var pose=Matrix4x4.TRS(p,Quaternion.LookRotation(f,normal),Vector3.one);
            Shader.SetGlobalMatrix("_MLPrevRival",hasRival?otherBody:pose);
            Shader.SetGlobalVector("_MLRival",new Vector4(p.x,p.y,p.z,brake));
            Shader.SetGlobalVector("_MLRivalHeading",f);
            Shader.SetGlobalVector("_MLRivalUp",new Vector4(normal.x,normal.y,normal.z,1));
            otherBody=pose;hasRival=true;
        }
        void LateUpdate()
        {
            if(!ready||!frameBound)return;
            if(probeTicket<0 || (probe.IsFinishedRendering(probeTicket) &&
                ((probePosition-carCentre).sqrMagnitude>(isBayan&&cabin?34*34:quality==0?33*33:quality==1?17*17:10*10)||forceProbe)))
            {
                probePosition=carCentre;
                probe.transform.position=carCentre+Vector3.up*1.13f;
                probeTicket=probe.RenderProbe();
                forceProbe=false;
            }
            if(!MirrorEnabled)
            {
                Shader.SetGlobalTexture("_MLMirror",Texture2D.blackTexture);
                Shader.SetGlobalMatrix("_MLMirrorVP",Matrix4x4.identity);
            }
            else RenderMirror();
            if(Backwards)display.Present(view,Backwards,quality,ReflectedForest,isBayan);
        }
        static Matrix4x4 Reflect(Vector3 n,float d)
        {
            Matrix4x4 m=Matrix4x4.identity;
            for(int r=0;r<3;r++)
            {
                for(int c=0;c<3;c++)m[r,c]-=2f*n[r]*n[c];
                m[r,3]=-2f*d*n[r];
            }
            return m;
        }
        void RenderMirror()
        {
            float scale=quality==1?.462f:.648f;
            if(isBayan&&cabin)scale*=.82f;
            int w=Mathf.Clamp((int)(view.pixelWidth*scale),256,quality==1?904:1536);
            int h=Mathf.Max(144,Mathf.RoundToInt(w/view.aspect));
            if(!reflection || reflection.width!=w || reflection.height!=h)
            {
                ReleaseTexture();
                reflection=new RenderTexture(w,h,24,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear)
                {
                    name="Wet asphalt • half resolution",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp
                };
                reflection.Create();
            }
            mirror.CopyFrom(view);
            mirror.enabled=false;
            mirror.depthTextureMode=DepthTextureMode.None;
            mirror.useOcclusionCulling=false;
            mirror.targetTexture=reflection;
            mirror.aspect=view.aspect;
            mirror.allowMSAA=false;
            mirror.cullingMask=(view.cullingMask|ReflectedForest)&~((1<<Mountain.RoadLayer)|(1<<Mountain.FxLayer));
            var n=roadNormal.normalized;
            var origin=carCentre-n*.007f;
            var reflect=Reflect(n,-Vector3.Dot(n,origin));
            Vector3 eye=reflect.MultiplyPoint3x4(view.transform.position);
            mirror.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(
                reflect.MultiplyVector(view.transform.forward),-reflect.MultiplyVector(view.transform.up)));
            var cameraSpace=view.worldToCameraMatrix*reflect;
            mirror.worldToCameraMatrix=cameraSpace;
            Vector3 localPoint=cameraSpace.MultiplyPoint3x4(origin+n*.012f);
            Vector3 localUp=cameraSpace.MultiplyVector(n).normalized;
            var plane=new Vector4(localUp.x,localUp.y,localUp.z,-Vector3.Dot(localPoint,localUp));
            mirror.projectionMatrix=view.CalculateObliqueMatrix(plane);
            mirror.layerCullSpherical=true;
            var cutoffs=reflectionRanges;
            cutoffs[Mountain.LandscapeLayer]=400;
            cutoffs[Mountain.RailLayer]=312;
            cutoffs[Mountain.DetailLayer]=quality==2?225:145;
            cutoffs[Mountain.FarLayer]=isBayan?6400:1450;
            mirror.layerCullDistances=cutoffs;
            bool inv=GL.invertCulling;
            try
            {
                GL.invertCulling=!inv;
                mirror.Render();
            }
            finally
            {
                GL.invertCulling=inv;
                mirror.targetTexture=null;
            }
            Shader.SetGlobalTexture("_MLMirror",reflection);
            // Project via Unity clip space. Image texture coordinates use lower-left UVs for camera render targets.
            Shader.SetGlobalMatrix("_MLMirrorVP",mirror.projectionMatrix*cameraSpace);
        }
        readonly float[] reflectionRanges=new float[32];
        void OnPreCull(){if(ready&&frameBound)temporal.Begin();}
        void OnPostRender(){if(ready&&frameBound)temporal.End();}
        void OnRenderImage(RenderTexture source, RenderTexture destination)
        {
            if(!ready||!frameBound||!optics){Graphics.Blit(source,destination);return;}
            var stable=temporal.Process(source,carCentre,roadNormal,forward);
            optics.SetFloat("_MLStability",temporal.Active?1:0);
            optics.SetVector("_MLFrameInfo",new Vector4(1f/source.width,1f/source.height,(float)source.width/source.height,Exposure));
            optics.SetVector("_MLMotion",new Vector4(speed,visibleRain,time,cabin?-1:Droplets?1:0));
            var halo=RenderTexture.GetTemporary(Mathf.Max(1,source.width/4),Mathf.Max(1,source.height/4),0,RenderTextureFormat.ARGBHalf);
            halo.filterMode=FilterMode.Bilinear;
            halo.wrapMode=TextureWrapMode.Clamp;
            RenderTexture volume=null;
            try
            {
                if(useMist&&quality>0&&air>.001f)
                {
                    int divisor=quality==2?4:6;
                    volume=RenderTexture.GetTemporary(Mathf.Max(1,source.width/divisor),Mathf.Max(1,source.height/divisor),0,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear);
                    volume.wrapMode=TextureWrapMode.Clamp;
                    volume.filterMode=FilterMode.Bilinear;
                    float tan=Mathf.Tan(view.fieldOfView*Mathf.Deg2Rad*.5f);
                    var e=transform.position;
                    var upwards=transform.up*tan;
                    var f=transform.forward;
                    optics.SetVector("_MLMistEye",new Vector4(e.x,e.y,e.z,time));
                    optics.SetVector("_MLMistRight",transform.right*(tan*view.aspect));
                    optics.SetVector("_MLMistUp",new Vector4(upwards.x,upwards.y,upwards.z,quality==2?5:3));
                    optics.SetVector("_MLMistForward",new Vector4(f.x,f.y,f.z,air));
                    Graphics.Blit(stable,volume,optics,2);
                    optics.SetTexture("_MLMistField",volume);
                }
                else optics.SetVector("_MLMistForward",Vector4.zero);
                Graphics.Blit(stable,halo,optics,0);
                optics.SetTexture("_MLGlow",halo);
                Graphics.Blit(stable,destination,optics,1);
            }
            finally
            {
                if(volume)
                {
                    optics.SetTexture("_MLMistField",null);
                    RenderTexture.ReleaseTemporary(volume);
                }
                RenderTexture.ReleaseTemporary(halo);
            }
        }
        // A second render of the same frozen pose. Capture prior to the overlay and
        // without resampling the player window, even when it is small on a Retina display.
        public Texture2D Photograph(int width)
        {
            var previousTarget=view.targetTexture;
            var previous=RenderTexture.active;
            width=Mathf.Clamp(width,960,3840);
            int height=Mathf.Clamp(Mathf.RoundToInt(width/view.aspect/2)*2,400,3840);
            var target=RenderTexture.GetTemporary(width,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            try
            {
                view.targetTexture=target;
                temporal.Offline=true;
                temporal.Restart();
                if(hasRival)Shader.SetGlobalMatrix("_MLPrevRival",otherBody);
                // A camera-specific instanced draw is consumed on render.
                // Submit all visible batches again for the off-screen camera.
                for(int sample=0;sample<4;sample++)
                {
                    if(vegetation)vegetation.Submit();
                    if(grass)grass.Submit();
                    if(sample==0&&MirrorEnabled)RenderMirror();
                    view.Render();
                }
                RenderTexture.active=target;
                var photo=new Texture2D(width,height,TextureFormat.RGB24,false,false);
                photo.ReadPixels(new Rect(0,0,width,height),0,0,false);
                return photo;
            }
            finally
            {
                temporal.Offline=false;
                temporal.Restart();
                view.targetTexture=previousTarget;
                RenderTexture.active=previous;
                RenderTexture.ReleaseTemporary(target);
            }
        }
        void ReleaseTexture()
        {
            if(!reflection)return;
            reflection.Release();Destroy(reflection);reflection=null;
        }
        void OnDestroy()
        {
            if(cabin&&view)DriverGlass(false);
            glassCapture?.Dispose();releaseGlass?.Dispose();
            display.Dispose();
            ReleaseTexture();
            temporal?.Dispose();
            if(optics)Destroy(optics);
            if(probe)Destroy(probe.gameObject);
        }
    }
}
