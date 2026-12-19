using UnityEngine;
namespace Confiscated
{
    /// <summary>
    /// Full game only: the school's wall clocks tick. A quiet looping recording (Resources/Audio/ClockTicking) plays from
    /// each clock and is only heard close to it. Put on by name from <see cref="SchoolRunController"/>, so the scene is
    /// not touched; an object named "Ticking clock" anywhere in the scene ticks too.
    /// </summary>
    public static class ClockTicking
    {
        static readonly string[] Clocks={"OfficeClock","Reception - Green Analogue Wall Clock","Clock with no hands","Ticking clock"};
        const float Loudness=.3f,Near=.8f,Far=7f;
        public static void Install()
        {
            if(DemoBuild.On)return;
            var clip=Resources.Load<AudioClip>("Audio/ClockTicking");if(clip==null)return;
            foreach(var name in Clocks)
            {
                var clock=GameObject.Find(name);
                if(clock==null||clock.transform.Find("Clock tick")!=null)continue;
                var go=new GameObject("Clock tick");go.transform.SetParent(clock.transform,false);
                var tick=SchoolAudio.Create(go,SchoolAudio.Channel.Effects);tick.clip=clip;tick.loop=true;tick.volume=Loudness;tick.priority=200;
                tick.spatialBlend=1;tick.dopplerLevel=0;tick.minDistance=Near;tick.maxDistance=Far;tick.rolloffMode=AudioRolloffMode.Linear;
                // Each clock starts somewhere different in the loop, so two in earshot don't tick as one.
                tick.time=Random.Range(0f,Mathf.Max(0,clip.length-.1f));tick.Play();
            }
        }
    }
}
