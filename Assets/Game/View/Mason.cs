using System.Collections.Generic;
using UnityEngine;

namespace RuneSmash.Game {
    // Builds the meshes of crafted models: convex bodies, and the fittings on them such as
    // windows and balconies joined into one skin. Every vertex carries its colour, and its
    // model position with the kind of surface, so a whole city draws with one material.
    public sealed partial class Mason {
        readonly List<Vector3> points=new(), normals=new();
        readonly List<Vector4> stock=new();
        readonly List<Color32> dyes=new();
        readonly List<Vector4> faces=new();   // place on a window, railing or leaf card, and its size
        readonly List<int> order=new();
        static Material paint;
        public static Material Paint=>metre>0?Photo:paint?paint:paint=new Material(Resources.Load<Shader>("Crafted City")){name="Crafted city"};
        // What a cut or broken wall shows inside.
        public static Material Core=>metre>0?PhotoCore:Art.Paint("E2AB68");
        // Rubble is solid right through.
        public static Material Rubble=>metre>0?PhotoRubble:Core;
        public bool Empty=>order.Count==0;
        // What fittings hang under a part: solid things, and things seen through on a photographic board.
        public static readonly string[] Worn={"Fittings","Railings"};

        static Vector3 V(float[] v,Vector3 or=default)=>v!=null&&v.Length>=3?new Vector3(v[0],v[1],v[2]):or;
        public static int Kind(string material)=>material switch{
            "plaster"=>1,"stone"=>2,"wood"=>3,"tile"=>4,"grass"=>5,"sand"=>6,"leaf"=>7,"paving"=>8,"water"=>9,"glass"=>10,"metal"=>11,"cloth"=>12,
            "bark"=>15,"marking"=>16,"lacquer"=>17,"lamp"=>18,"brick"=>20,"render"=>21,"rasilla"=>22,"gravel"=>23,"asphalt"=>24,"concrete"=>25,"backdrop"=>27,"ashlar"=>29,"mosaic"=>30,_=>0};
        static readonly Dictionary<string,Color32> known=new();
        static Color32 Dye(string hex){
            if(string.IsNullOrEmpty(hex))hex="F2C387";
            if(known.TryGetValue(hex,out var c))return c;
            ColorUtility.TryParseHtmlString("#"+hex,out var full);
            return known[hex]=full;
        }
        void Tri(Vector3 a,Vector3 b,Vector3 c,Vector3 inside,Color32 dye,int kind,System.Func<Vector3,Vector3> smooth=null){
            var n=Vector3.Cross(b-a,c-a);
            if(n.sqrMagnitude<1e-12f)return;
            if(Vector3.Dot(n,(a+b+c)/3-inside)<0){(b,c)=(c,b);n=-n;}
            n.Normalize();
            int at=points.Count;
            foreach(var p in new[]{a,b,c}){
                points.Add(p);normals.Add(smooth!=null?smooth(p):n);stock.Add(new Vector4(p.x+home.x,p.y+home.y,p.z+home.z,kind));dyes.Add(dye);faces.Add(default);
            }
            order.Add(at);order.Add(at+1);order.Add(at+2);
        }
        // The outline of the underside, in metres about the middle.
        static Vector2[] Plan(string shape,Vector3 size,int sides,float[] plan){
            if(plan!=null&&plan.Length>=6){
                var own=new Vector2[plan.Length/2];
                for(int i=0;i<own.Length;i++)own[i]=new Vector2(plan[i*2],plan[i*2+1]);
                return own;
            }
            if(shape=="cylinder"&&sides<3)sides=16;
            if(sides<3)return new[]{new Vector2(-size.x,-size.z)/2,new Vector2(size.x,-size.z)/2,new Vector2(size.x,size.z)/2,new Vector2(-size.x,size.z)/2};
            var round=new Vector2[sides];
            for(int i=0;i<sides;i++){
                float a=(i+.5f)*Mathf.PI*2/sides;
                round[i]=new Vector2(Mathf.Cos(a)*size.x,Mathf.Sin(a)*size.z)/2;
            }
            return round;
        }
        void Prism(Matrix4x4 to,Vector2[] plan,float height,float[] top,float[] shift,Color32 dye,int kind){
            float tx=top!=null&&top.Length>=2?top[0]:1,tz=top!=null&&top.Length>=2?top[1]:1;
            float sx=shift!=null&&shift.Length>=2?shift[0]:0,sz=shift!=null&&shift.Length>=2?shift[1]:0;
            int n=plan.Length;
            var lo=new Vector3[n];var hi=new Vector3[n];
            Vector3 inside=default;
            for(int i=0;i<n;i++){
                lo[i]=to.MultiplyPoint3x4(new Vector3(plan[i].x,-height/2,plan[i].y));
                hi[i]=to.MultiplyPoint3x4(new Vector3(plan[i].x*tx+sx,height/2,plan[i].y*tz+sz));
                inside+=(lo[i]+hi[i])/(2*n);
            }
            for(int i=0;i<n;i++){
                int k=(i+1)%n;
                Tri(lo[i],lo[k],hi[k],inside,dye,kind);Tri(lo[i],hi[k],hi[i],inside,dye,kind);
                if(i<2)continue;
                Tri(lo[0],lo[i-1],lo[i],inside,dye,kind);Tri(hi[0],hi[i-1],hi[i],inside,dye,kind);
            }
        }
        void Ball(Matrix4x4 to,Vector3 size,Color32 dye,int kind){
            const int around=8,up=5;
            int at=points.Count;
            var turn=to.inverse.transpose;
            for(int j=0;j<=up;j++)for(int i=0;i<=around;i++){
                float a=i*Mathf.PI*2/around+j*.4f,b=Mathf.PI*(j/(float)up-.5f);
                var n=new Vector3(Mathf.Cos(a)*Mathf.Cos(b),Mathf.Sin(b),Mathf.Sin(a)*Mathf.Cos(b));
                var p=to.MultiplyPoint3x4(Vector3.Scale(n,size/2));
                points.Add(p);normals.Add(turn.MultiplyVector(new Vector3(n.x/size.x,n.y/size.y,n.z/size.z)).normalized);
                stock.Add(new Vector4(p.x,p.y,p.z,kind));dyes.Add(dye);faces.Add(default);
                if(j==up||i==around)continue;
                int q=at+j*(around+1)+i,r=q+around+1;
                order.Add(q);order.Add(r);order.Add(q+1);order.Add(q+1);order.Add(r);order.Add(r+1);
            }
        }
        // Ground that rises and falls: a grid of heights with sides down to its foot.
        void Field(Matrix4x4 to,Vector3 size,int[] cells,float[] heights,Color32 dye,int kind){
            int nx=cells[0],nz=cells[1];
            Vector3 P(int x,int z,bool foot=false)=>to.MultiplyPoint3x4(new Vector3((x/(float)nx-.5f)*size.x,foot?-size.y:heights[z*(nx+1)+x],(z/(float)nz-.5f)*size.z));
            var under=to.MultiplyPoint3x4(Vector3.down*1000);
            // Lit as one rounded slope rather than as facets.
            var fall=new Dictionary<Vector3,Vector3>();
            for(int z=0;z<=nz;z++)for(int x=0;x<=nx;x++)
                fall[P(x,z)]=Vector3.Cross(P(x,Mathf.Min(z+1,nz))-P(x,Mathf.Max(z-1,0)),P(Mathf.Min(x+1,nx),z)-P(Mathf.Max(x-1,0),z)).normalized;
            Vector3 Soft(Vector3 p)=>fall[p];
            for(int z=0;z<nz;z++)for(int x=0;x<nx;x++){
                Tri(P(x,z),P(x+1,z),P(x+1,z+1),under,dye,kind,Soft);Tri(P(x,z),P(x+1,z+1),P(x,z+1),under,dye,kind,Soft);
            }
            var middle=to.MultiplyPoint3x4(Vector3.down*size.y/2);
            void Side(int x,int z,int u,int w){
                var soil=Dye("B08A60");
                Tri(P(x,z),P(u,w),P(u,w,true),middle,soil,6);Tri(P(x,z),P(u,w,true),P(x,z,true),middle,soil,6);
            }
            for(int x=0;x<nx;x++){Side(x,0,x+1,0);Side(x,nz,x+1,nz);}
            for(int z=0;z<nz;z++){Side(0,z,0,z+1);Side(nx,z,nx,z+1);}
        }
        public void Add(DetailDef d){
            var size=V(d.size,Vector3.one);
            var dye=Dye(d.color);
            int kind=Kind(d.material);
            Vector3 at=V(d.at),du=V(d.du),dv=V(d.dv);
            var turn=Quaternion.Euler(V(d.turn));
            int nu=d.n!=null&&d.n.Length>0?Mathf.Max(1,d.n[0]):1,nv=d.n!=null&&d.n.Length>1?Mathf.Max(1,d.n[1]):1;
            bool prop=metre>0&&Prop(d,at,du,dv,nu,nv,dye);
            if(prop)return;
            var plan=d.shape=="ball"||d.shape=="field"?null:Plan(d.shape,size,d.sides,d.plan);
            for(int j=0;j<nv;j++)for(int i=0;i<nu;i++){
                var to=Matrix4x4.TRS(at+du*i+dv*j,turn,Vector3.one);
                if(d.shape=="ball")Ball(to,size,dye,kind);
                else if(d.shape=="field")Field(to,size,d.cells,d.heights,dye,kind);
                else Prism(to,plan,size.y,d.top,d.shift,dye,kind);
            }
        }
        public Mesh Finish(string name){
            var mesh=new Mesh{name=name};
            if(points.Count>65000)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(points);mesh.SetNormals(normals);mesh.SetUVs(0,stock);mesh.SetColors(dyes);
            if(metre>0)mesh.SetUVs(1,faces);
            mesh.SetTriangles(order,0);mesh.RecalculateBounds();
            return mesh;
        }

