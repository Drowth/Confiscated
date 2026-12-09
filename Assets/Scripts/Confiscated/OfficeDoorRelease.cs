using UnityEngine;

namespace Confiscated
{
    /// <summary>Authored office control: position and appearance are editable in the school scene.</summary>
    public sealed class OfficeDoorRelease : Interactable
    {
        [SerializeField] GameObject unpressed,pressed;
        [SerializeField] TextMesh label;
        [SerializeField] AudioSource click;
        [SerializeField] Color glow=new Color(1f,.55f,.38f),doneGlow=new Color(.55f,1f,.6f),buttonGlow=new Color(1f,.16f,.06f);
        [SerializeField] float glowIntensity=3f,glowPulse=.8f,buttonGlowStrength=1.6f;
        static readonly int EmissionId=Shader.PropertyToID("_EmissionColor");
        Light spot;Renderer[] cap;MaterialPropertyBlock block;
        void Awake()
        {
            BuildSpot();
            // The cap's glow comes from Button.mat's emission mask (red areas only); colour stays black on the asset.
            cap=(unpressed!=null?unpressed:gameObject).GetComponentsInChildren<Renderer>(true);block=new MaterialPropertyBlock();
            // Default TextMesh font material ignores depth, so the label showed through every wall.
            if(label!=null&&label.GetComponent<WorldLabel>()==null){if(label.font==null)label.font=Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");label.gameObject.AddComponent<WorldLabel>();}
            if(click!=null)SchoolAudio.Route(click);
            if(unpressed!=null)unpressed.SetActive(true);
            if(pressed!=null)pressed.SetActive(false);
            if(label!=null)label.text="BLUE DOORS\nPRESS TO OPEN";
        }
        void Update()
        {
            bool open=SchoolRunController.Instance!=null&&SchoolRunController.Instance.CorridorDoorsReleased;
            float pulse=Mathf.Sin(Time.time*2.2f);
            if(spot!=null){spot.color=open?doneGlow:glow;spot.intensity=open?glowIntensity*.3f:glowIntensity+pulse*glowPulse;}
            block.SetColor(EmissionId,open?Color.black:buttonGlow*(buttonGlowStrength*(1.1f+pulse*.5f)));
            foreach(var r in cap)if(r!=null&&(label==null||r.gameObject!=label.gameObject))r.SetPropertyBlock(block);
        }
        // Small warm spot hung just off the wall so the button reads from across the office without lighting the room.
        // The prefab's +Z faces out of the wall (the label is turned to read from that side).
        void BuildSpot()
        {
            Bounds b=default;bool any=false;
            foreach(var r in GetComponentsInChildren<Renderer>())
            {
                if(label!=null&&r.gameObject==label.gameObject)continue;
                if(any)b.Encapsulate(r.bounds);else{b=r.bounds;any=true;}
            }
            Vector3 c=any?b.center:transform.position;
            Vector3 n=transform.forward;n.y=0;n=n.sqrMagnitude>.001f?n.normalized:Vector3.forward;
            var go=new GameObject("Button highlight");
            go.transform.SetParent(transform,false);
            go.transform.position=c+n*.6f+Vector3.up*.35f;
            go.transform.rotation=Quaternion.LookRotation(c-go.transform.position);
            spot=go.AddComponent<Light>();
            spot.type=LightType.Spot;spot.range=2f;spot.spotAngle=60f;spot.innerSpotAngle=30f;spot.renderMode=LightRenderMode.ForcePixel;
            spot.color=glow;spot.intensity=glowIntensity;spot.shadows=LightShadows.None;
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
