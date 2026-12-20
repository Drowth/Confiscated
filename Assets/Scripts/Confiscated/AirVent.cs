using UnityEngine;
using UnityEngine.AI;

namespace Confiscated
{
    /// <summary>
    /// Full game only: what the RC car is for (Docs/Distractions.md). The school office key cabinet is shut under a padlocked
    /// cover, and the cover's key is at the far end of an air duct whose vent is at the foot of the wall beside it, far too
    /// small for anyone but the car. Drive the car into the vent and you are in the duct, on the car's own camera, still
    /// driving: it is dark, the headlights are all there is, the key hooks onto the car when it is touched, and the car has
    /// to be driven back out with it. F on the cover then opens the cabinet as before.
    /// Vent, duct and cover are made here at run time from where the cabinet stands, so the hand-built scene is not touched
    /// (the duct is a small maze of boxes well under the floor); if the vent finds no wall or no floor to stand on, nothing
    /// is locked and the cabinet works as it always did. Nothing here can strand the player: let go, or be interrupted, and
    /// the car rolls back out to the vent without the key; run flat and there is another car in Classroom 4.
    /// </summary>
    public sealed class AirVent : Interactable
    {
        const float Reach=.7f,Cell=.8f,Height=.5f,Depth=30;
        /// <summary>The duct from above, north at the top: # solid, S where the car comes in, E the way back out, K the key.</summary>
        static readonly string[] Plan=
        {
            "#########",
            "#K#.....#",
            "#.#.###.#",
            "#.#...#.#",
            "#.###.#.#",
            "#.....#.#",
            "#####.#.#",
            "#...S...#",
            "####E####"
        };
        const int Solid=~(1<<2);
        static readonly Color Steel=new(.2f,.27f,.25f),Dark=new(.03f,.035f,.04f),Tin=new(.62f,.63f,.58f),Brass=new(.86f,.68f,.2f),Duct=new(.2f,.21f,.21f);
        static AirVent instance;
        public static bool KeyFetched=>instance!=null&&instance.fetched;
        public static bool CabinetLocked=>instance!=null&&instance.cover!=null;
        /// <summary>The car is down in the duct: no floor staff can walk on there, only the duct's own walls.</summary>
        public static bool InDuct=>instance!=null&&instance.inDuct;
        /// <summary>The task line while the cabinet is still shut, or null once it is open (or was never locked).</summary>
        public static string Objective=>!CabinetLocked?null:instance.fetched?"Unlock the key cabinet in the SCHOOL OFFICE.":
            RcCarDriver.Owned?"Drive the RC CAR into the AIR VENT by the key cabinet in the SCHOOL OFFICE.":
            "Fetch the RC CAR from CLASSROOM 4 for the AIR VENT in the SCHOOL OFFICE.";

        bool fetched;GameObject cover;Material paint;readonly System.Collections.Generic.Dictionary<Color,Material> paints=new();
        readonly System.Collections.Generic.Dictionary<string,Material> skins=new();
        Vector3 mouth,outward,start,exit,keySpot;
        Transform duct,key;RcCarDriver driver;bool inDuct,carrying,armed=true;

