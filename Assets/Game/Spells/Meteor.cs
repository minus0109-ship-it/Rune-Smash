using System.Collections.Generic;
using UnityEngine;

namespace RuneSmash.Game {
    // A great rock that comes down slowly and does not stop at the wall it strikes. It pushes on through
    // the building and on into the next ones, taking along what it breaks, and pays for every piece with
    // some of its speed and its crust, until it lies smoking in the furrow it dug.
    public sealed class Meteors : MonoBehaviour {
        readonly List<Meteor> live=new();
        GameRoot root;
        public GameRoot Root=>root;
        public int landed;
        // Still on its way or ploughing. One that lies still keeps nobody waiting.
        public bool Active{get{if(coming.Count>0)return true;foreach(var m in live)if(m&&m.state!=Meteor.State.Lying)return true;return false;}}
        // The last great one. Those of a shower are counted apart.
        public Meteor Last{get{for(int i=live.Count-1;i>=0;i--)if(live[i]&&!live[i].small)return live[i];return null;}}
        // Spells are as large as the board: 1 where houses are as tall as on the street corner.
        public float Unit=>Radius/2.2f;
        public IEnumerable<(Vector3 at,float r)> Seen(){foreach(var m in live)if(m&&(m.state!=Meteor.State.Lying||m==Last))yield return (m.Eye,m.radius*(m.state==Meteor.State.Lying?1.6f:m.small?2:7));}
        // ---- a shower of small ones ----
        readonly List<(float when,Vector3 to,Vector3 way,float r)> coming=new();
        Transform sky;
        public int Coming=>coming.Count;
        public IEnumerable<Meteor> Small{get{foreach(var m in live)if(m&&m.small)yield return m;}}
        // They come down round the mark in no order, each on a line of its own.
        public void Shower(RaycastHit hit,Transform world,float yaw){
            float u=Unit;sky=world;
            float steep=Random.Range(46f,56f),turn=yaw+(Random.value<.5f?1:-1)*Random.Range(40f,75f),when=Time.time;
            var taken=new List<Vector3>();
            for(int i=0;i<Tuning.ShowerCount;i++){
                // The first goes where it was aimed. The others keep some way off those before them.
                Vector3 to=hit.point;float best=-1;
                if(i>0)for(int k=0;k<5;k++){
                    var q=Random.insideUnitCircle*Tuning.ShowerReach*u;var spot=new Vector3(hit.point.x+q.x,0,hit.point.z+q.y);
                    float d=99;foreach(var t in taken)d=Mathf.Min(d,Vector2.Distance(new Vector2(t.x,t.z),new Vector2(spot.x,spot.z)));
                    if(d>best){best=d;to=spot;}
                }
                taken.Add(to);
                if(i>0)to=Physics.Raycast(to+Vector3.up*300,Vector3.down,out var roof,301,1)?roof.point:to;
                var way=Quaternion.Euler(steep+Random.Range(-13f,13f),turn+Random.Range(-24f,24f),0)*Vector3.forward;
                coming.Add((when,to,way,u*Mathf.Lerp(Tuning.ShowerSmall,Tuning.ShowerLarge,Mathf.Pow(Random.value,1.6f))));
                // Sometimes two nearly at once, sometimes a pause.
                when+=Tuning.ShowerTime/Tuning.ShowerCount*(Random.value<.35f?Random.Range(.1f,.4f):Random.Range(.8f,1.9f));
            }
        }
        void Rain(){
            for(int i=coming.Count-1;i>=0;i--){
                var (when,to,way,r)=coming[i];
                if(Time.time<when)continue;
                coming.RemoveAt(i);
                float fast=Tuning.ShowerSpeed*Unit*Random.Range(.85f,1.25f);
                var g=new GameObject("Small meteor");g.transform.SetParent(sky,false);
                var m=g.AddComponent<Meteor>();m.small=true;m.Begin(this,to,way,r,fast*Tuning.ShowerFall,fast);
                int lying=0;for(int k=live.Count-1;k>=0;k--)if(live[k]&&live[k].small&&++lying>36){Destroy(live[k].gameObject);live.RemoveAt(k);}
                live.Add(m);
            }
        }
        static readonly string key=(Application.isEditor?"qa.":"")+"game.still";
        public static bool Steady {get; private set;}   // the picture is never thrown about
        public static void Toggle(){Steady=!Steady;PlayerPrefs.SetInt(key,Steady?1:0);PlayerPrefs.Save();}
        void Awake(){root=GetComponent<GameRoot>();Steady=PlayerPrefs.GetInt(key,0)!=0;}
        public void Clear(){
            foreach(var m in live)if(m)Destroy(m.gameObject);
            live.Clear();coming.Clear();Sound.Rumble(0);Shader.SetGlobalVector("_Ember",Vector4.zero);
        }
        public float Radius=>root.real?Mason.metre*(root.Tower?Tuning.MeteorTower:Tuning.MeteorStreet):Tuning.MeteorToy;
        public Meteor Call(RaycastHit hit,Transform world,float yaw){
            float r=Radius,far=r*Tuning.MeteorSpeed*Tuning.MeteorFall;
            var way=Way(hit.point,yaw,r,far,hit.collider.GetComponent<Part>() is {} p?p.structure:null);
            var g=new GameObject("Meteor");g.transform.SetParent(world,false);
            var m=g.AddComponent<Meteor>();m.Begin(this,hit.point,way,r,far);
            live.RemoveAll(x=>!x);
            // Two old ones may lie about, the rest makes room.
            int old=0;for(int i=live.Count-1;i>=0;i--)if(!live[i].small&&++old>2){Destroy(live[i].gameObject);live.RemoveAt(i);}
            live.Add(m);
            return m;
        }
        // It crosses the picture from one side and away from the eye, on the first line that is open to the sky.
        Vector3 Way(Vector3 to,float yaw,float r,float far,Structure aim){
            Vector3 first=default,best=default;int most=-1;
            foreach(float steep in new[]{34f,44f,56f,68f}){
            foreach(float turn in new[]{58f,-58f,80f,-80f,30f,-30f,105f,-105f,0f}){
                var way=Quaternion.Euler(steep,yaw+turn,0)*Vector3.forward;
                if(first==default)first=way;
                if(Physics.SphereCast(to-way*r*1.3f,r*.85f,-way,out _,far,1,QueryTriggerInteraction.Ignore))continue;
                // Of the lines that are open, the one with the most houses behind the first.
                int n=Behind(to,way,r);
                if(n>most){most=n;best=way;}
            }
            if(most>=0)return best;
            }
            return first;
        }
        int Behind(Vector3 to,Vector3 way,float r){
            var go=new Vector2(way.x,way.z).normalized;int n=0;
            foreach(var s in root.structures){
                var plot=s.Plot();
                for(float d=0;d<r*11;d+=r){var q=new Vector2(to.x,to.z)+go*d;if(plot.Contains(q)){n++;break;}}
            }
            return n;
        }
        float shake,glow;
        public void Quake(float much)=>shake=Mathf.Max(shake,much);
        // How far the picture is thrown about, as a share of the distance it is seen from.
        public Vector2 Shake{get{
            if(Steady||shake<.01f)return default;
            float t=Time.time*23;
            return new Vector2(Mathf.PerlinNoise(t,.3f)-.5f,Mathf.PerlinNoise(.7f,t)-.5f)*(shake*shake*.011f);
        }}
        void Update(){
            shake=Mathf.MoveTowards(shake,0,Time.deltaTime*.75f);
            Rain();
            Meteor hot=null;float loud=root.holes.Loud*.8f;
            foreach(var m in live){
                if(!m)continue;
                loud=Mathf.Max(loud,m.Loud*(m.small?.35f:1));
                // Many small ones would make the light jump about.
                if(m.small)continue;
                if(!hot||m.heat>hot.heat)hot=m;
            }
            Sound.Rumble(loud);
            // What it lights up around it.
            glow=hot?Mathf.Clamp01(hot.heat)*(.88f+.12f*Mathf.PerlinNoise(Time.time*9,0)):0;
            Shader.SetGlobalVector("_Ember",hot?new Vector4(hot.Eye.x,hot.Eye.y,hot.Eye.z,glow):Vector4.zero);
            Shader.SetGlobalFloat("_EmberReach",hot?hot.radius*1.7f:1);
        }
        void OnDestroy(){Shader.SetGlobalVector("_Ember",Vector4.zero);}
    }

