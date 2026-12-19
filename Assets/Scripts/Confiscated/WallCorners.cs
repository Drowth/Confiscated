using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
namespace Confiscated
{
    /// <summary>
    /// Tidy wall corners (full game only). Built at runtime from the bounds of every renderer wearing the corridor wall
    /// paint, so hand edits to the walls are picked up and nothing is saved into SchoolLayout.unity.
    /// - Walls that meet at a corner each stop on the other's centre line, which leaves a 7.5 cm notch on the outside of
    ///   every corner. Each notch gets a filler in the wall's own paint (same world-space UVs, so the dado band carries round).
    /// - Every outside corner then gets a painted corner bead in the door-frame trim, floor to ceiling.
    /// - Every inside corner gets a soft multiplied shade on both walls (a drawn stand-in for ambient occlusion).
    /// Corners next to a door post, and corners that look outdoors (brick skin), are left alone. No colliders, no shadows.
    /// </summary>
    public static class WallCorners
    {
        const string WallMat="M_Wall_Corridor",TrimMat="M_Painted_Trim_Pencil",RootName="Wall corners (runtime)";
        const float Snap=.004f,Notch=.2f,MinHeight=2f,Proud=.012f,Arm=.06f,ShadeWidth=.16f,ShadeDark=.72f,ShadeMid=.91f,PostGap=.05f;
        static readonly Vector2Int[] Quadrant={new(-1,-1),new(1,-1),new(-1,1),new(1,1)};

        struct Run{public int i,j,k0,k1,mask;}
        sealed class Buffers
        {
            public readonly List<Vector3> v=new(),n=new();public readonly List<Vector2> uv=new(),metres=new(),size=new();
            public readonly List<Color> c=new();public readonly List<int> t=new();
        }

        static float[] xs,ys,zs;static bool[,,] solid;
        static readonly List<Bounds> ceilings=new(),posts=new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Hook(){SceneManager.sceneLoaded-=Loaded;SceneManager.sceneLoaded+=Loaded;}
        static void Loaded(Scene scene,LoadSceneMode mode)
        {
            if(DemoBuild.On||scene.name!="SchoolLayout"||GameObject.Find(RootName)!=null)return;
            try{Build(scene);}
            catch(System.Exception e){Debug.LogWarning("[WallCorners] Skipped: "+e.Message);}
            finally{xs=ys=zs=null;solid=null;ceilings.Clear();posts.Clear();}
        }

        static void Build(Scene scene)
        {
            var walls=new List<Bounds>();Material wall=null,trim=null;
            foreach(var r in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                if(r.gameObject.scene!=scene)continue;
                var m=r.sharedMaterial;string mat=m!=null?m.name:"";
                if(mat.StartsWith(WallMat)){walls.Add(r.bounds);if(wall==null||mat==WallMat)wall=m;}
                else if(mat.StartsWith(TrimMat)&&(trim==null||mat==TrimMat))trim=m;
                if(r.name=="Ceiling")ceilings.Add(r.bounds);
                else if(r.name=="PostL"||r.name=="PostR")posts.Add(r.bounds);
            }
            if(walls.Count==0||wall==null)return;
            var shadeShader=Resources.Load<Shader>("Shaders/WallCornerShade");

            Grid(walls);
            var fill=new Buffers();var bead=new Buffers();var shade=new Buffers();
            int fills=Fill(Runs(),fill);
            int beads=0,shades=0;
            foreach(var r in Runs())
            {
                float x=xs[r.i],z=zs[r.j],y0=ys[r.k0],y1=ys[r.k1];
                if(Count(r.mask)==1)
                {
                    // One wall quadrant: an outside corner. f points into the wall, d out of it.
                    var f=Quadrant[Bit(r.mask)];var d=-f;
                    if(Outdoors(x+d.x*.3f,z+d.y*.3f)||NearPost(x,z))continue;
                    float ceiling=CeilingAt(x+d.x*.3f,z+d.y*.3f);y1=Mathf.Min(y1,ceiling);
                    float az=FaceLength(x,z,y0+.5f,false,f.y,f.x,Notch),ax=FaceLength(x,z,y0+.5f,true,f.x,f.y,Notch);
                    az=az>Notch-.015f?Arm:az*.5f;ax=ax>Notch-.015f?Arm:ax*.5f;
                    if(az<.01f||ax<.01f)continue;
                    Bead(bead,x,z,y0,y1,f,d,ax,az,y1<ceiling-.01f);beads++;
                }
                else if(shadeShader!=null)
                {
                    // Three wall quadrants: an inside corner. e points into the open quadrant.
                    var e=Quadrant[Bit(~r.mask&15)];
                    if(Outdoors(x+e.x*.3f,z+e.y*.3f))continue;
                    y1=Mathf.Min(y1,CeilingAt(x+e.x*.3f,z+e.y*.3f));
                    float wz=Mathf.Min(ShadeWidth,FaceLength(x,z,y0+.5f,false,e.y,-e.x,ShadeWidth)),wx=Mathf.Min(ShadeWidth,FaceLength(x,z,y0+.5f,true,e.x,-e.y,ShadeWidth));
                    if(wz>.03f)Shade(shade,new Vector3(x+e.x*.0015f,y0,z),new Vector3(0,0,e.y*wz),y1-y0,new Vector3(e.x,0,0));
                    if(wx>.03f)Shade(shade,new Vector3(x,y0,z+e.y*.0015f),new Vector3(e.x*wx,0,0),y1-y0,new Vector3(0,0,e.y));
                    shades++;
                }
            }
            var root=new GameObject(RootName);SceneManager.MoveGameObjectToScene(root,scene);
            Part(root.transform,"Corner fillers",fill,wall,false);
            if(trim!=null)Part(root.transform,"Corner beads",bead,trim,true);
            if(shadeShader!=null)Part(root.transform,"Corner shading",shade,new Material(shadeShader){name="Wall corner shade"},false);
            Debug.Log($"[WallCorners] {fills} notches filled, {beads} corner beads, {shades} shaded inside corners.");
        }

