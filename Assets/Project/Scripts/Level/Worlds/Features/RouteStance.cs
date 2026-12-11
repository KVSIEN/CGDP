namespace CGD.Level
{
    // Where a piece of a route (RoutePiece) stands against the path it runs along.
    public enum RouteStance
    {
        Over,         // on the path, taking no floor: a gate the path runs through, a vent in the ground
        AgainstWall,  // on the path's edge against a wall beside it, taking no floor: pipes, a fire escape, a sign
        Beside,       // on the floor beside the path, taken as a prop of its height: a lantern, a lamp post, a bin
    }
}