        void OnDestroy(){if(duct!=null)Destroy(duct.gameObject);if(instance==this)instance=null;}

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
            mouth=stand;outward=d;
            // A lit material the school already uses (the cabinet's own board), so nothing new has to be in the build.
            foreach(var r in cabinet.GetComponentsInChildren<Renderer>(true))if(r.name=="Back board"&&r.sharedMaterial!=null){paint=r.sharedMaterial;break;}
            // The duct: a tin frame round a black mouth, its grille unscrewed and leant against the wall beside it.
            // Each of these is a drawn picture if it has been made (Resources/Art/Vent), otherwise the boxes.
            if(!Picture(transform,"Vent mouth",new Vector3(0,.23f,.03f),new Vector2(.69f,.46f),"T_Vent_Mouth",2))
            {
                Slab(transform,"Frame",new Vector3(0,.21f,.012f),new Vector3(.64f,.46f,.024f),Tin);
                Slab(transform,"Mouth",new Vector3(0,.19f,.016f),new Vector3(.52f,.38f,.024f),Dark);
            }
            var grille=new GameObject("Grille"){layer=2}.transform;grille.SetParent(transform,false);
            grille.localPosition=new Vector3(.68f,0,.1f);grille.localRotation=Quaternion.Euler(-14,0,0);
            Slab(grille,"Plate",new Vector3(0,.19f,0),new Vector3(.52f,.38f,.012f),Tin);
            if(!Picture(grille,"Grille picture",new Vector3(0,.19f,.008f),new Vector2(.57f,.38f),"T_Vent_Grille",2))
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
            if(!Picture(cover.transform,"Cover front",new Vector3(0,0,face+.004f),new Vector2(wide,tall),"T_CabinetCover",0))
            {
                Slab(cover.transform,"Seam",new Vector3(0,0,face),new Vector3(.012f,tall-.04f,.006f),Dark,0);
                Slab(cover.transform,"Hasp",new Vector3(0,-.02f,face+.004f),new Vector3(.2f,.05f,.01f),Tin,0);
                Slab(cover.transform,"Padlock",new Vector3(0,-.09f,face+.014f),new Vector3(.09f,.1f,.03f),Brass,0);
            }
            var shell=cover.AddComponent<BoxCollider>();shell.size=new Vector3(wide,tall,deep+.04f);
            cover.AddComponent<CabinetCover>();
            BuildDuct();
        }
        /// <summary>
        /// The duct itself, straight down under the vent where nothing else is: a floor, a lid and a block for every solid
        /// square of the plan, all dull tin, with no light of its own but a glimmer at the way out and off the key.
        /// </summary>
        void BuildDuct()
        {
            duct=new GameObject("Air vent duct").transform;duct.position=transform.position+Vector3.down*Depth;
            int rows=Plan.Length,cols=Plan[0].Length;
            Vector3 At(int r,int c)=>duct.position+new Vector3((c-(cols-1)*.5f)*Cell,0,(rows-1-r)*Cell);
            Vector3 middle=new Vector3(0,0,(rows-1)*.5f*Cell),span=new Vector3(cols*Cell,.1f,rows*Cell);
            // Scratched tin, a square of it to each square of the plan (Resources/Art/Vent); plain grey where a picture is missing.
            Skin(Slab(duct,"Floor",middle+Vector3.down*.05f,span,Duct,0,true),"T_Vent_Floor",new Vector2(cols,rows));
            Skin(Slab(duct,"Lid",middle+Vector3.up*(Height+.05f),span,Duct,0,true),"T_Vent_Ceiling",new Vector2(cols,rows));
            for(int r=0;r<rows;r++)for(int c=0;c<cols;c++)
            {
                char what=Plan[r][c];Vector3 local=At(r,c)-duct.position;
                if(what=='#'){Skin(Slab(duct,"Duct wall",local+Vector3.up*Height*.5f,new Vector3(Cell,Height,Cell),Duct,0,true),"T_Vent_Wall",Vector2.one);continue;}
                if(what=='S')start=At(r,c);
                else if(what=='E')
                {
                    exit=At(r,c);
                    Glimmer("Way out",local+Vector3.up*.3f,new Color(1,.93f,.76f),3,1.2f);
                    if(!Picture(duct,"Way out picture",local+new Vector3(0,Height*.5f,-Cell*.5f+.012f),new Vector2(Cell,Height),"T_Vent_Exit",0))
                        Slab(duct,"Way out frame",local+new Vector3(0,Height*.5f,-Cell*.5f+.01f),new Vector3(Cell*.8f,Height*.8f,.02f),Tin,0,false);
                }
                else if(what=='K')
                {
                    keySpot=At(r,c);
                    key=new GameObject("Cabinet key").transform;key.SetParent(duct,false);key.localPosition=local+Vector3.up*.12f;
                    // Its own drawn picture stood up and turned to the car, or three brass boxes.
                    var drawn=Distractions.Icon("T_Item_CabinetKey");
                    if(drawn!=null&&drawn.bounds.size.y>1e-4f)
                    {
                        var card=new GameObject("Picture").transform;card.SetParent(key,false);
                        card.localScale=Vector3.one*(.24f/drawn.bounds.size.y);
                        card.gameObject.AddComponent<SpriteRenderer>().sprite=drawn;card.gameObject.AddComponent<BillboardY>();
                    }
                    else
                    {
                        Slab(key,"Bow",new Vector3(0,.07f,0),new Vector3(.09f,.09f,.02f),Brass,0,false);
                        Slab(key,"Shaft",new Vector3(0,-.03f,0),new Vector3(.025f,.14f,.02f),Brass,0,false);
                        Slab(key,"Bit",new Vector3(.03f,-.08f,0),new Vector3(.05f,.03f,.02f),Brass,0,false);
                    }
                    Glimmer("Key glint",local+Vector3.up*.3f,Brass,1.6f,.8f);
                }
            }
        }
        void Glimmer(string name,Vector3 local,Color colour,float range,float intensity)
        {
            var go=new GameObject(name);go.transform.SetParent(duct,false);go.transform.localPosition=local;
            var light=go.AddComponent<Light>();light.type=LightType.Point;light.color=colour;light.range=range;light.intensity=intensity;light.shadows=LightShadows.None;
        }
        /// <summary>
        /// A drawn picture from Resources/Art/Vent on a flat card facing out along the parent's +Z. False if it has not
        /// been made, so the caller builds its boxes instead.
        /// </summary>
        bool Picture(Transform parent,string name,Vector3 at,Vector2 size,string picture,int layer)
        {
            var texture=Resources.Load<Texture2D>("Art/Vent/"+picture);if(texture==null)return false;
            var go=GameObject.CreatePrimitive(PrimitiveType.Quad);go.name=name;go.layer=layer;go.transform.SetParent(parent,false);
            go.transform.localPosition=at;go.transform.localRotation=Quaternion.Euler(0,180,0);go.transform.localScale=new Vector3(size.x,size.y,1);
            var c=go.GetComponent<Collider>();if(c!=null){c.enabled=false;Destroy(c);}
            Material m;
            if(paint!=null){m=new Material(paint);if(m.HasProperty("_BumpMap"))m.SetTexture("_BumpMap",null);}
            else{var shader=Shader.Find("Universal Render Pipeline/Unlit");m=new Material(shader!=null?shader:Shader.Find("Sprites/Default"));}
            m.name=picture;m.mainTexture=texture;m.color=Color.white;
            if(m.HasProperty("_BaseMap"))m.SetTexture("_BaseMap",texture);
            if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",Color.white);
            go.GetComponent<Renderer>().sharedMaterial=m;
            return true;
        }
        void Skin(Renderer on,string picture,Vector2 tiles)
        {
            if(!skins.TryGetValue(picture,out var m)||m==null)
            {
                var texture=Resources.Load<Texture2D>("Art/Vent/"+picture);if(texture==null)return;
                // Held a little under full brightness: it is a duct, and the headlights do the rest.
                var tint=new Color(.8f,.8f,.8f);
                m=new Material(on.sharedMaterial){name=picture,mainTexture=texture,mainTextureScale=tiles,color=tint};
                if(m.HasProperty("_BaseMap")){m.SetTexture("_BaseMap",texture);m.SetTextureScale("_BaseMap",tiles);}
                if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",tint);
                skins[picture]=m;
            }
            on.sharedMaterial=m;
        }
        Renderer Slab(Transform parent,string name,Vector3 at,Vector3 size,Color colour,int layer=2,bool solid=false)
        {
            var go=GameObject.CreatePrimitive(PrimitiveType.Cube);go.name=name;go.layer=layer;go.transform.SetParent(parent,false);
            go.transform.localPosition=at;go.transform.localScale=size;
            if(!solid){var c=go.GetComponent<Collider>();if(c!=null){c.enabled=false;Destroy(c);}}
            if(!paints.TryGetValue(colour,out var m)||m==null)
            {
                if(paint!=null){m=new Material(paint);if(m.HasProperty("_BaseMap"))m.SetTexture("_BaseMap",null);if(m.HasProperty("_BumpMap"))m.SetTexture("_BumpMap",null);}
                else{var shader=Shader.Find("Universal Render Pipeline/Unlit");m=new Material(shader!=null?shader:Shader.Find("Sprites/Default"));}
                m.color=colour;if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",colour);
                paints[colour]=m;
            }
            var drawn=go.GetComponent<Renderer>();drawn.sharedMaterial=m;return drawn;
        }