        // ---------- The walls as a grid of solid cells ----------
        // Cell (i,k,j) spans xs[i-1]..xs[i], ys[k]..ys[k+1], zs[j-1]..zs[j]; the first and last cells in x and z are empty padding.
        static void Grid(List<Bounds> walls)
        {
            var ax=new List<float>();var ay=new List<float>();var az=new List<float>();
            foreach(var b in walls){ax.Add(b.min.x);ax.Add(b.max.x);ay.Add(b.min.y);ay.Add(b.max.y);az.Add(b.min.z);az.Add(b.max.z);}
            xs=Merge(ax);ys=Merge(ay);zs=Merge(az);
            solid=new bool[xs.Length+1,ys.Length,zs.Length+1];
            foreach(var b in walls)
            {
                int i0=Index(xs,b.min.x)+1,i1=Index(xs,b.max.x)+1,k0=Index(ys,b.min.y),k1=Index(ys,b.max.y),j0=Index(zs,b.min.z)+1,j1=Index(zs,b.max.z)+1;
                for(int i=i0;i<i1;i++)for(int k=k0;k<k1;k++)for(int j=j0;j<j1;j++)solid[i,k,j]=true;
            }
        }
        static float[] Merge(List<float> values)
        {
            values.Sort();var kept=new List<float>{values[0]};
            foreach(float v in values)if(v-kept[kept.Count-1]>Snap)kept.Add(v);
            return kept.ToArray();
        }
        static int Index(float[] a,float v)
        {
            int lo=0,hi=a.Length;v-=Snap;
            while(lo<hi){int mid=(lo+hi)/2;if(a[mid]<v)lo=mid+1;else hi=mid;}
            return Mathf.Min(lo,a.Length-1);
        }
        static bool Solid(float x,float y,float z)
        {
            int i=0;while(i<xs.Length&&xs[i]<=x)i++;
            int j=0;while(j<zs.Length&&zs[j]<=z)j++;
            int k=0;while(k<ys.Length-1&&ys[k+1]<=y)k++;
            return y>=ys[0]&&y<ys[ys.Length-1]&&solid[i,k,j];
        }
        static int Mask(int i,int k,int j)=>(solid[i,k,j]?1:0)|(solid[i+1,k,j]?2:0)|(solid[i,k,j+1]?4:0)|(solid[i+1,k,j+1]?8:0);
        static int Count(int mask)=>(mask&1)+((mask>>1)&1)+((mask>>2)&1)+((mask>>3)&1);
        static int Bit(int mask){for(int b=0;b<4;b++)if((mask&(1<<b))!=0)return b;return 0;}

        /// <summary>Vertical edges where one or three of the four cells round them are wall, from the floor up and at least door height.</summary>
        static List<Run> Runs()
        {
            var runs=new List<Run>();int levels=ys.Length-1;
            for(int i=0;i<xs.Length;i++)for(int j=0;j<zs.Length;j++)
            {
                int k=0;
                while(k<levels)
                {
                    int mask=Mask(i,k,j),n=Count(mask);
                    if(n!=1&&n!=3){k++;continue;}
                    int k0=k;while(k<levels&&Mask(i,k,j)==mask)k++;
                    if(ys[k0]<.06f&&ys[k]-ys[k0]>=MinHeight)runs.Add(new Run{i=i,j=j,k0=k0,k1=k,mask=mask});
                }
            }
            return runs;
        }

