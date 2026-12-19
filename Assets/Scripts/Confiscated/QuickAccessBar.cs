using UnityEngine;
using UnityEngine.UI;

namespace Confiscated
{
    /// <summary>
    /// Small hotbar, bottom right: a picture square for each usable thing you're carrying (wind-up duck, glue, ball, RC car, sweets),
    /// with its count and key. A square appears the first time the item is picked up and stays for the run, greyed
    /// when used up. What each one is lives in the TAB inventory's tooltips and the codex, not here.
    /// Full game (streamer feedback, 2026-12-09): the torch gets a square too, each key is a drawn key cap sitting on the
    /// square's corner and nudging until the item's first use, and each square is named underneath. The demo keeps the old bar.
    /// Full game (inventory pass, 2026-12-19): the number on a square selects it (ItemHotbar), the selected square stands
    /// proud with an amber edge, and left click uses it. Sweets are spent by themselves, so their square has no number.
    /// </summary>
    public sealed class QuickAccessBar : MonoBehaviour
    {
        PlayerInteractor player;
        ClockworkDecoy decoy;
        GlueDeployer glue;
        PlayerTorch torch;
        BallThrower ball;
        RcCarDriver car;
        ItemHotbar hotbar;
        GameObject root;
        Slot[] slots;
        static readonly Color Paper=new(.94f,.91f,.79f),Ink=new(.08f,.12f,.1f),Lit=new(1f,.9f,.62f),Chalk=new(.93f,.91f,.78f);
        const float Size=78,Gap=10,WideGap=20,CapHeight=34;
        static bool Clear=>!DemoBuild.On;
        enum Kind{Torch,Duck,Glue,Ball,Car,Sweets}
        sealed class Slot{public Kind kind;public string id;public Image panel,picture;public Text count;public RectTransform badge;public SketchBorder edge;public bool had;}
        static readonly Color Pencil=new(.1f,.14f,.12f),Picked=new(.86f,.52f,.12f);
        static ItemHotbar.Item Item(Kind kind)=>kind switch
        {
            Kind.Duck=>ItemHotbar.Item.Duck,Kind.Glue=>ItemHotbar.Item.Glue,Kind.Ball=>ItemHotbar.Item.Ball,Kind.Car=>ItemHotbar.Item.Car,Kind.Torch=>ItemHotbar.Item.Torch,_=>ItemHotbar.Item.None
        };

