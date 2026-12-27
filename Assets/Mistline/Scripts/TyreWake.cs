using UnityEngine;
using UnityEngine.Rendering;

namespace Mistline
{
    public sealed class TyreWake : MonoBehaviour
    {
        ParticleSystem particles;
        Material material;
        float budget;
        Vector3 previous;
        Quaternion rotation;
        bool anchored;
        System.Random rng;
        float Sample() => (float)rng.NextDouble();
        public void Build()
        {
            gameObject.layer=Mountain.FxLayer;
            rng=new System.Random(4132);
            material=new Material(Mountain.Asset<Shader>("Rendering/Plume"));
            material.SetTexture("_Mist",Mountain.Asset<Texture2D>("World/Weather"));
            particles=gameObject.AddComponent<ParticleSystem>();
            particles.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
            particles.useAutoRandomSeed=false;
            particles.randomSeed=901;
            var main=particles.main;
            main.playOnAwake=false;
            main.simulationSpace=ParticleSystemSimulationSpace.World;
            main.maxParticles=512;
            main.cullingMode=ParticleSystemCullingMode.AlwaysSimulate;
            main.startSpeed=0;
            main.gravityModifier=.085f;
            main.startSize=1;
            main.startLifetime=.65f;
            main.loop=true;
            var emitter=particles.emission;emitter.enabled=false;
            var shape=particles.shape;shape.enabled=false;
            var growth=particles.sizeOverLifetime;
            growth.enabled=true;
            growth.size=new ParticleSystem.MinMaxCurve(1f,AnimationCurve.EaseInOut(0,.18f,1f,1.24f));
            var gradient=new Gradient();
            gradient.SetKeys(new[]{new GradientColorKey(Color.white,0),new GradientColorKey(Color.white,1)},
               new[]{new GradientAlphaKey(.44f,0),new GradientAlphaKey(.89f,.136f),new GradientAlphaKey(0,1)});
            var color=particles.colorOverLifetime;color.enabled=true;
            color.color=new ParticleSystem.MinMaxGradient(gradient);
            var renderer=particles.GetComponent<ParticleSystemRenderer>();
            renderer.sharedMaterial=material;
            renderer.renderMode=ParticleSystemRenderMode.Billboard;
            renderer.shadowCastingMode=ShadowCastingMode.Off;
            renderer.receiveShadows=false;
            renderer.sortMode=ParticleSystemSortMode.Distance;
            particles.Play();
        }
        public bool Gravel {get;set;}
        public void Clear()
        {
            budget=0;anchored=false;
            if(particles)particles.Clear();
        }
        public void GravelBurst(Vector3 point,Vector3 normal,float wet,float magnitude)
        {
            if(!particles||!Gravel)return;
            if(particles.isPaused)particles.Play();
            for(int i=0;i<23+25*magnitude;i++)
            {
                var drift=new Vector3(Sample()-.5f,Sample()-.35f,Sample()-.5f);
                var e=new ParticleSystem.EmitParams();
                e.position=point+normal*.18f+drift*.39f;
                e.velocity=normal*(.54f+3.8f*Sample())+drift*(1.44f+magnitude*5.52f);
                e.startLifetime=.48f+.71f*Sample();
                e.startSize=(.45f+1.51f*Sample())*(.76f+.35f*magnitude);
                e.startColor=Color.Lerp(new Color(.48f,.354f,.26f,.34f),new Color(.321f,.296f,.279f,.236f),wet);
                e.rotation=Sample()*360;
                particles.Emit(e,1);
            }
        }
        public void Tick(Transform pose,float velocity,float wetness,float brake,float slip,float dt)
        {
            if(!particles)return;
            if(dt<=0) { if(particles.isPlaying)particles.Pause();return; }
            if(particles.isPaused) particles.Play();
            float speed=Mathf.Abs(velocity), factor=Mathf.Clamp01((speed-3f)/23f);
            float strength=Mathf.Clamp01((Gravel?Mathf.Lerp(.72f,1f,wetness):wetness)+slip*.4f);
            if(!anchored||(pose.position-previous).sqrMagnitude>64)
            {
                previous=pose.position;rotation=pose.rotation;anchored=true;
            }
            // Spread the emission continuously along both tyre tracks, even on a slow frame.
            float amount=dt*factor*strength*223;
            budget+=amount;
            while(budget>=1f)
            {
                budget-=1f;
                float t=1f-budget/Mathf.Max(.001f,amount);
                var basis=Quaternion.Lerp(rotation,pose.rotation,t);
                var origin=Vector3.Lerp(previous,pose.position,t);
                for(int i=-1;i<=1;i+=2)
                {
                    float sign=velocity>=0?1:-1;
                    var e=new ParticleSystem.EmitParams();
                    e.position=origin+basis*new Vector3(i*(.79f+Sample()*.168f),.119f,-sign*(1.72f+Sample()*.27f));
                    e.velocity=basis*new Vector3(i*(.25f+Sample()*2.83f),.41f+Sample()*(1.32f+slip),-sign*(1.63f+2.71f*Sample()));
                    float alpha=(.041f+.054f*factor)*strength;
                    e.startColor=Color.Lerp(new Color(.561f,.656f,.703f,alpha),new Color(1,.37f,.319f,alpha),brake*.49f);
                    e.startSize=(.7f+Sample()*1.34f)*(.74f+factor*.64f);
                    e.startLifetime=.24f+Sample()*.51f;
                    if(Gravel&&wetness<.9f)
                    {
                        float dust=1-wetness;
                        e.startColor=new Color(.61f,.46f,.322f,alpha*(1.12f+.52f*slip));
                        e.startLifetime*=1+1.43f*dust;
                        e.startSize*=1+.72f*dust;
                        e.velocity+=Vector3.up*(.26f+1.08f*slip)+Vector3.right*dust;
                    }
                    e.rotation=Sample()*360;
                    particles.Emit(e,1);
                }
            }
            previous=pose.position;rotation=pose.rotation;
        }
        void OnDestroy(){if(material)Destroy(material);}
    }
    public sealed class PaceCar
    {
        readonly GameObject root;
        readonly Material shader;
        readonly Transform[] wheels = new Transform[4], discs=new Transform[4];
        readonly Vector3[] hubs=new Vector3[4];
        public bool Visible => root.activeSelf;
        public PaceCar(Transform source,Transform group)
        {
            root=new GameObject("Pace • personal best");
            root.transform.SetParent(group,false);
            shader=new Material(Mountain.Asset<Shader>("Rendering/Ghost"));
            foreach(var mesh in source.GetComponentsInChildren<MeshFilter>())
            {
                string part=mesh.gameObject.name;
                var o=new GameObject(part){layer=Mountain.FxLayer};
                o.transform.SetParent(root.transform,false);
                o.transform.localPosition=mesh.transform.localPosition;
                o.AddComponent<MeshFilter>().sharedMesh=mesh.sharedMesh;
                var renderer=o.AddComponent<MeshRenderer>();
                renderer.sharedMaterial=shader;
                if(part=="Glass")
                {
                    var glass=new MaterialPropertyBlock();
                    glass.SetFloat("_Window",1);
                    renderer.SetPropertyBlock(glass);
                }
                renderer.shadowCastingMode=ShadowCastingMode.Off;
                renderer.receiveShadows=false;
                var id=System.Array.IndexOf(new[]{"FL","FR","RL","RR"},part.Split('_')[0]);
                if(id>=0)
                {
                    if(part.EndsWith("_Caliper"))discs[id]=o.transform;
                    else {wheels[id]=o.transform;hubs[id]=o.transform.localPosition;}
                }
            }
            Hide();
        }
        public void Hide(){if(root.activeSelf)root.SetActive(false);}
        public void Pose(GhostFrame frame,Vector3 car,Camera camera,Vector3 surface)
        {
            var offset=frame.position-car;
            float d=offset.magnitude;
            // Fade through a pass without drawing a body across the cockpit or
            // between the chase camera and the player's own car.
            var view=camera.transform;
            float depth=Vector3.Dot(frame.position-view.position,view.forward);
            float along=Vector3.Dot(offset,view.forward);
            float side=Mathf.Abs(Vector3.Dot(offset,view.right));
            float clear=Mathf.Max(Mathf.InverseLerp(-1.5f,.6f,along),Mathf.InverseLerp(.85f,2.3f,side));
            float alpha=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.85f,4.8f,d))*
                        Mathf.InverseLerp(210,140,d)*Mathf.InverseLerp(1.6f,4.1f,depth)*clear;
            if(alpha<.013f){Hide();return;}
            if(!root.activeSelf)root.SetActive(true);
            shader.SetFloat("_Opacity",alpha);
            shader.SetFloat("_Brake",frame.brake01);
            root.transform.SetPositionAndRotation(frame.position,frame.rotation);
            var normal=root.transform.InverseTransformDirection(surface).normalized;
            CarVisual.PoseWheels(wheels,discs,hubs,normal.y>.65f?normal:Vector3.up,
                Quaternion.AngleAxis(frame.steerDegrees,Vector3.up),
                Quaternion.AngleAxis((frame.distance/CarVisual.WheelRadius*Mathf.Rad2Deg)%360f,Vector3.right));
        }
        public void Release(){if(shader)Object.Destroy(shader);if(root)Object.Destroy(root);}
    }
}
