using UnityEngine;

namespace Confiscated
{
    /// <summary>
    /// The sixth belonging, and not Smith's: a 1986 satchel the caretaker never gave back. It only turns up in his office
    /// once the reflection room can be opened (<see cref="IsolationRoom.Open"/>: Dark Mode, every picture voice heard),
    /// on the desk under the newspaper clipping. Built in code so the hand-built scene is not touched. It is a flat
    /// cutout of its drawing (<see cref="ArtPath"/>), like the characters, unless a 3D prefab exists at Resources/Art/Satchel.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SatchelPickup : Interactable
    {
        /// <summary>Smith is carrying it this run.</summary>
        public static bool Held {get;private set;}
        /// <summary>It is part of this run at all: shows the sixth box on the belongings list.</summary>
        public static bool InPlay=>Held||Returned||IsolationRoom.Open;
        /// <summary>Smith has put it back on her desk in the reflection room.</summary>
        public static bool Returned {get;private set;}
        public static bool GiveBack(){if(!Held)return false;Held=false;Returned=true;return true;}
        public const string ArtPath="Art/SatchelCutout",IconPath="Art/UI/T_UI_Belonging_Satchel";
        static readonly Vector3 ClippingSpot=new(-39.05f,1.57f,75.66f);
        GameObject visual;
        BoxCollider grab;
        bool placed;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] static void Reset()=>Held=Returned=false;

        public static void Install(SchoolRunController owner)
        {
            Held=Returned=false;
            if(DemoBuild.On||owner==null||FindFirstObjectByType<SatchelPickup>()!=null)return;
            SatchelReturn.Install();
            var root=new GameObject("Satchel (sixth belonging)");
            var pickup=root.AddComponent<SatchelPickup>();
            pickup.grab=root.AddComponent<BoxCollider>();pickup.grab.center=new Vector3(0,.14f,0);pickup.grab.size=new Vector3(.46f,.34f,.26f);pickup.grab.enabled=false;
        }

        public override string GetPrompt(PlayerInteractor player)=>Held||Returned||!IsolationRoom.Open?null:"F: take the old satchel";
        public override bool CanInteract(PlayerInteractor player)=>!Held&&!Returned&&IsolationRoom.Open;
        public override void Interact(PlayerInteractor player)
        {
            if(!CanInteract(player))return;
            Held=true;Show(false);
            SchoolRunController.Instance?.GetComponent<EscapeRunFeedback>()?.PickupCue();
            HudController.Instance?.SetStatus("Taken: an old satchel. It isn't yours.",5);
            PlayerThoughts.Instance?.Think("There's a name tag, but it's thick with dust. I know where this belongs.");
        }

        void Update()
        {
            bool want=!Held&&!Returned&&IsolationRoom.Open;
            if(want&&!placed)
            {
                // Wait for the blackout: it captures every light and surface as it starts, and this must not be among them.
                var dark=GameManager.Instance!=null?GameManager.Instance.GetComponent<DarkModeController>():null;
                if(dark==null||!dark.Started)return;
                Place();
            }
            if(placed&&(visual.activeSelf!=want||grab.enabled!=want))Show(want);
        }

        void Show(bool on){if(visual!=null)visual.SetActive(on);if(grab!=null)grab.enabled=on;}

        /// <summary>Finds the desk top (or the floor) just in front of the clipping, on the open side of its wall.</summary>
        void Place()
        {
            Vector3 clipping=ClippingSpot,into=Vector3.forward;
            var clue=FindFirstObjectByType<DarkModeOnlyVisual>(FindObjectsInactive.Include);
            if(clue!=null)
            {
                var t=clue.visual!=null?clue.visual.transform:clue.transform;clipping=t.position;
                into=-t.forward;into.y=0;
                if(into.sqrMagnitude<.01f)into=Vector3.forward;into.Normalize();
                // Whichever way is not straight into the wall is the room.
                if(Physics.Raycast(clipping,into,.5f,~0,QueryTriggerInteraction.Ignore)&&!Physics.Raycast(clipping,-into,.5f,~0,QueryTriggerInteraction.Ignore))into=-into;
            }
            Vector3 above=clipping+into*.42f;above.y=clipping.y-.12f;
            Vector3 rest=Physics.Raycast(above,Vector3.down,out var hit,3f,~0,QueryTriggerInteraction.Ignore)?hit.point:new Vector3(above.x,0,above.z);
            transform.SetPositionAndRotation(rest,Quaternion.LookRotation(into)*Quaternion.Euler(0,12,0));
            visual=MakeVisual(transform);placed=true;
        }