        void Awake(){player=GetComponent<PlayerInteractor>();}
        void Update()
        {
            var game=GameManager.Instance;
            bool visible=game!=null&&game.IsPlaying&&!player.InputLocked&&!ComicDialogue.IsActive&&Cursor.lockState==CursorLockMode.Locked;
            if(root==null&&visible&&HudController.Instance!=null)Build();
            if(root!=null)root.SetActive(visible);
            if(!visible||root==null)return;
            if(decoy==null)decoy=GetComponent<ClockworkDecoy>();
            if(glue==null)glue=GetComponent<GlueDeployer>();
            if(torch==null)torch=GetComponent<PlayerTorch>();
            if(ball==null)ball=GetComponent<BallThrower>();
            if(car==null)car=GetComponent<RcCarDriver>();
            if(hotbar==null)hotbar=ItemHotbar.On(this);
            var sweets=GetComponent<Sweets>();
            // Shown squares pack against the right edge, in their usual order.
            float x=0;
            for(int i=slots.Length-1;i>=0;i--)
            {
                var s=slots[i];int n=Amount(s.kind,sweets);s.had|=n>0;
                if(s.panel.gameObject.activeSelf!=s.had)s.panel.gameObject.SetActive(s.had);
                if(!s.had)continue;
                bool picked=hotbar!=null&&s.kind!=Kind.Sweets&&hotbar.IsSelected(Item(s.kind));
                s.panel.rectTransform.anchoredPosition=new Vector2(x,picked?14:0);x-=Size+(Clear?WideGap:Gap);
                if(Clear){s.edge.color=picked?Picked:Pencil;s.panel.rectTransform.localScale=Vector3.one*(picked?1.1f:1);}
                if(s.picture.sprite==null){s.picture.sprite=ItemCatalogue.Get(s.id)?.picture;s.picture.enabled=s.picture.sprite!=null;}
                s.picture.color=n>0?Color.white:new Color(1,1,1,.3f);
                bool lit=s.kind==Kind.Torch&&torch!=null&&torch.IsOn;
                var face=lit?Lit:Paper;s.panel.color=new Color(face.r,face.g,face.b,n>0?.92f:.5f);
                s.count.text=s.kind==Kind.Torch?(n==0||(Clear&&!torch.InHand)?"":lit?"ON":torch.Flat?"FLAT":"OFF"):n>1?"x"+n:n==0?"0":"";
                if(s.badge!=null)
                {
                    // Nudge the key until the player has used the item once.
                    var action=Action(s.kind);bool nudge=n>0&&action.HasValue&&!ContextualControlHints.Learned(action.Value);
                    s.badge.localScale=Vector3.one*(nudge?1+.12f*Mathf.Abs(Mathf.Sin(Time.unscaledTime*4)):1);
                }
            }
        }
        int Amount(Kind kind,Sweets sweets)=>kind switch
        {
            Kind.Torch=>torch!=null&&torch.HasTorch?1:0,
            Kind.Duck=>decoy!=null?decoy.Charges:0,
            Kind.Glue=>glue!=null?glue.Charges:0,
            Kind.Ball=>ball!=null?ball.Charges:0,
            Kind.Car=>car!=null?car.Charges:0,
            _=>sweets!=null?sweets.Count:0
        };
        static ContextualControlHints.Action? Action(Kind kind)=>kind switch
        {
            Kind.Torch=>ContextualControlHints.Action.Torch,Kind.Duck=>ContextualControlHints.Action.Toy,Kind.Glue=>ContextualControlHints.Action.Glue,
            Kind.Ball=>ContextualControlHints.Action.Ball,Kind.Car=>ContextualControlHints.Action.Car,_=>null
        };
        void Build()
        {
            var parent=HudController.Instance.GetComponentInParent<Canvas>().transform;
            root=new GameObject("Quick access tools",typeof(RectTransform));root.transform.SetParent(parent,false);
            var rect=root.GetComponent<RectTransform>();rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.right;rect.anchoredPosition=new Vector2(-24,Clear?52:24);rect.sizeDelta=new Vector2(Size,Size);
            // Left to right in number order, so the wheel walks the bar the way it reads.
            if(Clear)slots=new[]{Square(Kind.Duck,Items.Duck,"1","DUCK"),Square(Kind.Glue,Items.Glue,"2","GLUE"),Square(Kind.Ball,Items.Ball,"3","BALL"),
                Square(Kind.Car,Items.RcCar,"4","RC CAR"),Square(Kind.Torch,Items.Torch,"5","TORCH"),Square(Kind.Sweets,Items.Sweets,null,"SWEETS")};
            else slots=new[]{Square(Kind.Duck,Items.Duck,"1",null),Square(Kind.Glue,Items.Glue,"2",null),Square(Kind.Sweets,Items.Sweets,null,null)};
        }
        Slot Square(Kind kind,string id,string key,string name)
        {
            var s=new Slot{kind=kind,id=id};
            var go=new GameObject(id,typeof(RectTransform),typeof(Image));go.transform.SetParent(root.transform,false);
            var rect=go.GetComponent<RectTransform>();rect.anchorMin=rect.anchorMax=rect.pivot=Vector2.right;rect.sizeDelta=new Vector2(Size,Size);
            s.panel=go.GetComponent<Image>();s.panel.raycastTarget=false;
            var edge=new GameObject("Pencil edge",typeof(RectTransform),typeof(SketchBorder));edge.transform.SetParent(go.transform,false);
            Stretch(edge.GetComponent<RectTransform>(),0);s.edge=edge.GetComponent<SketchBorder>();s.edge.raycastTarget=false;s.edge.color=Pencil;
            var art=new GameObject("Picture",typeof(RectTransform),typeof(Image));art.transform.SetParent(go.transform,false);
            Stretch(art.GetComponent<RectTransform>(),9);s.picture=art.GetComponent<Image>();s.picture.preserveAspect=true;s.picture.raycastTarget=false;
            s.count=Label(go.transform,new Vector2(1,0),new Vector2(-6,4),20,TextAnchor.LowerRight);
            if(Clear)
            {
                if(key!=null)s.badge=Badge(go.transform,key);
                var label=Label(go.transform,new Vector2(.5f,0),new Vector2(0,-4),20,TextAnchor.UpperCenter);
                label.rectTransform.pivot=new Vector2(.5f,1);label.rectTransform.sizeDelta=new Vector2(Size+WideGap,24);label.text=name;label.color=Chalk;
                var outline=label.gameObject.AddComponent<Outline>();outline.effectColor=new Color(0,0,0,.85f);outline.effectDistance=new Vector2(1.5f,-1.5f);
            }
            else if(key!=null)Label(go.transform,new Vector2(0,1),new Vector2(6,-4),18,TextAnchor.UpperLeft).text=key;
            go.SetActive(false);
            return s;
        }
        /// <summary>The item's key caps, perched over the square's top-left corner.</summary>
        static RectTransform Badge(Transform square,string keys)
        {
            var row=new GameObject("Key caps",typeof(RectTransform),typeof(HorizontalLayoutGroup),typeof(ContentSizeFitter)).GetComponent<RectTransform>();row.SetParent(square,false);
            row.anchorMin=row.anchorMax=new Vector2(0,1);row.pivot=new Vector2(0,0);row.anchoredPosition=new Vector2(-10,-14);
            var layout=row.GetComponent<HorizontalLayoutGroup>();layout.spacing=2;layout.childAlignment=TextAnchor.LowerLeft;
            layout.childControlWidth=layout.childControlHeight=true;layout.childForceExpandWidth=layout.childForceExpandHeight=false;
            var fit=row.GetComponent<ContentSizeFitter>();fit.horizontalFit=fit.verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            foreach(var key in keys.Split(' '))if(KeyCapHints.Cap(row,key,CapHeight)==null)
            {
                var t=Label(row,Vector2.zero,Vector2.zero,18,TextAnchor.MiddleCenter);t.text=key;
            }
            return row;
        }
        static Text Label(Transform parent,Vector2 corner,Vector2 offset,int size,TextAnchor align)
        {
            var go=new GameObject("Label",typeof(RectTransform),typeof(Text));go.transform.SetParent(parent,false);
            var r=go.GetComponent<RectTransform>();r.anchorMin=r.anchorMax=r.pivot=corner;r.anchoredPosition=offset;r.sizeDelta=new Vector2(50,26);
            var t=go.GetComponent<Text>();t.font=SchoolTypography.Font;t.fontSize=size;t.fontStyle=FontStyle.Bold;t.alignment=align;t.color=Ink;t.raycastTarget=false;return t;
        }
        static void Stretch(RectTransform rect,float inset){rect.anchorMin=Vector2.zero;rect.anchorMax=Vector2.one;rect.offsetMin=new Vector2(inset,inset);rect.offsetMax=new Vector2(-inset,-inset);}
        void OnDestroy(){if(root!=null)Destroy(root);}
    }
}
