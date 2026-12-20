using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Confiscated
{
    /// <summary>
    /// The last diary page: four panels shown after the first escape, before the results. Same paper, captions and
    /// controls as <see cref="OpeningDiaryComic"/>, without its 3D memory stage. The fourth panel is the hook: a drawing
    /// in Smith's bag that Smith did not put there.
    /// </summary>
    public sealed class ClosingDiaryComic : MonoBehaviour
    {
        static readonly string[] Lines =
        {
            "Yo-yo. Game. Skateboard. Robot. Phone. That's all five!",
            "He'll be counting his keys all night.",
            "Everything back where it belongs.",
            "Except this. I didn't pack this."
        };
        static readonly float[] Seconds = { 3.8f, 3.8f, 3.8f, 6f };
        static readonly Color Paper = new Color(.95f,.91f,.77f), Ink = new Color(.07f,.09f,.13f);
        const string SeenKey="Confiscated.ClosingDiary.v1.Seen";
        /// <summary>Shown once: after that an escape goes straight to the results, as speed runs need.</summary>
        public static bool Due=>!DemoBuild.On&&PlayerPrefs.GetInt(SeenKey,0)==0;

        /// <summary>False (and <paramref name="finished"/> is not called) when there is nothing to show.</summary>
        public static bool Show(Action finished)
        {
            if(!Due)return false;
            var art=Resources.Load<Texture2D>("Art/ClosingDiaryComic");
            if(art==null)return false;
            PlayerPrefs.SetInt(SeenKey,1);PlayerPrefs.Save();
            var go=new GameObject("Closing diary cutscene",typeof(ClosingDiaryComic));
            go.GetComponent<ClosingDiaryComic>().Begin(art,finished);
            return true;
        }

        Action finished;
        CanvasGroup group;
        Canvas canvas;
        readonly List<Canvas> hiddenCanvases=new();
        RectTransform page, frame;
        Image[] covers;
        Text caption, progress;
        OpeningDiaryMusic music;
        float oldTime, startedAt, beatAt, skipHeld;
        bool ending;
        int beat;

        void Begin(Texture2D art,Action callback)
        {
            finished=callback;oldTime=Time.timeScale;Time.timeScale=0;
            Showing=true;
            Build(art);music=OpeningDiaryMusic.Play(transform);
            HideOtherCanvases();
            beat=0;startedAt=beatAt=Time.unscaledTime;SetBeat();
        }

        void Build(Texture2D art)
        {
            var root=new GameObject("Diary canvas",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster),typeof(CanvasGroup));
            root.transform.SetParent(transform,false);
            canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=30001;
            var scaler=root.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=1f;
            group=root.GetComponent<CanvasGroup>();group.blocksRaycasts=true;group.alpha=0;
            var background=ImageRect("Ink surround",root.transform,Vector2.zero,new Vector2(1920,1080),new Color(.025f,.035f,.045f,1));
            background.rectTransform.anchorMin=Vector2.zero;background.rectTransform.anchorMax=Vector2.one;
            background.rectTransform.offsetMin=background.rectTransform.offsetMax=Vector2.zero;
            Label("DEAR DIARY...",root.transform,new Vector2(0,497),new Vector2(1300,65),50,Paper,TextAnchor.MiddleLeft);
            Label("MASTER SMITH  /  YEAR 6",root.transform,new Vector2(0,458),new Vector2(1300,35),23,new Color(.74f,.7f,.59f),TextAnchor.MiddleRight);
            page=Rect("Getting home",root.transform,new Vector2(0,22),new Vector2(1320,812));
            var sheet=page.gameObject.AddComponent<RawImage>();sheet.texture=art;sheet.raycastTarget=false;
            covers=new Image[4];
            for(int i=0;i<4;i++)
            {
                covers[i]=ImageRect("Unrevealed panel "+(i+1),page,Panel(i),new Vector2(650,396),new Color(.035f,.045f,.06f,.94f));
                covers[i].raycastTarget=false;
            }
            frame=Rect("Current panel ink frame",page,Vector2.zero,new Vector2(650,396));
            var border=frame.gameObject.AddComponent<SketchBorder>();border.color=new Color(.84f,.47f,.19f);border.raycastTarget=false;
            var note=ImageRect("Diary sentence",root.transform,new Vector2(0,-445),new Vector2(1370,122),Paper);
            note.raycastTarget=false;
            var noteBorder=Rect("Pencil edge",note.transform,Vector2.zero,new Vector2(1370,122)).gameObject.AddComponent<SketchBorder>();
            noteBorder.color=Ink;noteBorder.raycastTarget=false;
            caption=Label("",note.transform,Vector2.zero,new Vector2(1260,90),34,Ink,TextAnchor.MiddleLeft);
            progress=Label("",root.transform,new Vector2(-545,-518),new Vector2(300,28),20,Paper,TextAnchor.MiddleLeft);
            Label("SPACE / CLICK: NEXT     HOLD ESC: SKIP",root.transform,new Vector2(355,-518),new Vector2(670,28),20,Paper,TextAnchor.MiddleRight);
        }

        static Vector2 Panel(int i)=>new((i%2==0?-1:1)*330f,(i<2?1:-1)*203f);

        void Update()
        {
            if(ending)return;
            float now=Time.unscaledTime;
            var kb=Keyboard.current;var mouse=Mouse.current;var pad=Gamepad.current;
            bool skip=(kb!=null&&kb.escapeKey.isPressed)||(pad!=null&&pad.buttonEast.isPressed);
            skipHeld=skip?skipHeld+Time.unscaledDeltaTime:0;
            if(skipHeld>.65f){Finish(true);return;}
            bool next=(kb!=null&&(kb.spaceKey.wasPressedThisFrame||kb.enterKey.wasPressedThisFrame))||
                (mouse!=null&&mouse.leftButton.wasPressedThisFrame)||(pad!=null&&pad.buttonSouth.wasPressedThisFrame);
            if(now-beatAt>Hold||(next&&now-beatAt>.35f))
            {
                beat++;
                if(beat==Lines.Length){Finish(next);return;}
                beatAt=now;SetBeat();
            }
            group.alpha=Mathf.Clamp01((now-startedAt)/.35f);
            for(int i=0;i<4;i++)
            {
                var color=covers[i].color;
                color.a=Mathf.MoveTowards(color.a,i<=beat?0f:.94f,Time.unscaledDeltaTime*3f);
                covers[i].color=color;
            }
            frame.anchoredPosition=Panel(beat);
            float pulse=1+.035f*Mathf.Exp(-(now-beatAt)*5);
            frame.localScale=new Vector3(pulse,pulse,1);
        }

        void LateUpdate(){if(!ending)HideOtherCanvases();}

        void HideOtherCanvases()
        {
            foreach(var other in FindObjectsByType<Canvas>(FindObjectsInactive.Include))
                if(other!=canvas&&other.enabled&&other.gameObject.activeInHierarchy&&other.renderMode!=RenderMode.WorldSpace)
                {hiddenCanvases.Add(other);other.enabled=false;}
        }

        float voiced;
        float Hold=>Mathf.Max(Seconds[beat],voiced+.4f);
        void SetBeat(){caption.text=Lines[beat];voiced=SmithVoice.Play("SmithClosing"+(beat+1));progress.text="LAST PAGE  /  "+(beat+1)+" OF 4";}

        /// <summary>True while the diary pages fill the screen: HUD ceremony (the new-objective slip) waits for it.</summary>
        public static bool Showing {get;private set;}
        void OnDestroy(){Showing=false;}
        void Finish(bool skipped=false)
        {
            if(ending)return;ending=true;
            Showing=false;SmithVoice.Stop();
            if(music!=null)music.Release();music=null;
            Time.timeScale=oldTime;
            foreach(var other in hiddenCanvases)if(other!=null)other.enabled=true;
            hiddenCanvases.Clear();
            var callback=finished;finished=null;Destroy(gameObject);callback?.Invoke();
        }

        static RectTransform Rect(string name,Transform parent,Vector2 position,Vector2 size)
        {
            var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(parent,false);
            var rect=go.GetComponent<RectTransform>();rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(.5f,.5f);
            rect.anchoredPosition=position;rect.sizeDelta=size;return rect;
        }
        static Image ImageRect(string name,Transform parent,Vector2 position,Vector2 size,Color color)
        {
            var image=Rect(name,parent,position,size).gameObject.AddComponent<Image>();image.color=color;return image;
        }
        static Text Label(string value,Transform parent,Vector2 position,Vector2 size,int fontSize,Color color,TextAnchor alignment)
        {
            var label=Rect("Ink text",parent,position,size).gameObject.AddComponent<Text>();
            label.font=SchoolTypography.Font;label.fontSize=fontSize;label.color=color;label.alignment=alignment;
            label.text=value;label.raycastTarget=false;label.resizeTextForBestFit=true;label.resizeTextMinSize=fontSize-5;
            label.resizeTextMaxSize=fontSize;return label;
        }
    }
}
