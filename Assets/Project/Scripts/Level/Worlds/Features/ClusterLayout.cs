namespace CGD.Level
{
    // How a cluster's pieces (ClusterFeature) stand round its centre.
    public enum ClusterLayout
    {
        Ring,  // on the eight spots a reach from the centre, in any order: tents round a fire, stones in a circle
        Rows,  // a tile grid at a spacing, nearest the centre first, all facing the way in: headstones, stones in raked gravel
        Walls, // against the site's walls, in any order, each facing away from its wall: an ossuary's niches
    }
}
