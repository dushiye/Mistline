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
    }

    /// <summary>
    /// One book per course and weather preset. A null directory creates a memory-only book.
    /// Two atomic files are kept. A demo never overwrites a manual run, and only an eligible
    /// run can replace the personal best. No external packages or player settings required.
    /// </summary>
    public sealed class RunBook
    {
        const int Magic = 0x32474C4D; // MLG2, little-endian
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
        }

        sealed class Lap
        {
            public float time, wetness;
            public bool ranked;
            public float[] splits;
            public Key[] keys;
        }

        public bool HasBest { get { return best != null; } }
        public bool HasLast { get { return last != null; } }
        public float BestTime { get { return HasBest ? best.time : 0f; } }
        public float LastTime { get { return HasLast ? last.time : 0f; } }
        public float[] BestSplits { get { return HasBest ? best.splits : noSplits; } }
        public float[] LastSplits { get { return HasLast ? last.splits : noSplits; } }
        public bool LastRanked { get { return HasLast && last.ranked; } }
        public bool NewBest { get; private set; }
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
            if (!force && !cut && !d.Finished && ticks < stride) return;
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
                speed = d.Speed, steer = d.SteerDegrees, brake = d.Brake01, cut = cut ? 1 : 0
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

        public bool TryGhost(float elapsed, out GhostFrame frame) { return Sample(best, elapsed, out frame); }
        public bool TryLastGhost(float elapsed, out GhostFrame frame) { return Sample(last, elapsed, out frame); }

        bool Sample(Lap lap, float elapsed, out GhostFrame frame)
        {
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
            Key a = keys[lo], b = keys[Math.Min(lo + 1, keys.Length - 1)];
            // During a penalty the ghost stays at its previous pose and then cuts to the reset.
            float t = b.cut != 0 || b.time <= a.time ? 0f : Mathf.Clamp((elapsed - a.time) / (b.time - a.time), 0f, 1f);
            frame.time = elapsed;
            frame.distance = a.distance + (b.distance - a.distance) * t;
            frame.lateral = a.lateral + (b.lateral - a.lateral) * t;
            frame.speed = a.speed + (b.speed - a.speed) * t;
            frame.steerDegrees = a.steer + (b.steer - a.steer) * t;
            frame.brake01 = a.brake + (b.brake - a.brake) * t;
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
                    output.Write(Magic);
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
                        output.Write(k.cut);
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
                    if (magic != Magic || samples != stage.Points.Length || count != stage.Gates.Length ||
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