    public sealed class Meteor : MonoBehaviour {
        public enum State { Falling, Ploughing, Lying }
        public State state;
        public bool small;                // one of a shower
        public float radius, heat=1;      // heat: 1 white-hot in the cracks, 0 cold
        public Vector3 velocity;
        public int broken, pushed;        // pieces crushed, and pieces torn loose and carried along
        public float path;                // how far it went from the first wall to where it lies
        public Vector3 Eye=>transform.position;
        public int Crust=>crust.Count;
        public float Loud=>state==State.Falling?Mathf.Lerp(.15f,1,Mathf.Clamp01(age/Tuning.MeteorFall)):state==State.Ploughing?Mathf.Clamp01(.35f+velocity.magnitude/Mathf.Max(.1f,speed)):0;
        Meteors owner;
        Trail trail;
        Rigidbody body;
        SphereCollider ball;
        Material hot, shed;              // the rock, and what has come off it
        float speed, weight, age, nextPuff, nextLook, floor;
        int whole;                        // pieces of crust it began with
        bool grounded;
        Vector3 spin, furrow;
        readonly List<Transform> crust=new(), core=new();
        readonly List<Structure> ahead=new();
        readonly HashSet<Rigidbody> own=new();
        readonly List<Mesh> made=new();
        static readonly Collider[] near=new Collider[2048];
        static readonly int heatId=Shader.PropertyToID("_Heat"), wayId=Shader.PropertyToID("_Way"), sizeId=Shader.PropertyToID("_Size");

