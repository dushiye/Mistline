// Geometry and spatial cells are baked in Tools/Forest against the survey's actual render triangles.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

namespace Mistline
{
    [DefaultExecutionOrder(820)]
    public sealed class Forest : MonoBehaviour
    {
        const int Species = 10;
        const int TreeSpecies = 4;
        const int CaptureLayer = 17; // MistLens includes this layer only in the mirror and paint probe.
        const int LodCount = 3;
        const int FineStart = Species * LodCount;
        const int FineSpecies = 3;
        const int BatchSize = 384;
        const float CellSize = 32f;
        const float Overlap = 0.065f;
        const float FineMinScale = .48f;

        // The saved stream contains one entry per plant. A camera only traverses nearby visible cells.
        struct Plant
        {
            public Matrix4x4 matrix;
            public float importance;
            public float distanceFactor;
            public float centreY, halfHeight, radius;
            public byte species;
            public bool fineEligible;
        }

        struct Cell
        {
            public Bounds bounds;
            public int first, treeEnd, end;
        }

        // Bounds span all LODs of one species. Rotation about world Y does not
        // change the horizontal radius. Include the actual tips and lower roots.
        struct Envelope
        {
            public float bottom, top, radius;
        }

        // Support of a vertical cylinder along the camera's four side planes.
        // For off-screen shadow casters test the sweep towards the ground, too.
        struct Edge
        {
            float nx, ny, nz, offset, horizontal, vertical, sweep;

            public void Set(Plane p, Vector3 ray)
            {
                var n = p.normal;
                nx = n.x;
                ny = n.y;
                nz = n.z;
                horizontal = Mathf.Sqrt(nx * nx + nz * nz);
                vertical = Mathf.Abs(ny);
                offset = p.distance + .24f;
                sweep = Mathf.Max(0f, Vector3.Dot(n, ray));
            }

            public bool Outside(float x, float y, float z, float radius, float height, float reach)
            {
                return nx * x + ny * y + nz * z + offset + horizontal * radius +
                       vertical * height + reach * sweep < 0f;
            }
        }

        sealed class Batch
        {
            public Mesh mesh;
            public Material material;
            public RenderParams draw;
            public readonly Matrix4x4[] transforms = new Matrix4x4[BatchSize];
            public int count;

            public void Add(ref Matrix4x4 matrix)
            {
                transforms[count++] = matrix;
                if (count == BatchSize) Flush();
            }

            public void Flush()
            {
                if (count == 0) return;
                Graphics.RenderMeshInstanced(draw, mesh, 0, transforms, count);
                count = 0;
            }
        }

        struct Distances
        {
            public float fineEnd, nearStart, nearEnd, midStart, midEnd, farStart, last, shadowEnd, lastStart;
        }

        static readonly string[] TextureNames = { "Crown", "Understory", "Moss", "Range", "Understory" };
        static readonly float[] AlphaCutoffs = { .34f, .34f, 0f, .33f, .31f };
        static readonly int EyeId = Shader.PropertyToID("_MistlineForestEye");
        static readonly int RangeId = Shader.PropertyToID("_LodRange");
        static readonly int WindId = Shader.PropertyToID("_WindScale");
        static readonly int FineScaleId = Shader.PropertyToID("_FineMinScale");
        static readonly int DriverId = Shader.PropertyToID("_MLDriver");
        static readonly int UpId = Shader.PropertyToID("_MLUp");

        Transform observer;
        Camera view, mirror;
        MistLens lens;
        Plant[] plants;
        Cell[] cells;
        readonly Batch[] batches = new Batch[FineStart + FineSpecies];
        readonly Batch[] casters = new Batch[TreeSpecies];
        readonly Batch[] captures = new Batch[Species * 2];
        readonly Batch[] horizon = new Batch[TreeSpecies];
        readonly Envelope[] envelopes = new Envelope[Species];
        readonly Plane[] frustum = new Plane[6];
        readonly Plane[] reflectionFrustum = new Plane[7];
        readonly Edge[] edges = new Edge[4];
        readonly Distances[] distances = new Distances[Species];
        readonly Distances[] captureRanges = new Distances[Species];
        float density, sight, floorSight;
        float captureSight, captureFloor;
        float canopyStretch = 1f;
        Mesh[] litter;
        RenderParams litterDraw;
        Material litterMaterial;
        float litterRange;
        int quality = 1;

