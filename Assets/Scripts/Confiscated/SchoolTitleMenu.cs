using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;

namespace Confiscated
{
    /// <summary>Live school establishing shots followed by a window-to-classroom camera entrance.</summary>
    [DisallowMultipleComponent]
    public sealed partial class SchoolTitleMenu : MonoBehaviour
    {
        public Sprite titleLogo;
        public AudioClip titleMusic;
        public OfficeDoor classroomDoor;
        public Transform window;
        public float shotSeconds=12f;
        public float entranceSeconds=4f;
        [Tooltip("A staff character prefab (e.g. P_Caretaker), spawned as a cosmetic double crossing the entrance lobby, visible through the glazing during the opening exterior shot.")]
        public GameObject backgroundWalkerPrefab;
        GameObject backgroundWalker;
        public static SchoolTitleMenu Instance {get;private set;}
        public static bool IsActive=>Instance!=null&&Instance.active;
        public bool IsStarting=>starting;
        public int ShotIndex {get;private set;}
        public float SequenceTime=>Time.unscaledTime-startTime;
        public Camera View=>view;
        readonly List<Canvas> hidden=new();
        GameManager game;
        PlayerInteractor player;
        FirstPersonController movement;
        Camera view;
        Canvas canvas;
        CanvasGroup menuGroup;
        Image fade;
        Text caption,skip;
        Button startButton;
        GameObject twitchPanel;InputField twitchInput;Text twitchStatus,twitchConnect,twitchHelp,twitchNames;
        Image twitchButton;Text twitchButtonLabel,twitchCaption,twitchNotes;
        GameObject votesPanel;readonly Dictionary<TwitchChaos.Effect,Text> voteLabels=new();
        static readonly Color TwitchLavender=new(.80f,.72f,1f);
        AudioSource musicSource;
        bool active,starting,oldMove,oldLook,oldInput,oldHold,oldDoorEnabled;
        float startTime,oldFov,oldTime;
        Vector3 oldPosition;
        Quaternion oldRotation,doorClosed;
        Vector3 windowPoint,doorPoint,seatPoint;
        static readonly Color Cream=new(.97f,.94f,.83f),Ink=new(.055f,.075f,.105f);

