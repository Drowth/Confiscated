using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

namespace Confiscated
{
    /// <summary>
    /// Full game only: what the RC car is for (Docs/Distractions.md). The school office key cabinet is shut under a padlocked
    /// cover, and the cover's key is down an air vent at the foot of the wall beside it, far too small for anyone but the car.
    /// Drive the car into the vent and it comes back out with the key; F on the cover then opens the cabinet as before.
    /// Vent and cover are made here at run time from where the cabinet stands, so the hand-built scene is not touched; if
    /// the vent finds no wall or no floor to stand on, nothing is locked and the cabinet works as it always did.
    /// </summary>
    public sealed class AirVent : Interactable
    {
        const float Reach=.7f,InSeconds=.6f,HoldSeconds=1.5f;
        const int Solid=~(1<<2);
        static readonly Color Steel=new(.2f,.27f,.25f),Dark=new(.03f,.035f,.04f),Tin=new(.62f,.63f,.58f),Brass=new(.86f,.68f,.2f);
        static AirVent instance;
        public static bool KeyFetched=>instance!=null&&instance.fetched;
        public static bool CabinetLocked=>instance!=null&&instance.cover!=null;
        /// <summary>The task line while the cabinet is still shut, or null once it is open (or was never locked).</summary>
        public static string Objective=>!CabinetLocked?null:instance.fetched?"Unlock the key cabinet in the SCHOOL OFFICE.":
            RcCarDriver.Owned?"Drive the RC CAR into the AIR VENT by the key cabinet in the SCHOOL OFFICE.":
            "Fetch the RC CAR from CLASSROOM 4 for the AIR VENT in the SCHOOL OFFICE.";

        bool fetched;GameObject cover;Material paint;
        Vector3 mouth,inside,outward;
        RcCarDriver driver;float entered=-1;Vector3 from;Quaternion facing;int rattles;
        Image dark;float shade;

        void OnDestroy(){if(dark!=null)Destroy(dark.gameObject);if(instance==this)instance=null;}

        /// <summary>Called once the school is up (Distractions.SpawnPickups).</summary>
        public static void Install()
        {
            if(DemoBuild.On||instance!=null)return;
            var cabinet=FindFirstObjectByType<KeyCabinet>();if(cabinet==null)return;
            var c=cabinet.transform;Vector3 d=c.forward;d.y=0;if(d.sqrMagnitude<.01f)return;
            d.Normalize();Vector3 side=Vector3.Cross(Vector3.up,d);
            if(!NavMesh.SamplePosition(c.position+d*.9f+Vector3.down*1.4f,out var floor,1.5f,NavMesh.AllAreas))return;
            // Straight under the cabinet if the wall is bare there, otherwise a step or two along it.
            foreach(float x in new[]{0,.95f,-.95f,1.9f,-1.9f})
            {
                Vector3 start=new Vector3(c.position.x,floor.position.y+.2f,c.position.z)+side*x+d;
                if(!Physics.Raycast(start,-d,out var wall,1.6f,Solid,QueryTriggerInteraction.Ignore)||Vector3.Dot(wall.normal,d)<.8f)continue;
                Vector3 foot=new Vector3(wall.point.x,floor.position.y,wall.point.z);
                // Floor the car can stand on in front of it, with nothing in between.
                if(!NavMesh.SamplePosition(foot+d*.55f,out var stand,.6f,NavMesh.AllAreas)||Mathf.Abs(stand.position.y-floor.position.y)>.2f)continue;
                if(Physics.Linecast(stand.position+Vector3.up*.2f,foot+d*.06f+Vector3.up*.2f,Solid,QueryTriggerInteraction.Ignore))continue;
                var go=new GameObject("Air vent"){layer=2};go.transform.SetPositionAndRotation(foot,Quaternion.LookRotation(d));
                instance=go.AddComponent<AirVent>();instance.Build(cabinet,stand.position,d);
                return;
            }
        }

