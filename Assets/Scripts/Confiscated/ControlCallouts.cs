using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace Confiscated
{
    /// <summary>
    /// Full game only (streamer feedback, 2026-12-09): big key prompts under the crosshair. The first time a usable item
    /// turns up it says which number picks it and what a left click then does, until the player has used it; while the caretaker is chasing it says hold SPACE
    /// to look behind, until the player has done that in two chases. Lives on the player, added by PlayerInventory.
    /// </summary>
    public sealed class ControlCallouts : MonoBehaviour
    {
        const float ItemSeconds=6,CapHeight=52;const int FontSize=34,LookBackLessons=2;
        static readonly Color Chalk=new(.93f,.91f,.78f);
        static readonly bool[] introduced=new bool[5];
        static int lookBackChases;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){System.Array.Clear(introduced,0,introduced.Length);lookBackChases=0;torchLit=false;}

        sealed class Callout{public string keys,text;public ContextualControlHints.Action action;public float left=ItemSeconds;}
        readonly Queue<Callout> queue=new();
        Callout current;string shownKeys,shownText;
        PlayerInteractor player;PlayerTorch torch;ClockworkDecoy decoy;GlueDeployer glue;BallThrower ball;RcCarDriver car;
        RectTransform plate;CanvasGroup group;
        bool chased,lookedThisChase;float fade;
        static bool torchLit;

        void Awake(){player=GetComponent<PlayerInteractor>();}
        void Update()
        {
            var game=GameManager.Instance;
            bool visible=game!=null&&game.IsPlaying&&!player.InputLocked&&!ComicDialogue.IsActive&&!PauseMenu.IsOpen&&Time.timeScale>0&&Cursor.lockState==CursorLockMode.Locked;
            if(plate==null&&visible&&HudController.Instance!=null)Build();
            if(plate==null)return;
            if(torch==null)torch=GetComponent<PlayerTorch>();
            if(decoy==null)decoy=GetComponent<ClockworkDecoy>();
            if(glue==null)glue=GetComponent<GlueDeployer>();
            if(ball==null)ball=GetComponent<BallThrower>();
            if(car==null)car=GetComponent<RcCarDriver>();
            Introduce(0,torch!=null&&torch.HasTorch,"5","picks your torch. Left click switches it on and off",ContextualControlHints.Action.Torch);
            Introduce(1,decoy!=null&&decoy.Charges>0,"1","picks the wind-up duck. Left click drops it, and its quacking draws the caretaker away",ContextualControlHints.Action.Toy);
            Introduce(2,glue!=null&&glue.Charges>0,"2","picks the glue. Left click glues the corridor behind you",ContextualControlHints.Action.Glue);
            Introduce(3,ball!=null&&ball.Charges>0,"3","picks the ball. Left click throws it, and he'll chase it wherever it bounces",ContextualControlHints.Action.Ball);
            Introduce(4,car!=null&&car.Charges>0,"4","picks the RC car. Left click drives it. He'll follow it, but you're left standing there",ContextualControlHints.Action.Car);

            // Look back: every chase until the player has used it in two of them.
            var run=SchoolRunController.Instance;
            bool chasing=run!=null&&run.RoundStarted&&run.caretaker!=null&&run.caretaker.Current==CaretakerAI.State.Chase;
            if(chasing&&visible&&Keyboard.current!=null&&Keyboard.current.spaceKey.isPressed)lookedThisChase=true;
            if(!chasing&&chased){if(lookedThisChase)lookBackChases++;lookedThisChase=false;}
            chased=chasing;
            string keys=null,text=null;
            if(chasing&&!lookedThisChase&&lookBackChases<LookBackLessons){keys="SPACE";text="hold to look behind you";}
            else
            {
                while(current==null||current.left<=0||ContextualControlHints.Learned(current.action))
                {
                    if(queue.Count==0){current=null;break;}
                    current=queue.Dequeue();
                }
                if(current!=null){keys=current.keys;text=current.text;if(visible)current.left-=Time.deltaTime;}
                // Holding the torch but never had it on: say how, until it's been switched on once.
                torchLit|=torch!=null&&torch.IsOn;
                if(current==null&&!torchLit&&torch!=null&&torch.InHand&&!torch.Flat){keys="LMB";text="switch your torch on";}
            }
            if(keys!=null&&(keys!=shownKeys||text!=shownText))Show(keys,text);
            float target=visible&&keys!=null?1:0;
            float pulse=target>0&&keys=="SPACE"?.85f+.15f*Mathf.Abs(Mathf.Sin(Time.time*5)):1;
            fade=Mathf.MoveTowards(fade,target,Time.unscaledDeltaTime*4);group.alpha=fade*pulse;
            plate.gameObject.SetActive(fade>0);
        }
        void Introduce(int i,bool have,string keys,string text,ContextualControlHints.Action action)
        {
            if(introduced[i]||!have)return;
            introduced[i]=true;
            if(!ContextualControlHints.Learned(action))queue.Enqueue(new Callout{keys=keys,text=text,action=action});
        }
        void Build()
        {
            var parent=HudController.Instance.GetComponentInParent<Canvas>().transform;
            var go=new GameObject("Control callout",typeof(RectTransform),typeof(Canvas),typeof(CanvasGroup),typeof(Image),typeof(HorizontalLayoutGroup),typeof(ContentSizeFitter));
            go.transform.SetParent(parent,false);
            var canvas=go.GetComponent<Canvas>();canvas.overrideSorting=true;canvas.sortingOrder=11;
            plate=go.GetComponent<RectTransform>();plate.anchorMin=plate.anchorMax=plate.pivot=new Vector2(.5f,.5f);plate.anchoredPosition=new Vector2(0,-190);
            var image=go.GetComponent<Image>();image.color=new Color(.05f,.07f,.06f,.62f);image.raycastTarget=false;
            var layout=go.GetComponent<HorizontalLayoutGroup>();layout.padding=new RectOffset(22,22,12,12);layout.childAlignment=TextAnchor.MiddleCenter;
            layout.childControlWidth=layout.childControlHeight=true;layout.childForceExpandWidth=layout.childForceExpandHeight=false;
            var fit=go.GetComponent<ContentSizeFitter>();fit.horizontalFit=fit.verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            var edge=new GameObject("Chalk edge",typeof(RectTransform),typeof(SketchBorder),typeof(LayoutElement));edge.transform.SetParent(go.transform,false);
            edge.GetComponent<LayoutElement>().ignoreLayout=true;var er=edge.GetComponent<RectTransform>();er.anchorMin=Vector2.zero;er.anchorMax=Vector2.one;er.offsetMin=er.offsetMax=Vector2.zero;
            var border=edge.GetComponent<SketchBorder>();border.color=Chalk;border.raycastTarget=false;
            group=go.GetComponent<CanvasGroup>();group.alpha=0;group.blocksRaycasts=group.interactable=false;
            go.SetActive(false);
        }
        void Show(string keys,string text)
        {
            shownKeys=keys;shownText=text;
            for(int i=plate.childCount-1;i>=0;i--){var child=plate.GetChild(i);if(child.name!="Chalk edge")Destroy(child.gameObject);}
            var row=KeyCapHints.Row(plate,CapHeight,FontSize,Chalk,(keys,text));
            foreach(var t in row.GetComponentsInChildren<Text>()){if(t.name=="Letter")continue;var o=t.gameObject.AddComponent<Outline>();o.effectColor=new Color(0,0,0,.8f);o.effectDistance=new Vector2(1.5f,-1.5f);}
        }
        void OnDestroy(){if(plate!=null)Destroy(plate.gameObject);}
    }
}
