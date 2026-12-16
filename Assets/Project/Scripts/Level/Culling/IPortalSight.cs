using UnityEngine;

namespace CGD.Level
{
    // What RoomPortals asks while it walks from doorway to doorway: whether a doorway can be
    // seen through the ones before it.
    public interface IPortalSight
    {
        // `within`: the part of the view still open at the doorway's room. `seen`: the part of
        // it the doorway box covers, which is all that is open in the room behind it. False when
        // the box can't be seen at all.
        bool TryNarrow(Bounds box, ScreenRect within, out ScreenRect seen);
    }
}
