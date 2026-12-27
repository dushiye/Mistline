using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mistline
{
    public sealed partial class Mountain
    {
        public SteppeScatter Grass { get; private set; }
        static readonly string[] LandTypes={"Upland","Gravel","Kaidu","Fixtures","Fescue","Shale"};
        void CreateSteppeMaterials()
        {
            Shader shader=Asset<Shader>("Bayan/HighPass");
            foreach(string kind in LandTypes)
            {
                var material=new Material(shader){name="Bayan • "+kind,enableInstancing=true};
                material.EnableKeyword("BP_"+kind.ToUpperInvariant());
                materials.Add(kind,material);
            }
            TexturePair("Gravel","gravel_ground_01","1k");
            TexturePair("Upland","rock_face_02","2k");
            TexturePair("Shale","rock_face_02","2k");
        }
        void LoadSteppe()
        {
            var archive=Asset<TextAsset>("Bayan/Range");
            reliefMap=new BayanSurface(archive.bytes,SurfaceTile);
            steppe.TerrainHeight=reliefMap.Height;
            Resources.UnloadAsset(archive);
            var water=new Loom();
            water.Panel(new Vector3(-210,0,-6600),new Vector3(-210,0,6600),
                new Vector3(2800,0,6600),new Vector3(2800,0,-6600),Color.white);
            Submit(water,"Kaidu",FarLayer,30000,"The headwaters");
            LayRoad();
            Ranches();
            var cover=new GameObject("High meadows • scree").AddComponent<SteppeScatter>();
            cover.transform.SetParent(parent.transform,false);
            cover.Prepare(steppe,this,materials["Fescue"],materials["Shale"]);
            Grass=cover;
        }
        void SurfaceTile(int band,Vector3[] positions,byte[] attr,int[] indices)
        {
            var normals=new Vector3[positions.Length];
            var color=new Color32[positions.Length];
            for(int i=0,j=0;i<positions.Length;i++,j+=6)
            {
                float x=(attr[j]-128)/127f,z=(attr[j+1]-128)/127f;
                normals[i]=new Vector3(x,Mathf.Max(0,1-Mathf.Abs(x)-Mathf.Abs(z)),z).normalized;
                color[i]=new Color32(attr[j+2],attr[j+3],attr[j+4],attr[j+5]);
            }
            var tile=new Mesh {name=band==0?"Shoulder":"Tian Shan",vertices=positions,normals=normals,colors32=color,triangles=indices};
            Landscape(tile,"Upland",band==0?LandscapeLayer:FarLayer,30000);
        }
        void Landscape(Mesh mesh,string kind,int layer,float distance)
        {
            TriangleCount+=(int)mesh.GetIndexCount(0)/3;
            chunks.Add(mesh);
            mesh.UploadMeshData(true);
            var go=new GameObject(mesh.name){layer=layer};
            go.transform.SetParent(parent.transform,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var mr=go.AddComponent<MeshRenderer>();
            mr.sharedMaterial=materials[kind];
            mr.receiveShadows=true;
            mr.reflectionProbeUsage=ReflectionProbeUsage.Off;
            mr.lightProbeUsage=LightProbeUsage.Off;
            mr.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
            mr.shadowCastingMode=layer==FarLayer||layer==RoadLayer?ShadowCastingMode.Off:ShadowCastingMode.TwoSided;
            if(distance<3000)
            {
                centres.Add(mr.bounds.center);
                limits.Add(distance+mr.bounds.extents.magnitude);
                terrain.Add(mr);
            }
        }
        void Submit(Loom b,string key,int layer,float range,string label)
        {
            if(b.p.Count==0)return;
            Landscape(b.Mesh(label),key,layer,range);
            b.Clear();
        }
        // All road widths and the cliff opening come from the authoritative route.
        // Working in consecutive cells keeps draw calls bounded as the player moves.
        void LayRoad()
        {
            RoadPoint[] pins=steppe.Points;
            var road=new Loom();
            var fence=new Loom();
            var marker=new Loom();
            var rand=new System.Random(851);
            float[] bands={-1,-.903f,-.64f,-.24f,0,.24f,.64f,.903f,1};
            int nextGate=-1;
            int nextTurn=0;
            for(int block=0;block<pins.Length-1;block+=65)
            {
                int last=Mathf.Min(pins.Length-1,block+65);
                for(int i=block;i<=last;i++)
                {
                    var q=pins[i];
                    for(int j=0;j<bands.Length;j++)
                    {
                        float side=bands[j];
                        float reach=side*(q.halfWidth+.567f);
                        float height=.008f-.012f*Mathf.Pow(Mathf.Abs(side),6);
                        int n=road.p.Count;
                        road.Vert(q.Offset(reach,height),q.up,Color.white,new Vector2(reach,q.s),side);
                        if(i>block&&j!=0)road.Link(n-bands.Length-1,n-1,n,n-bands.Length);
                    }
                    if(i==last)continue;
                    var b=pins[i+1];
                    if(i%7==0)
                    {
                        foreach(int side in Hands)
                        {
                            bool open=side==1&&steppe.OpenRight(q.s);
                            if(open)
                            {
                                if(i%14==0)Pennant(marker,q,(float)rand.NextDouble());
                            }
                            else
                            {
                                var p=q.Offset(side*(q.halfWidth+.615f));
                                bool inner=side==-1&&steppe.OpenRight(q.s);
                                Marker(marker,p,q.forward,inner);
                            }
                        }
                    }
                    foreach(int side in Hands)
                    {
                        if(side==1&&steppe.OpenRight((q.s+b.s)*.5f))continue;
                        bool cutting=side==-1 && steppe.OpenRight(q.s);
                        if(cutting)continue;
                        float edge=q.halfWidth+.565f;
                        var aPos=q.Offset(side*edge);var bPos=b.Offset(side*(b.halfWidth+.565f));
                        if(i%2==0)
                        {
                            fence.Beam(aPos-Vector3.up*.13f,aPos+Vector3.up*.87f,.104f,Post);
                            if(i%8==0)fence.Beam(aPos+Vector3.up*.68f,aPos+Vector3.up*.79f,.114f,Ochre);
                        }
                        // Weathered timber and two strands of galvanized pasture fence.
                        fence.Beam(aPos+Vector3.up*.61f,bPos+Vector3.up*.61f,.037f,Cable);
                        fence.Beam(aPos+Vector3.up*.32f,bPos+Vector3.up*.32f,.025f,Cable);
                    }
                    float beam=nextGate<0?0:steppe.Gates[Mathf.Min(nextGate,steppe.Gates.Length-1)];
                    if(nextGate<steppe.Gates.Length&&q.s<=beam&&b.s>beam)
                    {
                        Gate(marker,steppe.At(beam),nextGate<0||nextGate==steppe.Gates.Length-1,nextGate<0);
                        nextGate++;
                    }
                    while(nextTurn<steppe.Turns.Length && steppe.Turns[nextTurn].entry-36<=b.s)
                    {
                        Turn turn=steppe.Turns[nextTurn++];
                        if(turn.entry>56&&turn.radius<90)TurnBoard(marker,turn);
                    }
                }
                Submit(road,"Gravel",RoadLayer,2200,"Compact gravel");
                Submit(fence,"Fixtures",DetailLayer,356,"Paddock wire");
                Submit(marker,"Fixtures",RailLayer,772,"Course control");
            }
        }
        static readonly int[] Hands={-1,1};
        static readonly Color Post=new Color(.185f,.131f,.094f);
        static readonly Color Cable=new Color(.161f,.154f,.135f);
        static readonly Color Ochre=new Color(.965f,.211f,.022f);
        static readonly Color Canvas=new Color(.93f,.87f,.713f);
        static readonly Color Coal=new Color(.022f,.029f,.032f);
        static readonly Color Red=new Color(.69f,.04f,.012f);
        static void Marker(Loom b,Vector3 p,Vector3 forward,bool rock)
        {
            var up=Vector3.up;
            b.Beam(p-.19f*up,p+up*.912f,.113f,Canvas);
            b.Beam(p+up*.482f,p+up*.876f,.12f,rock?Red:Coal);
            b.Beam(p+up*.625f,p+up*.75f,.13f,Ochre);
        }
        static void Pennant(Loom b,RoadPoint q,float r)
        {
            // Slender, flexible course markers. No collision barrier on this side of the road.
            Vector3 p=q.Offset(q.halfWidth+.46f);
            Vector3 tip=p+Vector3.up*(1.04f+r*.34f);
            b.Beam(p-Vector3.up*.13f,tip,.037f,Post);
            b.Beam(tip-Vector3.up*.43f,tip,.043f,Red);
            b.Beam(tip-Vector3.up*.123f,tip,.046f,Canvas);
            b.Panel(tip-.383f*Vector3.up,tip,tip+.527f*q.right-.062f*Vector3.up,tip+.527f*q.right-.26f*Vector3.up,Red,1);
        }
        static void Gate(Loom b,RoadPoint q,bool major,bool starting)
        {
            var u=Vector3.up;
            float half=q.halfWidth+.64f;
            var r=new Vector3(q.forward.z,0,-q.forward.x).normalized;
            var z=q.pos;
            foreach(int side in Hands)
            {
                Vector3 p=z+side*r*half;
                Color field=starting?Red:Ochre;
                float y=major?5.38f:3.88f;
                b.Beam(p-u*.51f,p+u*y,major?.18f:.053f,Coal);
                if(major)
                {
                    b.Beam(p-u*.20f,p+u*1.82f,.42f,field);
                    b.Beam(p+u*1.79f,p+u*4.38f,.33f,Coal);
                }
                var a=p+u*(y-.092f);
                Vector3 wing=r*(.802f*side);
                b.Panel(a-2.6f*u,a,a+wing-.25f*u,a+wing-2.74f*u,field,2);
                b.Beam(a,a+wing-.25f*u,.05f,Coal);
                if(!major)continue;
                for(int i=0;i<3;i++)
                {
                    var st=q.Offset((q.halfWidth+.93f)*side,-.21f)+q.forward*(6+i*6);
                    b.Beam(st-.76f*u,st+4.5f*u,.044f,Post);
                    st+=u*4.5f;
                    var v=r*side*.73f;
                    b.Panel(st-3*u,st,st+v-.25f*u,st+v-3.19f*u,i==1?Canvas:field,2);
                }
            }
            if(major)
            {
                var bar=z+u*4.46f;
                foreach(int side in Hands)b.Beam(bar+side*half*r,bar+side*half*r+.93f*u,.15f,Coal);
                b.Beam(bar+half*r,bar-half*r,.12f,Cable);
                b.Beam(bar+.99f*u+half*r,bar+.99f*u-half*r,.16f,Cable);
                b.Panel(bar-half*r,bar+u-half*r,bar+u+half*r,bar+half*r,starting?Coal:Red,3);
            }
        }

        void TurnBoard(Loom b,Turn turn)
        {
            bool tight=turn.hairpin||turn.radius<36;
            int count=tight?3:1;
            for(int j=0;j<count;j++)
            {
                float station=j==0?turn.entry-32f:turn.apex+(j-1.5f)*12;
                var q=steppe.At(station);
                int side=steppe.OpenRight(station)?-1:-turn.side;
                var pivot=q.Offset(side*(q.halfWidth+.51f));
                Vector3 f=steppe.At(station-15f).forward;
                var r=new Vector3(f.z,0,-f.x).normalized*turn.side;
                var u=Vector3.up;
                b.Beam(pivot-u*.26f,pivot+u*1.47f,.072f,Post);
                var c=pivot+u*1.19f;
                var w=r*.389f;
                var h=u*.344f;
                b.Panel(c-w-h,c-w+h,c+w+h,c+w-h,tight?Ochre:Canvas,4);
            }
        }
    }

    // Small streaming road and prop builder. UV.z selects a physical cloth or sign treatment.
    internal sealed class Loom
    {
        public readonly List<Vector3> p=new List<Vector3>();
        readonly List<Vector3> norm=new List<Vector3>(),uv=new List<Vector3>();
        readonly List<Color32> tint=new List<Color32>();
        readonly List<int> tri=new List<int>();
        public void Clear(){p.Clear();norm.Clear();uv.Clear();tint.Clear();tri.Clear();}
        public void Vert(Vector3 v,Vector3 normal,Color c,Vector2 st,float tag=0)
        {
            p.Add(v);norm.Add(normal);tint.Add(c);uv.Add(new Vector3(st.x,st.y,tag));
        }
        public void Link(int a,int b,int c,int d){tri.Add(a);tri.Add(b);tri.Add(c);tri.Add(a);tri.Add(c);tri.Add(d);}
        public void Panel(Vector3 a,Vector3 b,Vector3 c,Vector3 d,Color color,float tag=0)
        {
            Vector3 n=Vector3.Cross(b-a,d-a).normalized;
            int i=p.Count;
            Vert(a,n,color,Vector2.zero,tag);Vert(b,n,color,Vector2.up,tag);
            Vert(c,n,color,Vector2.one,tag);Vert(d,n,color,Vector2.right,tag);
            Link(i,i+1,i+2,i+3);
        }
        public void Beam(Vector3 a,Vector3 b,float width,Color c)
        {
            var t=(b-a).normalized;
            var x=Vector3.Cross(t,Mathf.Abs(t.y)>.91f?Vector3.right:Vector3.up).normalized*(width*.5f);
            var y=Vector3.Cross(t,x);
            Panel(a+x+y,b+x+y,b+x-y,a+x-y,c);
            Panel(a+x-y,b+x-y,b-x-y,a-x-y,c);
            Panel(a-x-y,b-x-y,b-x+y,a-x+y,c);
            Panel(a-x+y,b-x+y,b+x+y,a+x+y,c);
            Panel(b+x-y,b+x+y,b-x+y,b-x-y,c);
        }
        public Mesh Mesh(string label)
        {
            var m=new Mesh{name=label,indexFormat=p.Count>=65535?IndexFormat.UInt32:IndexFormat.UInt16};
            m.SetVertices(p);m.SetNormals(norm);m.SetColors(tint);m.SetUVs(0,uv);m.SetTriangles(tri,0);
            return m;
        }
    }
}
