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
        // Day play only (Docs/LibraryMaze.md): a battery like the stamina bar, so the torch cannot hold the library
        // shadow off for ever. Night (Dark Mode) keeps its unlimited torch.
        public const float LightSeconds=20,RechargeSeconds=30,WarnFraction=.2f,RestartFraction=.25f;
        public static bool Limited=>!SchoolGameMode.Dark;
        public float Battery {get;private set;}=1;
        public bool Flat=>flat;
        /// <summary>Tests: skip the wait for a drain or a recharge.</summary>
        public void SetBattery(float value){Battery=Mathf.Clamp01(value);if(Battery>=RestartFraction)flat=false;}
        public bool HasTorch=>inventory!=null&&inventory.HasCarried(InventoryItemKind.Torch);
        /// <summary>Full game: the torch only shines from the IN HAND square; T takes it out of the satchel. The demo lights it from anywhere on you.</summary>
        public bool InHand=>DemoBuild.On?HasTorch:inventory!=null&&inventory.IsEquipped(InventoryItemKind.Torch);
        public bool IsOn=>beam!=null&&beam.enabled;
        public Light Beam=>beam;
        public void Configure(GameObject prefab)
        {
            if(beam!=null)return;
            player=GetComponent<PlayerInteractor>();inventory=GetComponent<PlayerInventory>();
            var g=new GameObject("Player torch beam");g.transform.SetParent(player.ViewCamera.transform,false);
            g.transform.localPosition=new Vector3(.09f,-.07f,.12f);
            beam=g.AddComponent<Light>();beam.type=LightType.Spot;beam.color=new Color(1,.93f,.76f);
            beam.range=24;beam.intensity=16;beam.spotAngle=56;beam.innerSpotAngle=30;
            beam.shadows=LightShadows.Soft;beam.shadowBias=.02f;beam.shadowNormalBias=.04f;beam.shadowNearPlane=.04f;
            beam.renderMode=LightRenderMode.ForcePixel;beam.enabled=false;
            if(prefab!=null)
            {
                model=Instantiate(prefab,player.ViewCamera.transform);model.name="Held torch";
                model.transform.localPosition=new Vector3(-.23f,-.22f,.40f);model.transform.localRotation=Quaternion.Euler(-3,5,-8);model.SetActive(false);
            }
        }
        public bool Toggle()
        {
            if(GameManager.Instance==null||!GameManager.Instance.IsPlaying||player.InputLocked||ComicDialogue.IsActive||Time.timeScale<=0)return false;
            if(!HasTorch){HudController.Instance?.SetStatus(SchoolGameMode.Dark?"Follow the amber light to your locker. Press F, then move the torch into your satchel.":"Your torch is in your locker. Press F at the locker, then move it into your satchel.",6);return false;}
            if(!InHand)
            {
                // T with the torch in the satchel: take it out (the held item swaps into its square) and switch it on.
                if(!inventory.Equip(InventoryItemKind.Torch))return false;
                ContextualControlHints.Used(ContextualControlHints.Action.Torch);
                if(flat){HudController.Instance?.SetStatus("Torch in hand, but its battery's flat. Give it a moment.",3);return true;}
                on=true;return true;
            }
            if(!on&&flat){HudController.Instance?.SetStatus("Torch battery's flat. Give it a moment to recharge.",3);return false;}
            on=!on;ContextualControlHints.Used(ContextualControlHints.Action.Torch);return true;
        }
        void Update(){if(Keyboard.current!=null&&Keyboard.current.tKey.wasPressedThisFrame)Toggle();}
        void LateUpdate()
        {
            bool carried=HasTorch;
            // Full game: a newly collected torch goes straight into an empty hand.
            if(carried&&!wasCarried&&!DemoBuild.On&&inventory.Equipped==null)inventory.Equip(InventoryItemKind.Torch);
            bool held=InHand;
            if(carried&&!wasCarried)
            {
                if(DemoBuild.On){on=!Limited;HudController.Instance?.SetStatus(Limited?"Torch collected. Press T to turn it on / off. Its battery drains while it's on.":"Torch collected. Press T to turn it on / off.",7);}
                else HudController.Instance?.SetStatus(Limited?"Torch collected. Press T to switch it on. Its battery drains while it's on.":"Torch collected. T switches it on and off.",7);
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
            if(model!=null)model.SetActive(playing&&held&&!player.InputLocked);
        }
        void OnDestroy(){if(beam!=null)Destroy(beam.gameObject);if(model!=null)Destroy(model);}
    }
}
