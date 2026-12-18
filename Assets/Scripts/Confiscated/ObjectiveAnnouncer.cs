using UnityEngine;
using UnityEngine.UI;

namespace Confiscated
{
    /// <summary>
    /// Full game only (playtest feedback, 2026-12-09): a changed objective gets a moment of ceremony. A paper slip stamps in
    /// at the top of the screen with a two-note chime, reads "NEW OBJECTIVE" over the new instruction, then flies into the
    /// top-left objective text, which glows warm for a few seconds. Waits out dialogue and pauses. Added by HudController.
    /// </summary>
    public sealed class ObjectiveAnnouncer : MonoBehaviour
    {
        const float In=.3f,Hold=3.4f,Out=.55f,Glow=3f;
        static readonly Color Ink=new(.08f,.12f,.1f),Red=new(.78f,.27f,.16f),Warm=new(1f,.82f,.34f);
        HudController hud;RectTransform slip;CanvasGroup group;Text line;AudioSource chime;
        string pending;float age=-1,glowLeft;Color restColour;bool haveRest;
        Vector2 home=new(0,-150);

        void Awake(){hud=GetComponent<HudController>();}
        /// <summary>Queue the objective's last line (the instruction; the first may be a belongings counter). A newer one replaces it.</summary>
        public void Announce(string objective)
        {
            var lines=objective.Split('\n');string last=null;
            for(int i=lines.Length-1;i>=0&&string.IsNullOrWhiteSpace(last);i--)last=lines[i].Trim();
            if(string.IsNullOrEmpty(last))return;
            pending=last;
        }
        /// <summary>Drops an objective still waiting to be announced. One already on screen plays out.</summary>
        public void Cancel(){pending=null;}
        void Update()
        {
            var game=GameManager.Instance;
            bool visible=game!=null&&game.IsPlaying&&!ComicDialogue.IsActive&&!PauseMenu.IsOpen&&Time.timeScale>0&&!OpeningDiaryComic.Showing&&!ClosingDiaryComic.Showing;
            if(pending!=null&&visible)Begin();
            if(slip!=null)
            {
                slip.gameObject.SetActive(age>=0&&visible);
                if(age>=0&&visible)Animate();
            }
            Highlight(visible);
        }
        void Begin()
        {
            if(slip==null&&!Build())return;
            line.text=pending;pending=null;age=0;
            if(chime==null){chime=SchoolAudio.Create(gameObject);chime.playOnAwake=false;chime.spatialBlend=0;chime.volume=.55f;}
            chime.PlayOneShot(TempAudio.Objective);
        }
        void Animate()
        {
            age+=Time.unscaledDeltaTime;
            if(age<In)
            {
                // Stamped down: drops in large and tilted, settles with a little overshoot.
                float t=age/In,ease=1-Mathf.Pow(1-t,3);
                slip.anchoredPosition=home;slip.localScale=Vector3.one*Mathf.LerpUnclamped(1.45f,1,ease+.08f*Mathf.Sin(t*Mathf.PI));
                slip.localRotation=Quaternion.Euler(0,0,Mathf.Lerp(-6,-1.5f,ease));group.alpha=Mathf.Clamp01(t*2);
            }
            else if(age<In+Hold)
            {
                slip.anchoredPosition=home;slip.localScale=Vector3.one*(1+.012f*Mathf.Sin((age-In)*3));slip.localRotation=Quaternion.Euler(0,0,-1.5f);group.alpha=1;
            }
            else if(age<In+Hold+Out)
            {
                // Flies off into the objective text it now lives in.
                float t=(age-In-Hold)/Out,ease=t*t;
                slip.anchoredPosition=Vector2.Lerp(home,Target(),ease);slip.localScale=Vector3.one*Mathf.Lerp(1,.3f,ease);
                slip.localRotation=Quaternion.Euler(0,0,Mathf.Lerp(-1.5f,4,ease));group.alpha=1-t*t;
            }
            else{age=-1;slip.gameObject.SetActive(false);glowLeft=Glow;}
        }
        /// <summary>Where the top-left objective text sits, in the slip's parent space.</summary>
        Vector2 Target()
        {
            var text=hud.objectiveText;if(text==null)return home;
            var corners=new Vector3[4];text.rectTransform.GetWorldCorners(corners);
            var parent=(RectTransform)slip.parent;
            var local=(Vector2)parent.InverseTransformPoint((corners[1]+corners[0])*.5f+(corners[2]-corners[1])*.2f);
            // The slip anchors to the top centre of its parent.
            return local-new Vector2(parent.rect.center.x,parent.rect.yMax);
        }
        void Highlight(bool visible)
        {
            var text=hud.objectiveText;if(text==null)return;
            if(!haveRest){restColour=text.color;haveRest=true;}
            if(glowLeft<=0)return;
            if(visible)glowLeft-=Time.unscaledDeltaTime;
            float pulse=glowLeft<=0?0:Mathf.Min(1,glowLeft/.6f)*(.55f+.45f*Mathf.Sin(Time.unscaledTime*6));
            text.color=Color.Lerp(restColour,Warm,pulse);
        }
        bool Build()
        {
            var canvas=hud.GetComponentInParent<Canvas>();if(canvas==null)return false;
            var go=new GameObject("New objective slip",typeof(RectTransform),typeof(Canvas),typeof(CanvasGroup));go.transform.SetParent(canvas.transform,false);
            var c=go.GetComponent<Canvas>();c.overrideSorting=true;c.sortingOrder=12;
            slip=(RectTransform)go.transform;slip.anchorMin=slip.anchorMax=new Vector2(.5f,1);slip.pivot=new Vector2(.5f,.5f);slip.sizeDelta=new Vector2(860,128);slip.anchoredPosition=home;
            group=go.GetComponent<CanvasGroup>();group.blocksRaycasts=group.interactable=false;
            var paper=GameManager.Instance!=null&&GameManager.Instance.lockerUI!=null?GameManager.Instance.lockerUI.slotPaper:null;
            var face=new GameObject("Paper",typeof(RectTransform));face.transform.SetParent(go.transform,false);Stretch((RectTransform)face.transform);
            SchoolPaperStyle.Apply(face,paper).raycastTarget=false;
            var edge=new GameObject("Pencil edge",typeof(RectTransform),typeof(SketchBorder));edge.transform.SetParent(go.transform,false);Stretch((RectTransform)edge.transform);
            var border=edge.GetComponent<SketchBorder>();border.color=Ink;border.raycastTarget=false;
            var header=Label(go.transform,"NEW OBJECTIVE",24,Red,new Vector2(0,-10),new Vector2(800,34));header.rectTransform.anchorMin=header.rectTransform.anchorMax=header.rectTransform.pivot=new Vector2(.5f,1);
            line=Label(go.transform,"",38,Ink,new Vector2(0,-46),new Vector2(820,70));line.rectTransform.anchorMin=line.rectTransform.anchorMax=line.rectTransform.pivot=new Vector2(.5f,1);
            line.resizeTextForBestFit=true;line.resizeTextMinSize=20;line.resizeTextMaxSize=38;line.verticalOverflow=VerticalWrapMode.Truncate;
            go.SetActive(false);return true;
        }
        static Text Label(Transform parent,string value,int size,Color colour,Vector2 position,Vector2 box)
        {
            var go=new GameObject(value.Length>0?value:"Objective",typeof(RectTransform),typeof(Text));go.transform.SetParent(parent,false);
            var r=(RectTransform)go.transform;r.anchoredPosition=position;r.sizeDelta=box;
            var t=go.GetComponent<Text>();t.font=SchoolTypography.Font;t.fontSize=size;t.fontStyle=FontStyle.Bold;t.color=colour;t.text=value;
            t.alignment=TextAnchor.MiddleCenter;t.raycastTarget=false;t.verticalOverflow=VerticalWrapMode.Overflow;return t;
        }
        static void Stretch(RectTransform r){r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;}
        void OnDestroy(){if(slip!=null)Destroy(slip.gameObject);if(hud!=null&&hud.objectiveText!=null&&haveRest)hud.objectiveText.color=restColour;}
    }
}
