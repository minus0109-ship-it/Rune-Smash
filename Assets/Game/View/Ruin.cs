using System.Collections.Generic;
using UnityEngine;

namespace RuneSmash.Game {
    // What a true-size storey breaks into: panels of its outer walls with what is left of the
    // windows, sheets of floor with bent bars sticking out, beams, thin inner walls and twisted railings.
    public sealed partial class Mason {
        const int Broken=28;
        public struct Shard {
            public Mesh mesh;
            public Vector3 centre;           // in the space of the part
            public Vector3 box;              // size along its own axes
            public Quaternion turn;
            public float bulk;
            public bool thin;
        }
        struct Spot {public Vector2 q;public Vector3 p;public Vector4 face;}
        static readonly Color32 Mortar=new(172,160,140,255), Slab=new(158,152,142,255), Rust=new(92,62,46,255), Timber=new(112,80,54,255);
        static readonly Color32[] Papers={new(205,198,180,255),new(168,182,186,255),new(198,178,150,255),new(178,186,162,255),new(204,190,186,255)};
        static Color32 Dusty(Color32 c,float by){var d=Color32.Lerp(c,new Color32(176,166,148,255),by);d.a=c.a;return d;}

        // coarse: 1 for full detail, more when a lot of rubble lies about already.
        public static List<Shard> Ruin(Part p,float coarse){
            var made=new List<Shard>();
            float u=metre;
            var mesh=p.GetComponent<MeshFilter>().sharedMesh;
            var v=mesh.vertices;var t=mesh.GetTriangles(0);
            var kinds=new List<Vector4>();mesh.GetUVs(0,kinds);
            if(t.Length<3||kinds.Count==0)return made;
            var home=(Vector3)kinds[0]-v[0];
            int kind=(int)(kinds[0].w+.5f);
            var dye=mesh.colors32[0];
            var bounds=mesh.bounds;
            var middle=bounds.center;
            void Add(Mason m,Quaternion turn,bool thin=false,float tall=0){
                if(m.Empty)return;
                var one=m.Finish("Shard");
                var points=one.vertices;var back=Quaternion.Inverse(turn);
                Vector3 lo=Vector3.positiveInfinity,hi=Vector3.negativeInfinity;
                foreach(var q in points){var w=back*q;lo=Vector3.Min(lo,w);hi=Vector3.Max(hi,w);}
                var centre=turn*((lo+hi)/2);
                for(int i=0;i<points.Length;i++)points[i]-=centre;
                one.vertices=points;one.RecalculateBounds();
                var size=Vector3.Max(hi-lo,Vector3.one*.03f);
                if(tall>0)size.y=Mathf.Min(size.y,tall);
                made.Add(new Shard{mesh=one,centre=centre,box=size,turn=turn,bulk=size.x*size.y*size.z,thin=thin});
            }

            // ---- outer walls ----
            var sides=new List<(Vector3 n,float d,List<Vector3> points)>();
            for(int i=0;i<t.Length;i+=3){
                Vector3 a=v[t[i]],b=v[t[i+1]],c=v[t[i+2]],n=Vector3.Cross(b-a,c-a);
                if(n.sqrMagnitude<1e-10f)continue;
                n.Normalize();
                if(Mathf.Abs(n.y)>.5f)continue;
                float d=Vector3.Dot(n,a);
                int at=sides.FindIndex(s=>Vector3.Dot(s.n,n)>.995f&&Mathf.Abs(s.d-d)<.03f);
                if(at<0){at=sides.Count;sides.Add((n,d,new List<Vector3>()));}
                sides[at].points.Add(a);sides[at].points.Add(b);sides[at].points.Add(c);
            }
            // Faces of windows and doors, to be shared out over the panels.
            var panes=new List<(Vector3 n,Vector3 a,Vector3 b,Vector3 c,Vector4 fa,Vector4 fb,Vector4 fc,Color32 dye,float w)>();
            var skin=p.transform.Find("Fittings");
            if(skin){
                var worn=skin.GetComponent<MeshFilter>().sharedMesh;
                var sv=worn.vertices;var st=worn.triangles;var sc=worn.colors32;
                var sk=new List<Vector4>();var sf=new List<Vector4>();worn.GetUVs(0,sk);worn.GetUVs(1,sf);
                if(sf.Count==sv.Length)for(int i=0;i<st.Length;i+=3){
                    if((int)(sk[st[i]].w+.5f)!=Pane)continue;
                    Vector3 a=sv[st[i]],b=sv[st[i+1]],c=sv[st[i+2]],n=Vector3.Cross(b-a,c-a).normalized;
                    panes.Add((n,a,b,c,sf[st[i]],sf[st[i+1]],sf[st[i+2]],sc[st[i]],sk[st[i]].w));
                }
            }
            // A roof is one slab: it breaks into plates of itself, with nothing that stood inside.
            bool roof=bounds.size.y<.6f*u;
            if(roof)sides.Clear();
            // One wall or floor of a house that carries itself: nothing but the piece itself.
            bool alone=p.structure&&p.structure.bones,slab=alone&&p.role is "floor" or "slab" or "stair",cast=alone&&p.Cast;
            // Squared stone is solid all the way through: it comes apart into blocks, not into sheets.
            bool stone=alone&&(kind==Kind("ashlar")||kind==Kind("mosaic"));
            int faceKind=kind;Color32 faceDye=dye;
            if(alone){
                roof=p.Flat;
                if(skin&&p.role!="roof"&&!stone){
                    var worn=skin.GetComponent<MeshFilter>().sharedMesh;var sk=new List<Vector4>();worn.GetUVs(0,sk);
                    // What comes first is the facing of the wall, unless the wall is bare and a window comes first.
                    int first=(int)(sk[0].w+.5f);
                    if(first!=Pane){faceKind=first;faceDye=worn.colors32[0];}
                }
                if(roof)sides.Clear();
                else{
                    var outside=p.face;
                    sides.Sort((a,b)=>Vector3.Dot(b.n,outside).CompareTo(Vector3.Dot(a.n,outside)));
                    int keep=1;
                    if(stone&&outside!=Vector3.zero)while(keep<sides.Count&&Vector3.Dot(sides[keep].n,outside)>.6f)keep++;
                    if(sides.Count>keep)sides.RemoveRange(keep,sides.Count-keep);
                }
            }
            float total=0;
            foreach(var s in sides)total+=Hull(s.points,Vector3.Cross(s.n,Vector3.up).normalized,s.n,out _);
            float cell=Mathf.Clamp(Mathf.Sqrt(total/(54/coarse)),(alone?1.35f:1.5f)*u,5*u), thick=(alone&&p.role=="inner"?.27f:.44f)*u;
            if(alone)thick=Mathf.Min(thick,Mathf.Min(bounds.size.x,bounds.size.z));
            if(stone&&total>0){
                float volume=0;var all=mesh.triangles;
                for(int i=0;i<all.Length;i+=3)volume+=Vector3.Dot(v[all[i]]-middle,Vector3.Cross(v[all[i+1]]-middle,v[all[i+2]]-middle))/6;
                volume=Mathf.Abs(volume);
                thick=Mathf.Clamp(volume/total,.3f*u,Mathf.Max(.3f*u,cell*.7f));
                // A column or a spire is no wall. It is cracked as the solid it is.
                if(p.role=="column"||total*thick<volume*.5f)return made;
            }
            foreach(var s in sides){
                // right, up and out of this wall
                var right=Vector3.Cross(Vector3.up,s.n).normalized;var up=Vector3.Cross(s.n,right);
                Hull(s.points,right,s.n,out var outline);
                if(outline.Count<3)continue;
                Vector2 lo=outline[0],hi=outline[0];
                foreach(var q in outline){lo=Vector2.Min(lo,q);hi=Vector2.Max(hi,q);}
                foreach(var block in Crazed(lo,hi,cell*1.15f,cell*.85f)){
                    var shape=Within(block,outline);
                    float area=Area(shape);
                    if(area<cell*cell*.1f||Sliver(shape)||Random.value<.1f)continue;
                    shape=Ragged(shape);
                    Vector3 At(Vector2 q,float deep)=>right*q.x+up*q.y+s.n*(s.d-deep);
                    Vector2 mid=default;foreach(var q in shape)mid+=q/shape.Count;
                    var m=new Mason{home=home};
                    var heart=At(mid,thick/2);
                    var face=Dusty(faceDye,.15f);
                    int rough=cast?25:Broken;
                    var edge=alone?dye:Random.value<.6f?new Color32(150,92,66,255):Mortar;
                    for(int i=0;i<shape.Count;i++){
                        int k=(i+1)%shape.Count;
                        // Broken edges are ragged: the back is smaller than the front here, larger there.
                        float r0=.97f+.07f*Mathf.Sin(i*5.1f+mid.x*9),r1=.97f+.07f*Mathf.Sin(k*5.1f+mid.x*9);
                        Vector3 a=At(shape[i],0),b=At(shape[k],0),c=At(mid+(shape[i]-mid)*r0,thick),d=At(mid+(shape[k]-mid)*r1,thick);
                        m.Tri(a,b,d,heart,edge,rough);m.Tri(a,d,c,heart,edge,rough);
                        // Bars that ran up through it.
                        if(cast&&Mathf.Abs(shape[k].y-shape[i].y)<Mathf.Abs(shape[k].x-shape[i].x)*.7f)for(float f=.25f;f<1;f+=.5f){
                            var root=Vector3.Lerp(Vector3.Lerp(a,b,f),Vector3.Lerp(c,d,f),Random.Range(.25f,.75f));var way=root-heart;way=up*Mathf.Sign(Vector3.Dot(way,up));
                            var bend=root+way*Random.Range(.15f,.45f)*u+Random.insideUnitSphere*.1f*u;
                            m.Bar(root-way*.05f*u,bend,.026f*u);m.Bar(bend,bend+(way*.3f+Random.insideUnitSphere*.6f)*.5f*u,.026f*u);
                        }
                        m.Tri(At(mid,0),a,b,heart,face,faceKind);
                        m.Tri(At(mid,thick),c,d,heart,cast||stone?Dusty(dye,.2f):Dusty(Papers[(int)(Mathf.Abs(mid.x*3+mid.y))%Papers.Length],.35f),1);
                    }
                    Vector2 low=shape[0],high=shape[0];
                    foreach(var q in shape){low=Vector2.Min(low,q);high=Vector2.Max(high,q);}
                    foreach(var w in panes){
                        float wx=Vector3.Dot(w.a,right),wy=Vector3.Dot(w.a,up),near=5*u;
                        if(wx<low.x-near||wx>high.x+near||wy<low.y-near||wy>high.y+near)continue;
                        if(Vector3.Dot(w.n,s.n)*Vector3.Dot(w.n,s.n)<.9f||Mathf.Abs(Vector3.Dot(w.a,s.n)-s.d)>.15f)continue;
                        Spot S(Vector3 q,Vector4 f)=>new(){q=new Vector2(Vector3.Dot(q,right),Vector3.Dot(q,up)),p=q,face=f};
                        var whole=new List<Spot>{S(w.a,w.fa),S(w.b,w.fb),S(w.c,w.fc)};
                        // The torn outline is a fan round its middle: keep what lies in each blade of it.
                        for(int b=0;b<shape.Count;b++){
                            var left=Within(whole,new List<Vector2>{mid,shape[b],shape[(b+1)%shape.Count]});
                            if(left.Count<3)continue;
                            int at=m.points.Count;
                            foreach(var q in left){
                                m.Vertex(q.p,s.n,Pane,w.dye,q.face);
                                var k=m.stock[^1];k.w=w.w;m.stock[^1]=k;
                            }
                            for(int i=2;i<left.Count;i++){m.order.Add(at);m.order.Add(at+i-1);m.order.Add(at+i);}
                        }
                    }
                    Add(m,Quaternion.LookRotation(s.n,up));
                }
            }

            // ---- floors ----
            float storey=3.4f*u,deepSlab=roof?bounds.size.y:.36f*u,plate=Mathf.Clamp(3.1f*u*Mathf.Sqrt(coarse),0,8*u);
            if(roof||!alone)for(float y=roof?bounds.max.y:bounds.min.y+.15f*u+deepSlab;y<(roof?bounds.max.y+.01f*u:bounds.max.y-.1f*u);y+=storey){
                var outline=Slice(v,mesh.triangles,roof?middle.y:y);
                if(outline.Count<3)continue;
                Vector2 lo=outline[0],hi=outline[0],mid=default;
                foreach(var q in outline){lo=Vector2.Min(lo,q);hi=Vector2.Max(hi,q);mid+=q/outline.Count;}
                for(int i=0;i<outline.Count;i++)outline[i]=mid+(outline[i]-mid)*(roof?1:.92f);
                plate=Mathf.Max(plate,Mathf.Sqrt(Area(outline)/42*coarse));
                bool tiled=!roof&&Random.value<.5f;
                var top=slab?Dusty(faceDye,.25f):roof?Dusty(dye,.1f):tiled?Dusty(new Color32(150,96,72,255),.4f):Slab;int topKind=slab?faceKind:roof?kind:tiled?22:25;
                foreach(var block in Crazed(lo,hi,plate,plate*.8f)){
                    var shape=Within(block,outline);
                    if(Area(shape)<plate*plate*.1f||Sliver(shape)||Random.value<.15f)continue;
                    shape=Ragged(shape);
                    Vector2 c=default;foreach(var q in shape)c+=q/shape.Count;
                    var m=new Mason{home=home};
                    var heart=new Vector3(c.x,y-deepSlab/2,c.y);
                    bool bars=Random.value<.6f;
                    for(int i=0;i<shape.Count;i++){
                        int k=(i+1)%shape.Count;
                        Vector3 a=new(shape[i].x,y,shape[i].y),b=new(shape[k].x,y,shape[k].y),down=Vector3.down*deepSlab;
                        m.Tri(a,b,b+down,heart,Slab,25);m.Tri(a,b+down,a+down,heart,Slab,25);
                        m.Tri(new Vector3(c.x,y,c.y),a,b,heart,top,topKind);
                        m.Tri(new Vector3(c.x,y,c.y)+down,a+down,b+down,heart,Dusty(new Color32(200,196,186,255),.2f),25);
                        if(!bars||(b-a).magnitude<1.2f*u)continue;
                        // Steel left standing out of the broken edge.
                        var way=Vector3.Cross(Vector3.up,b-a).normalized;if(Vector3.Dot(way,a-heart)<0)way=-way;
                        int n=Mathf.Min(4,(int)((b-a).magnitude/(.55f*u)));
                        for(int j=1;j<=n;j++){
                            if(Random.value<.35f)continue;
                            var root=Vector3.Lerp(a,b,j/(n+1f))+down*.5f;
                            var bend=root+way*(.35f+.4f*Random.value)*u+Random.insideUnitSphere*.12f*u;
                            m.Bar(root,bend,.024f*u);
                            m.Bar(bend,bend+(way*.3f+Random.insideUnitSphere*.5f)*.6f*u,.024f*u);
                        }
                    }
                    // Broken bricks and plaster that came down with it, so no slab lies there swept clean.
                    int litter=Mathf.RoundToInt(Mathf.Clamp(Area(shape)/(u*u)*.6f,3,9));
                    for(int i=0;i<litter;i++){
                        int k=Random.Range(0,shape.Count);
                        var q=Vector2.Lerp(c,Vector2.Lerp(shape[k],shape[(k+1)%shape.Count],Random.value),Mathf.Sqrt(Random.value)*.92f);
                        float big=Mathf.Lerp(.16f,.75f,Random.value*Random.value)*u,tall=big*Random.Range(.3f,.6f);
                        var dyeing=Random.value<.45f?new Color32(150,92,66,255):Random.value<.5f?Mortar:Dusty(dye,.3f);
                        m.Prism(Matrix4x4.TRS(new Vector3(q.x,y+tall*.35f,q.y),Quaternion.Euler(Random.Range(-16,16),Random.value*360,Random.Range(-16,16)),Vector3.one),
                            new[]{new Vector2(-big*.5f,-big*.35f),new Vector2(big*.3f,-big*.45f),new Vector2(big*.5f,big*.2f),new Vector2(-big*.2f,big*.4f)},tall,new[]{.75f,.7f},null,dyeing,Broken);
                    }
                    Add(m,Quaternion.identity,false,deepSlab*1.7f);
                }
            }

            // ---- what stood inside ----
            var room=Slice(v,mesh.triangles,middle.y);
            float span=Mathf.Min(bounds.size.x,bounds.size.z);
            int inside=alone||bounds.size.y<1.6f*u||room.Count<3?0:Mathf.Clamp(Mathf.RoundToInt(Area(room)/(u*u)/45/coarse),0,12);
            Vector2 heartOf=default;foreach(var q in room)heartOf+=q/room.Count;
            for(int i=0;i<inside*2;i++){
                int edge=Random.Range(0,room.Count);
                var spot=Vector2.Lerp(heartOf,Vector2.Lerp(room[edge],room[(edge+1)%room.Count],Random.value),Mathf.Sqrt(Random.value)*.72f);
                var q=new Vector3(spot.x,middle.y+Random.Range(-.22f,.25f)*bounds.size.y,spot.y);
                var turn=Quaternion.Euler(0,Random.value<.5f?0:90,0);
                var m=new Mason{home=home};
                if(i<inside){
                    Vector3 size=new(Mathf.Min(Random.Range(2.6f,4.6f)*u,span*.6f),.24f*u,.2f*u);
                    m.Prism(Matrix4x4.TRS(q,turn,Vector3.one),Plan("box",size,0,null),size.y,null,null,Dusty(Timber,.25f*Random.value),3);
                }else{
                    // A piece of inner wall with a torn outline.
                    float w=Mathf.Min(Random.Range(1.2f,2.4f)*u,span*.5f),h=Mathf.Min(Random.Range(1.1f,2)*u,bounds.size.y*.6f);
                    var to=Matrix4x4.TRS(q,turn*Quaternion.Euler(90,0,0),Vector3.one);
                    var plan=new[]{new Vector2(-w/2,-h/2),new Vector2(w*.45f,-h*.55f),new Vector2(w/2,h*.2f*Random.value),new Vector2(w*.1f,h/2),new Vector2(-w*.55f,h*.3f)};
                    m.Prism(to,plan,.1f*u,null,null,Dusty(Papers[i%Papers.Length],.35f),1);
                }
                Add(m,turn);
            }

            // The joists that carried it, snapped.
            if(slab&&p.role=="floor")for(int i=0;i<(coarse>1.6f?1:3);i++){
                float w=bounds.size.x,l=bounds.size.z;bool across=Random.value<.5f;
                float size=Mathf.Min(across?w:l,5*u)*Random.Range(.35f,.8f);
                var q=new Vector3(middle.x+(across?0:Random.Range(-.35f,.35f)*w),bounds.min.y-.08f*u,middle.z+(across?Random.Range(-.35f,.35f)*l:0));
                var turn=Quaternion.Euler(0,across?0:90,0);var m=new Mason{home=home};
                var beam=new Vector3(size,.2f*u,.16f*u);
                m.Prism(Matrix4x4.TRS(q,turn,Vector3.one),Plan("box",beam,0,null),beam.y,null,null,Dusty(Timber,.25f*Random.value),3);
                Add(m,turn);
            }
            // ---- railings, bent ----
            var rail=p.transform.Find("Railings");
            if(rail){
                var worn=rail.GetComponent<MeshFilter>().sharedMesh;
                var sv=worn.vertices;var st=worn.triangles;var sc=worn.colors32;
                var sn=worn.normals;var sf=new List<Vector4>();worn.GetUVs(1,sf);
                int kept=0,most=Mathf.CeilToInt(12/coarse);
                float share=Mathf.Clamp01(most*6f/Mathf.Max(1,st.Length));
                for(int i=0;i+5<st.Length&&kept<most;i+=6){
                    if(Random.value>share*1.4f)continue;
                    kept++;
                    var f=sf[st[i]];float w=Mathf.Min(f.z,3.4f)*u,h=f.w*u,curl=Random.Range(-1.5f,1.5f),sag=Random.Range(-.2f,.2f);
                    var n=sn[st[i]];n.y=0;n=n.sqrMagnitude>.01f?n.normalized:Vector3.forward;
                    var right=Vector3.Cross(n,Vector3.up);
                    var at=(sv[st[i]]+sv[st[i+1]]+sv[st[i+2]])/3;
                    var m=new Mason{home=home};
                    const int steps=7;
                    Vector3 foot=at-right*w/2;
                    for(int j=0;j<=steps;j++){
                        float k=j/(float)steps,angle=curl*(k-.5f);
                        var along=right*Mathf.Cos(angle)+n*Mathf.Sin(angle);
                        var look=n*Mathf.Cos(angle)-right*Mathf.Sin(angle);
                        var top=Vector3.up*h+n*(Mathf.Sin(k*5)*sag*h);
                        float x=(k-.5f)*w/u;
                        m.Vertex(foot,look,Lace,sc[st[i]],new Vector4(x,0,w/u,h/u));
                        m.Vertex(foot+top,look,Lace,sc[st[i]],new Vector4(x,h/u,w/u,h/u));
                        foot+=along*w/steps;
                        if(j==steps)break;
                        int q=j*2;
                        m.order.Add(q);m.order.Add(q+1);m.order.Add(q+2);m.order.Add(q+2);m.order.Add(q+1);m.order.Add(q+3);
                    }
                    Add(m,Quaternion.LookRotation(n,Vector3.up),true);
                }
            }
            return made;
        }

