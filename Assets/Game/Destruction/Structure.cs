using System.Collections.Generic;
using UnityEngine;

namespace RuneSmash.Game {
    // A building as a graph of parts and bonds. Whatever is still joined to an anchored
    // part stands, as long as what merely rests on something is still borne by it.
    // Everything else falls, each connected group as a single body.
    public sealed class Structure : MonoBehaviour {
        public StructureDef def;
        public readonly List<Part> parts=new();
        public readonly List<Bond> bonds=new();
        public readonly List<Chunk> chunks=new();
        public int brokenBonds, cuts, shattered;
        public float peakImpulse;   // largest load one part took in a single step, for tuning
        readonly Dictionary<Part,(float sum,Vector3 at)> load=new();
        public float shareTotal;
        // Raised once when a part stops being part of the standing building.
        public static event System.Action<Structure,Part> PartLost;
        bool live;
        internal bool held_;  // time stands still for it: nothing falls, breaks or wears until it is let go
        public bool Held=>held_;
        public Bones bones;   // set when the house carries itself on walls and floors
        internal void Lose(Part p){
            if(!live||p.lost)return;
            p.lost=true;
            if(bones&&spread>=Tuning.PartyLeast)torn.Add(p.GetComponent<Renderer>().bounds);
            PartLost?.Invoke(this,p);
        }
        readonly List<(Part part,Vector3 at,float impulse)> pending=new();
        internal bool dirty;   // joints have gone, and what hangs on them has not been looked at yet

        static Vector3 V(float[] v,Vector3 fallback=default)=>v!=null&&v.Length>=3?new Vector3(v[0],v[1],v[2]):fallback;

        public static Structure Build(StructureDef def,Transform parent){
            var root=new GameObject(string.IsNullOrEmpty(def.name)?def.id:def.name);
            root.transform.SetParent(parent,false);
            root.transform.SetPositionAndRotation(V(def.at),Quaternion.Euler(V(def.turn)));
            var s=root.AddComponent<Structure>();s.def=def;
            var byId=new Dictionary<string,Part>();
            foreach(var d in def.parts)byId[d.id]=s.Make(d,root.transform);
            if(def.bonds!=null)foreach(var b in def.bonds)
                s.bonds.Add(new Bond(byId[b.a],byId[b.b],root.transform.TransformPoint(V(b.at)),
                    b.strength>0?b.strength:Tuning.DefaultStrength,b.kind));
            Physics.SyncTransforms();
            s.Regroup();
            s.live=true;
            return s;
        }
        Part Make(PartDef d,Transform under,bool carries=false){
                bool round=d.shape=="cylinder",made=def.crafted;
                var g=made?Mason.Body(d):GameObject.CreatePrimitive(round?PrimitiveType.Cylinder:PrimitiveType.Cube);
                g.name=d.id;
                g.transform.SetParent(under,false);
                g.transform.localPosition=V(d.at);
                g.transform.localRotation=Quaternion.Euler(V(d.turn));
                var size=V(d.size,Vector3.one);
                if(!made)g.transform.localScale=round?new Vector3(size.x,size.y/2,size.z):size;
                if(round&&!made){
                    DestroyImmediate(g.GetComponent<Collider>());
                    var hull=g.AddComponent<MeshCollider>();
                    hull.sharedMesh=g.GetComponent<MeshFilter>().sharedMesh;hull.convex=true;
                }
                if(!made)g.GetComponent<Renderer>().sharedMaterial=Art.Paint(string.IsNullOrEmpty(d.color)?"F2C387":d.color);
                var p=g.AddComponent<Part>();
                p.id=d.id;p.role=d.role;p.share=d.share;p.structure=this;
                p.mass=d.mass>0?d.mass:1;
                p.anchored=d.anchored;
                // The footing is the middle of the underside.
                p.anchorLocal=Vector3.down*(made?size.y/2:round?1f:.5f);
                if(carries){
                    p.weight=d.weight;p.mass=d.weight*Tuning.HouseMass;p.face=V(d.face);
                    Slim(g);
                }
                shareTotal+=Mathf.Max(0,d.share);
                if(!carries)parts.Add(p);
                return p;
        }

