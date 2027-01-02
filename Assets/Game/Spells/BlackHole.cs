using System.Collections.Generic;
using UnityEngine;

namespace RuneSmash.Game {
    // A small black hole. It opens over its mark, tears loose what stands within its reach, nearest first,
    // draws it in and closes again. Beyond its reach it pulls at nothing.
    public sealed class BlackHoles : MonoBehaviour {
        sealed class Morsel {public Transform t;public Vector3 from,size;public float born;public bool own;}
        GameRoot root;
        GameObject g;
        Material look;
        static Mesh pane;
        readonly List<Morsel> falling=new();
        readonly List<Structure> ahead=new();
        readonly HashSet<Rigidbody> drawn=new();
        readonly List<(Part p,Vector3 at,float d)> grip=new();
        static readonly Collider[] near=new Collider[4096];
        static readonly int holeId=Shader.PropertyToID("_Hole"), sizeId=Shader.PropertyToID("_Size"), showId=Shader.PropertyToID("_Show"), axisId=Shader.PropertyToID("_Axis");
        public Vector3 centre, axis;
        public float reach;                // nothing beyond this is touched
        public int eaten, torn;
        float u, core, born, nextTear, nextDust;
        public bool Active=>g;
        float Age=>Time.time-born;
        float Whole=>Tuning.HoleGrow+Tuning.HoleHold;
        // 0 closed, 1 fully open.
        public float Open=>!g?0:Age<Tuning.HoleGrow?1-Mathf.Pow(1-Age/Tuning.HoleGrow,3):Age<Whole?1:Mathf.Clamp01(1-(Age-Whole)/Tuning.HoleShut);
        public float Loud=>Open;
        public float Width=>core*5;        // what is seen of it, for the camera
        // How far its grip has got by now.
        float Front=>reach*Mathf.Lerp(.2f,1,Mathf.Clamp01((Age-Tuning.HoleGrow*.5f)/(Tuning.HoleHold*.75f)));
        void Awake(){root=GetComponent<GameRoot>();Shader.SetGlobalVector(holeId,Vector4.zero);}
        void OnDestroy(){Clear();}
        public void Clear(){
            foreach(var m in falling)if(m.t)Gone(m);
            falling.Clear();ahead.Clear();
            if(g)Destroy(g);g=null;
            if(look)Destroy(look);look=null;
            Shader.SetGlobalVector(holeId,Vector4.zero);
        }
        public void Call(RaycastHit hit,Transform world,Camera eye){
            Clear();
            u=root.meteors.Unit;core=(root.real?Tuning.HoleCore:Tuning.HoleCoreToy)*u;
            reach=root.real?Tuning.HoleReach*Mason.metre*(root.Tower?u:1):Tuning.HoleReachToy*u;
            centre=hit.point+hit.normal*core*3+Vector3.up*core*3.6f;
            eaten=torn=0;born=Time.time;nextTear=nextDust=0;
            // The disk lies almost edge on to whoever calls it up. After that it keeps its place in the world.
            var back=(eye.transform.position-centre).normalized;
            axis=(Vector3.ProjectOnPlane(eye.transform.up,back).normalized+back*.15f+eye.transform.right*.05f).normalized;
            g=new GameObject("Black hole"){layer=2};g.transform.SetParent(world,false);g.transform.position=centre;
            if(!pane){
                pane=new Mesh{name="Black hole",hideFlags=HideFlags.DontSave,vertices=new[]{new Vector3(-1,-1),new Vector3(1,-1),new Vector3(1,1),new Vector3(-1,1)},triangles=new[]{0,2,1,0,3,2}};
                pane.bounds=new Bounds(default,Vector3.one*40);
            }
            look=new Material(Resources.Load<Shader>("BlackHole")){name="Black hole"};
            look.SetTexture("_Grain",Art.Grain());look.SetVector(axisId,axis);look.SetFloat(sizeId,.001f);
            g.AddComponent<MeshFilter>().sharedMesh=pane;
            var r=g.AddComponent<MeshRenderer>();r.sharedMaterial=look;r.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            int n=Physics.OverlapSphereNonAlloc(centre,reach,near,1,QueryTriggerInteraction.Ignore);
            for(int i=0;i<n;i++)if(near[i].GetComponent<Part>() is {} p&&p.structure&&p.structure.Closed&&!ahead.Contains(p.structure)){p.structure.Prepare();ahead.Add(p.structure);}
            ahead.Sort((a,b)=>(a.transform.position-centre).sqrMagnitude.CompareTo((b.transform.position-centre).sqrMagnitude));
            Sound.Quake();
        }
        void FixedUpdate(){
            if(!g||Age>Whole)return;
            float dt=Time.fixedDeltaTime,open=Open;
            int n=Physics.OverlapSphereNonAlloc(centre,reach,near,1,QueryTriggerInteraction.Ignore);
            bool tear=Time.time>=nextTear&&Age>Tuning.HoleGrow*.5f;
            if(tear){nextTear=Time.time+.08f;grip.Clear();}
            float front=Front,eat=core*3.1f;
            drawn.Clear();
            for(int i=0;i<n;i++){
                var c=near[i];
                if(!c||!c.enabled)continue;
                var body=c.attachedRigidbody;var part=c.GetComponent<Part>();
                // A large piece is in reach long before its middle is.
                if(part&&part.chunk&&part.structure&&(c.ClosestPoint(centre)-centre).sqrMagnitude<core*core*6){
                    bool own=part.structure.bones;   // it has no structure once it is out
                    Take(part.structure.Pluck(part),own);continue;
                }
                if(part&&part.structure){
                    var s=part.structure;
                    if(tear&&(!part.chunk||part.chunk.parts.Count>1)){
                        var at=c.ClosestPoint(centre);float d=Vector3.Distance(at,centre);
                        if(d<front)grip.Add((part,at,d));
                    }
                }
                // Rubble that was left to lie stirs again.
                if(!body&&!part&&c.GetComponentInParent<Shard>() is {} lain&&Vector3.Distance(lain.transform.position,centre)<front&&!lain.GetComponent<Rigidbody>()){
                    body=lain.gameObject.AddComponent<Rigidbody>();body.mass=.3f;body.sleepThreshold=.04f;
                }
                if(!body||body.isKinematic||!drawn.Add(body))continue;
                var to=centre-body.worldCenterOfMass;float far=to.magnitude;
                if(far>reach)continue;
                if(far<eat){Eat(body);continue;}
                // Faster the nearer it gets, and round the middle rather than straight at it.
                float f=1-far/reach;to/=far;
                var round=Vector3.Cross(axis,to);
                var want=to*u*Mathf.Lerp(3.5f,15,f*f)+round*u*6.5f*f;
                body.maxDepenetrationVelocity=3;
                var v=body.linearVelocity-Physics.gravity*dt*open;
                body.linearVelocity=Vector3.MoveTowards(v,want,u*Mathf.Lerp(7,42,f)*open*dt);
            }
            if(!tear||grip.Count==0)return;
            grip.Sort((a,b)=>a.d.CompareTo(b.d));
            int most=Tuning.HoleTears;
            foreach(var (p,at,_) in grip){
                if(most<=0)break;
                var s=p?p.structure:null;
                if(!s)continue;
                // One that hangs in chains is let go, and takes the others with it.
                if(s.Held){root.locks.Trigger(s,at,3,centre-at);if(s.Held)continue;}
                if(s.Closed){if(s.Warm(0)){s.Open();most-=4;}continue;}
                if(s.bones){if(s.Ram(p,at,default,false)){torn++;most--;}}
                else{s.Hit();s.Defer(p,at,(centre-at).normalized*2,1.2f);torn++;most-=6;}
            }
        }
        // It is too close to get away. From here on it is only something to look at.
        void Eat(Rigidbody body){
            if(body.TryGetComponent<Chunk>(out var chunk)){
                bool own=chunk.structure&&chunk.structure.bones;
                foreach(var p in chunk.parts.ToArray())if(p&&p.structure)Take(p.structure.Pluck(p),own);
                return;
            }
            // Charges that nobody has set off and pieces of a rock go in as well.
            bool shard=body.TryGetComponent<Shard>(out var s);
            if(s)Destroy(s);
            Take(body.gameObject,shard);
        }
        void Take(GameObject o,bool own){
            if(!o)return;
            foreach(var c in o.GetComponentsInChildren<Collider>())c.enabled=false;
            if(o.TryGetComponent<Rigidbody>(out var b)){b.isKinematic=true;Destroy(b);}
            o.transform.SetParent(g.transform.parent,true);
            falling.Add(new Morsel{t=o.transform,from=o.transform.position-centre,size=o.transform.localScale,born=Time.time,own=own});
            eaten++;
        }
        static void Gone(Morsel m){
            if(m.own)foreach(var f in m.t.GetComponentsInChildren<MeshFilter>())if(f.name!="Charge")Destroy(f.sharedMesh);
            if(m.own)foreach(var hull in m.t.GetComponentsInChildren<MeshCollider>(true))Destroy(hull.sharedMesh);
            Destroy(m.t.gameObject);
        }
        void Update(){
            if(!g)return;
            foreach(var s in ahead)if(s&&s.Closed&&!s.Warm(7))break;
            for(int i=falling.Count-1;i>=0;i--){
                var m=falling[i];
                if(!m.t){falling.RemoveAt(i);continue;}
                float k=(Time.time-m.born)/.55f;
                if(k>=1){Gone(m);falling.RemoveAt(i);continue;}
                m.t.position=centre+Quaternion.AngleAxis(230*k*k,axis)*m.from*Mathf.Pow(1-k,1.2f);
                m.t.localScale=m.size*Mathf.Pow(1-k,.8f);
                m.t.Rotate(axis,300*Time.deltaTime,Space.World);
            }
            if(Age>Whole+Tuning.HoleShut){
                Dust.Pop(centre,core*1.6f);Sound.Unlock(true);root.meteors.Quake(.8f);
                Clear();return;
            }
            float open=Open;
            look.SetFloat(sizeId,Mathf.Max(.001f,core*open));look.SetFloat(showId,open);
            Shader.SetGlobalVector(holeId,new Vector4(centre.x,centre.y,centre.z,core*open));
            root.meteors.Quake(.22f*open);
            if(Time.time>nextDust&&Age<Whole-.8f){nextDust=Time.time+.14f;Dust.Draw(centre,Front,axis,core,5);}
        }
    }
}
