// Route frames and split locations. The original forest pass is shared with the Blender preview.
using System;
using System.Globalization;
using UnityEngine;

namespace Mistline
{
    /// <summary>Right-handed steering sign in a Unity road frame. Station is measured along the 3D centreline.</summary>
    public struct RoadPoint
    {
        public Vector3 pos, forward, right, up;
        public float s, halfWidth, bank, curvature;

        public Vector3 Offset(float lateral, float height = 0f)
        {
            return pos + right * lateral + up * height;
        }
    }

    /// <summary>A co-driver note for a continuous bend. The sign of side matches steering.</summary>
    public struct Turn
    {
        public float entry, apex, exit, radius, angle;
        public int side, speedKph;
        public bool hairpin;
        public bool Valid { get { return side != 0; } }
        public bool InBend(float station) { return Valid && station >= entry && station <= exit; }
        public float DistanceTo(float station) { return Valid ? Mathf.Max(0f, entry - station) : float.PositiveInfinity; }
        public int RecommendedKph(float wetness,bool gravel=false)
        {
            return Valid ? 5 * (int)Math.Floor(.5 + 3.6 * Math.Sqrt(radius * (gravel ? .968-.299*Mathf.Clamp(wetness,0f,1f) : 1.15 - .36 * Mathf.Clamp(wetness, 0f, 1f)) * 6.68) / 5) : 0;
        }
    }

    /// <summary>Immutable survey data after construction. At is O(1). Nearest searches an XZ bounding-box tree.</summary>
    public sealed class Stage
    {
        public RoadPoint[] Points { get; private set; }
        public bool IsBayan { get; private set; }
        public const float RimStart=2750, RimEnd=7350;
        public bool OpenRight(float station) => IsBayan && station>=RimStart && station<RimEnd;
        public Func<float,float,float> TerrainHeight { get; set; }
        public float Grip(float wet) => IsBayan ? .968f-.299f*wet : 1.15f-.36f*wet;
        public float[] Gates { get; private set; } // Excludes the start, includes the finish.
        public Turn[] Turns { get; private set; }
        public float Length { get { return Gates[Gates.Length - 1]; } }
        public float FirstStation { get { return Points[0].s; } }
        public float LastStation { get { return Points[Points.Length - 1].s; } }

        // The tree is packed, with adjacent siblings. Fewer allocations for multi-million terrain queries.
        struct Node
        {
            public float x0, z0, x1, z1;
            public int first, end, left;

            public float Bound(float x, float z)
            {
                float dx = x < x0 ? x0 - x : (x > x1 ? x - x1 : 0f);
                float dz = z < z0 ? z0 - z : (z > z1 ? z - z1 : 0f);
                return dx * dx + dz * dz;
            }
        }

        struct Segment
        {
            public float x, z, dx, dz, inverseLengthSq;
        }

        readonly Node[] nodes;
        readonly Segment[] segments;
        readonly float inverseStep;
        int nextNode;

        public static Stage Load(bool bayan=false)
        {
            string prefix=bayan?"Bayan/":"Stage/";
            var route = Resources.Load<TextAsset>(prefix+"route");
            var gates = Resources.Load<TextAsset>(prefix+"gates");
            if (route == null || gates == null)
                throw new InvalidOperationException("Missing survey in Resources/"+prefix);
            var turns = Resources.Load<TextAsset>(prefix+"turns");
            return Parse(route.text, gates.text, turns == null ? null : turns.text,bayan);
        }

