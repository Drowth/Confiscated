using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.AI;
namespace Confiscated
{
    /// <summary>
    /// Library wayfinding (full game only): the maze stays as hard, but every part of it is recognisable. Added at runtime by
    /// LibraryDarkness, built from the scene's own bookcase colliders (nothing saved into SchoolLayout.unity).
    /// - Four sections, one per quarter round the returns desk, each with its own colour: tinted bookcases, a tinted floor and
    ///   section boards where the paths cross from one section (or the desk clearing) into another.
    /// - Two faint reading lamps per section, warm with a hint of the section colour, no shadows (the shadow atlas is full).
    /// - A faint green EXIT sign over each of the three doors, on the library side.
    /// - One landmark per section in a dead end: a fallen bookcase, a returns trolley, a reading desk, a bench.
    /// - Pass the same spot a third time and Smith mutters about it, naming the section colour.
    /// </summary>
    public sealed class LibraryWayfinding : MonoBehaviour
    {
        // Same grid as the editor's LibrarySetup (16 x 9 cells over the room's inner walls, clearing in the middle).
        const int Cols=16,Rows=9;
        static readonly RectInt Clearing=new RectInt(7,3,2,3);
        static readonly Vector2Int[] DoorCells={new(0,3),new(0,4),new(7,Rows-1),new(8,Rows-1),new(11,0),new(12,0)};
        static readonly Vector2Int[] Steps={Vector2Int.right,Vector2Int.left,Vector2Int.up,Vector2Int.down};
        const float ShelfDepth=.4f,LampIntensity=4f,LampRange=3.4f,ExitIntensity=2.2f,ExitRange=2.6f;

        struct Section{public string name,colourWord;public Color colour;}
        static readonly Section[] Sections=
        {
            new(){name="STORIES",colourWord="red",colour=new Color(1f,.55f,.48f)},     // north west
            new(){name="SCIENCE",colourWord="blue",colour=new Color(.5f,.68f,1f)},     // north east
            new(){name="HISTORY",colourWord="yellow",colour=new Color(1f,.86f,.38f)},  // south west
            new(){name="POETRY",colourWord="purple",colour=new Color(.74f,.55f,1f)},   // south east
        };
        static readonly string[] Mutters=
        {
            "The {0} shelves again. I'm going round in circles.",
            "I've definitely been past these {0} shelves before.",
            "Hang on. The {0} section again?",
            "Same {0} shelves. Try a different way.",
        };

        public Bounds room;
        float x0,z0,cellW,cellH,floorY;
        bool[,] east,north;
        Transform root,dressing;
        Shader flat;Material signTemplate;
        readonly Dictionary<Vector2Int,int> visits=new();readonly Dictionary<Vector2Int,float> lastEnter=new();
        readonly HashSet<Vector2Int> signed=new();
        Vector2Int lastCell=new(-1,-1);float nextMutter;int mutterCount;

        public static int SectionOf(Vector2Int c)=>Inside(c)&&!Clearing.Contains(c)?(c.y>=5?0:2)+(c.x>=8?1:0):-1;
        static bool Inside(Vector2Int c)=>c.x>=0&&c.y>=0&&c.x<Cols&&c.y<Rows;
        Vector3 Centre(Vector2Int c)=>new(x0+(c.x+.5f)*cellW,floorY,z0+(c.y+.5f)*cellH);
        Vector2Int CellAt(Vector3 p)=>new(Mathf.FloorToInt((p.x-x0)/cellW),Mathf.FloorToInt((p.z-z0)/cellH));
        float Span(Vector2Int d)=>d.x!=0?cellW:cellH;
        bool Wall(Vector2Int c,Vector2Int d)=>d.x==1?c.x==Cols-1||east[c.x,c.y]:d.x==-1?c.x==0||east[c.x-1,c.y]:d.y==1?c.y==Rows-1||north[c.x,c.y]:c.y==0||north[c.x,c.y-1];
        int Openings(Vector2Int c)=>Steps.Count(d=>!Wall(c,d));

