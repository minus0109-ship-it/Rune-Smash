using System.Collections.Generic;
using UnityEngine;

namespace RuneSmash.Game {
    // Chains thrown over a row of buildings. Time stands still for them, and they wait as one. Strike any
    // of them and it goes down at once, then the next along the chain, and the next, each taking the same
    // blow where that one took it and each pulled towards the one that follows.
    public sealed class TimeLock : MonoBehaviour {
        public sealed class Hold {
            public Structure house;
            public Bounds box;
            internal Hold from;         // the one its chain came from
            internal readonly List<(Rigidbody body,Vector3 v,Vector3 w)> still=new();
            internal readonly List<Renderer> gilt=new();
            internal readonly List<GameObject> extra=new(), chains=new();
            internal int seen=-1;
            internal Vector3 spot, way; // where the blow lands on it, and which way it falls
            internal bool struck;
        }
        sealed class Pull {public Structure house;public Vector3 way;public float until;}
        readonly List<Hold> holds=new();
        readonly List<(Structure house,Structure from)> next=new();   // the chain has still to reach these
        readonly List<Pull> pulls=new();
        readonly List<(GameObject g,float from)> bursting=new();
        GameRoot root;
        Material gilt, chain;
        float born, nextCast, nextStep, force, wide;int step;
        public int released;
        public bool Active=>holds.Count>0;
        public bool Letting {get; private set;}   // going down one after another
        public int Count=>holds.Count+next.Count;
        public Hold Of(Structure s)=>s?holds.Find(h=>h.house==s):null;
        static readonly int growId=Shader.PropertyToID("_Grow"), burstId=Shader.PropertyToID("_Burst"), hotId=Shader.PropertyToID("_Hot"),
            blowsId=Shader.PropertyToID("_Blows"), blowCountId=Shader.PropertyToID("_BlowCount"), spanId=Shader.PropertyToID("_Span");
        readonly Vector4[] blows=new Vector4[16];
        void Awake(){root=GetComponent<GameRoot>();}
        void OnDestroy(){Clear();foreach(var m in new[]{gilt,chain})if(m)Destroy(m);}

        // The chains fall off and nothing strikes.
        public void Clear(){
            foreach(var h in holds){Strip(h);Free(h);foreach(var g in h.chains)Drop(g);}
            foreach(var b in bursting)if(b.g){Destroy(b.g.GetComponent<Renderer>().sharedMaterial);Drop(b.g);}
            holds.Clear();next.Clear();bursting.Clear();pulls.Clear();Letting=false;
            Shader.SetGlobalFloat(blowCountId,0);
        }
        static void Drop(GameObject g){
            if(!g)return;
            if(g.TryGetComponent<Cast>(out var c))Destroy(c.own);
            Destroy(g.GetComponent<MeshFilter>().sharedMesh);Destroy(g);}
        // Time goes on for it, and what hung in the air falls on.
        static void Free(Hold h){
            if(h.house)h.house.held_=false;
            foreach(var (body,v,w) in h.still)if(body){body.isKinematic=false;body.linearVelocity=v;body.angularVelocity=w;}
            h.still.Clear();
        }
        bool Stands(Structure s)=>s&&s.parts.Exists(p=>p&&!p.chunk&&p.gameObject.activeSelf)&&root.run.Gone(s)<.5f;

