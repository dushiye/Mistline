// The road survey, terrain and props are baked together in Tools/World.
// This reader avoids per-frame terrain creation and keeps exactly one surface shared by both renderers.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mistline
{
    public sealed partial class Mountain : IDisposable
    {
        public const int RoadLayer = 10, CarLayer = 11, DetailLayer = 12, LandscapeLayer = 13, FarLayer = 14, FxLayer = 15, RailLayer = 16;
        const int SourceSize = 1537;
        readonly float[] grid;
        readonly Texture2D heights;
        public float WaterLevel => 8f;
        public int TriangleCount { get; private set; }
        public int InstanceCount { get; private set; }
        readonly GameObject parent;
        readonly Dictionary<string, Material> materials = new Dictionary<string, Material>();
        readonly List<Mesh> chunks = new List<Mesh>(1400);
        readonly List<Renderer> terrain = new List<Renderer>(1400);
        readonly List<float> limits = new List<float>(1400);
        readonly List<Vector3> centres = new List<Vector3>(1400);
        readonly Material sky;
        readonly Light sun;
        Vector3 lastCullingEye = Vector3.positiveInfinity;
        float drawScale = 1;
        readonly string[] kinds = { "Ground","Hills","Water","Asphalt","Ballast","Masonry","Outcrop","Escarpment","Metal","Concrete","Reflect","Lamp","Sign","ShoreFir" };
        readonly Stage steppe;
        BayanSurface reliefMap;
        public Mountain(Transform root,Stage course=null)
        {
            if(course!=null&&course.IsBayan)steppe=course;
            parent = new GameObject(steppe==null?"Wuling Pass • 5,903 m":"Bayanbulak • Tian Shan");
            parent.transform.SetParent(root, false);
            if(steppe==null)
            {
            grid=new float[SourceSize*SourceSize];
            var relief = Asset<TextAsset>("World/Relief").bytes;
            if (relief.Length != grid.Length*4) throw new InvalidDataException("Relief must be a 1537 metre grid");
            Buffer.BlockCopy(relief,0,grid,0,relief.Length);
            heights=new Texture2D(SourceSize,SourceSize,TextureFormat.RFloat,true,true)
            {
                name="Cloud base • terrain heights",wrapMode=TextureWrapMode.Clamp,filterMode=FilterMode.Trilinear
            };
            heights.SetPixelData(grid,0);
            heights.Apply(true,true);
            Shader.SetGlobalTexture("_MLHeight",heights);
            Globe("_MLSky", "kloofendal_misty_morning_puresky_2k");
            Globe("_MLPines", "misty_pines_1k");
            Globe("_MLNoise", "Weather");
            Globe("_MLCanopy", "Canopy");
            Globe("_MLMacro","aerial_asphalt_01_diff_2k");
            Globe("_MLRough","asphalt_01_rough_2k");
            Globe("_MLStone","rock_boulder_dry_diff_1k");
            Globe("_MLStoneNormal","rock_boulder_dry_nor_gl_1k");
            Globe("_MLSoil","forest_floor_diff_1k");
            Globe("_MLSoilNormal","forest_floor_nor_gl_1k");
            }
            else
            {
                Globe("_MLSky","kloppenheim_03_puresky_2k");
                Globe("_MLNoise","Weather");
                Globe("_MLStone","mountainside_diff_2k");
                Globe("_MLStoneNormal","mountainside_nor_gl_2k");
                Globe("_MLSoil","aerial_grass_rock_diff_1k");
                Globe("_MLSoilNormal","gravelly_sand_nor_gl_1k");
            }
            sky = new Material(Asset<Shader>(steppe==null?"Rendering/Sky":"Bayan/SteppeSky")) {name="Cloud field"};
            RenderSettings.skybox = sky;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Skybox;
            RenderSettings.defaultReflectionResolution = 128;
            RenderSettings.reflectionBounces = 1;
            RenderSettings.reflectionIntensity = .76f;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(.675f,.743f,.788f);
            var lamp = new GameObject("Break in the clouds");
            lamp.transform.SetParent(parent.transform,false);
            sun = lamp.AddComponent<Light>();
            sun.type=LightType.Directional;
            sun.transform.rotation=Quaternion.LookRotation(new Vector3(-.69191f,-.48373f,.53601f), Vector3.up);
            sun.color=new Color(1f,.939f,.857f);
            sun.shadows=LightShadows.Soft;
            sun.shadowNormalBias=.46f;
            sun.shadowBias=.05f;
            sun.renderMode=LightRenderMode.ForcePixel;
            RenderSettings.sun=sun;
            if(steppe==null)CreateMaterials();
            else
            {
                sun.transform.rotation=Quaternion.LookRotation(new Vector3(-.707f,-.295f,-.644f),Vector3.up);
                CreateSteppeMaterials();
            }
        }

        public static T Asset<T>(string path) where T:UnityEngine.Object
        {
            var asset=Resources.Load<T>(path);
            if (!asset) throw new FileNotFoundException("Missing Mistline asset in Resources/"+path);
            return asset;
        }
        static void Globe(string id,string name) { Shader.SetGlobalTexture(id,Asset<Texture2D>("World/"+name)); }
        void CreateMaterials()
        {
            var program=Asset<Shader>("Rendering/Watershed");
            for(int i=0;i<kinds.Length;i++)
            {
                var m=new Material(program) {name="Rain • "+kinds[i], enableInstancing=true};
                m.SetFloat("_Kind",i);
                m.EnableKeyword(i<3?"ML_GROUND":i==3?"ML_ROAD":"ML_PROPS");
                materials.Add(kinds[i],m);
            }
            TexturePair("Asphalt","asphalt_01","2k");
            TexturePair("Ballast","gravelly_sand","1k");
            TexturePair("Masonry","rock_wall_08","1k");
            TexturePair("Outcrop","rock_face_02","2k");
            TexturePair("Escarpment","mountainside","2k");
            materials["ShoreFir"].SetTexture("_MLBase",Asset<Texture2D>("Forest/Range"));
            materials["Sign"].SetTexture("_MLBase",Asset<Texture2D>("World/PassSigns"));
        }
        void TexturePair(string kind,string source,string res)
        {
            var m=materials[kind];
            m.SetTexture("_MLBase",Asset<Texture2D>("World/"+source+"_diff_"+res));
            m.SetTexture("_MLNormal",Asset<Texture2D>("World/"+source+"_nor_gl_"+res));
        }
        public void SetWeather(float wetness,float rain)
        {
            sun.intensity=Mathf.Lerp(1.06f,.52f,wetness);
            sun.shadowStrength=Mathf.Lerp(.82f,.51f,wetness);
            RenderSettings.ambientSkyColor = Color.Lerp(new Color(.785f,.828f,.893f),new Color(.663f,.743f,.827f),wetness);
            RenderSettings.ambientEquatorColor = new Color(.459f,.505f,.527f);
            RenderSettings.ambientGroundColor = new Color(.194f,.212f,.22f);
            RenderSettings.fogDensity=.00067f+.000876f*rain;
            if(steppe!=null)
            {
                sun.intensity=Mathf.Lerp(1.54f,.60f,wetness);
                sun.color=Color.Lerp(new Color(1f,.854f,.663f),new Color(.963f,.964f,.986f),wetness);
                RenderSettings.ambientSkyColor=Color.Lerp(new Color(.763f,.818f,.917f),new Color(.668f,.722f,.82f),wetness);
                RenderSettings.ambientEquatorColor=new Color(.51f,.529f,.51f);
                RenderSettings.ambientGroundColor=new Color(.34f,.299f,.244f);
                RenderSettings.fogDensity=.000081f+.00027f*rain;
            }
        }
        public void LoadGeometry()
        {
            if(steppe!=null){LoadSteppe();return;}
            foreach(string name in new[]{"Watershed","Horizon","Shore","Ascent","Crossing","Cliffs"}) ReadChunks(name);
        }
        void ReadChunks(string archive)
        {
            var file=Asset<TextAsset>("World/"+archive);
            var group=new GameObject(archive);
            group.transform.SetParent(parent.transform,false);
            var rocks=new Mesh[2];
            using(var data=new MemoryStream(file.bytes,false))
            using(var reader=new BinaryReader(data))
            {
                if(reader.ReadUInt32()!=0x3254534d)throw new InvalidDataException("World version • "+archive);
                int count=reader.ReadInt32();
                if(count<1||count>10000)throw new InvalidDataException("World count");
                for(int i=0;i<count;i++)
                {
                    int length=reader.ReadInt32(),vertices=reader.ReadInt32(),ni=reader.ReadInt32();
                    reader.ReadInt32();
                    float range=reader.ReadSingle();
                    if(length<1||length>128||vertices<3||vertices>2000000||ni<3||ni%3!=0||ni>9000000||
                        (data.Length-data.Position)<length+36L*vertices+4L*ni)throw new InvalidDataException("Truncated world mesh");
                    string name=Encoding.ASCII.GetString(reader.ReadBytes(length));
                    string kind=name.Substring(name.LastIndexOf('/')+1);
                    var v=new Vector3[vertices];var n=new Vector3[vertices];
                    var uv=new Vector2[vertices];var c=new Color32[vertices];
                    for(int j=0;j<vertices;j++)
                    {
                        v[j]=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                        n[j]=new Vector3(reader.ReadSingle(),reader.ReadSingle(),reader.ReadSingle());
                        uv[j]=new Vector2(reader.ReadSingle(),reader.ReadSingle());
                        c[j]=new Color32(reader.ReadByte(),reader.ReadByte(),reader.ReadByte(),reader.ReadByte());
                    }
                    var indices=new int[ni];
                    Buffer.BlockCopy(reader.ReadBytes(ni*4),0,indices,0,ni*4);
                    var mesh=new Mesh { name=name, indexFormat=vertices>65535?IndexFormat.UInt32:IndexFormat.UInt16,
                        vertices=v,normals=n,uv=uv,colors32=c,triangles=indices };
                    chunks.Add(mesh);
                    mesh.UploadMeshData(true);
                    TriangleCount+=ni/3;
                    if(archive=="Cliffs") rocks[i]=mesh;
                    else AddRenderer(mesh,kind,range,group.transform,Vector3.zero,Quaternion.identity,Vector3.one);
                }
                if(data.Position!=data.Length)throw new InvalidDataException("Extra bytes after "+archive);
            }
            Resources.UnloadAsset(file);
            if(archive!="Cliffs")return;
            byte[] sites=Asset<TextAsset>("World/CliffSites").bytes;
            var pts=new float[sites.Length/4];
            Buffer.BlockCopy(sites,0,pts,0,sites.Length);
            if(pts.Length%8!=0)throw new InvalidDataException("Cliff placement table");
            for(int k=0;k<pts.Length;k+=8)
            {
                int id=(int)pts[k];
                AddRenderer(rocks[id],kinds[6+id],398f,group.transform,new Vector3(pts[k+1],pts[k+2],pts[k+3]),
                    Quaternion.Euler(0,pts[k+4],0),new Vector3(pts[k+5],pts[k+6],pts[k+7]));
                InstanceCount++;
            }
        }
        void AddRenderer(Mesh mesh,string kind,float range,Transform group,Vector3 p,Quaternion q,Vector3 scale)
        {
            int layer=kind=="Asphalt"?RoadLayer:kind=="Ground"?LandscapeLayer:kind=="Hills"||kind=="Water"||kind=="ShoreFir"?FarLayer:
                      range<=425f?DetailLayer:RailLayer;
            var go=new GameObject(mesh.name) {layer=layer};
            go.transform.SetParent(group,false);
            go.transform.SetLocalPositionAndRotation(p,q);
            go.transform.localScale=scale;
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var mr=go.AddComponent<MeshRenderer>();
            mr.sharedMaterial=materials[kind];
            mr.shadowCastingMode=(layer==FarLayer||layer==RoadLayer||kind=="Lamp"||kind=="Reflect"||kind=="Sign")
                ?ShadowCastingMode.Off:ShadowCastingMode.TwoSided;
            mr.receiveShadows=true;
            mr.reflectionProbeUsage=ReflectionProbeUsage.Off;
            mr.lightProbeUsage=LightProbeUsage.Off;
            mr.motionVectorGenerationMode=MotionVectorGenerationMode.Camera;
            if(range<2200f)
            {
                float radius=mr.bounds.extents.magnitude;
                centres.Add(mr.bounds.center);
                limits.Add(range+radius);
                terrain.Add(mr);
            }
        }
        public void SetQuality(int q)
        {
            if(Grass)Grass.Quality=q;
            drawScale=q==2?1.14f:q==1?.87f:.58f;
            lastCullingEye=Vector3.positiveInfinity;
        }
        public void Cull(Vector3 eye)
        {
            if((lastCullingEye-eye).sqrMagnitude<15f)return;
            lastCullingEye=eye;
            for(int i=0;i<terrain.Count;i++)
            {
                float r=limits[i]*drawScale;
                bool show=(centres[i]-eye).sqrMagnitude < r*r;
                if(terrain[i].enabled!=show)terrain[i].enabled=show;
            }
        }
        public float Height(float x,float z)
        {
            if(reliefMap!=null)return reliefMap.Height(x,z);
            float a=Mathf.Clamp(x+768f,0,1535.999f),b=Mathf.Clamp(z+384f,0,1535.999f);
            int id=(int)b*SourceSize+(int)a;
            float t=a-(int)a;
            return Mathf.Lerp(Mathf.Lerp(grid[id],grid[id+1],t),Mathf.Lerp(grid[id+SourceSize],grid[id+SourceSize+1],t),b-(int)b);
        }
        public Vector3 Normal(float x,float z)
        {
            return new Vector3(Height(x-.5f,z)-Height(x+.5f,z),1f,Height(x,z-.5f)-Height(x,z+.5f)).normalized;
        }
        public void Dispose()
        {
            if(steppe!=null)steppe.TerrainHeight=null;
            foreach(var m in chunks) if(m) UnityEngine.Object.Destroy(m);
            foreach(var m in materials.Values) if(m) UnityEngine.Object.Destroy(m);
            if(sky)UnityEngine.Object.Destroy(sky);
            if(heights)UnityEngine.Object.Destroy(heights);
            if(parent)UnityEngine.Object.Destroy(parent);
        }
    }
}
