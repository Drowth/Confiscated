using System.Collections.Generic;
using UnityEngine;
namespace Confiscated
{
    /// <summary>
    /// Smith's inner voice: one 2D source for his diary captions, his thoughts and the odd thing he says aloud. A line
    /// plays only if its recording is in Resources/Audio (the names are listed in Docs/SmithVoice.md); without one the
    /// text stands on its own, as it always has. Full game only, so the demo is left as it shipped.
    /// </summary>
    public static class SmithVoice
    {
        /// <summary>The thought, word for word, to its recording. Change both together.</summary>
        static readonly Dictionary<string,string> thoughts=new()
        {
            [PlayerThoughts.NoTorch]="SmithNoTorch",
            [PlayerThoughts.Legend]="SmithLegend",
            [CopycatLine]="SmithSomeoneElse",
            [MaggieLine]="SmithMaggie",
            [StuffLine]="SmithStuff",
            [NameTagLine]="SmithNameTag",
        };
        public const string CopycatLine="Someone else is in here... Who is she? She's hiding in the shelves?";
        public const string MaggieLine="That's Maggie. She nicks anything she can reach. Run, or give her something else to look at.";
        public const string StuffLine="She's got my stuff! Hit her with a ball and she'll drop it.";
        public const string NameTagLine="There's a name tag, but it's thick with dust. I know where this belongs.";
        static AudioSource source;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){source=null;}

        /// <summary>Plays Resources/Audio/&lt;clipName&gt; and returns its length, or 0 when it hasn't been recorded.</summary>
        public static float Play(string clipName)
        {
            if(DemoBuild.On||string.IsNullOrEmpty(clipName))return 0;
            var clip=Resources.Load<AudioClip>("Audio/"+clipName);if(clip==null)return 0;
            if(source==null)
            {
                var go=new GameObject("Smith's voice");Object.DontDestroyOnLoad(go);
                source=SchoolAudio.Create(go,SchoolAudio.Channel.Voice);source.playOnAwake=false;source.loop=false;source.spatialBlend=0;
                source.ignoreListenerPause=true;
            }
            source.Stop();source.clip=clip;source.volume=1;source.Play();
            return clip.length;
        }
        /// <summary>The recording for one of his thoughts, if that thought has one.</summary>
        public static float Think(string thought)=>thought!=null&&thoughts.TryGetValue(thought,out var clip)?Play(clip):0;
        public static void Stop(){if(source!=null)source.Stop();}
    }
}
