using UnityEngine;

namespace Confiscated
{
    /// <summary>Authored office control: position and appearance are editable in the school scene.</summary>
    public sealed class OfficeDoorRelease : Interactable
    {
        [SerializeField] GameObject unpressed,pressed;
        [SerializeField] TextMesh label;
        [SerializeField] AudioSource click;
        [SerializeField] Color glow=new Color(1f,.55f,.38f),doneGlow=new Color(.55f,1f,.6f);
        [SerializeField] float glowIntensity=2.4f,glowPulse=.6f;
        Light spot;
        void Awake()
        {
            BuildSpot();
            if(click!=null)SchoolAudio.Route(click);
            if(unpressed!=null)unpressed.SetActive(true);
            if(pressed!=null)pressed.SetActive(false);
            if(label!=null)label.text="BLUE DOORS\nPRESS TO OPEN";
        }
        void Update()
        {
            if(spot==null)return;
            bool open=SchoolRunController.Instance!=null&&SchoolRunController.Instance.CorridorDoorsReleased;
            spot.color=open?doneGlow:glow;
            spot.intensity=open?glowIntensity*.35f:glowIntensity+Mathf.Sin(Time.time*2.2f)*glowPulse;
        }
        // Small warm spot hung just off the wall so the button reads from across the office without lighting the room.
        void BuildSpot()
        {
            Bounds b=default;bool any=false;
            foreach(var r in GetComponentsInChildren<Renderer>())
            {
                if(label!=null&&r.gameObject==label.gameObject)continue;
                if(any)b.Encapsulate(r.bounds);else{b=r.bounds;any=true;}
            }
            Vector3 c=any?b.center:transform.position;
            Vector3 n=label!=null?-label.transform.forward:-transform.forward;n.y=0;n=n.sqrMagnitude>.001f?n.normalized:Vector3.forward;
            if(HitsWall(c,n))n=-n;
            var go=new GameObject("Button highlight");
            go.transform.SetParent(transform,false);
            go.transform.position=c+n*.55f+Vector3.up*.4f;
            go.transform.rotation=Quaternion.LookRotation(c-go.transform.position);
            spot=go.AddComponent<Light>();
            spot.type=LightType.Spot;spot.range=1.6f;spot.spotAngle=55f;spot.innerSpotAngle=25f;
            spot.color=glow;spot.intensity=glowIntensity;spot.shadows=LightShadows.None;
        }
        bool HitsWall(Vector3 c,Vector3 d)
        {
            foreach(var h in Physics.RaycastAll(c,d,.4f,~0,QueryTriggerInteraction.Ignore))if(!h.transform.IsChildOf(transform))return true;
            return false;
        }
        public override string GetPrompt(PlayerInteractor player)=>
            SchoolRunController.Instance!=null&&SchoolRunController.Instance.CorridorDoorsReleased?"Blue corridor doors released.":"F: open all blue corridor doors";
        public override bool CanInteract(PlayerInteractor player)=>SchoolRunController.Instance!=null&&!SchoolRunController.Instance.CorridorDoorsReleased;
        public override void Interact(PlayerInteractor player)
        {
            if(!CanInteract(player))return;
            SchoolRunController.Instance.ReleaseCorridorDoors();
            if(click!=null&&click.clip!=null)click.Play();
            if(label!=null)label.text="BLUE DOORS\nOPEN";
            if(unpressed!=null)unpressed.SetActive(false);
            if(pressed!=null)pressed.SetActive(true);
            HudController.Instance?.SetStatus("Blue corridor doors released. Bolt cutters are in Equipment.",5);
        }
    }
}