        // ---------- Notches: an inside corner with an outside corner a wall's thickness away on both sides ----------
        static int Fill(List<Run> runs,Buffers b)
        {
            var outside=new Dictionary<long,Run>();
            foreach(var r in runs)if(Count(r.mask)==1)outside[Key(r.i,r.j)]=r;
            int count=0;
            foreach(var r in runs)
            {
                if(Count(r.mask)!=3)continue;
                var e=Quadrant[Bit(~r.mask&15)];
                int ii=r.i+e.x;while(ii>=0&&ii<xs.Length&&Mathf.Abs(xs[ii]-xs[r.i])<=Notch&&!outside.ContainsKey(Key(ii,r.j)))ii+=e.x;
                int jj=r.j+e.y;while(jj>=0&&jj<zs.Length&&Mathf.Abs(zs[jj]-zs[r.j])<=Notch&&!outside.ContainsKey(Key(r.i,jj)))jj+=e.y;
                if(ii<0||ii>=xs.Length||jj<0||jj>=zs.Length||Mathf.Abs(xs[ii]-xs[r.i])>Notch||Mathf.Abs(zs[jj]-zs[r.j])>Notch)continue;
                int top=Mathf.Min(r.k1,Mathf.Min(outside[Key(ii,r.j)].k1,outside[Key(r.i,jj)].k1));
                int a=Mathf.Min(r.i,ii),c=Mathf.Max(r.i,ii),lo=Mathf.Min(r.j,jj),hi=Mathf.Max(r.j,jj);
                if(ys[top]-ys[r.k0]<MinHeight||Outdoors(xs[ii]+e.x*.3f,zs[jj]+e.y*.3f))continue;
                bool clear=true;
                for(int i=a+1;i<=c&&clear;i++)for(int k=r.k0;k<top&&clear;k++)for(int j=lo+1;j<=hi;j++)if(solid[i,k,j]){clear=false;break;}
                if(!clear)continue;
                for(int i=a+1;i<=c;i++)for(int k=r.k0;k<top;k++)for(int j=lo+1;j<=hi;j++)solid[i,k,j]=true;
                // Only the two faces that show: flush with the walls either side, in their world-space mapping.
                float y0=ys[r.k0],h=ys[top]-y0;
                WallQuad(b,new Vector3(xs[ii],y0,zs[r.j]),new Vector3(0,0,zs[jj]-zs[r.j]),h,new Vector3(e.x,0,0));
                WallQuad(b,new Vector3(xs[r.i],y0,zs[jj]),new Vector3(xs[ii]-xs[r.i],0,0),h,new Vector3(0,0,e.y));
                count++;
            }
            return count;
        }
        static long Key(int i,int j)=>i*100000L+j;

        /// <summary>Underside of the ceiling over a point; no ceiling means open sky, where the walls wear the brick skin.</summary>
        static float CeilingAt(float x,float z)
        {
            foreach(var c in ceilings)if(x>c.min.x&&x<c.max.x&&z>c.min.z&&z<c.max.z&&c.min.y>=MinHeight)return c.min.y;
            return float.PositiveInfinity;
        }
        static bool Outdoors(float x,float z)=>ceilings.Count>0&&float.IsPositiveInfinity(CeilingAt(x,z));
        static bool NearPost(float x,float z)
        {
            foreach(var p in posts)
                if(Mathf.Max(p.min.x-x,0,x-p.max.x)<PostGap&&Mathf.Max(p.min.z-z,0,z-p.max.z)<PostGap)return true;
            return false;
        }
        /// <summary>How far a plain wall face runs from a corner: along z (or x) in direction <paramref name="along"/>, wall on the <paramref name="wallSide"/> of it.</summary>
        static float FaceLength(float x,float z,float y,bool alongX,int along,int wallSide,float max)
        {
            float length=0;
            for(int step=1;step*.01f<=max+.001f;step++)
            {
                float s=step*.01f;
                float px=alongX?x+along*s:x,pz=alongX?z:z+along*s;
                bool wall=alongX?Solid(px,y,pz+wallSide*.01f):Solid(px+wallSide*.01f,y,pz);
                bool open=alongX?!Solid(px,y,pz-wallSide*.01f):!Solid(px-wallSide*.01f,y,pz);
                if(!wall||!open)break;
                length=s;
            }
            return length;
        }

