namespace CGD.Level
{
    // The floor levels a room can have. Level 0 is the floor every doorway opens onto; each
    // level up or down is one step of StepHeight. A step is kept under a standing eye's height
    // (SightBlocking), so the edge of a platform doesn't hide someone standing below it, but as
    // high as a crouching eye, so it hides someone crouched against it. A flight of stairs
    // climbs a level a tile, so floor a level away is reached by a one-tile flight and floor
    // several levels away (a storey up) by a long straight one (StairFlight.Rise): a raised or
    // sunken area stands no more levels from the floor beside it than its flights climb. A tall
    // feature may also be built in tiers, and an overpass's deck stands OverpassClearance over its floor.
    //
    // Which levels a room may use is set by the build (LevelBuildSettings › Lowest and Highest
    // Level, narrowed per room by RoomStructure.AllowLevels); a level stands only where the
    // room's ceiling leaves Headroom over it (RoomStructure.AllowsFloor). There is no other bound:
    // any range works, a level below 0 down to however deep the build goes, a level above 0 up to
    // however high the room's ceiling leaves room for.
    public static class RoomElevation
    {
        // As deep and as high as the build allows: a room choice or recipe that narrows nothing,
        // held to the build's own range when the room is laid out (LevelLayoutBuilder).
        public const int AnyLowest  = int.MinValue;
        public const int AnyHighest = int.MaxValue;

        // A room's own range as the build holds it: Any takes the build's range (`buildLowest`,
        // `buildHighest`), any other value is kept however deep or high, always taking in level 0.
        public static int ResolveLowest(int lowest, int buildLowest)    => lowest == AnyLowest ? buildLowest : System.Math.Min(lowest, 0);
        public static int ResolveHighest(int highest, int buildHighest) => highest == AnyHighest ? buildHighest : System.Math.Max(highest, 0);

        public const float StepHeight = 1f;

        // Clear height anyone needs over a floor or a deck, up to the room's ceiling.
        public const float Headroom = 2f;

        // An overpass's deck stands at least this many levels above the floor under it, and is this
        // thick: 1.8 m clear underneath, room for an enemy (1.5 m) and a crouching player, not a standing one.
        public const int   OverpassClearance = 2;
        // A gallery's deck stands at least this many levels over the floor: standing room under it (2.8 m).
        public const int   GalleryClearance = 3;
        public const float DeckThickness     = 0.2f;

        // A ledge's railing or half wall stands this high over its higher floor: low cover from
        // above, and from below 2 m, past Mantle Max Height (PlayerMovementSettings), so a guarded
        // ledge is only crossed by its stairs while an open one is mantled.
        public const float GuardHeight = 1f;

        // Metres above the room's floor.
        public static float HeightOf(int level) => level * StepHeight;

        // The highest level a floor may stand at under a ceiling this high, keeping its headroom.
        public static int HighestUnder(float wallHeight) => System.Math.Max(0, (int)System.Math.Floor((wallHeight - Headroom) / StepHeight + 1e-4f));
    }
}
