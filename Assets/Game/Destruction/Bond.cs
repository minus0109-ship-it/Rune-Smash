using System.Collections.Generic;
using UnityEngine;

namespace RuneSmash.Game {
    // A joint between two parts at one point. Wear lowers what is left of its strength.
    public sealed class Bond {
        public Part a, b;            // a carries, b rests on it or is fixed to it
        public float strength, wear;
        public bool broken;
        // In a house that carries itself: the face where the parts meet, how tired it is, and its usual load.
        internal Vector3 wide, deep;
        internal float solid=1, tired, usual=-1;
        internal bool parted;        // attached trim that has been moved clear of its host
        public readonly string kind; // how the joint is made; null in a format 1 map
        Vector3 local;   // in a's space
        // Other pieces of a cut host that attached trim also keeps clear of.
        internal readonly List<Part> also=new();
        public Bond(Part a,Part b,Vector3 world,float strength,string kind=null){
            this.a=a;this.b=b;this.strength=strength;this.kind=kind;
            local=a.transform.InverseTransformPoint(world);
            a.bonds.Add(this);b.bonds.Add(this);
            Quiet();
        }
        // A joint that only bears weight: it holds b up and cannot hold it sideways.
        public bool Rests=>kind=="rest";
        // Trim sits a little inside its host. The two never push on each other, so the
        // trim drops away when its joint goes instead of being thrown.
        internal void Quiet(bool quiet=true){
            if(kind!="attached"||!b)return;
            var y=b.GetComponent<Collider>();
            if(!y)return;
            if(a&&a.GetComponent<Collider>() is Collider x)Physics.IgnoreCollision(x,y,quiet);
            foreach(var h in also)if(h&&h.GetComponent<Collider>() is Collider z)Physics.IgnoreCollision(z,y,quiet);
        }
        public Vector3 World=>a.transform.TransformPoint(local);
        public Part Other(Part p)=>p==a?b:a;
        // Hand the joint to the cut piece that holds its point.
        internal void Rebind(Part old,Part piece,Vector3 world){
            if(a==old){a=piece;local=piece.transform.InverseTransformPoint(world);}
            else{b=piece;local=a.transform.InverseTransformPoint(world);}
            piece.bonds.Add(this);
            Quiet();
        }
    }
}
