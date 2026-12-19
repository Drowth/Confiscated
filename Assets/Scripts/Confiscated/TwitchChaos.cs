using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Confiscated
{
    /// <summary>
    /// Twitch chat votes on what happens next, during the chase round only. Every so often three options appear; viewers
    /// type 1, 2 or 3 (one vote each, the latest counts) and the winner fires, credited to a viewer who voted for it.
    /// Attaches itself to the school run at scene load, so no scene rebuild can lose it. Idle unless chat is live.
    /// </summary>
    public sealed class TwitchChaos : MonoBehaviour
    {
        public enum Effect { Noise, TellTale, Flicker, WetFloor, GlueFeet, Teleport, Detention, TeaBreak, SugarRush, Flash, Esp }
        public float firstVoteDelay=25,voteInterval=45,voteSeconds=20,resultSeconds=5;

        public static TwitchChaos Instance {get;private set;}
        public bool Voting {get;private set;}
        public Effect[] Options {get;private set;}=new Effect[0];
        public int[] Tallies {get;private set;}=new int[0];
        public float VoteRemaining {get;private set;}
        public float NextVoteIn {get;private set;}
        public Effect? LastWinner {get;private set;}
        public string LastCredit {get;private set;}
        public int VotesHeld {get;private set;}
        public GameObject Panel=>panel;

        readonly Dictionary<string,int> ballots=new();
        float resultUntil;
        GameObject panel,canvasRoot;Text heading,body,counter;
        public string CounterText=>counter!=null&&counter.gameObject.activeInHierarchy?counter.text:"";
        static readonly Color Cream=new(.97f,.94f,.83f),Ink=Color.black,Twitch=new(.57f,.27f,1f);

        static bool hooked;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics(){hooked=false;Instance=null;}
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Hook()
        {
            if(!hooked){hooked=true;SceneManager.sceneLoaded+=(_,_)=>Attach();}
            Attach();
        }
        static void Attach()
        {
            var run=SchoolRunController.Instance!=null?SchoolRunController.Instance:Object.FindFirstObjectByType<SchoolRunController>();
            if(run!=null&&run.GetComponent<TwitchChaos>()==null)run.gameObject.AddComponent<TwitchChaos>();
            if(run!=null&&run.GetComponent<TwitchNameCards>()==null)run.gameObject.AddComponent<TwitchNameCards>();
            if(run!=null&&run.GetComponent<TwitchNoticeboard>()==null)run.gameObject.AddComponent<TwitchNoticeboard>();
        }

        public static string Label(Effect e)=>e switch
        {
            Effect.Noise=>"Make a noise near them",
            Effect.TellTale=>"Tell on them",
            Effect.Flicker=>"Lights out",
            Effect.WetFloor=>"Spill a drink",
            Effect.GlueFeet=>"Glue their shoes down",
            Effect.Teleport=>"Teleport them somewhere",
            Effect.Detention=>"DETENTION!",
            Effect.TeaBreak=>"Caretaker's tea break",
            Effect.Flash=>"Flash the caretaker",
            Effect.Esp=>"X-ray specs",
            _=>"Sugar rush",
        };
        public static bool Helpful(Effect e)=>e==Effect.TeaBreak||e==Effect.SugarRush||e==Effect.Flash||e==Effect.Esp;
        /// <summary>The streamer's per-vote switches (Twitch setup, Chat votes). Saved in PlayerPrefs; everything starts on. Full game only.</summary>
        public static bool Allowed(Effect e)=>DemoBuild.On||PlayerPrefs.GetInt(AllowKey(e),1)==1;
        public static void SetAllowed(Effect e,bool on){PlayerPrefs.SetInt(AllowKey(e),on?1:0);PlayerPrefs.Save();}
        static string AllowKey(Effect e)=>"Confiscated.Twitch.Vote."+e;
        public static readonly Effect[] All=(Effect[])System.Enum.GetValues(typeof(Effect));
        [Tooltip("Chance a vote (from the third on) offers detention: a trip to Miss Tenison's room (the demo also takes back the latest belonging).")]
        public float detentionChance=.3f;
        [Tooltip("Seconds the X-ray specs vote marks the remaining belongings through the walls.")]
        public float espSeconds=20;

        void Awake(){Instance=this;NextVoteIn=firstVoteDelay;}
        void OnEnable()=>TwitchChat.Received+=OnChat;
        void OnDisable(){TwitchChat.Received-=OnChat;RestoreLights();}
        void OnDestroy(){if(Instance==this)Instance=null;if(canvasRoot!=null)Destroy(canvasRoot);}

        bool Running
        {
            get
            {
                var game=GameManager.Instance;var run=SchoolRunController.Instance;
                return TwitchChat.Live&&game!=null&&game.IsPlaying&&run!=null&&run.RoundStarted&&!ComicDialogue.IsActive&&!PauseMenu.IsOpen;
            }
        }

        void Update()
        {
            bool running=Running;
            if(running)
            {
                // Timers only move while the chase is actually live: detention, dialogue and pause all hold them.
                if(Voting){VoteRemaining-=Time.deltaTime;if(VoteRemaining<=0)CloseVote();}
                else{NextVoteIn-=Time.deltaTime;if(NextVoteIn<=0)OpenVote();}
            }
            Draw(running);
            DrawCounter();
        }

        void OnChat(string user,string text)
        {
            if(!Voting||!Running)return;
            string t=text.Trim().TrimStart('!','#');
            if(t.Length!=1||t[0]<'1'||t[0]>'0'+Options.Length)return;
            if(ballots.Count==0)firstThisVote=user;
            // Incremental, so a chat of hundreds voting at once costs one step per message, not a recount.
            int choice=t[0]-'1';
            if(ballots.TryGetValue(user,out var old)){if(old==choice)return;Tallies[old]--;}
            ballots[user]=choice;Tallies[choice]++;
        }

        List<Effect> Pool(bool helpful)
        {
            var run=SchoolRunController.Instance;var list=new List<Effect>();
            if(!helpful)
            {
                list.Add(Effect.Noise);list.Add(Effect.TellTale);
                if(!SchoolGameMode.Dark)list.Add(Effect.Flicker);
                if(Object.FindFirstObjectByType<WetFloorHazard>()!=null)list.Add(Effect.WetFloor);
                list.Add(Effect.GlueFeet);list.Add(Effect.Teleport);
            }
            else if(TwitchChat.ChatCanHelp)
            {
                if(run!=null&&run.caretaker!=null&&run.caretaker.Current!=CaretakerAI.State.Frozen&&!run.caretaker.IsGlued){list.Add(Effect.TeaBreak);if(!DemoBuild.On)list.Add(Effect.Flash);}
                list.Add(Effect.SugarRush);
                // Only worth offering while there is still something to find. Never in the demo.
                if(PickupEsp.Available()>0)list.Add(Effect.Esp);
            }
            list.RemoveAll(e=>!Allowed(e));
            return list;
        }

        /// <summary>Two troublemaking options, plus a third that is sometimes a mercy (when chat is allowed to help).</summary>
        public void OpenVote()
        {
            var harm=Pool(false).OrderBy(_=>Random.value).ToList();
            // Detention is the big one: never in the first two votes, never twice running, and only now and then.
            var detention=GameManager.Instance!=null?GameManager.Instance.detention:null;
            if(VotesHeld>=2&&LastWinner!=Effect.Detention&&detention!=null&&detention.Ready&&Allowed(Effect.Detention)&&Random.value<detentionChance)harm.Insert(0,Effect.Detention);
            var pick=harm.Take(2).ToList();
            var third=harm.Skip(2).Concat(Pool(true)).OrderBy(_=>Random.value).FirstOrDefault();
            if(harm.Skip(2).Any()||Pool(true).Any())pick.Add(third);
            // The streamer switched off so much that there's nothing to choose between: skip this one.
            if(pick.Count<2){Options=new Effect[0];Tallies=new int[0];NextVoteIn=voteInterval;return;}
            Options=pick.ToArray();Tallies=new int[Options.Length];ballots.Clear();
            Voting=true;VoteRemaining=voteSeconds;VotesHeld++;
        }

        public void CloseVote()
        {
            Voting=false;NextVoteIn=voteInterval;resultUntil=Time.time+resultSeconds;
            foreach(var b in ballots.Keys)Bump(votesCast,b);
            if(firstThisVote!=null){Bump(firsts,firstThisVote);firstThisVote=null;}
            int best=Tallies.Length>0?Tallies.Max():0;
            if(best==0){LastWinner=null;LastCredit=null;return;}
            var tied=Enumerable.Range(0,Tallies.Length).Where(i=>Tallies[i]==best).ToList();
            int winner=tied[Random.Range(0,tied.Count)];
            var voters=ballots.Where(b=>b.Value==winner).Select(b=>b.Key).ToList();
            LastWinner=Options[winner];LastCredit=voters[Random.Range(0,voters.Count)];
            Bump(Helpful(Options[winner])?angels:trouble,LastCredit);chatDid.Add(Label(Options[winner]).ToLowerInvariant());
            Apply(Options[winner],TwitchChat.ShowNames?LastCredit:"Chat");
        }

        // ------------------------------------------------------------------ the run's report, for the results screens
        string firstThisVote;
        readonly Dictionary<string,int> votesCast=new(),firsts=new(),trouble=new(),angels=new();
        readonly List<string> chatDid=new();
        static void Bump(Dictionary<string,int> d,string who){if(who!=null)d[who]=d.TryGetValue(who,out var n)?n+1:1;}
        static string Top(Dictionary<string,int> d)=>d.Count==0?null:d.OrderByDescending(p=>p.Value).First().Key;
        /// <summary>A few lines crediting chat by name for this run, or empty if chat never took part.</summary>
        public string Report()
        {
            if(VotesHeld==0&&votesCast.Count==0)return "";
            string Name(string who)=>TwitchChat.ShowNames?who:"a viewer";
            var lines=new List<string>{"CHAT'S REPORT  |  "+VotesHeld+(VotesHeld==1?" vote":" votes")+", "+votesCast.Count+(votesCast.Count==1?" voter":" voters")};
            var parts=new List<string>();
            if(Top(trouble) is string t)parts.Add("Troublemaker: "+Name(t)+" ("+trouble[t]+")");
            if(Top(angels) is string a)parts.Add("Guardian angel: "+Name(a));
            if(parts.Count>0)lines.Add(string.Join("   ",parts));parts.Clear();
            if(Top(firsts) is string f)parts.Add("Quickest voter: "+Name(f));
            if(Top(votesCast) is string v)parts.Add("Most votes: "+Name(v)+" ("+votesCast[v]+")");
            if(parts.Count>0)lines.Add(string.Join("   ",parts));
            if(chatDid.Count>0)lines.Add("Chat did: "+string.Join(", ",chatDid.Distinct().Take(6)));
            return string.Join("\n",lines);
        }

        public void Apply(Effect effect,string who)
        {
            var run=SchoolRunController.Instance;var hud=HudController.Instance;
            var player=run!=null&&run.period!=null&&run.period.Player!=null?run.period.Player.transform:null;
            if(player==null)return;
            // Emit before the bark: the caretaker's own "He heard something..." must not replace the credit line.
            switch(effect)
            {
                case Effect.Noise:
                    Vector3 offset=Quaternion.Euler(0,Random.Range(0,360f),0)*Vector3.forward*Random.Range(3f,6f);
                    Vector3 at=NavMesh.SamplePosition(player.position+offset,out var hit,4,NavMesh.AllAreas)?hit.position:player.position;
                    NoiseEvents.Emit(at,90,"twitch chat");
                    hud?.SetBark(who+" knocked a chair over right next to you!",3.5f);break;
                case Effect.TellTale:
                    NoiseEvents.Emit(player.position,90,"tell-tale");
                    hud?.SetBark(who+" shouted \"SIIIR! SMITH'S OUT OF CLASS!\"",3.5f);break;
                case Effect.Flicker:
                    StartCoroutine(Blackout());
                    hud?.SetBark(who+" is fiddling with the fuse box...",3.5f);break;
                case Effect.WetFloor:
                    SpillAhead(player);
                    hud?.SetBark(who+" spilled a drink. Mind your step!",3.5f);break;
                case Effect.TeaBreak:
                    if(run.caretaker!=null)run.caretaker.TryStickInGlue(10);
                    hud?.SetBark(who+" put the kettle on. The caretaker's on a tea break!",3.5f);break;
                case Effect.Flash:
                    hud?.SetBark(FlashStaff(run)>0?who+" flashed a camera in the caretaker's face. \"Argh! My eyes!\"":who+" took a photo. Nobody was looking.",3.5f);break;
                case Effect.SugarRush:
                    player.GetComponent<FirstPersonController>()?.SugarRush(8);
                    hud?.SetBark(who+" slipped you a fizzy drink. Sugar rush! Sprint all you like.",3.5f);break;
                case Effect.Esp:
                    hud?.SetBark(PickupEsp.Show(espSeconds)>0?who+" lent you their X-ray specs. Your stuff shows through the walls!":who+" lent you their X-ray specs. Nothing left to find.",3.5f);break;
                case Effect.GlueFeet:
                    player.GetComponent<FirstPersonController>()?.GlueFeet(3);
                    hud?.SetBark(who+" glued your shoes to the floor!",3);break;
                case Effect.Teleport:
                    if(Teleport(player))hud?.SetBark(who+" teleported you. Where even is this?",3.5f);
                    else hud?.SetBark(who+" tried to teleport you. Nothing happened.",3);break;
                case Effect.Detention:
                    hud?.SetBark(who+" sent you to DETENTION!",3);
                    GameManager.Instance?.Caught();break;
            }
        }

        /// <summary>The photographer's flash, fired by chat from wherever the staff are: dazzled and rooted for his stall time.</summary>
        int FlashStaff(SchoolRunController run)
        {
            var cam=Object.FindFirstObjectByType<SchoolPhotographer>();float seconds=cam!=null?cam.flashStallSeconds:4;
            var shutter=Resources.Load<AudioClip>("Audio/PhotographerShutterFlash");int dazzled=0;
            foreach(var staff in new[]{run.caretaker,run.secondStaff})
            {
                if(staff==null||!staff.isActiveAndEnabled||!staff.TryStickInGlue(seconds))continue;
                dazzled++;staff.Say("CaretakerMyEyes",true);
                Vector3 face=staff.transform.position+Vector3.up*1.7f+staff.transform.forward*.6f;
                if(shutter!=null)AudioSource.PlayClipAtPoint(shutter,face,.9f);
                StartCoroutine(FlashPop(face));
            }
            return dazzled;
        }
        static IEnumerator FlashPop(Vector3 at)
        {
            var go=new GameObject("Chat camera flash");go.transform.position=at;
            var light=go.AddComponent<Light>();light.type=LightType.Point;light.range=9;light.color=new Color(1,.97f,.9f);
            for(float t=0;t<.35f;t+=Time.deltaTime){light.intensity=Mathf.Lerp(60,0,t/.35f);yield return null;}
            Destroy(go);
        }

        public Vector3? LastTeleport {get;private set;}
        /// <summary>A random spot the player could walk to, well away from the caretaker, the exit and staff-only rooms.</summary>
        bool Teleport(Transform player)
        {
            if(ViewerLockerHide.Current!=null)return false; // not while they're shut in a locker
            var run=SchoolRunController.Instance;var mesh=NavMesh.CalculateTriangulation();if(mesh.vertices.Length==0)return false;
            var exit=Object.FindObjectsByType<RunGate>(FindObjectsSortMode.None).FirstOrDefault(g=>g.kind==RunGate.Kind.Exit);
            var path=new NavMeshPath();
            for(int tries=0;tries<60;tries++)
            {
                int t=Random.Range(0,mesh.indices.Length/3)*3;
                Vector3 p=(mesh.vertices[mesh.indices[t]]+mesh.vertices[mesh.indices[t+1]]+mesh.vertices[mesh.indices[t+2]])/3;
                if(Mathf.Abs(p.y-player.position.y)>1||Vector3.Distance(p,player.position)<12)continue;
                if(run.caretaker!=null&&Vector3.Distance(p,run.caretaker.transform.position)<18)continue;
                if(exit!=null&&Vector3.Distance(p,exit.transform.position)<15)continue;
                if(run.Restricted(p)||!NavMesh.SamplePosition(p,out var hit,1,NavMesh.AllAreas))continue;
                // Walkable from where they stand, so never inside a room that's shut for the run.
                if(!NavMesh.CalculatePath(player.position,hit.position,NavMesh.AllAreas,path)||path.status!=NavMeshPathStatus.PathComplete)continue;
                var body=player.GetComponent<CharacterController>();if(body!=null)body.enabled=false;
                player.position=hit.position;if(body!=null)body.enabled=true;Physics.SyncTransforms();
                LastTeleport=hit.position;return true;
            }
            return false;
        }

        public GameObject LastSpill {get;private set;}
        void SpillAhead(Transform player)
        {
            var template=Object.FindFirstObjectByType<WetFloorHazard>();if(template==null)return;
            Vector3 forward=player.forward;forward.y=0;forward=forward.sqrMagnitude>.01f?forward.normalized:Vector3.forward;
            Vector3 spot=player.position+forward*4.5f;
            if(!NavMesh.SamplePosition(spot,out var hit,2,NavMesh.AllAreas))return;
            var spill=Instantiate(template.gameObject,hit.position,Quaternion.LookRotation(forward));spill.name="Chat spill";
            // The hazard reads the player's position itself; the copied sign must not block a corridor.
            foreach(var c in spill.GetComponentsInChildren<Collider>())Destroy(c);
            Destroy(spill,40);LastSpill=spill;
        }

        public readonly SchoolBlackout Outage=new();
        public bool BlackoutActive {get;private set;}
        [Tooltip("Seconds of full Dark Mode darkness, between a short stutter going out and coming back.")]
        public float blackoutSeconds=11;
        IEnumerator Blackout()
        {
            if(BlackoutActive)yield break;BlackoutActive=true;
            var player=SchoolRunController.Instance.period.Player;
            Outage.Begin(player.transform,player.ViewCamera);
            // Stutter out, hold near-black, stutter back on.
            // Timed on the clock, not by counting waits, so a slow frame rate can't stretch the outage.
            for(float end=Time.time+1.5f;Time.time<end;){Outage.SetPower(Random.value<.5f?.1f:1);yield return new WaitForSeconds(.07f);}
            Outage.SetPower(0);yield return new WaitForSeconds(blackoutSeconds);
            for(float end=Time.time+1.5f;Time.time<end;){Outage.SetPower(Random.value<.6f?1:.1f);yield return new WaitForSeconds(.07f);}
            RestoreLights();
        }
        void RestoreLights(){Outage.End();BlackoutActive=false;}

        // ------------------------------------------------------------------ panel

        void Draw(bool running)
        {
            bool show=running;
            if(panel==null){if(!show)return;Build();}
            if(panel.activeSelf!=show)panel.SetActive(show);
            if(!show)return;
            if(Voting)
            {
                heading.text="CHAT VOTE  "+Mathf.CeilToInt(Mathf.Max(0,VoteRemaining))+"s";
                int total=Mathf.Max(1,Tallies.Sum());var sb=new System.Text.StringBuilder();
                for(int i=0;i<Options.Length;i++)
                {
                    int bars=Mathf.RoundToInt(10f*Tallies[i]/total);
                    sb.Append("<b>"+(i+1)+"</b>  "+Label(Options[i])+(Helpful(Options[i])?"  (help)":"")+"\n");
                    sb.Append("    <color=#8F4BFF>"+new string('|',bars)+"</color><color=#C9C2AE>"+new string('|',10-bars)+"</color>  "+Tallies[i]+"\n");
                }
                sb.Append("<size=17>Type 1, 2 or 3 in chat</size>");
                body.text=sb.ToString();
            }
            else if(Time.time<resultUntil)
            {
                heading.text="CHAT HAS SPOKEN";
                body.text=LastWinner.HasValue?Label(LastWinner.Value)+"\n<size=17>"+(TwitchChat.ShowNames?"blame "+LastCredit:"blame chat")+"</size>":"Nobody voted.\n<size=17>Chat is asleep.</size>";
            }
            else
            {
                heading.text="TWITCH CHAT";
                body.text="<size=17>Next vote in "+Mathf.CeilToInt(Mathf.Max(0,NextVoteIn))+"s</size>";
            }
        }

        public GameObject HudCanvas()
        {
            if(canvasRoot!=null)return canvasRoot;
            canvasRoot=new GameObject("Twitch chaos canvas",typeof(Canvas),typeof(CanvasScaler));
            var canvas=canvasRoot.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=900;
            var scaler=canvasRoot.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
            return canvasRoot;
        }

        // Always-on line under the HUD's top-right corner while chat is connected: which channel, how many are chatting.
        void DrawCounter()
        {
            var game=GameManager.Instance;var chat=TwitchChat.Instance;
            bool show=TwitchChat.Live&&game!=null&&game.Current!=GameManager.State.Menu&&!SchoolTitleMenu.IsActive;
            if(counter==null){if(!show)return;BuildCounter();}
            if(counter.gameObject.activeSelf!=show)counter.gameObject.SetActive(show);
            if(!show)return;
            // Results and credits screens put their title where the HUD sits: tuck the counter into the corner above it.
            bool results=game.Current==GameManager.State.Caught||game.Current==GameManager.State.Won;
            ((RectTransform)counter.transform).anchoredPosition=new Vector2(-30,results?-22:SchoolGameMode.Dark?-165:-130);
            int n=chat.ChatterCount;
            if(n==shownChatters&&counter.text.Length>0)return; // only rebuild the string when the number moves
            shownChatters=n;
            counter.text="<color=#CDB8FF>TWITCH</color>  #"+chat.Channel+"   "+n.ToString("N0")+(n==1?" chatter":" chatters");
        }
        int shownChatters=-1;
        void BuildCounter()
        {
            var go=new GameObject("Twitch counter",typeof(RectTransform));go.transform.SetParent(HudCanvas().transform,false);
            var r=(RectTransform)go.transform;r.anchorMin=r.anchorMax=r.pivot=new Vector2(1,1);r.sizeDelta=new Vector2(560,34);
            counter=go.AddComponent<Text>();counter.font=SchoolTypography.Font;counter.fontSize=23;counter.alignment=TextAnchor.UpperRight;
            counter.color=new Color(.95f,.91f,.75f);counter.supportRichText=true;counter.raycastTarget=false;counter.horizontalOverflow=HorizontalWrapMode.Overflow;
            var outline=go.AddComponent<Outline>();outline.effectColor=Color.black;outline.effectDistance=new Vector2(2,-2);
        }

        void Build()
        {
            var root=HudCanvas();
            panel=new GameObject("Chat vote",typeof(RectTransform));panel.transform.SetParent(root.transform,false);
            var rect=(RectTransform)panel.transform;rect.anchorMin=rect.anchorMax=rect.pivot=new Vector2(1,.62f);rect.anchoredPosition=new Vector2(-24,0);rect.sizeDelta=new Vector2(390,250);
            var paper=panel.AddComponent<Image>();paper.color=new Color(Cream.r,Cream.g,Cream.b,.93f);paper.raycastTarget=false;
            var fit=panel.AddComponent<VerticalLayoutGroup>();fit.padding=new RectOffset(18,18,12,14);fit.spacing=4;fit.childControlHeight=fit.childControlWidth=true;fit.childForceExpandHeight=false;
            panel.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            var edge=new GameObject("Pencil edge",typeof(RectTransform));edge.transform.SetParent(panel.transform,false);
            edge.AddComponent<LayoutElement>().ignoreLayout=true;var er=(RectTransform)edge.transform;er.anchorMin=Vector2.zero;er.anchorMax=Vector2.one;er.offsetMin=er.offsetMax=Vector2.zero;
            var border=edge.AddComponent<SketchBorder>();border.color=Ink;border.raycastTarget=false;
            var stripe=new GameObject("Twitch stripe",typeof(RectTransform));stripe.transform.SetParent(panel.transform,false);
            stripe.AddComponent<LayoutElement>().ignoreLayout=true;var sr=(RectTransform)stripe.transform;sr.anchorMin=Vector2.zero;sr.anchorMax=new Vector2(0,1);sr.sizeDelta=new Vector2(7,0);sr.anchoredPosition=new Vector2(3.5f,0);
            var si=stripe.AddComponent<Image>();si.color=Twitch;si.raycastTarget=false;
            heading=Line("Heading",26);body=Line("Options",21);
        }
        Text Line(string name,int size)
        {
            var go=new GameObject(name,typeof(RectTransform));go.transform.SetParent(panel.transform,false);
            var t=go.AddComponent<Text>();t.font=SchoolTypography.Font;t.fontSize=size;t.color=Ink;t.supportRichText=true;t.raycastTarget=false;
            t.horizontalOverflow=HorizontalWrapMode.Wrap;t.verticalOverflow=VerticalWrapMode.Overflow;return t;
        }
    }
}
