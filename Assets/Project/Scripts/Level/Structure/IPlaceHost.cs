using CGD.Core;

namespace CGD.Level
{
    // A structure rule that builds a whole world in a room (a street grid, later a city's levels
    // or a cave's chambers) and can give the room's own place a site of its own in it, furnished
    // by that place. RoomStructurePlanner calls this instead of RoomStructureRule.Apply when the
    // room is built as a world (LevelRoom.Outdoors).
    public interface IPlaceHost
    {
        // Whether it can give a place a site at all. A rule made of others (a choice among terrace
        // profiles) that holds no host says no, so the place goes on to a later rule that can.
        bool CanHost { get; }

        // As RoomStructureRule.Apply, with `place` built as one of the world's sites.
        void Apply(RoomStructure structure, RandomStream random, HostedPlace place);
    }
}