        /// <summary>The satchel as it looks in the world, parented to <paramref name="transform"/> at its feet.</summary>
        public static GameObject MakeVisual(Transform transform)
        {
            GameObject visual;
            var made=Resources.Load<GameObject>("Art/Satchel");
            if(made!=null)
            {
                visual=Instantiate(made,transform);visual.name="Satchel model";
                foreach(var c in visual.GetComponentsInChildren<Collider>())c.enabled=false;
            }
            else if(Resources.Load<Texture2D>(ArtPath) is Texture2D drawing&&Shader.Find("Confiscated/Character Cutout") is Shader cutout)
            {
                visual=new GameObject("Satchel cutout");visual.transform.SetParent(transform,false);visual.AddComponent<BillboardY>();
                var quad=GameObject.CreatePrimitive(PrimitiveType.Quad);quad.name="Satchel artwork";Destroy(quad.GetComponent<Collider>());
                quad.transform.SetParent(visual.transform,false);quad.transform.localPosition=new Vector3(0,.23f,0);quad.transform.localScale=new Vector3(.48f,.48f,1);
                var paint=new Material(cutout){name="Satchel (runtime)"};paint.SetTexture("_BaseMap",drawing);paint.SetFloat("_Cutoff",.4f);
                quad.GetComponent<MeshRenderer>().sharedMaterial=paint;
            }
            else
            {
                visual=new GameObject("Satchel stand-in");visual.transform.SetParent(transform,false);
                var leather=new Material(Shader.Find("Universal Render Pipeline/Lit")){color=new Color(.36f,.2f,.1f)};leather.SetFloat("_Smoothness",.15f);
                var brass=new Material(leather){color=new Color(.72f,.58f,.24f)};
                var card=new Material(leather){color=new Color(.9f,.86f,.72f)};
                Part(visual,"Body",new Vector3(0,.13f,0),new Vector3(.4f,.26f,.13f),leather);
                Part(visual,"Flap",new Vector3(0,.2f,.07f),new Vector3(.41f,.15f,.02f),leather);
                Part(visual,"Buckle L",new Vector3(-.11f,.12f,.082f),new Vector3(.04f,.05f,.012f),brass);
                Part(visual,"Buckle R",new Vector3(.11f,.12f,.082f),new Vector3(.04f,.05f,.012f),brass);
                Part(visual,"Name tag",new Vector3(0,.215f,.082f),new Vector3(.1f,.045f,.008f),card);
            }
            // The one warm thing in a dark office: enough to catch the eye from the doorway, not to light the room.
            var glow=new GameObject("Satchel glow").AddComponent<Light>();glow.transform.SetParent(visual.transform,false);glow.transform.localPosition=new Vector3(0,.35f,.2f);
            glow.type=LightType.Point;glow.color=new Color(1,.78f,.45f);glow.range=1.6f;glow.intensity=.9f;glow.shadows=LightShadows.None;
            return visual;
        }

        static void Part(GameObject visual,string name,Vector3 at,Vector3 size,Material material)
        {
            var part=GameObject.CreatePrimitive(PrimitiveType.Cube);part.name=name;Destroy(part.GetComponent<Collider>());
            part.transform.SetParent(visual.transform,false);part.transform.localPosition=at;part.transform.localScale=size;
            part.GetComponent<MeshRenderer>().sharedMaterial=material;
        }
    }
}