        internal void Begin(Meteors by,Vector3 to,Vector3 way,float r,float far,float fast=0){
            owner=by;radius=r;speed=fast>0?fast:r*Tuning.MeteorSpeed;velocity=way*speed;
            transform.position=to-way*far;
            float metre=Mason.metre>0?Mason.metre:.4f,real=r/metre;
            weight=4.19f*real*real*real*27;   // kN
            spin=Random.onUnitSphere*16;
            body=gameObject.AddComponent<Rigidbody>();body.isKinematic=true;body.interpolation=RigidbodyInterpolation.Interpolate;
            ball=gameObject.AddComponent<SphereCollider>();ball.radius=r*.88f;
            hot=new Material(Resources.Load<Shader>("PhotoMeteor")){name="Meteor"};
            hot.SetTexture("_Grain",Art.Grain());hot.SetFloat(sizeId,r);hot.SetVector(wayId,way);hot.SetFloat(heatId,heat);
            shed=new Material(hot){name="Meteor piece"};shed.SetVector(wayId,Vector4.zero);shed.SetFloat(heatId,cooling);
            Shape();
            if(small){
                // Fire that turns to dark smoke, on along the line until it strikes.
                Vector3 from=transform.position,go=velocity;
                trail=Trail.Lay(transform.parent,t=>from+go*t,far/speed*1.25f,30,r*.8f,r*1.5f,1.7f,new Color(.36f,.34f,.33f,.8f),1.5f);
            }
            // What it will hit gets its walls and floors ready while it falls.
            foreach(var hit in Physics.SphereCastAll(transform.position,r*1.25f,way,far+r*4,1))
                if(hit.collider.GetComponent<Part>() is {} p&&p.structure&&p.structure.Closed&&!ahead.Contains(p.structure)){p.structure.Prepare();ahead.Add(p.structure);}
            Physics.SyncTransforms();
        }

