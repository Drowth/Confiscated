using UnityEngine;
using UnityEngine.InputSystem;

namespace Confiscated
{
    /// <summary>
    /// Full game only: bouncy balls. 3 throws one where you're looking; staff who hear it bounce go after it the way they go
    /// after the duck (ClockworkDecoy.Lure), following it as it rolls, and stamp on it. A ball nobody has stamped on can be
    /// picked up and thrown again. Lives on the player, added by PlayerInventory.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BallThrower : MonoBehaviour
    {
        public const int Capacity=2;
        /// <summary>How far a bounce carries. Shorter than the duck's quack: this one goes where you throw it instead.</summary>
        public const float HearingRange=22;
        const float ThrowSpeed=11,ThrowLift=2.2f;
        public int Charges {get;private set;}
        public BouncyBall LastThrown {get;private set;}
        PlayerInteractor player;bool everHad;
        void Awake(){player=GetComponent<PlayerInteractor>();}
        void Start(){Distractions.SpawnPickups();}
        public bool Collect()
        {
            if(Charges>=Capacity)return false;
            Charges++;everHad=true;ItemCodex.PickUp(Items.Ball);
            return true;
        }
        /// <summary>A thrown ball picked back up off the floor: no pop-up, it's the same ball.</summary>
        public bool TakeBack()
        {
            if(Charges>=Capacity)return false;
            Charges++;TempAudio.PlayAt(TempAudio.Pickup,transform.position,.5f);
            return true;
        }
        void Update()
        {
            if((Keyboard.current!=null&&Keyboard.current.digit3Key.wasPressedThisFrame)||
                (Gamepad.current!=null&&Gamepad.current.dpad.left.wasPressedThisFrame))Throw();
        }
        public bool Throw()
        {
            var game=GameManager.Instance;
            if(player==null||player.ViewCamera==null||player.InputLocked||ComicDialogue.IsActive||Time.timeScale<=0||
                Cursor.lockState!=CursorLockMode.Locked||game==null||!game.IsPlaying)return false;
            if(Charges==0){if(everHad)HudController.Instance?.SetStatus("No ball. Fetch the one you threw, or find another.",3);return false;}
            var eye=player.ViewCamera.transform;Vector3 aim=eye.forward,from=eye.position,spot=from+aim*.5f;
            // Never start it on the far side of a wall you're standing against.
            if(Physics.Linecast(from,spot,out var wall,~(1<<2),QueryTriggerInteraction.Ignore)&&!wall.transform.IsChildOf(transform))
                spot=from+aim*Mathf.Max(0,wall.distance-BouncyBall.Radius-.03f);
            Charges--;ContextualControlHints.Used(ContextualControlHints.Action.Ball);
            LastThrown=BouncyBall.Launch(spot,aim*ThrowSpeed+Vector3.up*ThrowLift,GetComponent<CharacterController>());
            return true;
        }
    }

    /// <summary>A thrown bouncy ball: real physics, a lure from its first bounce until a few seconds after its last loud one.</summary>
    public sealed class BouncyBall : Interactable
    {
        public const float Radius=Distractions.BallSize/2;
        const float LureSeconds=5,MinBounceSpeed=1.2f;const int LoudBounces=4;
        float thrownAt,lureUntil=-1,nextLure,lastBounce=-10;
        int bounces;bool announced;
        public int Bounces=>bounces;
        public bool Luring=>Time.time<lureUntil;

        public static BouncyBall Launch(Vector3 from,Vector3 velocity,Collider thrower)
        {
            // Ignore Raycast layer: it never blocks a sight line, a lean or the glue's wall probes.
            var go=new GameObject("Thrown bouncy ball"){layer=2};go.transform.position=from;
            var shell=go.AddComponent<SphereCollider>();shell.radius=Radius;shell.sharedMaterial=Distractions.Rubber;
            var body=go.AddComponent<Rigidbody>();body.mass=.2f;body.linearDamping=.05f;body.angularDamping=.5f;
            body.collisionDetectionMode=CollisionDetectionMode.ContinuousDynamic;body.interpolation=RigidbodyInterpolation.Interpolate;
            Distractions.Visual(go.transform,false,Distractions.BallSize,true);
            // Easier to point at than a ball nine centimetres across.
            var reach=new GameObject("Pick-up reach"){layer=2};reach.transform.SetParent(go.transform,false);
            var grab=reach.AddComponent<SphereCollider>();grab.isTrigger=true;grab.radius=.3f;
            if(thrower!=null)Physics.IgnoreCollision(shell,thrower);
            var ball=go.AddComponent<BouncyBall>();ball.thrownAt=Time.time;
            body.linearVelocity=velocity;body.angularVelocity=Random.insideUnitSphere*8;
            return ball;
        }
        void OnCollisionEnter(Collision c)
        {
            float speed=c.relativeVelocity.magnitude;
            if(speed<MinBounceSpeed||Time.time-lastBounce<.12f)return;
            lastBounce=Time.time;bounces++;
            Distractions.Bounce(transform.position,speed/9);
            if(bounces>LoudBounces)return;
            lureUntil=Time.time+LureSeconds;Call();
        }
        void Update()
        {
            var game=GameManager.Instance;
            if(transform.position.y<-20||game==null||game.Current==GameManager.State.Won||game.Current==GameManager.State.Caught){Destroy(gameObject);return;}
            if(Luring&&Time.time>=nextLure&&game.IsPlaying&&!ComicDialogue.IsActive)Call();
        }
        void Call()
        {
            nextLure=Time.time+.5f;
            NoiseEvents.Emit(transform.position,BallThrower.HearingRange,ClockworkDecoy.LureSource);
            ClockworkDecoy.Lure(gameObject,transform.position,BallThrower.HearingRange);
            if(announced)return;
            var run=SchoolRunController.Instance;if(run==null)return;
            bool caretaker=run.caretaker!=null&&run.caretaker.ToyTarget==gameObject,reed=run.secondStaff!=null&&run.secondStaff.ToyTarget==gameObject;
            if(!caretaker&&!reed)return;
            announced=true;HudController.Instance?.SetStatus((caretaker?"He's":"Mr Reed's")+" gone after the ball! Keep moving!",3);
        }
        bool Settled=>Time.time-thrownAt>.6f;
        public override string GetPrompt(PlayerInteractor p)
        {
            var thrower=p.GetComponent<BallThrower>();if(thrower==null||!Settled)return null;
            return thrower.Charges>=BallThrower.Capacity?"You can only carry two balls.":"F: pick the ball back up";
        }
        public override bool CanInteract(PlayerInteractor p)
        {
            var thrower=p.GetComponent<BallThrower>();
            return thrower!=null&&Settled&&thrower.Charges<BallThrower.Capacity;
        }
        public override void Interact(PlayerInteractor p)
        {
            if(!CanInteract(p)||!p.GetComponent<BallThrower>().TakeBack())return;
            Destroy(gameObject);
        }
    }
}
