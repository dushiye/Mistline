// Aster GT-07 from Art/Car/rebuild.py. See Art/Car/README.md for asset attribution.
// Input is metres / second, right-positive road wheel angle in degrees and brake 0-1.
using System;
using System.IO;
using System.Text;
using System.Runtime.InteropServices;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mistline
{
    [DisallowMultipleComponent]
    public sealed partial class CarVisual : MonoBehaviour
    {
        public const float WheelRadius = 0.39525f;
        static readonly int BrakeProperty = Shader.PropertyToID("_Brake");
        static readonly int WetProperty = Shader.PropertyToID("_Wetness");
        static readonly int Motion = Shader.PropertyToID("_CabinMotion");
        static readonly int Instruments = Shader.PropertyToID("_CabinDials");
        static readonly int DriverGlass = Shader.PropertyToID("_Cabin");
        static readonly string[] Wheels = { "FL", "FR", "RL", "RR" };

        // The file stores interleaved position, normal, sRGB + material ID and
        // metal / smoothness / clearcoat / emission in the fourth attribute.
        [StructLayout(LayoutKind.Sequential, Pack = 4)]
        internal struct PackedVertex
        {
            public Vector3 position;
            public Vector3 normal;
            public uint color;
            public uint finish;
        }

        internal static readonly VertexAttributeDescriptor[] Layout = {
            new VertexAttributeDescriptor(VertexAttribute.Position,  VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Normal,    VertexAttributeFormat.Float32, 3),
            new VertexAttributeDescriptor(VertexAttribute.Color,     VertexAttributeFormat.UNorm8,  4),
            new VertexAttributeDescriptor(VertexAttribute.TexCoord0, VertexAttributeFormat.UNorm8,  4)
        };

        readonly Mesh[] ownedMeshes = new Mesh[10];
        readonly Transform[] rollers = new Transform[4];
        readonly Transform[] calipers = new Transform[4];
        readonly Light[] tails = new Light[2];
        readonly Vector3[] hubs = new Vector3[4];
        Quaternion spin = Quaternion.identity, steer = Quaternion.identity;
        Material paint, glass;
        GameObject model;
        float angle, wetness = 1f;
        bool ready;

        // The second car borrows immutable GPU meshes. Its materials, transforms,
        // suspension and lower-detail geometry belong to that car.
        internal Mesh SharedPart(int index) => ownedMeshes[index];
        internal Vector3 RestHub(int index) => stockHubs[index];

        public void Build()
        {
            if (ready) return;
            var data = Resources.Load<TextAsset>("Car/Aster");
            var opaqueShader = Resources.Load<Shader>("Car/CarSurface");
            var glassShader = Resources.Load<Shader>("Car/CarGlass");
            if (!data || !opaqueShader || !glassShader)
                throw new InvalidOperationException("The Aster model and both shaders are required in Resources/Car.");

            try
            {
                paint = new Material(opaqueShader) { name = "Aster • bodywork and optics" };
                glass = new Material(glassShader) { name = "Aster • laminated glass" };
                model = new GameObject("Aster GT-07");
                model.layer = gameObject.layer;
                model.transform.SetParent(transform, false);
                using (var stream = new MemoryStream(data.bytes, false))
                using (var reader = new BinaryReader(stream))
                {
                    if (reader.ReadUInt32() != 0x31544741U || reader.ReadInt32() != ownedMeshes.Length)
                        throw new InvalidDataException("Not an AGT1 mesh file.");
                    for (int part = 0; part < ownedMeshes.Length; part++)
                        BuildPiece(reader, part);
                    if (stream.Position != stream.Length)
                        throw new InvalidDataException("Unexpected data after Aster mesh.");
                }
                for (int wheel = 0; wheel < 4; wheel++)
                    if (!rollers[wheel] || !calipers[wheel])
                        throw new InvalidDataException("Aster wheel assembly missing " + Wheels[wheel]);
                for (int side = 0; side < 2; side++)
                {
                    float sign = side == 0 ? -1f : 1f;
                    var front = headlights[side] = Lamp("Low beam", LightType.Spot, new Vector3(sign * .535f, .654f, 2.256f),
                                     new Color(.82f, .915f, 1f), 5.4f, 46f);
                    front.transform.localRotation = Quaternion.Euler(6.5f, sign * 2f, 0f);
                    front.spotAngle = 49f;
                    front.innerSpotAngle = 24f;
                    front.renderMode = LightRenderMode.ForcePixel;
                    tails[side] = Lamp("Brake lamp", LightType.Point, new Vector3(sign * .637f, .684f, -2.298f),
                                       new Color(1f, .075f, .028f), .38f, 2.2f);
                }
                Array.Copy(hubs,stockHubs,4);
                ready = true;
                SetWetness(wetness);
                Pose(0f, 0f, 0f, 0f);
            }
            catch
            {
                Release();
                throw;
            }
        }

        void BuildPiece(BinaryReader input, int part)
        {
            string id = Encoding.ASCII.GetString(input.ReadBytes(16)).TrimEnd('\0');
            var pivot = new Vector3(input.ReadSingle(), input.ReadSingle(), input.ReadSingle());
            int count = input.ReadInt32(), triangles = input.ReadInt32();
            if (count < 1 || count > 600000 || triangles < 1 || triangles > 500000 ||
                input.BaseStream.Length - input.BaseStream.Position < count * 32L + triangles * 12L)
                throw new InvalidDataException("Invalid mesh size for Aster " + id);

            var vertices = new PackedVertex[count];
            for (int i = 0; i < count; i++)
            {
                vertices[i].position = new Vector3(input.ReadSingle(), input.ReadSingle(), input.ReadSingle());
                vertices[i].normal = new Vector3(input.ReadSingle(), input.ReadSingle(), input.ReadSingle());
                vertices[i].color = input.ReadUInt32();
                vertices[i].finish = input.ReadUInt32();
            }
            if(id=="Body")
            {
                var resource = Resources.Load<TextAsset>("Car/Cabin");
                var tags = resource.bytes;
                if(tags.Length!=8+count || BitConverter.ToUInt32(tags,0)!=0x31424143U || BitConverter.ToInt32(tags,4)!=count)
                    throw new InvalidDataException("CAB1 rig does not match AGT1 model.");
                for(int i=0;i<count;i++)vertices[i].color|=(uint)tags[8+i]<<24;
            }
            var indexes = new int[triangles * 3];
            for (int i = 0; i < indexes.Length; i++)
            {
                indexes[i] = input.ReadInt32();
                if ((uint)indexes[i] >= (uint)count)
                    throw new InvalidDataException("Invalid triangle in Aster " + id);
            }
            if(part<2)
            {
                donorVertices[part]=vertices;
                donorIndices[part]=indexes;
            }
            var mesh=ownedMeshes[part]=MakePanel("Aster • "+id,vertices,indexes);

            var piece = new GameObject(id);
            piece.layer = gameObject.layer;
            piece.transform.SetParent(model.transform, false);
            piece.transform.localPosition = pivot;
            piece.AddComponent<MeshFilter>().sharedMesh = mesh;
            if(part<2)panels[part]=piece.GetComponent<MeshFilter>();
            var renderer = piece.AddComponent<MeshRenderer>();
            if(part>=2)
            {
                var properties=new MaterialPropertyBlock();
                properties.SetFloat("_Wheel",1f);
                renderer.SetPropertyBlock(properties);
            }
            bool clear = id == "Glass";
            renderer.sharedMaterial = clear ? glass : paint;
            renderer.shadowCastingMode = clear ? ShadowCastingMode.Off : ShadowCastingMode.TwoSided;
            renderer.receiveShadows = !clear;
            renderer.reflectionProbeUsage = ReflectionProbeUsage.Simple;
            renderer.probeAnchor = transform;

            for (int i = 0; i < Wheels.Length; i++)
            {
                if (id == Wheels[i])
                {
                    rollers[i] = piece.transform;
                    hubs[i] = pivot;
                }
                if (id == Wheels[i] + "_Caliper") calipers[i] = piece.transform;
            }
        }

        static Mesh MakePanel(string title,PackedVertex[] vertices,int[] indexes)
        {
            var mesh=new Mesh{name=title};
            int count=vertices.Length;
            if (count > 65535) mesh.indexFormat = IndexFormat.UInt32;
            mesh.SetVertexBufferParams(count, Layout);
            mesh.SetVertexBufferData(vertices, 0, 0, count);
            mesh.SetIndices(indexes, MeshTopology.Triangles, 0, true);
            // Interleaved uploads can otherwise leave point-sized bounds at
            // the origin, behind a camera sitting inside the body shell.
            var extent = new Bounds(vertices[0].position,Vector3.zero);
            for (int i = 1; i < count; i++) extent.Encapsulate(vertices[i].position);
            extent.Expand(.045f);
            mesh.bounds = extent;
            var sub = mesh.GetSubMesh(0);
            sub.bounds = extent;
            mesh.SetSubMesh(0,sub,MeshUpdateFlags.DontRecalculateBounds);
            mesh.UploadMeshData(true);

            return mesh;
        }

        Light Lamp(string label, LightType type, Vector3 local, Color color, float intensity, float range)
        {
            var lamp = new GameObject(label);
            lamp.layer = gameObject.layer;
            lamp.transform.SetParent(model.transform, false);
            lamp.transform.localPosition = local;
            var source = lamp.AddComponent<Light>();
            source.type = type;
            source.color = color;
            source.intensity = intensity;
            source.range = range;
            source.shadows = LightShadows.None;
            return source;
        }

        public static readonly string[] Colours={"朱砂红","冰川银","深海蓝","日光黄","松针绿","石墨黑"};
        public static readonly Color32[] Finishes={
            new Color32(221,52,28,255),new Color32(204,213,221,255),new Color32(29,90,192,255),
            new Color32(252,158,18,255),new Color32(18,116,99,255),new Color32(48,55,61,255)
        };
        public void Finish(int index)
        {
            if(!paint)return;
            var c=((Color)Finishes[index]).linear;
            paint.SetVector("_Pigment",new Vector4(c.r,c.g,c.b,index==0?0f:1f));
        }

        // Original wheel and the moving parts of the single blade
        // share a single vertex buffer with the bodywork.
        internal static float Wiper(Material material,float steerDegrees,float intensity,float clock)
        {
            float phase=intensity>0?Mathf.Repeat(clock*(intensity>.54f?.705f:.359f),1f):0;
            float sweep=.771f*(1f-Mathf.Cos(Mathf.Min(1f,phase/.87f)*6.2831853f));
            float rim=(12.54f-10.77f*steerDegrees)*Mathf.Deg2Rad;
            material.SetVector(Motion,new Vector4(Mathf.Cos(rim),Mathf.Sin(rim),Mathf.Cos(sweep),Mathf.Sin(sweep)));
            return phase;
        }
        public float SetCabin(bool inside,float steerDegrees,float speed,int gear,float rpm,float rain,float clock,float water)
        {
            glass.SetFloat(DriverGlass,inside?1f:0f);
            // Map each tachometer's final light to its own rev limiter.
            float cluster=Vehicle==VehicleSpec.Aster?rpm:rpm*7700f/(Vehicle.Redline+280);
            paint.SetVector(Instruments,new Vector4(speed,gear,cluster,inside?1f:0f));
            float phase=Wiper(paint,steerDegrees,rain,clock);
            glass.SetVector("_Blade",new Vector4(phase,water,clock,speed));
            return phase;
        }
        public void SetWetness(float amount)
        {
            wetness = Mathf.Clamp01(amount);
            if (!ready) return;
            paint.SetFloat(WetProperty, wetness);
            glass.SetFloat(WetProperty, wetness);
        }

        public void Pose(float speedMps, float steerDegrees, float brake01, float dt)
        {
            if (!ready) return;
            angle = Mathf.Repeat(angle + speedMps * Mathf.Max(0f, dt) * Mathf.Rad2Deg / WheelRadius, 360f);
            spin = Quaternion.AngleAxis(angle, Vector3.right);
            steer = Quaternion.AngleAxis(Mathf.Clamp(steerDegrees, -42f, 42f), Vector3.up);
            ApplyWheelPose(Vector3.up);
            float brake = Mathf.Clamp01(brake01);
            paint.SetFloat(BrakeProperty, brake);
            tails[0].intensity = tails[1].intensity = .38f + 2.25f * brake;
        }

        /// <summary>
        /// Optional, after Pose and setting transform.rotation. Keeps tyre contact
        /// patches on the banked pavement during suspension pitch and roll.
        /// </summary>
        public void SetRoadNormal(Vector3 worldUp)
        {
            if (!ready) return;
            var normal = transform.InverseTransformDirection(worldUp).normalized;
            ApplyWheelPose(normal.y > .65f ? normal : Vector3.up);
        }

        void ApplyWheelPose(Vector3 normal)
            => PoseWheels(rollers, calipers, hubs, normal, steer, spin);

        internal static void PoseWheels(Transform[] rollers, Transform[] calipers,
                                       Vector3[] hubs, Vector3 normal, Quaternion steer, Quaternion spin)
        {
            var upright = Quaternion.FromToRotation(Vector3.up, normal);
            for (int i = 0; i < hubs.Length; i++)
            {
                Vector3 center = hubs[i];
                center.y += Mathf.Clamp((WheelRadius - Vector3.Dot(normal, center)) / normal.y, -.055f, .055f);
                rollers[i].localPosition = calipers[i].localPosition = center;
                Quaternion hub = i < 2 ? upright * steer : upright;
                rollers[i].localRotation = hub * spin;
                calipers[i].localRotation = hub;
            }
        }

        void OnDestroy() => Release();

        void Release()
        {
            ReleasePanels();
            ready = false;
            // Only dispose of objects that this component instantiated.
            if (model) Destroy(model);
            if (paint) Destroy(paint);
            if (glass) Destroy(glass);
            foreach (var mesh in ownedMeshes)
                if (mesh) Destroy(mesh);
        }
    }
}
