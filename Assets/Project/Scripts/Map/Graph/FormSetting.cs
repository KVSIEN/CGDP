namespace CGD.Map
{
    // Whether a room built as one of its faction's worlds is one of the world's interiors or out in
    // its outside: VOID's streets, TECH's city plaza (WorldForm › Outside). Any leaves it to the level builder.
    public enum FormSetting
    {
        Any,
        Indoors,
        Outdoors,
    }
}