        void Start()
        {
            if(DemoBuild.On){enabled=false;return;}
            x0=room.min.x;z0=room.min.z;cellW=room.size.x/Cols;cellH=room.size.z/Rows;
            root=transform.parent;var maze=root!=null?root.Find("Maze"):null;
            if(maze==null){Debug.LogWarning("[Library] Wayfinding: no Maze under the library.");enabled=false;return;}
            flat=Resources.Load<Shader>("Shaders/LibraryWayfinding");
            floorY=Physics.Raycast(Centre(new Vector2Int(0,4))+Vector3.up*1.5f,Vector3.down,out var hit,3f,~0,QueryTriggerInteraction.Ignore)&&Mathf.Abs(hit.point.y)<.4f?hit.point.y:0;
            ReadMaze(maze);
            dressing=new GameObject("Library wayfinding").transform;dressing.SetParent(root,false);
            TintBookcases(maze);
            if(flat!=null)Floors();
            Lamps();
            Boards();
            if(flat!=null)ExitSigns();
            Landmarks(maze);
        }

        // ---------- The grid, from the bookcase walls ----------
        void ReadMaze(Transform maze)
        {
            east=new bool[Cols,Rows];north=new bool[Cols,Rows];
            foreach(var box in maze.GetComponentsInChildren<BoxCollider>(true))
            {
                if(box.name!="Bookcase")continue;var b=box.bounds;
                if(b.size.x>b.size.z){int c=Mathf.FloorToInt((b.center.x-x0)/cellW),r=Mathf.RoundToInt((b.center.z-z0)/cellH)-1;if(c>=0&&c<Cols&&r>=0&&r<Rows-1)north[c,r]=true;}
                else{int c=Mathf.RoundToInt((b.center.x-x0)/cellW)-1,r=Mathf.FloorToInt((b.center.z-z0)/cellH);if(c>=0&&c<Cols-1&&r>=0&&r<Rows)east[c,r]=true;}
                if(signTemplate==null)signTemplate=box.GetComponent<MeshRenderer>()?.sharedMaterial;
            }
        }

        // ---------- Colour ----------
        void TintBookcases(Transform maze)
        {
            var tinted=new Dictionary<(Material,int),Material>();
            foreach(var r in maze.GetComponentsInChildren<Renderer>(true))
            {
                if(r.name=="Bookcase"||r.sharedMaterial==null)continue;
                // Each bookcase model faces one aisle (they stand back to back): its section is the cell in front of it.
                var model=r.GetComponentInParent<LODGroup>()?.transform??r.transform;
                int s=SectionOf(CellAt(model.position+model.forward*(cellW*.5f)));if(s<0)continue;
                var key=(r.sharedMaterial,s);
                if(!tinted.TryGetValue(key,out var m))
                {m=new Material(r.sharedMaterial){name=r.sharedMaterial.name+" ("+Sections[s].name+")"};m.SetColor("_BaseColor",Color.Lerp(Color.white,Sections[s].colour,.5f));tinted[key]=m;}
                r.sharedMaterial=m;
            }
        }
        /// <summary>A multiply-blended sheet over each section's floor: carpet-coloured, the drawing and lighting still show.</summary>
        void Floors()
        {
            for(int s=0;s<Sections.Length;s++)
            {
                var v=new List<Vector3>();var t=new List<int>();
                for(int c=0;c<Cols;c++)for(int r=0;r<Rows;r++)
                {
                    if(SectionOf(new Vector2Int(c,r))!=s)continue;int i=v.Count;float y=floorY+.012f;
                    float a=x0+c*cellW,b=a+cellW,p=z0+r*cellH,q=p+cellH;
                    v.Add(new Vector3(a,y,p));v.Add(new Vector3(a,y,q));v.Add(new Vector3(b,y,q));v.Add(new Vector3(b,y,p));t.AddRange(new[]{i,i+1,i+2,i,i+2,i+3});
                }
                var mesh=new Mesh{name="Library section floor"};mesh.SetVertices(v);mesh.SetTriangles(t,0);mesh.RecalculateBounds();
                var g=new GameObject("Section floor - "+Sections[s].name);g.transform.SetParent(dressing,false);
                g.AddComponent<MeshFilter>().sharedMesh=mesh;var mr=g.AddComponent<MeshRenderer>();
                mr.sharedMaterial=Flat(Color.Lerp(Color.white,Sections[s].colour,.7f),true);mr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;mr.receiveShadows=false;
            }
        }
        Material Flat(Color c,bool multiply)
        {
            // Both in the transparent queue: they have no depth pass, so depth priming would hide them among the opaques.
            var m=new Material(flat);m.SetColor("_Color",c);m.renderQueue=2995;
            if(multiply){m.SetFloat("_SrcBlend",(float)UnityEngine.Rendering.BlendMode.DstColor);m.SetFloat("_DstBlend",(float)UnityEngine.Rendering.BlendMode.Zero);m.SetFloat("_ZWrite",0);m.renderQueue=2990;}
            return m;
        }
        readonly Dictionary<Color,Material> lit=new();
        Material Lit(Color c)
        {
            if(lit.TryGetValue(c,out var m))return m;
            m=signTemplate!=null?new Material(signTemplate):new Material(Shader.Find("Universal Render Pipeline/Lit"));
            m.SetColor("_BaseColor",c);if(m.HasProperty("_BaseMap"))m.SetTexture("_BaseMap",null);return lit[c]=m;
        }

