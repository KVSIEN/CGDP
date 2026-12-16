namespace CGD.Level
{
    // A rectangle in normalised screen space (-1..1 each way): the part of the view that is
    // still open while looking through a chain of doorways.
    public readonly struct ScreenRect
    {
        public static readonly ScreenRect Full = new(-1f, -1f, 1f, 1f);

        public ScreenRect(float minX, float minY, float maxX, float maxY)
        {
            MinX = minX;
            MinY = minY;
            MaxX = maxX;
            MaxY = maxY;
        }

        public float MinX { get; }
        public float MinY { get; }
        public float MaxX { get; }
        public float MaxY { get; }

        public bool IsEmpty => MinX > MaxX || MinY > MaxY;

        public ScreenRect Intersect(ScreenRect other) => new(
            System.Math.Max(MinX, other.MinX), System.Math.Max(MinY, other.MinY),
            System.Math.Min(MaxX, other.MaxX), System.Math.Min(MaxY, other.MaxY));

        public ScreenRect Union(ScreenRect other) => new(
            System.Math.Min(MinX, other.MinX), System.Math.Min(MinY, other.MinY),
            System.Math.Max(MaxX, other.MaxX), System.Math.Max(MaxY, other.MaxY));

        public bool Contains(ScreenRect other) =>
            MinX <= other.MinX && MinY <= other.MinY && MaxX >= other.MaxX && MaxY >= other.MaxY;
    }
}
