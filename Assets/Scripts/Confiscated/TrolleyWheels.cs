using UnityEngine;
namespace Confiscated
{
    /// <summary>
    /// Full game only: the dinner lady's trolley is heard rolling. A looping wheel recording (Resources/Audio/DinnerTrolleyWheels)
    /// plays from the trolley while it is actually moving, a little faster and louder when she is pushing hard, and
    /// fades out when it stops. Running into the player plays a crash (DinnerTrolleyCrash). Added by <see cref="DinnerTrolleyPatrol"/> at Start, so the scene is not touched.
    /// </summary>
    public sealed class TrolleyWheels : MonoBehaviour
    {
        const float FullSpeed=2.7f,Loudness=.8f;
        AudioSource wheels;Vector3 last;float level;
        /// <summary>The trolley running into the player: the recorded crash (Resources/Audio/DinnerTrolleyCrash), if there is one.</summary>
        public static void Crash(Vector3 at)
        {
            var clip=Resources.Load<AudioClip>("Audio/DinnerTrolleyCrash");
            if(clip!=null)TempAudio.PlayAt(clip,at,1f);
        }
        void Start()
        {
            var clip=Resources.Load<AudioClip>("Audio/DinnerTrolleyWheels");
            if(clip==null){enabled=false;return;}
            wheels=SchoolAudio.Create(gameObject,SchoolAudio.Channel.Effects,true);wheels.clip=clip;wheels.loop=true;wheels.volume=0;
            wheels.spatialBlend=1;wheels.dopplerLevel=0;wheels.minDistance=2.5f;wheels.maxDistance=24;wheels.rolloffMode=AudioRolloffMode.Linear;
            last=transform.position;
        }
        void Update()
        {
            Vector3 moved=transform.position-last;last=transform.position;moved.y=0;
            var game=GameManager.Instance;
            bool live=game!=null&&game.IsPlaying&&!ComicDialogue.IsActive&&Time.timeScale>0&&Time.deltaTime>0;
            // A warp is not a roll.
            float speed=live&&moved.magnitude<1?moved.magnitude/Time.deltaTime:0;
            float want=speed>.15f?Mathf.Lerp(.55f,1,Mathf.InverseLerp(.5f,FullSpeed,speed)):0;
            level=Mathf.MoveTowards(level,want,Time.unscaledDeltaTime*(want>level?5:3));
            wheels.volume=level*Loudness;wheels.pitch=Mathf.Lerp(.9f,1.2f,Mathf.InverseLerp(.5f,FullSpeed,speed));
            if(level>.01f){if(!wheels.isPlaying)wheels.Play();}
            else if(wheels.isPlaying)wheels.Pause();
        }
    }
}
