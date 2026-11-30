namespace CGD.Level
{
    // What each RoomDoorwayLink means for the neighbour's deck and its stairs (RoomRecipeGraph).
    public static class RoomDoorwayLinks
    {
        // How many decks up (1) or down (-1) the neighbour stands; 0 on the room's own deck.
        public static int DeckStep(this RoomDoorwayLink link) => link switch
        {
            RoomDoorwayLink.StairsUp or RoomDoorwayLink.StairCoreUp     => 1,
            RoomDoorwayLink.StairsDown or RoomDoorwayLink.StairCoreDown => -1,
            _                                                           => 0,
        };

        public static bool IsStairCore(this RoomDoorwayLink link) => link is RoomDoorwayLink.StairCoreUp or RoomDoorwayLink.StairCoreDown;
    }
}
