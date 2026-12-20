using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace Confiscated
{
    /// <summary>
    /// Full game only (Docs/Magpie.md). A light-fingered pupil who wanders the corridors humming the magpie rhyme. She
    /// spots a pupil, calls "Ooh, shiny!" and runs at him; reaching him she snatches his newest belonging (never the
    /// phone; a toy if that's all he has) and keeps hold of it, keeping away from him. Hit her with a thrown ball (or
    /// have the photographer's flash go off in her face) and she drops it on the floor, runs off for ten
    /// seconds, then goes back to her rounds and will be after it again if she sees him. She is
    /// quicker than a walk and slower than a sprint, a duck, ball or RC car pulls her off him, glue holds her, and she
    /// won't follow into the library, a locker or under a desk. Put in by code, so the hand-built scene is not touched.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class MagpieStudent : MonoBehaviour
    {
        public enum Phase { Away, Wander, Spot, Approach, Flee, Admire, Bolt }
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
        public const float SpotRange=9f,SnatchReach=1.05f,TagReach=1.25f,WalkSpeed=1.5f,RunSpeed=3.5f,FleeSpeed=3.3f,TiredSpeed=2.1f;
        const float BoltSeconds=10f,BoredSeconds=120f,SpotSeconds=.9f,LoseSeconds=3.5f,GiveUpDistance=16f,ToyRange=12f,AdmireSeconds=6f,FleeSeconds=45f,TagGrace=.5f,WanderHalfAngle=110f;
        // Everywhere but the library floor (NavMesh area 3): that is the shadow's.
        const int Floor=~(1<<3);
        NavMeshAgent agent;SchoolRunController run;PlayerInteractor player;FirstPersonController legs;
        Renderer artwork;Material material,rearMaterial;MaterialPropertyBlock appearance;
        AudioSource voice,hum,feet;AudioClip[] footfalls;int lastStep,lastFootfall=-1;readonly Dictionary<string,AudioClip> clips=new();
        readonly List<Vector3> goals=new();Vector3 fleeTo,toyAt,glueFrom,lastPosition;
        Phase phase=Phase.Away;Loot loot;
        float readyAt,phaseAt,lastSeenAt,roamUntil,admireUntil,stuckUntil,travelled,repickAt;bool roaming,toldOnce;

        static MagpieStudent instance;
        /// <summary>The objective slip while something of his is missing: who has it, or where it is lying.</summary>
        public static string Objective
        {
            get
            {
                if(instance!=null&&instance.loot.belonging>0)return "A pupil has your "+instance.loot.Name.ToUpperInvariant()+". Hit her with a BALL and she'll drop it.";
                foreach(var d in MagpieDrop.Live)if(d!=null&&d.Belonging)return "She dropped your "+d.Label.ToUpperInvariant()+". Pick it up before she comes back.";
                return null;
            }
        }
        public Phase Current=>phase;
        public bool Carrying=>loot.Any;
        public bool Stuck=>Time.time<stuckUntil;
        public int Snatches{get;private set;}
        public int Drops{get;private set;}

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
            agent=GetComponent<NavMeshAgent>();instance=this;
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
            // Caught or sent to detention while she has it: she leaves it on the floor where she is rather than vanishing with it.
            if(loot.Any&&(game.Current==GameManager.State.Caught||game.Current==GameManager.State.Detention))Drop(false);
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
                    // A ball in the face on the way in: she thinks better of it.
                    if(Struck()){Say("MagpieOw","Ow! That hurt!",2f);phase=Phase.Wander;readyAt=Time.time+20;roaming=false;break;}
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
                    // No nest to run to: she keeps it and keeps away from him until she is caught, hit with a ball or startled.
                    // Only a ball gets it off her: brushing past her as she turns to run used to hand it straight back.
                    if(Time.time-phaseAt>TagGrace&&Struck()){Say("MagpieGiveBack","All right, all right! Have it back.",2.5f);Drop(true);break;}
                    // So he can never be left without a way: hold it long enough and she loses interest and puts it down herself.
                    if(Time.time-phaseAt>BoredSeconds){Drop(true);break;}
                    if(Stuck){Halt();break;}
                    Vector3 left=fleeTo-transform.position;left.y=0;
                    if(left.magnitude<1.2f||Time.time>=repickAt){fleeTo=Away(player.transform.position);repickAt=Time.time+6;}
                    // She can't keep that pace up for ever: after a while she flags, and he can walk her down.
                    Go(fleeTo,Time.time-phaseAt>FleeSeconds?TiredSpeed:FleeSpeed,.2f);
                    break;
                case Phase.Bolt:
                    if(Time.time-phaseAt>=BoltSeconds){phase=Phase.Wander;readyAt=Time.time+1;roaming=false;break;}
                    if(Stuck){Halt();break;}
                    Vector3 gap=fleeTo-transform.position;gap.y=0;
                    if(gap.magnitude<1.2f||Time.time>=repickAt){fleeTo=Away(player.transform.position);repickAt=Time.time+6;}
                    Go(fleeTo,FleeSpeed,.2f);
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
            loot=taken;phase=Phase.Flee;phaseAt=Time.time;Snatches++;fleeTo=Away(player.transform.position);repickAt=Time.time+6;
            TempAudio.PlayAt(TempAudio.Buzz,transform.position,.6f);Say("MagpieFindersKeepers","Finders keepers!",2.2f);
            NoiseEvents.Emit(transform.position,12,"magpie");
            PlayerThoughts.Instance?.Think("She's got my "+loot.Name+"! Hit her with a ball and she'll drop it.");
            // With no ball in his pocket there would be no way to get it back, so one falls out of hers as she turns.
            var thrower=player.GetComponent<BallThrower>();
            if(loot.belonging>0&&thrower!=null&&thrower.Charges<=0&&FindAnyObjectByType<BouncyBall>()==null)
            {
                Vector3 toward=player.transform.position-transform.position;toward.y=0;toward=toward.sqrMagnitude>.01f?toward.normalized:transform.forward;
                BouncyBall.Launch(transform.position+toward*.7f+Vector3.up*.25f,toward*.8f,null);
                HudController.Instance?.SetStatus("A bouncy ball fell out of her pocket. Grab it and throw it at her.",4);
            }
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
        /// <summary>Back in his pockets, picked up from where she dropped it.</summary>
        public static void Give(PlayerInteractor to,Loot item)
        {
            if(to==null||!item.Any)return;
            if(item.belonging>0){SchoolRunController.Instance?.HandBack(item.belonging);return;}
            if(item.toy==Items.Ball)to.GetComponent<BallThrower>()?.TakeBack();
            else if(item.toy==Items.Duck)to.GetComponent<ClockworkDecoy>()?.Restore();
            else if(item.toy==Items.Sweets)Sweets.On(to).Collect(1);
        }
        /// <summary>It lands on the floor beside her as the thing itself, for him to pick up; she slopes off for a while.</summary>
        void Drop(bool sulk)
        {
            if(!loot.Any)return;
            Vector3 at=transform.position+transform.right*.5f;
            if(NavMesh.SamplePosition(at,out var floor,1.5f,NavMesh.AllAreas))at=floor.position;else at=transform.position;
            MagpieDrop.Make(loot,at);loot=default;Drops++;
            TempAudio.PlayAt(TempAudio.Thud,at,.6f);
            // Ten seconds of running away from him, then back to her rounds: and if she sees him again she is after it again.
            phase=Phase.Bolt;phaseAt=Time.time;roaming=false;fleeTo=Away(player.transform.position);repickAt=Time.time+6;
            if(sulk)HudController.Instance?.SetStatus("She dropped it. Pick it up before she comes back.",3);
        }
        /// <summary>A thrown ball that is still moving and has just reached her.</summary>
        bool Struck()
        {
            foreach(var ball in FindObjectsByType<BouncyBall>(FindObjectsSortMode.None))
            {
                var body=ball.GetComponent<Rigidbody>();if(body==null||body.linearVelocity.sqrMagnitude<4)continue;
                Vector3 d=ball.transform.position-transform.position;float up=d.y;d.y=0;
                if(d.magnitude>.5f||up<-.1f||up>1.7f)continue;
                // Off her and back the way it came, with most of the sting taken out of it.
                Vector3 v=body.linearVelocity;body.linearVelocity=new Vector3(-v.x*.35f,Mathf.Abs(v.y)*.35f+1,-v.z*.35f);
                Distractions.Bounce(ball.transform.position,1);
                return true;
            }
            return false;
        }
        /// <summary>The wander point that puts the most school between her and him, not counting the one she is standing on.</summary>
        Vector3 Away(Vector3 from)
        {
            Vector3 best=goals[0];float far=-1;
            foreach(var g in goals)
            {
                if((g-transform.position).sqrMagnitude<25&&goals.Count>1)continue;
                float d=(g-from).sqrMagnitude;if(d>far){far=d;best=g;}
            }
            return best;
        }
        void GiveUp()
        {
            Say("MagpieAww","Aww. Come back!",2f);phase=Phase.Wander;readyAt=Time.time+12;roaming=false;
        }

        void HearToy(GameObject toy,Vector3 at)=>HearLure(toy,at,ToyRange);
        /// <summary>A duck, a ball or the RC car: she can't help going to look, unless her hands are already full.</summary>
        void HearLure(GameObject toy,Vector3 at,float range)
        {
            if(toy==null||phase==Phase.Away||phase==Phase.Flee||phase==Phase.Bolt||run==null||!run.RoundStarted)return;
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
            // Startled: whatever she was holding goes on the floor.
            if(loot.Any)Drop(true);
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
            if(step!=lastStep){lastStep=step;if(phase==Phase.Approach||phase==Phase.Flee||phase==Phase.Bolt)Footfall();}
            artwork.GetPropertyBlock(appearance);
            appearance.SetVector("_BaseMap_ST",new Vector4(.5f,1,step*.5f,0));
            artwork.SetPropertyBlock(appearance);
        }
    }

    /// <summary>
    /// Something the Magpie has dropped: the thing itself, turning slowly a little off the floor with a warm glint so it
    /// can be found down a corridor. F puts it back in his pockets.
    /// </summary>
    public sealed class MagpieDrop : Interactable
    {
        public static readonly List<MagpieDrop> Live=new();
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset()=>Live.Clear();
        void OnEnable(){if(!Live.Contains(this))Live.Add(this);}
        void OnDisable()=>Live.Remove(this);
        MagpieStudent.Loot loot;Transform display;Light glint;
        public string Label=>loot.Name;public bool Belonging=>loot.belonging>0;
        public override string GetPrompt(PlayerInteractor p)=>"F: take back your "+loot.Name;
        public override bool CanInteract(PlayerInteractor p)=>loot.Any&&(GameManager.Instance==null||GameManager.Instance.IsPlaying);
        public override void Interact(PlayerInteractor p)
        {
            if(!CanInteract(p))return;
            string what=loot.Name;MagpieStudent.Give(p,loot);loot=default;
            TempAudio.Grab(transform.position);
            HudController.Instance?.SetStatus("Got your "+what+" back. Keep it away from her this time.",3);
            Destroy(gameObject);
        }
        void Update()
        {
            if(glint!=null)glint.intensity=1.8f+Mathf.Sin(Time.time*5)*.7f;
            if(display==null)return;
            display.localPosition=new Vector3(0,.4f+Mathf.Sin(Time.time*2.4f)*.05f,0);display.Rotate(0,Time.deltaTime*70,0);
        }
        public static MagpieDrop Make(MagpieStudent.Loot item,Vector3 at)
        {
            var root=new GameObject("Dropped by the Magpie");root.transform.position=at;
            var reach=root.AddComponent<SphereCollider>();reach.isTrigger=true;reach.radius=.45f;reach.center=new Vector3(0,.4f,0);
            var drop=root.AddComponent<MagpieDrop>();drop.loot=item;
            drop.display=new GameObject("Dropped "+item.Name).transform;drop.display.SetParent(root.transform,false);drop.display.localPosition=new Vector3(0,.4f,0);
            if(!Model(item,drop.display))
                Part(drop.display,PrimitiveType.Cube,Vector3.zero,new Vector3(.13f,.13f,.13f),new Color(1,.85f,.3f)).transform.localRotation=Quaternion.Euler(45,0,45);
            var lamp=new GameObject("Glint");lamp.transform.SetParent(root.transform,false);lamp.transform.localPosition=new Vector3(0,.7f,0);
            drop.glint=lamp.AddComponent<Light>();drop.glint.type=LightType.Point;drop.glint.color=new Color(1,.82f,.35f);drop.glint.range=4;
            drop.glint.shadows=LightShadows.None;
            return drop;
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