        static readonly Vector2[] triangle={new(-.5f,-.29f),new(.5f,-.29f),new(0,.58f)};
        void Bar(Vector3 a,Vector3 b,float r)=>Prism(Matrix4x4.TRS((a+b)/2,Quaternion.FromToRotation(Vector3.up,b-a),Vector3.one),Sized(triangle,r*2.2f,r*2.2f),(b-a).magnitude,null,null,Rust,11);
        // ---- flat shapes ----
        static bool Sliver(List<Vector2> p){
            float around=0;for(int i=0;i<p.Count;i++)around+=(p[i]-p[(i+1)%p.Count]).magnitude;
            return Area(p)<around*around*.034f;
        }
        // Nothing breaks along a ruler: every edge gets a few bites taken out of it.
        static List<Vector2> Ragged(List<Vector2> p){
            Vector2 mid=default;foreach(var q in p)mid+=q/p.Count;
            var torn=new List<Vector2>();
            for(int i=0;i<p.Count;i++){
                Vector2 a=p[i],b=p[(i+1)%p.Count];torn.Add(a);
                int n=(b-a).magnitude>1.6f*metre?3:1;
                for(int k=1;k<=n;k++){
                    var q=Vector2.Lerp(a,b,(k+Random.Range(-.3f,.3f))/(n+1));
                    torn.Add(Vector2.Lerp(q,mid,Random.value*Random.value*.13f));
                }
            }
            return torn;
        }
        static float Area(List<Vector2> p){
            float sum=0;
            for(int i=0;i<p.Count;i++){var a=p[i];var b=p[(i+1)%p.Count];sum+=a.x*b.y-b.x*a.y;}
            return Mathf.Abs(sum)/2;
        }
        // The outline of points of one wall, counter-clockwise, and its area.
        static float Hull(List<Vector3> points,Vector3 right,Vector3 n,out List<Vector2> outline){
            var up=Vector3.Cross(n,right);
            var flat=new List<Vector2>();
            foreach(var p in points)flat.Add(new Vector2(Vector3.Dot(p,right),Vector3.Dot(p,up)));
            outline=Wrap(flat);
            return Area(outline);
        }
        static List<Vector2> Wrap(List<Vector2> p){
            p.Sort((a,b)=>a.x!=b.x?a.x.CompareTo(b.x):a.y.CompareTo(b.y));
            var h=new List<Vector2>();
            for(int pass=0;pass<2;pass++){
                int start=h.Count;
                for(int i=0;i<p.Count;i++){
                    var q=p[pass==0?i:p.Count-1-i];
                    while(h.Count>=start+2){
                        Vector2 a=h[^2],b=h[^1];
                        if((b.x-a.x)*(q.y-a.y)-(b.y-a.y)*(q.x-a.x)>1e-6f)break;
                        h.RemoveAt(h.Count-1);
                    }
                    h.Add(q);
                }
                h.RemoveAt(h.Count-1);
            }
            return h;
        }
        static List<Vector2> Slice(Vector3[] v,int[] t,float y){
            var cut=new List<Vector2>();
            for(int i=0;i<t.Length;i++){
                Vector3 a=v[t[i]],b=v[t[i%3==2?i-2:i+1]];
                if((a.y<y)==(b.y<y))continue;
                var q=Vector3.Lerp(a,b,(y-a.y)/(b.y-a.y));cut.Add(new Vector2(q.x,q.z));
            }
            return cut.Count<3?cut:Wrap(cut);
        }
        // Uneven blocks that fill a rectangle, in courses that do not line up.
        static IEnumerable<List<Vector2>> Crazed(Vector2 lo,Vector2 hi,float w,float h){
            int nx=Mathf.Max(1,Mathf.RoundToInt((hi.x-lo.x)/w)),ny=Mathf.Max(1,Mathf.RoundToInt((hi.y-lo.y)/h));
            var step=new Vector2((hi.x-lo.x)/nx,(hi.y-lo.y)/ny);
            var at=new Vector2[nx+2,ny+1];
            for(int j=0;j<=ny;j++)for(int i=0;i<=nx+1;i++){
                var jog=new Vector2(Random.Range(-.3f,.3f),j==0||j==ny?0:Random.Range(-.3f,.3f));
                at[i,j]=lo+Vector2.Scale(step,new Vector2(i-.5f+jog.x,j+jog.y));
            }
            for(int j=0;j<ny;j++)for(int i=0;i<=nx;i++){
                // Some blocks are split once more along a diagonal.
                Vector2 a=at[i,j],b=at[i+1,j],c=at[i+1,j+1],d=at[i,j+1];
                if(Random.value<.28f){yield return new(){a,b,c};yield return new(){a,c,d};}
                else yield return new(){a,b,c,d};
            }
        }
        static List<Vector2> Within(List<Vector2> shape,List<Vector2> window){
            var spots=new List<Spot>();foreach(var q in shape)spots.Add(new Spot{q=q});
            spots=Within(spots,window);
            var left=new List<Vector2>();foreach(var s in spots)left.Add(s.q);
            return left;
        }
        // The part of a shape inside a convex window.
        static List<Spot> Within(List<Spot> shape,List<Vector2> window){
            float turn=0;
            for(int i=0;i<window.Count;i++){var a=window[i];var b=window[(i+1)%window.Count];turn+=a.x*b.y-b.x*a.y;}
            for(int i=0;i<window.Count&&shape.Count>0;i++){
                Vector2 a=window[i],b=window[(i+1)%window.Count];
                float Side(Vector2 q)=>((b.x-a.x)*(q.y-a.y)-(b.y-a.y)*(q.x-a.x))*(turn<0?-1:1);
                var next=new List<Spot>();
                for(int k=0;k<shape.Count;k++){
                    Spot s=shape[k],e=shape[(k+1)%shape.Count];
                    float ds=Side(s.q),de=Side(e.q);
                    if(ds>=0)next.Add(s);
                    if(ds>=0!=de>=0){float f=ds/(ds-de);next.Add(new Spot{q=Vector2.Lerp(s.q,e.q,f),p=Vector3.Lerp(s.p,e.p,f),face=Vector4.Lerp(s.face,e.face,f)});}
                }
                shape=next;
            }
            return shape;
        }

