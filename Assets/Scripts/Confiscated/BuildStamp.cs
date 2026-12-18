using UnityEngine;
namespace Confiscated
{
    /// <summary>
    /// Playtest builds only (PlaytestBuild writes Resources/BuildStamp.txt, then removes it): which build this is, bottom-left
    /// for the first seconds and whenever the pause menu is open. Also says when a setting is hiding full-game motion, because
    /// "Camera and VHS effects: off" (F8, kept between builds) removes the head bob. Store, itch and demo builds have no stamp.
    /// </summary>
    sealed class BuildStamp : MonoBehaviour
    {
        const float ShowSeconds=45;
        string stamp;GUIStyle style;ChaseCamera feel;float nextLookup;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Show()
        {
            var text=Resources.Load<TextAsset>("BuildStamp");if(text==null)return;
            var go=new GameObject("Build stamp");DontDestroyOnLoad(go);go.AddComponent<BuildStamp>().stamp=text.text.Trim();
        }
        void OnGUI()
        {
            if(Time.unscaledTime>ShowSeconds&&!PauseMenu.IsOpen)return;
            if(feel==null&&Time.unscaledTime>=nextLookup){nextLookup=Time.unscaledTime+1;feel=FindFirstObjectByType<ChaseCamera>();}
            style??=new GUIStyle(GUI.skin.label){fontSize=Mathf.Max(13,Screen.height/60)};
            string line=stamp+(DemoBuild.On?"  DEMO":"  full game");
            if(feel!=null&&feel.intensity<1)line+=feel.intensity==0?"  camera effects OFF: no head bob (F8)":"  camera effects reduced (F8)";
            var box=new Rect(10,Screen.height-style.fontSize*1.6f-6,Screen.width-20,style.fontSize*1.6f);
            GUI.color=new Color(0,0,0,.8f);GUI.Label(new Rect(box.x+1,box.y+1,box.width,box.height),line,style);
            GUI.color=new Color(1,.9f,.5f);GUI.Label(box,line,style);
        }
    }
}
