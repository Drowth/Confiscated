using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

namespace Confiscated
{
    /// <summary>
    /// Full game only: the RC car. Selected on the hotbar, left click sets it down and puts the view inside it; WASD drives it for as long as the battery
    /// lasts. Staff who hear it go after it the way they go after the duck (ClockworkDecoy.Lure), following it as it moves,
    /// and stamp on it if they get a boot to it. The player is left standing where they were, in plain sight, the whole time.
    /// The car has its own camera (the player's is switched off, never moved) and keeps to the floor staff can walk on.
    /// Let go early and the car waits where it stopped with whatever charge it has left, to be picked back up with F; run
    /// flat or stamped on, and another one is put out on the desk it came from, so there is always a car to be had.
    /// It is also the only thing small enough for the school office air vent (AirVent).
    /// Lives on the player, added by PlayerInventory.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RcCarDriver : MonoBehaviour
    {
        public const int Capacity=1;
        public const float BatterySeconds=20,HearingRange=16;
        const float TopSpeed=5.5f,DuctSpeed=2.2f,ReverseSpeed=2.4f,Acceleration=9,TurnDegrees=150,WreckSeconds=30;
        /// <summary>How strongly the chase's VHS tape look lies over the car's view (the chase itself is .28). F8 scales or removes it.</summary>
        const float TapeLook=.3f;
        static readonly Color Paper=new(.94f,.91f,.79f),Ink=new(.08f,.12f,.1f),Chalk=new(.93f,.91f,.78f),Charge=new(.86f,.68f,.2f),Low=new(.72f,.2f,.16f);
        const string Another=" There's another on the teacher's desk in CLASSROOM 4.";
        static RcCarDriver instance;
        /// <summary>The player has a car somewhere: in the bag, under the controller, or waiting on the floor.</summary>
        public static bool Owned=>instance!=null&&instance.owned;
        public int Charges {get;private set;}
        public bool Driving {get;private set;}
        public float Battery {get;private set;}
        public GameObject Car {get;private set;}
        PlayerInteractor player;FirstPersonController movement;
        Camera carCamera;AudioSource motor,starter;bool recorded;Light headlights;
        float speed,nextLure,lastBump;bool announced;
        float charge=BatterySeconds;bool owned;
        GameObject hud;RectTransform fill;Image fillImage;Text label,warning;bool artFill;

        void Awake(){player=GetComponent<PlayerInteractor>();movement=GetComponent<FirstPersonController>();instance=this;}
        void OnDestroy(){Stop(null);if(hud!=null)Destroy(hud);if(instance==this)instance=null;}
        /// <summary>Hands the view back before anything else takes the player over (a catch, detention, a dialogue).</summary>
        public static void Abort(){if(instance!=null)instance.Stop(null);}
        public bool Collect()
        {
            if(Charges>=Capacity)return false;
            Charges++;charge=BatterySeconds;owned=true;ItemCodex.PickUp(Items.RcCar);
            return true;
        }
        /// <summary>The car put down with G, switched off, and picked back up (ItemHotbar).</summary>
        public bool Discard(){if(Charges==0)return false;Charges--;return true;}
        public bool Restore(){if(Charges>=Capacity)return false;Charges++;return true;}
        // Letting go is the same button that set it off: left click, or the pad's right trigger.
        static bool Pressed=>(Mouse.current!=null&&Mouse.current.leftButton.wasPressedThisFrame)||
            (Gamepad.current!=null&&Gamepad.current.rightTrigger.wasPressedThisFrame);
        int begunFrame=-1;

        void Update()
        {
            // Set off from the hotbar (ItemHotbar), never by a key of its own.
            if(!Driving)return;
            var game=GameManager.Instance;
            if(Car==null){Stop("");return;}
            if(game==null||!game.IsPlaying||ComicDialogue.IsActive){Stop(null);return;}
            // Something else may hand the controls back (the library shadow letting go): they stay with the car.
            player.InputLocked=true;if(movement!=null)movement.MovementLocked=movement.LookLocked=true;
            if(Time.timeScale<=0||PauseMenu.IsOpen)return;
            if(Pressed&&Time.frameCount!=begunFrame){Stop("You've let go of the controller.");return;}
            // Into the air vent, the key, and back out (AirVent): it may move the car, and whether it is in the duct.
            AirVent.Tick(this);bool duct=AirVent.InDuct;
            Drive(duct);
            // Only the motor runs the battery down: sitting still with the headlights on costs nothing, and crawling
            // through the duct costs half.
            if(Mathf.Abs(speed)>.15f)Battery-=Time.deltaTime*(duct?.5f:1);
            if(Battery<=0){Battery=0;Stop("");return;}
            // Nobody hears it from inside the wall.
            if(!duct&&Time.time>=nextLure)Call();
            ShowHud();
        }

        public bool Begin()
        {
            var game=GameManager.Instance;
            if(Driving||player==null||player.ViewCamera==null||player.InputLocked||ComicDialogue.IsActive||Time.timeScale<=0||
                Cursor.lockState!=CursorLockMode.Locked||game==null||!game.IsPlaying)return false;
            if(Charges==0){HudController.Instance?.SetStatus(owned?"Your RC car is where you left it. F picks it back up.":"No RC car."+Another,3);return false;}
            if(movement!=null&&(movement.Crouch>0||movement.MovementLocked||movement.LookLocked))
            {HudController.Instance?.SetStatus("Stand up to use the controller.",2);return false;}
            Vector3 forward=player.ViewCamera.transform.forward;forward.y=0;
            if(forward.sqrMagnitude<.01f)forward=transform.forward;
            forward.Normalize();
            if(!NavMesh.SamplePosition(transform.position,out var feet,.5f,NavMesh.AllAreas))
            {HudController.Instance?.SetStatus("No room to set the car down here.",2);return false;}
            // A step ahead where there's floor for it, otherwise at your feet.
            Vector3 at=feet.position;
            if(NavMesh.SamplePosition(transform.position+forward*.9f,out var ahead,.7f,NavMesh.AllAreas)&&!NavMesh.Raycast(feet.position,ahead.position,out _,NavMesh.AllAreas))at=ahead.position;

            Car=new GameObject("RC car"){layer=2};Car.transform.SetPositionAndRotation(at,Quaternion.LookRotation(forward));
            Distractions.Visual(Car.transform,true,Distractions.CarLength,false);
            var view=player.ViewCamera;
            // Its own object, not a child of the car: when the car is stamped flat there is still a camera for that frame.
            var seat=new GameObject("RC car camera");
            carCamera=seat.AddComponent<Camera>();carCamera.CopyFrom(view);carCamera.fieldOfView=78;carCamera.nearClipPlane=.04f;
            Seat();
            var from=view.GetUniversalAdditionalCameraData();var to=carCamera.GetUniversalAdditionalCameraData();
            to.renderPostProcessing=from.renderPostProcessing;to.antialiasing=from.antialiasing;to.antialiasingQuality=from.antialiasingQuality;
            to.renderShadows=from.renderShadows;to.volumeLayerMask=from.volumeLayerMask;to.requiresDepthTexture=from.requiresDepthTexture;
            // Everything that asks for Camera.main (the cutouts, the library dark, the shadow lights) follows the car.
            seat.tag="MainCamera";view.enabled=false;carCamera.enabled=true;
            // Heard in the hand, not in the room: the ears stay with the body, which is the point.
            // Headlights, on for as long as it's being driven: one warm beam from the nose, the torch's colour but shorter and wider.
            var lamps=new GameObject("RC car headlights");lamps.transform.SetParent(Car.transform,false);
            lamps.transform.localPosition=new Vector3(0,.13f,.2f);lamps.transform.localRotation=Quaternion.Euler(3,0,0);
            headlights=lamps.AddComponent<Light>();headlights.type=LightType.Spot;headlights.color=new Color(1,.93f,.76f);
            headlights.range=15;headlights.intensity=11;headlights.spotAngle=74;headlights.innerSpotAngle=42;
            headlights.shadows=LightShadows.Soft;headlights.shadowBias=.02f;headlights.shadowNormalBias=.04f;headlights.shadowNearPlane=.04f;
            headlights.renderMode=LightRenderMode.ForcePixel;
            motor=SchoolAudio.Create(Car);motor.clip=Distractions.Motor;motor.loop=true;motor.spatialBlend=0;
            // The recorded engine: the spin-up plays once, and the steady middle of the same take loops from the sample it ends on.
            var start=Resources.Load<AudioClip>("Audio/RCCarStart");recorded=Resources.Load<AudioClip>("Audio/RCCarMotor")!=null;
            motor.volume=recorded?.7f:.3f;
            if(start!=null&&recorded)
            {
                starter=SchoolAudio.Create(Car);starter.clip=start;starter.loop=false;starter.spatialBlend=0;starter.volume=.7f;
                double now=AudioSettings.dspTime+.05;starter.PlayScheduled(now);motor.PlayScheduled(now+(double)start.samples/start.frequency);
            }
            else motor.Play();

            HuntVhsEffect.CarView=TapeLook;
            Charges--;Driving=true;begunFrame=Time.frameCount;Battery=charge;speed=0;nextLure=0;announced=false;
            player.InputLocked=true;if(movement!=null)movement.MovementLocked=movement.LookLocked=true;
            ContextualControlHints.Used(ContextualControlHints.Action.Car);
            HudController.Instance?.SetPrompt(null);
            return true;
        }

        static readonly Vector3 SeatOffset=new(0,.3f,-.02f);
        void Seat()
        {
            if(carCamera==null||Car==null)return;
            carCamera.transform.SetPositionAndRotation(Car.transform.TransformPoint(SeatOffset),Car.transform.rotation*Quaternion.Euler(-7,0,0));
        }
        void LateUpdate(){if(Driving)Seat();}

        /// <summary>For the air vent: the car stops dead, and a clank is heard in the hand.</summary>
        public void Halt()=>speed=0;
        public void Clank(AudioClip clip,float volume){if(motor!=null&&clip!=null)motor.PlayOneShot(clip,volume);}
        /// <summary>A waiting car was stamped on, or this one ran flat: the desk in Classroom 4 has another.</summary>
        internal void Lost(string status)
        {
            if(!owned)return;
            owned=false;charge=BatterySeconds;
            foreach(var pickup in FindObjectsByType<DistractionPickup>(FindObjectsSortMode.None))if(pickup.car)pickup.PutBack();
            if(status!=null)HudController.Instance?.SetStatus(status+Another,4);
        }
        /// <summary>
        /// Back to your own eyes. With charge left the car waits where it stopped, switched off, for F to pick it back up
        /// (staff already after it may still get there first). Flat, it is left for whoever gets to it. A null status is silent;
        /// an empty one says only what became of the car.
        /// </summary>
        void Stop(string status)
        {
            if(!Driving)return;
            Driving=false;HuntVhsEffect.CarView=0;
            if(carCamera!=null)Destroy(carCamera.gameObject);
            carCamera=null;
            if(player!=null)
            {
                if(player.ViewCamera!=null)player.ViewCamera.enabled=true;
                player.InputLocked=false;player.SuppressActionsThisFrame();
            }
            if(movement!=null)movement.MovementLocked=movement.LookLocked=false;
            if(motor!=null)motor.Stop();
            if(headlights!=null)Destroy(headlights.gameObject);
            headlights=null;
            if(starter!=null)starter.Stop();
            if(hud!=null)hud.SetActive(false);
            AirVent.Eject(Car);
            var left=Car;Car=null;
            if(left==null)Lost(status==null?null:"He's stamped your car flat!");
            else if(Battery<1){Destroy(left,WreckSeconds);Lost(status==null?null:"The car's battery is flat.");}
            else
            {
                charge=Battery;ParkedCar.Make(left,this);
                if(!string.IsNullOrEmpty(status))HudController.Instance?.SetStatus(status+" F picks the car back up.",4);
            }
        }

        void Drive(bool duct)
        {
            var kb=Keyboard.current;var pad=Gamepad.current;float gas=0,steer=0;
            if(kb!=null)
            {
                gas=(kb.wKey.isPressed||kb.upArrowKey.isPressed?1:0)-(kb.sKey.isPressed||kb.downArrowKey.isPressed?1:0);
                steer=(kb.dKey.isPressed||kb.rightArrowKey.isPressed?1:0)-(kb.aKey.isPressed||kb.leftArrowKey.isPressed?1:0);
            }
            if(pad!=null){var stick=pad.leftStick.ReadValue();if(Mathf.Abs(stick.y)>.2f)gas=stick.y;if(Mathf.Abs(stick.x)>.2f)steer=stick.x;}
            float dt=Time.deltaTime;
            // The duct is tight: it crawls in there.
            speed=Mathf.MoveTowards(speed,gas>0?gas*(duct?DuctSpeed:TopSpeed):gas*(duct?DuctSpeed*.7f:ReverseSpeed),Acceleration*dt);
            // Steers like a car once it's rolling, and still creeps round on the spot so a wall is never a dead end.
            float grip=Mathf.Abs(speed)<.4f?.55f:Mathf.Sign(speed)*Mathf.Clamp01(Mathf.Abs(speed)/1.5f);
            var car=Car.transform;car.Rotate(0,steer*TurnDegrees*grip*dt,0,Space.World);
            Vector3 from=car.position,step=car.forward*speed*dt;
            if(step.sqrMagnitude>1e-8f)
            {
                Vector3 to=from+step;bool bumped=false;
                // The edge of the floor staff can walk on, then anything solid standing on it (a shut door, a bin, a teacher).
                // In the duct there is no such floor: only its walls, and the car is given its full width against them.
                if(!duct&&NavMesh.Raycast(from,to,out var edge,NavMesh.AllAreas)){to=edge.position;bumped=true;}
                else if(Physics.SphereCast(from+Vector3.up*.2f,duct?.16f:.1f,step.normalized,out var hit,step.magnitude+(duct?.1f:.18f),~(1<<2),QueryTriggerInteraction.Ignore)&&hit.normal.y<.5f&&!hit.transform.IsChildOf(transform))
                {to=from;bumped=true;}
                if(bumped)
                {
                    if(Mathf.Abs(speed)>(duct?1:2)&&Time.time-lastBump>.3f){lastBump=Time.time;if(duct)Clank(TempAudio.Thud,.5f);else TempAudio.PlayAt(TempAudio.Thud,from,.5f);}
                    speed*=.15f;
                }
                if(duct)to.y=from.y;
                else if(NavMesh.SamplePosition(to,out var ground,.4f,NavMesh.AllAreas))to=ground.position;else to=from;
                car.position=to;
            }
            if(motor!=null)motor.pitch=recorded?.92f+.28f*Mathf.Abs(speed)/TopSpeed:.75f+.9f*Mathf.Abs(speed)/TopSpeed;
        }

        void Call()
        {
            nextLure=Time.time+.5f;Vector3 at=Car.transform.position;
            NoiseEvents.Emit(at,HearingRange,ClockworkDecoy.LureSource);
            ClockworkDecoy.Lure(Car,at,HearingRange);
            if(announced)return;
            var run=SchoolRunController.Instance;if(run==null)return;
            bool caretaker=run.caretaker!=null&&run.caretaker.ToyTarget==Car,reed=run.secondStaff!=null&&run.secondStaff.ToyTarget==Car;
            if(!caretaker&&!reed)return;
            announced=true;HudController.Instance?.SetStatus((caretaker?"He's":"Mr Reed's")+" after the car! Lead him away!",3);
        }

        // ------------------------------------------------------------------ car view HUD

        /// <summary>Anyone hunting the player rather than the car, while the player stands there holding a controller.</summary>
        bool BodySpotted()
        {
            var run=SchoolRunController.Instance;if(run==null)return false;
            return Hunting(run.caretaker)||Hunting(run.secondStaff);
        }
        static bool Hunting(CaretakerAI staff)=>staff!=null&&staff.isActiveAndEnabled&&!staff.HuntingToy&&staff.Current==CaretakerAI.State.Chase;
        void ShowHud()
        {
            if(hud==null&&HudController.Instance!=null)BuildHud();
            if(hud==null)return;
            if(!hud.activeSelf)hud.SetActive(true);
            float left=Mathf.Clamp01(Battery/BatterySeconds);bool low=Battery<5;
            if(artFill)fillImage.fillAmount=left;else fill.anchorMax=new Vector2(left,1);
            fillImage.color=artFill?Color.white:low?Low:Charge;
            label.text=Mathf.CeilToInt(Battery)+"s";
            label.color=low&&Mathf.Repeat(Time.time*3,1)<.5f?Low:Chalk;
            bool spotted=BodySpotted();
            if(warning.gameObject.activeSelf!=spotted)warning.gameObject.SetActive(spotted);
            if(spotted)warning.color=new Color(1,.86f,.3f,.7f+.3f*Mathf.Abs(Mathf.Sin(Time.time*6)));
        }
        void BuildHud()
        {
            var parent=HudController.Instance.GetComponentInParent<Canvas>().transform;
            hud=new GameObject("RC car view",typeof(RectTransform));hud.transform.SetParent(parent,false);
            var all=hud.GetComponent<RectTransform>();all.anchorMin=Vector2.zero;all.anchorMax=Vector2.one;all.offsetMin=all.offsetMax=Vector2.zero;
            // The drawn frame if it has been made (Resources/Art/UI/T_UI_CarView), otherwise two plain bars.
            var frame=Resources.Load<Texture2D>("Art/UI/T_UI_CarView");
            if(frame!=null)
            {
                var image=Box("Frame",all,Vector2.zero,Vector2.one,Color.white);
                image.sprite=Sprite.Create(frame,new Rect(0,0,frame.width,frame.height),new Vector2(.5f,.5f),100);
            }
            else
            {
                var shade=new Color(.03f,.05f,.09f,.82f);
                Box("Top bar",all,new Vector2(0,.93f),Vector2.one,shade);Box("Bottom bar",all,Vector2.zero,new Vector2(1,.07f),shade);
            }
            // Battery, top centre: the drawn empty and full batteries wiped one over the other, or a plain bar.
            var meter=new GameObject("Battery",typeof(RectTransform)).GetComponent<RectTransform>();meter.SetParent(all,false);
            meter.anchorMin=meter.anchorMax=meter.pivot=new Vector2(.5f,1);meter.anchoredPosition=new Vector2(0,-84);meter.sizeDelta=new Vector2(260,65);
            var art=Resources.Load<Texture2D>("Art/UI/T_UI_CarBattery");
            if(art!=null)
            {
                int half=art.height/2;
                Box("Empty",meter,Vector2.zero,Vector2.one,Color.white).sprite=Sprite.Create(art,new Rect(0,half,art.width,half),new Vector2(.5f,.5f),100);
                fillImage=Box("Full",meter,Vector2.zero,Vector2.one,Color.white);
                fillImage.sprite=Sprite.Create(art,new Rect(0,0,art.width,half),new Vector2(.5f,.5f),100);
                fillImage.type=Image.Type.Filled;fillImage.fillMethod=Image.FillMethod.Horizontal;fillImage.fillOrigin=(int)Image.OriginHorizontal.Left;
                artFill=true;
            }
            else
            {
                meter.sizeDelta=new Vector2(240,34);
                Box("Case",meter,Vector2.zero,Vector2.one,Ink);
                var paper=Box("Paper",meter,Vector2.zero,Vector2.one,Paper).rectTransform;paper.offsetMin=new Vector2(4,4);paper.offsetMax=new Vector2(-4,-4);
                fillImage=Box("Charge",paper,Vector2.zero,Vector2.one,Charge);fill=fillImage.rectTransform;
                var nub=Box("Nub",meter,new Vector2(1,.25f),new Vector2(1,.75f),Ink).rectTransform;nub.offsetMin=Vector2.zero;nub.offsetMax=new Vector2(8,0);
            }
            label=Words("Seconds",meter,new Vector2(1,.5f),new Vector2(0,.5f),new Vector2(18,0),new Vector2(90,40),30,TextAnchor.MiddleLeft);
            warning=Words("Spotted",all,new Vector2(.5f,.5f),new Vector2(.5f,.5f),new Vector2(0,130),new Vector2(1100,60),40,TextAnchor.MiddleCenter);
            warning.text="HE'S SEEN YOU!  Left click and run!";warning.gameObject.SetActive(false);
            // What the keys do, bottom centre.
            var keys=KeyCapHints.Row(all,36,22,Chalk,("WASD","drive"),("LMB","let go"));
            keys.anchorMin=keys.anchorMax=keys.pivot=new Vector2(.5f,0);keys.anchoredPosition=new Vector2(0,96);
            var fit=keys.gameObject.AddComponent<ContentSizeFitter>();fit.horizontalFit=fit.verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            foreach(var t in keys.GetComponentsInChildren<Text>()){if(t.name=="Letter")continue;Shadowed(t);}
            hud.SetActive(false);
        }
        static Image Box(string name,RectTransform parent,Vector2 min,Vector2 max,Color colour)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Image));go.transform.SetParent(parent,false);
            var r=go.GetComponent<RectTransform>();r.anchorMin=min;r.anchorMax=max;r.offsetMin=r.offsetMax=Vector2.zero;
            var image=go.GetComponent<Image>();image.color=colour;image.raycastTarget=false;return image;
        }
        static Text Words(string name,RectTransform parent,Vector2 anchor,Vector2 pivot,Vector2 offset,Vector2 size,int fontSize,TextAnchor align)
        {
            var go=new GameObject(name,typeof(RectTransform),typeof(Text));go.transform.SetParent(parent,false);
            var r=go.GetComponent<RectTransform>();r.anchorMin=r.anchorMax=anchor;r.pivot=pivot;r.anchoredPosition=offset;r.sizeDelta=size;
            var t=go.GetComponent<Text>();t.font=SchoolTypography.Font;t.fontSize=fontSize;t.fontStyle=FontStyle.Bold;t.alignment=align;t.color=Chalk;t.raycastTarget=false;
            t.horizontalOverflow=HorizontalWrapMode.Overflow;Shadowed(t);return t;
        }
        static void Shadowed(Text t){var o=t.gameObject.AddComponent<Outline>();o.effectColor=new Color(0,0,0,.85f);o.effectDistance=new Vector2(1.5f,-1.5f);}
    }

    /// <summary>The car after the controller was let go: switched off where it stopped, charge kept, until F takes it back.</summary>
    public sealed class ParkedCar : Interactable
    {
        RcCarDriver owner;bool taken;
        public static void Make(GameObject car,RcCarDriver owner)
        {
            // A trigger on the Ignore Raycast layer, like anything put down with G: it blocks nobody.
            var reach=car.AddComponent<SphereCollider>();reach.isTrigger=true;reach.radius=.32f;reach.center=new Vector3(0,.2f,0);
            car.AddComponent<ParkedCar>().owner=owner;
        }
        bool Room=>owner!=null&&owner.Charges<RcCarDriver.Capacity;
        public override string GetPrompt(PlayerInteractor p)=>Room?"F: pick the RC car back up":"You can't carry another one.";
        public override bool CanInteract(PlayerInteractor p)=>Room;
        public override void Interact(PlayerInteractor p)
        {
            if(!Room||!owner.Restore())return;
            taken=true;TempAudio.Grab(transform.position);Destroy(gameObject);
        }
        // Stamped flat before it was fetched. (The school being torn down also lands here; there is nobody left to tell.)
        void OnDestroy(){if(!taken&&owner!=null&&gameObject.scene.isLoaded)owner.Lost("He's stamped your car flat!");}
    }
}