        public void Show(GameManager owner)
        {
            if(active)return;Instance=this;game=owner;player=FindFirstObjectByType<PlayerInteractor>();
            movement=player.GetComponent<FirstPersonController>();view=player.ViewCamera;
            oldPosition=view.transform.localPosition;oldRotation=view.transform.localRotation;oldFov=view.fieldOfView;oldTime=Time.timeScale;
            oldMove=movement.MovementLocked;oldLook=movement.LookLocked;oldInput=player.InputLocked;
            movement.MovementLocked=movement.LookLocked=true;player.InputLocked=true;
            oldHold=player.HoldAnchor!=null&&player.HoldAnchor.gameObject.activeSelf;
            if(player.HoldAnchor!=null)player.HoldAnchor.gameObject.SetActive(false);
            windowPoint=window!=null?window.position:new Vector3(-35.67f,1.68f,25.89f);
            doorPoint=classroomDoor!=null?classroomDoor.transform.position+Vector3.up*1.62f:new Vector3(-32.11f,1.62f,25.89f);
            seatPoint=game.schoolPeriod!=null?game.schoolPeriod.seat.seatedView.position:player.ViewCamera.transform.position;
            if(classroomDoor!=null){oldDoorEnabled=classroomDoor.enabled;doorClosed=classroomDoor.hinge.localRotation;classroomDoor.enabled=false;}
            Build();SpawnBackgroundWalker();active=true;startTime=Time.unscaledTime;Time.timeScale=0;
            if(titleMusic!=null){musicSource.clip=titleMusic;musicSource.Play();}
            TitleAmbience.Begin();
            Cursor.lockState=CursorLockMode.None;Cursor.visible=true;
            EventSystem.current?.SetSelectedGameObject(startButton.gameObject);
            RenderShot(0,0);
        }
        void SpawnBackgroundWalker()
        {
            if(backgroundWalkerPrefab==null)return;
            backgroundWalker=Instantiate(backgroundWalkerPrefab);CharacterShadowLighting.Invalidate();
            backgroundWalker.name="Title background walker (cosmetic)";
            // A pure set-dressing double for the opening shot: strip anything that would make it act like a
            // real gameplay agent (AI, navigation, footstep audio, collision), keep only the walk-cycle visual.
            var ai=backgroundWalker.GetComponent<CaretakerAI>();if(ai!=null)Destroy(ai);
            var walkAudio=backgroundWalker.GetComponent<CaretakerWalkAudio>();if(walkAudio!=null)Destroy(walkAudio);
            var agent=backgroundWalker.GetComponent<NavMeshAgent>();if(agent!=null)Destroy(agent);
            var col=backgroundWalker.GetComponent<Collider>();if(col!=null)Destroy(col);
            var walker=backgroundWalker.AddComponent<TitleBackgroundWalker>();
            walker.pointA=new Vector3(-3f,0f,.6f);walker.pointB=new Vector3(2f,0f,.6f);walker.speed=.9f;walker.pauseSeconds=1.8f;
        }
        void Update()
        {
            if(!active)return;
            var kb=Keyboard.current;var pad=Gamepad.current;
            if(starting)
            {
                if((kb!=null&&kb.escapeKey.wasPressedThisFrame)||(pad!=null&&pad.buttonEast.wasPressedThisFrame))SkipIntro();
            }
            else if(creditsOpen&&((kb!=null&&kb.escapeKey.wasPressedThisFrame)||(pad!=null&&pad.buttonEast.wasPressedThisFrame)))ShowCredits(false);
            else if(LeaderboardOpen&&((kb!=null&&kb.escapeKey.wasPressedThisFrame)||(pad!=null&&pad.buttonEast.wasPressedThisFrame)))ShowLeaderboard(false);
            else if(kb!=null&&kb.enterKey.wasPressedThisFrame)
            {
                if(creditsOpen){ShowCredits(false);return;}
                if(LeaderboardOpen){EventSystem.current?.currentSelectedGameObject?.GetComponent<Button>()?.onClick.Invoke();return;}
                if(twitchPanel!=null&&twitchPanel.activeSelf)
                {
                    // Enter in the channel box connects; it must never fall through to Start game.
                    if(votesPanel!=null&&votesPanel.activeSelf){EventSystem.current?.currentSelectedGameObject?.GetComponent<Button>()?.onClick.Invoke();return;}
                    if(twitchInput.isFocused||EventSystem.current?.currentSelectedGameObject==twitchInput.gameObject)ToggleTwitch();
                    else EventSystem.current?.currentSelectedGameObject?.GetComponent<Button>()?.onClick.Invoke();
                    return;
                }
                var selected=EventSystem.current?.currentSelectedGameObject?.GetComponent<Button>();
                if(selected!=null){if(selected.interactable)selected.onClick.Invoke();}else StartGame();
            }
        }
        void LateUpdate()
        {
            if(!active)return;
            foreach(var other in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
                if(other!=canvas&&other.enabled&&other.renderMode!=RenderMode.WorldSpace){hidden.Add(other);other.enabled=false;}
            Cursor.lockState=CursorLockMode.None;Cursor.visible=!starting;
            float elapsed=SequenceTime;
            if(twitchPanel!=null&&twitchPanel.activeSelf)RefreshTwitch();
            RefreshTwitchButton();
            if(starting){RenderEntrance(elapsed);return;}
            if(creditsOpen){PoseCredits();return;}
            ShotIndex=Mathf.FloorToInt(elapsed/shotSeconds)%4;
            float t=elapsed%shotSeconds;
            RenderShot(ShotIndex,t/shotSeconds);
            fade.color=new Color(0,0,0,Mathf.Max(1-t/.9f,(t-(shotSeconds-.9f))/.9f));
        }
        void Pose(Vector3 position,Vector3 target,float fov)
        {view.transform.SetPositionAndRotation(position,Quaternion.LookRotation(target-position));view.fieldOfView=fov;}
        void RenderShot(int index,float t)
        {
            float u=Mathf.SmoothStep(0,1,t);
            switch(index)
            {
                case 0:
                    Pose(Vector3.Lerp(new Vector3(3.2f,2.05f,-10.8f),new Vector3(-1.8f,1.85f,-9.1f),u),new Vector3(-1.7f,1.5f,-3.5f),57-u*5);
                    caption.text="08:45  /  ANOTHER SCHOOL DAY";break;
                case 1:
                    Pose(Vector3.Lerp(new Vector3(-33.7f,1.65f,22.5f),new Vector3(-33.7f,1.5f,27.5f),u),new Vector3(-33.3f,1.5f,44),58-u*4);
                    caption.text="KEEP YOUR HEAD DOWN.";break;
                case 2:
                    Pose(Vector3.Lerp(new Vector3(-33.7f,1.6f,75.4f),new Vector3(-33.7f,1.6f,78.0f),u),new Vector3(-35.6f,1.3f,82.1f),57-u*5);
                    caption.text="SOME THINGS AREN'T YOURS TO KEEP.";break;
                default:
                    Pose(Vector3.Lerp(windowPoint+new Vector3(-3.9f,.12f,-.4f),windowPoint+new Vector3(-2.5f,0,.2f),u),doorPoint+Vector3.right*5,51-u*5);
                    caption.text="YEAR 6  /  MR REED";break;
            }
        }
        public void StartGame()
        { StartMode(false); }
        public void StartDarkGame()
        { StartMode(true); }
        void StartMode(bool dark)
        {
            if(!active||starting||!SchoolGameMode.Select(dark))return;starting=true;startTime=Time.unscaledTime;
            menuGroup.interactable=false;menuGroup.blocksRaycasts=false;EventSystem.current?.SetSelectedGameObject(null);
            skip.text="Esc  /  Skip introduction";
        }
        void RenderEntrance(float elapsed)
        {
            // Fade away the current shot, then enter through the clear side of the window.
            if(elapsed<.65f){menuGroup.alpha=1-elapsed/.65f;fade.color=new Color(0,0,0,elapsed/.65f);return;}
            menuGroup.alpha=0;
            float t=Mathf.Clamp01((elapsed-.65f)/entranceSeconds);
            Vector3 a=windowPoint+new Vector3(-4.4f,.02f,.52f);
            Vector3 b=windowPoint+new Vector3(.8f,-.04f,.52f);
            Vector3 c=doorPoint+new Vector3(1.7f,0,0);
            Vector3 position;
            if(t<.43f)position=Vector3.Lerp(a,b,Mathf.SmoothStep(0,1,t/.43f));
            else if(t<.70f)position=Vector3.Lerp(b,c,Mathf.SmoothStep(0,1,(t-.43f)/.27f));
            else position=Vector3.Lerp(c,seatPoint,Mathf.SmoothStep(0,1,(t-.70f)/.30f));
            Vector3 teacher=game.schoolPeriod!=null?game.schoolPeriod.teacher.transform.position+Vector3.up*1.7f:seatPoint+Vector3.left*5;
            Vector3 aim=Vector3.Lerp(doorPoint+Vector3.right*9,teacher,Mathf.SmoothStep(0,1,(t-.66f)/.30f));
            Pose(position,aim,Mathf.Lerp(52,60,t));
            if(classroomDoor!=null)classroomDoor.hinge.localRotation=doorClosed*Quaternion.Euler(0,classroomDoor.openAngle*Mathf.SmoothStep(0,1,(t-.18f)/.22f),0);
            float black=Mathf.Max(1-(elapsed-.65f)/.8f,Mathf.Clamp01((t-.93f)/.07f));
            fade.color=new Color(0,0,0,black);
            if(t>=1)Finish();
        }
        public void SkipIntro(){if(active&&starting)Finish();}
        void Restore()
        {
            if(view!=null){view.transform.localPosition=oldPosition;view.transform.localRotation=oldRotation;view.fieldOfView=oldFov;}
            if(movement!=null){movement.MovementLocked=oldMove;movement.LookLocked=oldLook;}
            if(player!=null){player.InputLocked=oldInput;player.SuppressActionsThisFrame();if(player.HoldAnchor!=null)player.HoldAnchor.gameObject.SetActive(oldHold);}
            if(classroomDoor!=null){classroomDoor.hinge.localRotation=doorClosed;classroomDoor.enabled=oldDoorEnabled;}
            foreach(var other in hidden)if(other!=null)other.enabled=true;hidden.Clear();
            if(backgroundWalker!=null){Destroy(backgroundWalker);backgroundWalker=null;}
            Time.timeScale=oldTime;Cursor.visible=false;Cursor.lockState=CursorLockMode.Locked;
        }
        void Finish()
        {
            if(!active)return;active=false;Restore();canvas.gameObject.SetActive(false);
            if(musicSource!=null)musicSource.Stop();
            TitleAmbience.DayStarts();
            game.BeginSchoolDay();
        }
        void OnDisable(){SteamLeaderboard.Changed-=RedrawBoard;if(creditsOpen){creditsOpen=false;RestoreCreditsProps();}if(active){active=false;Restore();if(canvas!=null)canvas.gameObject.SetActive(false);}if(musicSource!=null)musicSource.Stop();}
        void OnDestroy(){if(Instance==this)Instance=null;}
        void Quit()
        {
            #if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying=false;
            #else
            Application.Quit();
            #endif
        }
        void Build()
        {
            if(EventSystem.current==null&&FindFirstObjectByType<EventSystem>()==null)
            {var e=new GameObject("School menu events",typeof(EventSystem));e.AddComponent<InputSystemUIInputModule>().AssignDefaultActions();}
            var root=new GameObject("School title canvas",typeof(Canvas),typeof(CanvasScaler),typeof(GraphicRaycaster));root.transform.SetParent(transform,false);
            canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=29000;
            musicSource=SchoolAudio.Create(gameObject,SchoolAudio.Channel.Music);musicSource.loop=true;musicSource.playOnAwake=false;musicSource.spatialBlend=0;musicSource.volume=.35f;musicSource.priority=160;
            var scaler=root.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=.5f;
            ImageRect("Top cinema bar",root.transform,new Vector2(0,.925f),Vector2.one,Color.black);
            ImageRect("Bottom cinema bar",root.transform,Vector2.zero,new Vector2(1,.075f),Color.black);
            fade=ImageRect("Scene dissolve",root.transform,Vector2.zero,Vector2.one,Color.black);fade.raycastTarget=false;
            var content=Rect("Title artwork",root.transform,Vector2.zero,Vector2.one);menuGroup=content.gameObject.AddComponent<CanvasGroup>();
            var shade=Rect("Ink vignette",content,Vector2.zero,Vector2.one);shade.gameObject.AddComponent<TitleInkShade>().raycastTarget=false;
            Label("A SCHOOL DAY GONE WRONG",content,new Vector2(.07f,.75f),new Vector2(.54f,.81f),22,Cream);
            var title=ImageRect("CONFISCATED! logo",content,new Vector2(.065f,.46f),new Vector2(.60f,.76f),Color.white);
            title.sprite=titleLogo!=null?titleLogo:Resources.Load<Sprite>("Art/ConfiscatedLogo");
            title.rectTransform.pivot=new Vector2(0,.5f);
            title.preserveAspect=true;title.raycastTarget=false;
            // The rules ("recover five, escape him") are taught by play within the first minute; a title screen
            // doesn't also need to spell them out. Kicker + title + the rotating establishing-shot caption carry the mood.
            startButton=MakeButton("Start game",content,new Vector2(.07f,.32f),new Vector2(.28f,.405f),StartGame);
            var dark=MakeButton("Dark mode",content,new Vector2(.30f,.32f),new Vector2(.51f,.405f),StartDarkGame);
            dark.interactable=SchoolGameMode.DarkUnlocked;
            Label(SchoolGameMode.DarkUnlocked?(SchoolGameMode.DevUnlock?"DEV UNLOCK ON. LIGHTS OUT.":"LIGHTS OUT. FIND YOUR TORCH."):DemoBuild.On?"DARK MODE IS IN THE FULL GAME":"ESCAPE ONCE TO UNLOCK DARK MODE",content,new Vector2(.30f,.27f),new Vector2(.52f,.315f),17,Cream);
            MakeButton("Quit",content,new Vector2(.07f,.225f),new Vector2(.20f,.292f),Quit);
            var credits=MakeButton("Credits",content,new Vector2(.21f,.232f),new Vector2(.29f,.285f),()=>ShowCredits(true));credits.GetComponentInChildren<Text>().fontSize=24;
            // Valve's review checks the store's "Steam Leaderboards" feature in the build, so the boards must be reachable without escaping first.
            if(SteamLeaderboard.Available)MakeButton("Leaderboards",content,new Vector2(.30f,.232f),new Vector2(.45f,.285f),()=>ShowLeaderboard(true)).GetComponentInChildren<Text>().fontSize=24;
            // Under Quit, clear of the Twitch caption: the studio's website. In the demo and the full game alike.
            MakeButton(SchoolCredits.Studio,content,new Vector2(.07f,.162f),new Vector2(.25f,.212f),SchoolCredits.OpenWebsite).GetComponentInChildren<Text>().fontSize=22;
            // Top row, beside Dark Mode, with its own live caption underneath (what's connected, how many are chatting).
            var twitch=MakeButton("Twitch",content,new Vector2(.53f,.32f),new Vector2(.74f,.405f),()=>ShowTwitch(true));
            twitchButton=(Image)twitch.targetGraphic;twitchButtonLabel=twitch.GetComponentInChildren<Text>();twitchButtonLabel.resizeTextForBestFit=true;twitchButtonLabel.resizeTextMinSize=18;twitchButtonLabel.resizeTextMaxSize=32;
            twitchCaption=Label("",content,new Vector2(.53f,.27f),new Vector2(.80f,.315f),17,Cream);
            RefreshTwitchButton();
            caption=Label("",content,new Vector2(.07f,.09f),new Vector2(.78f,.15f),17,new Color(.87f,.84f,.73f));
            skip=Label("",root.transform,new Vector2(.7f,.005f),new Vector2(.95f,.065f),17,Cream);skip.alignment=TextAnchor.MiddleRight;
            var endingsBg=ImageRect("Endings backing",content,new Vector2(.67f,.64f),new Vector2(.98f,.91f),new Color(.055f,.075f,.105f,.72f));
            endingsBg.raycastTarget=false;
            var endings=Label(EndingsText(),content,new Vector2(.69f,.655f),new Vector2(.96f,.895f),20,Color.white);
            endings.alignment=TextAnchor.UpperLeft;endings.supportRichText=true;
            BuildTwitch(content);
            BuildLeaderboard(content);
        }
        // Streamer setup: the channel to read chat from. Read-only guest access, so no login, no keys, nothing posted.
        void BuildTwitch(Transform parent)
        {
            var dim=ImageRect("Twitch setup",parent,Vector2.zero,Vector2.one,new Color(0,0,0,.72f));twitchPanel=dim.gameObject;
            var bg=ImageRect("Twitch card",dim.transform,new Vector2(.29f,.17f),new Vector2(.71f,.83f),Cream);
            var border=Rect("Pencil edge",bg.transform,Vector2.zero,Vector2.one).gameObject.AddComponent<SketchBorder>();border.color=Ink;border.raycastTarget=false;
            var p=bg.transform;
            Label("TWITCH CHAT",p,new Vector2(.07f,.86f),new Vector2(.93f,.95f),40,Ink);
            var info=Label("Chat votes on trouble during the chase. Viewers type 1, 2 or 3.\nRead-only: no login needed, and the game never posts in your chat.",p,new Vector2(.07f,.72f),new Vector2(.93f,.85f),19,Ink);info.alignment=TextAnchor.UpperLeft;
            var field=DefaultControls.CreateInputField(new DefaultControls.Resources());field.name="Channel name";field.transform.SetParent(p,false);
            var fr=(RectTransform)field.transform;fr.anchorMin=new Vector2(.07f,.585f);fr.anchorMax=new Vector2(.64f,.685f);fr.offsetMin=fr.offsetMax=Vector2.zero;
            twitchInput=field.GetComponent<InputField>();twitchInput.characterLimit=60;twitchInput.text=TwitchChat.SavedChannel;
            foreach(var t in field.GetComponentsInChildren<Text>(true)){t.font=SchoolTypography.Font;t.fontSize=26;t.alignment=TextAnchor.MiddleLeft;}
            ((Text)twitchInput.placeholder).text="your channel name";
            twitchConnect=MakeButton("Connect",p,new Vector2(.66f,.585f),new Vector2(.93f,.685f),ToggleTwitch).GetComponentInChildren<Text>();twitchConnect.fontSize=26;
            twitchStatus=Label("",p,new Vector2(.07f,.44f),new Vector2(.93f,.57f),20,Ink);twitchStatus.alignment=TextAnchor.UpperLeft;twitchStatus.supportRichText=true;
            twitchHelp=MakeButton("Chat can help",p,new Vector2(.07f,.29f),new Vector2(.49f,.40f),()=>{TwitchChat.ChatCanHelp=!TwitchChat.ChatCanHelp;RefreshTwitch();}).GetComponentInChildren<Text>();twitchHelp.fontSize=22;
            twitchNames=MakeButton("Viewer names",p,new Vector2(.51f,.29f),new Vector2(.93f,.40f),()=>{TwitchChat.ShowNames=!TwitchChat.ShowNames;RefreshTwitch();}).GetComponentInChildren<Text>();twitchNames.fontSize=22;
            // The streamer can switch off votes they don't want (detention, say).
            MakeButton("Back",p,new Vector2(.07f,.07f),new Vector2(.27f,.19f),()=>ShowTwitch(false));
            MakeButton("Votes",p,new Vector2(.29f,.07f),new Vector2(.49f,.19f),()=>ShowVotes(true)).GetComponentInChildren<Text>().fontSize=24;
            BuildVotes(dim.transform);
            twitchNotes=MakeButton("Chat notes",p,new Vector2(.51f,.07f),new Vector2(.93f,.19f),()=>{TwitchNoticeboard.NotesOn=!TwitchNoticeboard.NotesOn;RefreshTwitch();}).GetComponentInChildren<Text>();twitchNotes.fontSize=22;
            twitchPanel.SetActive(false);
        }
        void BuildVotes(Transform parent)
        {
            var bg=ImageRect("Vote switches",parent,new Vector2(.29f,.17f),new Vector2(.71f,.83f),Cream);votesPanel=bg.gameObject;
            var border=Rect("Pencil edge",bg.transform,Vector2.zero,Vector2.one).gameObject.AddComponent<SketchBorder>();border.color=Ink;border.raycastTarget=false;
            var p=bg.transform;
            Label("CHAT VOTES",p,new Vector2(.07f,.86f),new Vector2(.93f,.95f),40,Ink);
            var info=Label("Switch off anything you don't want chat to pick. Saved for next time.",p,new Vector2(.07f,.78f),new Vector2(.93f,.85f),19,Ink);info.alignment=TextAnchor.UpperLeft;
            var all=TwitchChaos.All;int rows=(all.Length+1)/2;float top=.76f,bottom=.23f,step=(top-bottom)/rows;
            for(int i=0;i<all.Length;i++)
            {
                var e=all[i];int col=i/rows,row=i%rows;float x=col==0?.07f:.51f,y=top-row*step;
                var label=MakeButton(TwitchChaos.Label(e),p,new Vector2(x,y-step+.01f),new Vector2(x+.42f,y),()=>{TwitchChaos.SetAllowed(e,!TwitchChaos.Allowed(e));RefreshVotes();}).GetComponentInChildren<Text>();
                label.fontSize=19;voteLabels[e]=label;
            }
            MakeButton("Back",p,new Vector2(.07f,.07f),new Vector2(.35f,.19f),()=>ShowVotes(false));
            votesPanel.SetActive(false);
        }
        void ShowVotes(bool show)
        {
            if(votesPanel==null)return;votesPanel.SetActive(show);
            if(show){RefreshVotes();EventSystem.current?.SetSelectedGameObject(voteLabels[TwitchChaos.All[0]].transform.parent.gameObject);}
            else EventSystem.current?.SetSelectedGameObject(twitchInput.gameObject);
        }
        void RefreshVotes()
        {
            foreach(var v in voteLabels){bool on=TwitchChaos.Allowed(v.Key);v.Value.text=TwitchChaos.Label(v.Key).ToUpperInvariant()+": "+(on?"ON":"OFF");v.Value.color=on?Ink:new Color(.45f,.42f,.36f);}
        }
        public void ShowTwitch(bool show)
        {
            if(twitchPanel==null)return;twitchPanel.SetActive(show);if(votesPanel!=null)votesPanel.SetActive(false);
            if(show){RefreshTwitch();EventSystem.current?.SetSelectedGameObject(twitchInput.gameObject);}
            else EventSystem.current?.SetSelectedGameObject(startButton.gameObject);
        }
        void ToggleTwitch()
        {
            var chat=TwitchChat.Instance;
            if(chat!=null&&chat.State!=TwitchChat.Status.Off&&TwitchChat.Normalise(twitchInput.text)==chat.Channel)chat.Disconnect();
            else TwitchChat.Ensure().Connect(twitchInput.text);
            RefreshTwitch();
        }
        void RefreshTwitchButton()
        {
            if(twitchButton==null)return;
            var chat=TwitchChat.Instance;var state=chat!=null?chat.State:TwitchChat.Status.Off;
            bool live=state==TwitchChat.Status.Connected;
            twitchButton.color=live?TwitchLavender:Cream;
            twitchButtonLabel.text=live?"TWITCH  #"+chat.Channel.ToUpperInvariant():"TWITCH";
            twitchCaption.text=state switch
            {
                TwitchChat.Status.Connected=>"LIVE CHAT  |  "+chat.ChatterCount+(chat.ChatterCount==1?" CHATTER":" CHATTERS")+"  |  "+chat.MessagesReceived+" MESSAGES",
                TwitchChat.Status.Connecting=>"CONNECTING TO #"+chat.Channel.ToUpperInvariant()+"...",
                TwitchChat.Status.Failed=>"CAN'T REACH TWITCH. RETRYING...",
                _=>"LET YOUR CHAT VOTE",
            };
        }
        void RefreshTwitch()
        {
            var chat=TwitchChat.Instance;var state=chat!=null?chat.State:TwitchChat.Status.Off;
            bool sameChannel=chat!=null&&TwitchChat.Normalise(twitchInput.text)==chat.Channel;
            twitchConnect.text=state!=TwitchChat.Status.Off&&sameChannel?"DISCONNECT":"CONNECT";
            twitchStatus.text=state switch
            {
                TwitchChat.Status.Connecting=>"Connecting to #"+chat.Channel+"...",
                TwitchChat.Status.Connected=>"Connected to #"+chat.Channel+". "+chat.MessagesReceived+" messages read.\nVotes start once the chase begins.",
                TwitchChat.Status.Failed=>"<color=#A03A2A>"+(string.IsNullOrEmpty(chat.LastError)?"Couldn't reach Twitch.":chat.LastError)+"</color>",
                _=>"Not connected.",
            };
            twitchHelp.text="CHAT CAN HELP: "+(TwitchChat.ChatCanHelp?"ON":"OFF");
            twitchNames.text="VIEWER NAMES: "+(TwitchChat.ShowNames?"ON":"OFF");
            twitchNotes.text="CHAT NOTES: "+(TwitchNoticeboard.NotesOn?"ON":"OFF");
        }
        static string EndingsText()
        {
            string Row(EndingUnlocks.Ending e,string label)=>EndingUnlocks.IsUnlocked(e)?"<color=#F7F0D4>"+label+"</color>":"<color=#6E695A>?</color>";
            return "<color=#F7F0D4>ENDINGS</color>\n1. "+Row(EndingUnlocks.Ending.Caught,"CAUGHT")
                +"\n2. "+Row(EndingUnlocks.Ending.Completed,"COMPLETED")
                +"\n3. "+Row(EndingUnlocks.Ending.FastRun,"FAST RUN")
                +"\n4. "+Row(EndingUnlocks.Ending.QuackEscape,"QUACK ESCAPE");
        }
        Button MakeButton(string text,Transform parent,Vector2 min,Vector2 max,UnityEngine.Events.UnityAction action)
        {
            var image=ImageRect(text,parent,min,max,Cream);var button=image.gameObject.AddComponent<Button>();
            button.targetGraphic=image;var colors=button.colors;colors.normalColor=Color.white;colors.highlightedColor=new Color(1,.87f,.51f);colors.selectedColor=colors.highlightedColor;colors.pressedColor=new Color(.8f,.66f,.35f);button.colors=colors;
            var border=Rect("Pencil edge",image.transform,Vector2.zero,Vector2.one).gameObject.AddComponent<SketchBorder>();border.color=Ink;border.raycastTarget=false;
            var label=Label(text.ToUpperInvariant(),image.transform,Vector2.zero,Vector2.one,32,Ink);label.alignment=TextAnchor.MiddleCenter;
            button.onClick.AddListener(action);return button;
        }
        static RectTransform Rect(string name,Transform parent,Vector2 min,Vector2 max)
        {var g=new GameObject(name,typeof(RectTransform));g.transform.SetParent(parent,false);var r=g.GetComponent<RectTransform>();r.anchorMin=min;r.anchorMax=max;r.offsetMin=r.offsetMax=Vector2.zero;return r;}
        static Image ImageRect(string name,Transform parent,Vector2 min,Vector2 max,Color color)
        {var i=Rect(name,parent,min,max).gameObject.AddComponent<Image>();i.color=color;return i;}
        static Text Label(string text,Transform parent,Vector2 min,Vector2 max,int size,Color color)
        {var t=Rect(text,parent,min,max).gameObject.AddComponent<Text>();t.font=SchoolTypography.Font;t.text=text;t.fontSize=size;t.color=color;t.alignment=TextAnchor.MiddleLeft;t.raycastTarget=false;return t;}
    }

    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class TitleInkShade:MaskableGraphic
    {
        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();var r=rectTransform.rect;
            float[] x={0,.30f,.65f,1};float[] a={.82f,.70f,.20f,0};
            for(int i=0;i<4;i++){var tint=new Color(.018f,.025f,.035f,a[i]);vh.AddVert(new Vector2(Mathf.Lerp(r.xMin,r.xMax,x[i]),r.yMin),tint,Vector2.zero);vh.AddVert(new Vector2(Mathf.Lerp(r.xMin,r.xMax,x[i]),r.yMax),tint,Vector2.zero);}
            for(int i=0;i<3;i++){int n=i*2;vh.AddTriangle(n,n+1,n+2);vh.AddTriangle(n+1,n+3,n+2);}
        }
    }
}
