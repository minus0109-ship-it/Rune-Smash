using System.Collections.Generic;
using UnityEngine;

namespace RuneSmash.Game {
    // A missile that opens in the air above its mark and lets go a fan of small charges. Each draws its own
    // white streak down to where it strikes.
    public sealed class Clusters : MonoBehaviour {
        sealed class Seed {
            public Transform t;public Trail trail;
            public Vector3 from,go,at;public float born;
        }
        sealed class Scrap {public Transform t;public Vector3 go,spin;public float until;}
        readonly List<Seed> seeds=new();
        readonly List<Scrap> scraps=new();
        readonly List<Structure> ahead=new();
        GameRoot root;
        Transform rocket, world;
        Trail wake;
        Mesh body, half, small;
        Vector3 start, burst, mark;
        float born, u, fall;
        public int opened, struck;
        public bool Active=>rocket||seeds.Count>0;
        public int Count=>seeds.Count;
        void Awake(){root=GetComponent<GameRoot>();}
        void OnDestroy(){foreach(var m in new[]{body,half,small})if(m)Destroy(m);}
        public void Clear(){
            if(rocket)Destroy(rocket.gameObject);rocket=null;
            foreach(var s in seeds)if(s.t)Destroy(s.t.gameObject);
            foreach(var s in scraps)if(s.t)Destroy(s.t.gameObject);
            seeds.Clear();scraps.Clear();ahead.Clear();
        }
        // Everything of it that is in the air, so that the camera leaves room.
        public IEnumerable<(Vector3 at,float r)> Seen(){
            if(rocket)yield return (rocket.position,u*3);
            foreach(var s in seeds)yield return (s.at,u);
        }
        Vector3 Path(float t)=>Vector3.LerpUnclamped(start,burst,Mathf.Pow(Mathf.Max(0,t/Tuning.ClusterFlight),1.25f))+Vector3.up*Mathf.Sin(Mathf.Clamp01(t/Tuning.ClusterFlight)*Mathf.PI)*u*1.5f;
        public void Call(RaycastHit hit,Transform to,float yaw,Camera eye){
            Clear();
            world=to;u=root.meteors.Unit;fall=Tuning.ClusterFall*u;
            mark=hit.point;burst=Spot(hit.point,eye);
            // In from the side and away from the eye, a little downhill.
            var way=Quaternion.Euler(0,yaw+68,0)*Vector3.forward;
            start=burst-way*u*40+Vector3.up*u*5;
            Shapes();
            rocket=Body(body,"Missile").transform;
            born=Time.time;
            wake=Trail.Lay(world,Path,Tuning.ClusterFlight,40,.28f*u,.95f*u,3.2f,new Color(.95f,.95f,.95f,.9f),1.3f);
            Sound.Hiss();
            // The houses below get their walls and floors ready meanwhile.
            foreach(var col in Physics.OverlapCapsule(new Vector3(hit.point.x,0,hit.point.z),burst,Tuning.ClusterReach*u,1))
                if(col.GetComponent<Part>() is {} p&&p.structure&&p.structure.Closed&&!ahead.Contains(p.structure)){p.structure.Prepare();ahead.Add(p.structure);}
            ahead.Sort((a,b)=>(a.transform.position-hit.point).sqrMagnitude.CompareTo((b.transform.position-hit.point).sqrMagnitude));
            Move();
        }
        // High over the mark, in the open, and where it can be seen to burst: from steeply above it has to
        // open nearer to the eye.
        Vector3 Spot(Vector3 at,Camera eye){
            var near=eye.transform.position-at;near.y=0;near.Normalize();
            foreach(float least in new[]{8f,4.5f})for(int slide=0;slide<=6;slide++)for(float h=Tuning.ClusterHeight;h>=least;h-=1){
                var p=at+(near*slide*2+Vector3.up*h)*u;var seen=eye.WorldToViewportPoint(p);
                if(seen.y>.8f||seen.y<.3f||Physics.CheckSphere(p,2*u,1))continue;
                // Nothing above it either: it would be inside a building.
                if(Physics.Raycast(p+Vector3.up*200,Vector3.down,out var roof,200,1)&&roof.point.y>p.y)continue;
                return p;
            }
            return at+Vector3.up*Tuning.ClusterHeight*u;
        }
        GameObject Body(Mesh m,string name){
            var g=new GameObject(name){layer=2};g.transform.SetParent(world,false);g.transform.localScale=Vector3.one*u;
            g.AddComponent<MeshFilter>().sharedMesh=m;g.AddComponent<MeshRenderer>().sharedMaterial=Mason.Paint;
            return g;
        }
        float metre=-1;
        void Shapes(){
            // The paint differs from board to board, and with it what the meshes have to carry.
            if(metre==Mason.metre&&body)return;
            metre=Mason.metre;
            foreach(var m in new[]{body,half,small})if(m)Destroy(m);
            body=Mason.Missile(false);half=Mason.Missile(true);small=Mason.Charge();
        }
        void Open(){
            opened++;
            var way=(Path(Tuning.ClusterFlight)-Path(Tuning.ClusterFlight-.02f)).normalized;
            Dust.Pop(burst,u*1.1f);Sound.Pop(1.5f,.8f);
            for(int i=0;i<2;i++){
                var g=Body(half,"Casing").transform;
                g.SetPositionAndRotation(burst,Quaternion.LookRotation(way)*Quaternion.Euler(0,0,i*180));
                scraps.Add(new Scrap{t=g,go=way*u*4+g.up*u*3.5f,spin=new Vector3(i==0?210:-190,40,i==0?-60:80),until=Time.time+4});
            }
            float turn=Random.value*6.28f;
            int n=Tuning.ClusterCount;
            for(int i=0;i<n;i++){
                // Spread evenly over the ground, each a little off.
                float far=Tuning.ClusterReach*u*Mathf.Sqrt((i+.5f)/n)*Random.Range(.86f,1.08f),a=turn+i*2.39996f+Random.Range(-.2f,.2f);
                var to=new Vector3(mark.x+Mathf.Cos(a)*far,0,mark.z+Mathf.Sin(a)*far);
                float time=Random.Range(.85f,1.2f)*Tuning.ClusterTime;
                // How it has to leave to come down there then.
                var s=new Seed{from=burst,at=burst,born=Time.time};
                s.go=(to-burst)/time+Vector3.up*fall*time*.5f;
                s.t=Body(small,"Small charge").transform;s.t.position=burst;
                var from=s.from;var go=s.go;float g=fall;
                s.trail=Trail.Lay(world,t=>from+go*t+Vector3.down*(.5f*g*t*t),time*1.15f,44,.10f*u,.52f*u,Random.Range(2.3f,3.3f),new Color(.985f,.985f,.98f,.96f),1.5f);
                seeds.Add(s);
            }
        }
        void Move(){
            float t=Time.time-born;
            rocket.SetPositionAndRotation(Path(t),Quaternion.LookRotation(Path(t+.02f)-Path(t-.02f))*Quaternion.Euler(0,0,t*160));
        }
        void Update(){
            foreach(var s in ahead)if(s&&s.Closed&&!s.Warm(6))break;
            if(rocket){
                if(Time.time-born<Tuning.ClusterFlight)Move();
                else{Destroy(rocket.gameObject);rocket=null;Open();}
            }
            for(int i=seeds.Count-1;i>=0;i--){
                var s=seeds[i];float t=Time.time-s.born;
                var to=s.from+s.go*t+Vector3.down*(.5f*fall*t*t);var step=to-s.at;
                bool met=Physics.Raycast(s.at,step,out var hit,step.magnitude,1,QueryTriggerInteraction.Ignore);
                float floor=Sinkholes.Floor(to);   // lower where the ground has gone
                if(!met&&to.y>floor){
                    s.at=to;s.t.SetPositionAndRotation(to,Quaternion.LookRotation(step.sqrMagnitude>1e-6f?step:s.go));
                    continue;
                }
                if(!met){float f=Mathf.Clamp01((s.at.y-floor)/Mathf.Max(1e-4f,s.at.y-to.y));to=s.at+step*f;}else to=hit.point;
                s.trail.Stop();Destroy(s.t.gameObject);seeds.RemoveAt(i);struck++;
                root.bombs.Small(to+(met?hit.normal:Vector3.up)*.1f*u,Tuning.ClusterBlast*u,Tuning.ClusterPower);
                root.meteors.Quake(.34f);
            }
            for(int i=scraps.Count-1;i>=0;i--){
                var s=scraps[i];
                if(!s.t||Time.time>s.until||s.t.position.y<Sinkholes.Floor(s.t.position)){if(s.t)Destroy(s.t.gameObject);scraps.RemoveAt(i);continue;}
                s.go+=Vector3.down*fall*Time.deltaTime;s.t.position+=s.go*Time.deltaTime;s.t.Rotate(s.spin*Time.deltaTime,Space.Self);
            }
        }
    }

