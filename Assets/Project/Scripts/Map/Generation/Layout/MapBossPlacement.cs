namespace CGD.Map
{
    // Where Organic growth puts the Boss once the rooms have grown. Either way the Boss goes
    // on a free cell beside a room, with the Exit behind it, so nothing lies beyond the Boss
    // (Multiple Boss Entrances may later open neighbouring rooms into it as more ways in).
    public enum MapBossPlacement
    {
        // Beside the room farthest from Start: the Boss is always at the far side of the map.
        Farthest,
        // Beside any room far enough away for the Boss to be Min Boss Depth from Start, picked
        // at random: the Boss can sit anywhere in the web, and the shortest way to it is
        // never shorter than Min Boss Depth.
        AnyFarEnough,
    }
}