        // ---- a house and its frame ----
        // An untouched house is a few whole storeys. What carries it is read, and worked out at rest, beside
        // the game as soon as someone points at it, and put together a little each frame. The first blow
        // finishes that and swaps the one for the other.
        public static bool framed=true;   // off: houses come down by whole storeys, as on a board without frames
        public bool Closed=>framed&&!bones&&!string.IsNullOrEmpty(def.frame);
        System.Threading.Tasks.Task<(FrameDef frame,Statics rest,string fault)> plans;
        Transform den;
        readonly List<Part> ready=new();
        public void Prepare(){
            if(!Closed||plans!=null)return;
            var text=Resources.Load<TextAsset>("Frames/"+def.frame);
            var raw=text?text.bytes:null;float u=Mason.metre;
            if(text)Resources.UnloadAsset(text);
            plans=System.Threading.Tasks.Task.Run(()=>Read(raw,u));
        }
        // Unpacks a frame, looks for faults in it and works out how it stands at rest. Any thread.
        public static (FrameDef frame,Statics rest,string fault) Read(byte[] raw,float u){
                if(raw==null)return (null,null,"not found");
                try{
                    using var zip=new System.IO.Compression.GZipStream(new System.IO.MemoryStream(raw),System.IO.Compression.CompressionMode.Decompress);
                    using var reader=new System.IO.StreamReader(zip);
                    var frame=JsonUtility.FromJson<FrameDef>(reader.ReadToEnd());
                    var faults=MapCheck.Problems(frame,Maps.Profile);
                    if(faults.Count>0)return (null,null,string.Join("; ",faults));
                    return (frame,Bones.Rest(frame,u),null);
                }catch(System.Exception e){return (null,null,e.Message);}
        }
        // True once every piece is there. Spends about this long on it.
        public bool Warm(float ms){
            if(!Closed)return true;
            Prepare();
            if(!plans.IsCompleted||plans.Result.frame==null)return plans.IsCompleted;
            var clock=System.Diagnostics.Stopwatch.StartNew();
            if(!den){den=new GameObject("Frame").transform;den.SetParent(transform,false);den.gameObject.SetActive(false);}
            var all=plans.Result.frame.parts;
            while(ready.Count<all.Length&&clock.Elapsed.TotalMilliseconds<ms)ready.Add(Make(all[ready.Count],den,true));
            return ready.Count==all.Length;
        }
        // Swap the storeys for the walls and floors that carry them. False when nothing was swapped.
        public bool Open(){
            if(!Closed)return false;
            var clock=System.Diagnostics.Stopwatch.StartNew();
            Prepare();
            int had=ready.Count;
            var (frame,rest,fault)=plans.Result;
            if(frame==null){Debug.LogError("Frame "+def.frame+" refused: "+fault);def.frame=null;return false;}
            long waited=clock.ElapsedMilliseconds;
            Warm(float.MaxValue);
            long made=clock.ElapsedMilliseconds;
            var old=parts.ToArray();
            parts.Clear();bonds.Clear();outlines.Clear();pending.Clear();hard.Clear();held.Clear();
            var byId=new Dictionary<string,Part>();
            foreach(var p in ready){parts.Add(p);byId[p.id]=p;}
            foreach(var b in frame.bonds)
                bonds.Add(new Bond(byId[b.a],byId[b.b],transform.TransformPoint(V(b.at)),Tuning.KindStrength(b.kind),b.kind){
                    wide=transform.TransformVector(V(b.wide)),deep=transform.TransformVector(V(b.deep)),solid=b.solid});
            foreach(var p in old)p.GetComponent<Collider>().enabled=false;
            den.gameObject.SetActive(true);
            Physics.SyncTransforms();
            bones=Bones.Fit(this,rest);
            foreach(var p in old){
                Dust.Sweep(p.transform);
                // A charge stays where it was put, on the piece that is there now.
                foreach(var charge in p.GetComponentsInChildren<Transform>())if(charge.name=="Charge")charge.SetParent(Nearest(charge.position).transform,true);
                foreach(var f in p.GetComponentsInChildren<MeshFilter>())Destroy(f.sharedMesh);
                p.structure=null;p.gameObject.SetActive(false);Destroy(p.gameObject);
            }
            ready.Clear();plans=null;
            Regroup();
            if(Shot.timing)Debug.Log($"TIME open {def.id}: {parts.Count} pieces, {had} at hand, waited {waited} built {made-waited} swapped {clock.ElapsedMilliseconds-made} ms");
            return true;
        }
        // ---- houses wall to wall ----
        // In a closed row the joists and bricks of one house are tied into the next. What comes down along
        // the shared wall tears at the neighbour; the pull is weaker from house to house until it holds.
        internal float spread=1;             // how much of the pull is left here
        Structure puller;                    // the house that tore at this one
        List<Structure> mates;
        readonly List<Bounds> torn=new();    // what has gone and not been felt next door yet
        readonly Dictionary<Structure,List<Bounds>> strain=new();
        float nextTear;
        void Tear(){
            nextTear=Time.time+.12f;
            if(mates==null){
                mates=new List<Structure>();
                foreach(Transform t in transform.parent)if(t.TryGetComponent<Structure>(out var o)&&o!=this&&!string.IsNullOrEmpty(o.def.frame)&&Apart(o)<Tuning.PartyGap*Mason.metre)mates.Add(o);
            }
            float near=Tuning.PartyGap*Mason.metre;
            foreach(var o in mates){
                if(!o||o==puller)continue;
                var plot=o.Plot();
                if(!strain.TryGetValue(o,out var felt))strain[o]=felt=new List<Bounds>();
                foreach(var b in torn)if(b.min.x<plot.xMax+near&&b.max.x>plot.xMin-near&&b.min.z<plot.yMax+near&&b.max.z>plot.yMin-near)felt.Add(b);
                // One pier is not missed next door. A whole stretch of wall is.
                if(felt.Count<Tuning.PartyCount||o.Held)continue;
                if(o.Closed&&!o.Warm(2))continue;
                o.Torn(this,felt);felt.Clear();
            }
            torn.Clear();
        }
        // Magic that strikes it itself starts afresh.
        internal void Hit(){spread=1;puller=null;}
        bool Straining(){foreach(var f in strain.Values)if(f.Count>=Tuning.PartyCount)return true;return false;}
        void Torn(Structure by,List<Bounds> gone){
            if(!puller&&spread==1){puller=by;spread=by.spread*Tuning.PartyFade;}
            Open();
            if(!bones)return;
            float pull=by.spread*Tuning.PartyPull,reach=Tuning.PartyGap*Mason.metre*2;
            var to=by.transform.position-transform.position;to.y=0;to=to.normalized*1.6f;
            foreach(var p in parts.ToArray()){
                if(!p||p.chunk||!p.gameObject.activeSelf)continue;
                var b=p.GetComponent<Renderer>().bounds;b.Expand(reach);
                // Only what leans on the shared wall, not the floor that merely ends there.
                if(Random.value>pull*(p.Flat?.3f:1)||!gone.Exists(g=>g.Intersects(b)))continue;
                Defer(p,b.ClosestPoint(by.transform.position),to,1.1f);
            }
            bones.Disturb();
        }
        // The ground it covers, by the outlines the map gives.
        Rect plot;
        public Rect Plot(){
            if(plot.width>0)return plot;
            Vector2 lo=Vector2.positiveInfinity,hi=Vector2.negativeInfinity;
            foreach(var d in def.parts)for(int i=0;i<4;i++){
                var w=transform.TransformPoint(new Vector3(d.at[0]+d.size[0]/2*(i%2*2-1),0,d.at[2]+d.size[2]/2*(i/2*2-1)));
                var at=new Vector2(w.x,w.z);lo=Vector2.Min(lo,at);hi=Vector2.Max(hi,at);
            }
            return plot=Rect.MinMaxRect(lo.x,lo.y,hi.x,hi.y);
        }
        public float Apart(Structure o){
            var a=Plot();var b=o.Plot();
            return new Vector2(Mathf.Max(0,Mathf.Max(a.xMin-b.xMax,b.xMin-a.xMax)),Mathf.Max(0,Mathf.Max(a.yMin-b.yMax,b.yMin-a.yMax))).magnitude;
        }
        // Stands close enough for one to fall on the other.
        public bool Beside(Structure o)=>Apart(o)<2*Mason.metre;
        // The standing piece closest to a place.
        public Part Nearest(Vector3 at){
            Part best=null;float near=float.MaxValue;
            foreach(var p in parts){
                if(!p||!p.gameObject.activeSelf)continue;
                float d=(p.GetComponent<Collider>().ClosestPoint(at)-at).sqrMagnitude+(p.chunk?1:0);
                if(d<near){near=d;best=p;}
            }
            return best;
        }

        // Pieces that stood face to face must not wedge as they come apart.
        static void Slim(GameObject g){
            if(g.TryGetComponent<BoxCollider>(out var box)){box.size*=.97f;return;}
            var hull=g.GetComponent<MeshCollider>();
            var mesh=Instantiate(hull.sharedMesh);var mid=mesh.bounds.center;var points=mesh.vertices;
            for(int i=0;i<points.Length;i++)points[i]=mid+(points[i]-mid)*.975f;
            mesh.vertices=points;mesh.RecalculateBounds();hull.sharedMesh=mesh;
        }
        internal void Break(Bond b){if(b.broken)return;b.broken=true;brokenBonds++;dirty=true;}

        public Part Find(string id){
            foreach(var p in parts)if(p&&p.id==id)return p;
            return null;
        }
        public Bond FindBond(string a,string b){
            foreach(var k in bonds)if((k.a.id==a&&k.b.id==b)||(k.a.id==b&&k.b.id==a))return k;
            return null;
        }