        // The key on a building: chain it and its neighbours, or take the chains off again.
        public bool Use(RaycastHit hit,System.Func<int,bool> pay){
            var house=hit.collider.GetComponentInParent<Structure>();
            if(!house){root.run.Tell("건물에 걸어 주세요");return false;}
            if(Letting){root.run.Tell("차례로 무너지는 중입니다");return false;}
            if(Of(house)!=null||next.Exists(n=>n.house==house)){Clear();root.run.Tell("사슬을 풀었습니다");return true;}
            if(!Stands(house)){root.run.Tell("이미 무너진 건물입니다");return false;}
            if(Count>=Tuning.LockMost){root.run.Tell($"{Tuning.LockMost}채까지 묶을 수 있습니다");return false;}
            // Chains without the mana for a blow would only end the round.
            if(!root.run.free&&root.run.mana>=Tuning.LockCost&&root.run.mana-Tuning.LockCost<Tuning.CutCost&&root.run.spare==0&&root.bombs.Count==0&&!root.meteors.Active&&!root.clusters.Active&&!root.holes.Active&&!root.sinks.Active){root.run.Tell("때릴 마나가 남지 않습니다");return false;}
            if(!pay(Tuning.LockCost))return false;
            Chain(house);
            return true;
        }
        // The chain runs from the building that is meant to whichever stands nearest to one it holds already.
        public void Chain(Structure first){
            if(Letting||!first||Count>=Tuning.LockMost||Of(first)!=null)return;
            float reach=root.real?Tuning.LockReachReal*Mason.metre:Tuning.LockReach;
            Hold near=null;float best=float.MaxValue;
            foreach(var h in holds){float d=h.house.Apart(first);if(d<best){best=d;near=h;}}
            var mine=new List<Structure>{first};var froms=new Dictionary<Structure,Structure>();
            while(mine.Count<Tuning.LockEach&&Count+mine.Count<Tuning.LockMost){
                Structure pick=null,by=null;float least=float.MaxValue;
                foreach(var s in root.structures){
                    if(mine.Contains(s)||Of(s)!=null||next.Exists(n=>n.house==s)||!Stands(s))continue;
                    foreach(var m in mine){
                        float gap=m.Apart(s);
                        if(gap>reach)continue;
                        float d=gap+.05f*Vector2.Distance(s.Plot().center,first.Plot().center);
                        if(d<least){least=d;pick=s;by=m;}
                    }
                }
                if(!pick)break;
                mine.Add(pick);froms[pick]=by;
            }
            bool fresh=!Active;
            Bind(first,near);
            if(fresh)born=Time.time;
            foreach(var s in mine)if(s!=first){s.Prepare();next.Add((s,froms[s]));}
            nextCast=Time.time+Tuning.LockCast;
        }
        // Everything the chain has still to reach is held at once.
        void Hurry(){while(next.Count>0)Reach();}
        void Reach(){
            var (s,from)=next[0];next.RemoveAt(0);
            if(Stands(s)&&Of(s)==null)Bind(s,Of(from));
        }
        void Bind(Structure house,Hold from){
            if(!gilt){
                gilt=new Material(Resources.Load<Shader>("TimeGilt")){name="Gilt"};gilt.SetTexture("_Grain",Art.Grain());
                chain=new Material(Resources.Load<Shader>("TimeChain")){name="Chain"};
            }
            var h=new Hold{house=house,from=from,box=Box(house)};
            house.held_=true;
            // What is already falling hangs in the air.
            foreach(var body in house.GetComponentsInChildren<Rigidbody>()){
                if(body.isKinematic)continue;
                h.still.Add((body,body.linearVelocity,body.angularVelocity));
                body.isKinematic=true;
            }
            house.Prepare();Gild(h);holds.Add(h);
            Sling(h);
            if(from!=null)Join(from,h);
            Sound.Lock(holds.Count-1);
        }
        public static Bounds Box(Structure s){
            bool any=false;var box=new Bounds(s.transform.position+Vector3.up,Vector3.one*2);
            foreach(var p in s.parts){
                if(!p||!p.gameObject.activeSelf)continue;
                var b=p.GetComponent<Renderer>().bounds;
                if(any)box.Encapsulate(b);else{box=b;any=true;}
            }
            return box;
        }