        // A crafted part: its convex body, and its fittings as a child that has no collider.
        public static GameObject Body(PartDef d){
            var g=new GameObject(d.id);
            var size=V(d.size,Vector3.one);
            var m=new Mason{home=metre>0?V(d.at):default};
            m.Prism(Matrix4x4.identity,Plan(d.shape,size,d.sides,d.plan),size.y,d.top,d.shift,Dye(d.color),Kind(d.material));
            var mesh=m.Finish(d.id);
            g.AddComponent<MeshFilter>().sharedMesh=mesh;
            g.AddComponent<MeshRenderer>().sharedMaterial=Paint;
            if(d.shape=="box")g.AddComponent<BoxCollider>().size=size;
            else{var hull=g.AddComponent<MeshCollider>();hull.sharedMesh=mesh;hull.convex=true;}
            if(d.fittings==null||d.fittings.Length==0)return g;
            Mason skin=new(){home=m.home},thin=new(){home=m.home};
            foreach(var f in d.fittings)(metre>0&&f.shape=="lace"?thin:skin).Add(f);
            if(!thin.Empty)Skin(g.transform,thin.Finish("Railings"),"Railings");
            if(skin.Empty)return g;
            var worn=skin.Finish("Fittings");
            Skin(g.transform,worn);
            // Window frames are too slight for their shadows to be worth drawing.
            var reach=mesh.bounds;reach.Expand(1.1f);
            if(reach.Contains(worn.bounds.min)&&reach.Contains(worn.bounds.max))
                g.transform.Find("Fittings").GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }
        public static void Skin(Transform owner,Mesh mesh,string name="Fittings",UnityEngine.Rendering.ShadowCastingMode shade=UnityEngine.Rendering.ShadowCastingMode.On){
            if(!mesh)return;
            var g=new GameObject(name){layer=2};
            g.transform.SetParent(owner,false);
            g.AddComponent<MeshFilter>().sharedMesh=mesh;
            var look=g.AddComponent<MeshRenderer>();
            look.sharedMaterial=name=="Railings"?PhotoThin:Paint;look.shadowCastingMode=shade;
        }
        // Everything that is not a building: ground, water, trees, boats.
        public static void Scenery(SceneryDef[] groups,Transform parent){
            if(groups==null)return;
            foreach(var s in groups)for(int pass=0;pass<(metre>0?2:1);pass++){
                // Leaves have holes and are drawn apart, so everything solid can hide what is behind it.
                var m=new Mason{pass=pass};
                var starts=new List<int>();var boxes=new List<Bounds>();var spots=new List<Vector2>();float wide=0;
                foreach(var d in s.items)if(pass==0||d.shape=="tree"){
                    int corner=m.points.Count,first=m.order.Count;m.Add(d);
                    if(m.order.Count==first)continue;
                    var b=new Bounds(m.points[corner],Vector3.zero);for(int i=corner+1;i<m.points.Count;i++)b.Encapsulate(m.points[i]);
                    // A tree, a lamp or a person may be made of several things. They all stand where the first of them does.
                    var spot=new Vector2(V(d.at).x,V(d.at).z);float size=Mathf.Max(b.size.x,b.size.z);
                    if(metre<=0&&spots.Count>0&&size<3&&wide<3&&(spot-spots[^1]).sqrMagnitude<.2f)spot=spots[^1];
                    wide=size;
                    starts.Add(first);boxes.Add(b);spots.Add(spot);
                }
                if(m.Empty)continue;
                var g=new GameObject(s.id);
                g.transform.SetParent(parent,false);
                var mesh=m.Finish(s.id);
                starts.Add(m.order.Count);
                var lot=g.AddComponent<Lot>();lot.triangle=starts.ToArray();lot.box=boxes.ToArray();lot.spot=spots.ToArray();
                g.AddComponent<MeshFilter>().sharedMesh=mesh;
                g.AddComponent<MeshRenderer>().sharedMaterial=pass>0?PhotoThin:Paint;
                if(s.solid&&pass==0)g.AddComponent<MeshCollider>().sharedMesh=mesh;else g.layer=2;
                if(s.flat)g.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }
    }
}