        // ---------- Section boards ----------
        /// <summary>Boards where the paths cross into a section (from another one or the clearing) and inside each door.</summary>
        void Boards()
        {
            for(int c=0;c<Cols;c++)for(int r=0;r<Rows;r++)
            {
                var cell=new Vector2Int(c,r);int s=SectionOf(cell);if(s<0)continue;
                foreach(var d in Steps)
                {
                    var from=cell-d;if(Wall(cell,Vector2Int.zero-d)||!Inside(from)||SectionOf(from)==s)continue;
                    // Walking in along d: the board faces you on the far wall, else on a side wall.
                    Board(cell,d);
                }
            }
            foreach(var cell in DoorCells)if(SectionOf(cell)>=0)
            {var d=cell.x==0?Vector2Int.right:cell.y==Rows-1?Vector2Int.down:Vector2Int.up;Board(cell,d);}
        }
        void Board(Vector2Int cell,Vector2Int heading)
        {
            if(signed.Contains(cell))return;
            var face=Wall(cell,heading)?heading:Steps.FirstOrDefault(d=>d!=Vector2Int.zero-heading&&Wall(cell,d));
            if(face==Vector2Int.zero)return;
            signed.Add(cell);var s=Sections[SectionOf(cell)];
            Vector3 dir=new(face.x,0,face.y);var at=Centre(cell)+dir*(Span(face)/2-ShelfDepth/2-.015f)+Vector3.up*1.62f;
            var g=Box(dressing,"Section board - "+s.name,at,Quaternion.LookRotation(dir),new Vector3(.62f,.24f,.02f),Lit(s.colour));
            var cream=Box(g.transform,"Label",Vector3.zero,Quaternion.identity,Vector3.one,Lit(new Color(.95f,.92f,.84f)));
            cream.transform.localPosition=new Vector3(0,0,-.3f);cream.transform.localScale=new Vector3(.86f,.7f,.5f);
            Lettering(dressing,s.name,at-dir*.02f,dir,.009f);
        }
        static void Lettering(Transform parent,string text,Vector3 at,Vector3 dir,float size)
        {
            var g=new GameObject("Lettering");g.transform.SetParent(parent,true);g.transform.SetPositionAndRotation(at,Quaternion.LookRotation(dir));
            var t=g.AddComponent<TextMesh>();t.font=SchoolTypography.Font;t.text=text;t.fontSize=80;t.characterSize=size;t.color=new Color(.08f,.07f,.07f);
            t.anchor=TextAnchor.MiddleCenter;t.alignment=TextAlignment.Center;g.GetComponent<MeshRenderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;g.AddComponent<WorldLabel>();
        }

