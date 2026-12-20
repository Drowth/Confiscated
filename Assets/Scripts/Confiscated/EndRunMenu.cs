using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace Confiscated
{
    /// <summary>
    /// Clickable Play again / Title / Quit buttons under the end-of-run results (caught, escaped and the credits that follow).
    /// Same pencil-on-paper buttons as the pause menu; R and M still work through GameManager. Built on first use on its own canvas,
    /// so scene rebuilds cannot lose it. The demo's row starts with a Wishlist button (W) that opens the full game's Steam page.
    /// </summary>
    public sealed class EndRunMenu : MonoBehaviour
    {
        public static bool Visible=>instance!=null&&instance.root!=null&&instance.root.activeSelf;
        static EndRunMenu instance;
        GameObject root;RectTransform row;Button again;
        float showAt=-1;

        void Awake(){instance=this;}
        void OnDestroy(){if(instance==this)instance=null;}

        /// <summary>rightHalf: the caught layout (portrait left, results right). Otherwise a centred row at the foot of the screen.</summary>
        public void Show(bool rightHalf,float availableAt)
        {
            if(root==null)Build();
            row.anchorMin=rightHalf?new Vector2(.535f,.025f):new Vector2(.25f,.02f);
            row.anchorMax=rightHalf?new Vector2(.965f,.105f):new Vector2(.75f,.1f);
            showAt=Mathf.Max(availableAt,Time.unscaledTime);root.SetActive(false);
        }
        void Update()
        {
            if(showAt<0||Time.unscaledTime<showAt||PauseMenu.IsOpen)return;
            showAt=-1;root.SetActive(true);
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            EventSystem.current?.SetSelectedGameObject(again.gameObject);
        }

        void Build()
        {
            if(EventSystem.current==null&&FindFirstObjectByType<EventSystem>()==null)
            {var e=new GameObject("End menu events",typeof(EventSystem));e.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();}
            root=new GameObject("End of run menu canvas",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));root.transform.SetParent(transform,false);
            var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=1000; // over the HUD and Twitch, under pause and the catch scare
            var scaler=root.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
            row=PauseMenu.Rect("Buttons",root.transform,Vector2.zero,Vector2.one);
            int n=DemoBuild.On?4:3,slot=0;
            if(DemoBuild.On)Make("WISHLIST","W",slot++,n,DemoBuild.OpenStore);
            again=Make("PLAY AGAIN","R / Enter",slot++,n,()=>GameManager.Instance?.Restart());
            Make(DemoBuild.On?"TITLE":"TITLE / GAME MODES","M",slot++,n,()=>GameManager.Instance?.ReturnToTitle());
            Make("QUIT GAME","",slot,n,Quit);
            root.SetActive(false);
        }
        Button Make(string text,string key,int slot,int of,UnityEngine.Events.UnityAction action)
        {
            const float gap=.03f;float w=(1-(of-1)*gap)/of,x=slot*(w+gap);
            var b=PauseMenu.MakeButton(text,row,new Vector2(x,0),new Vector2(x+w,1),action);
            var label=b.GetComponentInChildren<Text>();label.fontSize=of>3?22:25;label.supportRichText=true;
            label.text=key.Length>0?text+"\n<size=17>"+key+"</size>":text;label.lineSpacing=.9f;
            return b;
        }
        static void Quit()
        {
            Time.timeScale=1;PlayerPrefs.Save();
            #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying=false;
            #else
            Application.Quit();
            #endif
        }
    }
}