        // ---- the blow ----
        // One of them is struck. It is free from this moment, so the blow lands on it as on any other, and
        // the rest follow along the chain. Strength: 1 for a cut or a spear, up to 4 for a meteor.
        public void Trigger(Structure s,Vector3 at,float strength,Vector3 push){
            var first=Of(s);
            if(first==null)return;
            push.y=0;
            if(!Letting){
                Hurry();
                Letting=true;released++;step=0;nextStep=Time.time;
                force=Mathf.Clamp01(Tuning.LockForce+Tuning.LockPerBlow*strength);
                // Outwards from the one that was struck, whichever way the chains were cast.
                var order=new List<Hold>{first};
                for(int i=0;i<order.Count;i++)foreach(var h in holds)
                    if(!order.Contains(h)&&(h.from==order[i]||order[i].from==h))order.Add(h);
                foreach(var h in holds)if(!order.Contains(h))order.Add(h);
                holds.Clear();holds.AddRange(order);
                var size=Vector3.Max(first.box.size,Vector3.one*.1f);var place=at-first.box.center;
                for(int i=0;i<holds.Count;i++){
                    var h=holds[i];
                    h.spot=h.box.center+new Vector3(place.x/size.x*h.box.size.x,place.y/size.y*h.box.size.y,place.z/size.z*h.box.size.z);
                    // Each falls towards the next; the last goes on the way they were going.
                    h.way=i+1<holds.Count?holds[i+1].box.center-h.box.center:i>0?holds[i-1].way:push;
                    h.way.y=0;h.way=h.way.sqrMagnitude>.01f?h.way.normalized:Vector3.forward;
                }
                root.run.Watch(holds.ConvertAll(h=>h.house));
            }else{holds.Remove(first);holds.Insert(0,first);}
            first.struck=true;Free(first);
        }
        void Next(){
            var h=holds[0];holds.RemoveAt(0);
            Strip(h);
            foreach(var g in h.chains)if(g){
                if(g.TryGetComponent<Cast>(out var c)){Destroy(c.own);Destroy(c);}
                g.GetComponent<Renderer>().sharedMaterial=new Material(chain);bursting.Add((g,Time.time));}
            if(h.house){
                Dust.Spark(h.box,force);
                var hung=h.still.ConvertAll(x=>x.body);
                Free(h);
                var s=h.house;
                s.Open();s.Hit();
                // The foot goes on the side it falls to, so that the whole house comes down.
                s.Undercut(h.way,force,true);
                if(!h.struck){
                    var near=s.Nearest(h.spot);
                    if(near)s.Burst(near.GetComponent<Collider>().ClosestPoint(h.spot),root.real?4.5f*Mason.metre:1.8f,h.way,3+4*force);
                }
                pulls.Add(new Pull{house=s,way=h.way*(1.5f+3*force),until=Time.time+1.6f});
                foreach(var body in hung)if(body&&!body.isKinematic)body.linearVelocity+=h.way*(1+3*force);
                root.run.StillWatch();
            }
            Sound.Note(step);Sound.Unlock(true);
            root.meteors.Quake(.35f+.5f*force);
            step++;nextStep=Time.time+Tuning.LockStep;
            if(!Active){Letting=false;Shader.SetGlobalFloat(blowCountId,0);}
        }
        void FixedUpdate(){
            for(int i=pulls.Count-1;i>=0;i--){
                var p=pulls[i];
                if(!p.house||Time.time>p.until){pulls.RemoveAt(i);continue;}
                if(p.house.Held)continue;
                foreach(var c in p.house.chunks)if(c&&c.body&&!c.body.isKinematic)c.body.linearVelocity+=p.way*Time.fixedDeltaTime;
            }
        }
        void Update(){
            for(int i=bursting.Count-1;i>=0;i--){
                var (g,from)=bursting[i];float k=(Time.time-from)/.9f;
                if(!g){bursting.RemoveAt(i);continue;}
                var look=g.GetComponent<Renderer>();
                if(k>=1){Destroy(look.sharedMaterial);Drop(g);bursting.RemoveAt(i);}else look.sharedMaterial.SetFloat(burstId,k);
            }
            if(next.Count>0&&Time.time>=nextCast){nextCast=Time.time+Tuning.LockCast;Reach();}
            if(!Active)return;
            if(Letting&&Time.time>=nextStep){Next();if(!Active)return;}
            // Redder while they go: the blow is on its way.
            float hot=Letting?1:0;
            gilt.SetFloat(hotId,hot);chain.SetFloat(hotId,hot);
            gilt.SetFloat(growId,(Time.time-born)/.5f);chain.SetFloat(growId,1e5f);
            int count=0;wide=1;bool warmed=false;
            foreach(var h in holds){
                wide=Mathf.Max(wide,h.box.size.y);
                if(h.house){
                    // Their walls and floors are got ready while they wait, one house after another.
                    if(!warmed&&h.house.Closed)warmed=!h.house.Warm(6);
                    if(h.seen!=h.house.parts.Count&&h.house.Held)Gild(h);
                }
                if(Letting&&count<blows.Length)blows[count++]=new Vector4(h.spot.x,h.spot.y,h.spot.z,h.box.size.y*.6f);
            }
            gilt.SetFloat(spanId,wide);
            Shader.SetGlobalVectorArray(blowsId,blows);Shader.SetGlobalFloat(blowCountId,count);
            // Chains that have just been cast run out from the building.
            foreach(var h in holds)foreach(var g in h.chains){
                if(!g||!g.TryGetComponent<Cast>(out var c))continue;
                float run=(Time.time-c.born)/.3f;
                if(run>=1){g.GetComponent<Renderer>().sharedMaterial=chain;Destroy(c.own);Destroy(c);}
                else{c.own.SetFloat(growId,c.length*run*run);c.own.SetFloat(hotId,hot);}
            }
        }
        sealed class Cast : MonoBehaviour {public float born,length;public Material own;}