        // Dust from under whatever large came down, all along the edge that touched.
        void Land(Collision c){
            var at=c.GetContact(0).point;
            var skin=c.GetContact(0).thisCollider;
            var box=skin?skin.bounds:new Bounds(at,Vector3.one);
            // A true-size house comes apart under its own fall, storey by storey: speed decides, not weight.
            var p=skin?skin.GetComponent<Part>():null;
            // Only what fell raises its skirt of dust. Loose pieces raise their own.
            if(p&&p.chunk&&c.relativeVelocity.magnitude>2.4f)Dust.Land(at,box,c.relativeVelocity.magnitude);
            float speed=Mathf.Abs(Vector3.Dot(c.relativeVelocity,c.GetContact(0).normal));
            if(bones){if(p&&p.structure==this)Jar(c,p,at,speed);return;}
            if(Closed){
                // Something heavy came down on the house next door: now it matters what that one stands on.
                if(c.rigidbody&&c.rigidbody.mass>.12f&&speed>Tuning.HouseBlow&&!c.rigidbody.GetComponent<Shard>()){knocks.Add(at);if(c.rigidbody.GetComponent<Chunk>() is {} fell&&fell.structure!=this&&!puller){puller=fell.structure;spread=Mathf.Min(spread,puller.spread*Tuning.PartyFade);}}
                return;
            }
            if(!p||p.structure!=this||speed<Tuning.HouseFall*.6f)return;
            // One storey alone, with no house over or under it to hold it in shape, breaks sooner.
            // A cut-off top grinds over its stump and along the houses next door, and topples before it breaks.
            var met=c.collider.GetComponent<Part>();
            bool own=met&&!met.chunk;
            float blow=Tuning.HouseBlow*(own||c.rigidbody?Time.time<toppling?2:1:1);
            if(speed<(!p.chunk||own?blow:p.chunk.parts.Count>2?Tuning.HouseFall:Tuning.HouseFall*.6f))return;
            // Loose pieces thrown at a house do not bring a storey down. Falling onto a heap of them does.
            if(c.rigidbody&&!c.rigidbody.GetComponent<Chunk>()&&(!p.chunk||p.chunk.body.linearVelocity.magnitude<1))return;
            if(!p.chunk&&!c.rigidbody)return;
            // Nor does a single wall or floor of a house that comes apart in walls and floors.
            if(!p.chunk&&c.rigidbody.GetComponent<Chunk>() is {} other&&other.structure.bones&&c.rigidbody.mass<1.5f)return;
            Defer(p,at,Vector3.zero,1.5f);
        }
        // Walls and floors of a house that carries itself: what falls comes apart at its joints first,
        // and breaks where it strikes. What it strikes breaks too, or has its rubble to carry.
        void Jar(Collision c,Part p,Vector3 at,float speed){
            var met=c.collider.GetComponent<Part>();
            if(p.chunk){
                var all=p.chunk.parts;
                // The more of the house comes down on it, the less it takes to crush what lands first.
                float ease=Mathf.Lerp(1,.35f,(all.Count-12)/60f);
                if(speed<1.6f*Mathf.Max(ease,.6f))return;
                if(all.Count>1){
                    float reach=speed*.55f;
                    foreach(var q in all)foreach(var b in q.bonds){
                        if(b.broken||b.a!=q)continue;
                        float d=Vector3.Distance(b.World,at);
                        if(d<reach&&Random.value<1.1f-d/reach){b.broken=true;brokenBonds++;dirty=true;}
                    }
                }
                if(speed<(p.role is "wall" or "inner"?2.5f:p.Cast?3.5f:3)*ease)return;
                if(hard.FindIndex(h=>h.part==p)<0&&met&&!met.chunk&&met.structure&&met.structure.bones&&met.Flat){met.burden+=p.weight*.35f;met.structure.bones.Disturb();}
                Defer(p,at,Vector3.zero,1.1f);
            }else if(c.rigidbody&&speed>(p.Cast?5.5f:p.role is "floor" or "stair"?3.4f:Tuning.HouseBlow)&&c.rigidbody.mass>(c.rigidbody.GetComponent<Chunk>()?.06f:.3f))
                Defer(p,at,Vector3.zero,1.1f);
        }
        // A stored blow goes off: the nearest pieces first, the rest right behind them.
        internal void Burst(Vector3 at,float radius,Vector3 way,float scatter){
            var hit=new List<(Part p,float far)>();
            foreach(var p in parts){
                if(!p||!p.gameObject.activeSelf)continue;
                float d=Vector3.Distance(p.GetComponent<Collider>().ClosestPoint(at),at);
                if(d<radius)hit.Add((p,d));
            }
            if(hit.Count==0){var p=Nearest(at);if(p)hit.Add((p,0));}
            hit.Sort((a,b)=>a.far.CompareTo(b.far));
            foreach(var (p,far) in hit){
                float fade=1-far/Mathf.Max(.01f,radius);
                if(far<=radius*.6f||bones==null)Defer(p,at,(way+Vector3.up*.3f)*(scatter*.8f*fade),scatter*.7f);
                else Strike(p,p.GetComponent<Collider>().ClosestPoint(at),Tuning.BombShock*2*fade);
            }
        }
        // Takes the foot out from under one side, as much of it as the force reaches.
        internal void Undercut(Vector3 way,float share,bool all=false){
            Open();
            var foot=parts.FindAll(p=>p&&p.anchored&&!p.chunk&&p.gameObject.activeSelf);
            if(foot.Count==0||way.sqrMagnitude<.01f)return;
            foot.Sort((a,b)=>Vector3.Dot(b.Centre,way).CompareTo(Vector3.Dot(a.Centre,way)));
            // A tower on a single block is cut on a slope instead. Walls in a ring are knocked out.
            if(!bones&&foot.Count==1){
                if(share>.3f)Cut(new Plane((way*.42f+Vector3.up).normalized,foot[0].Centre),new[]{foot[0]});
                return;
            }
            int most=Mathf.CeilToInt(foot.Count*(all?Mathf.Lerp(.4f,1,share):Mathf.Lerp(.12f,.75f,share)));
            for(int i=0;i<most;i++)Defer(foot[i],foot[i].Centre,way*2.5f,1.3f);
        }
        // Something far too heavy to stop has reached this piece: it breaks, or comes out of its joints whole
        // and is carried along. False when it is on its way out already.
        public bool Ram(Part p,Vector3 at,Vector3 push,bool crush){
            if(held_||!p||p.structure!=this||!p.gameObject.activeSelf||hard.FindIndex(h=>h.part==p)>=0)return false;
            Hit();
            if(crush){
                hard.Add((p,at,push,1.3f));
                return true;
            }
            bool tore=!p.chunk;
            foreach(var b in p.bonds)if(!b.broken){Break(b);tore=true;}
            // What stands on the ground by itself has no joint to tear.
            if(p.anchored){p.anchored=false;dirty=true;tore=true;}
            return tore;
        }
        // The ground has gone from under these. They stand on nothing now.
        internal void Undermine(List<Part> feet){
            foreach(var p in feet)if(p&&p.structure==this)p.anchored=false;
            dirty=true;
        }
        // The piece leaves the building for good, whole. What is handed back has no weight, joints or owner.
        internal GameObject Pluck(Part p){
            if(held_||!p||p.structure!=this||!p.gameObject.activeSelf)return null;
            Lose(p);
            foreach(var b in p.bonds)if(!b.broken){b.broken=true;brokenBonds++;}
            Dust.Sweep(p.transform);
            if(p.chunk)p.chunk.parts.Remove(p);
            p.chunk=null;parts.Remove(p);p.bonds.Clear();p.structure=null;dirty=true;
            p.transform.SetParent(transform,true);Destroy(p);
            return p.gameObject;
        }
        internal void Defer(Part p,Vector3 at,Vector3 push,float scatter){if(!held_&&hard.FindIndex(h=>h.part==p)<0)hard.Add((p,at,push,scatter));}
        // Collision callbacks only record. The graph changes after the physics step.
        internal void Report(Collision c){
            int n=c.contactCount;
            if(held_||n==0||c.relativeVelocity.magnitude<Tuning.MinSpeed)return;
            if(Mason.metre>0)Land(c);
            // Here the sums say which joints give, not the knocks of every brick.
            if(bones)return;
            // The impulse is shared between the contact points instead of applied to each in full.
            float each=c.impulse.magnitude/n;
            if(each<Tuning.MinImpulse)return;
            for(int i=0;i<n;i++){
                var k=c.GetContact(i);
                var p=k.thisCollider?k.thisCollider.GetComponent<Part>():null;
                if(p&&p.structure==this)pending.Add((p,k.point,each));
            }
        }
        // Storeys that are to break, one every other frame on the whole board so that no single frame has to carry them all.
        readonly List<(Part part,Vector3 at,Vector3 push,float scatter)> hard=new();
        static int brokeAt=-9, spentOn=-1;static double spent;
        readonly List<Vector3> knocks=new();   // where something fell on a house that was whole until then
        float toppling;   // until when a freshly cut top may lean on its stump without crushing it
        void FixedUpdate(){
            if(held_)return;
            if(knocks.Count>0){
                if(Closed)Open();
                if(bones)foreach(var at in knocks)Defer(Nearest(at),at,Vector3.zero,1.1f);
                knocks.Clear();
            }
            // All houses share what one frame can spare, or a falling row would stop the picture. Each breaks at least one.
            if(spentOn!=Time.frameCount){spentOn=Time.frameCount;spent=0;}
            var clock=System.Diagnostics.Stopwatch.StartNew();bool one=true;
            while(hard.Count>0&&(bones?one||spent+clock.Elapsed.TotalMilliseconds<12:Time.frameCount!=brokeAt&&Time.frameCount!=brokeAt+1)){
                var (p,at,push,scatter)=hard[0];hard.RemoveAt(0);
                if(!p||!p.gameObject.activeSelf)continue;
                if(!bones)brokeAt=Time.frameCount;
                Shatter(p,at,push,scatter);one=false;
                if(!bones)break;
            }
            spent+=clock.Elapsed.TotalMilliseconds;
            if(pending.Count>0){
                load.Clear();
                foreach(var hit in pending){
                    if(!hit.part)continue;
                    Strike(hit.part,hit.at,hit.impulse);
                    load.TryGetValue(hit.part,out var prior);
                    load[hit.part]=(prior.sum+hit.impulse,hit.at);
                }
                pending.Clear();
                // Joints give way first. A part that takes more than it can bear breaks up itself.
                foreach(var entry in load){
                    var p=entry.Key;
                    if(!p)continue;
                    peakImpulse=Mathf.Max(peakImpulse,entry.Value.sum);
                    if(Mason.metre<=0&&entry.Value.sum>=Tuning.CrushBase+p.mass*Tuning.CrushPerMass)Shatter(p,entry.Value.at,Vector3.zero,1.5f);
                }
            }
            if(dirty)Regroup();
            if((torn.Count>0||Straining())&&Time.time>=nextTear)Tear();
        }

