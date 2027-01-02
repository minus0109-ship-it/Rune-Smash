using System.Collections.Generic;
using UnityEngine;

namespace RuneSmash.Game {
    // The ground gives way. A round of street breaks into slabs that drop one after another, the middle
    // first, and whatever stood on them loses its footing: a house with half its foot gone tips in whole
    // and comes apart on the way, one with less loses only the walls that hung over the edge.
    public sealed class Sinkholes : MonoBehaviour {
        internal sealed class Slab {
            public Vector2 seed;
            public List<Vector2> cell;
            public Transform t;public Rigidbody body;
            public float wait,deep,down,level=float.MinValue;   // level: of the ground at its middle
            public Quaternion lean;
        }
        internal sealed class Pit {
            public Vector2 at,low;                // low: the side that drops deepest
            public float half,top,deep,born;      // half: of the square of ground that was made over for it
            public List<Vector2> rim;
            public readonly List<Slab> slabs=new();
            public Slab Under(Vector2 p){
                if(!Within(rim,p))return null;
                Slab best=null;float near=float.MaxValue;
                foreach(var s in slabs){float d=(s.seed-p).sqrMagnitude;if(d<near){near=d;best=s;}}
                return best;
            }
        }
        sealed class House {public Structure s;public int foot,gone;public bool over;}
        sealed class Tipping {public Structure s;public float until,push;public Vector3 way;}
        GameRoot root;
        readonly List<Pit> pits=new();
        readonly List<House> houses=new();
        readonly List<Tipping> racked=new();
        static Sinkholes one;
        Pit open;
        float nextLook,nextDust,nextRack;
        public int opened,undermined;             // holes so far, and footings that went
        public float Radius {get; private set;}
        public bool Active=>open!=null;
        public int Count=>pits.Count;
        static readonly int sinksId=Shader.PropertyToID("_Sinks"),sinkCountId=Shader.PropertyToID("_SinkCount");
        readonly Vector4[] shown=new Vector4[Tuning.SinkMost];
        void Awake(){root=GetComponent<GameRoot>();one=this;Shader.SetGlobalFloat(sinkCountId,0);}
        void OnDestroy(){Clear();if(one==this)one=null;}
        // The world it was cut into goes with the round.
        public void Clear(){
            pits.Clear();houses.Clear();racked.Clear();open=null;
            Shader.SetGlobalFloat(sinkCountId,0);
        }
        // How low the ground lies here once everything has dropped. Level ground is 0.
        public static float Floor(Vector3 at){
            if(one)foreach(var p in one.pits)if(p.Under(new Vector2(at.x,at.z)) is {} s)return p.top-s.deep;
            return 0;
        }
        static bool Ground(Vector3 at,out float y){
            y=0;bool found=false;
            foreach(var hit in Physics.RaycastAll(new Vector3(at.x,90,at.z),Vector3.down,100,1,QueryTriggerInteraction.Ignore)){
                if(hit.rigidbody||found&&hit.point.y<=y||hit.collider.GetComponent<Part>()||hit.collider.GetComponent<Shard>()||hit.collider.GetComponentInParent<Meteor>())continue;
                y=hit.point.y;found=true;
            }
            return found;
        }
        // Whether a hole can open here, and how wide. why: what to tell the player otherwise.
        public bool Fits(Vector3 at,Structure aim,out float radius,out float top,out string why){
            radius=root.real?Tuning.SinkReach*Mason.metre*(root.Tower?root.meteors.Unit:1):Tuning.SinkReachToy;top=0;why=null;
            // A large house on a painted board needs a hole to match.
            if(!root.real&&aim){var plot=aim.Plot();radius=Mathf.Clamp(Mathf.Max(plot.width,plot.height)*.64f,radius,radius*1.5f);}
            if(pits.Count>=Tuning.SinkMost){why="더 꺼질 땅이 없습니다";return false;}
            if(!root.real){
                if(!Ground(at,out top)||Mathf.Abs(top)>.4f){why="평평한 땅이나 그 위의 건물에 쓰세요";return false;}
                // By the water or a hill it stays on level ground.
                float most=radius;
                for(;radius>most*.55f;radius*=.9f){
                    bool level=true;
                    for(int i=0;i<16&&level;i++){float a=i*Mathf.PI/8;level=Ground(at+new Vector3(Mathf.Cos(a),0,Mathf.Sin(a))*radius*1.03f,out float y)&&Mathf.Abs(y-top)<.35f;}
                    if(level)break;
                }
                if(radius<=most*.55f){why="평평한 땅이 좁아 꺼지지 않습니다";return false;}
            }
            // What towers over the board and cannot go down with it is not left hanging over a hole.
            float full=radius;
            foreach(var lot in root.World.GetComponentsInChildren<Lot>())for(int i=0;i<lot.box.Length;i++){
                var b=lot.box[i];float size=Mathf.Max(b.size.x,b.size.z);
                if(b.max.y<3||size<4||size<radius*1.7f&&(lot.spot[i]-new Vector2(at.x,at.z)).magnitude<radius*.9f)continue;
                float dx=Mathf.Max(0,Mathf.Abs(b.center.x-at.x)-b.extents.x),dz=Mathf.Max(0,Mathf.Abs(b.center.z-at.z)-b.extents.z);
                radius=Mathf.Min(radius,new Vector2(dx,dz).magnitude);
            }
            if(radius<full*.55f){
                if(!aim){why="배경 건물이나 언덕 아래는 꺼지지 않습니다";return false;}
                radius=full*.55f;
            }
            foreach(var p in pits)if(Mathf.Max(Mathf.Abs(at.x-p.at.x),Mathf.Abs(at.z-p.at.y))<p.half+radius*1.02f){why="이미 꺼진 땅과 너무 가깝습니다";return false;}
            return true;
        }
        public void Call(Vector3 at,float radius,float top,Transform world,float yaw){
            Radius=radius;
            float deep=root.real?Tuning.SinkDeep*Mason.metre*(root.Tower?1.5f:1):Tuning.SinkDeepToy;
            var pit=new Pit{at=new Vector2(at.x,at.z),top=top,deep=deep,half=radius*1.02f,born=Time.time};
            // It tips towards whoever called it, more or less, so that it is seen to go.
            float side=(yaw+180+Random.Range(-65f,65f))*Mathf.Deg2Rad;pit.low=new Vector2(Mathf.Sin(side),Mathf.Cos(side));
            // An uneven rim, without hollows so that it can be cut edge by edge.
            var rim=new List<Vector2>();
            for(int i=0;i<19;i++){float a=(i+Random.Range(-.3f,.3f))*Mathf.PI*2/19,r=radius*Random.Range(.93f,1);rim.Add(pit.at+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r);}
            pit.rim=Structure.Hull(rim);
            int n=Mathf.RoundToInt(Tuning.SinkSlabs*(root.Tower?1.3f:1));
            for(int i=0;i<n;i++){
                float a=i*2.39996f+Random.Range(-.25f,.25f),r=radius*.97f*Mathf.Sqrt((i+.5f)/n)*Random.Range(.94f,1.04f);
                pit.slabs.Add(new Slab{seed=pit.at+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r});
            }
            foreach(var s in pit.slabs){
                s.cell=new List<Vector2>(pit.rim);
                foreach(var o in pit.slabs)if(o!=s){var way=o.seed-s.seed;s.cell=Side(s.cell,(s.seed+o.seed)/2,way,false);}
            }
            pit.slabs.RemoveAll(s=>s.cell.Count<3);
            foreach(var s in pit.slabs){
                var off=s.seed-pit.at;float k=Mathf.Clamp01(off.magnitude/radius);
                s.deep=Mathf.Min(deep*1.15f,deep*(.36f+.64f*(1-k*k))*Random.Range(.9f,1.1f)*(1+Tuning.SinkLean*Vector2.Dot(off/radius,pit.low)));
                s.wait=Tuning.SinkWarn+Mathf.Max(0,k-.35f*Vector2.Dot(off/radius,pit.low))*Tuning.SinkSpread+Random.value*.16f;
                // Leaning down towards the middle, those at the edge the most.
                var axis=new Vector3(-off.y,0,off.x).normalized;
                s.lean=Quaternion.AngleAxis(Random.Range(7f,17f)*k,axis.sqrMagnitude>.1f?axis:Vector3.right)*Quaternion.Euler(Random.Range(-4f,4f),0,Random.Range(-4f,4f));
            }
            Mason.Open(pit,pits,world,root.real||!root.wide,root.Lawn);
            pits.Add(pit);open=pit;opened++;
            for(int i=0;i<pits.Count;i++)shown[i]=new Vector4(pits[i].at.x,pits[i].at.y,pits[i].half/1.02f,i==pits.Count-1?0:pits[i].deep);
            Shader.SetGlobalVectorArray(sinksId,shown);Shader.SetGlobalFloat(sinkCountId,pits.Count);
            Loosen(pit,world);
            houses.Clear();
            var reach=new Rect(pit.at-Vector2.one*radius,Vector2.one*radius*2);
            foreach(var s in root.structures)if(s&&s.Plot().Overlaps(reach)){houses.Add(new House{s=s});s.Prepare();}
            houses.Sort((a,b)=>(a.s.Plot().center-pit.at).sqrMagnitude.CompareTo((b.s.Plot().center-pit.at).sqrMagnitude));
            nextLook=nextDust=0;
            Sound.Quake();
        }
        // What lay still on this ground is free to fall with it.
        static readonly Collider[] near=new Collider[4096];
        static void Loosen(Pit pit,Transform world){
            int n=Physics.OverlapBoxNonAlloc(new Vector3(pit.at.x,pit.top+2,pit.at.y),new Vector3(pit.half,3,pit.half),near,Quaternion.identity,1,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++){
                var c=near[i];
                var lain=c.GetComponentInParent<Shard>();if(lain)lain.Stir();
                if(c.attachedRigidbody){if(!c.attachedRigidbody.isKinematic)c.attachedRigidbody.WakeUp();continue;}
                if(lain){var b=lain.gameObject.AddComponent<Rigidbody>();b.mass=.3f;b.sleepThreshold=.04f;}
                else if(c.GetComponentInParent<Meteor>() is {} rock&&rock.state==Meteor.State.Lying&&!rock.GetComponent<Rigidbody>()&&pit.Under(new Vector2(rock.transform.position.x,rock.transform.position.z))!=null){var b=rock.gameObject.AddComponent<Rigidbody>();b.mass=40;b.maxDepenetrationVelocity=.3f;}
            }
            for(int i=world.childCount-1;i>=0;i--)if(world.GetChild(i) is var t&&t.name=="Furrow"&&pit.Under(new Vector2(t.GetComponent<Renderer>().bounds.center.x,t.GetComponent<Renderer>().bounds.center.z)) is {} s)t.SetParent(s.t,true);
        }
        void FixedUpdate(){
            Rack();
            if(open==null)return;
            float age=Time.time-open.born,fall=root.real?Tuning.SinkFall*Mason.metre:Tuning.SinkFallToy;bool all=true;float most=0;
            foreach(var s in open.slabs){
                float t=age-s.wait;
                if(t<=0){
                    all=false;
                    // It trembles before it goes.
                    if(age>.15f)s.body.MovePosition(new Vector3(s.seed.x,open.top-Random.value*.03f*open.deep*Mathf.Clamp01(age/Tuning.SinkWarn)*.3f,s.seed.y));
                    continue;
                }
                if(s.down<s.deep)all=false;
                s.down=Mathf.Min(s.deep,.5f*fall*t*t);most=Mathf.Max(most,s.down/open.deep);
                s.body.MovePosition(new Vector3(s.seed.x,open.top-s.down,s.seed.y));
                s.body.MoveRotation(Quaternion.Slerp(Quaternion.identity,s.lean,s.down/s.deep));
            }
            shown[pits.Count-1].w=open.deep*Mathf.Clamp01(most);Shader.SetGlobalVectorArray(sinksId,shown);
            if(age>=Tuning.SinkWarn*.9f&&Time.time>=nextLook){nextLook=Time.time+.06f;Undermine(age);}
            if(!all)return;
            Undermine(99);
            foreach(var s in open.slabs)Destroy(s.body);   // ground again
            open=null;
        }
        // Footings over slabs that have dropped carry nothing any more.
        void Undermine(float age){
            float least=.02f*open.deep;
            foreach(var h in houses){
                var s=h.s;
                if(!s||h.over)continue;
                List<Part> lost=null;int foot=0;
                foreach(var p in s.parts){
                    if(!p||!p.anchored||p.chunk||!p.gameObject.activeSelf)continue;
                    foot++;
                    var b=p.GetComponent<Renderer>().bounds;int over=0;
                    if(b.min.y>open.top+1)continue;
                    for(int i=0;i<5;i++){
                        var at=new Vector2(b.center.x+(i==0?0:b.extents.x*.7f*(i%2*2-1)),b.center.z+(i==0?0:b.extents.z*.7f*((i-1)/2*2-1)));
                        if(open.Under(at) is {} slab&&slab.down>least)over++;
                    }
                    if(over>=3)(lost??=new List<Part>()).Add(p);
                }
                if(lost==null)continue;
                // One that hangs in chains is let go, and takes the others with it.
                if(s.Held){var to=new Vector3(open.at.x,0,open.at.y)-s.transform.position;root.locks.Trigger(s,lost[0].Centre,3,to);if(s.Held)continue;}
                if(s.Closed){if(!s.Warm(0)&&age<Tuning.SinkWarn+1.1f)continue;s.Open();if(s.bones){nextLook=0;continue;}}
                if(h.foot==0)h.foot=foot;
                s.Hit();
                h.gone+=lost.Count;undermined+=lost.Count;
                // Too little left to stand on: the whole house goes over.
                if(h.gone>=h.foot*Tuning.SinkTip){
                    h.over=true;
                    var way=new Vector3(open.low.x,0,open.low.y);
                    // Painted houses are solid blocks: the foot gives on the low side, and the rest leans after it.
                    // One built of many blocks falls apart: some break, the rest come loose from one another.
                    if(!s.bones){
                        s.Undercut(way,.7f);
                        if(foot>2)foreach(var p in s.parts){
                            if(!p||p.chunk||!p.gameObject.activeSelf)continue;
                            var off=p.Centre-new Vector3(open.at.x,0,open.at.y);
                            off.y=0;
                            if(Random.value<(Vector3.Dot(off,way)>0?.85f:.5f))s.Defer(p,p.Centre,way*1.5f-off.normalized*4.5f,1.8f);
                            foreach(var b in p.bonds)if(b.a==p&&Random.value<.6f)s.Break(b);
                        }
                    }
                    lost=s.parts.FindAll(p=>p&&p.anchored&&!p.chunk);
                    racked.Add(new Tipping{s=s,until=Time.time+9,push=Time.time+(s.bones?.5f:1.3f),way=way});
                }
                s.Undermine(lost);
            }
        }
        // A house is no box. Once it leans its walls and floors work loose from one another, more the further it goes.
        void Rack(){
            foreach(var r in racked)if(r.s&&!r.s.Held&&Time.time<r.push)foreach(var c in r.s.chunks)
                if(c&&c.body&&!c.body.isKinematic&&c.parts.Count>1)c.body.angularVelocity+=Vector3.Cross(Vector3.up,r.way)*(r.s.bones?.35f:1.1f)*Time.fixedDeltaTime;
            if(racked.Count==0||Time.time<nextRack)return;
            nextRack=Time.time+.1f;
            for(int i=racked.Count-1;i>=0;i--){
                var s=racked[i].s;
                if(!s||Time.time>racked[i].until){racked.RemoveAt(i);continue;}
                if(s.Held)continue;
                foreach(var c in s.chunks){
                    if(!c||c.parts.Count<4)continue;
                    float lean=Vector3.Angle(c.transform.up,Vector3.up);
                    if(lean<Tuning.SinkRack)continue;
                    float share=Mathf.Clamp((lean-Tuning.SinkRack)*.0022f,.002f,.07f);
                    foreach(var p in c.parts)foreach(var b in p.bonds)if(b.a==p&&!b.broken&&Random.value<share)s.Break(b);
                    if(Random.value<.5f)Sound.Crack();
                }
            }
        }
        void Update(){
            if(open==null)return;
            foreach(var h in houses)if(h.s&&h.s.Closed&&!h.s.Warm(7))break;
            float age=Time.time-open.born,k=Mathf.Clamp01(age/Tuning.SinkWarn);
            root.meteors.Quake(age<Tuning.SinkWarn?.12f+.2f*k:.5f);
            if(Time.time<nextDust)return;
            nextDust=Time.time+.1f;
            var at=new Vector3(open.at.x,open.top,open.at.y);
            if(age<Tuning.SinkWarn)Dust.Well(at,Radius,open.slabs[0].down,3,false);
            else Dust.Well(at,Radius,open.slabs[0].down,11,true);
        }

