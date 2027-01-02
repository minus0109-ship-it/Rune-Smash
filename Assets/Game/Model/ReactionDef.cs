using System;

namespace RuneSmash.Game {
    // The game's own values for one revision of a format 2 map, keyed by the map's ids.
    // The map never refers to this file, so retuning the game leaves the map untouched.
    [Serializable] public sealed class ReactionDef {
        public int format;           // counted separately from the map format
        public string map;
        public int revision;
        public StructureReaction[] structures;
    }
    [Serializable] public sealed class StructureReaction {
        public string id;
        public int value;
        public PartReaction[] parts;
        public BondReaction[] bonds;   // only joints that differ from the strength of their kind
    }
    [Serializable] public sealed class PartReaction {
        public string id;
        public float share, mass;
    }
    [Serializable] public sealed class BondReaction {
        public string id;
        public float strength;
    }
}
