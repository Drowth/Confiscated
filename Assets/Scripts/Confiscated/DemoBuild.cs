using UnityEngine;

namespace Confiscated
{
    /// <summary>
    /// The Steam demo is this same game built with the CONFISCATED_DEMO define (menu Confiscated/Build/Windows Demo Candidate).
    /// The run stops after <see cref="ItemCap"/> belongings on a wishlist card. It plays like the full game (hotbar, ball, RC car and vent,
    /// Maggie, the voices) but Dark Mode, the library, the satchel and the REMEMBERED ending, the Copycat's memories, the closing diary,
    /// the X-ray specs vote, achievements and leaderboards stay in the full game.
    /// </summary>
    public static class DemoBuild
    {
#if CONFISCATED_DEMO
        public static bool On=>true;
#else
        public static bool On=>false;
#endif
        public const int ItemCap=2;
        /// <summary>The demo's own Steamworks app id (Confiscated! Demo). 0 would skip the relaunch-through-Steam check.</summary>
        public const uint AppId=5544810;
        /// <summary>Opens the full game's page in the Steam client, where the player is already signed in to wishlist.</summary>
        public static void OpenStore()=>Application.OpenURL("steam://store/"+SteamLeaderboard.AppId);
    }
#if UNITY_EDITOR && CONFISCATED_DEMO
    /// <summary>Editor only: a corner label while playing the demo in the editor, so a stray demo-mode tick can't pass for the full game.</summary>
    sealed class DemoModeLabel : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Show(){var go=new GameObject("Demo mode label (editor only)");go.hideFlags=HideFlags.DontSave;DontDestroyOnLoad(go);go.AddComponent<DemoModeLabel>();}
        void OnGUI(){GUI.color=new Color(1,.85f,.2f);GUI.Label(new Rect(8,Screen.height-24,420,22),"DEMO MODE (editor): item cap on; library, Dark Mode and secret ending off");}
    }
#endif
}
