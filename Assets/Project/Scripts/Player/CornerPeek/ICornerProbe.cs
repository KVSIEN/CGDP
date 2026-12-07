using UnityEngine;

namespace CGD.Player
{
    // Looks around the eye for CornerPeek. Split from the lean itself so the lean's timing
    // and limits can be tested without a physics scene.
    public interface ICornerProbe
    {
        // yaw: the view's heading in degrees. lookForCorners false: only the room beside the
        // eye is measured (enough to ease an existing lean out safely).
        CornerSample Sample(Vector3 eye, float yaw, bool lookForCorners);
    }
}
