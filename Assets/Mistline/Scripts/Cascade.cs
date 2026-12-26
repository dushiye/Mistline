// Local water geometry is surveyed and baked against the exact cliff triangles in Tools/Cascade.
using System;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mistline
{
    [DefaultExecutionOrder(840)]
    public sealed class Cascade : MonoBehaviour
    {
        public const float Station = 2113f;
        const int Rock = 0, Film = 1, Spray = 4, Mist = 5;
        static readonly string[] Names =
        {
            "Moss ledges", "Wet stone", "Rock channels", "Falling water", "Impact spray", "Suspended mist", "Foam rings"
        };
        static readonly int EyeId = Shader.PropertyToID("_MLEye");
        readonly Material[] materials = new Material[Names.Length];
        readonly Mesh[] meshes = new Mesh[Names.Length];
        readonly MeshRenderer[] surfaces = new MeshRenderer[Names.Length];
        Texture2D turbulence;
        bool built;

        public void Build(Stage route, Mountain mountain)
        {
            if (route == null || mountain == null) throw new ArgumentNullException("The pass and mountain are required.");
            if (built) return;
            var station = route.At(Station);
            // +X follows the road. +Z points away from the road into the left cut.
            var inward = Vector3.Cross(station.forward, Vector3.up).normalized;
            transform.SetPositionAndRotation(station.Offset(-station.halfWidth), Quaternion.LookRotation(inward, Vector3.up));
            var field = Mountain.Asset<TextAsset>("Cascade/Foam");
            turbulence = new Texture2D(512, 512, TextureFormat.RGBA32, true, true)
            {
                name = "Water • eddies, strands, glints, bubbles",
                wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Trilinear, anisoLevel = 4
            };
            turbulence.SetPixelData(field.bytes, 0);
            turbulence.Apply(true, true);
            Resources.UnloadAsset(field);
            var shader = Mountain.Asset<Shader>("Cascade/Water");
            var source = Mountain.Asset<TextAsset>("Cascade/Rill");
            using (var stream = new MemoryStream(source.bytes, false))
            using (var reader = new BinaryReader(stream))
            {
                if (reader.ReadUInt32() != 0x31434c4d || reader.ReadInt32() != Names.Length)
                    throw new InvalidDataException("Unexpected cascade geometry version.");
                for (int k = 0; k < Names.Length; k++)
                {
                    if (reader.ReadInt32() != k) throw new InvalidDataException("Cascade layer order");
                    meshes[k] = Layer(reader, k);
                    materials[k] = Surface(shader, k);
                    bool particle = k == Spray || k == Mist;
                    var go = new GameObject(Names[k]) { layer = particle ? Mountain.FxLayer : Mountain.DetailLayer };
                    go.transform.SetParent(transform, false);
                    go.AddComponent<MeshFilter>().sharedMesh = meshes[k];
                    var surface = surfaces[k] = go.AddComponent<MeshRenderer>();
                    surface.sharedMaterial = materials[k];
                    surface.shadowCastingMode = k == Rock ? ShadowCastingMode.TwoSided : ShadowCastingMode.Off;
                    surface.receiveShadows = k == Rock;
                    surface.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    surface.lightProbeUsage = LightProbeUsage.Off;
                    surface.motionVectorGenerationMode = MotionVectorGenerationMode.Camera;
                }
                if (stream.Position != stream.Length) throw new InvalidDataException("Extra cascade geometry");
            }
            Resources.UnloadAsset(source);
            built = true;
        }

        Material Surface(Shader shader, int k)
        {
            if (k == Rock)
            {
                var moss = new Material(Shader.Find("Mistline/Forest"))
                {
                    name = Names[k], mainTexture = Mountain.Asset<Texture2D>("Forest/Moss")
                };
                moss.SetTexture("_Relief", Mountain.Asset<Texture2D>("Forest/MossNormal"));
                moss.SetFloat("_Cutoff", 0f);
                moss.SetFloat("_Kind", 2f);
                moss.SetFloat("_StaticCover", 1f);
                moss.SetFloat("_WindScale", 0f);
                moss.SetVector("_LodRange", new Vector4(-2f, -1f, 155f, 195f));
                return moss;
            }
            // Resolve the wet film before water and mist regardless of the observer's heading.
            int order = k == 6 ? 4 : k >= Spray ? k + 1 : k;
            var material = new Material(shader) { name = Names[k], renderQueue = 2880 + 5 * order };
            material.SetTexture("_Fluid", turbulence);
            material.SetFloat("_Mode", k);
            material.SetFloat("_Bias", k == Film ? -1.1f : 0f);
            return material;
        }

        static Vector3 V3(BinaryReader b) => new Vector3(b.ReadSingle(), b.ReadSingle(), b.ReadSingle());
        static Vector2 V2(BinaryReader b) => new Vector2(b.ReadSingle(), b.ReadSingle());

        static Mesh Layer(BinaryReader b, int k)
        {
            int nv = b.ReadInt32(), ni = b.ReadInt32();
            if (nv < 3 || nv > 250000 || ni < 3 || ni > 750000 || ni % 3 != 0)
                throw new InvalidDataException("Invalid cascade layer " + k);
            var points = new Vector3[nv];
            var direction = new Vector3[nv];
            var uv = new Vector2[nv];
            var phase = new Vector2[nv];
            var profile = new Vector2[nv];
            var tint = new Color[nv];
            for (int i = 0; i < nv; i++)
            {
                points[i] = V3(b);
                direction[i] = V3(b);
                uv[i] = V2(b);
                phase[i] = V2(b);
                profile[i] = V2(b);
                tint[i] = new Color(b.ReadSingle(), b.ReadSingle(), b.ReadSingle(), b.ReadSingle());
            }
            var indices = new int[ni];
            Buffer.BlockCopy(b.ReadBytes(ni * 4), 0, indices, 0, ni * 4);
            var mesh = new Mesh
            {
                name = Names[k], indexFormat = nv > 65535 ? IndexFormat.UInt32 : IndexFormat.UInt16,
                vertices = points, normals = direction, uv = uv, uv2 = phase, uv3 = profile, colors = tint,
                triangles = indices
            };
            if (k == Rock) mesh.RecalculateTangents();
            var bounds = mesh.bounds;
            // The particle stream stores only its emitters. Allow full ballistic travel.
            bounds.Expand(k == Spray || k == Mist ? 12f : .58f);
            mesh.bounds = bounds;
            mesh.UploadMeshData(true);
            return mesh;
        }

        void LateUpdate()
        {
            if (!built) return;
            var eye = Shader.GetGlobalVector(EyeId);
            float distance = (new Vector3(eye.x, eye.y, eye.z) - transform.position).sqrMagnitude;
            for (int k = 0; k < surfaces.Length; k++)
            {
                float radius = k == Spray ? 96f : k == Mist ? 140f : 213f;
                bool show = distance < radius * radius;
                if (surfaces[k].enabled != show) surfaces[k].enabled = show;
            }
        }

        void OnDestroy()
        {
            for (int i = 0; i < meshes.Length; i++)
            {
                if (meshes[i]) Destroy(meshes[i]);
                if (materials[i]) Destroy(materials[i]);
            }
            if (turbulence) Destroy(turbulence);
        }
    }
}
