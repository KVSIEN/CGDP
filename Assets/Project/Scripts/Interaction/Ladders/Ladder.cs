using UnityEngine;

namespace CGD.Interaction
{
    // A ladder the player climbs (PlayerMovement.StartClimb, from a LadderGrip at either end):
    // a vertical run from Bottom to Top, its rungs facing Facing, the climber held in front of
    // them; at the top they step off onto Exit. All in world space, set once by what builds it.
    public class Ladder : MonoBehaviour
    {
        [SerializeField] private Vector3 _bottom;
        [SerializeField] private Vector3 _top;
        [SerializeField] private Vector3 _exit;
        [SerializeField] private Vector3 _facing = Vector3.forward;

        public Vector3 Bottom => _bottom;
        public Vector3 Top    => _top;
        public Vector3 Exit   => _exit;
        public Vector3 Facing => _facing;

        // `bottom` and `top`: the foot of the rails on the lower floor and their head at the upper
        // floor; `exit`: where the climber stands once off; `facing`: out from the rungs.
        public void Configure(Vector3 bottom, Vector3 top, Vector3 exit, Vector3 facing)
        {
            _bottom = bottom;
            _top    = top;
            _exit   = exit;
            _facing = Vector3.ProjectOnPlane(facing, Vector3.up).normalized;
        }

        // Where a climber's feet are held at a height: in front of the rungs, this far off them.
        public Vector3 HoldAt(float height, float standOff) =>
            new(_bottom.x + _facing.x * standOff, height, _bottom.z + _facing.z * standOff);
    }
}