        // ---------- Faint lamps ----------
        HashSet<Vector2Int> Reserved()
        {
            var cells=new HashSet<Vector2Int>(DoorCells);
            var glue=FindFirstObjectByType<GluePickup>(FindObjectsInactive.Include);if(glue!=null)cells.Add(CellAt(glue.transform.position));
            var places=root.Find("Shadow places");
            if(places!=null)foreach(Transform t in places)if(t.name.StartsWith("Alcove"))cells.Add(CellAt(t.position));
            return cells;
        }
        void Lamps()
        {
            var reserved=Reserved();
            for(int s=0;s<Sections.Length;s++)
            {
                var cells=All().Where(c=>SectionOf(c)==s&&!reserved.Contains(c)&&Openings(c)>=3).ToList();
                if(cells.Count==0)cells=All().Where(c=>SectionOf(c)==s&&!reserved.Contains(c)&&Openings(c)==2).ToList();
                if(cells.Count==0)continue;
                var mid=cells.Aggregate(Vector2.zero,(a,c)=>a+(Vector2)c)/cells.Count;
                var first=cells.OrderBy(c=>((Vector2)c-mid).sqrMagnitude).First();var second=cells.OrderByDescending(c=>(c-first).sqrMagnitude).First();
                foreach(var cell in first==second?new[]{first}:new[]{first,second})Lamp(cell,s);
            }
        }
        void Lamp(Vector2Int cell,int s)
        {
            var face=Steps.FirstOrDefault(d=>Wall(cell,d));if(face==Vector2Int.zero)return;
            Vector3 dir=new(face.x,0,face.y);var wall=Centre(cell)+dir*(Span(face)/2-ShelfDepth/2);
            var lamp=new GameObject("Reading lamp - "+Sections[s].name).transform;lamp.SetParent(dressing,false);lamp.SetPositionAndRotation(wall+Vector3.up*2.3f,Quaternion.LookRotation(dir));
            Color warm=Color.Lerp(new Color(1f,.8f,.55f),Sections[s].colour,.35f);
            Box(lamp,"Bracket",wall+Vector3.up*2.3f-dir*.06f,lamp.rotation,new Vector3(.05f,.05f,.12f),Lit(new Color(.25f,.2f,.14f)));
            var shade=GameObject.CreatePrimitive(PrimitiveType.Cylinder);shade.name="Shade";Destroy(shade.GetComponent<Collider>());
            shade.transform.SetParent(lamp,false);shade.transform.position=wall+Vector3.up*2.24f-dir*.15f;shade.transform.localScale=new Vector3(.16f,.06f,.16f);
            var mr=shade.GetComponent<MeshRenderer>();mr.sharedMaterial=flat!=null?Flat(warm*3.5f,false):Lit(warm);mr.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            var l=new GameObject("Light").AddComponent<Light>();l.transform.SetParent(lamp,false);l.transform.position=wall+Vector3.up*2.05f-dir*.35f;
            l.type=LightType.Point;l.color=warm;l.intensity=LampIntensity;l.range=LampRange;l.shadows=LightShadows.None;
            Board(cell,face);
        }

        // ---------- Exits ----------
        void ExitSigns()
        {
            // Each door straddles two entry cells: (0,3)-(0,4) west, (7,8)-(8,8) north, (11,0)-(12,0) south.
            var doors=new[]{(new Vector3(x0,0,z0+4*cellH),Vector3.right),(new Vector3(x0+8*cellW,0,room.max.z),Vector3.back),(new Vector3(x0+12*cellW,0,z0),Vector3.forward)};
            var glow=Flat(new Color(.12f,1f,.38f)*6f,false);
            foreach(var (centre,inward) in doors)
            {
                var at=centre+inward*.03f+Vector3.up*(floorY+2.5f);
                var g=Box(dressing,"Exit sign",at,Quaternion.LookRotation(-inward),new Vector3(.5f,.18f,.03f),glow);
                g.GetComponent<MeshRenderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                Lettering(dressing,"EXIT",at+inward*.02f,-inward,.009f);
                var l=new GameObject("Exit glow").AddComponent<Light>();l.transform.SetParent(dressing,false);l.transform.position=at+inward*.4f-Vector3.up*.2f;
                l.type=LightType.Point;l.color=new Color(.35f,1f,.5f);l.intensity=ExitIntensity;l.range=ExitRange;l.shadows=LightShadows.None;
            }
        }

