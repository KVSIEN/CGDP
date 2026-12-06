namespace CGD.Level
{
    // A structure rule that raises or sinks floor, saying which: what a faction's high-ground
    // lean (ElevationLean) weighs it by.
    public interface IElevationRule
    {
        // +1 raises the floor, -1 sinks it, 0 may do either.
        int Direction { get; }
    }
}
