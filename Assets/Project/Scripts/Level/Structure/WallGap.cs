namespace CGD.Level
{
    // An opening cut through an inner wall that still stops anyone walking through it upright
    // (WallGaps gives their heights). Planned by WallGapPlanner.
    public enum WallGap
    {
        None,
        Window,     // a slot at eye height: seen through standing, hidden below crouched; nobody fits through
        Crawlspace, // a low hole at the floor: crawled through crouched by the player, seen through by a crouching eye; too low for enemies, who walk round
    }
}
