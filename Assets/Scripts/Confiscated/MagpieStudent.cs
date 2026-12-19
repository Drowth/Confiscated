using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace Confiscated
{
    /// <summary>
    /// Full game only (Docs/Magpie.md). A light-fingered pupil who wanders the corridors humming the magpie rhyme. She
    /// spots a pupil, calls "Ooh, shiny!" and runs at him; reaching him she snatches his newest belonging (never the
    /// phone; a toy if that's all he has) and legs it to her nest. Every other threat is run from: she is run after.
    /// Tag her before she gets there and she hands it back; otherwise it waits in the nest until it's fetched. She is
    /// quicker than a walk and slower than a sprint, a duck, ball or RC car pulls her off him, glue holds her, and she
    /// won't follow into the library, a locker or under a desk. Put in by code, so the hand-built scene is not touched.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MagpieStudent : MonoBehaviour
    {
        public enum Phase { Away, Wander, Spot, Approach, Flee, Admire }
        /// <summary>One thing she has taken: a belonging (recovery id 1-4) or a toy (an <see cref="Items"/> id).</summary>
        public struct Loot
        {
            public int belonging;public string toy;
            public bool Any=>belonging>0||toy!=null;
            public string Name
            {
                get
                {
                    string id=belonging>0&&belonging<Items.Belongings.Length?Items.Belongings[belonging]:toy;
                    var item=ItemCatalogue.Get(id);
                    return item!=null&&!string.IsNullOrEmpty(item.name)?item.name.ToLowerInvariant():id??"thing";
                }
            }
        }
        public const float SpotRange=9f,SnatchReach=1.05f,TagReach=1.25f,WalkSpeed=1.5f,RunSpeed=3.5f,FleeSpeed=3.3f;
        const float SpotSeconds=.9f,LoseSeconds=3.5f,GiveUpDistance=16f,ToyRange=12f,AdmireSeconds=6f,FleeSeconds=45f,TagGrace=.5f,WanderHalfAngle=110f;
        // Everywhere but the library floor (NavMesh area 3): that is the shadow's.
        const int Floor=~(1<<3);
        NavMeshAgent agent;SchoolRunController run;PlayerInteractor player;FirstPersonController legs;
        Renderer artwork;Material material,rearMaterial;MaterialPropertyBlock appearance;
        AudioSource voice,hum,feet;AudioClip[] footfalls;int lastStep,lastFootfall=-1;readonly Dictionary<string,AudioClip> clips=new();
        readonly List<Vector3> goals=new();MagpieNest nest;Vector3 nestStand,toyAt,glueFrom,lastPosition;
        Phase phase=Phase.Away;Loot loot;
        float readyAt,phaseAt,lastSeenAt,roamUntil,admireUntil,stuckUntil,travelled;bool roaming,toldOnce;

        public Phase Current=>phase;
        public bool Carrying=>loot.Any;
        public bool Stuck=>Time.time<stuckUntil;
        public MagpieNest Nest=>nest;
        public int Snatches{get;private set;}
        public int Tags{get;private set;}
        public int Stashes{get;private set;}

        public static void Install(SchoolRunController owner)
        {
            if(DemoBuild.On||owner==null||FindFirstObjectByType<MagpieStudent>()!=null)return;
            // Where staff patrol is where she wanders: corridors and halls, never the office or the library.
            var spots=new List<Vector3>();
            var office=FindFirstObjectByType<OfficeMission>();
            foreach(var staff in new[]{owner.caretaker,owner.secondStaff})
            {
                if(staff==null||staff.patrol==null)continue;
                foreach(var stop in staff.patrol)
                {
                    if(stop==null||stop.point==null)continue;
                    Vector3 p=stop.point.position;
                    if(LibraryWindow.InLibrary(p)||(office!=null&&office.officeBounds.Contains(p)))continue;
                    if(!NavMesh.SamplePosition(p,out var floor,2f,Floor))continue;
                    bool near=false;foreach(var s in spots)if((s-floor.position).sqrMagnitude<16)near=true;
                    if(!near)spots.Add(floor.position);
                }
            }
            if(spots.Count==0)return;
            var body=FindFirstObjectByType<FirstPersonController>();
            Vector3 from=body!=null?body.transform.position:spots[0];
            Vector3 home=Farthest(spots,from);
            var root=new GameObject("Magpie pupil");root.transform.position=home;root.SetActive(false);
            var nav=root.AddComponent<NavMeshAgent>();nav.radius=.2f;nav.height=1.4f;nav.baseOffset=0;nav.areaMask=Floor;
            nav.speed=WalkSpeed;nav.acceleration=20;nav.angularSpeed=720;nav.stoppingDistance=.3f;nav.autoBraking=false;
            nav.obstacleAvoidanceType=ObstacleAvoidanceType.NoObstacleAvoidance;
            var visual=GameObject.CreatePrimitive(PrimitiveType.Quad);visual.name="Magpie artwork";visual.transform.SetParent(root.transform,false);
            visual.transform.localPosition=new Vector3(0,.8f,0);visual.transform.localScale=new Vector3(1.07f,1.6f,1);
            Destroy(visual.GetComponent<Collider>());
            var magpie=root.AddComponent<MagpieStudent>();magpie.run=owner;magpie.artwork=visual.GetComponent<MeshRenderer>();
            magpie.artwork.shadowCastingMode=ShadowCastingMode.On;magpie.artwork.enabled=false;
            magpie.goals.AddRange(spots);
            magpie.nest=MagpieNest.Build(spots,home,out magpie.nestStand);
            root.SetActive(true);
        }
        static Vector3 Farthest(List<Vector3> spots,Vector3 from)
        {
            Vector3 best=spots[0];float far=-1;
            foreach(var s in spots){float d=(s-from).sqrMagnitude;if(d>far){far=d;best=s;}}
            return best;
        }

        void Awake()
        {
            agent=GetComponent<NavMeshAgent>();
            if(run==null)run=SchoolRunController.Instance;
            if(artwork==null)artwork=GetComponentInChildren<MeshRenderer>();
            var shader=Shader.Find("Confiscated/Character Cutout");
            var front=Resources.Load<Texture2D>("Art/MagpieWalk");var rear=Resources.Load<Texture2D>("Art/MagpieRearWalk");
            if(shader!=null&&front!=null&&artwork!=null)
            {
                material=Sheet(shader,front,"Magpie pupil (runtime)");artwork.sharedMaterial=material;
                if(rear!=null)rearMaterial=Sheet(shader,rear,"Magpie pupil rear (runtime)");
                CharacterShadowLighting.Invalidate();
            }
            appearance=new MaterialPropertyBlock();
            voice=SchoolAudio.Create(gameObject,SchoolAudio.Channel.Voice,true);voice.loop=false;voice.spatialBlend=1;voice.dopplerLevel=0;
            voice.minDistance=3;voice.maxDistance=30;voice.rolloffMode=AudioRolloffMode.Linear;
            // The rhyme is how you hear her coming before you see her.
            hum=SchoolAudio.Create(gameObject,SchoolAudio.Channel.Voice,true);hum.loop=true;hum.spatialBlend=1;hum.dopplerLevel=0;
            hum.minDistance=2;hum.maxDistance=22;hum.rolloffMode=AudioRolloffMode.Linear;hum.volume=.7f;
            hum.clip=Resources.Load<AudioClip>("Audio/MagpieRhyme");
            // Her plimsolls: one footfall for each frame of the run, so she can be followed round a corner by ear.
            feet=SchoolAudio.Create(gameObject,SchoolAudio.Channel.Effects);feet.loop=false;feet.spatialBlend=1;feet.dopplerLevel=0;
            feet.minDistance=2;feet.maxDistance=20;feet.rolloffMode=AudioRolloffMode.Linear;
            var found=new List<AudioClip>();
            for(int i=1;i<=8;i++){var c=Resources.Load<AudioClip>("Audio/MagpieStep"+i);if(c!=null)found.Add(c);}
            footfalls=found.ToArray();
            lastPosition=glueFrom=transform.position;
        }
        static Material Sheet(Shader shader,Texture2D texture,string name)
        {
            var m=new Material(shader){name=name};m.SetTexture("_BaseMap",texture);m.SetFloat("_Cutoff",.35f);return m;
        }
        void OnEnable(){ClockworkDecoy.Rattling+=HearToy;ClockworkDecoy.Luring+=HearLure;}
        void OnDisable(){ClockworkDecoy.Rattling-=HearToy;ClockworkDecoy.Luring-=HearLure;}
        void OnDestroy(){if(material!=null)Destroy(material);if(rearMaterial!=null)Destroy(rearMaterial);}

        void Update()
        {
            var game=GameManager.Instance;
            if(run==null||game==null||run.period==null||run.period.Player==null){Halt();return;}
            if(player==null){player=run.period.Player;legs=player.GetComponent<FirstPersonController>();}
            // Caught or sent to detention mid-snatch: it ends up in the nest rather than vanishing with her.
            if(loot.Any&&(game.Current==GameManager.State.Caught||game.Current==GameManager.State.Detention))Stash(false);
            bool live=game.IsPlaying&&run.RoundStarted&&!ComicDialogue.IsActive&&Time.timeScale>0;
            if(!live){Halt();Hum(false);Animate();return;}
            // All five back: she is outside with the others, watching through the windows.
            if(run.Count>=5&&!loot.Any){if(phase!=Phase.Away){phase=Phase.Away;Show(false);}Halt();Hum(false);return;}
            if(phase==Phase.Away)Arrive();
            CheckGlue();
            Vector3 toPlayer=player.transform.position-transform.position;toPlayer.y=0;float distance=toPlayer.magnitude;
            Hum(phase==Phase.Wander);
            switch(phase)
            {
                case Phase.Wander:
                    if(Time.time>=readyAt&&!Stuck&&Sees(SpotRange,WanderHalfAngle))
                    {
                        phase=Phase.Spot;phaseAt=Time.time;Halt();Face(player.transform.position);
                        TempAudio.PlayAt(TempAudio.Warn,transform.position,.5f);Say("MagpieShiny","Ooh, shiny!",1.6f);
                        if(!toldOnce){toldOnce=true;PlayerThoughts.Instance?.Think("The Magpie. She nicks anything she can reach. Run, or give her something else to look at.");}
                    }
                    else Roam();
                    break;
                case Phase.Spot:
                    Halt();Face(player.transform.position);
                    if(Time.time-phaseAt>=SpotSeconds){phase=Phase.Approach;lastSeenAt=Time.time;}
                    break;
                case Phase.Approach:
                    bool sees=Sees(GiveUpDistance,180);if(sees)lastSeenAt=Time.time;
                    if(OutOfReach()||Time.time-lastSeenAt>LoseSeconds||distance>GiveUpDistance){GiveUp();break;}
                    if(Stuck){Halt();break;}
                    // Not while he is on the floor or being held to the spot by someone else: that would be no contest.
                    bool helpless=legs!=null&&(legs.MovementLocked||legs.IsFallen);
                    if(distance<=SnatchReach&&sees&&!helpless){Snatch();break;}
                    if(helpless&&distance<2.5f){Halt();Face(player.transform.position);break;}
                    Go(player.transform.position,RunSpeed,.3f);
                    break;
                case Phase.Flee:
                    if(Time.time-phaseAt>TagGrace&&distance<=TagReach&&!CaretakerAI.PlayerHidden){Tagged();break;}
                    if(Stuck){Halt();break;}
                    Go(nestStand,FleeSpeed,.2f);
                    Vector3 left=nestStand-transform.position;left.y=0;
                    bool there=left.magnitude<.9f||(Time.time-phaseAt>1&&agent.isOnNavMesh&&!agent.pathPending&&agent.remainingDistance<=.5f);
                    if(there||Time.time-phaseAt>FleeSeconds)Stash(true);
                    break;
                case Phase.Admire:
                    if(Time.time>=admireUntil){phase=Phase.Wander;readyAt=Time.time+8;roaming=false;break;}
                    if(Stuck){Halt();break;}
                    Vector3 toToy=toyAt-transform.position;toToy.y=0;
                    if(toToy.magnitude>1.2f)Go(toyAt,RunSpeed,1f);else{Halt();Face(toyAt);}
                    break;
            }
            Animate();
        }

        /// <summary>The round has started: she turns up at the far end of the school from wherever he is.</summary>
        void Arrive()
        {
            Vector3 start=Farthest(goals,player.transform.position);
            if(agent.isOnNavMesh)agent.Warp(start);else transform.position=start;
            glueFrom=lastPosition=transform.position;
            Show(true);phase=Phase.Wander;readyAt=Time.time+10;roaming=false;
        }
        void Roam()
        {
            if(Stuck){Halt();return;}
            if(!agent.isOnNavMesh)return;
            bool arrived=roaming&&!agent.pathPending&&agent.remainingDistance<=agent.stoppingDistance+.2f;
            if(roaming&&!arrived&&Time.time<roamUntil){agent.isStopped=false;agent.speed=WalkSpeed;return;}
            for(int i=0;i<6;i++)
            {
                Vector3 want=goals[Random.Range(0,goals.Count)];
                if((want-transform.position).sqrMagnitude<36&&goals.Count>1)continue;
                Go(want,WalkSpeed,.3f);roaming=true;roamUntil=Time.time+Vector3.Distance(want,transform.position)/WalkSpeed+10;return;
            }
        }
        /// <summary>Places she won't go after him: a locker, under a desk, the library.</summary>
        bool OutOfReach()=>CaretakerAI.PlayerHidden||(legs!=null&&legs.UnderCover)||LibraryWindow.InLibrary(player.transform.position);
        bool Sees(float range,float halfAngle)
        {
            if(OutOfReach())return false;
            Vector3 eye=transform.position+Vector3.up*1.15f,target=player.transform.position+Vector3.up*(legs!=null?legs.TorsoHeight:1.1f);
            Vector3 flat=target-eye;flat.y=0;
            if(flat.magnitude>range)return false;
            if(flat.magnitude>1.5f&&Vector3.Angle(transform.forward,flat)>halfAngle)return false;
            return !Physics.Linecast(eye,target,out var hit,~(1<<2),QueryTriggerInteraction.Ignore)||hit.transform==player.transform||hit.transform.IsChildOf(player.transform);
        }

        void Snatch()
        {
            var taken=Take();
            if(!taken.Any){Say("MagpieNothing","You've got nothing good.",2.5f);phase=Phase.Wander;readyAt=Time.time+30;roaming=false;return;}
            loot=taken;phase=Phase.Flee;phaseAt=Time.time;Snatches++;
            TempAudio.PlayAt(TempAudio.Buzz,transform.position,.6f);Say("MagpieFindersKeepers","Finders keepers!",2.2f);
            NoiseEvents.Emit(transform.position,12,"magpie");
            PlayerThoughts.Instance?.Think("She's got my "+loot.Name+"! Catch her before she gets it to her nest.");
        }
        /// <summary>His newest belonging that isn't the phone; with none, a ball, a duck or a sweet.</summary>
        Loot Take()
        {
            for(int i=run.RecoveryOrder.Count-1;i>=0;i--)
            {
                int id=run.RecoveryOrder[i];
                if(id>0&&id<Items.Belongings.Length&&run.Snatch(id))return new Loot{belonging=id};
            }
            var ball=player.GetComponent<BallThrower>();if(ball!=null&&ball.Discard())return new Loot{toy=Items.Ball};
            var duck=player.GetComponent<ClockworkDecoy>();if(duck!=null&&duck.Discard())return new Loot{toy=Items.Duck};
            var sweets=player.GetComponent<Sweets>();if(sweets!=null&&sweets.Spend())return new Loot{toy=Items.Sweets};
            return default;
        }
        /// <summary>Back in his pockets: off her when she's tagged, or out of the nest.</summary>
        public static void Give(PlayerInteractor to,Loot item)
        {
            if(to==null||!item.Any)return;
            if(item.belonging>0){SchoolRunController.Instance?.HandBack(item.belonging);return;}
            if(item.toy==Items.Ball)to.GetComponent<BallThrower>()?.TakeBack();
            else if(item.toy==Items.Duck)to.GetComponent<ClockworkDecoy>()?.Restore();
            else if(item.toy==Items.Sweets)Sweets.On(to).Collect(1);
        }
        void Tagged()
        {
            string what=loot.Name;Give(player,loot);loot=default;Tags++;
            TempAudio.PlayAt(TempAudio.Pickup,transform.position,.6f);Say("MagpieGiveBack","All right, all right! Have it back.",2.5f);
            HudController.Instance?.SetStatus("You got your "+what+" back.",3);
            phase=Phase.Wander;readyAt=Time.time+45;roaming=false;
        }
        void Stash(bool announce)
        {
            if(!loot.Any)return;
            string what=loot.Name;if(nest!=null)nest.Add(loot);else Give(player,loot);
            loot=default;Stashes++;phase=Phase.Wander;readyAt=Time.time+40;roaming=false;
            if(!announce||nest==null)return;
            if(Vector3.Distance(transform.position,player.transform.position)<22)Say("MagpieLosersWeepers","Losers weepers!",2.2f);
            PlayerThoughts.Instance?.Think("My "+what+" is in her nest now. I'll have to go and get it.");
        }
        void GiveUp()
        {
            Say("MagpieAww","Aww. Come back!",2f);phase=Phase.Wander;readyAt=Time.time+12;roaming=false;
        }

        void HearToy(GameObject toy,Vector3 at)=>HearLure(toy,at,ToyRange);
        /// <summary>A duck, a ball or the RC car: she can't help going to look, unless her hands are already full.</summary>
        void HearLure(GameObject toy,Vector3 at,float range)
        {
            if(toy==null||phase==Phase.Away||phase==Phase.Flee||run==null||!run.RoundStarted)return;
            if(Vector3.Distance(transform.position,at)>Mathf.Min(range,ToyRange))return;
            if(phase!=Phase.Admire)Say("MagpieToy","Cor! What you dropped?",2f);
            phase=Phase.Admire;toyAt=at;admireUntil=Time.time+AdmireSeconds;
        }
        /// <summary>The player's glue holds her like it holds staff, and is used up the same way.</summary>
        void CheckGlue()
        {
            Vector3 now=transform.position,from=glueFrom;glueFrom=now;
            if(Stuck||(now-from).sqrMagnitude>9)return;
            var deployer=player.GetComponent<GlueDeployer>();var puddle=deployer!=null?deployer.LastDeployed:null;
            if(puddle==null||puddle.Consumed||Mathf.Abs(now.y-puddle.transform.position.y)>.3f||!puddle.Crosses(from,now))return;
            puddle.Spend();stuckUntil=Time.time+GluePuddle.HoldSeconds;
            Say("MagpieStuck","Eurgh! It's all sticky!",2.5f);
        }

        /// <summary>The photographer's flash: rooted where she stands like the staff are. Carrying something, she can be tagged.</summary>
        public void Dazzle(float seconds)
        {
            if(phase==Phase.Away)return;
            stuckUntil=Mathf.Max(stuckUntil,Time.time+seconds);
            Say("MagpieMyEyes","Ahhh! I can't see!",2.5f);
        }
        void Say(string clipName,string line,float seconds)
        {
            if(!clips.TryGetValue(clipName,out var clip)){clip=Resources.Load<AudioClip>("Audio/"+clipName);clips[clipName]=clip;}
            if(clip!=null&&voice!=null){voice.Stop();voice.clip=clip;voice.Play();seconds=Mathf.Max(seconds,clip.length+.3f);}
            HudController.Instance?.SetBark("Magpie: "+line,seconds);
        }
        void Hum(bool on)
        {
            if(hum==null||hum.clip==null)return;
            if(on){if(!hum.isPlaying)hum.Play();}
            else if(hum.isPlaying)hum.Pause();
        }
        void Show(bool on){if(artwork!=null)artwork.enabled=on;}
        void Halt(){if(agent!=null&&agent.enabled&&agent.isOnNavMesh){agent.isStopped=true;agent.velocity=Vector3.zero;}}
        void Go(Vector3 to,float speed,float stop)
        {
            if(agent==null||!agent.isOnNavMesh)return;
            agent.isStopped=false;agent.speed=speed;agent.stoppingDistance=stop;agent.SetDestination(to);
        }
        void Footfall()
        {
            if(feet==null||footfalls==null||footfalls.Length==0)return;
            int pick=Random.Range(0,footfalls.Length);
            if(pick==lastFootfall&&footfalls.Length>1)pick=(pick+1)%footfalls.Length;
            lastFootfall=pick;feet.pitch=Random.Range(.94f,1.08f);feet.PlayOneShot(footfalls[pick],.55f);
        }
        void Face(Vector3 point){Vector3 d=point-transform.position;d.y=0;if(d.sqrMagnitude>.01f)transform.rotation=Quaternion.LookRotation(d);}
        void Animate()
        {
            if(artwork==null||appearance==null||material==null)return;
            var view=Camera.main;
            bool fromBehind=rearMaterial!=null&&view!=null&&Vector3.Dot(transform.forward,view.transform.position-transform.position)<-.1f;
            var desired=fromBehind?rearMaterial:material;
            if(artwork.sharedMaterial!=desired)artwork.sharedMaterial=desired;
            Vector3 moved=transform.position-lastPosition;lastPosition=transform.position;moved.y=0;
            if(moved.magnitude>.001f&&moved.magnitude<3)travelled+=moved.magnitude;
            int step=Mathf.FloorToInt(travelled/.55f)&1;
            if(step!=lastStep){lastStep=step;if(phase==Phase.Approach||phase==Phase.Flee)Footfall();}
            artwork.GetPropertyBlock(appearance);
            appearance.SetVector("_BaseMap_ST",new Vector4(.5f,1,step*.5f,0));
            artwork.SetPropertyBlock(appearance);
        }
    }

    /// <summary>
    /// Where the Magpie keeps what she takes: against a wall at the far end of the school from the classroom, or wherever
    /// an object named "Magpie nest spot" has been put in the scene (its forward points out from the wall). Anything of
    /// the player's in it twinkles, and F takes the lot back.
    /// </summary>
    public sealed class MagpieNest : Interactable
    {
        readonly List<MagpieStudent.Loot> hoard=new();
        Light glint;Transform display;
        public int Count=>hoard.Count;
        public void Add(MagpieStudent.Loot item){if(item.Any){hoard.Add(item);Lay();}}
        public override string GetPrompt(PlayerInteractor p)=>hoard.Count==0?"The Magpie's nest. Nothing of yours in it.":
            hoard.Count==1?"F: take back your "+hoard[0].Name:"F: take your things back";
        public override bool CanInteract(PlayerInteractor p)=>hoard.Count>0&&(GameManager.Instance==null||GameManager.Instance.IsPlaying);
        public override void Interact(PlayerInteractor p)
        {
            if(!CanInteract(p))return;
            foreach(var item in hoard)MagpieStudent.Give(p,item);
            hoard.Clear();Lay();TempAudio.PlayAt(TempAudio.Pickup,transform.position,.6f);
            HudController.Instance?.SetStatus("Got it back. Keep it away from her this time.",3);
        }
        void Update()
        {
            bool full=hoard.Count>0;
            if(glint!=null)glint.intensity=full?2.2f+Mathf.Sin(Time.time*5)*.9f:0;
            if(display==null)return;
            display.localPosition=new Vector3(0,.95f+Mathf.Sin(Time.time*2.4f)*.05f,.1f);
            foreach(Transform slot in display)slot.Rotate(0,Time.deltaTime*70,0);
        }
        /// <summary>What she's taken, set out above the nest as the things themselves so he can see what's his from down the corridor.</summary>
        void Lay()
        {
            if(display==null)return;
            for(int i=display.childCount-1;i>=0;i--){var old=display.GetChild(i);old.SetParent(null);Destroy(old.gameObject);}
            for(int i=0;i<hoard.Count;i++)
            {
                var slot=new GameObject("Hoarded "+hoard[i].Name).transform;slot.SetParent(display,false);
                slot.localPosition=new Vector3((i-(hoard.Count-1)*.5f)*.36f,0,0);
                if(Model(hoard[i],slot))continue;
                Part(slot,PrimitiveType.Cube,Vector3.zero,new Vector3(.13f,.13f,.13f),new Color(1,.85f,.3f)).transform.localRotation=Quaternion.Euler(45,0,45);
            }
        }
        /// <summary>The pickup's own model (or the toy's), copied mesh by mesh so none of its scripts or colliders come with it.</summary>
        static bool Model(MagpieStudent.Loot item,Transform slot)
        {
            const float Longest=.3f;
            if(item.toy==Items.Ball){Distractions.Visual(slot,false,Longest,true);return true;}
            GameObject source=null;var run=SchoolRunController.Instance;
            if(item.belonging>0&&run!=null&&run.pickups!=null)
            {
                foreach(var pickup in run.pickups)if(pickup!=null&&pickup.itemId==item.belonging){source=pickup.visual!=null?pickup.visual:pickup.gameObject;break;}
            }
            else if(item.toy==Items.Duck){var decoy=FindAnyObjectByType<ClockworkDecoy>();if(decoy!=null)source=decoy.toyPrefab;}
            if(source==null)return false;
            var all=source.GetComponentsInChildren<MeshRenderer>(true);var shown=new List<MeshRenderer>();
            foreach(var r in all)if(r.enabled&&r.GetComponent<MeshFilter>()?.sharedMesh!=null)shown.Add(r);
            if(shown.Count==0)foreach(var r in all)if(r.GetComponent<MeshFilter>()?.sharedMesh!=null)shown.Add(r);
            if(shown.Count==0)return false;
            var holder=new GameObject("Model").transform;holder.SetParent(slot,false);
            var copies=new List<Renderer>();
            foreach(var r in shown)
            {
                Matrix4x4 m=source.transform.worldToLocalMatrix*r.transform.localToWorldMatrix;
                var copy=new GameObject(r.name,typeof(MeshFilter),typeof(MeshRenderer));copy.transform.SetParent(holder,false);
                copy.transform.localPosition=m.GetColumn(3);copy.transform.localRotation=m.rotation;copy.transform.localScale=m.lossyScale;
                copy.GetComponent<MeshFilter>().sharedMesh=r.GetComponent<MeshFilter>().sharedMesh;
                var made=copy.GetComponent<MeshRenderer>();made.sharedMaterials=r.sharedMaterials;made.shadowCastingMode=ShadowCastingMode.Off;made.receiveShadows=false;
                copies.Add(made);
            }
            Bounds b=copies[0].bounds;foreach(var c in copies)b.Encapsulate(c.bounds);
            float size=Mathf.Max(b.size.x,b.size.y,b.size.z);
            if(size>1e-4f)holder.localScale*=Longest/size;
            b=copies[0].bounds;foreach(var c in copies)b.Encapsulate(c.bounds);
            holder.position+=slot.position-b.center;
            return true;
        }

        public static MagpieNest Build(List<Vector3> spots,Vector3 magpieHome,out Vector3 stand)
        {
            Vector3 at=magpieHome,normal=Vector3.forward;
            var placed=GameObject.Find("Magpie nest spot");
            if(placed!=null)
            {
                at=placed.transform.position;normal=placed.transform.forward;normal.y=0;
                normal=normal.sqrMagnitude>.01f?normal.normalized:Vector3.forward;
                if(NavMesh.SamplePosition(at,out var floor,2f,NavMesh.AllAreas))at.y=floor.position.y;
            }
            else
            {
                // Tucked against the nearest wall that isn't a door, out of the way of anyone walking the corridor.
                float best=7f;Vector3 centre=at;
                for(int i=0;i<8;i++)
                {
                    Vector3 direction=Quaternion.Euler(0,i*45,0)*Vector3.forward;
                    if(!Physics.Raycast(centre+Vector3.up,direction,out var hit,best,~(1<<2),QueryTriggerInteraction.Ignore))continue;
                    if(Mathf.Abs(hit.normal.y)>.3f||hit.collider.GetComponentInParent<OfficeDoor>()!=null)continue;
                    if(hit.collider.name.IndexOf("door",System.StringComparison.OrdinalIgnoreCase)>=0)continue;
                    best=hit.distance;normal=hit.normal;normal.y=0;normal.Normalize();
                    at=hit.point+normal*.45f;at.y=centre.y;
                }
            }
            stand=NavMesh.SamplePosition(at+normal*.9f,out var spot,2f,NavMesh.AllAreas)?spot.position:magpieHome;
            var root=new GameObject("Magpie's nest");root.transform.SetPositionAndRotation(at,Quaternion.LookRotation(normal));
            var box=root.AddComponent<BoxCollider>();box.center=new Vector3(0,.3f,0);box.size=new Vector3(.9f,.6f,.6f);
            var nest=root.AddComponent<MagpieNest>();
            var art=Resources.Load<Texture2D>("Art/MagpieNest");var shader=Shader.Find("Confiscated/Character Cutout");
            if(art!=null&&shader!=null)
            {
                var picture=GameObject.CreatePrimitive(PrimitiveType.Quad);picture.name="Nest artwork";picture.transform.SetParent(root.transform,false);
                Destroy(picture.GetComponent<Collider>());
                picture.transform.localPosition=new Vector3(0,.5f,.1f); // a touch out from the wall: the cutout turns to face the camerapicture.transform.localScale=new Vector3(1,1,1);
                var m=new Material(shader){name="Magpie nest (runtime)"};m.SetTexture("_BaseMap",art);m.SetFloat("_Cutoff",.35f);
                var r=picture.GetComponent<MeshRenderer>();r.sharedMaterial=m;r.shadowCastingMode=ShadowCastingMode.Off;
            }
            else StandIn(root.transform);
            // Something of his in it: a warm glint that shows down the corridor.
            var lamp=new GameObject("Nest glint");lamp.transform.SetParent(root.transform,false);lamp.transform.localPosition=new Vector3(0,.9f,.2f);
            nest.glint=lamp.AddComponent<Light>();nest.glint.type=LightType.Point;nest.glint.color=new Color(1,.82f,.35f);nest.glint.range=6;
            nest.glint.intensity=0;nest.glint.shadows=LightShadows.None;
            nest.display=new GameObject("Nest hoard").transform;nest.display.SetParent(root.transform,false);nest.display.localPosition=new Vector3(0,.95f,.1f);
            return nest;
        }
        /// <summary>Until MagpieNest.png is drawn: a cardboard box of shiny odds and ends with a KEEP OUT sign on the wall.</summary>
        static void StandIn(Transform root)
        {
            Color card=new(.62f,.47f,.3f),red=new(.72f,.2f,.16f),mustard=new(.86f,.68f,.2f),green=new(.16f,.36f,.27f);
            Part(root,PrimitiveType.Cube,new Vector3(0,.16f,0),new Vector3(.8f,.32f,.5f),card);
            Part(root,PrimitiveType.Sphere,new Vector3(-.22f,.36f,.02f),new Vector3(.16f,.16f,.16f),mustard);
            Part(root,PrimitiveType.Sphere,new Vector3(.02f,.38f,-.05f),new Vector3(.2f,.2f,.2f),red);
            Part(root,PrimitiveType.Sphere,new Vector3(.24f,.35f,.06f),new Vector3(.14f,.14f,.14f),green);
            var g=new GameObject("Nest sign");g.transform.SetParent(root,false);
            g.transform.localPosition=new Vector3(0,1.05f,-.4f);g.transform.localRotation=Quaternion.Euler(0,180,0);
            var t=g.AddComponent<TextMesh>();t.font=SchoolTypography.Font;t.fontSize=64;t.characterSize=.014f;t.fontStyle=FontStyle.Bold;
            t.anchor=TextAnchor.MiddleCenter;t.alignment=TextAlignment.Center;t.color=Color.black;t.text="MAGPIE'S NEST\nKEEP OUT";
            g.GetComponent<MeshRenderer>().shadowCastingMode=ShadowCastingMode.Off;g.AddComponent<WorldLabel>();
        }
        static GameObject Part(Transform parent,PrimitiveType shape,Vector3 at,Vector3 scale,Color colour)
        {
            var go=GameObject.CreatePrimitive(shape);go.name="Stand-in part";go.transform.SetParent(parent,false);
            go.transform.localPosition=at;go.transform.localScale=scale;
            var c=go.GetComponent<Collider>();if(c!=null){c.enabled=false;Destroy(c);}
            var shader=Shader.Find("Universal Render Pipeline/Unlit");
            var m=new Material(shader!=null?shader:Shader.Find("Sprites/Default"));m.color=colour;if(m.HasProperty("_BaseColor"))m.SetColor("_BaseColor",colour);
            var r=go.GetComponent<Renderer>();r.sharedMaterial=m;r.shadowCastingMode=ShadowCastingMode.Off;
            return go;
        }
    }
}