        public override string GetPrompt(PlayerInteractor p)=>fetched?null:"An air vent, far too small for you. An RC CAR would fit: drive it in.";
        public override bool CanInteract(PlayerInteractor p)=>false;
        public override void Interact(PlayerInteractor p){}

        static float Flat(Vector3 a,Vector3 b){a-=b;a.y=0;return a.magnitude;}
        /// <summary>
        /// Run every frame the car is being driven: takes it down into the duct when it reaches the vent, hooks the key
        /// onto it when it touches the key, and brings it back up when it reaches the way out.
        /// </summary>
        public static void Tick(RcCarDriver by)
        {
            var v=instance;if(v==null||by==null||by.Car==null)return;
            var car=by.Car.transform;
            if(!v.inDuct)
            {
                if(v.fetched)return;
                float gap=Flat(car.position,v.mouth);
                // Just come out, or just set down: it has to be driven off and back before it goes in again.
                if(!v.armed){if(gap>Reach+.35f)v.armed=true;return;}
                if(gap>Reach)return;
                v.inDuct=true;v.armed=false;v.driver=by;by.Halt();
                car.SetPositionAndRotation(v.start,Quaternion.LookRotation(Vector3.forward));
                // Whoever was after it has lost it down a hole in the wall.
                var run=SchoolRunController.Instance;
                if(run!=null){if(run.caretaker!=null)run.caretaker.ForgetToy(by.Car);if(run.secondStaff!=null)run.secondStaff.ForgetToy(by.Car);}
                HudController.Instance?.SetStatus("In the vent. Find the key, then drive back out the way you came.",4);
                return;
            }
            if(!v.carrying&&v.key!=null&&Flat(car.position,v.keySpot)<.5f)
            {
                v.carrying=true;v.key.SetParent(car,false);v.key.localPosition=new Vector3(0,.26f,-.1f);v.key.localRotation=Quaternion.identity;
                by.Clank(TempAudio.Jingle,.7f);
                HudController.Instance?.SetStatus("Key hooked on! Now drive it back out.",4);
            }
            float left=Flat(car.position,v.exit);
            if(!v.armed){if(left>Cell*1.2f)v.armed=true;return;}
            if(left>Cell*.45f)return;
            bool got=v.carrying;
            v.Surface(by.Car,true);by.Halt();
            if(!got){HudController.Instance?.SetStatus("Back out, but no key. It's still in there.",3);return;}
            v.fetched=true;
            ItemCodex.PickUp(Items.CabinetKey);
            HudController.Instance?.SetStatus("The car's out with the CABINET KEY! Unlock the key cabinet.",4);
        }
        /// <summary>Up out of the duct to the vent mouth. Without <paramref name="keep"/> the key goes back where it was found.</summary>
        void Surface(GameObject car,bool keep)
        {
            inDuct=false;armed=false;
            if(car!=null)car.transform.SetPositionAndRotation(mouth,Quaternion.LookRotation(outward));
            if(!carrying||key==null)return;
            carrying=false;
            if(keep){Destroy(key.gameObject);key=null;return;}
            key.SetParent(duct,false);key.position=keySpot+Vector3.up*.12f;key.rotation=Quaternion.identity;
        }
        /// <summary>
        /// The drive ended down in the duct (let go, interrupted, flat): the car rolls back out to the vent, where it can be
        /// reached, and the key stays behind. Called before the car is parked or scrapped.
        /// </summary>
        public static void Eject(GameObject car)
        {
            var v=instance;if(v==null||!v.inDuct)return;
            v.Surface(car,false);v.armed=true;
        }
        internal static void Unlock()
        {
            var v=instance;if(v==null||v.cover==null)return;
            Destroy(v.cover);v.cover=null;
        }
        // Belt and braces: the drive ended without Eject being reached.
        void Update(){if(inDuct&&(driver==null||!driver.Driving))Surface(driver!=null?driver.Car:null,false);}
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
