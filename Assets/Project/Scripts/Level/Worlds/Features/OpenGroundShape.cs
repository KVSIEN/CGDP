namespace CGD.Level
{
    // The shape of the open ground an Open Ground layer (OpenGroundStructureRule) hands out.
    public enum OpenGroundShape
    {
        Squares = 0,  // round sites, the widest first: courtyards, chambers, open corners
        Strips = 1,   // long narrow areas with a path down them, the longest first: a lane's middle
    }
}