        // ---- the rock ----
        // A core in a crust of pieces that fit together, all cut from one lumpy ball.
        void Shape(){
            float seed=Random.value*40;
            // Lumpy, with the thumbprints that the air melts into a rock.
            float Lump(Vector3 n){
                float a=Mathf.PerlinNoise(n.x*1.3f+seed,n.y*1.3f+n.z*.9f+seed),b=Mathf.PerlinNoise(n.z*1.7f+seed,n.x*1.1f-n.y*1.5f+9);
                float c=Mathf.PerlinNoise(n.x*3.7f+n.z*2+seed,n.y*3.9f+seed),d=Mathf.PerlinNoise(n.y*7.1f+seed,n.z*6.7f+n.x*4+seed);
                return .76f+.26f*a+.2f*b-.2f*Mathf.Abs(c-.5f)*2*.6f+.07f*d;
            }
            Ball(small?3:4,out var points,out var faces);
            void Cut(int seeds,float outer,float inner,List<Transform> to,string name,float gap){
                var at=new Vector3[seeds];
                for(int i=0;i<seeds;i++){
                    float y=1-2*(i+.5f)/seeds,a=i*2.39996f+seed,s=Mathf.Sqrt(1-y*y);
                    at[i]=(new Vector3(Mathf.Cos(a)*s,y,Mathf.Sin(a)*s)+Random.insideUnitSphere*.28f).normalized*Random.Range(.96f,1.04f);
                }
                var mine=new List<int>[seeds];for(int i=0;i<seeds;i++)mine[i]=new List<int>();
                for(int f=0;f<faces.Count;f+=3){
                    var mid=(points[faces[f]]+points[faces[f+1]]+points[faces[f+2]])/3;int best=0;float most=-9;
                    for(int i=0;i<seeds;i++){float d=Vector3.Dot(mid,at[i]);if(d>most){most=d;best=i;}}
                    for(int k=0;k<3;k++)mine[best].Add(faces[f+k]);
                }
                foreach(var list in mine){
                    if(list.Count<9)continue;
                    var v=new List<Vector3>();var look=new List<Vector4>();var order=new List<int>();
                    Vector3 centre=default;foreach(int i in list)centre+=points[i]*(radius*Lump(points[i])*(outer+inner)/2)/list.Count;
                    Vector3 Out(int i)=>points[i]*(radius*Lump(points[i])*outer);
                    Vector3 In(int i)=>points[i]*(radius*inner*(.93f+.14f*Lump(points[i]*2)));
                    void Tri(Vector3 a,Vector3 b,Vector3 c,float inside){
                        foreach(var p in new[]{a,b,c}){order.Add(v.Count);look.Add(new Vector4(p.x,p.y,p.z,inside)/1);v.Add((p-centre)*gap);}
                    }
                    var edges=new HashSet<(int,int)>();
                    for(int f=0;f<list.Count;f+=3)for(int k=0;k<3;k++)edges.Add((list[f+k],list[f+(k+1)%3]));
                    for(int f=0;f<list.Count;f+=3){
                        int a=list[f],b=list[f+1],c=list[f+2];
                        Tri(Out(a),Out(b),Out(c),0);
                        if(inner>.01f)Tri(In(a),In(c),In(b),1);
                    }
                    foreach(var (a,b) in edges){
                        if(edges.Contains((b,a)))continue;
                        Tri(Out(a),In(a),Out(b),1);if(inner>.01f)Tri(Out(b),In(a),In(b),1);
                    }
                    var mesh=new Mesh{name=name};mesh.SetVertices(v);mesh.SetUVs(0,look);mesh.SetTriangles(order,0);mesh.RecalculateNormals();mesh.RecalculateBounds();made.Add(mesh);
                    var g=new GameObject(name);g.transform.SetParent(transform,false);g.transform.localPosition=centre;
                    g.AddComponent<MeshFilter>().sharedMesh=mesh;g.AddComponent<MeshRenderer>().sharedMaterial=hot;
                    to.Add(g.transform);
                }
            }
            Cut(small?10:34,1,.66f,crust,"Crust",.972f);
            Cut(small?3:9,.69f,0,core,"Core",.985f);
            whole=crust.Count;
        }
        // A ball of even triangles, wound outwards.
        static void Ball(int fine,out List<Vector3> points,out List<int> faces){
            float t=(1+Mathf.Sqrt(5))/2;
            var p=new List<Vector3>();
            foreach(var v in new[]{new Vector3(-1,t,0),new(1,t,0),new(-1,-t,0),new(1,-t,0),new(0,-1,t),new(0,1,t),new(0,-1,-t),new(0,1,-t),new(t,0,-1),new(t,0,1),new(-t,0,-1),new(-t,0,1)})p.Add(v.normalized);
            var f=new List<int>{0,11,5,0,5,1,0,1,7,0,7,10,0,10,11,1,5,9,5,11,4,11,10,2,10,7,6,7,1,8,3,9,4,3,4,2,3,2,6,3,6,8,3,8,9,4,9,5,2,4,11,6,2,10,8,6,7,9,8,1};
            for(int n=0;n<fine-1;n++){
                var mid=new Dictionary<(int,int),int>();var next=new List<int>();
                int Mid(int a,int b){
                    var key=a<b?(a,b):(b,a);
                    if(mid.TryGetValue(key,out int i))return i;
                    p.Add((p[a]+p[b]).normalized);return mid[key]=p.Count-1;
                }
                for(int i=0;i<f.Count;i+=3){
                    int a=f[i],b=f[i+1],c=f[i+2],x=Mid(a,b),y=Mid(b,c),z=Mid(c,a);
                    next.AddRange(new[]{a,x,z,b,y,x,c,z,y,x,y,z});
                }
                f=next;
            }
            for(int i=0;i<f.Count;i+=3)if(Vector3.Dot(Vector3.Cross(p[f[i+1]]-p[f[i]],p[f[i+2]]-p[f[i]]),p[f[i]])<0)(f[i+1],f[i+2])=(f[i+2],f[i+1]);
            points=p;faces=f;
        }

