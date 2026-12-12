namespace CGD.Level
{
    // What a ground cover grows over (GroundCoverProfile): only rolling ground (BIO's highlands),
    // or any open floor: a world's outdoor rooms (a shrine's gravel, a cave's floor) or the rooms
    // of a place that has a cover of its own (a park's lawn). Kept as numbers in assets.
    public enum GroundCoverGround
    {
        RollingGround,
        OpenFloor,
    }
}
