using System;

namespace RuneSmash.Game {
    // Plain map data. Nothing here depends on the engine, so a map made elsewhere
    // can be read without Unity. Lengths are metres, angles are Euler degrees.
    //
    // Format 2 holds form only: what the parts are made of and how they are joined.
    // The fields marked "game value" are read from the file in format 1. In format 2
    // they are cleared on load and laid over from the reaction file (see Maps).
    [Serializable] public sealed class MapDef {
        public string id;
        public float scale;       // scale of the whole board: model size against the sizes written here; 0 or 1 = as written (see Scale)
        public int revision;
        public int format;
        public string units, axes;   // format 2: fixed values, see MapCheck
        public string source;        // where parts and joints come from unless they say otherwise: seen, guessed, user
        public CameraDef camera;     // opening view, optional
        public float metre;          // above 0: a photographic board, drawn with real surfaces. Game units to one real metre
        public int detail;           // target detail chosen by the author, 0 = not set
        public string generator;
        public StructureDef[] structures;
        public SceneryDef[] scenery; // ground, water, trees: seen but never scored. Replaces the plain lawn.
    }
    [Serializable] public sealed class SceneryDef {
        public string id;
        public bool solid;           // things can land on it and slings can stand on it
        public bool flat;            // throws no shadow
        public DetailDef[] items;
    }
    // A shape that is only looked at: a window on a wall, a tree, a boat. Placed about the
    // middle of its part, or in the map for scenery. Can be repeated in rows.
    [Serializable] public sealed class DetailDef {
        public string shape;         // box, cylinder, taper, ball, field. Photographic boards also: pane, lace, tree, car, person
        public float[] at, size, turn;
        public string color, material;
        public int sides;            // pane, car, person: which sort
        public float[] plan, top, shift;   // as for a part
        public int[] n;              // how many along du and along dv
        public float[] du, dv;
        public int[] cells;          // field: cells along x and z
        public float[] heights;      // field: (x+1)*(z+1) heights
    }
    [Serializable] public sealed class CameraDef {
        public float[] focus;
        public float yaw, pitch, distance, fov;
        public float[] sun;          // photographic boards: how high the sun stands and where its light goes, degrees. Left out: a clear afternoon
    }
    [Serializable] public sealed class StructureDef {
        public string id, name;
        public float scale;       // scale of this structure alone, multiplied with the board's
        public float[] at, turn;
        public string subject;       // the subject in the photograph this came from
        public string grade;         // interior grade A to D
        public int[] gradeScore;
        public int value;            // game value: reward for the whole building
        public bool crafted;         // built with Mason: surface colours, fittings, tapered shapes
        public PartDef[] parts;
        public BondDef[] bonds;
        public string frame;         // photographic boards: name of the file with the walls and floors that carry the house (see FrameDef)
    }
    // What a house really stands on. Its storeys are only its look until it is first damaged; then
    // these pieces take their place, and the house carries itself (see Statics).
    [Serializable] public sealed class FrameDef {
        public PartDef[] parts;
        public BondDef[] bonds;
    }
    [Serializable] public sealed class PartDef {
        public string id;
        public string shape;         // "box" or "cylinder"; format 1 treats a missing shape as a box. Crafted structures also have "taper".
        public int sides;            // taper: corners of a round plan, 0 = rectangle
        public float[] plan;         // taper: x,z corners of a convex plan about the middle, instead of sides
        public float[] top;          // taper: size of the top against the plan, along x and z. 1,0 is a gable, 0,0 a spire
        public float[] shift;        // taper: how far the top is moved, metres along x and z
        public DetailDef[] fittings; // crafted: what is fixed to the surface and goes with the part
        public float[] at, size, turn;
        public string material;      // format 2
        public string color, role;
        public bool anchored;        // rests on the ground
        public string source;
        public string[] guessed;     // fields of a seen part whose values were filled in
        public float weight;         // in a frame: kilonewtons of the real thing
        public float[] face;         // in a frame: which way the outside of a wall looks
        public float mass;           // game value
        public float share;          // game value: portion of the structure's reward
    }
    [Serializable] public sealed class BondDef {
        public string id;            // format 2
        public string a, b;          // format 2: a carries, b rests on it or is fixed to it
        public float[] at;
        public string kind;          // format 2: how the joint is made
        public string source;
        public float[] wide, deep;   // in a frame: the two sides of the face where the parts meet
        public float solid;          // in a frame: share of that face that is really there
        public float strength;       // game value: impulse the joint survives, N·s
    }
}
