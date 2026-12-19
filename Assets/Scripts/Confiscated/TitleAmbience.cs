using UnityEngine;
namespace Confiscated
{
    /// <summary>
    /// Full game only: a calm morning outside the school while the title screen is up (Resources/Audio/TitleMorningAmbience,
    /// a seamless loop under the title music), and the school bell as the day begins (Resources/Audio/SchoolDayBell).
    /// The morning fades out as the camera goes in through the window. Started by <see cref="SchoolTitleMenu"/>.
    /// </summary>
    public sealed class TitleAmbience : MonoBehaviour
    {
        const float Level=.6f,FadeIn=1.5f,FadeOut=2.5f,BellLevel=.8f;
        static TitleAmbience current;
        AudioSource morning,bell;bool leaving;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()=>current=null;

        /// <summary>The title screen is showing.</summary>
        public static void Begin()
        {
            if(DemoBuild.On||current!=null)return;
            var go=new GameObject("Title ambience");current=go.AddComponent<TitleAmbience>();
            current.morning=SchoolAudio.Create(go,SchoolAudio.Channel.Effects);current.morning.loop=true;current.morning.spatialBlend=0;
            current.morning.volume=0;current.morning.priority=160;
            current.morning.clip=Resources.Load<AudioClip>("Audio/TitleMorningAmbience");
            if(current.morning.clip!=null)current.morning.Play();
            current.bell=SchoolAudio.Create(go,SchoolAudio.Channel.Effects);current.bell.loop=false;current.bell.spatialBlend=0;
        }
        /// <summary>The introduction is over and the school day starts: the bell goes and the morning fades away.</summary>
        public static void DayStarts()
        {
            if(current==null)return;
            current.leaving=true;
            var ring=Resources.Load<AudioClip>("Audio/SchoolDayBell");
            if(ring!=null)current.bell.PlayOneShot(ring,BellLevel);
        }
        void Update()
        {
            // The title screen holds the clock at zero, so this runs on real time.
            float step=Time.unscaledDeltaTime*Level/(leaving?FadeOut:FadeIn);
            morning.volume=Mathf.MoveTowards(morning.volume,leaving?0:Level,step);
            if(leaving&&morning.volume<=0&&!bell.isPlaying)Destroy(gameObject);
        }
        void OnDestroy(){if(current==this)current=null;}
    }
}
