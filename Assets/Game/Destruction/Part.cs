using System.Collections.Generic;
using UnityEngine;

namespace RuneSmash.Game {
    // One member of a structure. Cut pieces keep the id of the original member.
    public sealed class Part : MonoBehaviour {
        public string id, role;
        public float mass=1, share;
        internal float weight, burden;   // in a house that carries itself: kN of its own, and of rubble lying on it
        internal Vector3 face;
        // Lies flat: what it is broken into and what it carries differ from a wall.
        internal bool Flat=>role is "floor" or "slab" or "stair" or "roof";
        internal bool Cast=>role is "column" or "core" or "slab";
        public bool anchored;
        internal Part was;     // the part this piece was cut from
        internal bool lost;   // no longer part of the standing building
        internal Vector3 anchorLocal;
        public Structure structure;
        public Chunk chunk;
        public readonly List<Bond> bonds=new();
        // A cut piece knows the centre of its own solid. An uncut part is symmetric.
        internal bool solid;
        internal Vector3 centreLocal;
        public Vector3 Centre=>solid?transform.TransformPoint(centreLocal):GetComponent<Renderer>().bounds.center;
        // A standing part has no rigidbody, so it hears about the hit itself.
        void OnCollisionEnter(Collision c){if(!chunk&&structure)structure.Report(c);}
        void OnCollisionStay(Collision c){if(!chunk&&structure)structure.Report(c);}
    }
}