        void Build(KeyCabinet cabinet,Vector3 stand,Vector3 d)
        {
            mouth=stand;outward=d;inside=transform.position-d*.45f;
            // A lit material the school already uses (the cabinet's own board), so nothing new has to be in the build.
            foreach(var r in cabinet.GetComponentsInChildren<Renderer>(true))if(r.name=="Back board"&&r.sharedMaterial!=null){paint=r.sharedMaterial;break;}
            // The duct: a tin frame round a black mouth, its grille unscrewed and leant against the wall beside it.
            Slab(transform,"Frame",new Vector3(0,.21f,.012f),new Vector3(.64f,.46f,.024f),Tin);
            Slab(transform,"Mouth",new Vector3(0,.19f,.016f),new Vector3(.52f,.38f,.024f),Dark);
            var grille=new GameObject("Grille"){layer=2}.transform;grille.SetParent(transform,false);
            grille.localPosition=new Vector3(.68f,0,.1f);grille.localRotation=Quaternion.Euler(-14,0,0);
            Slab(grille,"Plate",new Vector3(0,.19f,0),new Vector3(.52f,.38f,.012f),Tin);
            for(int i=0;i<5;i++)Slab(grille,"Slot",new Vector3(0,.07f+i*.06f,.007f),new Vector3(.42f,.022f,.004f),Dark);
            var box=gameObject.AddComponent<BoxCollider>();box.center=new Vector3(0,.21f,.03f);box.size=new Vector3(.64f,.46f,.06f);

            // The cover: a steel box over the whole cabinet, seam down the middle, padlock on the hasp.
            var model=cabinet.transform.Find("Cabinet model");Bounds b=default;bool any=false;
            foreach(var r in (model!=null?model:cabinet.transform).GetComponentsInChildren<Renderer>())
            {
                if(!r.enabled||r is not MeshRenderer)continue;
                if(any)b.Encapsulate(r.bounds);else{b=r.bounds;any=true;}
            }
            if(!any)b=new Bounds(cabinet.transform.position+d*.1f,new Vector3(1.5f,1,1.5f));
            // Along the wall, up, and out into the room, whichever way the wall runs.
            Vector3 along=Vector3.Cross(Vector3.up,d);
            float wide=Mathf.Abs(along.x)*b.size.x+Mathf.Abs(along.z)*b.size.z+.06f,deep=Mathf.Abs(d.x)*b.size.x+Mathf.Abs(d.z)*b.size.z+.04f,tall=b.size.y+.06f;
            cover=new GameObject("Key cabinet cover");cover.transform.SetPositionAndRotation(b.center,Quaternion.LookRotation(d));
            Slab(cover.transform,"Box",Vector3.zero,new Vector3(wide,tall,deep),Steel,0);
            float face=deep/2;
            Slab(cover.transform,"Seam",new Vector3(0,0,face),new Vector3(.012f,tall-.04f,.006f),Dark,0);
            Slab(cover.transform,"Hasp",new Vector3(0,-.02f,face+.004f),new Vector3(.2f,.05f,.01f),Tin,0);
            Slab(cover.transform,"Padlock",new Vector3(0,-.09f,face+.014f),new Vector3(.09f,.1f,.03f),Brass,0);
            var shell=cover.AddComponent<BoxCollider>();shell.size=new Vector3(wide,tall,deep+.04f);
            cover.AddComponent<CabinetCover>();
        }
        void Slab(Transform parent,string name,Vector3 at,Vector3 size,Color colour,int layer=2)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.layer=layer;go.transform.SetParent(parent,false);
            go.transform.localPosition=at;go.transform.localScale=size;
            var c=go.GetComponent<Collider>();if(c!=null){c.enabled=false;Destroy(c);}
            Material m;
            if(paint!=null){m=new Material(paint);if(m.HasProperty("_BaseMap"))m.SetTexture("_BaseMap",null);if(m.HasProperty("_BumpMap"))m.SetTexture("_BumpMap",null);}
            else{var shader=Shader.Find("Universal Render Pipeline/Unlit");m=new Material(shader!=null?shader:Shader.Find("Sprites/Default"));}
            m.color=colour;if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",colour);
            go.GetComponent<Renderer>().sharedMaterial=m;
        }

        public override string GetPrompt(PlayerInteractor p)=>fetched?null:"An air vent, far too small for you. An RC CAR would fit.";
        public override bool CanInteract(PlayerInteractor p)=>false;
        public override void Interact(PlayerInteractor p){}