        // ---- on its way ----
        void FixedUpdate(){
            float dt=Time.fixedDeltaTime;age+=dt;
            if(state==State.Lying)return;
            var at=body.position;
            Plough(at,dt);
            if(state==State.Ploughing){
                path+=velocity.magnitude*dt;
                Ground(at,dt);
                if(grounded&&velocity.magnitude<speed*.1f||path>radius*40){Settle();return;}
            }else if(age>Tuning.MeteorFall*3){Destroy(gameObject);return;}
            at+=velocity*dt;
            if(grounded)at.y=Mathf.Lerp(at.y,floor+radius*.5f,dt*5);
            body.MovePosition(at);
            body.MoveRotation(Quaternion.Euler(spin*dt*(state==State.Falling?1:1.6f*velocity.magnitude/speed))*body.rotation);
        }
        // Everything within its reach gives way, and is paid for.
        void Plough(Vector3 at,float dt){
            float reach=radius*1.04f;
            int n=Physics.OverlapSphereNonAlloc(at+velocity*dt,reach,near,1,QueryTriggerInteraction.Ignore);
            // A house nobody had touched shows what it is made of, and is looked at again.
            bool opened=false;
            for(int i=0;i<n;i++)if(near[i]&&near[i].enabled&&near[i].GetComponent<Part>() is {} p&&p.structure&&p.structure.Closed)opened|=p.structure.Open();
            if(opened)n=Physics.OverlapSphereNonAlloc(at+velocity*dt,reach,near,1,QueryTriggerInteraction.Ignore);
            float cost=0;Vector3 met=default;int count=0;
            bool low=state==State.Falling&&n>0&&Under(at,out float top)&&at.y-radius*.8f<top;
            for(int i=0;i<n;i++){
                var c=near[i];
                if(!c||c==ball)continue;
                var part=c.GetComponent<Part>();
                var rigid=c.attachedRigidbody;
                // Rubble that was left to lie can be pushed again.
                if(!rigid&&!part&&c.GetComponent<Shard>()){
                    rigid=c.gameObject.AddComponent<Rigidbody>();rigid.mass=.3f;rigid.sleepThreshold=.04f;
                }
                // Struck, a chained house takes the others with it.
                if(part&&part.structure&&part.structure.Held)owner.Root.locks.Trigger(part.structure,c.ClosestPoint(at),4,velocity);
                if(part&&part.structure&&(!part.chunk||part.chunk.parts.Count>1)){
                    var touch=c.ClosestPoint(at);
                    float deep=radius-Vector3.Distance(touch,at);
                    // Struck squarely it breaks up; at the rim it is torn out of its joints and shouldered aside.
                    var side=part.Centre-at;side-=velocity.normalized*Vector3.Dot(side,velocity.normalized);
                    bool crush=deep>radius*.3f||part.Flat||!part.structure.bones;
                    var push=velocity*.75f+side.normalized*velocity.magnitude*.45f;
                    if(!part.structure.Ram(part,touch,push,crush))continue;
                    if(crush)broken++;else pushed++;
                    cost+=part.structure.bones?part.weight+part.burden:part.mass/Tuning.MeteorToyMass*weight;
                    met+=touch;count++;
                }else if(rigid&&!rigid.isKinematic&&!own.Contains(rigid)){
                    // What is loose already rides along in front or is thrown out to the side.
                    var away=rigid.worldCenterOfMass-at;
                    float along=Vector3.Dot(away,velocity.normalized);
                    if(along<-radius*.35f)continue;
                    var aside=away-velocity.normalized*along;
                    var go=velocity*.95f+aside.normalized*velocity.magnitude*.4f*Mathf.Clamp01(aside.magnitude/radius*1.4f);
                    rigid.maxDepenetrationVelocity=3;
                    rigid.linearVelocity=Vector3.MoveTowards(rigid.linearVelocity,go,velocity.magnitude*9*dt*Mathf.Clamp(2/Mathf.Max(.2f,rigid.mass),.1f,2));
                }else if(!rigid&&!part&&low&&state==State.Falling)Strike(at);
            }
            if(count==0)return;
            if(state==State.Falling)Strike(met/count);
            velocity*=weight/(weight+cost*Tuning.MeteorDrag);
            owner.Quake(Mathf.Clamp01(.3f+cost/weight*6)*(small?.3f:.7f));
            Shed(met/count);
        }
        void Strike(Vector3 at){
            state=State.Ploughing;
            if(trail)trail.Stop();
            if(small)Sound.Pop(Random.Range(.6f,.9f),.95f);else Sound.Boom();
            owner.Quake(small?.42f:.9f);
            Dust.Impact(at,-velocity.normalized,radius*(small?1.25f:.8f),false,small);
        }
        // The more of its speed is gone, the more of its crust is off.
        void Shed(Vector3 at){
            int keep=Mathf.CeilToInt(whole*Mathf.Lerp(.55f,1,velocity.magnitude/speed));
            int most=3;
            while(crust.Count>keep&&most-->0){
                // What faces the blow goes first.
                int best=0;float close=float.MaxValue;
                for(int i=0;i<crust.Count;i++){float d=(crust[i].position-at).sqrMagnitude*Random.Range(.6f,1.4f);if(d<close){close=d;best=i;}}
                var t=crust[best];crust.RemoveAt(best);
                var away=(t.position-transform.position).normalized;
                Loose(t,velocity*Random.Range(.5f,.9f)+(away-velocity.normalized*Vector3.Dot(away,velocity.normalized)*.7f)*velocity.magnitude*Random.Range(.25f,.6f)+Vector3.up*Random.Range(0,1.4f));
                if(Random.value<.6f)Dust.Hit(t.position,5,1.5f);
            }
        }
        Rigidbody Loose(Transform t,Vector3 go){
            t.SetParent(transform.parent,true);t.name="Meteor piece";
            var hull=t.gameObject.AddComponent<MeshCollider>();hull.sharedMesh=t.GetComponent<MeshFilter>().sharedMesh;hull.convex=true;
            if(ball)Physics.IgnoreCollision(hull,ball);
            var b=t.gameObject.AddComponent<Rigidbody>();b.mass=Mathf.Clamp(.25f*radius,.3f,2);b.maxDepenetrationVelocity=2;
            b.linearVelocity=go;b.angularVelocity=Random.insideUnitSphere*3;
            t.GetComponent<Renderer>().sharedMaterial=shed;
            own.Add(b);pieces.Add(t.gameObject);
            return b;
        }
        readonly List<GameObject> pieces=new();
        float cooling=.66f;
        bool Under(Vector3 at,out float y){
            y=0;bool found=false;
            foreach(var hit in Physics.RaycastAll(at+Vector3.up*radius,Vector3.down,radius*4,1,QueryTriggerInteraction.Ignore)){
                if(hit.rigidbody&&hit.rigidbody.name!="Slab"||found&&hit.point.y<=y||hit.collider.GetComponent<Part>()||hit.collider.GetComponent<Shard>()||hit.collider.GetComponentInParent<Meteor>())continue;
                y=hit.point.y;found=true;
            }
            return found;
        }
        void Ground(Vector3 at,float dt){
            // Its weight carries it down through the floors even when its way is spent.
            if(!grounded){
                velocity.y=Mathf.Max(velocity.y+Physics.gravity.y*.3f*dt,-speed*.62f);
                if(!Under(at,out floor)||at.y-radius*.72f>floor)return;
                grounded=true;furrow=at;
                float fall=-velocity.y,going=velocity.magnitude;
                // It turns along the street and rolls on into whatever stands there.
                velocity.y=0;velocity=velocity.normalized*going*.94f;
                if(!small){Sound.Boom();Sound.Quake();owner.Quake(1);}
                owner.landed++;
                var foot=new Vector3(at.x,floor,at.z);
                Dust.Impact(foot,Vector3.up,radius,true,small);
                Bank(Mason.Heap(transform.parent,foot,velocity.normalized,radius*.95f,true));
                Jolt(foot,fall);
                return;
            }
            velocity=Vector3.MoveTowards(velocity,Vector3.zero,speed*Tuning.MeteorRoll*(small?5:1)*dt);velocity.y=0;
            if(Under(at,out float y))floor=y;
            if(!small&&Vector3.ProjectOnPlane(at-furrow,Vector3.up).magnitude>radius*.45f){
                furrow=at;
                Bank(Mason.Heap(transform.parent,new Vector3(at.x,floor,at.z),velocity.normalized,radius*.9f,false));
            }
        }
        // The furrow goes when the rock does.
        void Bank(GameObject g){furrows.Add(g);made.Add(g.GetComponent<MeshFilter>().sharedMesh);}
        readonly List<GameObject> furrows=new();
        // The blow through the ground: loose things jump, and walls close by feel it.
        void Jolt(Vector3 foot,float fall){
            int n=Physics.OverlapSphereNonAlloc(foot,radius*2.6f,near,1,QueryTriggerInteraction.Ignore);
            var thrown=new HashSet<Rigidbody>();
            for(int i=0;i<n;i++){
                var c=near[i];var rigid=c.attachedRigidbody;
                float fade=1-Vector3.Distance(c.ClosestPoint(foot),foot)/(radius*2.6f);
                if(rigid){
                    if(rigid.isKinematic||!thrown.Add(rigid))continue;
                    var away=rigid.worldCenterOfMass-foot;away.y=0;
                    rigid.AddForce((away.normalized*.6f+Vector3.up)*(fall*.55f*fade),ForceMode.VelocityChange);
                }else if(c.GetComponent<Part>() is {} p&&p.structure&&!p.structure.Closed)p.structure.Strike(p,c.ClosestPoint(foot),Tuning.BombShock*2*fade);
            }
        }
        // It lies still, whole but for the crust it lost on the way, and sunk into the furrow it dug.
        void Settle(){
            state=State.Lying;velocity=default;
            Destroy(body);   // what falls on it now lies on solid rock
            Dust.Impact(new Vector3(transform.position.x,floor,transform.position.z),Vector3.up,radius*.6f,false,small);
        }
        void Update(){
            // White-hot in the air, cooling once it lies.
            float goal=state==State.Lying?.04f:1;
            heat=Mathf.MoveTowards(heat,goal,Time.deltaTime*(heat>.35f?.11f:.03f));
            hot.SetFloat(heatId,heat);
            if(pieces.Count>0){cooling=Mathf.MoveTowards(cooling,.05f,Time.deltaTime*(cooling>.3f?.07f:.025f));shed.SetFloat(heatId,cooling);}
            // The front of it glows, seen from the rock itself; once down it glows from within only.
            hot.SetVector(wayId,state==State.Falling?velocity.normalized:Vector3.zero);
            if(state==State.Falling)foreach(var s in ahead)if(s&&s.Closed&&!s.Warm(4))break;
            if(Time.time<nextPuff)return;
            if(state==State.Lying){
                if(heat<.06f)return;
                nextPuff=Time.time+(small?1.1f:.35f);
                Dust.Trail(transform.position,radius*.55f,Vector3.up*.8f,Mathf.Clamp01(heat-.5f)*.8f,1,true);
            }else{
                nextPuff=Time.time+(small?.12f:.05f);
                if(small&&state==State.Falling)return;   // its streak is laid already
                Dust.Trail(transform.position,radius,velocity,state==State.Falling?1.25f:.8f,state==State.Falling?3:small?1:2,false);
            }
        }
        void OnDestroy(){
            foreach(var g in pieces)if(g)Destroy(g);
            foreach(var g in furrows)if(g)Destroy(g);
            foreach(var m in made)if(m)Destroy(m);
            if(hot)Destroy(hot);if(shed)Destroy(shed);
        }
    }