        // ---- crumbs: a handful of small bits whose whole flight is worked out beforehand ----
        readonly List<Vector4> start=new(), flight=new(), tumble=new();
        static Material photoCrumbs;
        static Material PhotoCrumbs{get{
            if(!photoCrumbs){photoCrumbs=Developed(2);photoCrumbs.name="Photo city crumbs";photoCrumbs.EnableKeyword("_FLYING");photoCrumbs.SetFloat("_Core",0);}
            return photoCrumbs;
        }}
        // from: where it starts, then when. go: its speed, then how long it flies.
        public void Crumb(Vector3 from,float born,Vector3 go,float land,float size,Color32 dye,int kind){
            int at=points.Count;
            home=new Vector3(Random.value,Random.value,Random.value)*7;
            Vector3 s=new(size*Random.Range(.6f,1.5f),size*Random.Range(.35f,.8f),size*Random.Range(.6f,1.2f));
            Prism(Matrix4x4.Rotate(Quaternion.Euler(Random.Range(-14,14),Random.value*360,Random.Range(-14,14))),
                new[]{new Vector2(-s.x,-s.z*Random.value)/2,new Vector2(s.x*Random.value,-s.z)/2,new Vector2(s.x,s.z*Random.value)/2,new Vector2(-s.x*Random.value,s.z)/2},
                s.y,new[]{Random.Range(.5f,1),Random.Range(.5f,1)},null,dye,kind);
            Vector4 a=from,b=go,c=Random.onUnitSphere*Random.Range(4f,13f);
            a.w=born;b.w=land;c.w=Random.Range(.02f,.14f)*metre*4;
            for(int i=at;i<points.Count;i++){start.Add(a);flight.Add(b);tumble.Add(c);}
        }
        public GameObject Scatter(Transform owner,Bounds reach){
            var mesh=Finish("Crumbs");
            mesh.SetUVs(2,start);mesh.SetUVs(3,flight);mesh.SetUVs(4,tumble);
            mesh.bounds=reach;
            var g=new GameObject("Crumbs"){layer=2};
            g.transform.SetParent(owner,false);
            g.AddComponent<MeshFilter>().sharedMesh=mesh;
            g.AddComponent<MeshRenderer>().sharedMaterial=PhotoCrumbs;
            return g;
        }
        public static Material Thin=>PhotoThin;
    }
}