        // A shock wears the bonds of the part it lands on, nearest first in effect, and
        // passes on only what is left. Distant bonds on the far side barely feel it.
        public void Strike(Part origin,Vector3 at,float impulse){
            if(!origin||Closed||held_)return;
            if(bones){impulse*=.3f;bones.Disturb();}
            var seen=new HashSet<Part>{origin};
            float reach=Tuning.Reach+origin.GetComponent<Renderer>().bounds.extents.magnitude*.5f;
            var queue=new Queue<(Part,float)>();
            queue.Enqueue((origin,impulse));
            while(queue.Count>0){
                var (p,energy)=queue.Dequeue();
                foreach(var b in p.bonds){
                    if(b.broken)continue;
                    float felt=energy*Mathf.Exp(-Vector3.Distance(at,b.World)/reach);
                    if(felt<b.strength*Tuning.Scratch)continue;
                    float left=b.strength-b.wear;
                    b.wear+=felt;
                    var next=b.Other(p);
                    float passed=felt;
                    if(b.wear>=b.strength){b.broken=true;brokenBonds++;dirty=true;passed=felt-left;}
                    if(passed>0&&seen.Add(next))queue.Enqueue((next,passed*Tuning.Carry));
                }
            }
        }

        // Find what still stands. An anchored part stands; so does whatever is fixed to a
        // standing part, and whatever rests on one. Resting works one way only: the part
        // underneath is not held up by what lies on it. Everything else falls, each joined
        // group as one body.
        readonly HashSet<Part> held=new();
        internal List<Chunk> Regroup(){
            dirty=false;
            outlines.Clear();
            if(bones&&live)bones.Disturb();
            // Letting one body go can take the bearing from the next, so repeat until quiet.
            bool let=true;
            for(int pass=0;pass<64&&let;pass++){
                Hold();
                let=!bones&&Unseat();
            }
            // Cut short: what is left is looked at again on the next step.
            if(let){Hold();dirty=true;}
            // Nothing that falls stays joined to what stands.
            foreach(var p in parts){
                if(!p||held.Contains(p))continue;
                foreach(var b in p.bonds){
                    if(b.broken)continue;
                    var o=b.Other(p);
                    if(o&&held.Contains(o)){b.broken=true;brokenBonds++;}
                }
            }
            var made=new List<Chunk>();
            var seen=new HashSet<Part>();
            var stack=new Stack<Part>();
            var group=new List<Part>();
            foreach(var start in parts){
                if(!start||held.Contains(start)||!seen.Add(start))continue;
                group.Clear();stack.Push(start);
                while(stack.Count>0){
                    var p=stack.Pop();group.Add(p);
                    foreach(var b in p.bonds){
                        if(b.broken)continue;
                        var o=b.Other(p);
                        if(o&&seen.Add(o))stack.Push(o);
                    }
                }
                var prior=group[0].chunk;
                bool same=prior&&prior.parts.Count==group.Count;
                if(same)foreach(var p in group)if(p.chunk!=prior){same=false;break;}
                if(same)continue;
                bool stood=!group[0].chunk;
                var fresh=Chunk.Make(this,group);made.Add(fresh);
                if(bones&&stood){
                    // Walls come away outwards, a little before they drop.
                    var way=fresh.transform.position-transform.position;way.y=0;
                    if(group[0].role=="wall")fresh.body.linearVelocity+=way.normalized*Random.Range(.15f,.5f);
                    fresh.body.angularVelocity+=Random.insideUnitSphere*.15f;
                }
            }
            for(int i=chunks.Count-1;i>=0;i--){
                if(chunks[i].parts.Count==0){Destroy(chunks[i].gameObject);chunks.RemoveAt(i);}
                else chunks[i].Refresh();
            }
            FreeTrim();
            return made;
        }
        void Hold(){
            held.Clear();
            var stack=new Stack<Part>();
            foreach(var p in parts)if(p&&p.anchored&&held.Add(p))stack.Push(p);
            while(stack.Count>0){
                var p=stack.Pop();
                foreach(var b in p.bonds){
                    // A tie keeps a wall upright under the slab it helps to carry, but nothing hangs from it.
                    if(b.broken||(b.Rests&&b.a!=p)||b.kind=="tie"&&b.b!=p)continue;
                    var o=b.Other(p);
                    if(o&&held.Add(o))stack.Push(o);
                }
            }
        }