        public static Stage Parse(string routeCsv, string gateText, string turnCsv = null,bool bayan=false)
        {
            char[] newline = { '\n', '\r' };
            var rows = routeCsv.Split(newline, StringSplitOptions.RemoveEmptyEntries);
            var parts = gateText.Split(newline, StringSplitOptions.RemoveEmptyEntries);
            if (rows.Length < 3 || parts.Length < 1)
                throw new FormatException("Incomplete stage survey");
            var points = new RoadPoint[rows.Length - 1];
            var gates = new float[parts.Length];
            var values = new float[16];
            for (int row = 0; row < points.Length; row++)
            {
                var f = rows[row + 1].Split(',');
                if (f.Length != 16)
                    throw new FormatException("Bad stage survey row " + (row + 2));
                for (int i = 0; i < values.Length; i++)
                    values[i] = Number(f[i]);
                points[row] = new RoadPoint {
                    s = values[0],
                    pos = new Vector3(values[1], values[2], values[3]),
                    forward = new Vector3(values[4], values[5], values[6]),
                    right = new Vector3(values[7], values[8], values[9]),
                    up = new Vector3(values[10], values[11], values[12]),
                    halfWidth = values[13], bank = values[14], curvature = values[15]
                };
                if (row > 0 && points[row].s <= points[row - 1].s)
                    throw new FormatException("Station values must increase");
            }
            for (int g = 0; g < gates.Length; g++)
            {
                gates[g] = Number(parts[g]);
                if (gates[g] <= (g == 0 ? 0f : gates[g - 1]))
                    throw new FormatException("Checkpoint stations must increase");
            }
            if (points[0].s > 0f || points[points.Length - 1].s < gates[gates.Length - 1])
                throw new FormatException("Survey does not cover the stage");
            var stage = new Stage(points, gates){ IsBayan=bayan };
            var turnRows = (turnCsv ?? "").Split(newline, StringSplitOptions.RemoveEmptyEntries);
            stage.Turns = new Turn[Math.Max(0, turnRows.Length - 1)];
            for (int t = 0; t < stage.Turns.Length; t++)
            {
                var f = turnRows[t + 1].Split(',');
                if (f.Length != 8) throw new FormatException("Bad turn note");
                var note = new Turn {
                    entry = Number(f[0]), apex = Number(f[1]), exit = Number(f[2]), side = (int)Number(f[3]),
                    radius = Number(f[4]), angle = Number(f[5]), speedKph = (int)Number(f[6]), hairpin = Number(f[7]) == 1
                };
                if (Math.Abs(note.side) != 1 || note.entry > note.apex || note.apex > note.exit ||
                    (t > 0 && note.entry <= stage.Turns[t - 1].exit) || note.radius <= 0 || note.exit > stage.Length)
                    throw new FormatException("Invalid turn note " + (t + 1));
                stage.Turns[t] = note;
            }
            return stage;
        }

        /// <summary>Current bend or first approaching bend. Optional look-ahead counts additional notes.</summary>
        public Turn NextTurn(float station, int ahead = 0)
        {
            int a = 0, b = Turns.Length;
            while (a < b)
            {
                int i = (a + b) >> 1;
                if (Turns[i].exit < station) a = i + 1;
                else b = i;
            }
            int target = a + Math.Max(0, ahead);
            return target >= 0 && target < Turns.Length ? Turns[target] : default(Turn);
        }

        static float Number(string value)
        {
            float f = float.Parse(value, NumberStyles.Float, CultureInfo.InvariantCulture);
            if (float.IsNaN(f) || float.IsInfinity(f))
                throw new FormatException("Non-finite value in survey");
            return f;
        }

        Stage(RoadPoint[] points, float[] gates)
        {
            Points = points;
            Gates = gates;
            inverseStep = (points.Length - 1) / (LastStation - FirstStation);
            segments = new Segment[points.Length - 1];
            for (int i = 0; i < segments.Length; i++)
            {
                var a = points[i].pos;
                var d = points[i + 1].pos - a;
                float sq = d.x * d.x + d.z * d.z;
                if (sq < 0.000001f) throw new FormatException("Coincident survey points");
                segments[i] = new Segment { x = a.x, z = a.z, dx = d.x, dz = d.z, inverseLengthSq = 1f / sq };
            }
            nodes = new Node[segments.Length * 2];
            nextNode = 1;
            BuildNode(0, 0, segments.Length);
        }

