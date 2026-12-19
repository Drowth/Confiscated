using UnityEngine;
using UnityEngine.AI;
using UnityEngine.InputSystem;

namespace Confiscated
{
    /// <summary>
    /// Full game only (inventory pass, 2026-12-19): one way to use everything on the hotbar. The mouse wheel or the number
    /// on a square selects it (its number again puts it away), left click uses whatever is selected, G puts it down on the
    /// floor, and right click does nothing. Nothing selects itself: a new item takes its square and waits there.
    /// Pad: the bumpers select, right trigger uses, d-pad down drops. The demo keeps each item's own keys.
    /// Lives on the player, added by PlayerInventory.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ItemHotbar : MonoBehaviour
    {
        public enum Item{None=-1,Duck,Glue,Ball,Car,Torch}
        public const int Count=5;
        static readonly string[] Names={"Wind-up duck","Glue","Bouncy ball","RC car","Torch"};
        static readonly string[] Ids={Items.Duck,Items.Glue,Items.Ball,Items.RcCar,Items.Torch};
        public static string Name(Item item)=>item==Item.None?"":Names[(int)item];
        public static string Id(Item item)=>item==Item.None?null:Ids[(int)item];
        /// <summary>The number key on the item's square.</summary>
        public static string Number(Item item)=>((int)item+1).ToString();
        /// <summary>The player's hotbar, or null in the demo.</summary>
        public static ItemHotbar On(Component player)=>DemoBuild.On||player==null?null:player.GetComponent<ItemHotbar>();

        public Item Selected{get;private set;}=Item.None;
        readonly bool[] seen=new bool[Count];
        PlayerInteractor player;PlayerInventory inventory;
        ClockworkDecoy decoy;GlueDeployer glue;BallThrower ball;RcCarDriver car;PlayerTorch torch;
        bool wasReady;float nextScroll;

        void Awake(){player=GetComponent<PlayerInteractor>();inventory=GetComponent<PlayerInventory>();}
        void Fetch()
        {
            if(decoy==null)decoy=GetComponent<ClockworkDecoy>();
            if(glue==null)glue=GetComponent<GlueDeployer>();
            if(ball==null)ball=GetComponent<BallThrower>();
            if(car==null)car=GetComponent<RcCarDriver>();
            if(torch==null)torch=GetComponent<PlayerTorch>();
        }
        public int Amount(Item item)
        {
            Fetch();
            return item switch
            {
                Item.Duck=>decoy!=null?decoy.Charges:0,
                Item.Glue=>glue!=null?glue.Charges:0,
                Item.Ball=>ball!=null?ball.Charges:0,
                Item.Car=>car!=null?car.Charges:0,
                Item.Torch=>torch!=null&&torch.HasTorch?1:0,
                _=>0
            };
        }
        /// <summary>The square is on the bar: the item has been carried at some point this run.</summary>
        public bool Has(Item item)=>item!=Item.None&&(seen[(int)item]|=Amount(item)>0);
        public bool IsSelected(Item item)=>Selected==item;
        /// <summary>False if that square isn't on the bar yet.</summary>
        public bool Select(Item item)
        {
            if(item==Item.None){Selected=Item.None;return true;}
            if(!Has(item))return false;
            if(Selected!=item){Selected=item;ContextualControlHints.Used(ContextualControlHints.Action.Select);}
            return true;
        }
        public void PutAway()=>Selected=Item.None;
        /// <summary>The next square along that's on the bar, wrapping round.</summary>
        public void Cycle(int step)
        {
            int from=Selected==Item.None?(step>0?-1:Count):(int)Selected;
            for(int i=1;i<=Count;i++)
            {
                var next=(Item)(((from+step*i)%Count+Count)%Count);
                if(Has(next)){Select(next);return;}
            }
        }

        bool Ready
        {
            get
            {
                var game=GameManager.Instance;
                return game!=null&&game.IsPlaying&&player!=null&&!player.InputLocked&&!ComicDialogue.IsActive&&!PauseMenu.IsOpen&&
                    Time.timeScale>0&&Cursor.lockState==CursorLockMode.Locked;
            }
        }
        void Update()
        {
            for(int i=0;i<Count;i++)Has((Item)i);
            // The click that closes a balloon, the bag or the pause page must not also throw something.
            bool ready=Ready,act=ready&&wasReady;wasReady=ready;
            if(!act)return;
            var kb=Keyboard.current;var mouse=Mouse.current;var pad=Gamepad.current;
            if(kb!=null)for(int i=0;i<Count;i++)if(kb[Key.Digit1+i].wasPressedThisFrame)
            {
                // Its own number again puts it away.
                if(Selected==(Item)i)PutAway();else Select((Item)i);
            }
            float wheel=mouse!=null?mouse.scroll.ReadValue().y:0;
            if(wheel!=0&&Time.unscaledTime>=nextScroll){nextScroll=Time.unscaledTime+.08f;Cycle(wheel<0?1:-1);}
            if(pad!=null)
            {
                if(pad.rightShoulder.wasPressedThisFrame)Cycle(1);
                if(pad.leftShoulder.wasPressedThisFrame)Cycle(-1);
            }
            if((mouse!=null&&mouse.leftButton.wasPressedThisFrame)||(pad!=null&&pad.rightTrigger.wasPressedThisFrame))Use();
            if((kb!=null&&kb.gKey.wasPressedThisFrame)||(pad!=null&&pad.dpad.down.wasPressedThisFrame))Drop();
        }

        /// <summary>Left click: whatever the selected item does.</summary>
        public bool Use()
        {
            Fetch();
            if(Selected==Item.None)
            {
                // Clicking at a door or a pickup gets the F prompt that's already on screen, not a lecture.
                if(player.Target==null)for(int i=0;i<Count;i++)if(Amount((Item)i)>0)
                {HudController.Instance?.SetStatus("Nothing in your hand. Pick an item with the mouse wheel or its number.",3);break;}
                return false;
            }
            bool done=Selected switch
            {
                Item.Duck=>decoy!=null&&decoy.Deploy(),
                Item.Glue=>glue!=null&&glue.Deploy(),
                Item.Ball=>ball!=null&&ball.Throw(),
                Item.Car=>car!=null&&car.Begin(),
                Item.Torch=>torch!=null&&torch.Toggle(),
                _=>false
            };
            if(done)ContextualControlHints.Used(ContextualControlHints.Action.Use);
            return done;
        }

        /// <summary>G: one of the selected item goes on the floor in front of you, where F picks it back up.</summary>
        public bool Drop()
        {
            Fetch();
            if(Selected==Item.None||Amount(Selected)==0)return false;
            Vector3 forward=player.ViewCamera!=null?player.ViewCamera.transform.forward:transform.forward;forward.y=0;
            if(forward.sqrMagnitude<.01f)forward=transform.forward;
            forward.Normalize();
            if(!NavMesh.SamplePosition(transform.position,out var feet,.6f,NavMesh.AllAreas))
            {HudController.Instance?.SetStatus("No room to put that down here.",2);return false;}
            // A step ahead where there's open floor for it, otherwise at your feet.
            Vector3 at=feet.position;
            if(NavMesh.SamplePosition(transform.position+forward*.8f,out var ahead,.6f,NavMesh.AllAreas)&&!NavMesh.Raycast(feet.position,ahead.position,out _,NavMesh.AllAreas)&&
                !Physics.Linecast(transform.position+Vector3.up*.4f,ahead.position+Vector3.up*.4f,~(1<<2),QueryTriggerInteraction.Ignore))at=ahead.position;
            InventoryItemDefinition definition=null;bool taken;
            switch(Selected)
            {
                case Item.Duck:taken=decoy.Discard();break;
                case Item.Glue:taken=glue.Discard();break;
                case Item.Ball:taken=ball.Discard();break;
                case Item.Car:taken=car.Discard();break;
                default:definition=inventory.Carried(InventoryItemKind.Torch);taken=definition!=null;if(taken)inventory.RemoveCarried(InventoryItemKind.Torch);break;
            }
            if(!taken)return false;
            DroppedItem.Make(Selected,definition,at);
            TempAudio.PlayAt(TempAudio.Thud,at,.25f);
            ContextualControlHints.Used(ContextualControlHints.Action.Drop);
            HudController.Instance?.SetStatus(Name(Selected)+" put down. F picks it back up.",3);
            return true;
        }
    }