        // ---------- Landmarks ----------
        void Landmarks(Transform maze)
        {
            var reserved=Reserved();
            Vector2Int DeadEnd(int s)
            {
                var ends=All().Where(c=>SectionOf(c)==s&&!reserved.Contains(c)&&!signed.Contains(c)&&Openings(c)==1).ToList();
                if(ends.Count==0)return new Vector2Int(-1,-1);
                var cells=All().Where(c=>SectionOf(c)==s).ToList();var mid=cells.Aggregate(Vector2.zero,(a,c)=>a+(Vector2)c)/cells.Count;
                var pick=ends.OrderBy(c=>((Vector2)c-mid).sqrMagnitude).First();reserved.Add(pick);return pick;
            }
            var all=FindObjectsByType<Transform>(FindObjectsInactive.Exclude);
            // Stories: a bookcase that has toppled against the shelves opposite.
            var bookcase=maze.GetComponentsInChildren<LODGroup>().Select(l=>l.transform)
                .FirstOrDefault(t=>SectionOf(CellAt(t.position+t.forward*(cellW*.5f)))==0&&!t.GetComponentsInChildren<Renderer>().Any(r=>r.isPartOfStaticBatch));
            var cell=DeadEnd(0);if(bookcase!=null&&Inside(cell))Fallen(bookcase,cell);
            cell=DeadEnd(1);if(Inside(cell))Place(Source(all,"P_Hall_LibraryReturnCart"),cell,"Returns trolley",.2f);
            cell=DeadEnd(2);if(Inside(cell)){var desk=Place(Source(all,"PupilDesk"),cell,"Reading desk",0);if(desk!=null)Place(Source(all,"PupilChair"),cell,"Reading chair",0,desk);}
            cell=DeadEnd(3);if(Inside(cell))Place(Source(all,"P_Hall_Bench"),cell,"Reading bench",0);
        }
        /// <summary>A copy source from elsewhere in the school: not static-batched (a copy would draw the wrong mesh), plainest first.</summary>
        Transform Source(Transform[] all,string prefix)=>all.Where(t=>t.name.StartsWith(prefix)&&(t.parent==null||!t.parent.name.StartsWith(prefix))
            &&!room.Contains(new Vector3(t.position.x,room.center.y,t.position.z))&&t.GetComponentInChildren<Renderer>()!=null&&!t.GetComponentsInChildren<Renderer>().Any(r=>r.isPartOfStaticBatch))
            .OrderBy(t=>t.GetComponentsInChildren<MonoBehaviour>(true).Length).ThenBy(t=>t.GetComponentsInChildren<Renderer>(true).Length).FirstOrDefault();
        /// <summary>A plain copy (renderers only): made under an inactive holder so none of the original's scripts ever wake.</summary>
        GameObject Copy(Transform source,string name)
        {
            var holder=new GameObject("holder");holder.SetActive(false);
            var g=Instantiate(source.gameObject,holder.transform);g.name=name;
            // Immediately, while still inactive: scripts first, since they may require the rest.
            foreach(var c in g.GetComponentsInChildren<MonoBehaviour>(true).Reverse())DestroyImmediate(c);
            foreach(var c in g.GetComponentsInChildren<Component>(true))
                if(c is Collider||c is Rigidbody||c is AudioSource||c is NavMeshObstacle||c is Light)DestroyImmediate(c);
            g.transform.SetParent(dressing,false);g.transform.localScale=source.lossyScale;Destroy(holder);
            return g;
        }
        static Bounds Extent(GameObject g){var rs=g.GetComponentsInChildren<Renderer>();var b=rs[0].bounds;foreach(var r in rs)b.Encapsulate(r.bounds);return b;}
        /// <summary>Against the back wall of a dead end, its long side across it, shrunk to fit if it is too big.</summary>
        GameObject Place(Transform source,Vector2Int cell,string name,float jitter,GameObject beside=null)
        {
            if(source==null)return null;var g=Copy(source,name);var open=Steps.First(d=>!Wall(cell,d));Vector3 o=new(open.x,0,open.y);
            g.transform.SetPositionAndRotation(Vector3.zero,Quaternion.identity);var b=Extent(g);
            var across=Vector3.Cross(Vector3.up,o);
            g.transform.rotation=Quaternion.LookRotation(b.size.x>=b.size.z?o:across)*Quaternion.Euler(0,jitter*40f+(beside!=null?160:0),0);
            b=Extent(g);float width=Span(new Vector2Int(Mathf.RoundToInt(across.x),Mathf.RoundToInt(across.z)))-ShelfDepth-.15f,length=Span(open)-ShelfDepth;
            float fit=Mathf.Min(1,width/Mathf.Max(Mathf.Abs(Vector3.Dot(b.size,across)),.01f),(length*.6f)/Mathf.Max(Mathf.Abs(Vector3.Dot(b.size,o)),.01f));
            if(fit<1){g.transform.localScale*=fit;b=Extent(g);}
            float depth=Mathf.Abs(Vector3.Dot(b.size,o));
            var target=Centre(cell)-o*(length/2-depth/2-.05f);
            if(beside!=null){var db=Extent(beside);target=new Vector3(db.center.x,0,db.center.z)+o*(Mathf.Abs(Vector3.Dot(db.size,o))/2+depth/2+.05f);}
            g.transform.position+=new Vector3(target.x-b.center.x,floorY-b.min.y,target.z-b.center.z);
            Solid(g);return g;
        }
        /// <summary>Box colliders on its meshes and a carved hole in the shadow's NavMesh, so neither walks through it.</summary>
        void Solid(GameObject g)
        {
            foreach(var f in g.GetComponentsInChildren<MeshFilter>())if(f.sharedMesh!=null)f.gameObject.AddComponent<BoxCollider>();
            var b=Extent(g);var hole=new GameObject("NavMesh hole - "+g.name);hole.transform.SetParent(dressing,false);hole.transform.position=b.center;
            var o=hole.AddComponent<NavMeshObstacle>();o.shape=NavMeshObstacleShape.Box;o.carving=true;o.size=b.size;
        }
        /// <summary>A bookcase fallen sideways across a dead end, its top resting on the shelves opposite.</summary>
        void Fallen(Transform bookcase,Vector2Int cell)
        {
            var open=Steps.First(d=>!Wall(cell,d));Vector3 o=new(open.x,0,open.y),side=Vector3.Cross(Vector3.up,o);
            float width=Span(new Vector2Int(Mathf.RoundToInt(side.x),Mathf.RoundToInt(side.z)))-ShelfDepth;
            var g=Copy(bookcase,"Fallen bookcase");g.transform.SetPositionAndRotation(Vector3.zero,Quaternion.LookRotation(side));var b=Extent(g);
            float height=b.size.y,thick=Mathf.Abs(Vector3.Dot(b.size,side));
            // Pivot is the bottom of its back: stood against one side, tipped until its top front edge meets the other side.
            float lean=Mathf.Asin(Mathf.Clamp01((width-.08f-thick)/height))*Mathf.Rad2Deg;
            g.transform.rotation=Quaternion.AngleAxis(lean,Vector3.Cross(Vector3.up,side))*Quaternion.LookRotation(side);
            g.transform.position=Centre(cell)-side*(width/2)-o*.1f;
            Solid(g);
        }

