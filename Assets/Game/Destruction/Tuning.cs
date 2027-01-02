namespace RuneSmash.Game {
    // Balance and feel in one place. Every value is a first-pass trial value.
    public static class Tuning {
        // Round
        public const int Mana=100, ManaStep=25;
        public const int CutCost=15, SpearCost=20, BombCost=30, UpgradeCost=15;
        public const float ComboWindow=1.5f;
        public const int ComboEvery=10, ComboBonus=1000;
        public const float QuietTime=1.2f;     // seconds of stillness before a round is settled
        public const float CloseTimeout=8f;    // settle anyway if rubble never comes to rest

        // Input
        public const float Tolerance=8f;       // pixels before a drag counts as a stroke
        public const float Hold=.5f, Pull=.21f;
        public const float DefaultPitch=5.5f, MinPitch=-35, MaxPitch=55, WheelDegrees=2;

        // Impacts
        public const float MinSpeed=1.5f;      // slower contacts are resting or sliding
        public const float MinImpulse=3f;      // per contact point
        public const float Scratch=.25f;       // share of a bond's strength below which a shock leaves no wear
        public const float Reach=2f;           // metres over which a shock fades to 1/e, plus half the struck part's size
        public const float CrushBase=60f, CrushPerMass=30f;   // impulse in one step that breaks the part itself
        public const float HouseFall=1.9f;     // on a true-size board: speed at which a falling storey breaks on what it meets
        public const float HouseBlow=4.2f;     // and at which a standing storey gives way to what falls on it
        public const float HouseMass=.002f;    // body mass to one kilonewton, in a house that carries itself
        public const float Carry=.5f;          // share handed on to the next part
        public const float DefaultStrength=30f;
        // Joints of a format 2 map take their strength from how they are made.
        // A reaction file may give single joints another value.
        public static readonly string[] Kinds={"rest","mortar","corner","ridge","attached","fastened","cast","tie","ashlar"};
        public static float KindStrength(string kind)=>kind switch{
            "cast"=>200f, "ashlar"=>140f, "mortar"=>90f, "fastened"=>60f, "corner"=>40f, "rest"=>30f, "ridge"=>25f, "attached"=>15f, "tie"=>10f, _=>DefaultStrength};
        // Bearing. A body that only rests on others stays while its weight falls inside
        // what bears it, give or take this many metres.
        public const float BearingSlack=.1f;
        // Parts that only touch along an edge still bear on a strip this wide, so the
        // answer never hangs on rounding.
        public const float BearingTouch=.02f;

        // Cutting
        public const float SplitKick=1.6f;     // speed a cut gives a freed body along the cut normal
        public const float TipSpin=1.3f;       // rad/s a leaning cut gives the upper body

        // Bomb and spear
        public const float Fuse=3f;
        public const float BombShock=60f;      // impulse per tier at the centre of the blast
        // Meteor. Sizes are its radius, in real metres on a true-size board.
        public const int MeteorCost=60;
        public const float MeteorStreet=5.5f, MeteorTower=10f, MeteorToy=1.9f;
        public const float MeteorFall=6f;    // seconds from the sky to the roof
        public const float MeteorSpeed=3.1f;   // radii a second: slow enough to watch
        public const float MeteorDrag=1.1f;  // how dearly each broken piece is paid for with speed
        public const float MeteorRoll=.11f;  // share of its first speed it loses each second on the ground
        public const float MeteorToyMass=170f;  // mass of pieces that weighs as much as the rock, on a painted board
        // Shower of small rocks. Lengths of this and the next two are in units of the board, see Meteors.Unit.
        public const int ShowerCost=50, ShowerCount=16;
        public const float ShowerReach=15f;        // how far round the mark they come down
        public const float ShowerTime=4.2f;        // seconds over which they arrive, in no order
        public const float ShowerFall=2.1f, ShowerSpeed=13f;   // seconds each is seen coming, and how fast
        public const float ShowerSmall=.55f, ShowerLarge=.95f; // radius
        // Missile that opens in the air
        public const int ClusterCost=45, ClusterCount=26;
        public const float ClusterFlight=1.5f;     // seconds until it opens
        public const float ClusterHeight=12f, ClusterReach=13f;
        public const float ClusterTime=2f, ClusterFall=10.5f;  // seconds from there to the street, and what pulls the charges down
        public const float ClusterBlast=1.7f, ClusterPower=.9f;
        // Black hole
        public const int HoleCost=70, HoleTears=11;   // mana, and pieces torn loose each twelfth of a second
        public const float HoleReach=20f, HoleReachToy=7f;     // how far it pulls: real metres, and units on a painted board
        public const float HoleCore=.5f, HoleCoreToy=.85f;           // radius nothing returns from; what looks black is 2.6 times as wide
        public const float HoleGrow=.9f, HoleHold=5f, HoleShut=.4f;
        // Time lock
        // Ground that gives way: real metres, and units on a painted board.
        public const int SinkCost=55, SinkMost=6, SinkSlabs=46;
        public const float SinkReach=14f, SinkReachToy=6f, SinkDeep=9f, SinkDeepToy=2.4f, SinkLean=.4f;
        public const float SinkWarn=.75f, SinkSpread=.9f;       // seconds of trembling, and from the middle to the rim
        public const float SinkFall=17f, SinkFallToy=5f;       // how fast the slabs gather speed
        public const float SinkTip=.45f, SinkRack=7f;          // share of its footing a house cannot do without, and degrees it leans before it works loose

        public const int LockCost=40, LockEach=5, LockMost=8;   // mana, how many buildings one use chains together, and how many can hang together
        public const float LockReach=9f, LockReachReal=4f;      // gap it crosses to the next building; the second in real metres
        public const float LockCast=.13f;           // seconds from one building to the next as the chain runs out
        public const float LockStep=.34f;           // seconds between one going down and the next: no more than three flashes a second
        public const float LockForce=.6f, LockPerBlow=.12f;     // how hard each goes: at least, and more for each step of the blow
        public const float LockWatch=6f;            // seconds after the last of them in which what falls counts as one collapse
        public const int LockBonus=500;             // for the second building of one collapse, twice that for the third, and so on
        // Houses wall to wall
        public const float PartyGap=.9f;            // metres: nearer than this they share a wall
        public const int PartyCount=5;              // pieces gone along it before the neighbour feels it
        public const float PartyPull=.85f, PartyFade=.55f, PartyLeast=.25f;   // chance that a piece goes along, what is left from house to house, and when it ends
        public const float SpearShock=1f;      // share of the spear impulse felt by the neighbours
    }
}
