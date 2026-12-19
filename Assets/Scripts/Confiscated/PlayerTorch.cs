using UnityEngine;
using UnityEngine.InputSystem;
namespace Confiscated
{
    [DisallowMultipleComponent]
    public sealed class PlayerTorch : MonoBehaviour
    {
        PlayerInteractor player;
        PlayerInventory inventory;
        GameObject model;
        Light beam;
        bool on,wasCarried,wasHeld,flat;
        float baseIntensity=16;
        ItemHotbar hotbar;
        ItemHotbar Hotbar=>hotbar!=null?hotbar:hotbar=ItemHotbar.On(this);
        // Held-torch motion (full game; amounts doubled 2026-12-18, the first pass was too slight to notice): it bobs with each stride, trails a turn of the head and leans with a sidestep.
        static readonly Vector3 HeldPosition=new Vector3(-.23f,-.22f,.40f);
        static readonly Quaternion HeldRotation=Quaternion.Euler(-3,5,-8);
        FirstPersonController body;ChaseCamera comfort;
        Vector2 look,drift;float lastYaw,lastPitch,stride,bob,raise;
        // Day play only (Docs/LibraryMaze.md): a battery like the stamina bar, so the torch cannot hold the library
        // shadow off for ever. Night (Dark Mode) keeps its unlimited torch.
        public const float LightSeconds=20,RechargeSeconds=30,WarnFraction=.2f,RestartFraction=.25f;
        public static bool Limited=>!SchoolGameMode.Dark;
        public float Battery {get;private set;}=1;
        public bool Flat=>flat;
        /// <summary>Tests: skip the wait for a drain or a recharge.</summary>
        public void SetBattery(float value){Battery=Mathf.Clamp01(value);if(Battery>=RestartFraction)flat=false;}
        public bool HasTorch=>inventory!=null&&inventory.HasCarried(InventoryItemKind.Torch);
        /// <summary>Full game: the torch only shines while it's the selected hotbar item (ItemHotbar). The demo lights it from anywhere on you.</summary>
        public bool InHand=>DemoBuild.On?HasTorch:HasTorch&&Hotbar!=null&&Hotbar.IsSelected(ItemHotbar.Item.Torch);
        public bool IsOn=>beam!=null&&beam.enabled;
        public Light Beam=>beam;
        public void Configure(GameObject prefab)
        {
            if(beam!=null)return;
            player=GetComponent<PlayerInteractor>();inventory=GetComponent<PlayerInventory>();
            body=GetComponent<FirstPersonController>();comfort=GetComponent<ChaseCamera>();
            var g=new GameObject("Player torch beam");g.transform.SetParent(player.ViewCamera.transform,false);
            g.transform.localPosition=new Vector3(.09f,-.07f,.12f);
            beam=g.AddComponent<Light>();beam.type=LightType.Spot;beam.color=new Color(1,.93f,.76f);
            beam.range=24;beam.intensity=16;beam.spotAngle=56;beam.innerSpotAngle=30;
            beam.shadows=LightShadows.Soft;beam.shadowBias=.02f;beam.shadowNormalBias=.04f;beam.shadowNearPlane=.04f;
            beam.renderMode=LightRenderMode.ForcePixel;beam.enabled=false;
            if(prefab!=null)
            {
                model=Instantiate(prefab,player.ViewCamera.transform);model.name="Held torch";
                model.transform.localPosition=HeldPosition;model.transform.localRotation=HeldRotation;model.SetActive(false);
            }
        }
        public bool Toggle()
        {
            if(GameManager.Instance==null||!GameManager.Instance.IsPlaying||player.InputLocked||ComicDialogue.IsActive||Time.timeScale<=0)return false;
            if(!HasTorch){HudController.Instance?.SetStatus(SchoolGameMode.Dark?"Follow the amber light to your locker. Press F, then move the torch into your satchel.":"Your torch is in your locker. Press F at the locker, then move it into your satchel.",6);return false;}
            if(!InHand)
            {
                // Asked for while it's away (tests, scripted moments): select it and switch it on. A left click only gets here with it selected.
                if(Hotbar==null||!Hotbar.Select(ItemHotbar.Item.Torch))return false;
                ContextualControlHints.Used(ContextualControlHints.Action.Torch);
                if(flat){HudController.Instance?.SetStatus("Torch in hand, but its battery's flat. Give it a moment.",3);return true;}
                on=true;return true;
            }
            if(!on&&flat){HudController.Instance?.SetStatus("Torch battery's flat. Give it a moment to recharge.",3);return false;}
            on=!on;ContextualControlHints.Used(ContextualControlHints.Action.Torch);return true;
        }
        /// <summary>Full game: the torch is put away, switched off. Selecting it on the hotbar takes it out again.</summary>
        public bool PutAway()
        {
            if(DemoBuild.On||!InHand||GameManager.Instance==null||!GameManager.Instance.IsPlaying||player.InputLocked||ComicDialogue.IsActive||Time.timeScale<=0)return false;
            Hotbar.PutAway();on=false;return true;
        }
        // The demo's T key. The full game selects the torch on the hotbar and switches it with a left click (ItemHotbar).
        void Update(){if(DemoBuild.On&&Keyboard.current!=null&&Keyboard.current.tKey.wasPressedThisFrame)Toggle();}
        /// <summary>Moves the held model (and, a little, the beam) with the player. Camera effects set to off still leaves a gentle version.</summary>
        void Sway(bool held)
        {
            float dt=Time.deltaTime;var cam=player.ViewCamera.transform;
            float yaw=transform.eulerAngles.y,pitch=cam.localEulerAngles.x;
            if(dt>0)
            {
                raise=Mathf.MoveTowards(raise,held?1:0,dt/.2f);
                // Turning the head: the torch trails behind, then catches up.
                var turn=Vector2.ClampMagnitude(new Vector2(Mathf.DeltaAngle(lastYaw,yaw),Mathf.DeltaAngle(lastPitch,pitch))/(dt*120),1);
                look=Vector2.Lerp(look,turn,1-Mathf.Exp(-dt*9));
                // The stride comes from the body (FirstPersonController), so the torch, the head bob and the footsteps keep one rhythm.
                Vector3 v=body!=null?transform.InverseTransformDirection(body.GroundVelocity):Vector3.zero;v.y=0;
                if(body!=null){stride=body.StridePhase-.6f;bob=body.StrideAmount;}
                drift=Vector2.Lerp(drift,Vector2.ClampMagnitude(new Vector2(v.x,v.z)/4,1),1-Mathf.Exp(-dt*7));
            }
            lastYaw=yaw;lastPitch=pitch;
            float k=comfort!=null?Mathf.Lerp(.4f,1,comfort.intensity):1;
            float swing=Mathf.Sin(stride)*bob,step=Mathf.Cos(stride*2)*bob,breath=Mathf.Sin(Time.time*1.7f);
            if(model!=null)
            {
                float down=1-Mathf.SmoothStep(0,1,raise);
                model.transform.localPosition=HeldPosition+k*new Vector3(swing*.016f-look.x*.022f-drift.x*.012f,step*.011f+breath*.002f+look.y*.015f,-drift.y*.014f)+Vector3.down*(down*.32f);
                model.transform.localRotation=HeldRotation*Quaternion.Euler(k*(-look.y*3.5f+step*1.5f)+down*25,k*-look.x*5,k*(swing*2.6f-drift.x*3.5f));
            }
            if(beam!=null)beam.transform.localRotation=Quaternion.Euler(k*(-look.y*1.2f+step*.25f),k*(-look.x*1.6f+swing*.35f),0);
        }
        void LateUpdate()
        {
            bool carried=HasTorch;
            bool held=InHand;
            if(carried&&!wasCarried)
            {
                if(DemoBuild.On){on=!Limited;HudController.Instance?.SetStatus(Limited?"Torch collected. Press T to turn it on / off. Its battery drains while it's on.":"Torch collected. Press T to turn it on / off.",7);}
                else HudController.Instance?.SetStatus(Limited?"Torch collected. Pick it with 5 or the mouse wheel, then left click switches it on. Its battery drains while it's on.":"Torch collected. Pick it with 5 or the mouse wheel. Left click switches it on and off.",7);
            }
            // Dark Mode: a torch put in your hand comes on by itself.
            if(held&&!wasHeld&&!DemoBuild.On)on|=!Limited;
            if(!held)on=false;wasCarried=carried;wasHeld=held;
            bool playing=GameManager.Instance!=null&&GameManager.Instance.IsPlaying;
            if(Limited&&playing&&Time.timeScale>0)
            {
                if(on&&held){Battery=Mathf.Max(0,Battery-Time.deltaTime/LightSeconds);if(Battery<=0){on=false;flat=true;HudController.Instance?.SetStatus("The torch dies.",2.5f);}}
                else Battery=Mathf.Min(1,Battery+Time.deltaTime/RechargeSeconds);
                if(flat&&Battery>=RestartFraction)flat=false;
            }
            else if(!Limited){Battery=1;flat=false;}
            if(beam!=null)
            {
                beam.enabled=playing&&held&&on;
                // Low battery: the beam browns out and stutters.
                float low=Limited&&Battery<WarnFraction?Battery/WarnFraction:1;
                bool stutter=Limited&&Battery<WarnFraction&&Mathf.PerlinNoise(Time.time*9,0)>.72f;
                // The library's darkness pulls exposure right down; the beam is lifted to match, so it still reads.
                beam.intensity=baseIntensity*Mathf.Lerp(.45f,1,low)*(stutter?.15f:1)*LibraryDarkness.LiftFactor;
            }
            if(DemoBuild.On){if(model!=null)model.SetActive(playing&&held&&!player.InputLocked);return;}
            // Full game: the torch rises into view and sinks away as it is taken out and put back.
            if(beam==null)return;
            Sway(held);
            if(model!=null)model.SetActive(playing&&raise>0&&!player.InputLocked);
        }
        void OnDestroy(){if(beam!=null)Destroy(beam.gameObject);if(model!=null)Destroy(model);}
    }
}