        void BuildNode(int node, int first, int end)
        {
            var n = new Node { first = first, end = end, left = -1 };
            if (end - first <= 6)
            {
                var p = Points[first].pos;
                n.x0 = n.x1 = p.x;
                n.z0 = n.z1 = p.z;
                for (int i = first + 1; i <= end; i++)
                {
                    p = Points[i].pos;
                    n.x0 = Mathf.Min(n.x0, p.x);
                    n.z0 = Mathf.Min(n.z0, p.z);
                    n.x1 = Mathf.Max(n.x1, p.x);
                    n.z1 = Mathf.Max(n.z1, p.z);
                }
            }
            else
            {
                n.left = nextNode;
                nextNode += 2;
                int mid = (first + end) >> 1;
                BuildNode(n.left, first, mid);
                BuildNode(n.left + 1, mid, end);
                Node a = nodes[n.left], b = nodes[n.left + 1];
                n.x0 = Mathf.Min(a.x0, b.x0);
                n.z0 = Mathf.Min(a.z0, b.z0);
                n.x1 = Mathf.Max(a.x1, b.x1);
                n.z1 = Mathf.Max(a.z1, b.z1);
            }
            nodes[node] = n;
        }

        // Uniform samples have a direct index. Short corrections also handle rounding at exact pins.
        int Index(float s)
        {
            int i = Mathf.Clamp((int)((s - FirstStation) * inverseStep), 0, Points.Length - 2);
            while (i > 0 && Points[i].s > s) i--;
            while (i < Points.Length - 2 && Points[i + 1].s < s) i++;
            return i;
        }

        public RoadPoint At(float s)
        {
            s = Mathf.Clamp(s, FirstStation, LastStation);
            int i = Index(s);
            RoadPoint a = Points[i], b = Points[i + 1];
            float t = (s - a.s) / (b.s - a.s);
            var fwd = Vector3.LerpUnclamped(a.forward, b.forward, t).normalized;
            var r = Vector3.Cross(Vector3.LerpUnclamped(a.up, b.up, t), fwd).normalized;
            return new RoadPoint {
                s = s,
                pos = Vector3.LerpUnclamped(a.pos, b.pos, t),
                forward = fwd, right = r, up = Vector3.Cross(fwd, r),
                halfWidth = a.halfWidth + t * (b.halfWidth - a.halfWidth),
                bank = a.bank + t * (b.bank - a.bank),
                curvature = a.curvature + t * (b.curvature - a.curvature)
            };
        }

        /// <summary>Nearest station in plan view. Height is ignored so terrain can be sampled before its altitude is known.</summary>
        public float Nearest(Vector3 p, out float offset)
        {
            return Nearest(p.x, p.z, out offset);
        }

        /// <summary>Signed plan distance in metres. Positive is right of the lane, including on the run-off.</summary>
        public float Nearest(float x, float z, out float offset)
        {
            float best = float.MaxValue, t = 0f;
            int index = 0;
            Search(0, x, z, ref best, ref index, ref t);
            Segment q = segments[index];
            // Give a meaningful distance beyond either cap, too.
            offset = (x - q.x) * q.dz - (z - q.z) * q.dx < 0f ? -Mathf.Sqrt(best) : Mathf.Sqrt(best);
            return Points[index].s + t * (Points[index + 1].s - Points[index].s);
        }

        void Search(int ni, float x, float z, ref float best, ref int index, ref float t)
        {
            Node n = nodes[ni];
            int left = n.left;
            if (left < 0)
            {
                for (int i = n.first; i < n.end; i++)
                {
                    Segment q = segments[i];
                    float dx = x - q.x, dz = z - q.z;
                    float u = (dx * q.dx + dz * q.dz) * q.inverseLengthSq;
                    u = u < 0f ? 0f : u > 1f ? 1f : u;
                    dx -= q.dx * u;
                    dz -= q.dz * u;
                    float sq = dx * dx + dz * dz;
                    if (sq < best) { best = sq; index = i; t = u; }
                }
                return;
            }

            int right = left + 1;
            float a = nodes[left].Bound(x, z), b = nodes[right].Bound(x, z);
            if (b < a)
            {
                if (b < best) Search(right, x, z, ref best, ref index, ref t);
                if (a < best) Search(left, x, z, ref best, ref index, ref t);
            }
            else
            {
                if (a < best) Search(left, x, z, ref best, ref index, ref t);
                if (b < best) Search(right, x, z, ref best, ref index, ref t);
            }
        }
    }
}