        public int VisibleInstances { get; private set; }
        public int PlacedInstances => plants == null ? 0 : plants.Length;

        // The stage and mountain identify the same world bake as the forest resources.
        public void Build(Stage stage, Mountain mountain, Transform camera)
        {
            if (stage == null || mountain == null || camera == null)
                throw new ArgumentNullException("A route, mountain and active view are required to build the forest.");
            if (!SystemInfo.supportsInstancing)
                throw new NotSupportedException("Mistline's forest requires GPU instancing.");
            Release();
            observer = camera;
            view = camera.GetComponent<Camera>();
            LoadSpecies();
            LoadSecondary();
            LoadCells();
            LoadLitter();
            SetQuality(quality);
        }

        public void SetQuality(int level)
        {
            quality = Mathf.Clamp(level, 0, 2);
            canopyStretch = 1f;
            density = quality == 0 ? .67f : quality == 1 ? .91f : 1f;
            float geometryScale = quality == 0 ? .65f : quality == 1 ? 1f : 1.44f;
            Configure(0, 25, 67, 482, geometryScale);
            Configure(1, 25, 67, 482, geometryScale);
            Configure(2, 27, 72, 482, geometryScale);
            Configure(3, 24, 61, 482, geometryScale);
            Configure(4, 14, 28, 81, geometryScale);
            Configure(5, 10, 23, 54, geometryScale);
            Configure(6,  8, 16, 46, geometryScale);
            for (int i = 7; i < Species; i++) Configure(i, 16, 43, 102, geometryScale);
            litterRange = 58f * geometryScale;
            if (litterMaterial != null)
                litterMaterial.SetVector(RangeId, new Vector4(-2f, -1f, litterRange * .72f, litterRange));
            sight = distances[0].last;
            floorSight = distances[7].last;
            float captureScale = quality == 0 ? .58f : quality == 1 ? .83f : 1f;
            for (int i = 0; i < Species; i++)
            {
                bool tree = i < TreeSpecies;
                float change = (tree ? 43f : i == 4 ? 10f : i < 7 ? 6f : 14f) * captureScale;
                float last = (tree ? 295f : i == 4 ? 55f : i < 7 ? 24f : 72f) * captureScale;
                ConfigureCapture(i, change, last);
            }
            captureSight = captureRanges[0].last;
            captureFloor = quality == 0 ? 0f : captureRanges[7].last;
        }

        void ConfigureCapture(int id, float change, float last)
        {
            float start = change * .90f, end = change * 1.10f;
            captureRanges[id] = new Distances
            {
                midEnd = Square(end), farStart = Square(start), lastStart = Square(last * .83f), last = Square(last)
            };
            if (captures[id] == null) return;
            captures[id].material.SetVector(RangeId, new Vector4(-2f, -1f, start, end));
            captures[id + Species].material.SetVector(RangeId, new Vector4(start, end, last * .83f, last));
            if (id >= TreeSpecies) return;
            float limit = Mathf.Sqrt(distances[id].last);
            horizon[id].material.SetVector(RangeId, new Vector4(last * .83f, last, limit * .86f, limit));
        }

