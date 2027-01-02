using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace RuneSmash.Game {
    // Timed charges. Each one rides the part it was placed on and goes off once.
    public sealed class Bombs : MonoBehaviour {
        public sealed class Charge {
            public Transform t;
            public float until;
            public int level=1;
            public readonly List<Structure> near=new();   // houses it may open
        }
        readonly List<Charge> live=new();
        public float radiusScale=1, forceScale=1;
        public int Count=>live.Count+late.Count;
        public int exploded;

        public Charge Near(Vector3 point){
            foreach(var c in live)if(c.t&&Vector3.Distance(point,c.t.position)<1.1f)return c;
            return null;
        }
        public Charge Place(RaycastHit hit){
            var t=Art.Part(Mason.metre>0?hit.collider.transform:hit.transform,"Charge",PrimitiveType.Sphere,"DB0510");
            t.position=hit.point+hit.normal*.2f;
            var c=new Charge{t=t,until=Time.time+Tuning.Fuse};
            live.Add(c);Size(c);
            // The fuse leaves time to get the walls and floors of the houses round it ready.
            if(Mason.metre>0)foreach(var col in Physics.OverlapSphere(hit.point,4*radiusScale,1))if(col.GetComponent<Part>() is {} near&&near.structure&&near.structure.Closed&&!c.near.Contains(near.structure)){near.structure.Prepare();c.near.Add(near.structure);}
            return c;
        }
        public bool Upgrade(Charge c){
            if(c.level>=3)return false;
            c.level++;c.until=Time.time+Tuning.Fuse;
            return true;
        }
        public void Clear(){
            foreach(var c in live)if(c.t)Destroy(c.t.gameObject);
            live.Clear();late.Clear();
        }
        void Size(Charge c){
            // Beats faster as the fuse runs down.
            float age=1-Mathf.Clamp01((c.until-Time.time)/Tuning.Fuse);
            float size=(.42f+c.level*.2f)*(1+.12f*Mathf.Sin(age*(16+age*27)));
            var scale=c.t.parent?c.t.parent.lossyScale:Vector3.one;
            c.t.localScale=new Vector3(size/scale.x,size/scale.y,size/scale.z);
        }
        // Small charges go off at once to the eye. What they do to a house waits until its walls and floors
        // are there, and a frame takes only a few of them.
        readonly List<(Vector3 p,float radius,float power,float until)> late=new();
        public void Small(Vector3 p,float radius,float power){
            exploded++;Sound.Pop(Random.Range(.9f,1.35f),.75f);
            Dust.Burst(p,radius);
            late.Add((p,radius*radiusScale,power,Time.time+4));
        }
        void Follow(){
            int most=2;
            for(int i=0;i<late.Count&&most>0;i++){
                var (p,radius,power,until)=late[i];bool wait=false;
                if(Time.time<until)foreach(var col in Physics.OverlapSphere(p,radius*.6f,1))
                    if(col.GetComponent<Part>() is {} near&&near.structure&&near.structure.Closed&&!near.structure.Held&&!near.structure.Warm(3)){wait=true;break;}
                if(wait)continue;
                late.RemoveAt(i--);most--;Harm(p,radius,power);
            }
        }
        void Update(){
            Follow();
            for(int i=live.Count-1;i>=0;i--){
                var c=live[i];
                if(!c.t){live.RemoveAt(i);continue;}
                Size(c);
                foreach(var s in c.near)if(s&&s.Closed&&!s.Warm(4))break;
                if(Time.time<c.until)continue;
                Vector3 p=c.t.position;
                Destroy(c.t.gameObject);live.RemoveAt(i);
                Explode(p,c.level);
            }
        }
        public void Explode(Vector3 p,int tier){
            exploded++;Sound.Boom();
            float radius=(1+tier)*radiusScale;
            var open=Harm(p,radius,tier);
            if(!Dust.Blast(p,radius,open))StartCoroutine(Flash(p,radius));
        }
        // What a blast does to all round it. Gives the side on which it is open.
        Vector3 Harm(Vector3 p,float radius,float tier){
            // Houses near enough to break show what they stand on first.
            foreach(var col in Physics.OverlapSphere(p,radius*.6f,1))if(col&&col.enabled&&col.GetComponent<Part>() is {} whole&&whole.structure)whole.structure.Open();
            var locks=GetComponent<TimeLock>();
            var hit=new List<(Part part,Vector3 near)>();
            var bodies=new HashSet<Rigidbody>();
            foreach(var col in Physics.OverlapSphere(p,radius,1)){
                var part=col.GetComponent<Part>();
                // Struck, a chained house takes the others with it.
                if(part&&part.structure&&part.structure.Held)locks.Trigger(part.structure,p,tier,part.Centre-p);
                if(part&&part.structure)hit.Add((part,col.ClosestPoint(p)));
                else if(col.attachedRigidbody)bodies.Add(col.attachedRigidbody);
            }
            // Smoke leaves on the open side of the wall the charge sat on.
            Vector3 open=default;float closest=float.MaxValue;
            foreach(var (part,near) in hit)if(Vector3.Distance(p,near)<closest){closest=Vector3.Distance(p,near);open=p-part.Centre;}
            open.y=0;open.Normalize();
            // Nearest first. On a true-size board the others follow a moment later, so one frame never carries all.
            bool first=true;
            if(Mason.metre>0)hit.Sort((a,b)=>Vector3.Distance(p,a.near).CompareTo(Vector3.Distance(p,b.near)));
            foreach(var (part,near) in hit){
                if(!part)continue;
                part.structure.Hit();
                float d=Vector3.Distance(p,near),fade=1-d/radius;
                var s=part.structure;
                // Parts close to the charge break up. Farther ones only take the shock.
                if(d<radius*.45f){
                    var push=((part.Centre-p).normalized+Vector3.up*.33f)*(3+tier*2)*fade*forceScale;
                    s.Strike(part,near,Tuning.BombShock*tier*fade*forceScale);
                    if(first||Mason.metre<=0)s.Shatter(part,p,push,(3+tier)*forceScale);
                    else s.Defer(part,p,push,(3+tier)*forceScale);
                    first=false;
                }else s.Strike(part,near,Tuning.BombShock*tier*fade*forceScale);
            }
            foreach(var body in bodies)
                body.AddExplosionForce(4*tier*forceScale*body.mass,p,radius,.4f,ForceMode.Impulse);
            return open;
        }
        IEnumerator Flash(Vector3 p,float radius){
            var flash=Art.Part(transform,"Flash",PrimitiveType.Sphere,"FFFCBE");
            flash.position=p;
            for(float f=0;f<1;f+=Time.deltaTime*4){
                flash.localScale=Vector3.one*(radius*2*Mathf.Sin(f*Mathf.PI));
                yield return null;
            }
            Destroy(flash.gameObject);
        }
    }
}
