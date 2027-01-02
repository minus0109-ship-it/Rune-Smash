using System.Collections.Generic;
using UnityEngine;

namespace RuneSmash.Game {
    // Parts that are still joined to each other but no longer to the ground move as one body.
    public sealed class Chunk : MonoBehaviour {
        public Structure structure;
        public Rigidbody body;
        internal int still;   // half seconds it has lain at rest, in a house that carries itself
        public readonly List<Part> parts=new();
        void OnCollisionEnter(Collision c)=>structure.Report(c);
        void OnCollisionStay(Collision c)=>structure.Report(c);
        internal void Refresh(){
            float m=0;
            foreach(var p in parts)m+=p.mass;
            body.mass=Mathf.Max(.1f,m);
        }
        internal static Chunk Make(Structure s,List<Part> group){
            Vector3 centre=default;
            foreach(var p in group)centre+=p.Centre;
            centre/=group.Count;
            var go=new GameObject("Chunk");
            go.transform.SetParent(s.transform);
            go.transform.position=centre;
            var c=go.AddComponent<Chunk>();c.structure=s;
            // A piece that splits off keeps the motion of the body it came from.
            var prior=group[0].chunk;
            Vector3 v=default,w=default;
            if(prior&&prior.body){v=prior.body.GetPointVelocity(centre);w=prior.body.angularVelocity;}
            foreach(var p in group){
                if(p.chunk)p.chunk.parts.Remove(p);
                else s.Lose(p);
                p.chunk=c;c.parts.Add(p);
                p.transform.SetParent(go.transform,true);
            }
            c.body=go.AddComponent<Rigidbody>();
            c.body.collisionDetectionMode=CollisionDetectionMode.ContinuousSpeculative;
            c.Refresh();
            c.body.linearVelocity=v;c.body.angularVelocity=w;
            s.chunks.Add(c);
            return c;
        }
    }
}
