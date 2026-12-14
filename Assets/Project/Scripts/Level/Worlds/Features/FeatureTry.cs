namespace CGD.Level
{
    // One feature a site tried to build (WorldSite.TryBuild), noted on the room
    // (RoomStructure.Features): which, on what kind of site, and whether it stood. Read by the
    // Room Lab's coverage to show how often each of a world's features stands and fails to fit.
    public readonly struct FeatureTry
    {
        public FeatureTry(WorldFeature feature, SiteSlot slot, bool stood)
        {
            Feature = feature;
            Slot    = slot;
            Stood   = stood;
        }

        public WorldFeature Feature { get; }
        public SiteSlot     Slot    { get; }
        public bool         Stood   { get; }
    }
}
