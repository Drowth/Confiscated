using System;
using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Confiscated
{
    /// <summary>
    /// Restart, retry and return to title load through here: a quick fade to black, the scene loads in the background, then it fades back in.
    /// The reload's hitch lands on a black screen instead of freezing the last frame. The demo keeps its plain synchronous load.
    /// </summary>
    public class SceneFader : MonoBehaviour
    {
        const float Out=.22f,In=.4f;
        static SceneFader inst;
        CanvasGroup group;
        /// <summary>True from the start of the fade out until the new scene is up; callers ignore restart and pause input meanwhile.</summary>
        public static bool Busy{get;private set;}

        public static void Load(int buildIndex)=>Go(()=>SceneManager.LoadSceneAsync(buildIndex),()=>SceneManager.LoadScene(buildIndex));
        public static void Load(string scene)=>Go(()=>SceneManager.LoadSceneAsync(scene),()=>SceneManager.LoadScene(scene));

        static void Go(Func<AsyncOperation> load,Action plain)
        {
            if(DemoBuild.On){plain();return;}
            if(Busy)return;
            if(inst==null)Build();
            inst.StopAllCoroutines();inst.StartCoroutine(inst.Run(load));
        }
        static void Build()
        {
            var go=new GameObject("Scene Fader");DontDestroyOnLoad(go);
            inst=go.AddComponent<SceneFader>();
            var canvas=go.AddComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=32767;
            go.AddComponent<GraphicRaycaster>();
            inst.group=go.AddComponent<CanvasGroup>();inst.group.alpha=0;inst.group.blocksRaycasts=false;
            var img=new GameObject("Black").AddComponent<Image>();img.transform.SetParent(go.transform,false);img.color=Color.black;
            var rt=img.rectTransform;rt.anchorMin=Vector2.zero;rt.anchorMax=Vector2.one;rt.offsetMin=rt.offsetMax=Vector2.zero;
        }
        // A hitch frame has a huge delta; clamping it keeps the fade from jumping straight to the end.
        static float Step=>Mathf.Min(Time.unscaledDeltaTime,1f/30f);

        IEnumerator Run(Func<AsyncOperation> load)
        {
            Busy=true;group.blocksRaycasts=true;
            // Freeze the old scene under the fade so nothing (a catch, a bark) can fire in its last moments. GameManager.Awake restarts the clock.
            Time.timeScale=0;
            float vol=AudioListener.volume;
            for(float t=group.alpha*Out;t<Out;t+=Step){float k=t/Out;group.alpha=k;AudioListener.volume=vol*(1-k);yield return null;}
            group.alpha=1;AudioListener.volume=0;
            yield return null;
            var op=load();
            while(op!=null&&!op.isDone)yield return null;
            AudioListener.volume=vol;Busy=false;
            if(GameManager.Instance==null)Time.timeScale=1;
            // Two frames for the new scene's Start and retry setup to settle before it is shown.
            yield return null;yield return null;
            group.blocksRaycasts=false;
            for(float t=0;t<In;t+=Step){group.alpha=1-t/In;yield return null;}
            group.alpha=0;
        }
    }
}
