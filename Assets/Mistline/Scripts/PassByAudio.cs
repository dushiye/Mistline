using UnityEngine;

namespace Mistline
{
    /// <summary>One localised challenger engine, with gradual attenuation and a moving contact bed.</summary>
    sealed class PassByAudio
    {
        readonly AudioSource[] loops=new AudioSource[7];
        static readonly int[] bands={960,1680,2640,3840,5280,7080};
        bool playing,paused;
        float level,rpm=980;
        public PassByAudio(Transform owner)
        {
            for(int i=0;i<loops.Length;i++)
            {
                var node=new GameObject(i==6?"Contact patch":"Pass by • "+bands[i]);
                node.transform.SetParent(owner,false);
                node.transform.localPosition=new Vector3(0,.52f,-1.27f);
                var src=loops[i]=node.AddComponent<AudioSource>();
                src.playOnAwake=false;
                src.clip=Mountain.Asset<AudioClip>("Audio/"+(i==6?"spray":"motor_"+bands[i].ToString("D4")));
                src.volume=0;src.loop=true;
                src.spatialBlend=1;src.spread=18;src.dopplerLevel=.29f;
                src.minDistance=6;src.maxDistance=80;
                src.priority=138;
                src.rolloffMode=AudioRolloffMode.Logarithmic;
            }
        }
        public void Stop()
        {
            if(!playing)return;
            foreach(var src in loops)src.Stop();
            playing=paused=false;level=0;
        }
        public void Frame(Drive car,float speed,float distance,float rain,float dt,bool mute,bool hold,bool ended,float mixLevel=1f)
        {
            if(mute||distance>108f){Stop();return;}
            if(hold)
            {
                if(playing&&!paused){foreach(var src in loops)src.Pause();paused=true;}
                return;
            }
            if(!playing)
            {
                double cue=AudioSettings.dspTime+.051;
                foreach(var src in loops){src.volume=0;src.PlayScheduled(cue);}
                playing=true;
            }
            else if(paused){foreach(var src in loops)src.UnPause();paused=false;}
            float target=ended||car.Finished?980:car.Rpm;
            rpm=Mathf.Lerp(rpm,target,1-Mathf.Exp(-dt*26f));
            float desired=mixLevel*Mathf.InverseLerp(100,49,distance)*(ended?.17f:.217f+.12f*car.AppliedThrottle);
            level=Mathf.Lerp(level,desired,1-Mathf.Exp(-dt*13));
            int i=0;
            while(i<bands.Length-2&&rpm>bands[i+1])i++;
            float mix=Mathf.InverseLerp(bands[i],bands[i+1],rpm)*Mathf.PI*.5f;
            for(int j=0;j<bands.Length;j++)
            {
                loops[j].volume=level*(j==i?Mathf.Cos(mix):j==i+1?Mathf.Sin(mix):0);
                loops[j].pitch=Mathf.Clamp(.948f*rpm/bands[j],.5f,1.85f);
            }
            loops[6].volume=level*rain*.493f*Mathf.InverseLerp(2f,25f,Mathf.Abs(speed));
            loops[6].pitch=.82f+Mathf.Clamp01(Mathf.Abs(speed)/32f)*.31f;
        }
    }
}