    /// <summary>Something put down with G: it waits on the floor, silent, until the player takes it back with F.</summary>
    public sealed class DroppedItem : Interactable
    {
        public ItemHotbar.Item item;
        public InventoryItemDefinition definition;
        public static DroppedItem Make(ItemHotbar.Item item,InventoryItemDefinition definition,Vector3 floor)
        {
            // Ignore Raycast layer and a trigger: it never blocks a body, a sight line or the glue's wall probes.
            var go=new GameObject("Dropped "+ItemHotbar.Name(item).ToLowerInvariant()){layer=2};go.transform.position=floor;
            var reach=go.AddComponent<SphereCollider>();reach.isTrigger=true;reach.radius=.32f;reach.center=new Vector3(0,.2f,0);
            var display=new GameObject("Display"){layer=2};display.transform.SetParent(go.transform,false);
            bool model=item==ItemHotbar.Item.Ball||item==ItemHotbar.Item.Car;
            if(model)Distractions.Visual(display.transform,item==ItemHotbar.Item.Car,item==ItemHotbar.Item.Car?Distractions.CarLength:Distractions.BallSize+.04f,false);
            else
            {
                // Its picture from the catalogue, stood up on the floor and turned to whoever is looking.
                var card=new GameObject("Picture"){layer=2};card.transform.SetParent(display.transform,false);
                var picture=ItemCatalogue.Get(ItemHotbar.Id(item))?.picture;
                var drawn=card.AddComponent<SpriteRenderer>();drawn.sprite=picture;
                if(picture!=null&&picture.bounds.size.y>1e-4f){card.transform.localScale=Vector3.one*(.3f/picture.bounds.size.y);card.transform.localPosition=new Vector3(0,.16f,0);}
                card.AddComponent<BillboardY>();
            }
            var motion=display.AddComponent<CollectibleMotion>();motion.spin=model;
            var dropped=go.AddComponent<DroppedItem>();dropped.item=item;dropped.definition=definition;
            return dropped;
        }
        bool Room(PlayerInteractor p)
        {
            switch(item)
            {
                case ItemHotbar.Item.Duck:return p.GetComponent<ClockworkDecoy>().Charges<3;
                case ItemHotbar.Item.Glue:return p.GetComponent<GlueDeployer>().Charges<GlueDeployer.Capacity;
                case ItemHotbar.Item.Ball:var thrower=p.GetComponent<BallThrower>();return thrower!=null&&thrower.Charges<BallThrower.Capacity;
                case ItemHotbar.Item.Car:var driver=p.GetComponent<RcCarDriver>();return driver!=null&&driver.Charges<RcCarDriver.Capacity;
                default:var bag=p.GetComponent<PlayerInventory>();return bag!=null&&bag.HasRoom;
            }
        }
        public override string GetPrompt(PlayerInteractor p)=>Room(p)?"F: pick the "+ItemHotbar.Name(item).ToLowerInvariant()+" back up":
            item==ItemHotbar.Item.Torch?"Your satchel is full.":"You can't carry another one.";
        public override bool CanInteract(PlayerInteractor p)=>Room(p);
        public override void Interact(PlayerInteractor p)
        {
            if(!Room(p))return;
            bool back=item switch
            {
                ItemHotbar.Item.Duck=>p.GetComponent<ClockworkDecoy>().Restore(),
                ItemHotbar.Item.Glue=>p.GetComponent<GlueDeployer>().Restore(),
                ItemHotbar.Item.Ball=>p.GetComponent<BallThrower>().TakeBack(),
                ItemHotbar.Item.Car=>p.GetComponent<RcCarDriver>().Restore(),
                _=>definition!=null&&p.GetComponent<PlayerInventory>().Collect(definition)
            };
            if(!back)return;
            if(item!=ItemHotbar.Item.Ball)TempAudio.PlayAt(TempAudio.Pickup,transform.position,.5f);
            Destroy(gameObject);
        }
    }
}
