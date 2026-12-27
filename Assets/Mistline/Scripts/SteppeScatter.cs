using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mistline
{
    // Submit only cells near an active camera. All variants use a single instanced grass
    // or stone mesh, including the close blades with wind-driven tips.
    public sealed class SteppeScatter : MonoBehaviour
    {
        sealed class Patch
        {
            public Vector3 centre;
            public Matrix4x4[] blades,stones,scree;
        }
        readonly List<Patch> patches=new List<Patch>();
        readonly System.Random rng=new System.Random(8460);
        Mesh blades,boulder;
        RenderParams lawn,stone;
        public int Density {get;private set;}
        public int Quality=1;
        public Camera View;
        float Pick()=> (float)rng.NextDouble();
        float Range(float a,float b)=>a+Pick()*(b-a);
        static RenderParams Draw(Material m,bool shadow)=>new RenderParams(m){
            shadowCastingMode=shadow?ShadowCastingMode.TwoSided:ShadowCastingMode.Off,
            receiveShadows=true,layer=Mountain.DetailLayer,
            lightProbeUsage=LightProbeUsage.Off,reflectionProbeUsage=ReflectionProbeUsage.Off,
            motionVectorMode=MotionVectorGenerationMode.Camera
        };
        public void Prepare(Stage course,Mountain land,Material grass,Material rock)
        {
            View=Camera.main;
            blades=Tuft();boulder=Stone();
            lawn=Draw(grass,false);stone=Draw(rock,true);
            // Fine moving blades and sub-wheel gravel disappear below a pixel in the
            // cluster and paint probes. Keep those batches on the full-size view.
            lawn.camera=View;stone.camera=View;
            var g=new List<Matrix4x4>(400);var b=new List<Matrix4x4>(250);var c=new List<Matrix4x4>(100);
            for(float start=course.FirstStation;start<course.LastStation;start+=26)
            {
                g.Clear();b.Clear();c.Clear();
                bool cliff=course.OpenRight(start);
                for(int i=0;i<470;i++)
                {
                    float side=(i&1)==0?-1:1;
                    var q=course.At(start+26*Pick());
                    if(i<300)
                    {
                        float d=.75f+Mathf.Pow(Pick(),1.8f)*25;
                        var p=q.Offset((q.halfWidth+d)*side);
                        p.y=land.Height(p.x,p.z);
                        if(p.y<q.pos.y-11)continue;
                        float patch=Mathf.PerlinNoise(p.x*.066f,p.z*.066f);
                        if(cliff&&Pick()>.206f+.356f*patch)continue;
                        if(patch<.19f||Mathf.Abs(p.y-q.pos.y)>d*.84f||cliff&&side>0)continue;
                        float size=Range(.616f,1.49f)*(.68f+patch*.89f);
                        float h=size*(d<1.45f?.61f:1f)*(cliff?.65f:1.07f);
                        g.Add(Matrix4x4.TRS(p-Vector3.up*.054f,Quaternion.Euler(0,Pick()*360,0),new Vector3(size*1.27f,h*.88f,size*1.27f)));
                    }
                    else if(i<443)
                    {
                        float d=Range(-.59f,1.41f);
                        var p=q.Offset((q.halfWidth+d)*side);
                        if(d>.55f)p.y=land.Height(p.x,p.z);
                        float size=Range(.046f,.26f);
                        if(d<.55f)size*=.74f;
                        b.Add(Matrix4x4.TRS(p,Quaternion.Euler(Range(-19,19),Pick()*360,Range(-12,12)),
                            new Vector3(size,size*Range(.28f,.78f),size*Range(.48f,1.22f))));
                    }
                    else
                    {
                        bool crag=cliff&&side<0;
                        float size=crag?Range(1.38f,6.5f):cliff?Range(.65f,3.31f):Range(.29f,1.38f);
                        float reach=Range(.73f,cliff?19:10)+.71f*size;
                        if(!cliff&&Pick()<.48f)continue;
                        var p=q.Offset((q.halfWidth+reach)*side);
                        p.y=land.Height(p.x,p.z);
                        var t=Quaternion.LookRotation(q.forward,Vector3.up)*Quaternion.Euler(Range(-28,28),Range(-34,34),Range(-23,23));
                        var scale=new Vector3(.79f,crag?Range(1.02f,1.94f):Range(.55f,1.12f),Range(1,1.9f))*size;
                        // Keep exposed faces in the same envelope as the contacts.
                        if(cliff&&side>0)continue;
                        if(crag)p.y-=size*.16f;
                        c.Add(Matrix4x4.TRS(p,t,scale));
                    }
                }
                patches.Add(new Patch{centre=course.At(start+13).pos,blades=g.ToArray(),stones=b.ToArray(),scree=c.ToArray()});
                Density+=g.Count+b.Count+c.Count;
            }
        }
        Mesh Tuft()
        {
            var tuft=new Loom();
            for(int i=0;i<71;i++)
            {
                float a=Pick()*6.283f,rot=Pick()*6.283f;
                var s=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                var across=new Vector3(Mathf.Cos(rot),0,Mathf.Sin(rot));
                var root=s*(Pick()*.41f);
                float wide=Range(.007f,.026f);
                var h=Vector3.up*Range(.108f,.42f);
                var tip=root+h+s*Range(.01f,.23f);
                Color tint=Color.Lerp(new Color(.134f,.161f,.046f),new Color(.53f,.353f,.117f),Pick()*.84f);
                if(i%9==0)tint=Color.Lerp(tint,new Color(.719f,.54f,.285f),.45f);
                tuft.Panel(root-wide*across-.094f*Vector3.up,tip-.0014f*across,tip+.0014f*across,
                           root+wide*across-.094f*Vector3.up,tint);
            }
            var m=tuft.Mesh("Tussock / feather grass");
            m.bounds=new Bounds(Vector3.up*.15f,new Vector3(1.86f,1.16f,1.86f));
            return m;
        }
        Mesh Stone()
        {
            var b=new Loom();
            var ring=new Vector3[4,9];
            for(int i=0;i<9;i++)for(int j=0;j<4;j++)
            {
                float a=i*6.283185f/9+Range(-.18f,.18f)+.088f*j;
                float r=Range(.39f,.66f)*(j==0?.62f:j==3?.58f:1f);
                ring[j,i]=new Vector3(Mathf.Cos(a)*r,(-.47f+j*.287f)+Range(-.082f,.095f),Mathf.Sin(a)*r);
            }
            for(int i=0;i<9;i++)
            {
                int k=(i+1)%9;
                for(int j=0;j<3;j++)b.Panel(ring[j,i],ring[j+1,i],ring[j+1,k],ring[j,k],Color.white);
                var top=Vector3.up*.48f;
                b.Panel(ring[3,i],top,top,ring[3,k],Color.white);
                b.Panel(ring[0,i],ring[0,k],-top,-top,Color.white);
            }
            return b.Mesh("Fractured schist");
        }
        public void Submit()
        {
            if(!View||!isActiveAndEnabled)return;
            var p=View.transform.position;
            float scale=Quality==0?.69f:Quality==1?1:1.39f;
            foreach(var patch in patches)
            {
                float d=(p-patch.centre).sqrMagnitude/(scale*scale);
                if(d<326*326&&patch.scree.Length>0)Graphics.RenderMeshInstanced(stone,boulder,0,patch.scree);
                if(d<85*85&&patch.stones.Length>0)Graphics.RenderMeshInstanced(stone,boulder,0,patch.stones);
                if(d<112*112&&patch.blades.Length>0)Graphics.RenderMeshInstanced(lawn,blades,0,patch.blades);
            }
        }
        void LateUpdate()=>Submit();
        void OnDestroy(){if(blades)Destroy(blades);if(boulder)Destroy(boulder);}
    }
}
