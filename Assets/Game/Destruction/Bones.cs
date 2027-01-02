using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEngine;

namespace RuneSmash.Game {
    // A house that stands on its own walls and floors. Damage sends the weight another way; joints that
    // get too much of it tire, crack and give way one after another until the rest can carry itself.
    // The sums run beside the game, so a round of them never holds up a frame.
    public sealed class Bones : MonoBehaviour {
        Structure house;
        sealed class Seat {public Vector3 at,shift,bend;public Quaternion turn;public double[] first,last;}
        readonly Dictionary<Part,Seat> seats=new();
        Task<Statics> job;
        readonly List<Part> asked=new();
        readonly List<Bond> joints=new();
        bool changed=true,restless;
        float next,nextLook;
        public bool Quiet=>!changed&&!restless&&job==null;
        public int rounds,gave;
        public double worst;
        int ill;                          // times in a row that no balance was found
        public float solving;             // ms, for timing
        const float Blow=26;              // sag is drawn this many times larger than it is, so it can be seen

        internal static Bones Fit(Structure s,Statics rest){
            var b=s.gameObject.AddComponent<Bones>();b.house=s;
            // How it stood untouched: sag and wear are measured against that.
            for(int i=0;i<s.parts.Count;i++){
                var p=s.parts[i];var u=new double[6];System.Array.Copy(rest.u,i*6,u,0,6);
                b.seats[p]=new Seat{at=p.transform.localPosition,turn=p.transform.localRotation,last=u,first=(double[])u.Clone()};
            }
            for(int i=0;i<s.bonds.Count;i++){s.bonds[i].usual=(float)rest.use[i];b.worst=System.Math.Max(b.worst,rest.use[i]);}
            return b;
        }
        static Statics.Sort Sort(string kind)=>kind switch{"mortar"=>Statics.Sort.Bed,"corner"=>Statics.Sort.Side,"fastened"=>Statics.Sort.Span,"cast"=>Statics.Sort.Cast,"tie"=>Statics.Sort.Tie,"ashlar"=>Statics.Sort.Ashlar,_=>Statics.Sort.Bearing};
        // A wall with no floor left to hold it back leans, and the more easily it goes over.
        static float Lean(string role,bool held)=>held||role is not ("wall" or "inner")?1:4;
        // The middle of a piece whose top may be drawn in and moved, as its drawn bounds will have it.
        static float Mid(PartDef p,int i){
            int k=i==0?0:1;
            float at=p.at[i];
            if(i==1||p.shift==null&&p.top==null)return at;
            float half=p.size[i]/2,top=p.top!=null&&p.top.Length>k?p.top[k]:1,move=p.shift!=null&&p.shift.Length>k?p.shift[k]:0;
            return at+(Mathf.Min(-half,move-half*top)+Mathf.Max(half,move+half*top))/2;
        }
        // The untouched house, worked out from its frame alone. Runs beside the game.
        internal static Statics Rest(FrameDef frame,float u){
            var at=new Dictionary<string,int>();var held=new HashSet<string>();
            for(int i=0;i<frame.parts.Length;i++)at[frame.parts[i].id]=i;
            foreach(var b in frame.bonds)if(b.kind=="rest")held.Add(b.a);else if(b.kind=="tie")held.Add(b.b);
            var blocks=System.Array.ConvertAll(frame.parts,p=>{
                var lean=new Vector2(p.at[0],p.at[2]).normalized*Lean(p.role,held.Contains(p.id));
                return new Statics.Block{x=Mid(p,0)/u,y=p.at[1]/u,z=Mid(p,2)/u,weight=p.weight,outX=lean.x,outZ=lean.y,fixedDown=p.anchored};
            });
            var faces=System.Array.ConvertAll(frame.bonds,b=>new Statics.Joint{a=at[b.a],b=at[b.b],x=b.at[0]/u,y=b.at[1]/u,z=b.at[2]/u,
                wx=b.wide[0]/u,wy=b.wide[1]/u,wz=b.wide[2]/u,dx=b.deep[0]/u,dy=b.deep[1]/u,dz=b.deep[2]/u,solid=b.solid,left=1,sort=Sort(b.kind)});
            var s=new Statics(blocks,faces);s.Solve();
            return s;
        }
        internal void Disturb()=>changed=true;
        // Where a point on a piece would be without the drawn sag and lean: the sums go by true places.
        Vector3 True(Part p,Vector3 world)=>seats.TryGetValue(p,out var seat)?
            p.transform.parent.TransformPoint(seat.at+seat.turn*Vector3.Scale(p.transform.InverseTransformPoint(world),p.transform.localScale)):world;
        // A piece cut from another has its true place where that one had it, and has sagged as far.
        internal void Inherit(Part from,Part to){
            if(from.chunk||!seats.TryGetValue(from,out var seat))return;
            var t=to.transform;
            seats[to]=new Seat{at=t.parent.InverseTransformPoint(True(from,t.position)),turn=seat.turn*(Quaternion.Inverse(from.transform.localRotation)*t.localRotation),
                shift=seat.shift,bend=seat.bend,first=(double[])seat.first?.Clone(),last=(double[])seat.last?.Clone()};
        }
        void Ask(){
            changed=false;asked.Clear();joints.Clear();
            float u=Mason.metre;
            var at=new Dictionary<Part,int>();
            foreach(var p in house.parts){if(!p||p.chunk||!p.gameObject.activeSelf)continue;at[p]=asked.Count;asked.Add(p);}
            var held=new HashSet<Part>();
            foreach(var b in house.bonds){
                if(b.broken||!b.a||!b.b||!at.ContainsKey(b.a)||!at.ContainsKey(b.b))continue;
                joints.Add(b);
                if(b.Rests)held.Add(b.a);else if(b.kind=="tie")held.Add(b.b);
            }
            var blocks=new Statics.Block[asked.Count];
            var guess=new double[asked.Count*6];
            var centre=house.transform.position;
            for(int i=0;i<blocks.Length;i++){
                var p=asked[i];var c=True(p,p.Centre);
                var lean=new Vector3(c.x-centre.x,0,c.z-centre.z).normalized*Lean(p.role,held.Contains(p));
                blocks[i]=new Statics.Block{x=c.x/u,y=c.y/u,z=c.z/u,weight=p.weight+p.burden,outX=lean.x,outZ=lean.z,fixedDown=p.anchored};
                if(seats.TryGetValue(p,out var seat)&&seat.last!=null)System.Array.Copy(seat.last,0,guess,i*6,6);
            }
            var faces=new Statics.Joint[joints.Count];
            for(int i=0;i<faces.Length;i++){
                var b=joints[i];var w=True(b.a,b.World)/u;
                faces[i]=new Statics.Joint{a=at[b.a],b=at[b.b],x=w.x,y=w.y,z=w.z,wx=b.wide.x/u,wy=b.wide.y/u,wz=b.wide.z/u,dx=b.deep.x/u,dy=b.deep.y/u,dz=b.deep.z/u,
                    solid=b.solid,left=Mathf.Clamp01(1-b.wear/b.strength-b.tired),sort=Sort(b.kind)};
            }
            job=Task.Run(()=>{
                var clock=System.Diagnostics.Stopwatch.StartNew();
                var s=new Statics(blocks,faces,guess);s.Solve();
                solving=(float)clock.Elapsed.TotalMilliseconds;
                return s;
            });
        }
        void Take(Statics s){
            rounds++;
            // Nothing to go by: work it out again from how the house stood at first.
            if(s.sick&&++ill<6){foreach(var p in asked)if(p&&seats.TryGetValue(p,out var was)&&was.first!=null)was.last=(double[])was.first.Clone();changed=true;next=Time.time+.15f;return;}
            for(int i=0;i<asked.Count;i++){
                var p=asked[i];
                if(!p||p.chunk)continue;
                if(!seats.TryGetValue(p,out var seat))seats[p]=seat=new Seat{at=p.transform.localPosition,turn=p.transform.localRotation};
                seat.last??=new double[6];
                System.Array.Copy(s.u,i*6,seat.last,0,6);
                seat.first??=(double[])seat.last.Clone();
                Vector3 D(int k)=>new((float)(seat.last[k]-seat.first[k]),(float)(seat.last[k+1]-seat.first[k+1]),(float)(seat.last[k+2]-seat.first[k+2]));
                var move=D(0)*Blow;var turn=D(3)*Blow;
                seat.shift=move*(Mason.metre/(1+move.magnitude/.22f));seat.bend=turn*(Mathf.Rad2Deg/(1+turn.magnitude/.07f));
            }
            if(!s.sick)ill=0;
            // The worst joints go first, a few at a time; then the weight is followed again.
            worst=0;restless=false;
            var order=new List<int>();
            for(int i=0;i<joints.Count;i++){
                var b=joints[i];
                if(b.broken)continue;
                float use=(float)s.use[i];
                if(b.usual<0)b.usual=use;
                worst=System.Math.Max(worst,use);
                if(use>=1)order.Add(i);
                else if(use>.9f&&use>b.usual*1.15f){b.tired+=(use-.85f)*.2f;restless=true;}
            }
            order.Sort((x,y)=>s.use[y].CompareTo(s.use[x]));
            int cut=0,most=Mathf.Clamp(asked.Count/35,10,24);   // a large house gives way in more places at once
            foreach(int i in order){
                if(cut>=3&&s.use[i]<worst*.7||cut>=(s.use[i]>4?most*2:most))break;
                cut++;gave++;
                var b=joints[i];
                if(cut<=3&&Random.value<.6f)Dust.Hit(b.World,3.4f,.5f);
                house.Break(b);
            }
            if(cut>0){changed=true;next=Time.time+Random.Range(.05f,.12f);if(Random.value<.35f)Sound.Crack();}
            else if(restless)next=Time.time+.22f;
        }
        void FixedUpdate(){
            if(house.Held)return;
            if(job!=null&&job.IsCompleted){
                var done=job;job=null;
                if(done.IsFaulted)Debug.LogException(done.Exception);else Take(done.Result);
            }
            // Pieces that hang on nothing have to be let go first: there is no answer for how those stand.
            if(job==null&&(changed||restless)&&!house.dirty&&Time.time>=next)Ask();
            if(Time.time<nextLook)return;
            nextLook=Time.time+.5f;
            for(int i=house.chunks.Count-1;i>=0;i--){
                var c=house.chunks[i];
                if(!c||!c.body)continue;
                bool still=c.body.IsSleeping()||c.body.linearVelocity.sqrMagnitude<.004f&&c.body.angularVelocity.sqrMagnitude<.01f;
                c.still=still?c.still+1:0;
                if(c.still>=4)house.Retire(c);
            }
        }
        void Update(){
            if(house.Held)return;
            float k=1-Mathf.Exp(-Time.deltaTime*9);
            foreach(var pair in seats){
                var p=pair.Key;var seat=pair.Value;
                if(!p||p.chunk||p.anchored||p.structure!=house)continue;
                var t=p.transform;
                Vector3 to=seat.at+seat.shift;var turn=Quaternion.Euler(seat.bend)*seat.turn;
                if((t.localPosition-to).sqrMagnitude<1e-7f&&Quaternion.Angle(t.localRotation,turn)<.01f)continue;
                t.SetLocalPositionAndRotation(Vector3.Lerp(t.localPosition,to,k),Quaternion.Slerp(t.localRotation,turn,k));
            }
        }
    }
}
