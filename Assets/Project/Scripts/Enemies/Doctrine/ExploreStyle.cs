namespace CGD.Enemies
{
    // Where a faction likes to go when it explores on its own (PatrolDoctrine › Style), on top of
    // the ground it has not seen lately (see PatrolScoring.StyleBonus).
    public enum ExploreStyle
    {
        Roam,       // anywhere in range, nearer first
        Expand,     // methodically, a little at a time: short hops to the edge of what it already knows, its range growing as it learns (TECH)
        Outskirts,  // the edges of its range, along walls and round the ends of them, learning where to peek from (VOID)
        Inside,     // from concealment to concealment, keeping near the middle of its ground (BIO)
    }
}
