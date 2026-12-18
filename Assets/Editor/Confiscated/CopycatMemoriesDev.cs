using UnityEditor;
using UnityEngine;
namespace Confiscated.EditorTools
{
    /// <summary>Dev shortcuts for the reflection room's unlock: run in Play mode in the school scene (the pictures are counted from it).</summary>
    public static class CopycatMemoriesDev
    {
        [MenuItem("Confiscated/Dark Mode/Dev: Hear All Copycat Memories")] static void HearAll(){CopycatMemories.HearAll();Report();}
        [MenuItem("Confiscated/Dark Mode/Dev: Forget Copycat Memories")] static void Forget(){CopycatMemories.Forget();Report();}
        static void Report()=>Debug.Log("[CopycatMemories] "+CopycatMemories.HeardCount+" of "+CopycatMemories.Total+" heard"+(CopycatMemories.Total==0?" (no pictures found: open SchoolLayout first)":""));
    }
}
