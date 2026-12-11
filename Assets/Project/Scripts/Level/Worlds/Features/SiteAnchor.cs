namespace CGD.Level
{
    // Where on a compound's outline (CompoundFeature) one of its parts stands.
    public enum SiteAnchor
    {
        Centre = 0,   // the middle (a keep, a chapel); a part building round its site's edge (a curtain wall) takes the whole outline
        Corners = 1,  // each corner inside the outline, those farthest from the way in first (towers)
        Front = 2,    // the middle of the side facing the way in (a gatehouse)
        Back = 3,     // the middle of the side across from it
    }
}
