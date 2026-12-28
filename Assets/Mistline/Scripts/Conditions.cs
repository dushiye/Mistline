using System;
using System.IO;
using UnityEngine;

namespace Mistline
{
    public enum GamePhase { Loading, Start, Countdown, Drive, Pause, Photo, Finish, Playback, Lookout, DuelEntry, FieldEntry, Garage }
    public sealed class Conditions
    {
        public static readonly string[] Id = {"rain","mist","dry"};
        public static readonly string[] Title = {"山雨","薄雾","干地"};
        public static readonly string[] Detail = {"持续降雨  /  湿滑","雨雾交织  /  半湿","雨歇  /  高抓地"};
        public static readonly string[] QualityTitle = {"流畅","均衡","摄影"};
        public static readonly float[] Surface = {1f,.5f,0f};
        public static readonly float[] Intensity = {.78f,.3f,0f};
        public int Index {get; private set;}
        public string Label => Title[Index];
        public float Wet => Surface[Index];
        public float Rain => Intensity[Index];
        public Conditions(int i=0){Index=Mathf.Clamp(i,0,2);}
        public void Cycle(){Index=(Index+1)%Surface.Length;}
        public static string SaveRoot
        {
            get
            {
                #if UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
                return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Library","Application Support","Mistline");
                #else
                return Application.persistentDataPath;
                #endif
            }
        }
        public string ForVehicle(bool bayan,VehicleSpec spec,string root)
        {
            if(string.IsNullOrEmpty(root))return null;
            // Keep both legacy paths byte-for-byte. A new car can never replace
            // the original replay, even on the same stage in the same weather.
            string times=Path.Combine(root,"Times");
            if(spec==VehicleSpec.Aster)
                return bayan?Path.Combine(times,"bayan",Id[Index]):Path.Combine(times,Id[Index]);
            return Path.Combine(times,"cars",spec.Id,bayan?"bayan":"wuling",Id[Index]);
        }
    }
}