        // ---- how it looks ----
        void Gild(Hold h){
            h.seen=h.house.parts.Count;
            foreach(var r in h.house.GetComponentsInChildren<MeshRenderer>()){
                if(r.name is "Railings" or "Crumbs" or "Charge" or "Gilt")continue;
                var worn=r.sharedMaterials;
                if(System.Array.IndexOf(worn,gilt)>=0)continue;
                var mesh=r.GetComponent<MeshFilter>()?.sharedMesh;
                if(!mesh)continue;
                if(mesh.subMeshCount>=worn.Length&&mesh.subMeshCount>1){
                    // A cut piece has two skins: both are covered by a copy.
                    var g=new GameObject("Gilt"){layer=2};g.transform.SetParent(r.transform,false);
                    g.AddComponent<MeshFilter>().sharedMesh=mesh;
                    var look=g.AddComponent<MeshRenderer>();look.sharedMaterials=new[]{gilt,gilt};look.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                    h.extra.Add(g);
                    continue;
                }
                var more=new Material[worn.Length+1];worn.CopyTo(more,0);more[^1]=gilt;
                r.sharedMaterials=more;h.gilt.Add(r);
            }
        }
        void Strip(Hold h){
            foreach(var r in h.gilt){
                if(!r)continue;
                var worn=new List<Material>(r.sharedMaterials);worn.Remove(gilt);r.sharedMaterials=worn.ToArray();
            }
            foreach(var g in h.extra)if(g){g.transform.SetParent(null);Destroy(g);}
            h.gilt.Clear();h.extra.Clear();
        }
        void Hang(Hold h,List<Vector3> path,float link,float tail){
            var mesh=Links(path,link,tail,out float length);
            var g=new GameObject("Time chain"){layer=2};g.transform.SetParent(root.World,false);
            g.AddComponent<MeshFilter>().sharedMesh=mesh;
            var c=g.AddComponent<Cast>();c.born=Time.time;c.length=length;c.own=new Material(chain);c.own.SetFloat(growId,0);
            g.AddComponent<MeshRenderer>().sharedMaterial=c.own;
            h.chains.Add(g);
        }
        static float Link(Bounds b)=>Mathf.Clamp(Mathf.Min(b.size.y,b.size.x+b.size.z)*.075f,.34f,1.7f);
        // Two chains are slung round it.
        void Sling(Hold h){
            var b=h.box;float link=Link(b);
            var e=b.extents+Vector3.one*link*.3f;
            for(int k=0;k<2;k++){
                float y=k==0?-.05f:.28f,tilt=k==0?.16f:-.14f;
                var loop=new List<Vector3>();
                for(int i=0;i<=4;i++){
                    float x=i%4==0||i%4==3?-1:1,z=i%4<2?-1:1;
                    loop.Add(b.center+new Vector3(x*e.x,b.size.y*(y+tilt*(x+z)*.5f),z*e.z));
                }
                Hang(h,loop,link,0);
            }
        }
        // And two run from roof to roof, in a bow over whatever lies between.
        void Join(Hold a,Hold b){
            float link=Mathf.Max(Link(a.box),Link(b.box))*1.25f;
            for(int k=-1;k<=1;k+=2){
                Vector3 p=new(a.box.center.x,a.box.max.y,a.box.center.z),q=new(b.box.center.x,b.box.max.y,b.box.center.z);
                var side=Vector3.Cross(Vector3.up,q-p).normalized*link*1.1f*k;
                float rise=Mathf.Max(link*2,Vector3.Distance(p,q)*.16f);
                var path=new List<Vector3>();
                for(int i=0;i<=14;i++){float f=i/14f;path.Add(Vector3.Lerp(p,q,f)+side+Vector3.up*(rise*4*f*(1-f)));}
                Hang(a,path,link,0);   // they burst with the first, towards the next
            }
        }
        static Mesh Made(string name,List<Vector3> v,List<Vector4> at,List<Vector4> fade,List<int> order){
            var mesh=new Mesh{name=name,indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
            mesh.SetVertices(v);mesh.SetUVs(0,at);mesh.SetUVs(1,fade);mesh.SetTriangles(order,0);mesh.RecalculateNormals();mesh.RecalculateBounds();
            var b=mesh.bounds;b.Expand(4);mesh.bounds=b;
            return mesh;
        }
        // Links along a line, every other one turned a quarter round. Each knows its own middle and how far along it is.
        static Mesh Links(List<Vector3> path,float link,float tail,out float length){
            var v=new List<Vector3>();var at=new List<Vector4>();var fade=new List<Vector4>();var order=new List<int>();
            length=0;for(int i=1;i<path.Count;i++)length+=Vector3.Distance(path[i-1],path[i]);
            const int round=12,tube=5;
            float step=link*.68f,thick=link*.115f;int n=0,leg=1;float start=0;
            for(float s=step/2;s<length&&n<400;s+=step,n++){
                while(leg<path.Count-1&&s>start+Vector3.Distance(path[leg-1],path[leg])){start+=Vector3.Distance(path[leg-1],path[leg]);leg++;}
                var way=(path[leg]-path[leg-1]).normalized;
                var mid=path[leg-1]+way*(s-start);
                var side=Vector3.Cross(way,Mathf.Abs(way.y)>.9f?Vector3.right:Vector3.up).normalized;
                if(n%2==1)side=Vector3.Cross(way,side);
                var lift=Vector3.Cross(way,side);
                float small=tail>0?Mathf.Clamp01((length-s)/tail):1;
                int from=v.Count;
                for(int i=0;i<round;i++){
                    // A ring drawn out along the chain.
                    float a=i*Mathf.PI*2/round,ca=Mathf.Cos(a),sa=Mathf.Sin(a);
                    var ring=way*(ca*link*.27f+Mathf.Sign(ca)*(Mathf.Abs(ca)>.01f?link*.17f:0))+side*sa*link*.27f;
                    var outward=(way*ca+side*sa).normalized;
                    for(int j=0;j<tube;j++){
                        float b=j*Mathf.PI*2/tube;
                        v.Add(mid+(ring+(outward*Mathf.Cos(b)+lift*Mathf.Sin(b))*thick)*small);
                        at.Add(new Vector4(mid.x,mid.y,mid.z,s));fade.Add(new Vector4(Random.value,Random.value,Random.value,small));
                        int i2=(i+1)%round,j2=(j+1)%tube;
                        int p=from+i*tube+j,q=from+i2*tube+j,r=from+i2*tube+j2,t=from+i*tube+j2;
                        order.Add(p);order.Add(q);order.Add(r);order.Add(p);order.Add(r);order.Add(t);
                    }
                }
                // One throw for the whole link.
                var throw_=fade[from];for(int i=from;i<v.Count;i++)fade[i]=throw_;
            }
            if(v.Count==0){v.Add(path[0]);at.Add(default);fade.Add(default);}
            return Made("Chain",v,at,fade,order);
        }
    }
}