        /// <summary>
        /// Asked every frame the car is being driven. True while the car is in the duct: it is carried in and back out from
        /// here, so the driver neither steers it nor runs its battery down.
        /// </summary>
        public static bool Fetching(RcCarDriver by)
        {
            var v=instance;if(v==null||v.fetched||by==null||by.Car==null)return false;
            var car=by.Car.transform;
            if(v.entered<0)
            {
                Vector3 gap=car.position-v.mouth;gap.y=0;
                if(gap.sqrMagnitude>Reach*Reach)return false;
                v.entered=Time.time;v.from=car.position;v.facing=car.rotation;v.rattles=0;v.driver=by;by.Halt();
                HudController.Instance?.SetStatus("In it goes...",2);
            }
            float t=Time.time-v.entered;var inward=Quaternion.LookRotation(-v.outward);
            if(t<InSeconds){float k=Mathf.SmoothStep(0,1,t/InSeconds);car.SetPositionAndRotation(Vector3.Lerp(v.from,v.inside,k),Quaternion.Slerp(v.facing,inward,k));}
            else car.SetPositionAndRotation(v.inside,inward);
            // Two bumps along the duct, then the key.
            if(v.rattles<3&&t>InSeconds+v.rattles*.45f){v.rattles++;by.Clank(v.rattles<3?TempAudio.Thud:TempAudio.Jingle,.6f);}
            if(t<InSeconds+HoldSeconds)return true;
            car.SetPositionAndRotation(v.mouth,Quaternion.LookRotation(v.outward));
            v.entered=-1;v.fetched=true;
            ItemCodex.PickUp(Items.CabinetKey);
            HudController.Instance?.SetStatus("The car's back out with the CABINET KEY hooked on its aerial!",4);
            return false;
        }
        /// <summary>The drive ended part-way down the duct: the car is put back at the mouth, where it can be reached.</summary>
        public static void Eject(GameObject car)
        {
            var v=instance;if(v==null||v.entered<0)return;
            v.entered=-1;if(car!=null)car.transform.SetPositionAndRotation(v.mouth,Quaternion.LookRotation(v.outward));
        }
        internal static void Unlock()
        {
            var v=instance;if(v==null||v.cover==null)return;
            Destroy(v.cover);v.cover=null;
        }

        void Update()
        {
            if(entered>=0&&(driver==null||!driver.Driving))entered=-1;
            // The duct is dark: the car's view blacks out on the way in and clears on the way out.
            float target=entered>=0?1:0;if(shade==target)return;
            shade=Mathf.MoveTowards(shade,target,Time.deltaTime*4);
            if(dark==null)
            {
                if(HudController.Instance==null)return;
                var go=new GameObject("Air vent dark",typeof(RectTransform),typeof(Image));
                go.transform.SetParent(HudController.Instance.GetComponentInParent<Canvas>().transform,false);go.transform.SetAsFirstSibling();
                var r=go.GetComponent<RectTransform>();r.anchorMin=Vector2.zero;r.anchorMax=Vector2.one;r.offsetMin=r.offsetMax=Vector2.zero;
                dark=go.GetComponent<Image>();dark.raycastTarget=false;
            }
            dark.color=new Color(0,0,0,shade);
            if(dark.gameObject.activeSelf!=shade>0)dark.gameObject.SetActive(shade>0);
        }
    }

    /// <summary>The padlocked steel cover over the key cabinet. Opens with the key the car brings out of the vent.</summary>
    public sealed class CabinetCover : Interactable
    {
        public override string GetPrompt(PlayerInteractor p)=>AirVent.KeyFetched?"F: unlock the key cabinet":
            "Padlocked. Its key is down the AIR VENT at the foot of the wall.";
        public override bool CanInteract(PlayerInteractor p)=>AirVent.KeyFetched;
        public override void Interact(PlayerInteractor p)
        {
            if(!AirVent.KeyFetched)return;
            TempAudio.PlayAt(TempAudio.Jingle,transform.position,.5f);TempAudio.PlayAt(TempAudio.Thud,transform.position,.5f);
            AirVent.Unlock();
            HudController.Instance?.SetStatus("Key cabinet open. The STORE key is on one of the hooks.",3);
        }
    }
}
