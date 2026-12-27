using System;
using System.IO;
using UnityEngine;

namespace Mistline
{
    public enum GamePhase { Loading, Start, Countdown, Drive, Pause, Photo, Finish, Playback, Lookout, DuelEntry, FieldEntry }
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
        public string SaveFolder => Path.Combine(SaveRoot,"Times",Id[Index]);
        public string ForCourse(bool bayan) => bayan?Path.Combine(SaveRoot,"Times","bayan",Id[Index]):SaveFolder;
    }
}