        // ---- outlines ----
        internal static bool Within(List<Vector2> shape,Vector2 p){
            for(int i=0;i<shape.Count;i++){
                Vector2 a=shape[i],b=shape[(i+1)%shape.Count];
                if((b.x-a.x)*(p.y-a.y)-(b.y-a.y)*(p.x-a.x)<0)return false;
            }
            return true;
        }
        // The part of an outline on one side of a line through a point.
        internal static List<Vector2> Side(List<Vector2> shape,Vector2 on,Vector2 way,bool ahead){
            var left=new List<Vector2>();
            for(int i=0;i<shape.Count;i++){
                Vector2 p=shape[i],q=shape[(i+1)%shape.Count];
                float d=Vector2.Dot(p-on,way),e=Vector2.Dot(q-on,way);
                if(!ahead){d=-d;e=-e;}
                if(d>=0)left.Add(p);
                if(d>=0!=e>=0)left.Add(Vector2.Lerp(p,q,d/(d-e)));
            }
            return left;
        }
    }

    // Which triangles of a joined mesh belong to which thing in it.
    public sealed class Lot : MonoBehaviour {
        internal int[] triangle;   // where the triangles of each begin, and where the last ends
        internal Bounds[] box;
        internal Vector2[] spot;          // where each of them stands
        internal bool own;                // its mesh was made when the ground was cut
    }

