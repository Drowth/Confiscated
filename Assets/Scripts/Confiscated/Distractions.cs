using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace Confiscated
{
    /// <summary>
    /// What the bouncy ball and the RC car share (Docs/Distractions.md). Their models, pictures and sounds
    /// are looked up by name and fall back to stand-ins made here, so each piece of real art can land on its own; and their
    /// pickups are put out in code beside the spare wind-up ducks, so the hand-built scene is not touched.
    /// </summary>
    public static class Distractions
    {
        public const string BallPrefab="Distractions/P_Ball",CarPrefab="Distractions/P_RCCar";
        public const float BallSize=.18f,CarLength=.42f;
        static readonly Color Red=new(.72f,.2f,.16f),Mustard=new(.86f,.68f,.2f),Green=new(.16f,.36f,.27f),Black=new(.09f,.09f,.1f);
        static readonly Dictionary<Color,Material> flats=new();
        static PhysicsMaterial rubber;static AudioClip motor,thump;static List<AudioClip> bounces;static int lastBounce=-1;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset(){flats.Clear();rubber=null;motor=null;thump=null;bounces=null;lastBounce=-1;}

        /// <summary>A hotbar and codex picture from Resources/Art/Items. Null if the file isn't there.</summary>
        public static Sprite Icon(string name)
        {
            var t=Resources.Load<Texture2D>("Art/Items/"+name);
            return t==null?null:Sprite.Create(t,new Rect(0,0,t.width,t.height),new Vector2(.5f,.5f),100);
        }

        public static PhysicsMaterial Rubber
        {
            get
            {
                if(rubber==null)rubber=new PhysicsMaterial("Bouncy ball rubber"){bounciness=.68f,dynamicFriction=.45f,staticFriction=.45f,bounceCombine=PhysicsMaterialCombine.Maximum};
                return rubber;
            }
        }

        // ------------------------------------------------------------------ models

        /// <summary>
        /// The ball or the car under <paramref name="parent"/>, scaled so its longest side is <paramref name="longest"/> metres.
        /// It stands on the parent's origin, or is centred on it (the rolling ball). The installed Tripo model if there is one
        /// (Confiscated/Items/Install Distraction Models), otherwise a stand-in built from primitives.
        /// </summary>
        public static Transform Visual(Transform parent,bool car,float longest,bool centred)
        {
            var holder=new GameObject("Model").transform;holder.SetParent(parent,false);
            var prefab=Resources.Load<GameObject>(car?CarPrefab:BallPrefab);
            if(prefab!=null)
            {
                var model=Object.Instantiate(prefab,holder);model.name=prefab.name;
                foreach(var c in model.GetComponentsInChildren<Collider>()){c.enabled=false;Object.Destroy(c);}
            }
            else if(car)StandInCar(holder);
            else StandInBall(holder);
            foreach(var r in holder.GetComponentsInChildren<Renderer>()){r.shadowCastingMode=ShadowCastingMode.Off;r.receiveShadows=false;}
            Fit(holder,longest,centred);
            return holder;
        }
        static void Fit(Transform holder,float longest,bool centred)
        {
            var root=holder.parent;var keep=root.rotation;root.rotation=Quaternion.identity;
            if(Measure(holder,out var b))
            {
                float size=Mathf.Max(b.size.x,b.size.y,b.size.z);
                if(size>1e-4f){holder.localScale*=longest/size;Measure(holder,out b);}
                holder.position+=new Vector3(root.position.x-b.center.x,root.position.y-(centred?b.center.y:b.min.y),root.position.z-b.center.z);
            }
            root.rotation=keep;
        }
        static bool Measure(Transform holder,out Bounds bounds)
        {
            var renderers=holder.GetComponentsInChildren<Renderer>();bounds=default;
            if(renderers.Length==0)return false;
            bounds=renderers[0].bounds;foreach(var r in renderers)bounds.Encapsulate(r.bounds);
            return true;
        }
        static Material Flat(Color colour)
        {
            if(flats.TryGetValue(colour,out var m)&&m!=null)return m;
            var shader=Shader.Find("Universal Render Pipeline/Unlit");
            m=new Material(shader!=null?shader:Shader.Find("Sprites/Default")){name="Stand-in "+ColorUtility.ToHtmlStringRGB(colour)};
            m.color=colour;if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",colour);
            return flats[colour]=m;
        }
        static void Part(Transform parent,PrimitiveType shape,Vector3 at,Vector3 scale,Color colour,float rollZ=0)
        {
            var go=GameObject.CreatePrimitive(shape);go.name="Stand-in part";go.transform.SetParent(parent,false);
            go.transform.localPosition=at;go.transform.localScale=scale;go.transform.localRotation=Quaternion.Euler(0,0,rollZ);
            var c=go.GetComponent<Collider>();if(c!=null){c.enabled=false;Object.Destroy(c);}
            go.GetComponent<Renderer>().sharedMaterial=Flat(colour);
        }
        static void StandInBall(Transform holder)
        {
            Part(holder,PrimitiveType.Sphere,Vector3.zero,Vector3.one,Red);
            Part(holder,PrimitiveType.Cylinder,Vector3.zero,new Vector3(1.02f,.11f,1.02f),Mustard);
        }
        /// <summary>A boxy buggy, nose along +Z: body, stripe, cab, four fat wheels, aerial and flag.</summary>
        static void StandInCar(Transform holder)
        {
            Part(holder,PrimitiveType.Cube,new Vector3(0,.09f,0),new Vector3(.2f,.07f,.4f),Red);
            Part(holder,PrimitiveType.Cube,new Vector3(0,.092f,.01f),new Vector3(.05f,.072f,.39f),Mustard);
            Part(holder,PrimitiveType.Cube,new Vector3(0,.15f,-.05f),new Vector3(.16f,.06f,.15f),Green);
            foreach(float x in new[]{-.125f,.125f})foreach(float z in new[]{-.14f,.14f})
                Part(holder,PrimitiveType.Cylinder,new Vector3(x,.055f,z),new Vector3(.11f,.025f,.11f),Black,90);
            Part(holder,PrimitiveType.Cube,new Vector3(.07f,.24f,-.17f),new Vector3(.008f,.2f,.008f),Black);
            Part(holder,PrimitiveType.Cube,new Vector3(.095f,.325f,-.17f),new Vector3(.05f,.03f,.004f),Red);
        }

        // ------------------------------------------------------------------ sounds

        /// <summary>One of the recorded bounces (Resources/Audio/BallBounce1, 2, 3...; a lone BallBounce also counts), never the
        /// same one twice running; with none recorded, the stand-in thud.</summary>
        public static void Bounce(Vector3 at,float loudness)
        {
            if(bounces==null)
            {
                bounces=new List<AudioClip>();
                var single=Resources.Load<AudioClip>("Audio/BallBounce");if(single!=null)bounces.Add(single);
                for(int i=1;i<=8;i++){var take=Resources.Load<AudioClip>("Audio/BallBounce"+i);if(take!=null)bounces.Add(take);}
            }
            AudioClip clip=TempAudio.Thud;
            if(bounces.Count>0)
            {
                int pick=Random.Range(0,bounces.Count);
                if(pick==lastBounce&&bounces.Count>1)pick=(pick+1)%bounces.Count;
                lastBounce=pick;clip=bounces[pick];
            }
            // It has to land like something hit the wall, and carry back to whoever threw it from the far end of a
            // corridor. Half of it is not placed in the room at all, so distance can never take it below half level; the
            // placed half holds full level for the first ten metres. Under the recording goes a short low thump for weight.
            float level=Mathf.Clamp01(.45f+.75f*loudness);
            Sound(at,clip,level);Sound(at,Thump,level*.9f);
        }
        const float BounceFullWithin=10,BounceHeardTo=45;
        static void Sound(Vector3 at,AudioClip clip,float volume)
        {
            var emitter=new GameObject("Ball bounce sound");emitter.transform.position=at;
            var source=SchoolAudio.Create(emitter);source.clip=clip;source.spatialBlend=.5f;source.dopplerLevel=0;source.priority=32;
            source.rolloffMode=AudioRolloffMode.Linear;source.minDistance=BounceFullWithin;source.maxDistance=BounceHeardTo;
            source.volume=volume;source.Play();
            Object.Destroy(emitter,clip.length+.1f);
        }
        /// <summary>The weight under a bounce: a quarter-second thump that drops from 170 Hz to 60, with a slap of noise on the front.</summary>
        static AudioClip Thump
        {
            get
            {
                if(thump!=null)return thump;
                const int rate=44100;int n=rate/4;var data=new float[n];float phase=0;var rng=new System.Random(7);
                for(int i=0;i<n;i++)
                {
                    float t=i/(float)rate;
                    phase+=2*Mathf.PI*(60+110*Mathf.Exp(-t*30))/rate;
                    float slap=(float)(rng.NextDouble()*2-1)*Mathf.Exp(-t*220)*.5f;
                    data[i]=Mathf.Clamp((Mathf.Sin(phase)*Mathf.Exp(-t*16)*.95f+slap)*Mathf.Min(1,t*2000),-1,1);
                }
                thump=AudioClip.Create("Temp_BallThump",n,1,rate,false);thump.SetData(data,0);
                return thump;
            }
        }
        /// <summary>Resources/Audio/RCCarMotor (a loop) if it has been recorded, otherwise a half-second buzz that loops cleanly.</summary>
        public static AudioClip Motor
        {
            get
            {
                if(motor!=null)return motor;
                motor=Resources.Load<AudioClip>("Audio/RCCarMotor");if(motor!=null)return motor;
                const int rate=22050;int n=rate/2;var data=new float[n];
                for(int i=0;i<n;i++)
                {
                    float t=i/(float)rate;
                    data[i]=(.2f*(Mathf.Repeat(t*96,1)*2-1)+.1f*(Mathf.Repeat(t*192,1)*2-1))*(.8f+.2f*Mathf.Sin(2*Mathf.PI*24*t));
                }
                motor=AudioClip.Create("Temp_RCCarMotor",n,1,rate,false);motor.SetData(data,0);
                return motor;
            }
        }

        // ------------------------------------------------------------------ pickups

        /// <summary>
        /// Two balls beside spare wind-up ducks (on the same desk where there's room, otherwise on the floor by it), and the
        /// car on Classroom 4's teacher's desk in place of that room's duck, which waits in a dead end of the library maze
        /// instead. The demo's library is locked, so there the duck stays and the car stands beside it. An object in the scene named "Ball pickup spot", "Ball pickup spot 2" or "RC car pickup spot" moves that
        /// pickup to wherever it has been put (and leaves Classroom 4's duck where it is).
        /// </summary>
        public static void SpawnPickups()
        {
            if(SchoolRunController.Instance==null||Object.FindFirstObjectByType<DistractionPickup>()!=null)return;
            var ducks=Object.FindObjectsByType<DecoyPickup>(FindObjectsSortMode.None);
            // Art Room teacher's desk, where the glue used to stand, and Classroom 8's.
            Make("Bouncy ball - Art Room",false,Spot("Ball pickup spot",ducks,new Vector3(-5.17f,.92f,29.5f),new Vector2(.63f,0)));
            Make("Bouncy ball - Classroom 8",false,Spot("Ball pickup spot 2",ducks,new Vector3(8.11f,.92f,97.51f),new Vector2(.45f,0)));
            Vector3 classroom4=new Vector3(24.39f,.92f,97.89f);
            DecoyPickup duck=null;
            foreach(var d in ducks)if((d.transform.position-classroom4).sqrMagnitude<4)duck=d;
            var alcove=GameObject.Find(MazeDuckAlcove);
            if(!DemoBuild.On&&GameObject.Find("RC car pickup spot")==null&&duck!=null&&alcove!=null)
            {
                // Done here, not in the scene, so the demo keeps its duck in Classroom 4.
                Vector3 desk=duck.transform.position;
                duck.transform.position=alcove.transform.position;duck.name="Wind-up decoy - library maze";
                Make("RC car - Classroom 4",true,desk);
            }
            else Make("RC car - Classroom 4",true,Spot("RC car pickup spot",ducks,classroom4,new Vector2(.5f,0)));
            // The glue bottle stands in the library, which the demo keeps locked: there it goes back on the Art Room desk,
            // on the other side of the duck from the ball.
            var glue=DemoBuild.On?Object.FindFirstObjectByType<GluePickup>():null;
            if(glue!=null){glue.transform.position=Spot("Glue pickup spot",ducks,new Vector3(-5.17f,.92f,29.5f),new Vector2(-.63f,0));glue.name="Glue bottle - Art Room";}
            // What the car is for: the vent beside the school office key cabinet, and the cover its key unlocks.
            AirVent.Install();
        }
        /// <summary>The dead end of the library maze (one of the shadow's alcoves, far from the glue) where Classroom 4's duck goes.</summary>
        const string MazeDuckAlcove="Alcove 9,7";
        static Vector3 Spot(string named,DecoyPickup[] ducks,Vector3 near,Vector2 first)
        {
            var placed=GameObject.Find(named);if(placed!=null)return placed.transform.position;
            Vector3 anchor=near;float best=float.MaxValue;
            foreach(var duck in ducks)
            {
                float d=(duck.transform.position-near).sqrMagnitude;
                if(d<best){best=d;anchor=duck.transform.position;}
            }
            const int solid=~(1<<2);
            var offsets=new[]{first,-first,new Vector2(first.y,first.x),new Vector2(-first.y,-first.x)};
            foreach(var o in offsets)
            {
                // The same surface the duck stands on, with nothing already sitting there.
                var above=new Vector3(anchor.x+o.x,anchor.y+.45f,anchor.z+o.y);
                if(Physics.Raycast(above,Vector3.down,out var top,.6f,solid,QueryTriggerInteraction.Ignore)&&Mathf.Abs(top.point.y-anchor.y)<.1f&&top.normal.y>.9f)
                    return new Vector3(above.x,top.point.y,above.z);
            }
            if(NavMesh.SamplePosition(anchor+Vector3.down*.9f,out var floor,1.6f,NavMesh.AllAreas))return floor.position;
            return anchor+new Vector3(first.x,0,first.y);
        }
        static void Make(string name,bool car,Vector3 at)
        {
            var station=new GameObject(name);station.transform.position=at;
            var display=new GameObject(car?"RC car display":"Bouncy ball display");display.transform.SetParent(station.transform,false);
            Visual(display.transform,car,car?CarLength:BallSize+.04f,false);
            var box=station.AddComponent<BoxCollider>();box.center=new Vector3(0,.22f,0);box.size=car?new Vector3(.5f,.5f,.5f):new Vector3(.36f,.5f,.36f);
            var pickup=station.AddComponent<DistractionPickup>();pickup.car=car;pickup.visual=display;
        }
    }

    /// <summary>A bouncy ball or the RC car, waiting to be taken. Put out by <see cref="Distractions.SpawnPickups"/>.</summary>
    public sealed class DistractionPickup : Interactable
    {
        public bool car;
        public GameObject visual;
        public bool Taken {get;private set;}
        void Start()=>CollectibleMotion.Attach(visual);
        /// <summary>The car was lost (flat, or stamped on): another waits here.</summary>
        public void PutBack()
        {
            Taken=false;if(visual!=null)visual.SetActive(true);
            foreach(var collider in GetComponents<Collider>())collider.enabled=true;
        }
        public override string GetPrompt(PlayerInteractor p)
        {
            if(Taken)return null;
            if(car){var driver=p.GetComponent<RcCarDriver>();return driver==null?null:driver.Charges>=RcCarDriver.Capacity?"You already have an RC car.":"F: take the RC car";}
            var thrower=p.GetComponent<BallThrower>();
            return thrower==null?null:thrower.Charges>=BallThrower.Capacity?"You can only carry two balls.":"F: take the bouncy ball";
        }
        public override bool CanInteract(PlayerInteractor p)
        {
            if(Taken)return false;
            if(car){var driver=p.GetComponent<RcCarDriver>();return driver!=null&&driver.Charges<RcCarDriver.Capacity;}
            var thrower=p.GetComponent<BallThrower>();return thrower!=null&&thrower.Charges<BallThrower.Capacity;
        }
        public override void Interact(PlayerInteractor p)
        {
            if(!CanInteract(p))return;
            if(car?!p.GetComponent<RcCarDriver>().Collect():!p.GetComponent<BallThrower>().Collect())return;
            Taken=true;if(visual!=null)visual.SetActive(false);TempAudio.Grab(transform.position);
            foreach(var collider in GetComponents<Collider>())collider.enabled=false;
        }
    }
}
