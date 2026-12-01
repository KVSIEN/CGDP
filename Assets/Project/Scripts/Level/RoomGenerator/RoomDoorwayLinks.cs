using CGD.Map;

namespace CGD.Level
{
    // What each RoomDoorwayLink means for the neighbour's deck and its stairs (RoomRecipeGraph).
    public static class RoomDoorwayLinks
    {
        // How many decks up (1) or down (-1) the neighbour stands; 0 on the room's own deck.
        public static int DeckStep(this RoomDoorwayLink link) => link switch
        {
            RoomDoorwayLink.StairsUp or RoomDoorwayLink.StairCoreUp or RoomDoorwayLink.HallUp       => 1,
            RoomDoorwayLink.StairsDown or RoomDoorwayLink.StairCoreDown or RoomDoorwayLink.HallDown => -1,
            _                                                                                       => 0,
        };

        public static bool IsStairCore(this RoomDoorwayLink link) => link is RoomDoorwayLink.StairCoreUp or RoomDoorwayLink.StairCoreDown;

        // Where the link's stairs stand (Any for a link that stays on the deck).
        public static StairwellPlacement Stairwell(this RoomDoorwayLink link) => link switch
        {
            RoomDoorwayLink.StairsUp or RoomDoorwayLink.StairsDown       => StairwellPlacement.Outside,
            RoomDoorwayLink.StairCoreUp or RoomDoorwayLink.StairCoreDown => StairwellPlacement.InsideRooms,
            RoomDoorwayLink.HallUp or RoomDoorwayLink.HallDown           => StairwellPlacement.ThroughLowerRoom,
            _                                                            => StairwellPlacement.Any,
        };
    }
}
