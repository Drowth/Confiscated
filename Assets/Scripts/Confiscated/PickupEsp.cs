using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Confiscated
{
    /// <summary>
    /// Chat's "X-ray specs" vote: for a short while every belonging still to be recovered (and the bolt cutters / store key
    /// that unlock one) is marked on screen through the walls, with its name and distance. A marker for something out of
    /// view slides to the screen edge in its direction, so it also works as a compass in the library maze. Full game only.
    /// Drawn on the Twitch canvas and built in code, so the hand-built scene is not touched.
    /// </summary>
    public sealed class PickupEsp : MonoBehaviour
    {
        public static PickupEsp Instance {get;private set;}
        public float Remaining {get;private set;}
        public bool Active=>Remaining>0;
        public int Shown {get;private set;}

        struct Target{public string name;public Vector3 at;public System.Func<bool> wanted;}
        sealed class Marker{public RectTransform root,gem;public Text label;public CanvasGroup group;}
        readonly List<Target> targets=new();
        readonly List<Marker> markers=new();
        Transform canvas;
        static readonly Color Gem=new(.8f,.72f,1f),Lettering=new(.97f,.94f,.83f);
        const float Edge=90;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void ResetStatics()=>Instance=null;
        void Awake()=>Instance=this;
        void OnDestroy(){if(Instance==this)Instance=null;}

        /// <summary>Everything the player still has to fetch right now. Empty in the demo and before the chase round.</summary>
        static void Find(List<Target> into)
        {
            into.Clear();
            var run=SchoolRunController.Instance;
            if(DemoBuild.On||run==null||!run.RoundStarted)return;
            if(run.period!=null&&run.period.phonePickup!=null&&!run.Has(0))
                into.Add(new Target{name="PHONE",at=Centre(run.period.phonePickup.phoneVisual,run.period.phonePickup.transform),wanted=()=>run!=null&&!run.Has(0)});
            if(run.pickups!=null)foreach(var p in run.pickups)
            {
                if(p==null||p.itemId==0||run.Has(p.itemId)||run.Stolen(p.itemId))continue; // a stolen one isn't in its box
                var pickup=p;
                into.Add(new Target{name=string.IsNullOrEmpty(p.itemName)?"BELONGING":p.itemName.ToUpperInvariant(),at=Centre(p.visual,p.transform),wanted=()=>pickup!=null&&run!=null&&!run.Has(pickup.itemId)&&!run.Stolen(pickup.itemId)});
            }
            // What the Magpie has dropped lies where she dropped it, not in a box.
            foreach(var d in MagpieDrop.Live)
            {
                var drop=d;into.Add(new Target{name=drop.Label.ToUpperInvariant(),at=drop.transform.position+Vector3.up*.4f,wanted=()=>drop!=null});
            }
            // The tools only matter while the belonging they unlock is still shut away: cutters for the cage (1), key for the store (4).
            foreach(var t in FindObjectsByType<AccessToolPickup>(FindObjectsSortMode.None))
            {
                var tool=t;bool cutters=t.tool==AccessToolPickup.Tool.BoltCutters;
                System.Func<bool> wanted=()=>tool!=null&&run!=null&&!tool.Taken&&(cutters?!run.CageOpen&&!run.Has(1):!run.Has(4));
                if(wanted())into.Add(new Target{name=cutters?"BOLT CUTTERS":"STORE KEY",at=Centre(t.visual,t.transform),wanted=wanted});
            }
        }
        static readonly List<Target> probe=new();
        /// <summary>How many things the specs would point at if chat won them now.</summary>
        public static int Available(){Find(probe);return probe.Count;}

        static Vector3 Centre(GameObject visual,Transform fallback)
        {
            var parts=visual!=null?visual.GetComponentsInChildren<Renderer>():null;
            if(parts==null||parts.Length==0)return fallback.position+Vector3.up*.15f;
            var shape=parts[0].bounds;foreach(var r in parts)shape.Encapsulate(r.bounds);
            return shape.center;
        }

        /// <summary>Starts (or tops up) the specs. Returns how many things are marked.</summary>
        public static int Show(float seconds)
        {
            var chaos=TwitchChaos.Instance;if(chaos==null)return 0;
            var esp=Instance!=null?Instance:chaos.gameObject.AddComponent<PickupEsp>();
            Find(esp.targets);
            if(esp.targets.Count>0)esp.Remaining=Mathf.Max(esp.Remaining,seconds);
            return esp.targets.Count;
        }

        void Update()
        {
            var game=GameManager.Instance;var run=SchoolRunController.Instance;
            var player=run!=null&&run.period!=null?run.period.Player:null;
            var cam=player!=null?player.ViewCamera:null;
            bool live=Remaining>0&&game!=null&&game.IsPlaying&&cam!=null;
            // Like the vote timers, the specs only run down while the chase is actually live.
            bool visible=live&&!ComicDialogue.IsActive&&!PauseMenu.IsOpen;
            if(visible)Remaining-=Time.deltaTime;
            if(!live)Remaining=0;
            int used=0;
            if(visible&&Remaining>0)
            {
                // The last three seconds blink, so it running out is not a surprise.
                float alpha=Remaining<3&&Mathf.Repeat(Remaining,.5f)<.2f?.25f:1;
                float pulse=1+.18f*Mathf.Sin(Time.unscaledTime*6);
                Vector2 centre=new(Screen.width/2f,Screen.height/2f);
                float mx=Mathf.Max(1,centre.x-Edge),my=Mathf.Max(1,centre.y-Edge);
                foreach(var t in targets)
                {
                    if(!t.wanted())continue;
                    Vector3 sp=cam.WorldToScreenPoint(t.at);
                    Vector2 d=(Vector2)sp-centre;
                    // Behind the camera the projection comes out mirrored: point the other way and push it to the edge.
                    if(sp.z<0)d=-d;
                    if(sp.z<0||Mathf.Abs(d.x)>mx||Mathf.Abs(d.y)>my)
                    {
                        if(d.sqrMagnitude<1)d=Vector2.down;
                        d*=Mathf.Min(mx/Mathf.Max(Mathf.Abs(d.x),.001f),my/Mathf.Max(Mathf.Abs(d.y),.001f));
                    }
                    var m=Get(used++);
                    m.root.position=new Vector3(centre.x+d.x,centre.y+d.y,0);
                    m.gem.localScale=Vector3.one*pulse;m.group.alpha=alpha;
                    int metres=Mathf.RoundToInt(Vector3.Distance(player.transform.position,t.at));
                    string text=t.name+"\n"+metres+"m";
                    if(m.label.text!=text)m.label.text=text;
                }
                if(used==0)Remaining=0; // everything marked has been picked up
            }
            Shown=used;
            for(int i=0;i<markers.Count;i++){bool on=i<used;if(markers[i].root.gameObject.activeSelf!=on)markers[i].root.gameObject.SetActive(on);}
        }

        Marker Get(int i)
        {
            while(markers.Count<=i)markers.Add(Build());
            return markers[i];
        }

        Marker Build()
        {
            if(canvas==null)canvas=TwitchChaos.Instance.HudCanvas().transform;
            var go=new GameObject("Pickup marker",typeof(RectTransform),typeof(CanvasGroup));go.transform.SetParent(canvas,false);
            go.transform.SetAsFirstSibling(); // under the vote panel and the chatter counter
            var m=new Marker{root=(RectTransform)go.transform,group=go.GetComponent<CanvasGroup>()};
            m.root.anchorMin=m.root.anchorMax=Vector2.zero;m.root.pivot=new Vector2(.5f,.5f);m.root.sizeDelta=new Vector2(260,100);
            m.group.blocksRaycasts=m.group.interactable=false;
            var gem=new GameObject("Gem",typeof(RectTransform));gem.transform.SetParent(go.transform,false);
            m.gem=(RectTransform)gem.transform;m.gem.sizeDelta=new Vector2(22,22);m.gem.localRotation=Quaternion.Euler(0,0,45);
            var img=gem.AddComponent<Image>();img.color=Gem;img.raycastTarget=false;
            var rim=gem.AddComponent<Outline>();rim.effectColor=Color.black;rim.effectDistance=new Vector2(3,-3);
            var text=new GameObject("Name",typeof(RectTransform));text.transform.SetParent(go.transform,false);
            var tr=(RectTransform)text.transform;tr.pivot=new Vector2(.5f,1);tr.anchoredPosition=new Vector2(0,-20);tr.sizeDelta=new Vector2(260,60);
            m.label=text.AddComponent<Text>();m.label.font=SchoolTypography.Font;m.label.fontSize=21;m.label.alignment=TextAnchor.UpperCenter;
            m.label.color=Lettering;m.label.raycastTarget=false;m.label.horizontalOverflow=HorizontalWrapMode.Overflow;m.label.verticalOverflow=VerticalWrapMode.Overflow;
            var outline=text.AddComponent<Outline>();outline.effectColor=Color.black;outline.effectDistance=new Vector2(2,-2);
            return m;
        }
    }
}