    public sealed partial class Mason {
        struct Corner {
            public Vector3 p,n;public Vector4 s,f;public Color c;
            public static Corner Mix(in Corner a,in Corner b,float k)=>new(){p=Vector3.Lerp(a.p,b.p,k),n=Vector3.Lerp(a.n,b.n,k),s=Vector4.Lerp(a.s,b.s,k),f=Vector4.Lerp(a.f,b.f,k),c=Color.Lerp(a.c,b.c,k)};
        }
        static List<Corner> Side(List<Corner> shape,Vector2 on,Vector2 way,bool ahead){
            var left=new List<Corner>(shape.Count+1);
            for(int i=0;i<shape.Count;i++){
                Corner p=shape[i],q=shape[(i+1)%shape.Count];
                float d=(p.p.x-on.x)*way.x+(p.p.z-on.y)*way.y,e=(q.p.x-on.x)*way.x+(q.p.z-on.y)*way.y;
                if(!ahead){d=-d;e=-e;}
                if(d>=0)left.Add(p);
                if(d>=0!=e>=0)left.Add(Corner.Mix(p,q,d/(d-e)));
            }
            return left;
        }
        void Put(List<Corner> shape,Vector3 from=default){
            if(shape.Count<3)return;
            int at=points.Count;
            foreach(var c in shape){points.Add(c.p-from);normals.Add(c.n);stock.Add(c.s);faces.Add(c.f);dyes.Add(c.c);}
            for(int i=2;i<shape.Count;i++){order.Add(at);order.Add(at+i-1);order.Add(at+i);}
        }
        static GameObject Show(string name,Mesh mesh,Material look,Transform under,Vector3 at=default){
            var g=new GameObject(name){layer=2};
            g.transform.SetParent(under,false);g.transform.localPosition=at;
            g.AddComponent<MeshFilter>().sharedMesh=mesh;g.AddComponent<MeshRenderer>().sharedMaterial=look;
            return g;
        }
        static void Block(Transform under,List<Vector2> plan,float top,float foot,Vector2 about,string name="Ground"){
            if(plan.Count<3)return;
            var m=new Mason();
            var own=plan.ConvertAll(p=>p-about).ToArray();
            m.Prism(Matrix4x4.Translate(Vector3.up*(top+foot)/2),own,top-foot,null,null,default,0);
            if(m.Empty)return;
            var g=under.gameObject;
            if(name!=null){g=new GameObject(name);g.transform.SetParent(under,false);g.transform.localPosition=new Vector3(about.x,0,about.y);}
            var hull=g.AddComponent<MeshCollider>();hull.convex=true;hull.sharedMesh=m.Finish("Block");
        }
        // Street, then its bed, then soil, down the side of a cut.
        // from: where the ground lies here; the beds themselves are level.
        void Face(Vector2 a,Vector2 b,float from,float top,float foot,Vector3 inside,float u){
            (float deep,Color32 dye,int kind)[] beds=metre>0?
                new (float,Color32,int)[]{(.22f,new(66,66,68,255),25),(.75f,new(150,143,130,255),25),(2.6f,new(126,98,70,255),5),(99,new(92,70,50,255),5)}:
                new (float,Color32,int)[]{(.16f,new(150,132,108,255),0),(.7f,new(176,138,96,255),6),(99,new(140,104,70,255),6)};
            foreach(var (deep,dye,kind) in beds){
                float to=Mathf.Max(foot,top-deep*u);if(to>=from)continue;
                Vector3 P(Vector2 p,float y)=>new(p.x,y,p.y);
                Tri(P(a,from),P(b,from),P(b,to),inside,dye,kind);Tri(P(a,from),P(b,to),P(a,to),inside,dye,kind);
                from=to;if(from<=foot)break;
            }
        }
        // Cuts a round of ground out of the board and hands it back in slabs that can move.
        internal static void Open(Sinkholes.Pit pit,List<Sinkholes.Pit> others,Transform world,bool bed,GameObject lawn){
            float u=metre>0?metre:1,foot=pit.top-pit.deep*1.25f-1.2f;
            var hole=new GameObject("Sinkhole").transform;hole.SetParent(world,false);
            var laid=new List<Dictionary<Material,Mason>>();
            foreach(var s in pit.slabs)laid.Add(new());
            // The plain lawn belongs to no board. A copy that can be cut stands in for it.
            if(lawn.activeSelf){
                lawn.SetActive(false);
                var m=new Mason();m.Prism(Matrix4x4.TRS(lawn.transform.position,Quaternion.identity,Vector3.one),Plan("box",lawn.transform.localScale,0,null),lawn.transform.localScale.y,null,null,new Color32(141,180,79,255),0);
                var g=Show("Lawn",m.Finish("Lawn"),lawn.GetComponent<Renderer>().sharedMaterial,world);g.layer=0;
                g.AddComponent<MeshCollider>().sharedMesh=g.GetComponent<MeshFilter>().sharedMesh;
                var own=g.AddComponent<Lot>();own.triangle=new[]{0,m.order.Count};own.box=new[]{g.GetComponent<MeshFilter>().sharedMesh.bounds};own.spot=new Vector2[1];own.own=true;
            }
            var side=new Mason();var middle=new Vector3(pit.at.x,(pit.top+foot)/2,pit.at.y);
            var flanks=pit.slabs.ConvertAll(s=>new Mason{home=new Vector3(s.seed.x,0,s.seed.y)});
            foreach(var lot in world.GetComponentsInChildren<Lot>())Carve(lot,pit,laid,side,flanks,foot,u);
            // Solid ground round the hole, as thick as it is deep.
            var square=new List<Vector2>{new(-1,-1),new(1,-1),new(1,1),new(-1,1)}.ConvertAll(p=>pit.at+p*pit.half);
            for(int i=0;i<pit.rim.Count;i++){
                Vector2 a=pit.rim[i],b=pit.rim[(i+1)%pit.rim.Count];var out_=new Vector2(b.y-a.y,a.x-b.x);
                Block(hole,Sinkholes.Side(square,a,out_,true),(metre>0?pit.top:Mathf.Min(pit.top,0))-.01f,foot-1,pit.at);
                square=Sinkholes.Side(square,a,out_,false);
            }
            if(bed)Bed(world,pit,foot);
            var floor=new GameObject("Ground").AddComponent<BoxCollider>();
            floor.transform.SetParent(hole,false);floor.transform.position=new Vector3(pit.at.x,foot-1.5f,pit.at.y);floor.size=new Vector3(pit.half*2,3,pit.half*2);
            // What is seen of it: the cut all round and the soil at the bottom.
            Color32 soil=new(74,57,42,255);int earth=metre>0?5:6;
            for(int i=0;i<pit.rim.Count;i++){
                Vector2 a=pit.rim[i],b=pit.rim[(i+1)%pit.rim.Count];
                side.Tri(new Vector3(a.x,foot,a.y),new Vector3(b.x,foot,b.y),new Vector3(pit.at.x,foot,pit.at.y),new Vector3(pit.at.x,foot-5,pit.at.y),soil,earth);
            }
            // Cracks run out from the rim into the street, and stop at ground that has gone before.
            var cracks=new Mason();
            for(int i=0;i<13;i++){
                float way=Random.value*Mathf.PI*2;var at=pit.at;
                var dir=new Vector2(Mathf.Cos(way),Mathf.Sin(way));
                float lo=0,hi=pit.half*1.1f;for(int k=0;k<12;k++){float mid=(lo+hi)/2;if(Sinkholes.Within(pit.rim,pit.at+dir*mid))lo=mid;else hi=mid;}
                at+=dir*lo*.995f;float wide=Random.Range(.02f,.05f)*pit.half*.32f,length=Random.Range(.1f,.34f)*pit.half;int steps=4;
                for(int k=0;k<steps;k++){
                    var next=at+(dir+new Vector2(-dir.y,dir.x)*Random.Range(-.65f,.65f)).normalized*length/steps;
                    if(others.Exists(o=>o.Under(next)!=null))break;
                    var across=new Vector2(-(next-at).y,(next-at).x).normalized;float w0=wide*(1-k/(float)steps),w1=wide*(1-(k+1f)/steps);
                    float y=pit.top+(metre>0?.066f:.035f);
                    Vector3 P(Vector2 p)=>new(p.x,y,p.y);var under=P(at)+Vector3.down;
                    cracks.Tri(P(at-across*w0),P(at+across*w0),P(next+across*w1),under,new Color32(30,27,25,255),earth);cracks.Tri(P(at-across*w0),P(next+across*w1),P(next-across*w1),under,new Color32(30,27,25,255),earth);
                    at=next;
                }
            }
            Show("Cut",side.Finish("Cut"),Paint,hole);
            if(!cracks.Empty){
                var g=Show("Cracks",cracks.Finish("Cracks"),Paint,hole);var own=g.AddComponent<Lot>();
                own.triangle=new[]{0,cracks.order.Count};own.box=new[]{g.GetComponent<MeshFilter>().sharedMesh.bounds};own.spot=new[]{pit.at};own.own=true;
            }
            // The slabs themselves.
            for(int i=0;i<pit.slabs.Count;i++){
                var s=pit.slabs[i];var home=new Vector3(s.seed.x,pit.top,s.seed.y);
                s.t=new GameObject("Slab").transform;s.t.SetParent(hole,false);s.t.position=home;
                if(!flanks[i].Empty)Show("Sides",flanks[i].Finish("Sides"),Paint,s.t,Vector3.down*pit.top);
                foreach(var (look,top) in laid[i])if(!top.Empty)Show("Top",top.Finish("Top"),look,s.t,-home);
                Block(s.t,s.cell.ConvertAll(p=>s.seed+(p-s.seed)*.985f),s.level>-9?s.level-pit.top:0,foot-pit.top,s.seed,null);
                s.body=s.t.gameObject.AddComponent<Rigidbody>();s.body.isKinematic=true;
            }
            Physics.SyncTransforms();
        }
        // The thick ground under the street is laid again in boxes round the hole.
        static void Bed(Transform world,Sinkholes.Pit pit,float foot){
            var old=new List<BoxCollider>();
            foreach(Transform t in world)if(t.name=="Bed")old.AddRange(t.GetComponents<BoxCollider>());
            var fields=old.ConvertAll(b=>new Rect(b.center.x-b.size.x/2,b.center.z-b.size.z/2,b.size.x,b.size.z));
            if(old.Count==0)fields.Add(new Rect(-150,-150,300,300));
            GameObject g=old.Count>0?old[0].gameObject:new GameObject("Bed");
            g.transform.SetParent(world,false);
            foreach(var b in old){b.enabled=false;Object.Destroy(b);}
            var gap=new Rect(pit.at-Vector2.one*pit.half,Vector2.one*pit.half*2);
            foreach(var f in fields){
                if(!f.Overlaps(gap)){Lay(f.xMin,f.yMin,f.xMax,f.yMax);continue;}
                float x0=Mathf.Max(f.xMin,gap.xMin),x1=Mathf.Min(f.xMax,gap.xMax);
                Lay(f.xMin,f.yMin,x0,f.yMax);Lay(x1,f.yMin,f.xMax,f.yMax);
                Lay(x0,f.yMin,x1,Mathf.Max(f.yMin,gap.yMin));Lay(x0,Mathf.Min(f.yMax,gap.yMax),x1,f.yMax);
            }
            void Lay(float x0,float z0,float x1,float z1){
                if(x1-x0<.001f||z1-z0<.001f)return;
                var b=g.AddComponent<BoxCollider>();b.size=new Vector3(x1-x0,8,z1-z0);b.center=new Vector3((x0+x1)/2,-4.01f,(z0+z1)/2);
            }
        }
        static bool Covers(List<Corner> shape,Vector2 p){
            int ahead=0,behind=0;
            for(int i=0;i<shape.Count;i++){
                Vector3 a=shape[i].p,b=shape[(i+1)%shape.Count].p;
                float d=(b.x-a.x)*(p.y-a.z)-(b.z-a.z)*(p.x-a.x);
                if(d>1e-6f)ahead++;else if(d<-1e-6f)behind++;
            }
            return ahead==0||behind==0;
        }
        // Where a piece of ground ends at a cut, the cut is seen from there down.
        static void Edge(Mason to,List<Corner> shape,Vector2 a,Vector2 b,Vector2 about,Sinkholes.Pit pit,float foot,float u,bool inward){
            var along=(b-a).normalized;var out_=new Vector2(along.y,-along.x);
            for(int i=0;i<shape.Count;i++){
                Vector3 p=shape[i].p,q=shape[(i+1)%shape.Count].p;
                Vector2 c=new(p.x,p.z),d=new(q.x,q.z);
                if(Mathf.Abs(Vector2.Dot(c-a,out_))>.002f||Mathf.Abs(Vector2.Dot(d-a,out_))>.002f||(c-d).sqrMagnitude<1e-6f)continue;
                var back=((c+d)/2-about)+out_*(inward?5:-5);
                to.Face(c-about,d-about,Mathf.Max(p.y,q.y),pit.top,foot,new Vector3(back.x,(pit.top+foot)/2,back.y),u);
            }
        }
        static void Carve(Lot lot,Sinkholes.Pit pit,List<Dictionary<Material,Mason>> laid,Mason wall,List<Mason> flanks,float foot,float u){
            float low=pit.top+.32f,r=pit.half/1.02f;
            List<(int item,bool cut)> touched=null;
            for(int i=0;i<lot.box.Length;i++){
                var b=lot.box[i];
                float dx=Mathf.Max(0,Mathf.Abs(b.center.x-pit.at.x)-b.extents.x),dz=Mathf.Max(0,Mathf.Abs(b.center.z-pit.at.y)-b.extents.z);
                if(dx*dx+dz*dz>=r*r||b.max.y<pit.top-.45f)continue;
                bool cut=b.max.y<=low;
                // Trees, cars and sheds ride down on the slab they stand on. What is too large for that stays.
                if(!cut&&(Mathf.Max(b.size.x,b.size.z)>r*1.7f||pit.Under(lot.spot[i])==null))continue;
                (touched??=new()).Add((i,cut));
            }
            if(touched==null)return;
            var filter=lot.GetComponent<MeshFilter>();var mesh=filter.sharedMesh;var look=lot.GetComponent<Renderer>().sharedMaterial;
            var rest=new Mason();var order=new List<int>();
            mesh.GetVertices(rest.points);mesh.GetNormals(rest.normals);mesh.GetUVs(0,rest.stock);mesh.GetColors(rest.dyes);mesh.GetUVs(1,rest.faces);mesh.GetTriangles(order,0);
            while(rest.faces.Count<rest.points.Count)rest.faces.Add(default);
            int next=0;
            var triangle=new List<int>();
            Mason To(Sinkholes.Slab s){var d=laid[pit.slabs.IndexOf(s)];if(!d.TryGetValue(look,out var m))d[look]=m=new Mason();return m;}
            Corner At(int i)=>new(){p=rest.points[i],n=rest.normals[i],s=rest.stock[i],f=rest.faces[i],c=rest.dyes[i]};
            var shape=new List<Corner>();
            for(int i=0;i<lot.box.Length;i++){
                triangle.Add(rest.order.Count);
                int from=lot.triangle[i],to=lot.triangle[i+1];
                if(next>=touched.Count||touched[next].item!=i){for(int k=from;k<to;k++)rest.order.Add(order[k]);continue;}
                bool cut=touched[next++].cut,thick=lot.box[i].size.y>.02f;   // paint on the street has no depth of its own
                if(!cut){
                    var m=To(pit.Under(lot.spot[i]));
                    for(int k=from;k<to;k+=3){shape.Clear();for(int j=0;j<3;j++)shape.Add(At(order[k+j]));m.Put(shape);}
                    continue;
                }
                for(int k=from;k<to;k+=3){
                    shape.Clear();for(int j=0;j<3;j++)shape.Add(At(order[k+j]));
                    Vector3 a=shape[0].p,b=shape[1].p,c=shape[2].p;
                    bool clear=Mathf.Min(a.x,Mathf.Min(b.x,c.x))>pit.at.x+r||Mathf.Max(a.x,Mathf.Max(b.x,c.x))<pit.at.x-r||Mathf.Min(a.z,Mathf.Min(b.z,c.z))>pit.at.y+r||Mathf.Max(a.z,Mathf.Max(b.z,c.z))<pit.at.y-r;
                    var left=shape;
                    if(!clear){
                        for(int e=0;e<pit.rim.Count&&left.Count>2;e++){
                            Vector2 p=pit.rim[e],q=pit.rim[(e+1)%pit.rim.Count];var out_=new Vector2(q.y-p.y,p.x-q.x);
                            rest.Put(Side(left,p,out_,true));left=Side(left,p,out_,false);
                        }
                        // Only the face that is seen goes down with the slabs; they have sides of their own.
                        if(left.Count<3||shape[0].n.y<-.5f)continue;
                        bool level=thick&&shape[0].n.y>.5f;
                        if(level)for(int e=0;e<pit.rim.Count;e++)Edge(wall,left,pit.rim[e],pit.rim[(e+1)%pit.rim.Count],default,pit,foot,u,true);
                        for(int n=0;n<pit.slabs.Count;n++){
                            var s=pit.slabs[n];var piece=left;
                            for(int e=0;e<s.cell.Count&&piece.Count>2;e++){
                                Vector2 p=s.cell[e],q=s.cell[(e+1)%s.cell.Count];
                                piece=Side(piece,p,new Vector2(q.y-p.y,p.x-q.x),false);
                            }
                            if(piece.Count<3)continue;
                            To(s).Put(piece);
                            if(!level)continue;
                            for(int e=0;e<s.cell.Count;e++)Edge(flanks[n],piece,s.cell[e],s.cell[(e+1)%s.cell.Count],s.seed,pit,foot,u,false);
                            if(piece[0].p.y>s.level&&Covers(piece,s.seed))s.level=piece[0].p.y;
                        }
                    }else for(int j=0;j<3;j++)rest.order.Add(order[k+j]);
                }
            }
            triangle.Add(rest.order.Count);
            lot.triangle=triangle.ToArray();
            var made=rest.Finish(mesh.name);
            filter.sharedMesh=made;
            if(lot.TryGetComponent<MeshCollider>(out var hull))hull.sharedMesh=made;
            if(lot.own)Object.Destroy(mesh);
            lot.own=true;
        }
    }
}
