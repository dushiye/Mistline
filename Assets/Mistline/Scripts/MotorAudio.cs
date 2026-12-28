// Aster GT-07 stereo mix. Audio provenance and generator are in Tools/Audio.
// The equivalent Blender control law is in Tools/Audio/mistline_audio.py.
using System;
using System.Collections.Generic;
using UnityEngine;

namespace Mistline
{
    /// <summary>
    /// Attach once, call Build(), then call Tick each frame with the same wetness
    /// used for driving. All audio sources belong to this component's child object.
    /// Muting never changes the system output or the scene's AudioListener.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MotorAudio : MonoBehaviour
    {
        static readonly float[] RpmBands = { 960, 1680, 2640, 3840, 5280, 7080 };
        static readonly string[] LoopNames = {
            "motor_0960", "motor_1680", "motor_2640", "motor_3840", "motor_5280", "motor_7080",
            "airbox", "tyres", "spray", "slip", "rain", "wind"
        };
        static readonly string[] EventNames = {
            "start", "tick", "go", "gate", "finish", "upshift", "downshift", "impact"
        };
        readonly AudioSource[] loops = new AudioSource[LoopNames.Length];
        readonly AudioSource[] voices = new AudioSource[6];
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>(StringComparer.Ordinal);
        GameObject rig;
        public VehicleSpec Profile {get;set;}=VehicleSpec.Aster;
        public bool Gravel {get;set;}
        AudioSource rill,wiper;
        float cabinDamping;
        bool glassSeated;
        public static readonly Vector3 CascadePool=new Vector3(-183.59f,188.75f,311.47f);
        int nextVoice, previousGear, hits;
        float load, speed, rev = 980, slip, wet, grit, shift, impact, ignition, airborne;
        bool paused, muted;

        public void Build()
        {
            if (rig) return;
            rig = new GameObject("Mistline • local audio");
            rig.transform.SetParent(transform, false);
            for (int i = 0; i < LoopNames.Length; i++)
            {
                var source = loops[i] = CreateSource(96);
                source.clip = LoadClip(LoopNames[i]);
                source.loop = true;
            }
            for (int i = 0; i < voices.Length; i++) voices[i] = CreateSource(60);
            foreach (var id in EventNames) clips[id] = LoadClip(id);
            var fall=new GameObject("Brook at the limestone shelf");
            fall.transform.SetParent(rig.transform,false);
            fall.transform.position=CascadePool;
            rill=fall.AddComponent<AudioSource>();
            rill.playOnAwake=false;
            rill.clip=LoadClip("rill");
            rill.loop=true;
            rill.dopplerLevel=0;
            rill.spatialBlend=1;
            rill.spread=42;
            rill.priority=145;
            rill.volume=0;
            rill.rolloffMode=AudioRolloffMode.Linear;
            rill.minDistance=7;
            rill.maxDistance=62;
            rill.mute=muted;
            rill.Play();
            wiper=CreateSource(108);
            wiper.clip=LoadClip("wiper");
            wiper.loop=true;

            // Start the engine layers on the same DSP clock. Silent layers keep
            // rolling, so crossing an RPM boundary never restarts an exhaust attack.
            double begin = AudioSettings.dspTime + .075;
            foreach (var source in loops)
                if (source.clip) source.PlayScheduled(begin);
        }

        static AudioClip LoadClip(string id)
        {
            var clip = Resources.Load<AudioClip>("Audio/" + id);
            if (!clip) Debug.LogWarning("Mistline • missing sound in Resources/Audio/" + id);
            return clip;
        }

        AudioSource CreateSource(int priority)
        {
            var source = rig.AddComponent<AudioSource>();
            source.playOnAwake = false;
            source.volume = 0f;
            source.mute = muted;
            source.dopplerLevel = 0f;
            source.spatialBlend = 0f;
            source.priority = priority;
            return source;
        }

        void Pulse(string id, float volume, float pitch = 1f, float pan = 0f)
        {
            if (paused || muted || !clips.TryGetValue(id, out var clip) || !clip) return;
            var voice = voices[nextVoice++ % voices.Length];
            voice.Stop();
            voice.clip = clip;
            voice.pitch = pitch;
            voice.panStereo = pan;
            voice.volume = volume;
            voice.Play();
        }

        public void Cue(string id)
        {
            if (!rig) Build();
            switch (id)
            {
                case "start":
                    previousGear = hits = 0;
                    load = speed = slip = wet = grit = shift = impact = airborne = 0f;
                    rev = 980f;
                    ignition = 1.15f;
                    foreach (var voice in voices) voice.Stop();
                    Pulse(id, .29f);
                    break;
                case "tick": Pulse(id, .29f); break;
                case "go": Pulse(id, .37f); break;
                case "gate": Pulse(id, .255f); break;
                case "finish": Pulse(id, .41f); break;
                case "impact": Pulse(id, .24f, .93f); break;
            }
        }

        public void Mute(bool value)
        {
            if (muted == value) return;
            muted = value;
            if (!rig) return;
            if(rill)rill.mute=value;
            if(wiper)wiper.mute=value;
            foreach (var source in loops) source.mute = value;
            foreach (var voice in voices)
            {
                if (value) voice.Stop();
                voice.mute = value;
            }
        }

        public void Cabin(bool seated,float rain,float phase,bool stopped,float dt)
        {
            cabinDamping=Slew(cabinDamping,seated?1f:0f,13f,dt);
            bool run=seated&&!stopped&&rain>.02f;
            if(!wiper||!wiper.clip)return;
            if(!run)
            {
                if(glassSeated)wiper.Stop();
                glassSeated=false;
                return;
            }
            wiper.pitch=rain>.54f?1f:.359f/.705f;
            int n=wiper.clip.samples;
            int desired=Mathf.Clamp((int)(phase*n),0,n-1);
            int diff=Mathf.Abs(wiper.timeSamples-desired);
            if(!glassSeated||Mathf.Min(diff,n-diff)>n*.088f)
                wiper.timeSamples=desired;
            if(!glassSeated)wiper.Play();
            wiper.volume=.048f+.036f*rain;
            glassSeated=true;
        }
        static float Sat(float v) => Mathf.Clamp01(v);
        static float Slew(float value, float target, float rate, float dt) =>
            value + (target - value) * (1f - Mathf.Exp(-dt * rate));

        void Mix(int i, float gain, float pitch, float pan = 0f)
        {
            var source = loops[i];
            source.pitch = Mathf.Clamp(pitch, .5f, 1.92f);
            source.panStereo = pan;
            float damp=i<7?.19f:i==10?.09f:.416f;
            source.volume = Sat(gain*(1f-damp*cabinDamping));
        }

        public void Tick(Drive car, float throttle01, float rain01, bool paused, float dt)
        {
            if (car == null) return;
            Frame(car.Finished, car.Falling ? car.Velocity.magnitude : car.Speed, car.Rpm, car.Gear, car.Slip01, car.OffRoad,
                  car.Hits, car.Impact01, car.Lateral, car.SteerDegrees, throttle01, rain01, paused, dt, car.Falling);
        }

        public void Replay(GhostFrame key, int gear, float gas, float rain01, bool paused, float dt)
        {
            Frame(false, key.speed, key.falling ? 1080 : Profile.RpmAt(key.speed,gear), gear, 0, false,
                  0, 0, key.lateral, key.steerDegrees, gas, rain01, paused, dt, key.falling);
        }

        void Frame(bool finished, float speedMs, float rpmInput, int gear, float slipInput, bool offRoad,
                   int hitsNow, float severityInput, float lateral, float steering, float throttle01,
                   float rain01, bool paused, float dt, bool flying)
        {
            if (!rig) Build();
            if (this.paused != paused)
            {
                this.paused = paused;
                if(rill){if(paused)rill.Pause();else rill.UnPause();}
                foreach (var source in loops)
                {
                    if (paused) source.Pause();
                    else source.UnPause();
                }
                if (paused)
                    foreach (var voice in voices) voice.Stop();
            }
            if (paused || float.IsNaN(dt) || float.IsInfinity(dt)) return;

            dt = Mathf.Clamp(dt, 0f, .25f);
            float rpm = finished ? 980f : Mathf.Clamp(rpmInput, 880f, 7900f);
            float velocity = finished ? 0f : Mathf.Abs(speedMs);
            float sliding = Sat((slipInput - .045f) / .78f) * Sat(velocity / 5f);
            float throttle = finished ? 0f : Sat(throttle01);
            if (gear < 0) throttle = Mathf.Max(throttle, .39f * Sat(velocity / 4f));
            load = Slew(load, throttle, 15f, dt);
            rev = Slew(rev, rpm, 29f, dt);
            speed = Slew(speed, velocity, finished ? 2.8f : 13f, dt);
            slip = Slew(slip, sliding, 19f, dt);
            wet = Slew(wet, Sat(rain01), 4f, dt);
            grit = Slew(grit, offRoad ? 1f : 0f, 13f, dt);
            shift = Mathf.Max(0f, shift - dt);
            impact = Mathf.Max(0f, impact - dt);
            ignition = Mathf.Max(0f, ignition - dt);
            if (previousGear > 0 && gear > 0 && gear != previousGear && velocity > 3f && shift <= 0f)
            {
                bool up = gear > previousGear;
                Pulse(up ? "upshift" : "downshift", .19f + .12f * load, up ? 1f : .96f);
                shift = .138f;
            }
            previousGear = gear;
            if (hitsNow > hits && impact <= 0f)
            {
                float severity = Sat(severityInput);
                Pulse("impact", .18f + .37f * severity, 1.06f - .18f * severity, Mathf.Sign(lateral) * .29f);
                impact = .24f;
            }
            hits = hitsNow;

            float high = Sat((rev - 960f) / 6150f);
            float v = Sat(speed / 44f);
            float rolling = Mathf.Sqrt(v);
            airborne = Slew(airborne, flying ? 1f : 0f, 18f, dt);
            float moving = Sat(speed / 4f) * (1f-airborne);
            float pressure = load * (1f - .65f * Sat(shift * 8f));
            float start = Sat((.84f - ignition) / .48f);
            float gain = (.194f + .132f * high + .226f * pressure) * start * (1f - .29f * Sat(impact * 5f));
            int j = 0;
            while (j < RpmBands.Length - 2 && rev > RpmBands[j + 1]) j++;
            float mix = Sat((rev - RpmBands[j]) / (RpmBands[j + 1] - RpmBands[j]));
            // Equal-power envelopes keep perceived level stable between layers.
            float left = Mathf.Cos(mix * Mathf.PI * .5f), right = Mathf.Sin(mix * Mathf.PI * .5f);
            for (int i = 0; i < RpmBands.Length; i++)
            {
                float level = i == j ? left : i == j + 1 ? right : 0f;
                Mix(i, level * gain, rev / RpmBands[i] * (float)Profile.EngineTone);
            }
            Mix(6, start * pressure * (.034f + .098f * high), .65f + high * .61f);
            Mix(7, moving * (.055f + .128f * rolling + .11f * grit), .63f + .61f * rolling + .12f * grit);
            Mix(8, moving * (Gravel?.48f+.52f*wet:wet) * (.021f + .157f * rolling), .83f + .30f * rolling);
            Mix(9, slip * (.24f - .05f * wet), .75f + .24f * rolling + .10f * slip,
                -.21f * Mathf.Clamp(steering / 12f, -1f, 1f));
            Mix(10, wet * (.184f - .064f * rolling), 1f);
            if(rill)rill.volume=Gravel?0:(.177f+.121f*wet)*(1f-.53f*cabinDamping);
            Mix(11, .112f + (.119f + .132f * airborne) * v * v, .94f + .135f * v);
        }

        void OnDisable()
        {
            if (rig)
            {
                foreach (var source in loops) source.Pause();
                foreach (var voice in voices) voice.Stop();
            }
        }

        void OnEnable()
        {
            if (rig && !paused)
                foreach (var source in loops) source.UnPause();
        }

        void OnDestroy()
        {
            if (rig) Destroy(rig);
        }
    }
}
