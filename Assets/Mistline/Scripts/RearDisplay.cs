using UnityEngine;

namespace Mistline
{
    // A small electronic rear-view mirror fed by the actual scene. It sees
    // the same traffic, road furniture and reduced tree set as the paint probe.
    internal sealed class RearDisplay
    {
        Camera rear;
        RenderTexture frame;
        int last=-100;
        public RenderTexture Feed=>frame;
        public void Present(Camera main,Transform car,int quality,int trees,bool plateau)
        {
            if(!rear)
            {
                var obj=new GameObject("GT-07 • rear camera");
                obj.transform.SetParent(main.transform,false);
                rear=obj.AddComponent<Camera>();
                rear.enabled=false;
                rear.clearFlags=CameraClearFlags.Skybox;
                rear.backgroundColor=main.backgroundColor;
                rear.renderingPath=RenderingPath.Forward;
                rear.cullingMask=main.cullingMask|trees;
                rear.allowMSAA=rear.allowHDR=rear.useOcclusionCulling=false;
                rear.depthTextureMode=DepthTextureMode.None;
                rear.nearClipPlane=.071f;rear.farClipPlane=main.farClipPlane;
                rear.aspect=3.0f;rear.fieldOfView=39.2f;
                var cutoff=new float[32];
                if(plateau)
                {
                    cutoff[Mountain.LandscapeLayer]=620;
                    cutoff[Mountain.RoadLayer]=850;
                    cutoff[Mountain.FarLayer]=9750;
                }
                cutoff[Mountain.DetailLayer]=82;
                cutoff[Mountain.RailLayer]=174;
                cutoff[Mountain.FxLayer]=50;
                cutoff[Mountain.CarLayer]=95;
                rear.layerCullSpherical=true;
                rear.layerCullDistances=cutoff;
                int height=quality==0?96:128;
                frame=new RenderTexture(height*3,height,24,RenderTextureFormat.ARGB32,RenderTextureReadWrite.Linear)
                    {name="Rear-view display",filterMode=FilterMode.Bilinear,wrapMode=TextureWrapMode.Clamp};
                frame.Create();rear.targetTexture=frame;
            }
            // The cluster has a 30 Hz update cadence on the 60 Hz road view.
            if(Time.frameCount-last<2&&Time.unscaledDeltaTime<.026f)return;
            last=Time.frameCount;
            var up=car.up;
            Vector3 eye=car.position+up*1.026f-car.forward*2.173f;
            rear.transform.SetPositionAndRotation(eye,Quaternion.LookRotation(-car.forward-up*.075f,up));
            var mainEye=Shader.GetGlobalVector("_MLEye");
            try
            {
                Shader.SetGlobalVector("_MLEye",new Vector4(eye.x,eye.y,eye.z,0));
                rear.Render();
            }
            finally{Shader.SetGlobalVector("_MLEye",mainEye);}
        }
        public void Dispose()
        {
            if(rear){rear.targetTexture=null;Object.Destroy(rear.gameObject);rear=null;}
            if(frame){frame.Release();Object.Destroy(frame);frame=null;}
            last=-100;
        }
    }
}