    public sealed partial class Mason {
        // Ground thrown up round a blow: slabs of street standing on end, and soil under them.
        public static GameObject Heap(Transform world,Vector3 at,Vector3 way,float r,bool ring){
            var m=new Mason();
            way.y=0;if(way.sqrMagnitude<.01f)way=Vector3.forward;way.Normalize();
            var right=Vector3.Cross(Vector3.up,way);
            Color32 soil=new(104,84,62,255),road=metre>0?new Color32(92,92,94,255):new Color32(171,140,104,255);
            int n=ring?34:12;
            for(int i=0;i<n;i++){
                // A ring where it came down; afterwards a bank on either side of the furrow.
                float a=ring?i*Mathf.PI*2/n+Random.Range(-.1f,.1f):(i%2==0?1:-1)*Random.Range(1.2f,1.9f);
                var out_=way*Mathf.Cos(a)+right*Mathf.Sin(a);
                float far=r*Random.Range(.82f,1.3f),big=r*Random.Range(.13f,.36f);
                bool slab=Random.value<.55f;
                var spot=at+out_*far+Vector3.up*big*(slab?.12f:.05f);
                var turn=Quaternion.LookRotation(out_)*Quaternion.Euler(-Random.Range(18f,62f)*Mathf.Clamp01(1.9f-far/r),Random.Range(-35,35),Random.Range(-14,14));
                var plan=new[]{new Vector2(-big*.6f,-big*.5f),new Vector2(big*.35f,-big*.62f),new Vector2(big*.66f,big*.1f),new Vector2(big*.2f,big*.6f),new Vector2(-big*.55f,big*.42f)};
                var tone=Color32.Lerp(slab?road:soil,new Color32(150,136,116,255),Random.value*.4f);
                m.Prism(Matrix4x4.TRS(spot,turn,Vector3.one),plan,big*(slab?.22f:.75f),new[]{slab?.94f:.6f,slab?.94f:.55f},null,tone,slab?metre>0?25:8:metre>0?Broken:6);
            }
            var g=new GameObject("Furrow"){layer=2};g.transform.SetParent(world,false);
            g.AddComponent<MeshFilter>().sharedMesh=m.Finish("Furrow");
            g.AddComponent<MeshRenderer>().sharedMaterial=Paint;
            return g;
        }
    }
}