        IEnumerable<Vector2Int> All(){for(int c=0;c<Cols;c++)for(int r=0;r<Rows;r++)yield return new Vector2Int(c,r);}
        static GameObject Box(Transform parent,string name,Vector3 at,Quaternion rot,Vector3 size,Material m)
        {
            var g=GameObject.CreatePrimitive(PrimitiveType.Cube);g.name=name;Destroy(g.GetComponent<Collider>());g.transform.SetParent(parent,true);
            g.transform.SetPositionAndRotation(at,rot);g.transform.localScale=size;g.GetComponent<MeshRenderer>().sharedMaterial=m;return g;
        }

        // ---------- "I've been here before" ----------
        void Update()
        {
            if(east==null||GameManager.Instance==null||!GameManager.Instance.IsPlaying||LibraryDarkness.Weight<.9f)return;
            var cam=Camera.main;if(cam==null)return;var cell=CellAt(cam.transform.position);
            if(cell==lastCell||!Inside(cell))return;lastCell=cell;
            // Pacing in and out of one cell is not going round in circles: a visit counts once every 10 seconds.
            if(lastEnter.TryGetValue(cell,out var at)&&Time.time-at<10){lastEnter[cell]=Time.time;return;}
            lastEnter[cell]=Time.time;visits.TryGetValue(cell,out int n);visits[cell]=++n;
            int s=SectionOf(cell);
            if(n<3||s<0||Time.time<nextMutter||HudController.Instance==null)return;
            nextMutter=Time.time+50;var line=Mutters[mutterCount++%Mutters.Length];
            HudController.Instance.SetBark(string.Format(line,Sections[s].colourWord),3.5f);
        }
    }
}
