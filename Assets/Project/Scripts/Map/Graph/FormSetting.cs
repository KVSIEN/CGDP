namespace CGD.Map
{
    // Whether a room built as one of its faction's worlds is one of the world's interiors or out in
    // its outside: VOID's streets, TECH's city plaza (WorldForm › Outside). Outdoors leaves whether a
    // pocket of the sibling world stands in it to chance (WorldForm › Pocket); Outdoors With Pocket
    // always has one where the world has a pocket. Any leaves it all to the level builder.
    public enum FormSetting
    {
        Any,
        Indoors,
        Outdoors,
        OutdoorsWithPocket,
    }
}