        // Bearing. Standing parts joined by anything but a resting joint act as one stiff
        // body. A body with no footing of its own stands only on the resting joints that
        // carry it, and those bear weight, not leverage: once its centre of mass is no longer
        // over them they let go. A span that has lost its far support falls instead of
        // hanging in the air. True when a joint was let go.
        readonly Dictionary<Part,int> bodyOf=new();
        readonly Dictionary<Part,List<Vector2>> outlines=new();
        readonly List<Vector2> pads=new();
        bool Unseat(){
            bodyOf.Clear();
            var stack=new Stack<Part>();
            var footed=new List<bool>();
            var weight=new List<float>();
            var centre=new List<Vector3>();
            foreach(var start in held){
                if(bodyOf.ContainsKey(start))continue;
                int id=footed.Count;
                footed.Add(false);weight.Add(0);centre.Add(default);
                bodyOf[start]=id;stack.Push(start);
                while(stack.Count>0){
                    var p=stack.Pop();
                    footed[id]|=p.anchored;
                    weight[id]+=p.mass;centre[id]+=p.Centre*p.mass;
                    foreach(var b in p.bonds){
                        if(b.broken||b.Rests)continue;
                        var o=b.Other(p);
                        if(o&&held.Contains(o)&&!bodyOf.ContainsKey(o)){bodyOf[o]=id;stack.Push(o);}
                    }
                }
            }
            bool let=false;
            for(int id=0;id<footed.Count;id++){
                if(footed[id])continue;
                pads.Clear();
                bool seated=false;
                foreach(var entry in bodyOf){
                    if(entry.Value!=id)continue;
                    foreach(var b in entry.Key.bonds){
                        if(b.broken||!b.Rests||b.b!=entry.Key||!b.a)continue;
                        if(bodyOf.TryGetValue(b.a,out int under)&&under!=id){seated=true;Pad(b);}
                    }
                }
                if(!seated)continue;
                var c=centre[id]/Mathf.Max(.0001f,weight[id]);
                if(Over(new Vector2(c.x,c.z)))continue;
                foreach(var entry in bodyOf){
                    if(entry.Value!=id)continue;
                    foreach(var b in entry.Key.bonds)
                        if(!b.broken&&b.Rests&&b.b==entry.Key){b.broken=true;brokenBonds++;let=true;}
                }
            }
            return let;
        }
        static float Cross(Vector2 o,Vector2 a,Vector2 b)=>(a.x-o.x)*(b.y-o.y)-(a.y-o.y)*(b.x-o.x);
        // Convex outline of a set of points, counter-clockwise. Fewer than three points when
        // they all lie on one line.
        internal static List<Vector2> Hull(List<Vector2> points){
            points.Sort((p,q)=>p.x!=q.x?p.x.CompareTo(q.x):p.y.CompareTo(q.y));
            var hull=new List<Vector2>();
            if(points.Count<3){hull.AddRange(points);return hull;}
            for(int side=0;side<2;side++){
                int floor=hull.Count+1;
                for(int k=0;k<points.Count;k++){
                    var p=side==0?points[k]:points[points.Count-1-k];
                    while(hull.Count>floor){
                        Vector2 a=hull[hull.Count-2],b=hull[hull.Count-1];
                        // Drop the last point when the turn is no turn at all, at any size.
                        if(Cross(a,b,p)>1e-5f*(b-a).magnitude*(p-b).magnitude)break;
                        hull.RemoveAt(hull.Count-1);
                    }
                    hull.Add(p);
                }
                hull.RemoveAt(hull.Count-1);
            }
            return hull;
        }
        // The ground plan of a part as it really lies, however it or its building is turned.
        List<Vector2> Outline(Part p){
            if(outlines.TryGetValue(p,out var known))return known;
            var points=new List<Vector2>();
            var to=p.transform.localToWorldMatrix;
            foreach(var v in p.GetComponent<MeshFilter>().sharedMesh.vertices){
                var w=to.MultiplyPoint3x4(v);
                points.Add(new Vector2(w.x,w.z));
            }
            return outlines[p]=Hull(points);
        }
        const float Gap=.05f;
        static readonly List<Vector2> none=new();
        static Bounds Box(Part p)=>p.GetComponent<Renderer>().bounds;
        // The plan a carrier offers a load. A whole part offers all of its plan. A cut piece
        // offers its top face, and nothing when it no longer reaches up to the load.
        List<Vector2> Offer(Part carrier,Part load){
            if(!carrier.solid)return Outline(carrier);
            float top=Box(carrier).max.y;
            if(top<Box(load).min.y-Gap)return none;
            var points=new List<Vector2>();
            var to=carrier.transform.localToWorldMatrix;
            foreach(var v in carrier.GetComponent<MeshFilter>().sharedMesh.vertices){
                var w=to.MultiplyPoint3x4(v);
                if(w.y>=top-Gap)points.Add(new Vector2(w.x,w.z));
            }
            var face=Hull(points);
            // A piece of a leaning member has no level top: go by its whole plan.
            return face.Count>=3?face:Outline(carrier);
        }
        // The part of a load's plan that lies on what a carrier offers. With touch, parts
        // that only meet along an edge still share a thin strip.
        List<Vector2> Shared(List<Vector2> clip,List<Vector2> plan,bool touch){
            List<Vector2> shared=new(plan),next=new();
            if(clip.Count<3||shared.Count<3){shared.Clear();return shared;}
            for(int i=0;i<clip.Count&&shared.Count>0;i++){
                Vector2 a=clip[i],z=clip[(i+1)%clip.Count];
                float reach=touch?Tuning.BearingTouch*(z-a).magnitude:0;
                next.Clear();
                for(int k=0;k<shared.Count;k++){
                    Vector2 p=shared[k],q=shared[(k+1)%shared.Count];
                    float dp=Cross(a,z,p)+reach,dq=Cross(a,z,q)+reach;
                    if(dp>=0)next.Add(p);
                    if((dp>=0)!=(dq>=0))next.Add(p+(q-p)*(dp/(dp-dq)));
                }
                (shared,next)=(next,shared);
            }
            return shared;
        }
        // Where a resting joint bears: the plan the two parts share. A whole carrier with
        // no plan to speak of bears at the joint's own point.
        void Pad(Bond b){
            var plan=Shared(Offer(b.a,b.b),Outline(b.b),true);
            if(plan.Count>=3)pads.AddRange(plan);
            else if(!b.a.solid){var w=b.World;pads.Add(new Vector2(w.x,w.z));}
        }
        // A piece left by a cut takes up a resting joint of its own when the two really lie
        // on one another. Parts that only ever touched along an edge may go on doing so.
        const float Bearing=1e-3f;
        void Reseat(Bond old,Part carrier,Part load,Part wasCarrier,Part wasLoad,float height){
            // A piece cut off the top of a load lies on the piece below it, not on the carrier.
            if(Box(load).min.y>Box(wasLoad).min.y+Gap)return;
            bool touch=Area(Shared(Outline(wasCarrier),Outline(wasLoad),false))<=Bearing;
            var plan=Shared(Offer(carrier,load),Outline(load),touch);
            if(plan.Count<3||Area(plan)<=Bearing)return;
            Vector2 mid=default;
            foreach(var v in plan)mid+=v;
            mid/=plan.Count;
            bonds.Add(new Bond(carrier,load,new Vector3(mid.x,height,mid.y),old.strength,old.kind){wear=old.wear});
        }
        // Is the point over the convex outline of the pads, or within the slack of it?
        bool Over(Vector2 c){
            var hull=Hull(pads);
            bool inside=hull.Count>=3;
            float near=float.MaxValue;
            for(int i=0;i<hull.Count;i++){
                Vector2 a=hull[i],z=hull[(i+1)%hull.Count],along=z-a;
                if(Cross(a,z,c)<0)inside=false;
                float t=along.sqrMagnitude<1e-10f?0:Mathf.Clamp01(Vector2.Dot(c-a,along)/along.sqrMagnitude);
                near=Mathf.Min(near,Vector2.Distance(c,a+along*t));
            }
            return inside||near<=Tuning.BearingSlack;
        }

