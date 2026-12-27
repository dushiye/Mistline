// Aster GT-12. Uses the same attributed coachwork as the GT-07 in Art/Car/README.md.
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using PackedVertex = Mistline.CarVisual.PackedVertex;

namespace Mistline
{
    [DisallowMultipleComponent]
    public sealed class RivalVisual : MonoBehaviour
    {
        static readonly int Brake = Shader.PropertyToID("_Brake");
        static readonly int Wet = Shader.PropertyToID("_Wetness");
        // AGT1 stores the shell and windows, then four wheel / fixed-caliper pairs.
        static readonly string[] Parts = {
            "Body", "Glass", "FL", "FL_Caliper", "FR", "FR_Caliper",
            "RL", "RL_Caliper", "RR", "RR_Caliper"
        };
        readonly Mesh[] full = new Mesh[10];
        readonly Mesh[] distant = new Mesh[10];
        readonly MeshFilter[] filters = new MeshFilter[10];
        readonly MeshRenderer[] renderers = new MeshRenderer[10];
        readonly Transform[] wheels = new Transform[4];
        readonly Transform[] calipers = new Transform[4];
        readonly Vector3[] hubs = new Vector3[4];
        GameObject model;
        Material paint, glass;
        bool reduced, ownsDistant;
        float detailRange=32f;
        float angle, lastRain = -1f, lastBrake = -1f;

        public void Build(CarVisual hero,RivalVisual library=null)
        {
            if (model) return;
            if (!hero) throw new ArgumentNullException(nameof(hero));
            hero.Build();
            try
            {
                model = new GameObject("Aster GT-12 • glacier") { layer = gameObject.layer };
                model.transform.SetParent(transform, false);
                model.SetActive(false);
                paint = new Material(Resources.Load<Shader>("Car/CarSurface")) { name = "12 • midnight and silver" };
                paint.EnableKeyword("ASTER_RIVAL");
                glass = new Material(Resources.Load<Shader>("Car/CarGlass")) { name = "12 • glazing" };
                for (int i = 0; i < hubs.Length; ++i) hubs[i] = hero.RestHub(i);
                for (int i = 0; i < Parts.Length; ++i)
                {
                    var piece = new GameObject(Parts[i]) { layer = gameObject.layer };
                    piece.transform.SetParent(model.transform, false);
                    if (i >= 2)
                    {
                        int wheel = (i - 2) / 2;
                        piece.transform.localPosition = hubs[wheel];
                        if ((i & 1) == 0) wheels[wheel] = piece.transform;
                        else calipers[wheel] = piece.transform;
                    }
                    filters[i] = piece.AddComponent<MeshFilter>();
                    filters[i].sharedMesh = full[i] = hero.SharedPart(i);
                    var r = renderers[i] = piece.AddComponent<MeshRenderer>();
                    r.sharedMaterial = i == 1 ? glass : paint;
                    r.reflectionProbeUsage = ReflectionProbeUsage.Simple;
                    r.probeAnchor = transform;
                    r.shadowCastingMode = i == 1 ? ShadowCastingMode.Off : ShadowCastingMode.TwoSided;
                    r.receiveShadows = i != 1;
                }
                if(library)Array.Copy(library.distant,distant,distant.Length);
                else {ownsDistant=true;BuildDistantMeshes();}
            }
            catch
            {
                Release();
                throw;
            }
        }

