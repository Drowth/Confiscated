using UnityEngine;
namespace Confiscated
{
    /// <summary>
    /// What the windows look out on while the power is off (Dark Mode, a Twitch outage): a moonlit garden under a starry sky.
    /// The drawn scenery keeps its own cutout shader and is dimmed to moonlight there (the torch still lights it), instead of
    /// being swapped for a lit copy, and the sky stays the pencil sky with its stars and moon. Full game only.
    /// </summary>
    public static class NightOutside
    {
        static readonly int MoonlitId=Shader.PropertyToID("_OutdoorMoonlit");
        static int users;
        public static bool On=>!DemoBuild.On;
        /// <summary>True for outdoor artwork that lights itself at night, so a blackout must leave its material alone.</summary>
        public static bool Keeps(Material m)=>On&&m!=null&&m.shader.name=="Confiscated/Pencil Scenery";
        public static void Begin(){if(!On)return;users++;Shader.SetGlobalFloat(MoonlitId,1);}
        public static void End(){if(!On)return;users=Mathf.Max(0,users-1);if(users==0)Shader.SetGlobalFloat(MoonlitId,0);}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()
        {
            Clear();
            // A scene reload can drop a blackout without ending it: every scene starts in daylight.
            UnityEngine.SceneManagement.SceneManager.sceneLoaded-=Loaded;UnityEngine.SceneManagement.SceneManager.sceneLoaded+=Loaded;
        }
        static void Loaded(UnityEngine.SceneManagement.Scene scene,UnityEngine.SceneManagement.LoadSceneMode mode){if(mode==UnityEngine.SceneManagement.LoadSceneMode.Single)Clear();}
        static void Clear(){users=0;Shader.SetGlobalFloat(MoonlitId,0);}
    }
}