        // Trim that has come away from its host is moved clear of it, and from then on the
        // two collide like anything else. Until then they pass through each other.
        void FreeTrim(){
            foreach(var b in bonds){
                if(b.parted||!b.broken||b.kind!="attached")continue;
                // With the host gone, the trim meets whatever is left of it like anything else.
                if(!b.a||!b.b||!b.a.gameObject.activeSelf||!b.b.gameObject.activeSelf){b.Quiet(false);b.parted=true;continue;}
                // Both still standing, or falling as one body: they cannot push on each other yet.
                if(b.a.chunk==b.b.chunk)continue;
                Collider x=b.a.GetComponent<Collider>(),y=b.b.GetComponent<Collider>();
                if(Physics.ComputePenetration(x,x.transform.position,x.transform.rotation,y,y.transform.position,y.transform.rotation,out var away,out float depth)){
                    var step=away*(depth+.01f);
                    if(b.b.chunk)b.b.chunk.transform.position-=step;
                    else b.a.chunk.transform.position+=step;
                    Physics.SyncTransforms();
                }
                b.Quiet(false);
                b.parted=true;
            }
        }

        // Divide the touched parts along one plane. A bond stays with the piece that holds
        // its point, so only what the plane separates comes apart.
        public int Cut(Plane plane,IEnumerable<Part> touched){
            if(held_||Closed)return 0;   // opened by the spell, which then finds the pieces to cut
            if(plane.normal.y<0)plane.Flip();
            var upper=new HashSet<Part>();
            var lower=new HashSet<Part>();
            outlines.Clear();
            foreach(var p in new List<Part>(touched)){
                if(!p||p.structure!=this||!p.gameObject.activeSelf)continue;
                var filter=p.GetComponent<MeshFilter>();
                Mesh hi=Section.Clip(filter,plane),lo=Section.Clip(filter,plane.flipped);
                if(!hi||!lo){if(hi)Destroy(hi);if(lo)Destroy(lo);continue;}
                // Weight follows the solid each side keeps, however the building is turned.
                Solid(hi,out float top,out var topCentre);
                Solid(lo,out float bottom,out var bottomCentre);
                float share=top/Mathf.Max(.0001f,top+bottom);
                var up=Piece(p,hi,p.mass*share,topCentre);
                var down=Piece(p,lo,p.mass*(1-share),bottomCentre);
                up.was=down.was=p;
                if(Mason.metre>0){Dust.Sweep(p.transform);Dust.Seam(p.GetComponent<Renderer>().bounds,plane,filter.sharedMesh.colors32[0]);}
                // Fittings are divided along the same plane, without caps.
                foreach(string kind in Mason.Worn){
                    var skin=p.transform.Find(kind);
                    if(!skin)continue;
                    var worn=skin.GetComponent<MeshFilter>();
                    var shade=skin.GetComponent<Renderer>().shadowCastingMode;
                    Mason.Skin(up.transform,Section.Clip(worn.sharedMesh,skin.localToWorldMatrix,up.transform.position,plane,true),kind,shade);
                    Mason.Skin(down.transform,Section.Clip(worn.sharedMesh,skin.localToWorldMatrix,down.transform.position,plane.flipped,true),kind,shade);
                    Destroy(worn.sharedMesh);skin.SetParent(null);Destroy(skin.gameObject);
                }
                // Trim that keeps clear of this part as the other piece of its cut host keeps
                // clear of both new pieces.
                foreach(var b in bonds){
                    if(b.kind!="attached"||!b.also.Remove(p))continue;
                    b.also.Add(up);b.also.Add(down);
                    b.Quiet(!b.parted);
                }
                foreach(var b in new List<Bond>(p.bonds)){
                    if(b.broken)continue;
                    var w=b.World;
                    bool high=plane.GetSide(w);
                    Part keep=high?up:down,spare=high?down:up;
                    if(bones){Divide(b,p,keep,spare,plane,w);continue;}
                    if(b.kind=="attached"&&b.a==p){
                        // A cut host: its trim stays clear of the half it is not fixed to as well.
                        b.also.Add(spare);
                        b.Rebind(p,keep,w);
                    }else if(b.kind=="attached"){
                        // Cut trim: the piece without the joint stays fixed to whichever piece
                        // of the host it still sits in. One that sits in none is simply loose.
                        b.Rebind(p,keep,w);
                        var hosts=new List<Part>{b.a};hosts.AddRange(b.also);
                        foreach(var host in hosts){
                            if(!host||!Inside(host,spare))continue;
                            // Joined where the piece sits in the host, so a later cut hands
                            // the joint to the piece that is still there.
                            var seat=spare.GetComponent<Collider>().ClosestPoint(host.GetComponent<Collider>().ClosestPoint(spare.Centre));
                            var twin=new Bond(host,spare,seat,b.strength,b.kind){wear=b.wear};
                            foreach(var h in hosts)if(h&&h!=host)twin.also.Add(h);
                            twin.Quiet();
                            bonds.Add(twin);
                            break;
                        }
                    }else if(b.Rests&&b.a==p){
                        // A cut carrier: the other piece goes on bearing the load if its top
                        // still lies under it. Nothing is seated again on what is already falling.
                        b.Rebind(p,keep,w);
                        if(!p.chunk&&b.b&&!bones)Reseat(b,spare,b.b,p,b.b,w.y);
                    }else if(b.Rests){
                        // A cut load: the other piece lies on the same carrier if it is over it.
                        b.Rebind(p,keep,w);
                        if(!p.chunk&&b.a&&!bones)Reseat(b,b.a,spare,b.a,p,w.y);
                    }else b.Rebind(p,keep,w);
                }
                if(bones){bones.Inherit(p,up);bones.Inherit(p,down);}
                if(p.anchored&&bones){
                    // Whatever still reaches the ground stands on it.
                    float ground=p.GetComponent<Renderer>().bounds.min.y;
                    Foot(up,ground);Foot(down,ground);
                }else if(p.anchored){
                    var foot=p.transform.TransformPoint(p.anchorLocal);
                    var keeper=plane.GetSide(foot)?up:down;
                    keeper.anchored=true;keeper.anchorLocal=keeper.transform.InverseTransformPoint(foot);
                }
                if(p.chunk){
                    int at=p.chunk.parts.IndexOf(p);
                    p.chunk.parts[at]=up;p.chunk.parts.Add(down);
                    up.chunk=down.chunk=p.chunk;
                }
                parts[parts.IndexOf(p)]=up;parts.Add(down);
                upper.Add(up);lower.Add(down);
                // The two halves of one member never collide, so a leaning top can swing
                // through its own stump instead of wedging on it.
                Physics.IgnoreCollision(up.GetComponent<Collider>(),down.GetComponent<Collider>());
                Rehome(p,w=>plane.GetSide(w)?up.transform:down.transform);
                p.bonds.Clear();p.gameObject.SetActive(false);Free(p);Destroy(p.gameObject);
            }
            if(upper.Count==0)return 0;
            cuts++;toppling=Time.time+2.2f;
            Physics.SyncTransforms();
            // Freed bodies leave the seam along its normal so flush faces do not wedge.
            foreach(var c in Regroup()){
                float side=0;
                foreach(var p in c.parts){
                    if(upper.Contains(p)){side=1;break;}
                    if(lower.Contains(p))side=-1;
                }
                c.body.linearVelocity+=plane.normal*(side*Tuning.SplitKick);
                if(side<=0)continue;
                // A leaning cut tips the upper body over the low edge of the seam.
                var lean=Vector3.ProjectOnPlane(plane.normal,Vector3.up);
                float amount=Mathf.Clamp01(lean.magnitude*2.5f);
                if(amount<.05f)continue;
                var spin=Vector3.Cross(Vector3.up,lean.normalized)*(Tuning.TipSpin*amount);
                var centre=c.transform.position;
                c.body.angularVelocity+=spin;
                c.body.linearVelocity+=Vector3.Cross(spin,centre-plane.ClosestPointOnPlane(centre));
            }
            return upper.Count;
        }
        // Anchored when enough of its underside is at this height.
        static void Foot(Part q,float ground){
            Vector3 lo=Vector3.positiveInfinity,hi=Vector3.negativeInfinity;
            foreach(var v in q.GetComponent<MeshFilter>().sharedMesh.vertices){
                var w=q.transform.TransformPoint(v);
                if(w.y<ground+.03f){lo=Vector3.Min(lo,w);hi=Vector3.Max(hi,w);}
            }
            if(!(hi.x-lo.x>.06f||hi.z-lo.z>.06f))return;
            q.anchored=true;q.anchorLocal=q.transform.InverseTransformPoint((lo+hi)/2);
        }
        // The meshes of a piece that is gone. Only a house of many pieces makes enough of them to matter.
        void Free(Part p){
            if(!bones)return;
            Destroy(p.GetComponent<MeshFilter>().sharedMesh);
            if(p.TryGetComponent<MeshCollider>(out var hull))Destroy(hull.sharedMesh);
        }
        // A cut through a joint leaves each piece the share of its face that is on its side.
        void Divide(Bond b,Part p,Part keep,Part spare,Plane plane,Vector3 w){
            float across=Vector3.Dot(plane.normal,b.wide),along=Vector3.Dot(plane.normal,b.deep);
            bool wide=Mathf.Abs(across)>Mathf.Abs(along);
            var run=wide?b.wide:b.deep;float slope=wide?across:along;
            float at=Mathf.Abs(slope)<1e-5f?9:-plane.GetDistanceToPoint(w)/slope;
            if(Mathf.Abs(at)>=.5f){b.Rebind(p,keep,w);return;}
            // The middle is on the side of the longer stretch.
            float left=.5f-Mathf.Abs(at),sign=at>0?1:-1;
            var mine=w-run*(sign*left/2);var others=w+run*(sign*(.5f-left/2));
            void Trim(Bond to,float share){if(wide)to.wide=run*share;else to.deep=run*share;}
            if(left>.06f){
                var twin=new Bond(b.a==p?spare:b.a,b.b==p?spare:b.b,others,b.strength,b.kind){wide=b.wide,deep=b.deep,solid=b.solid,wear=b.wear,tired=b.tired,usual=b.usual};
                Trim(twin,left);bonds.Add(twin);
            }
            b.Rebind(p,keep,mine);Trim(b,1-left);
        }
        // What came down whole and lies still is rubble like the rest, and weighs on the floor under it.
        internal void Retire(Chunk c){
            foreach(var p in c.parts.ToArray()){
                if(!p)continue;
                foreach(var b in p.bonds)if(!b.broken){b.broken=true;brokenBonds++;}
                p.bonds.Clear();parts.Remove(p);
                if(Physics.Raycast(p.Centre,Vector3.down,out var hit,4*Mason.metre,1)&&hit.collider.GetComponent<Part>() is {} under&&!under.chunk&&under.structure&&under.structure.bones&&under.Flat){
                    under.burden+=p.weight*.35f;under.structure.bones.Disturb();
                }
                p.transform.SetParent(transform,true);p.name="Debris";
                var body=p.gameObject.AddComponent<Rigidbody>();
                body.mass=Mathf.Clamp(p.mass,.03f,.6f);body.sleepThreshold=.04f;
                p.gameObject.AddComponent<Shard>();
                p.structure=null;Destroy(p);
            }
            c.parts.Clear();chunks.Remove(c);Destroy(c.gameObject);
        }
        static float Area(List<Vector2> plan){
            float sum=0;
            for(int i=0;i<plan.Count;i++)sum+=plan[i].x*plan[(i+1)%plan.Count].y-plan[(i+1)%plan.Count].x*plan[i].y;
            return Mathf.Abs(sum)/2;
        }
        static bool Inside(Part host,Part piece){
            Collider x=host.GetComponent<Collider>(),y=piece.GetComponent<Collider>();
            return x&&y&&Physics.ComputePenetration(x,x.transform.position,x.transform.rotation,y,y.transform.position,y.transform.rotation,out _,out float depth)&&depth>.005f;
        }
        // Volume and centre of a closed mesh, in the mesh's own space.
        static void Solid(Mesh mesh,out float volume,out Vector3 centre){
            var v=mesh.vertices;var t=mesh.triangles;
            var origin=mesh.bounds.center;
            volume=0;centre=default;
            for(int i=0;i+2<t.Length;i+=3){
                Vector3 a=v[t[i]]-origin,b=v[t[i+1]]-origin,c=v[t[i+2]]-origin;
                float cell=Vector3.Dot(a,Vector3.Cross(b,c))/6;
                volume+=cell;centre+=(a+b+c)/4*cell;
            }
            var size=mesh.bounds.size;
            float box=size.x*size.y*size.z;
            // An open or inside-out mesh: fall back on its bounding box.
            if(Mathf.Abs(volume)<1e-9f||Mathf.Abs(volume)>box*1.01f){volume=Mathf.Max(box,1e-9f);centre=origin;return;}
            centre=origin+centre/volume;
            volume=Mathf.Abs(volume);
        }
        Part Piece(Part src,Mesh mesh,float mass,Vector3 centre){
            // Section.Clip returns vertices measured from the source position: world-aligned, or in
            // the turn of the source on a photographic board.
            var g=new GameObject(src.name);
            g.transform.position=src.transform.position;
            if(Mason.metre>0)g.transform.rotation=src.transform.rotation;
            g.transform.SetParent(src.transform.parent,true);
            g.AddComponent<MeshFilter>().sharedMesh=mesh;
            g.AddComponent<MeshRenderer>().sharedMaterials=new[]{src.GetComponent<Renderer>().sharedMaterials[0],Mason.Core};
            var hull=g.AddComponent<MeshCollider>();hull.sharedMesh=mesh;hull.convex=true;
            var part=g.AddComponent<Part>();
            part.id=src.id;part.role=src.role;part.share=src.share;part.structure=this;
            part.mass=Mathf.Max(bones?.01f:.05f,mass);
            if(bones){part.weight=src.weight*mass/src.mass;part.burden=src.burden*mass/src.mass;part.face=src.face;Slim(g);}
            part.lost=src.lost;
            part.solid=true;part.centreLocal=centre;
            return part;
        }
        // Things fastened to a part, such as a bomb, move to whatever replaces it.
        void Rehome(Part p,System.Func<Vector3,Transform> owner){
            for(int i=p.transform.childCount-1;i>=0;i--){
                var child=p.transform.GetChild(i);
                child.SetParent(owner(child.position),true);
            }
        }