        // Only runs when duel mode is first entered. GetData views the existing
        // AGT1 archive in place, so solo mode can still discard all CPU meshes.
        // Collapse close vertices within a material, keeping the thin LED strips
        // at their original resolution. Wheels remain separately articulated.
        void BuildDistantMeshes()
        {
            var archive = Resources.Load<TextAsset>("Car/Aster");
            var words = archive.GetData<int>();
            var floats = words.Reinterpret<float>();
            var cells = new Dictionary<ulong, int>(20000);
            int cursor = 2;
            for (int part = 0; part < Parts.Length; ++part)
            {
                int count = words[cursor + 7], faces = words[cursor + 8];
                int start = cursor + 9;
                int indices = start + count * 8;
                cursor = indices + faces * 3;
                if (part >= 2 && (part & 1) != 0) continue;
                cells.Clear();
                var lookup = new int[count];
                var vertices = new List<PackedVertex>(Math.Min(count, 18000));
                var weights = new List<int>(vertices.Capacity);
                float frequency = part == 0 ? 16f : 21f;
                for (int k = 0, j = start; k < count; ++k, j += 8)
                {
                    Vector3 pos = new Vector3(floats[j], floats[j + 1], floats[j + 2]);
                    Vector3 normal = new Vector3(floats[j + 3], floats[j + 4], floats[j + 5]);
                    uint color = unchecked((uint)words[j + 6]);
                    uint cell = (color >> 24) >= 2 ? 0x80000000u | (uint)k :
                        (uint)(Mathf.RoundToInt(pos.x * frequency) + 128 |
                              (Mathf.RoundToInt(pos.y * frequency) + 128) << 8 |
                              (Mathf.RoundToInt(pos.z * frequency) + 128) << 16);
                    ulong key = ((ulong)color << 32) | cell;
                    if (!cells.TryGetValue(key, out int target))
                    {
                        cells.Add(key, target = vertices.Count);
                        vertices.Add(new PackedVertex { position = pos, normal = normal, color = color,
                                                       finish = unchecked((uint)words[j + 7]) });
                        weights.Add(1);
                    }
                    else
                    {
                        var v = vertices[target];
                        v.position += pos;
                        v.normal += normal;
                        vertices[target] = v;
                        weights[target]++;
                    }
                    lookup[k] = target;
                }
                for (int k = 0; k < vertices.Count; ++k)
                {
                    var v = vertices[k];
                    v.position /= weights[k];
                    v.normal = v.normal.sqrMagnitude > .00001f ? v.normal.normalized : Vector3.up;
                    vertices[k] = v;
                }
                var triangles = new List<int>(vertices.Count * 6);
                for (int j = indices; j < cursor; j += 3)
                {
                    int a = lookup[words[j]], b = lookup[words[j + 1]], c = lookup[words[j + 2]];
                    if (a == b || b == c || a == c) continue;
                    triangles.Add(a);
                    triangles.Add(b);
                    triangles.Add(c);
                }
                var mesh = distant[part] = new Mesh { name = "Aster • distance • " + Parts[part] };
                if (vertices.Count > 65535) mesh.indexFormat = IndexFormat.UInt32;
                mesh.SetVertexBufferParams(vertices.Count, CarVisual.Layout);
                mesh.SetVertexBufferData(vertices, 0, 0, vertices.Count);
                mesh.SetIndices(triangles, MeshTopology.Triangles, 0, true);
                mesh.bounds = full[part].bounds;
                var sub=mesh.GetSubMesh(0);sub.bounds=mesh.bounds;
                mesh.SetSubMesh(0,sub,MeshUpdateFlags.DontRecalculateBounds);
                mesh.UploadMeshData(true);
            }
        }

        static readonly int[] segments={63,6,91,79,102,109,125,7,127,111};
        internal void Team(int number,Color pigment,Color stripe,bool darkDigits)
        {
            model.name="Aster GT-"+number;
            paint.name=number+" • race enamel";
            glass.name=number+" • glazing";
            Color c=pigment.linear,s=stripe.linear;
            paint.SetVector("_Pigment",new Vector4(c.r,c.g,c.b,1));
            paint.SetVector("_TeamStripe",new Vector4(s.r,s.g,s.b,1));
            paint.SetVector("_RaceDigits",new Vector4(segments[number/10],segments[number%10],darkDigits?1:0,1));
        }
        internal void SetDetailRange(float metres){detailRange=metres;}
        internal bool Visible=>model&&model.activeSelf;
        internal void Sweep(float angle,float rain,float time)
        {
            if(!reduced)CarVisual.Wiper(paint,angle,rain,time+.642f);
        }
        void Detail(bool low)
        {
            if (low == reduced) return;
            reduced = low;
            for (int i = 0; i < filters.Length; ++i)
            {
                if (!distant[i]) renderers[i].enabled = !low;
                else filters[i].sharedMesh = low ? distant[i] : full[i];
                renderers[i].shadowCastingMode = low || i == 1 ? ShadowCastingMode.Off : ShadowCastingMode.TwoSided;
            }
        }

        public void Pose(float speedMps, float steerDegrees, float brake01, float dt,
                         float wetness, Vector3 roadUp, float cameraDistance)
        {
            if (!model) return;
            angle = Mathf.Repeat(angle + speedMps * Mathf.Max(dt, 0f) * Mathf.Rad2Deg / CarVisual.WheelRadius, 360f);
            // Hysteresis keeps distant bends from repeatedly toggling renderers.
            if (cameraDistance >= (model.activeSelf ? 145f : 137f))
            {
                Hide();
                return;
            }
            Detail(cameraDistance > detailRange*(reduced?.844f:1f));
            if (!model.activeSelf) model.SetActive(true);
            Vector3 normal = transform.InverseTransformDirection(roadUp).normalized;
            var steer = Quaternion.AngleAxis(Mathf.Clamp(steerDegrees, -42f, 42f), Vector3.up);
            var spin = Quaternion.AngleAxis(angle, Vector3.right);
            CarVisual.PoseWheels(wheels, calipers, hubs, normal.y > .65f ? normal : Vector3.up, steer, spin);

            float rain = Mathf.Clamp01(wetness);
            if (rain != lastRain)
            {
                paint.SetFloat(Wet, rain);
                glass.SetFloat(Wet, rain);
                lastRain = rain;
            }
            float brake = Mathf.Clamp01(brake01);
            if (brake != lastBrake)
            {
                paint.SetFloat(Brake, brake);
                lastBrake = brake;
            }
        }

        public void Hide()
        {
            if (model && model.activeSelf) model.SetActive(false);
        }

        void OnDestroy() => Release();

        void Release()
        {
            if (model) Destroy(model);
            if (paint) Destroy(paint);
            if (glass) Destroy(glass);
            if(ownsDistant) foreach (var mesh in distant) if (mesh) Destroy(mesh);
            model = null;
        }
    }
}
