namespace CGD.Items
{
    // What a resource is made of, the axis a faction's ground leans on (ResourceLean): each
    // faction finds one material often, one now and then and one rarely. Apart from
    // ResourceCategory, which is how processed it is. Other: none of the three, never leaned.
    public enum ResourceMaterial
    {
        Other    = 0,
        Metal    = 1,
        Chemical = 2,   // minerals and gases
        Organic  = 3,
    }
}