        // A storey of a true-size house falls into walls, floors and beams rather than lumps.
        bool Collapse(Part p,Bounds bounds,Vector3 point,Vector3 drift,float scatter,Vector3 inherited){
            var clock=System.Diagnostics.Stopwatch.StartNew();
            var shards=Mason.Ruin(p,Mathf.Clamp(1+(Shard.count-120)/170f,1,Shard.count>600?3.2f:2.3f));
            if(shards.Count<(bones?2:4)){foreach(var s in shards)Destroy(s.mesh);return false;}
            long shaped=clock.ElapsedMilliseconds;
            var paint=p.GetComponent<Renderer>().sharedMaterials[0];
            Color wall=p.GetComponent<MeshFilter>().sharedMesh.colors32[0];
            foreach(string kind in Mason.Worn){
                var skin=p.transform.Find(kind);
                if(!skin)continue;
                Destroy(skin.GetComponent<MeshFilter>().sharedMesh);skin.SetParent(null);Destroy(skin.gameObject);
            }
            if(p.chunk)p.chunk.parts.Remove(p);
            parts.Remove(p);
            shattered++;dirty=true;
            p.bonds.Clear();p.gameObject.SetActive(false);
            float bulk=0;foreach(var s in shards)bulk+=s.bulk;
            var fallen=new List<Transform>();
            foreach(var s in shards){
                var g=new GameObject("Debris");fallen.Add(g.transform);
                g.transform.SetParent(transform);
                g.transform.SetPositionAndRotation(p.transform.TransformPoint(s.centre),p.transform.rotation);
                g.AddComponent<MeshFilter>().sharedMesh=s.mesh;
                g.AddComponent<MeshRenderer>().sharedMaterial=s.thin?Mason.Thin:paint;
                var hull=new GameObject("Hull").AddComponent<BoxCollider>();
                hull.transform.SetParent(g.transform,false);hull.transform.localRotation=s.turn;
                // A little smaller than it looks, so pieces settle into each other.
                hull.size=Vector3.Max(s.box*.86f,Vector3.one*.05f);
                var body=g.AddComponent<Rigidbody>();
                body.mass=Mathf.Clamp(p.mass*s.bulk/bulk,.03f,.6f);
                body.sleepThreshold=.04f;   // a heap of hundreds would otherwise tremble for ever
                var centre=g.transform.position;
                var away=centre-point;var outward=centre-bounds.center;outward.y*=.3f;
                float near=Mathf.Exp(-away.magnitude/3.5f);
                body.linearVelocity=inherited+drift*near+(outward.normalized*.32f+away.normalized*near*.9f+Vector3.up*near*.35f)*scatter*Random.Range(.6f,1.3f);
                body.angularVelocity=Random.onUnitSphere*Random.Range(.5f,2.5f+near*4);
                g.AddComponent<Shard>();
            }
            // A charge goes down with the piece nearest to it.
            Rehome(p,w=>{
                var best=transform;float near=float.MaxValue;
                foreach(var f in fallen){float d=(f.position-w).sqrMagnitude;if(d<near){near=d;best=f;}}
                return best;
            });
            long made=clock.ElapsedMilliseconds;
            if(bones)Dust.Crumble(bounds,wall,point,scatter);else Dust.Break(bounds,wall,point,scatter);
            if(Shot.timing)Debug.Log($"TIME shatter {shaped}+{made-shaped}+{clock.ElapsedMilliseconds-made} ms, {shards.Count} pieces");
            Free(p);Destroy(p.gameObject);
            return true;
        }

