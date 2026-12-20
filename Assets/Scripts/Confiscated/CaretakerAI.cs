using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Confiscated
{
    /// <summary>
    /// Caretaker behaviour: patrol between points (with dwell + facing), investigate noises, chase on sight,
    /// search around the last known position after losing the player, catch when close.
    /// Vision is a cone plus a physics line-of-sight check, so walls and closed doors block it.
    /// The cutout visual is a child with BillboardY; this root's forward is the facing direction.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public class CaretakerAI : MonoBehaviour
    {
        public enum State { Patrol, Investigate, Chase, Search, Frozen }

        [System.Serializable]
        public class PatrolPoint
        {
            public Transform point;
            public float dwellSeconds = 3f;
            [Tooltip("Optional: face this direction (world) while dwelling. Zero = keep arrival heading.")]
            public Vector3 faceDirection;
        }

        [Header("Patrol")]
        public List<PatrolPoint> patrol = new List<PatrolPoint>();
        [SerializeField] float patrolSpeed = 1.5f;
        [SerializeField] float investigateSpeed = 2.6f;
        [SerializeField] float chaseSpeed = 3.3f;
        [SerializeField] float turnSpeedDeg = 240f;

        [Header("Senses")]
        [SerializeField] float sightRange = 9.5f;
        [SerializeField] float sightConeDegrees = 90f;
        [SerializeField] float eyeHeight = 1.7f;
        [SerializeField] float suspicionSeconds = 0.6f;
        [SerializeField] LayerMask sightBlockers = ~0;
        [SerializeField] float catchDistance = 1.15f;

        [Header("Investigate / Search")]
        [SerializeField] float lookAroundSeconds = 5f;
        [SerializeField] float loseSightSeconds = 2.5f;
        [SerializeField] float searchRadius = 3f;
        [SerializeField] int searchPoints = 3;

        NavMeshAgent agent;
        CutoutMotion cutoutMotion;
        Transform player;
        State state = State.Patrol;
        int patrolIndex;
        float dwellUntil;
        bool dwelling;
        Vector3 pointOfInterest;
        float lookUntil;
        float lastSeenTime;
        // Which way the player was going when last seen (the search starts that way), and since when he's had no idea
        // where they are: on his round, nothing seen, nothing heard (SchoolRunController sends him to their area).
        Vector3 lastSeenHeading;
        float cluelessSince;
        public float CluelessSeconds=>state==State.Patrol&&!chatting?Mathf.Max(0,Time.time-cluelessSince):0;
        public void HoldSweep(float seconds){cluelessSince=Mathf.Max(cluelessSince,Time.time+seconds);}
        // Set when the player gets under a desk while he can see them (or has only just lost them): he goes straight to them.
        float sawDuckUntil;
        Vector3 lastSeenPos;
        float suspicion;
        int searchStep;
        bool arrivedAtPoi;
        Vector3 desiredFacing;
        bool hasDesiredFacing;
        float lastGoToTime = -10f;
        const float TravelTimeout = 14f;
        float plannedTravelTimeout = TravelTimeout;
        bool pathTimeEstimated;
        float ignorePlayerUntil;
        CaretakerPassCheck passCheck;
        float glueUntil;
        bool glueHeld;
        AudioSource voice;
        float nextSpottedShout,nextVoiceAt;
        int heardTake;
        public bool IsGlued=>glueHeld&&Time.time<glueUntil;
        static readonly RaycastHit[] catchHits = new RaycastHit[12];

        public bool OpeningRouteActive { get; private set; }
        public State Current => state;
        public bool Investigating(Vector3 position)=>state==State.Investigate&&(pointOfInterest-position).sqrMagnitude<4;
        public float Suspicion => suspicion;
        public float SuspicionSeconds => suspicionSeconds;
        public bool CanCurrentlySeePlayer { get; private set; }
        public float PlayerDistance { get; private set; } = float.PositiveInfinity;
        public float VisibilityCloseness => Mathf.Clamp01((sightRange-PlayerDistance)/Mathf.Max(.01f,sightRange-catchDistance));

        void Awake()
        {
            agent = GetComponent<NavMeshAgent>();
            passCheck=GetComponent<CaretakerPassCheck>();
            cutoutMotion = GetComponentInChildren<CutoutMotion>();
            agent.updateRotation = false; // we rotate the root ourselves so facing can be held while dwelling
        }

        void OnEnable() { NoiseEvents.OnNoise += OnNoise; ClockworkDecoy.Rattling += HearToy; ClockworkDecoy.Luring += HearLure; }
        void OnDisable() { NoiseEvents.OnNoise -= OnNoise; ClockworkDecoy.Rattling -= HearToy; ClockworkDecoy.Luring -= HearLure; CanCurrentlySeePlayer=false; }

        void Start()
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
            agent.speed = patrolSpeed;
            if(state==State.Frozen)return;
            if (patrol.Count > 0) GoTo(patrol[0].point.position, patrolSpeed);
        }

        public void Freeze()
        {
            OpeningRouteActive=false;
            state = State.Frozen;chatting = false;toyHunt = false;smashing = false;toyTarget = null;
            if(voice!=null)voice.Stop();
            cutoutMotion?.SetFrozen(true);
            if (agent.isOnNavMesh) agent.isStopped = true;
        }

        public bool TryStickInGlue(float seconds)
        {
            if(!isActiveAndEnabled||state==State.Frozen||glueHeld||seconds<=0||agent==null||!agent.enabled||!agent.isOnNavMesh)return false;
            glueHeld=true;glueUntil=Time.time+seconds;
            agent.isStopped=true;agent.velocity=Vector3.zero;cutoutMotion?.SetFrozen(true);
            GetComponent<CaretakerGait>()?.Footsteps?.Stop();
            return true;
        }

        bool TickGlue()
        {
            if(!glueHeld)return false;
            if(Time.time<glueUntil)
            {
                if(agent.enabled&&agent.isOnNavMesh){agent.isStopped=true;agent.velocity=Vector3.zero;}
                return true;
            }
            glueHeld=false;
            // A win, catch or detention can freeze him independently while glue is active.
            if(state!=State.Frozen&&GameManager.Instance!=null&&GameManager.Instance.IsPlaying)
            {
                cutoutMotion?.SetFrozen(false);
                if(agent.enabled&&agent.isOnNavMesh)agent.isStopped=false;
            }
            return false;
        }

        void Update()
        {
            CanCurrentlySeePlayer=false;
            PlayerDistance=player!=null?Vector3.Distance(transform.position,player.position):float.PositiveInfinity;
            if(TickGlue())return;
            if (ComicDialogue.IsActive || state == State.Frozen || player == null) return;
            var gm = GameManager.Instance;
            if (gm != null && !gm.IsPlaying) { Freeze(); return; }
            // The opening delivery owns his destination until the cafeteria door cue.
            if(OpeningRouteActive){TickRotation();return;}
            // A quacking toy comes first, before the player, even mid-chase.
            if (toyHunt) { TickToy(); TickRotation(); return; }

            bool sees = Time.time >= ignorePlayerUntil && CanSeePlayer();
            CanCurrentlySeePlayer=sees;
            if(passCheck!=null&&passCheck.FilterSight(sees))sees=false;
            if(passCheck!=null&&(passCheck.Checking||passCheck.Approaching)){SetFacing(player.position-transform.position);TickRotation();return;}
            if (sees)
            {
                lastSeenTime = Time.time;
                lastSeenPos = player.position;
                Vector3 going=PlayerBody!=null?PlayerBody.PlanarVelocity:Vector3.zero;
                if(going.sqrMagnitude>.25f)lastSeenHeading=going.normalized;
                suspicion = passCheck!=null&&passCheck.WitnessedOffence?1f:Mathf.Min(1f, suspicion + Time.deltaTime / suspicionSeconds);
                if (state != State.Chase && suspicion >= 1f) EnterChase();
            }
            else suspicion = Mathf.Max(0f, suspicion - Time.deltaTime / (suspicionSeconds * 2f));
            if((sees||state!=State.Patrol||chatting)&&cluelessSince<Time.time)cluelessSince=Time.time;

            switch (state)
            {
                case State.Patrol: if (chatting) TickChat(); else TickPatrol(); break;
                case State.Investigate: TickInvestigate(); break;
                case State.Chase: TickChase(sees); break;
                case State.Search: TickSearch(); break;
            }

            TickRotation();
        }

        // ------------------------------------------------------------------ states

        void TickPatrol()
        {
            if (patrol.Count == 0) return;
            if (dwelling)
            {
                if (Time.time >= dwellUntil)
                {
                    dwelling = false;
                    patrolIndex = (patrolIndex + 1) % patrol.Count;
                    GoTo(patrol[patrolIndex].point.position, patrolSpeed);
                }
                return;
            }
            if (Arrived())
            {
                var pp = patrol[patrolIndex];
                dwelling = true;
                dwellUntil = Time.time + pp.dwellSeconds;
                if (pp.faceDirection.sqrMagnitude > 0.001f) SetFacing(pp.faceDirection);
            }
        }

        void TickInvestigate()
        {
            if (!arrivedAtPoi)
            {
                if (Arrived())
                {
                    arrivedAtPoi = true;
                    lookUntil = Time.time + lookAroundSeconds;
                }
                return;
            }
            // Look around: slow turn.
            SetFacing(Quaternion.Euler(0f, 110f * Time.deltaTime, 0f) * transform.forward);
            if (Time.time >= lookUntil) ResumePatrol();
        }

        void TickChase(bool sees)
        {
            if (PlayerUnderCover)
            {
                // Seen ducking under a desk: that doesn't shake him. He goes to the desk and drags you out -- caught.
                if (Time.time - lastSeenTime <= loseSightSeconds && sawDuckUntil <= Time.time) sawDuckUntil = Time.time + 8f;
                if (Time.time < sawDuckUntil)
                {
                    GoTo(player.position, chaseSpeed);
                    SetFacing(player.position - transform.position);
                    Vector3 gap = player.position - transform.position; gap.y = 0;
                    if (!IsGlued && gap.magnitude <= catchDistance + .5f) { GameManager.Instance?.Caught(this); Freeze(); }
                    return;
                }
            }
            else sawDuckUntil = 0;
            if (sees)
            {
                GoTo(player.position, chaseSpeed);
                SetFacing(player.position - transform.position);
                // The reaching pose begins at eight feet; capture still requires close contact.
                if (CanPhysicallyCatchPlayer(Mathf.Min(catchDistance,.75f))) { GameManager.Instance?.Caught(this); Freeze(); }
            }
            else if (Time.time - lastSeenTime > loseSightSeconds)
            {
                EnterSearch();
            }
            else GoTo(lastSeenPos, chaseSpeed);
        }

        void TickSearch()
        {
            if (!Arrived()) return;
            if (!arrivedAtPoi)
            {
                arrivedAtPoi = true;
                lookUntil = Time.time + lookAroundSeconds * 0.6f;
            }
            if (Time.time < lookUntil)
            {
                SetFacing(Quaternion.Euler(0f, 140f * Time.deltaTime, 0f) * transform.forward);
                return;
            }
            if (searchStep >= searchPoints) { ResumePatrol(); return; }
            searchStep++;
            // Full game: he looks further afield, and first the way the player was running, as far as the first wall.
            float reach = DemoBuild.On ? searchRadius : Mathf.Max(searchRadius, 8f);
            bool ahead = !DemoBuild.On && searchStep == 1 && lastSeenHeading.sqrMagnitude > .01f;
            Vector3 candidate = lastSeenPos + (ahead ? lastSeenHeading : new Vector3(Random.Range(-1f, 1f), 0f, Random.Range(-1f, 1f)).normalized) * reach;
            if (ahead && NavMesh.SamplePosition(lastSeenPos, out var from, 1f, NavMesh.AllAreas) && NavMesh.Raycast(from.position, candidate, out var wall, NavMesh.AllAreas)) candidate = wall.position;
            if (NavMesh.SamplePosition(candidate, out var hit, ahead ? 2f : reach, NavMesh.AllAreas)) GoTo(hit.position, investigateSpeed);
            arrivedAtPoi = false;
        }

        // ------------------------------------------------------------------ transitions

        void EnterChase()
        {
            state = State.Chase;
            dwelling = false;chatting = false;
            if(passCheck==null||!passCheck.WitnessedOffence){HudController.Instance?.SetStatus(SchoolRunController.Instance!=null&&SchoolRunController.Instance.secondStaff==this?"Mr Reed has seen you! LEG IT!":"The caretaker has seen you! LEG IT!", 2.5f);ShoutSpotted();}
            GoTo(player.position, chaseSpeed);
        }

        /// <summary>
        /// His one voice channel (Resources/Audio/&lt;clipName&gt;). Built on first use so it survives scene rebuilds.
        /// A normal line waits for the current one to finish plus a short gap; a priority line cuts in.
        /// </summary>
        public bool Say(string clipName,bool priority=false)
        {
            if(state==State.Frozen)return false;
            if(voice==null)
            {
                var mouth=new GameObject("Caretaker voice");mouth.transform.SetParent(transform,false);mouth.transform.localPosition=Vector3.up*1.7f;
                voice=SchoolAudio.Create(mouth,SchoolAudio.Channel.Voice,true);voice.playOnAwake=false;voice.loop=false;
                voice.spatialBlend=1;voice.dopplerLevel=0;voice.rolloffMode=AudioRolloffMode.Linear;voice.minDistance=6;voice.maxDistance=40;TalkingMouth.Register(voice);
            }
            if(!priority&&(voice.isPlaying||Time.time<nextVoiceAt))return false;
            // Mr Reed runs on this AI as the second enforcer but speaks his own lines. Outside Dark Mode only the two
            // that don't mention the power cut are his; the rest stay silent rather than borrow the caretaker's voice.
            bool reed=SchoolRunController.Instance!=null&&SchoolRunController.Instance.secondStaff==this;
            if(reed)clipName=clipName.Replace("Caretaker","Reed");
            bool dark=DarkModeDialogue.TryBark(clipName,out var line);
            string normal=!reed?"Audio/"+clipName:clipName=="ReedHeardThat"||clipName=="ReedWhosThere"?"Audio/DarkMode/"+clipName:clipName=="ReedMyEyes"?"Audio/"+clipName:null;
            var clip=dark?DarkModeDialogue.Voice(line):normal!=null?Resources.Load<AudioClip>(normal):null;if(clip==null)return false;
            voice.clip=clip;voice.Play();nextVoiceAt=Time.time+clip.length+5f;
            if(dark)HudController.Instance?.SetBark(line.Caption,Mathf.Max(4,clip.length));
            return true;
        }

        /// <summary>"OI! YOU!" when he first spots you. The cooldown stops a flickering sighting repeating a 6 s shout.</summary>
        void ShoutSpotted()
        {
            if(Time.time<nextSpottedShout)return;
            if(Say("CaretakerSpotted",true))nextSpottedShout=Time.time+20f;
        }

        void EnterSearch()
        {
            state = State.Search;
            searchStep = 0;
            arrivedAtPoi = false;
            HudController.Instance?.SetStatus("He lost you. He's searching...", 2f);
            Say("CaretakerSearch");
            GoTo(lastSeenPos, investigateSpeed);
        }

        void ResumePatrol()
        {
            state = State.Patrol;
            dwelling = false;
            hasDesiredFacing = false;
            if (patrol.Count > 0) GoTo(patrol[patrolIndex].point.position, patrolSpeed);
        }

        /// <summary>Resumes patrol from a specific stop instead of wherever it last was (or index 0 on a fresh scene load).</summary>
        public void ResumePatrolFrom(int index, float graceSeconds)
        {
            if (patrol.Count > 0) patrolIndex = ((index % patrol.Count) + patrol.Count) % patrol.Count;
            ResumeAfterDetention(graceSeconds);
        }
        public void ResumeAfterDetention(float graceSeconds)
        {
            suspicion = 0f;
            ignorePlayerUntil = Time.time + graceSeconds;
            HoldSweep(graceSeconds);
            cutoutMotion?.SetFrozen(IsGlued);
            ResumePatrol();
        }
        public void StartSchoolRoutine(){patrolIndex=0;ResumeAfterDetention(0);}
        public void BeginOpeningTravel(Vector3 destination)
        {
            passCheck?.CancelCheck();OpeningRouteActive=true;
            state=State.Patrol;chatting=false;toyHunt=false;dwelling=false;suspicion=0;
            cutoutMotion?.SetFrozen(false);GoTo(destination,patrolSpeed);
        }
        public void CompleteOpeningRoute(){OpeningRouteActive=false;}
        public void SetRunPressure(int recovered)
        {
            sightRange = 24f; sightConeDegrees = 95f;
            patrolSpeed = 1.7f + recovered * .12f;
            chaseSpeed = 3.05f + recovered * .12f;
            investigateSpeed = 2.4f + recovered * .1f;
            lookAroundSeconds = 4 + recovered;
            searchPoints = 2 + recovered;
            // Early on, a spotted glimpse gives a beat to duck out of sight; by five of five it's the tight base reaction time.
            suspicionSeconds = Mathf.Lerp(1.4f, 0.6f, recovered / 5f);
            foreach (var point in patrol) point.dwellSeconds = Mathf.Max(2, 7 - recovered);
        }
        public void InvestigateArea(Vector3 approximate)
        {
            if (state != State.Patrol || Time.time < ignorePlayerUntil || !NavMesh.SamplePosition(approximate, out var hit, 12, NavMesh.AllAreas)) return;
            OnNoise(hit.position, 300, "search sweep");
        }
        public void HearSchoolWideAlarm(Vector3 position)
        {
            if(IsGlued||state==State.Chase||state==State.Frozen)return;
            if(state==State.Investigate&&Investigating(position))return;
            // A deliberate alarm is unmissable and overrides the short grace used after detention.
            ignorePlayerUntil=0;
            OnNoise(position,float.MaxValue,"copycat");
        }
        // A scripted pause in his patrol: walk to a spot, stand there facing one way for a while (the dinner lady calling
        // him over after he parks his trolley). Anything that would end his patrol (a noise, seeing the player) ends it too.
        bool chatting,chatArrived;Vector3 chatSpot,chatFacing;float chatSeconds,chatEnds;
        public bool Chatting=>chatting&&state==State.Patrol;
        /// <summary>At the chat spot, facing away (not still walking there).</summary>
        public bool ChatArrived=>Chatting&&chatArrived;
        /// <summary>During the newsletter errand he is a brisk walker the player can follow (SetRunPressure resets it).</summary>
        public void SetErrandPace(float speed){patrolSpeed=speed;if(state==State.Patrol&&!dwelling&&agent.isOnNavMesh)agent.speed=speed;}
        public void Chat(Vector3 spot,Vector3 facing,float seconds)
        {
            if(state==State.Frozen||state==State.Chase)return;
            chatting=true;chatArrived=false;chatSpot=spot;chatFacing=facing;chatSeconds=seconds;
            state=State.Patrol;dwelling=false;GoTo(spot,patrolSpeed);
        }
        void TickChat()
        {
            if(!chatArrived){if(Arrived()){chatArrived=true;chatEnds=Time.time+chatSeconds;}return;}
            SetFacing(chatFacing);
            if(Time.time>=chatEnds){chatting=false;ResumePatrol();}
        }
        public void PauseForPass(bool pause){if(agent.isOnNavMesh&&(pause||state!=State.Frozen))agent.isStopped=pause||IsGlued;}
        public void ApproachForPass(Vector3 position){GoTo(position,chaseSpeed);}
        public float PassApproachMemorySeconds=>loseSightSeconds;
        public void EndPassApproach(){PauseForPass(false);if(state!=State.Frozen)ResumePatrol();}
        public void PursuePlayerForOffence()
        {
            if(OpeningRouteActive||player==null||state==State.Frozen||GameManager.Instance==null||!GameManager.Instance.IsPlaying)return;
            lastSeenTime=Time.time;lastSeenPos=player.position;suspicion=1f;EnterChase();
        }

        // ------------------------------------------------------------------ wind-up toy
        // He cannot stand the thing: any toy he can hear, he drops everything (a chase included) to go and stamp on it,
        // ignoring the player until it is destroyed (ToySmashSeconds), then looks about and gets back to his routine.
        public const float ToyHearingRange=38,ToySmashSeconds=3;
        GameObject toyTarget;bool toyHunt,smashing;float smashEnds,nextStomp;
        // A thrown ball or the RC car moves: he keeps after it, and a stamp only lands while it's still underfoot.
        bool toyMoves;Vector3 toyGoal;float nextToyPath;
        public bool HuntingToy=>toyHunt;
        /// <summary>What he's gone after, while he's after it.</summary>
        public GameObject ToyTarget=>toyHunt?toyTarget:null;
        public bool SmashingToy=>toyHunt&&smashing;
        public int ToysSmashed {get;private set;}
        public void HearToy(GameObject toy,Vector3 at)
        {
            if(OpeningRouteActive)return;
            if(toyHunt||toy==null||IsGlued||state==State.Frozen||player==null)return;
            if(GameManager.Instance!=null&&!GameManager.Instance.IsPlaying)return;
            if(Vector3.Distance(transform.position,at)>ToyHearingRange)return;
            toyHunt=true;smashing=false;toyTarget=toy;dwelling=false;chatting=false;toyMoves=false;toyGoal=at;
            state=State.Investigate;arrivedAtPoi=false;pointOfInterest=at;
            Say(heardTake++ % 2 == 0 ? "CaretakerWhosThere" : "CaretakerHeardThat");
            GoTo(at,chaseSpeed);
        }
        /// <summary>The ball and the RC car (ClockworkDecoy.Lure): the duck's pull, heard only within <paramref name="range"/>, on a lure that moves.</summary>
        public void HearLure(GameObject toy,Vector3 at,float range)
        {
            if(toy==null||toyHunt||Vector3.Distance(transform.position,at)>range)return;
            HearToy(toy,at);
            if(toyHunt&&toyTarget==toy)toyMoves=true;
        }
        void TickToy()
        {
            // It wound down on its own before he got there.
            if(toyTarget==null){EndToy();return;}
            Vector3 at=toyTarget.transform.position,gap=at-transform.position;gap.y=0;
            if(toyMoves&&Time.time>=nextToyPath&&(at-toyGoal).sqrMagnitude>.2f)
            {
                // Driven or rolled out from under his boot: after it again.
                if(smashing&&gap.magnitude>1.6f)smashing=false;
                if(!smashing){toyGoal=at;nextToyPath=Time.time+.2f;GoTo(at,chaseSpeed);}
            }
            if(!smashing)
            {
                if(gap.magnitude>1.1f&&!Arrived())return;
                smashing=true;smashEnds=Time.time+ToySmashSeconds;nextStomp=0;GoTo(transform.position,investigateSpeed);
            }
            SetFacing(gap);
            if(Time.time>=nextStomp){nextStomp=Time.time+.55f;TempAudio.PlayAt(TempAudio.Thud,at,.9f);}
            if(Time.time<smashEnds)return;
            ToysSmashed++;TempAudio.PlayAt(TempAudio.Caught,at,.35f);Destroy(toyTarget);EndToy();
        }
        /// <summary>The toy has gone where he can't follow (the RC car, down the air vent).</summary>
        public void ForgetToy(GameObject toy){if(toyHunt&&toyTarget==toy)EndToy();}
        void EndToy()
        {
            toyHunt=false;smashing=false;toyTarget=null;
            state=State.Investigate;arrivedAtPoi=true;lookUntil=Time.time+lookAroundSeconds*.5f;
        }

        /// <summary>Whether a noise here would send him to look (chasing, frozen, glued or in a retry grace he ignores it).</summary>
        public bool WouldHear(Vector3 pos, float radius) => isActiveAndEnabled && !IsGlued && state != State.Chase && state != State.Frozen && Time.time >= ignorePlayerUntil && Vector3.Distance(transform.position, pos) <= radius;
        void OnNoise(Vector3 pos, float radius, string source)
        {
            if(OpeningRouteActive)return;
            // The toy is handled by HearToy (it needs the toy itself, to destroy it).
            if (source == "clockwork toy" || source == ClockworkDecoy.LureSource) return;
            if (IsGlued || state == State.Chase || state == State.Frozen || Time.time < ignorePlayerUntil) return;
            if (Vector3.Distance(transform.position, pos) > radius) return;
            state = State.Investigate;
            dwelling = false;chatting = false;
            arrivedAtPoi = false;
            pointOfInterest = pos;
            if (NavMesh.SamplePosition(pos, out var hit, 2f, NavMesh.AllAreas)) pointOfInterest = hit.position;
            HudController.Instance?.SetStatus(source == "phone" ? "He heard the phone!" : source == DoorSlam.Source ? "He heard the door slam. He's coming to look!" : source == "search sweep" ? "He's checking the area. Stay out of sight." : source == FirstPersonController.RunningSource ? "He heard you running!" : "He heard something...", 2f);
            if (source != "search sweep") Say(heardTake++ % 2 == 0 ? "CaretakerWhosThere" : "CaretakerHeardThat");
            GoTo(pointOfInterest, investigateSpeed);
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>True while the player hides in a locker (ViewerLockerHide): he can neither see nor catch them.</summary>
        public static bool PlayerHidden;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetHidden()=>PlayerHidden=false;
        FirstPersonController playerBody;
        FirstPersonController PlayerBody=>playerBody!=null||player==null?playerBody:(playerBody=player.GetComponent<FirstPersonController>());
        bool PlayerUnderCover=>PlayerBody!=null&&PlayerBody.UnderCover;
        bool CanSeePlayer()
        {
            if (PlayerHidden) return false;
            Vector3 eye = transform.position + Vector3.up * eyeHeight;
            // Chest height: a crouched player behind or under a desk really is out of his line of sight.
            Vector3 target = player.position + Vector3.up * (PlayerBody != null ? PlayerBody.TorsoHeight : 1.2f);
            Vector3 to = target - eye;
            float dist = to.magnitude;
            if (dist > sightRange) return false;
            // The library is dark: from outside he only sees a player standing in a window's light (LibraryWindow).
            if (LibraryWindow.HiddenInLibrary(player.position) && !LibraryWindow.InLibrary(transform.position)) return false;
            Vector3 flat = new Vector3(to.x, 0f, to.z);
            var office=GameManager.Instance?.officeMission;
            bool inOwnOffice=office!=null&&office.officeBounds.Contains(transform.position)&&office.officeBounds.Contains(player.position);
            // A pupil walking right beside him, or into his occupied office, is noticeable even behind his patrol heading.
            if (flat.magnitude>2.4f&&!inOwnOffice&&Vector3.Angle(transform.forward, flat) > sightConeDegrees * 0.5f) return false;
            if (Physics.Raycast(eye, to / dist, out var hit, dist, sightBlockers, QueryTriggerInteraction.Ignore))
                return hit.transform == player || hit.transform.IsChildOf(player);
            return true;
        }

        /// <summary>
        /// Sight and physical reach are deliberately separate. Windows may allow vision, but a catch also needs
        /// an unobstructed torso-level line and a short direct route on the NavMesh.
        /// </summary>
        public bool CanPhysicallyCatchPlayer(float maxDistance)
        {
            if(IsGlued||PlayerHidden)return false;
            if(player==null)
            {
                var found=GameObject.FindGameObjectWithTag("Player");
                if(found==null)return false;
                player=found.transform;
            }
            Vector3 flatDelta=player.position-transform.position;flatDelta.y=0;
            if(flatDelta.sqrMagnitude>maxDistance*maxDistance)return false;

            Vector3 origin=transform.position+Vector3.up*.82f;
            Vector3 target=player.position+Vector3.up*.82f;
            Vector3 delta=target-origin;float distance=delta.magnitude;
            if(distance<.001f)return true;
            int count=Physics.RaycastNonAlloc(origin,delta/distance,catchHits,distance+.05f,sightBlockers,QueryTriggerInteraction.Ignore);
            float nearest=float.MaxValue;Transform first=null;
            for(int i=0;i<count;i++)
            {
                var hit=catchHits[i];if(hit.collider==null||hit.transform==transform||hit.transform.IsChildOf(transform))continue;
                if(hit.distance<nearest){nearest=hit.distance;first=hit.transform;}
            }
            if(first==null||!(first==player||first.IsChildOf(player)))return false;

            if(!NavMesh.SamplePosition(transform.position,out var from,.3f,NavMesh.AllAreas)||
               !NavMesh.SamplePosition(player.position,out var to,.3f,NavMesh.AllAreas))return false;
            if(NavMesh.Raycast(from.position,to.position,out _,NavMesh.AllAreas))return false;
            var path=new NavMeshPath();
            if(!NavMesh.CalculatePath(from.position,to.position,NavMesh.AllAreas,path)||
               path.status!=NavMeshPathStatus.PathComplete)return false;
            float route=0;
            for(int i=1;i<path.corners.Length;i++)route+=Vector3.Distance(path.corners[i-1],path.corners[i]);
            return route<=maxDistance+.35f;
        }

        void GoTo(Vector3 pos, float speed)
        {
            if (!agent.isOnNavMesh) return;
            agent.isStopped = IsGlued;
            agent.speed = speed;
            agent.SetDestination(pos);
            hasDesiredFacing = false;
            lastGoToTime = Time.time;
            pathTimeEstimated = false;
            plannedTravelTimeout = TravelTimeout;
        }

        /// <summary>
        /// True once the agent is at its destination. Guards against the frame right after SetDestination (stale
        /// remainingDistance) and gives up after a timeout so an unreachable point cannot stall a state forever.
        /// </summary>
        bool Arrived()
        {
            if (!agent.isOnNavMesh || agent.pathPending) return false;
            if (!pathTimeEstimated && agent.hasPath)
            {
                var corners = agent.path.corners;
                float length = 0f;
                for (int i = 1; i < corners.Length; i++) length += Vector3.Distance(corners[i - 1], corners[i]);
                plannedTravelTimeout = Mathf.Max(TravelTimeout, length / Mathf.Max(agent.speed, .1f) + 8f);
                pathTimeEstimated = true;
            }
            if (Time.time - lastGoToTime < 0.3f) return false;
            if (Time.time - lastGoToTime > plannedTravelTimeout) return true;
            if (!agent.hasPath) return Vector3.Distance(transform.position, agent.destination) < 0.6f;
            return agent.remainingDistance <= Mathf.Max(agent.stoppingDistance, 0.35f);
        }

        void SetFacing(Vector3 dir)
        {
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) return;
            desiredFacing = dir.normalized;
            hasDesiredFacing = true;
        }

        void TickRotation()
        {
            Vector3 dir = hasDesiredFacing ? desiredFacing : agent.desiredVelocity;
            dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) return;
            var target = Quaternion.LookRotation(dir.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, turnSpeedDeg * Time.deltaTime);
        }

        void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(1f, 0.6f, 0f, 0.3f);
            Vector3 eye = transform.position + Vector3.up * eyeHeight;
            Vector3 l = Quaternion.Euler(0f, -sightConeDegrees * 0.5f, 0f) * transform.forward * sightRange;
            Vector3 r = Quaternion.Euler(0f, sightConeDegrees * 0.5f, 0f) * transform.forward * sightRange;
            Gizmos.DrawLine(eye, eye + l);
            Gizmos.DrawLine(eye, eye + r);
        }
    }
}
