using System;
using UnityEngine;

namespace Mistline
{
    /// <summary>Sub-pixel camera jitter, scene reprojection and exposure-independent linear-light history.</summary>
    sealed class TemporalFilter : IDisposable
    {
        readonly Camera camera;
        readonly Material material;
        RenderTexture previous,write;
        Matrix4x4 projection,oldVP,oldBody;
        Vector3 lastEye,lastForward;
        int samples;
        bool movedProjection;
        public bool Enabled;
        public bool Offline;
        public bool Active => Enabled||Offline;
        public static readonly Vector2[] Shift={
            new Vector2(-.375f,-.125f),new Vector2(.125f,-.375f),
            new Vector2(.375f,.125f),new Vector2(-.125f,.375f),
            new Vector2(.0625f,-.0625f),new Vector2(-.4375f,.1875f),
            new Vector2(.1875f,.4375f),new Vector2(.4375f,-.3125f)
        };
        public TemporalFilter(Camera lens)
        {
            camera=lens;
            material=new Material(Mountain.Asset<Shader>("Rendering/Resolve")) {name="Wet road • temporal resolve"};
        }
        public void Restart(){samples=0;}
        public void Begin()
        {
            if(!Active)return;
            projection=camera.projectionMatrix;
            var j=Shift[samples%Shift.Length];
            Matrix4x4 push=projection;
            push.m02+=2*j.x/Mathf.Max(1,camera.pixelWidth);
            push.m12+=2*j.y/Mathf.Max(1,camera.pixelHeight);
            camera.nonJitteredProjectionMatrix=projection;
            camera.projectionMatrix=push;
            movedProjection=true;
        }
        public void End()
        {
            if(!movedProjection)return;
            camera.ResetProjectionMatrix();
            movedProjection=false;
        }
        RenderTexture Target(RenderTexture src)
        {
            var t=new RenderTexture(src.width,src.height,0,RenderTextureFormat.ARGBHalf,RenderTextureReadWrite.Linear)
            {name="Mistline • stable colour and depth",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
            t.Create();
            return t;
        }
        public RenderTexture Process(RenderTexture source,Vector3 car,Vector3 normal,Vector3 heading)
        {
            if(!Active)return source;
            if(!write||write.width!=source.width||write.height!=source.height)
            {
                ClearTextures();
                write=Target(source);previous=Target(source);
                oldVP=oldBody=Matrix4x4.identity;
            }
            Transform t=camera.transform;
            if((t.position-lastEye).sqrMagnitude>25f||Vector3.Dot(lastForward,t.forward)<.93f)samples=0;
            Matrix4x4 rays=Matrix4x4.identity;
            rays.SetColumn(0,t.right/projection.m00);
            rays.SetColumn(1,t.up/projection.m11);
            rays.SetColumn(2,t.forward);
            float amount=Offline?(float)samples/(samples+1):Mathf.Min(.805f,(float)samples/(samples+1));
            material.SetTexture("_Previous",previous);
            material.SetMatrix("_Rays",rays);
            material.SetMatrix("_OldProjection",oldVP);
            material.SetMatrix("_PreviousBody",oldBody);
            material.SetVector("_Origin",t.position);
            material.SetVector("_Temporal",new Vector4(amount,Offline?1:0,0,0));
            Graphics.Blit(source,write,material,0);
            var swap=previous;previous=write;write=swap;
            oldBody=Matrix4x4.TRS(car,Quaternion.LookRotation(heading,normal),Vector3.one);
            oldVP=projection*camera.worldToCameraMatrix;
            lastEye=t.position;lastForward=t.forward;
            samples=(samples+1)%100000000;
            return previous;
        }
        static void Free(ref RenderTexture t)
        {
            if(t){t.Release();UnityEngine.Object.Destroy(t);t=null;}
        }
        void ClearTextures()
        {
            Free(ref write);Free(ref previous);
            Restart();
        }
        public void Dispose()
        {
            End();ClearTextures();
            if(material)UnityEngine.Object.Destroy(material);
        }
    }
}