        // Break one part into loose rubble. Its bonds go with it.
        public void Shatter(Part p,Vector3 point,Vector3 drift,float scatter){
            if(held_||!p||p.structure!=this||!p.gameObject.activeSelf)return;
            if(Open())p=Nearest(point);
            var look=p.GetComponent<Renderer>();
            var bounds=look.bounds;
            Lose(p);
            foreach(var b in p.bonds)if(!b.broken){b.broken=true;brokenBonds++;}
            Vector3 inherited=p.chunk&&p.chunk.body?p.chunk.body.GetPointVelocity(bounds.center):default;
            Dust.Sweep(p.transform);
            if(Mason.metre>0&&Collapse(p,bounds,point,drift,scatter,inherited))return;
            int count=Mathf.Clamp(Mathf.CeilToInt(bounds.size.magnitude*1.2f),3,8);
            var meshes=Fracture.Crack(p.GetComponent<MeshFilter>().sharedMesh,p.transform.localToWorldMatrix,point,count);
            var paints=new[]{look.sharedMaterials[0],Mason.Rubble};
            // Windows and balconies do not outlive the wall they are on.
            foreach(string kind in Mason.Worn){
                var skin=p.transform.Find(kind);
                if(!skin)continue;
                Destroy(skin.GetComponent<MeshFilter>().sharedMesh);skin.SetParent(null);Destroy(skin.gameObject);
            }
            Rehome(p,w=>transform);
            if(p.chunk)p.chunk.parts.Remove(p);
            parts.Remove(p);
            shattered++;dirty=true;
            void Loose(GameObject g,Vector3 centre,float mass){
                var body=g.AddComponent<Rigidbody>();
                body.mass=Mathf.Max(.05f,mass);
                if(Mason.metre>0)g.AddComponent<Shard>();
                var away=centre-point;
                var outward=centre-bounds.center;
                body.linearVelocity=inherited+drift+(outward.normalized*.75f+away.normalized*.35f+Vector3.up*.31f)*scatter;
                body.angularVelocity=Random.onUnitSphere*Random.Range(2f,6f);
            }
            if(meshes.Count<2){
                // Too small to divide. The part itself becomes rubble.
                foreach(var m in meshes)Destroy(m);
                p.bonds.Clear();
                p.transform.SetParent(transform,true);
                p.name="Debris";
                Destroy(p);
                Loose(p.gameObject,bounds.center,p.mass);
                return;
            }
            foreach(var mesh in meshes){
                var centre=mesh.bounds.center;
                var points=mesh.vertices;
                for(int i=0;i<points.Length;i++)points[i]=(points[i]-centre)*.95f;
                mesh.vertices=points;mesh.RecalculateBounds();
                var g=new GameObject("Debris");
                g.transform.SetParent(transform);g.transform.position=centre;
                g.AddComponent<MeshFilter>().sharedMesh=mesh;
                g.AddComponent<MeshRenderer>().sharedMaterials=paints;
                var hull=g.AddComponent<MeshCollider>();hull.sharedMesh=mesh;hull.convex=true;
                Loose(g,centre,p.mass/meshes.Count);
            }
            // Solid stone goes down in a cloud like any other wall.
            if(bones)Dust.Crumble(bounds,p.GetComponent<MeshFilter>().sharedMesh.colors32[0],point,scatter);
            p.bonds.Clear();p.gameObject.SetActive(false);Free(p);Destroy(p.gameObject);
        }
    }
}