        // ---------- Meshes ----------
        static void Bead(Buffers b,float x,float z,float y0,float y1,Vector2Int f,Vector2Int d,float ax,float az,bool cap)
        {
            float h=y1-y0,ox=x+d.x*Proud,oz=z+d.y*Proud,ex=x+f.x*ax,ez=z+f.y*az;
            // The two faces that wrap the corner, then the narrow returns back to the wall.
            PencilQuad(b,new Vector3(ox,y0,oz),new Vector3(0,0,ez-oz),Vector3.up*h,new Vector3(d.x,0,0));
            PencilQuad(b,new Vector3(ox,y0,oz),new Vector3(ex-ox,0,0),Vector3.up*h,new Vector3(0,0,d.y));
            PencilQuad(b,new Vector3(x,y0,ez),new Vector3(ox-x,0,0),Vector3.up*h,new Vector3(0,0,f.y));
            PencilQuad(b,new Vector3(ex,y0,z),new Vector3(0,0,oz-z),Vector3.up*h,new Vector3(f.x,0,0));
            if(!cap)return;
            PencilQuad(b,new Vector3(ox,y1,oz),new Vector3(x-ox,0,0),new Vector3(0,0,ez-oz),Vector3.up);
            PencilQuad(b,new Vector3(x,y1,oz),new Vector3(ex-x,0,0),new Vector3(0,0,z-oz),Vector3.up);
        }
        static int Quad(Buffers b,Vector3 o,Vector3 u,Vector3 v,Vector3 n)
        {
            int at=b.v.Count;
            b.v.Add(o);b.v.Add(o+u);b.v.Add(o+u+v);b.v.Add(o+v);
            for(int i=0;i<4;i++)b.n.Add(n);
            bool flip=Vector3.Dot(Vector3.Cross(u,v),n)<0;
            b.t.Add(at);b.t.Add(flip?at+2:at+1);b.t.Add(flip?at+1:at+2);
            b.t.Add(at);b.t.Add(flip?at+3:at+2);b.t.Add(flip?at+2:at+3);
            return at;
        }
        /// <summary>A face for the Pencil Surface shader: UV2 is the position on the face in metres and UV3 the face's size, which is what draws the ink edges.</summary>
        static void PencilQuad(Buffers b,Vector3 o,Vector3 u,Vector3 v,Vector3 n)
        {
            Quad(b,o,u,v,n);
            var s=new Vector2(u.magnitude,v.magnitude);
            // Paper texture mapped in world metres, so neighbouring beads don't all show the same patch.
            float along=Mathf.Abs(n.x)>.5f?o.z:o.x,up=Mathf.Abs(n.y)>.5f?o.z:o.y;
            var p=new[]{Vector2.zero,new Vector2(s.x,0),s,new Vector2(0,s.y)};
            foreach(var q in p){b.uv.Add(new Vector2(along,up)+q);b.metres.Add(q);b.size.Add(s);b.c.Add(new Color(0,0,0,1));}
        }
        /// <summary>The wall paint's own mapping (SchoolLayoutBuilder.Solid): across in world metres over 2, height over 3, so the dado band lines up.</summary>
        static void WallQuad(Buffers b,Vector3 o,Vector3 u,float h,Vector3 n)
        {
            int at=Quad(b,o,u,Vector3.up*h,n);
            for(int i=0;i<4;i++){var w=b.v[at+i];b.uv.Add(new Vector2((Mathf.Abs(n.x)>.5f?w.z:w.x)/2,w.y/3));}
        }
        /// <summary>Darkest in the corner, gone by the far edge; the shader multiplies the wall by the vertex colour.</summary>
        static void Shade(Buffers b,Vector3 o,Vector3 u,float h,Vector3 n)
        {
            var mid=u*.35f;
            Quad(b,o,mid,Vector3.up*h,n);Quad(b,o+mid,u-mid,Vector3.up*h,n);
            Color dark=Grey(ShadeDark),half=Grey(ShadeMid),none=Color.white;
            b.c.Add(dark);b.c.Add(half);b.c.Add(half);b.c.Add(dark);
            b.c.Add(half);b.c.Add(none);b.c.Add(none);b.c.Add(half);
        }
        static Color Grey(float v)=>new(v,v,v,1);

        static void Part(Transform root,string name,Buffers b,Material material,bool pencil)
        {
            if(b.v.Count==0)return;
            var mesh=new Mesh{name=name,indexFormat=b.v.Count>65000?IndexFormat.UInt32:IndexFormat.UInt16};
            mesh.SetVertices(b.v);mesh.SetNormals(b.n);
            if(b.uv.Count==b.v.Count)mesh.SetUVs(0,b.uv);
            if(pencil){mesh.SetUVs(1,b.metres);mesh.SetUVs(2,b.size);}
            if(b.c.Count==b.v.Count)mesh.SetColors(b.c);
            mesh.SetTriangles(b.t,0);mesh.RecalculateBounds();
            if(b.uv.Count==b.v.Count)mesh.RecalculateTangents();
            var go=new GameObject(name);go.transform.SetParent(root,false);
            go.AddComponent<MeshFilter>().sharedMesh=mesh;
            var r=go.AddComponent<MeshRenderer>();r.sharedMaterial=material;
            r.shadowCastingMode=ShadowCastingMode.Off;r.lightProbeUsage=LightProbeUsage.Off;r.reflectionProbeUsage=ReflectionProbeUsage.Off;
        }
    }
}
