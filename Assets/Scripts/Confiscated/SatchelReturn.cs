using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

namespace Confiscated
{
    /// <summary>
    /// The desk in the reflection room, once Smith is carrying the satchel (<see cref="SatchelPickup"/>): putting it down
    /// plays the secret ending. The name tag is read, the caretaker comes to the doorway and says sorry instead of
    /// chasing, she answers, and the run ends as REMEMBERED. Built in code around the scene's "Isolation desk".
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SatchelReturn : Interactable
    {
        /// <summary>Her first name. Only ever shown here and on the end card.</summary>
        public const string Name="Wendy";
        const string CaretakerLine="I counted the keys. I never counted you. I'm sorry.",HerLine="You remembered.";
        static readonly Vector3 DeskFallback=new(-17.65f,0,5.1f);
        BoxCollider zone;
        bool playing;

        public static void Install()
        {
            if(DemoBuild.On||FindFirstObjectByType<SatchelReturn>()!=null)return;
            HangBlackboard();
            var desk=GameObject.Find("Isolation desk");
            Vector3 at=desk!=null?desk.transform.position:DeskFallback;
            var root=new GameObject("Satchel desk (secret ending)");
            // The desk top, wherever the furniture puts it.
            Vector3 top=Physics.Raycast(at+Vector3.up*1.6f,Vector3.down,out var hit,1.6f,~0,QueryTriggerInteraction.Ignore)?hit.point:at+Vector3.up*.72f;
            root.transform.position=top;
            var spot=root.AddComponent<SatchelReturn>();
            spot.zone=root.AddComponent<BoxCollider>();spot.zone.center=new Vector3(0,.2f,0);spot.zone.size=new Vector3(.9f,.5f,.9f);spot.zone.enabled=false;
        }

        /// <summary>Her lines, on the one bare wall of the room (the south one, above the tally marks). Part of the room, so the blackout treats it the same.</summary>
        static void HangBlackboard()
        {
            var room=FindFirstObjectByType<IsolationRoom>();var chalk=Resources.Load<Texture2D>("Art/Isolation/Blackboard");
            if(room==null||chalk==null||room.transform.Find("Blackboard")!=null)return;
            var board=new GameObject("Blackboard").transform;board.SetParent(room.transform,true);
            // South wall's inner face is z 3.63; the room runs x -18.2 .. -14.96. Faces north, into the room.
            board.SetPositionAndRotation(new Vector3(-16.58f,1.52f,3.665f),Quaternion.identity);
            var lit=Shader.Find("Universal Render Pipeline/Lit");if(lit==null)return;
            var frame=GameObject.CreatePrimitive(PrimitiveType.Cube);frame.name="Frame";Destroy(frame.GetComponent<Collider>());
            frame.transform.SetParent(board,false);frame.transform.localScale=new Vector3(1.9f,.98f,.03f);
            var wood=new Material(lit){color=new Color(.3f,.2f,.12f)};wood.SetFloat("_Smoothness",.1f);frame.GetComponent<MeshRenderer>().sharedMaterial=wood;
            var face=GameObject.CreatePrimitive(PrimitiveType.Quad);face.name="Chalk face";Destroy(face.GetComponent<Collider>());
            // A quad shows on its local -Z side: turned round to show towards +Z.
            face.transform.SetParent(board,false);face.transform.localPosition=new Vector3(0,0,.017f);face.transform.localRotation=Quaternion.Euler(0,180,0);
            face.transform.localScale=new Vector3(1.8f,.9f,1);
            var slate=new Material(lit){name="Reflection room blackboard (runtime)"};slate.SetTexture("_BaseMap",chalk);slate.SetFloat("_Smoothness",.05f);
            face.GetComponent<MeshRenderer>().sharedMaterial=slate;
        }

        bool Ready=>SatchelPickup.Held&&!playing&&IsolationRoom.Open;
        void Update(){if(zone!=null&&zone.enabled!=Ready)zone.enabled=Ready;}
        public override string GetPrompt(PlayerInteractor player)=>Ready?"F: put the satchel back on her desk":null;
        public override bool CanInteract(PlayerInteractor player)=>Ready;
        public override void Interact(PlayerInteractor player)
        {
            if(!Ready||!SatchelPickup.GiveBack())return;
            playing=true;zone.enabled=false;StartCoroutine(Ending(player));
        }

        IEnumerator Ending(PlayerInteractor player)
        {
            var run=SchoolRunController.Instance;var mover=player.GetComponent<FirstPersonController>();
            // Nobody hunts from here on. Smith stays put but can look round.
            run?.PauseStaff();run?.caretaker?.Freeze();
            player.InputLocked=true;if(mover!=null)mover.MovementLocked=true;
            var satchel=SatchelPickup.MakeVisual(transform);
            run?.GetComponent<EscapeRunFeedback>()?.PickupCue();
            yield return new WaitForSeconds(.9f);

            // The tag, wiped clean.
            var card=ShowTag(out var group);
            for(float t=0;t<.6f;t+=Time.deltaTime){if(group!=null)group.alpha=t/.6f;yield return null;}
            if(group!=null)group.alpha=1;
            BringCaretaker(run);
            yield return new WaitForSeconds(card!=null?4.6f:.5f);
            for(float t=0;t<.6f;t+=Time.deltaTime){if(group!=null)group.alpha=1-t/.6f;yield return null;}
            if(card!=null)Destroy(card);
            if(card==null)HudController.Instance?.SetStatus("The name tag, under the dust: "+Name+".",4);

            // He is in the doorway. He does not come in.
            float spoken=Speak(run!=null&&run.caretaker!=null?run.caretaker.transform.position+Vector3.up*1.7f:transform.position,"CaretakerSorry",5.5f);
            HudController.Instance?.SetBark("Caretaker: "+CaretakerLine,spoken+.4f);
            yield return new WaitForSeconds(spoken+1.1f);
            var her=ShowHer();
            spoken=Speak(her!=null?her.transform.position+Vector3.up*1.2f:transform.position+Vector3.up*.3f,"CopycatRemembered",2.6f);
            HudController.Instance?.SetBark(Name+": "+HerLine,spoken+.4f);
            yield return new WaitForSeconds(spoken+1.4f);
            GameManager.Instance?.CompleteRemembered();
        }

        /// <summary>Stands him in the corridor just outside the doorway, facing in. Done while the name tag fills the screen.</summary>
        void BringCaretaker(SchoolRunController run)
        {
            var him=run!=null?run.caretaker:null;var boards=FindFirstObjectByType<BoardedDoorway>();
            if(him==null||boards==null)return;
            Vector3 door=boards.transform.position,outward=door-transform.position;outward.y=0;
            // The doorway is in an east or west wall: out is along x.
            outward=new Vector3(Mathf.Sign(outward.x),0,0);
            if(!NavMesh.SamplePosition(door+outward*1.1f,out var spot,2f,NavMesh.AllAreas))return;
            var agent=him.GetComponent<NavMeshAgent>();
            if(agent!=null&&agent.enabled)agent.Warp(spot.position);else him.transform.position=spot.position;
            him.transform.rotation=Quaternion.LookRotation(-outward);
        }

        /// <summary>
        /// She steps inside the doorway and waves: the one time she is seen moving on her own account. The Copycat who
        /// was waiting by the boards is put away so there are never two of her.
        /// </summary>
        GameObject ShowHer()
        {
            var art=Resources.Load<Texture2D>("Art/CopycatWave");var shader=Shader.Find("Confiscated/Character Cutout");
            var boards=FindFirstObjectByType<BoardedDoorway>();
            if(art==null||shader==null||boards==null)return null;
            var copycat=FindFirstObjectByType<CopycatStudent>();if(copycat!=null)copycat.gameObject.SetActive(false);
            Vector3 door=boards.transform.position,inward=transform.position-door;inward.y=0;inward=new Vector3(Mathf.Sign(inward.x),0,0);
            // Just inside, to one side of the opening, so the caretaker behind her in the corridor still shows.
            var root=new GameObject("Wendy, waving");root.transform.position=new Vector3(door.x+inward.x*.55f,0,door.z+.45f);
            root.AddComponent<BillboardY>();
            var quad=GameObject.CreatePrimitive(PrimitiveType.Quad);quad.name="Waving artwork";Destroy(quad.GetComponent<Collider>());
            float tall=1.5f,wide=tall*art.width/art.height;
            quad.transform.SetParent(root.transform,false);quad.transform.localPosition=new Vector3(0,tall/2,0);quad.transform.localScale=new Vector3(wide,tall,1);
            var paint=new Material(shader){name="Wendy waving (runtime)"};paint.SetTexture("_BaseMap",art);paint.SetFloat("_Cutoff",.35f);
            quad.GetComponent<MeshRenderer>().sharedMaterial=paint;
            CharacterShadowLighting.Invalidate();
            return root;
        }

        /// <summary>Plays a recorded line from Resources/Audio if it exists. Returns how long to hold its caption.</summary>
        float Speak(Vector3 at,string clipName,float fallbackSeconds)
        {
            var clip=Resources.Load<AudioClip>("Audio/"+clipName);if(clip==null)return fallbackSeconds;
            var mouth=new GameObject("Secret ending voice");mouth.transform.position=at;
            var voice=SchoolAudio.Create(mouth,SchoolAudio.Channel.Voice,true);voice.playOnAwake=false;voice.loop=false;
            voice.spatialBlend=1;voice.dopplerLevel=0;voice.rolloffMode=AudioRolloffMode.Linear;voice.minDistance=3;voice.maxDistance=20;
            voice.clip=clip;voice.Play();Destroy(mouth,clip.length+1);
            return clip.length;
        }

        GameObject ShowTag(out CanvasGroup group)
        {
            group=null;
            var art=Resources.Load<Texture2D>("Art/SatchelNameTag");if(art==null)return null;
            var root=new GameObject("Name tag close-up",typeof(Canvas),typeof(CanvasScaler),typeof(CanvasGroup));
            var canvas=root.GetComponent<Canvas>();canvas.renderMode=RenderMode.ScreenSpaceOverlay;canvas.sortingOrder=29000;
            var scaler=root.GetComponent<CanvasScaler>();scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution=new Vector2(1920,1080);scaler.matchWidthOrHeight=1f;
            group=root.GetComponent<CanvasGroup>();group.alpha=0;group.blocksRaycasts=false;group.interactable=false;
            var back=new GameObject("Ink surround",typeof(RectTransform),typeof(Image));back.transform.SetParent(root.transform,false);
            var br=(RectTransform)back.transform;br.anchorMin=Vector2.zero;br.anchorMax=Vector2.one;br.offsetMin=br.offsetMax=Vector2.zero;
            back.GetComponent<Image>().color=new Color(.025f,.035f,.045f,.96f);back.GetComponent<Image>().raycastTarget=false;
            var picture=new GameObject("Name tag",typeof(RectTransform),typeof(RawImage));picture.transform.SetParent(root.transform,false);
            var pr=(RectTransform)picture.transform;pr.anchorMin=pr.anchorMax=pr.pivot=new Vector2(.5f,.5f);
            // 3:2 artwork, as tall as the screen allows with a margin.
            pr.sizeDelta=new Vector2(1380,920);
            var image=picture.GetComponent<RawImage>();image.texture=art;image.raycastTarget=false;
            return root;
        }
    }
}