        void Configure(int id, float a, float b, float c, float scale)
        {
            a *= scale;
            b *= scale;
            c *= scale;
            bool fine = quality == 2 && id < FineSpecies;
            const float fineBoundary = 24f;
            var d = new Distances
            {
                fineEnd = fine ? Square(fineBoundary * (1f + Overlap)) : 0f,
                nearStart = fine ? Square(fineBoundary * (1f - Overlap)) : 0f,
                nearEnd = Square(a * (1f + Overlap)),
                midStart = Square(a * (1f - Overlap)),
                midEnd = Square(b * (1f + Overlap)),
                farStart = Square(b * (1f - Overlap)),
                last = Square(c)
            };
            d.shadowEnd = d.midEnd;
            distances[id] = d;
            if (fine && batches[FineStart + id] != null)
            {
                var hero = batches[FineStart + id];
                hero.material.SetVector(RangeId, new Vector4(-2f, -1f, fineBoundary * (1f - Overlap),
                                                             fineBoundary * (1f + Overlap)));
                hero.material.SetFloat(WindId, .085f);
                hero.draw.shadowCastingMode = ShadowCastingMode.Off;
                hero.draw.receiveShadows = true;
            }
            if (id < TreeSpecies && casters[id] != null)
            {
                // One continuous trunk and crown casts through both near-detail
                // transitions. Reuse the original middle LOD's outer fade.
                casters[id].material.SetVector(RangeId, new Vector4(-2f, -1f, b * (1 - Overlap), b * (1 + Overlap)));
            }
            for (int lod = 0; lod < LodCount; lod++)
            {
                var batch = batches[id + lod * Species];
                if (batch == null) continue;
                float incoming = lod == 0 ? -2f : (lod == 1 ? a : b);
                float outgoing = lod == 0 ? a : (lod == 1 ? b : c);
                var fade = new Vector4(lod == 0 ? -2f : incoming * (1 - Overlap),
                                       lod == 0 ? -1f : incoming * (1 + Overlap),
                                       outgoing * (lod == 2 ? .86f : 1 - Overlap),
                                       outgoing * (lod == 2 ? 1f : 1 + Overlap));
                if (fine && lod == 0)
                {
                    fade.x = fineBoundary * (1f - Overlap);
                    fade.y = fineBoundary * (1f + Overlap);
                }
                batch.material.SetVector(RangeId, fade);
                batch.material.SetFloat(FineScaleId, fine && lod == 0 ? FineMinScale : 0f);
                batch.material.SetFloat(WindId, id < 4 ? .085f : id < 7 ? .038f : 0f);
                bool shadow = id >= TreeSpecies && lod < 2 && (id == 4 && quality > 0 ||
                                         id > 6 && quality > 0 || quality == 2 && lod == 0);
                batch.draw.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
                batch.draw.receiveShadows = lod < 2;
            }
        }

        static float Square(float a) => a * a;