    public sealed partial class Mason {
        // Made lying along z, about six units long with its tail behind. half: one side of the empty casing.
        public static Mesh Missile(bool half){
            var m=new Mason();
            Color32 shell=new(196,198,194,255),dark=new(58,60,62,255),band=new(214,176,52,255);
            var lie=Quaternion.Euler(90,0,0);
            Vector2[] Round(float r){
                var all=new List<Vector2>();int n=half?7:12;
                for(int i=0;i<n;i++){float a=half?-Mathf.PI*i/(n-1):i*Mathf.PI*2/n;all.Add(new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r);}
                return all.ToArray();
            }
            void Tube(float from,float to,float r,float end,Color32 dye)=>m.Prism(Matrix4x4.TRS(Vector3.forward*(from+to)/2,lie,Vector3.one),Round(r),to-from,new[]{end,end},null,dye,11);
            Tube(-1.3f,-.55f,.30f,1,dark);Tube(-.55f,.45f,.36f,1,shell);Tube(.45f,.6f,.37f,1,band);Tube(.6f,1.1f,.36f,.86f,shell);Tube(1.1f,1.7f,.31f,.12f,dark);
            if(!half)for(int i=0;i<4;i++){
                var turn=Quaternion.Euler(0,0,45+i*90);
                m.Prism(Matrix4x4.TRS(Vector3.back*1.05f+turn*Vector3.up*.52f,turn,Vector3.one),new[]{new Vector2(-.03f,-.34f),new Vector2(.03f,-.34f),new Vector2(.03f,.34f),new Vector2(-.03f,.34f)},.5f,new[]{1,.5f},new[]{0,-.16f},dark,11);
            }
            return m.Finish("Missile");
        }
        public static Mesh Charge(){
            var m=new Mason();
            m.Prism(Matrix4x4.TRS(default,Quaternion.Euler(90,0,0),Vector3.one),Plan("cylinder",new Vector3(.24f,1,.24f),8,null),.5f,new[]{.55f,.55f},null,new Color32(70,72,66,255),11);
            return m.Finish("Small charge");
        }
    }
}
