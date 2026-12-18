using System.Collections.Generic;
using UnityEngine;

namespace Confiscated
{
    /// <summary>
    /// Which of the picture voices (<see cref="CopycatPictureWhisper"/>) Smith has ever heard. Kept between runs and
    /// modes, like the endings. Hearing every one is what earns the way into the reflection room (<see cref="IsolationRoom"/>).
    /// </summary>
    public static class CopycatMemories
    {
        const string Prefix="Confiscated.Memory.v1.";
        static readonly HashSet<string> all=new();
        static bool counted;static int heard=-1;
        public static int Total{get{Count();return all.Count;}}
        public static int HeardCount{get{Count();if(heard<0&&counted){heard=0;foreach(var id in all)if(Known(id))heard++;}return Mathf.Max(heard,0);}}
        /// <summary>Every voice in the school has been heard at least once. Never true in the demo.</summary>
        public static bool Complete=>!DemoBuild.On&&Total>0&&HeardCount>=Total;
        public static bool Known(string id)=>PlayerPrefs.GetInt(Prefix+id,0)==1;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset(){all.Clear();counted=false;heard=-1;}

        /// <summary>The pictures are part of the scene, so the full set is whatever it holds.</summary>
        static void Count()
        {
            if(counted)return;
            var pictures=Object.FindObjectsByType<CopycatPictureWhisper>(FindObjectsInactive.Include,FindObjectsSortMode.None);
            if(pictures.Length==0)return;
            foreach(var picture in pictures)
                if(picture.clips!=null)foreach(var clip in picture.clips)if(clip!=null)all.Add(clip.name);
            counted=true;
        }

        /// <summary>Called as a voice starts. The last new one tells Smith where to go.</summary>
        public static void Hear(AudioClip clip)
        {
            if(clip==null||DemoBuild.On||Known(clip.name))return;
            bool was=Complete;
            PlayerPrefs.SetInt(Prefix+clip.name,1);PlayerPrefs.Save();heard=-1;
            if(!was&&Complete)
                PlayerThoughts.Instance?.Think(SchoolGameMode.Dark?"She was telling me where she is. The boarded-up door.":"That's all of them. She's still here somewhere... where it's dark.");
        }

        public static void HearAll(){Count();foreach(var id in all)PlayerPrefs.SetInt(Prefix+id,1);PlayerPrefs.Save();heard=-1;}
        public static void Forget(){Count();foreach(var id in all)PlayerPrefs.DeleteKey(Prefix+id);PlayerPrefs.Save();heard=-1;}
    }
}
