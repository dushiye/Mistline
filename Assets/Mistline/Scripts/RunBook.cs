// Bounded personal-best and previous-run recording. The Python runtime reads the same MLG2 files.
using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Mistline
{
    public struct GhostFrame
    {
        public float time, distance, lateral, speed, steerDegrees, brake01;
        public Vector3 position;
        public Quaternion rotation;
        public bool falling;
    }

    // Metres are measured along the course at the same elapsed time. Delta
    // is the player's time minus the best replay's time at the same station.
    public struct PaceComparison
    {
        public GhostFrame frame;
        public float metres, delta;
        public bool hasTime, finished;
    }

    /// <summary>
    /// One book per course and weather preset. A null directory creates a memory-only book.
    /// Two atomic files are kept. A demo never overwrites a manual run, and only an eligible
    /// run can replace the personal best. No external packages or player settings required.
    /// </summary>
    public sealed class RunBook
    {
        const int Magic = 0x32474C4D; // MLG2, little-endian
        // Version 3 is restricted to the new course and adds optional free-body frames.
        // Keep writing byte-identical MLG2 records on the original pass.
        int Signature => stage.IsBayan ? 0x33474C4D : Magic;
        const int MaxKeys = 32768;
        const string BestFile = "best.mlg", LastFile = "last.mlg";
        readonly Stage stage;
        readonly string directory;
        readonly float[] noSplits;
        readonly List<Key> recording = new List<Key>(5400);
        Lap best, last;
        int ticks, stride;
        float previousPenalty;

        struct Key
        {
            public float time, distance, lateral, yaw, roll, pitch, speed, steer, brake;
            public int cut;
            public bool falling;
            public Vector3 position,forward,up;
        }

        sealed class Lap
        {
            public float time, wetness;
            public bool ranked;
            public float[] splits;
            public Key[] keys;

            // A best lap may include a stop, a spin, reverse gear or a rescue.
            // Index short blocks by distance range, not by assuming monotone travel.
            const int Block=64;
            float[] minima,maxima;
            void IndexRanges()
            {
                int n=(keys.Length+Block-1)/Block;
                minima=new float[n];maxima=new float[n];
                for(int i=0;i<n;i++)
                {
                    float low=keys[i*Block].distance,high=low;
                    int end=Math.Min(keys.Length,(i+1)*Block);
                    for(int j=i*Block+1;j<end;j++)
                    {
                        low=Math.Min(low,keys[j].distance);
                        high=Math.Max(high,keys[j].distance);
                    }
                    minima[i]=low;maxima[i]=high;
                }
            }

            // Ahead: when will the recording next reach us? Behind: when did it
            // last pass us? Searching locally also handles repeated visits to a bend.
            public bool Crossing(int at,float station,bool ahead,out float timeAt)
            {
                timeAt=0;
                if(minima==null)IndexRanges();
                if(ahead)
                {
                    int k=at+1;
                    while(k<keys.Length&&keys[k].distance<station)
                    {
                        if(k%Block==0&&maxima[k/Block]<station)k+=Block;
                        else k++;
                    }
                    if(k>=keys.Length)return false;
                    at=k-1;
                }
                else
                {
                    while(at>=0&&keys[at].distance>station)
                    {
                        if(at%Block==Block-1&&minima[at/Block]>station)at-=Block;
                        else at--;
                    }
                    if(at<0||at+1>=keys.Length)return false;
                }
                var a=keys[at];var b=keys[at+1];
                if(station==a.distance)timeAt=a.time;
                else if(b.cut!=0||b.distance<=a.distance)timeAt=b.time;
                else timeAt=a.time+(b.time-a.time)*Mathf.Clamp((station-a.distance)/(b.distance-a.distance),0f,1f);
                return true;
            }
        }

        public bool HasBest { get { return best != null; } }
        public bool HasLast { get { return last != null; } }
        public float BestTime { get { return HasBest ? best.time : 0f; } }
        public float LastTime { get { return HasLast ? last.time : 0f; } }
        public float[] BestSplits { get { return HasBest ? best.splits : noSplits; } }
        public float[] LastSplits { get { return HasLast ? last.splits : noSplits; } }
        public bool LastRanked { get { return HasLast && last.ranked; } }
        public bool NewBest { get; private set; }
        public float BestAtStart { get; private set; }
        public string SaveError { get; private set; }

        public RunBook(Stage stage, string directory = null)
        {
            this.stage = stage ?? throw new ArgumentNullException(nameof(stage));
            this.directory = string.IsNullOrEmpty(directory) ? null : directory;
            noSplits = new float[stage.Gates.Length];
            SaveError = "";
            best = Load(BestFile);
            if (best != null && !best.ranked) best = null;
            last = Load(LastFile);
        }

        internal void Begin(Drive d)
        {
            BestAtStart = BestTime;
            NewBest = false;
            recording.Clear();
            stride = 8; // 15 Hz at the standard 120 Hz integration rate.
            ticks = 0;
            previousPenalty = 0;
            Capture(d, 0f, 0f, 0f, 0f, true);
        }

        internal void Capture(Drive d, float yaw, float roll, float pitch, float wetness, bool force)
        {
            ticks++;
            bool cut = d.Penalty != previousPenalty;
            bool flightChange=recording.Count>0 && recording[recording.Count-1].falling!=d.Falling;
            if (!force && !cut && !flightChange && !d.Finished && ticks < (d.Falling ? stride/2 : stride)) return;
            ticks = 0;
            previousPenalty = d.Penalty;
            if (recording.Count >= MaxKeys)
            {
                // Preserve cuts from discarded keys, including a possible last-key reset.
                for (int i = 1; i < MaxKeys / 2; i++)
                {
                    Key key = recording[i * 2];
                    key.cut |= recording[i * 2 - 1].cut;
                    recording[i] = key;
                }
                cut = cut || recording[MaxKeys - 1].cut != 0;
                recording.RemoveRange(MaxKeys / 2, MaxKeys / 2);
                stride *= 2;
            }
            int end = recording.Count - 1;
            if (end >= 0 && d.Elapsed - recording[end].time < .001f)
            {
                cut = recording[end].cut != 0 || cut;
                recording.RemoveAt(end);
            }
            recording.Add(new Key {
                time = d.Elapsed, distance = d.Distance, lateral = d.Lateral, yaw = yaw, roll = roll, pitch = pitch,
                falling=d.Falling, position=d.Falling?d.Position:default, forward=d.FallFront, up=d.FallUp,
                speed = d.Falling?Math.Min(79.9f,d.Velocity.magnitude):d.Speed, steer = d.SteerDegrees, brake = d.Brake01, cut = cut ? 1 : 0
            });
            if (d.Finished)
            {
                last = new Lap {
                    time = d.Elapsed, wetness = wetness, ranked = d.Ranked,
                    splits = (float[])d.Splits.Clone(), keys = recording.ToArray()
                };
                SaveError = "";
                NewBest = d.Ranked && (!HasBest || last.time < BestTime - .0005f);
                if (NewBest)
                {
                    best = last;
                    Save(BestFile, best);
                }
                Save(LastFile, last);
            }
        }

        public bool TryGhost(float elapsed, out GhostFrame frame) { return Sample(best, elapsed, out frame, out _); }
        public bool TryLastGhost(float elapsed, out GhostFrame frame) { return Sample(last, elapsed, out frame, out _); }

        public bool TryCompare(float elapsed,float station,out PaceComparison pace)
        {
            pace=default;
            if(best==null||!(elapsed>=0)||float.IsInfinity(elapsed)||
               !(station>=stage.FirstStation&&station<=stage.Length))return false;
            if(!Sample(best,Math.Min(elapsed,best.time),out pace.frame,out int at))return false;
            pace.finished=elapsed>=best.time;
            pace.metres=station-pace.frame.distance;
            if(station<0)return true;
            if(station==stage.Length)
            {
                pace.delta=elapsed-best.time;
                pace.hasTime=true;
            }
            else if(Math.Abs(pace.metres)<.0001f)pace.hasTime=true;
            else if(best.Crossing(at,station,pace.metres>0,out float crossing))
            {
                pace.hasTime=true;
                // Keep the sign consistent through a cut and float rounding.
                float delta=elapsed-crossing;
                pace.delta=pace.metres>0?Math.Min(0,delta):Math.Max(0,delta);
            }
            return true;
        }

        bool Sample(Lap lap, float elapsed, out GhostFrame frame,out int index)
        {
            index=0;
            frame = default(GhostFrame);
            if (lap == null || !(elapsed >= 0f && elapsed <= lap.time + .0001f)) return false;
            Key[] keys = lap.keys;
            int lo = 0, hi = keys.Length;
            while (lo + 1 < hi)
            {
                int mid = (lo + hi) >> 1;
                if (keys[mid].time <= elapsed) lo = mid;
                else hi = mid;
            }
            index=lo;
            Key a = keys[lo], b = keys[Math.Min(lo + 1, keys.Length - 1)];
            // During a penalty the ghost stays at its previous pose and then cuts to the reset.
            float t = b.cut != 0 || b.time <= a.time ? 0f : Mathf.Clamp((elapsed - a.time) / (b.time - a.time), 0f, 1f);
            if(a.falling&&b.cut!=0&&elapsed>a.time+.080f)a=b;
            frame.time = elapsed;
            frame.distance = a.distance + (b.distance - a.distance) * t;
            frame.lateral = a.lateral + (b.lateral - a.lateral) * t;
            frame.speed = a.speed + (b.speed - a.speed) * t;
            frame.steerDegrees = a.steer + (b.steer - a.steer) * t;
            frame.brake01 = a.brake + (b.brake - a.brake) * t;
            if(a.falling)
            {
                if(!b.falling)t=0;
                frame.falling=true;
                frame.position=Vector3.LerpUnclamped(a.position,b.position,t);
                frame.rotation=Quaternion.LookRotation(Vector3.LerpUnclamped(a.forward,b.forward,t),
                    Vector3.LerpUnclamped(a.up,b.up,t));
                return true;
            }
            float yaw = a.yaw + (b.yaw - a.yaw) * t;
            if (Math.Abs(b.yaw - a.yaw) > Math.PI) yaw += (float)((a.yaw > b.yaw ? 2 : -2) * Math.PI * t);
            float roll = a.roll + (b.roll - a.roll) * t;
            float pitch = a.pitch + (b.pitch - a.pitch) * t;
            RoadPoint p = stage.At(frame.distance);
            float c = (float)Math.Cos(yaw), s = (float)Math.Sin(yaw);
            Vector3 f = p.forward * c + p.right * s;
            Vector3 r = p.right * c - p.forward * s;
            frame.position = p.Offset(frame.lateral, Drive.RideHeight);
            frame.rotation = Quaternion.LookRotation(f + p.up * pitch, p.up - r * roll);
            return true;
        }

        void Save(string name, Lap lap)
        {
            if (directory == null) return;
            string temp = null;
            try
            {
                Directory.CreateDirectory(directory);
                string path = Path.Combine(directory, name);
                temp = Path.Combine(directory, ".mistline-" + Guid.NewGuid().ToString("N") + ".tmp");
                using (var output = new BinaryWriter(new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None)))
                {
                    output.Write(Signature);
                    output.Write(stage.Points.Length);
                    output.Write(stage.Gates.Length);
                    output.Write(lap.keys.Length);
                    output.Write(lap.ranked ? 1 : 0);
                    output.Write(stage.Length);
                    output.Write(lap.wetness);
                    output.Write(lap.time);
                    foreach (float gate in stage.Gates) output.Write(gate);
                    foreach (float split in lap.splits) output.Write(split);
                    foreach (Key k in lap.keys)
                    {
                        output.Write(k.time);
                        output.Write(k.distance);
                        output.Write(k.lateral);
                        output.Write(k.yaw);
                        output.Write(k.roll);
                        output.Write(k.pitch);
                        output.Write(k.speed);
                        output.Write(k.steer);
                        output.Write(k.brake);
                        output.Write(k.cut|(k.falling?2:0));
                        if(k.falling)
                        {
                            Write(output,k.position);
                            Write(output,k.forward);
                            Write(output,k.up);
                        }
                    }
                }
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                temp = null;
            }
            catch (Exception ex) when (IsStorageError(ex))
            {
                SaveError = name + " / " + ex.Message;
            }
            finally
            {
                if (temp != null)
                {
                    try { File.Delete(temp); }
                    catch (Exception ex) when (IsStorageError(ex)) { SaveError = ex.Message; }
                }
            }
        }

        static void Write(BinaryWriter file,Vector3 v){file.Write(v.x);file.Write(v.y);file.Write(v.z);}
        static Vector3 ReadAxis(BinaryReader file)=>new Vector3(ReadFloat(file),ReadFloat(file),ReadFloat(file));

        static bool IsStorageError(Exception ex)
        {
            return ex is IOException || ex is UnauthorizedAccessException || ex is NotSupportedException ||
                   ex is InvalidDataException || ex is ArgumentException || ex is System.Security.SecurityException;
        }

        static float ReadFloat(BinaryReader input)
        {
            float value = input.ReadSingle();
            if (float.IsNaN(value) || float.IsInfinity(value)) throw new InvalidDataException("Nonfinite replay value");
            return value;
        }

        Lap Load(string name)
        {
            if (directory == null) return null;
            try
            {
                string path = Path.Combine(directory, name);
                if (!File.Exists(path)) return null;
                using (var input = new BinaryReader(File.OpenRead(path)))
                {
                    int magic = input.ReadInt32(), samples = input.ReadInt32(), count = input.ReadInt32();
                    int n = input.ReadInt32(), flags = input.ReadInt32();
                    float length = ReadFloat(input), wetness = ReadFloat(input), time = ReadFloat(input);
                    if (magic != Signature || samples != stage.Points.Length || count != stage.Gates.Length ||
                        n < 2 || n > MaxKeys || flags < 0 || flags > 1 || Math.Abs(length - stage.Length) >= .01f ||
                        wetness < 0 || wetness > 1 || time <= 0 || time >= 1e7f)
                        throw new InvalidDataException("Mismatched replay header");
                    foreach (float gate in stage.Gates)
                        if (Math.Abs(ReadFloat(input) - gate) >= .01f) throw new InvalidDataException("Mismatched replay course");
                    var lap = new Lap { time = time, wetness = wetness, ranked = flags == 1, splits = new float[count], keys = new Key[n] };
                    for (int i = 0; i < count; i++)
                    {
                        lap.splits[i] = ReadFloat(input);
                        if (lap.splits[i] <= (i > 0 ? lap.splits[i - 1] : 0f)) throw new InvalidDataException("Invalid split order");
                    }
                    if (Math.Abs(time - lap.splits[count - 1]) >= .01f) throw new InvalidDataException("Invalid final split");
                    for (int i = 0; i < n; i++)
                    {
                        var key = new Key {
                            time = ReadFloat(input), distance = ReadFloat(input), lateral = ReadFloat(input),
                            yaw = ReadFloat(input), roll = ReadFloat(input), pitch = ReadFloat(input),
                            speed = ReadFloat(input), steer = ReadFloat(input), brake = ReadFloat(input), cut = input.ReadInt32()
                        };
                        if(stage.IsBayan && (key.cut&2)!=0)
                        {
                            key.cut&=~2;
                            key.falling=true;
                            key.position=ReadAxis(input);
                            key.forward=ReadAxis(input);
                            key.up=ReadAxis(input);
                            if(!stage.OpenRight(key.distance)||(key.position-stage.At(key.distance).pos).magnitude>145 ||
                               Math.Abs(key.forward.magnitude-1)>.01||Math.Abs(key.up.magnitude-1)>.01||
                               Math.Abs(Vector3.Dot(key.forward,key.up))>.01)
                                throw new InvalidDataException("Invalid flight sample");
                        }
                        if (key.time < 0 || key.time > time || (i > 0 && key.time <= lap.keys[i - 1].time) ||
                            key.distance < stage.FirstStation - .01f || key.distance > length + .01f ||
                            Math.Abs(key.lateral) > 8 || Math.Abs(key.yaw) > 3.15 || Math.Abs(key.roll) > 1 ||
                            Math.Abs(key.pitch) > 1 || Math.Abs(key.speed) > 80 || Math.Abs(key.steer) > 35 ||
                            key.brake < 0 || key.brake > 1 || key.cut < 0 || key.cut > 1)
                            throw new InvalidDataException("Invalid replay sample");
                        lap.keys[i] = key;
                    }
                    if (input.BaseStream.Position != input.BaseStream.Length || lap.keys[0].time != 0 ||
                        Math.Abs(lap.keys[n - 1].time - time) > .01f || Math.Abs(lap.keys[n - 1].distance - length) > .01f)
                        throw new InvalidDataException("Invalid replay ending");
                    return lap;
                }
            }
            catch (Exception ex) when (IsStorageError(ex))
            {
                SaveError = name + " / " + ex.Message;
                return null;
            }
        }
    }
}
