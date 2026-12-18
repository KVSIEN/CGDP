namespace CGD.Feedback
{
    // What a hit marker confirms. Lives beside HitMarkerFeed rather than on the HUD, so the
    // bus doesn't depend on the screen that listens to it.
    public enum HitMarkerKind { Hit, Critical, Kill, SweetSpot }
}