        // The crossed far silhouettes have almost no footprint from directly
        // above. Keep the 3D crowns farther into steep, elevated photographs.
        // Only this crossover moves: wind, shadows and final fog fade stay put.
        void FitCanopies(float height, float down)
        {
            float stretch = 1f;
            if (quality == 2 && height > 42f && down > .48f)
            {
                float high = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(42f, 95f, height));
                float steep = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(.48f, .85f, down));
                stretch += .42f * high * steep;
            }
            if (Mathf.Approximately(stretch, canopyStretch)) return;
            canopyStretch = stretch;
            for (int i = 0; i < TreeSpecies; i++)
            {
                ref var d = ref distances[i];
                float end = Mathf.Sqrt(d.shadowEnd) * stretch;
                float start = end * ((1f - Overlap) / (1f + Overlap));
                float last = Mathf.Sqrt(d.last);
                d.midEnd = Square(end);
                d.farStart = Square(start);
                batches[i + Species].material.SetVector(RangeId,
                    new Vector4(Mathf.Sqrt(d.midStart), Mathf.Sqrt(d.nearEnd), start, end));
                batches[i + 2 * Species].material.SetVector(RangeId,
                    new Vector4(start, end, last * .86f, last));
            }
        }

        static T ReadAsset<T>(string name) where T : UnityEngine.Object
        {
            T result = Resources.Load<T>("Forest/" + name);
            if (result == null) throw new InvalidDataException("Missing Resources/Forest/" + name);
            return result;
        }

        static Vector3 ReadVector(BinaryReader reader)
        {
            // Blender's Z is up. Exchange Y and Z and reverse the triangle order below.
            float x = reader.ReadSingle(), z = reader.ReadSingle(), y = reader.ReadSingle();
            return new Vector3(x, y, z);
        }

        Mesh ReadMesh(BinaryReader reader, int count, int indexCount, string label, bool tangents, int species = -1)
        {
            if (count <= 0 || count > 65535 || indexCount <= 0 || indexCount > 500000 || indexCount % 3 != 0)
                throw new InvalidDataException("Invalid geometry in " + label);
            var xyz = new Vector3[count];
            var normals = new Vector3[count];
            var uv = new Vector2[count];
            var colors = new Color32[count];
            float maxRadiusSq = 0f;
            for (int j = 0; j < count; j++)
            {
                xyz[j] = ReadVector(reader);
                if (species >= 0)
                    maxRadiusSq = Mathf.Max(maxRadiusSq, Square(xyz[j].x) + Square(xyz[j].z));
                normals[j] = ReadVector(reader);
                uv[j] = new Vector2(reader.ReadSingle(), reader.ReadSingle());
                colors[j] = new Color32(reader.ReadByte(), reader.ReadByte(), reader.ReadByte(), reader.ReadByte());
            }
            var triangles = new int[indexCount];
            for (int j = 0; j < indexCount; j += 3)
            {
                triangles[j] = reader.ReadUInt16();
                triangles[j + 2] = reader.ReadUInt16();
                triangles[j + 1] = reader.ReadUInt16();
            }
            var mesh = new Mesh
            {
                name = label, vertices = xyz, normals = normals, uv = uv, colors32 = colors, triangles = triangles
            };
            if (tangents) mesh.RecalculateTangents();
            Bounds bounds = mesh.bounds;
            if (species >= 0)
            {
                ref var e = ref envelopes[species];
                e.radius = Mathf.Max(e.radius, Mathf.Sqrt(maxRadiusSq));
                e.bottom = Mathf.Min(e.bottom, bounds.min.y);
                e.top = Mathf.Max(e.top, bounds.max.y);
            }
            bounds.Expand(.38f);
            mesh.bounds = bounds;
            mesh.UploadMeshData(true);
            return mesh;
        }

        void LoadLitter()
        {
            // These patches are fitted to the actual shoulder triangles in Blender world space.
            litterMaterial = new Material(batches[0].material.shader)
            {
                name = "Rain / wet leaves and twigs",
                mainTexture = ReadAsset<Texture2D>("Litter")
            };
            litterMaterial.SetFloat("_Kind", 1f);
            litterMaterial.SetFloat("_Cutoff", .34f);
            litterMaterial.SetFloat("_StaticCover", 1f);
            litterMaterial.SetFloat(WindId, 0f);
            litterDraw = new RenderParams(litterMaterial)
            {
                camera = view,
                layer = gameObject.layer, shadowCastingMode = ShadowCastingMode.Off,
                receiveShadows = true, lightProbeUsage = LightProbeUsage.Off,
                reflectionProbeUsage = ReflectionProbeUsage.Off
            };
            using (var stream = new MemoryStream(ReadAsset<TextAsset>("FloorPatches").bytes, false))
            using (var reader = new BinaryReader(stream))
            {
                uint magic = reader.ReadUInt32();
                int count = reader.ReadInt32();
                if (magic != 0x314c4c4d || count < 1 || count > 4096)
                    throw new InvalidDataException("Unexpected forest ground cover version.");
                litter = new Mesh[count];
                for (int i = 0; i < count; i++)
                {
                    int vertices = reader.ReadInt32(), indices = reader.ReadInt32();
                    // The sphere in the header is used by Blender. Unity computes tighter AABBs.
                    stream.Seek(5 * sizeof(float), SeekOrigin.Current);
                    litter[i] = ReadMesh(reader, vertices, indices, "Wet debris " + i, false);
                }
                if (stream.Position != stream.Length)
                    throw new InvalidDataException("Unexpected data after forest ground cover.");
            }
        }

        void LoadSpecies()
        {
            var shader = Shader.Find("Mistline/Forest");
            if (shader == null) throw new InvalidOperationException("Missing Mistline/Forest shader in build.");
            var archive = ReadAsset<TextAsset>("Species");
            using (var stream = new MemoryStream(archive.bytes, false))
            using (var reader = new BinaryReader(stream))
            {
                if (reader.ReadUInt32() != 0x32464c4d || reader.ReadInt32() != batches.Length)
                    throw new InvalidDataException("Unexpected Mistline forest archive version.");
                for (int i = 0; i < batches.Length; i++)
                {
                    int index = reader.ReadInt32(), kind = reader.ReadInt32();
                    int vertices = reader.ReadInt32(), indices = reader.ReadInt32();
                    if (i != index || kind < 0 || kind >= TextureNames.Length)
                        throw new InvalidDataException("Invalid forest mesh " + i);
                    var batch = batches[index] = new Batch();
                    batch.mesh = ReadMesh(reader, vertices, indices, "Woodland " + index, kind == 0 || kind == 2, index % Species);
                    string atlas = index >= FineStart ? "Needles" : TextureNames[kind];
                    var material = batch.material = new Material(shader)
                    {
                        name = "Rain / " + atlas + " / " + index,
                        enableInstancing = true,
                        mainTexture = ReadAsset<Texture2D>(atlas)
                    };
                    material.SetFloat("_Kind", kind);
                    material.SetFloat("_Cutoff", AlphaCutoffs[kind]);
                    if (kind == 0 || kind == 2)
                        material.SetTexture("_Relief", ReadAsset<Texture2D>(kind == 0 ? "BarkNormal" : "MossNormal"));
                    batch.draw = new RenderParams(material)
                    {
                        camera = view,
                        layer = gameObject.layer,
                        lightProbeUsage = LightProbeUsage.Off,
                        reflectionProbeUsage = ReflectionProbeUsage.Off,
                        motionVectorMode = MotionVectorGenerationMode.Camera
                    };
                }
                if (stream.Position != stream.Length) throw new InvalidDataException("Unexpected data after forest meshes.");
            }
        }

        void LoadSecondary()
        {
            // Clone only the material state. All cameras use the same baked meshes,
            // atlases, wind and instance tints. No extra geometry is uploaded.
            for (int i = 0; i < captures.Length; i++)
            {
                var src = batches[Species + i];
                int id = i % Species;
                var copy = captures[i] = new Batch
                {
                    mesh = src.mesh,
                    material = new Material(src.material) { name = "Forest / reflection " + i, enableInstancing = true },
                    draw = src.draw
                };
                copy.material.SetFloat("_CarCentred", 1f);
                copy.material.SetFloat(WindId, id < TreeSpecies ? .085f : id < 7 ? .038f : 0f);
                copy.draw.material = copy.material;
                copy.draw.camera = null;
                copy.draw.layer = CaptureLayer;
                copy.draw.shadowCastingMode = ShadowCastingMode.Off;
                copy.draw.receiveShadows = false;
                if (i >= Species && id < TreeSpecies)
                {
                    var ridge = horizon[id] = new Batch
                    {
                        mesh = copy.mesh,
                        material = new Material(copy.material) { name = "Forest / reflected ridge " + id, enableInstancing = true },
                        draw = copy.draw
                    };
                    ridge.draw.material = ridge.material;
                }
                if (i >= TreeSpecies) continue;
                var caster = casters[i] = new Batch
                {
                    mesh = src.mesh,
                    material = new Material(src.material) { name = "Forest / shadow " + i, enableInstancing = true },
                    draw = src.draw
                };
                caster.material.SetFloat(WindId, .085f);
                caster.draw.material = caster.material;
                caster.draw.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                caster.draw.receiveShadows = false;
            }
        }

        void LoadCells()
        {
            var raw = ReadAsset<TextAsset>("Scatter").bytes;
            if (raw.Length == 0 || raw.Length % 32 != 0)
                throw new InvalidDataException("Invalid woodland cell stream.");
            var data = new float[raw.Length / 4];
            Buffer.BlockCopy(raw, 0, data, 0, raw.Length);
            plants = new Plant[raw.Length / 32];
            var table = new List<Cell>(3200);
            int start = 0, treeEnd = 0, prevX = 0, prevZ = 0;
            float minY = 0f, maxY = 0f;
            for (int i = 0; i <= plants.Length; i++)
            {
                int t = i * 8;
                bool last = i == plants.Length;
                float x = last ? 0f : data[t + 1], z = last ? 0f : data[t + 3];
                int cx = Mathf.FloorToInt(x / CellSize), cz = Mathf.FloorToInt(z / CellSize);
                if (i == 0 || last || cx != prevX || cz != prevZ)
                {
                    if (i != 0)
                    {
                        var bounds = new Bounds();
                        bounds.SetMinMax(new Vector3(prevX * CellSize - 7f, minY - 2f, prevZ * CellSize - 7f),
                                         new Vector3((prevX + 1) * CellSize + 7f, maxY + 2f, (prevZ + 1) * CellSize + 7f));
                        table.Add(new Cell { first = start, treeEnd = treeEnd, end = i, bounds = bounds });
                    }
                    if (last) break;
                    prevX = cx;
                    prevZ = cz;
                    start = treeEnd = i;
                    minY = maxY = data[t + 2];
                }
                int id = (int)data[t];
                if (id < 0 || id >= Species) throw new InvalidDataException("Unknown woodland species " + id);
                if (id < 4) treeEnd = i + 1;
                float y = data[t + 2], scale = data[t + 4], sy = scale * data[t + 6];
                float rad = data[t + 5] * Mathf.Deg2Rad;
                float sine = Mathf.Sin(rad) * scale, cosine = Mathf.Cos(rad) * scale;
                var matrix = new Matrix4x4();
                matrix.m00 = matrix.m22 = cosine;
                matrix.m02 = sine;
                matrix.m20 = -sine;
                matrix.m11 = sy;
                matrix.m03 = x;
                matrix.m13 = y;
                matrix.m23 = z;
                matrix.m33 = 1f;
                float visibleScale = id >= 7 ? Mathf.Min(1f, .24f + scale * .94f) :
                                      id < 4 ? Mathf.Min(1f, .28f + 1.2f * scale) : 1f;
                ref var size = ref envelopes[id];
                plants[i] = new Plant
                {
                    matrix = matrix, species = (byte)id, importance = data[t + 7],
                    fineEligible = id < FineSpecies && scale > FineMinScale,
                    radius = size.radius * scale + .13f,
                    halfHeight = (size.top - size.bottom) * (.5f * sy) + .02f,
                    centreY = y + (size.top + size.bottom) * (.5f * sy),
                    distanceFactor = 1f / Square(visibleScale)
                };
                minY = Mathf.Min(minY, y + size.bottom * sy);
                maxY = Mathf.Max(maxY, y + size.top * sy);
            }
            cells = table.ToArray();
        }

        bool Intersects(ref Plant p, float margin, float sweep)
        {
            float x = p.matrix.m03, y = p.centreY, z = p.matrix.m23;
            float r = p.radius + margin, h = p.halfHeight + margin;
            return !(edges[0].Outside(x, y, z, r, h, sweep) || edges[1].Outside(x, y, z, r, h, sweep) ||
                     edges[2].Outside(x, y, z, r, h, sweep) || edges[3].Outside(x, y, z, r, h, sweep));
        }

        // A wet patch close to the car can reflect a ridge several hundred
        // metres away. Cull just those extra far silhouettes against the main
        // frustum reflected in the local road plane, before the mirror renders.
        bool ReflectHorizon(Vector3 car)
        {
            if (quality == 0 || !view) return false;
            if (!lens) lens = view.GetComponent<MistLens>();
            if (!lens || !lens.MirrorEnabled) return false;
            if (!mirror)
            {
                mirror = lens.ForestMirror;
                if (!mirror) return false;
                for (int i = 0; i < horizon.Length; i++) horizon[i].draw.camera = mirror;
            }
            Vector3 up = Shader.GetGlobalVector(UpId);
            up.Normalize();
            float height = Vector3.Dot(up, car) - .007f;
            for (int i = 0; i < frustum.Length; i++)
            {
                var p = frustum[i];
                float scale = 2f * Vector3.Dot(p.normal, up);
                p.normal -= up * scale;
                p.distance += height * scale;
                reflectionFrustum[i] = p;
            }
            reflectionFrustum[6] = new Plane(up, -height);
            return true;
        }

        void LateUpdate() => Submit();
        internal void Submit()
        {
            if (observer == null || cells == null) return;
            Vector3 origin = observer.position;
            Vector3 car = Shader.GetGlobalVector(DriverId);
            FitCanopies(origin.y - car.y, -observer.forward.y);
            Shader.SetGlobalVector(EyeId, new Vector4(origin.x, origin.y, origin.z, 1f));
            bool clip = view != null;
            if (clip)
            {
                GeometryUtility.CalculateFrustumPlanes(view, frustum);
                var sun = RenderSettings.sun;
                var ray = sun ? sun.transform.forward : Vector3.down;
                for (int i = 0; i < edges.Length; i++) edges[i].Set(frustum[i], ray);
            }
            bool wet = ReflectHorizon(car);
            int visible = 0;
            for (int c = 0; c < cells.Length; c++)
            {
                ref Cell cell = ref cells[c];
                float d2 = cell.bounds.SqrDistance(origin);
                float car2 = cell.bounds.SqrDistance(car);
                // The mirror and probe see a car-centred neighbourhood, including
                // the trees behind us during a switchback or a photo-mode orbit.
                bool capture = car2 <= captureSight;
                bool ridge = wet && car2 <= sight && cell.treeEnd > cell.first &&
                             GeometryUtility.TestPlanesAABB(reflectionFrustum, cell.bounds);
                bool shadow = d2 <= distances[2].shadowEnd;
                bool main = d2 <= sight && (!clip || d2 <= 900f || GeometryUtility.TestPlanesAABB(frustum, cell.bounds));
                if (!main && !capture && !shadow && !ridge) continue;
                bool mainFloor = main && d2 <= floorSight;
                bool captureGround = capture && captureFloor > 0f && car2 <= captureFloor;
                int stop = mainFloor || captureGround ? cell.end : cell.treeEnd;
                for (int i = cell.first; i < stop; i++)
                {
                    ref Plant p = ref plants[i];
                    if (p.importance > density) continue;
                    int k = p.species;
                    bool tree = k < TreeSpecies;
                    if (tree ? capture || ridge : captureGround)
                    {
                        float dx = p.matrix.m03 - car.x, dy = p.matrix.m13 - car.y, dz = p.matrix.m23 - car.z;
                        float range = (dx * dx + dy * dy + dz * dz) * p.distanceFactor;
                        ref Distances dc = ref captureRanges[k];
                        if (range <= dc.last)
                        {
                            if (range < dc.midEnd) captures[k].Add(ref p.matrix);
                            if (range >= dc.farStart) captures[k + Species].Add(ref p.matrix);
                        }
                        if (tree && ridge && range >= dc.lastStart && range <= distances[k].last)
                            horizon[k].Add(ref p.matrix);
                    }
                    if (tree ? !main && !shadow : !mainFloor) continue;
                    float x = p.matrix.m03 - origin.x, y = p.matrix.m13 - origin.y, z = p.matrix.m23 - origin.z;
                    float sqr = (x * x + y * y + z * z) * p.distanceFactor;
                    ref Distances d = ref distances[k];
                    if (sqr > d.last) continue;
                    // Eight-triangle far crowns need only the cell-level test.
                    bool inView = main && (!clip || tree && sqr >= d.midEnd ||
                                           Intersects(ref p, tree ? .15f : 2.65f, 0f));
                    if (tree && sqr < d.shadowEnd && (inView || Intersects(ref p, 1f, 4.4f * p.halfHeight + 8f)))
                        casters[k].Add(ref p.matrix);
                    if (!inView) continue;
                    if (p.fineEligible && sqr < d.fineEnd) batches[k + FineStart].Add(ref p.matrix);
                    if ((!p.fineEligible || sqr >= d.nearStart) && sqr < d.nearEnd) batches[k].Add(ref p.matrix);
                    if (sqr >= d.midStart && sqr < d.midEnd) batches[k + Species].Add(ref p.matrix);
                    if (sqr >= d.farStart) batches[k + Species * 2].Add(ref p.matrix);
                    visible++;
                }
            }
            for (int i = 0; i < batches.Length; i++) batches[i].Flush();
            for (int i = 0; i < casters.Length; i++) casters[i].Flush();
            for (int i = 0; i < captures.Length; i++) captures[i].Flush();
            for (int i = 0; i < horizon.Length; i++) horizon[i].Flush();
            for (int i = 0; i < litter.Length; i++)
            {
                Bounds bounds = litter[i].bounds;
                if (bounds.SqrDistance(origin) > Square(litterRange)) continue;
                if (view != null && !GeometryUtility.TestPlanesAABB(frustum, bounds)) continue;
                Graphics.RenderMesh(litterDraw, litter[i], 0, Matrix4x4.identity);
            }
            VisibleInstances = visible;
        }

        static void ReleaseShared(Batch[] items)
        {
            for (int i = 0; i < items.Length; i++)
            {
                if (items[i] == null) continue;
                if (items[i].material != null) Destroy(items[i].material);
                items[i] = null;
            }
        }

        void Release()
        {
            ReleaseShared(captures);
            ReleaseShared(casters);
            ReleaseShared(horizon);
            lens = null;
            mirror = null;
            Array.Clear(envelopes, 0, envelopes.Length);
            for (int i = 0; i < batches.Length; i++)
            {
                var batch = batches[i];
                if (batch == null) continue;
                if (batch.mesh != null) Destroy(batch.mesh);
                if (batch.material != null) Destroy(batch.material);
                batches[i] = null;
            }
            if (litter != null)
                foreach (Mesh mesh in litter)
                    if (mesh != null) Destroy(mesh);
            if (litterMaterial != null) Destroy(litterMaterial);
            litterMaterial = null;
            litter = null;
            cells = null;
            plants = null;
            VisibleInstances = 0;
        }

        void OnDestroy() => Release();
    }
}
