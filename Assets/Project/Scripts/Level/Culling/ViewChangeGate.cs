using UnityEngine;

namespace CGD.Level
{
    // Tells RoomCuller whether the view moved enough since its last full check to be worth
    // another: what a camera sees through doorways is a function of where it is, where it points,
    // how wide it sees and which room the player is in, so a view that hasn't changed needs no
    // portal walk. The thresholds are small enough to stay inside the check's own 0.1 s lag.
    public class ViewChangeGate
    {
        private readonly float _sqrMoveMetres;
        private readonly float _turnDegrees;
        private readonly float _fovDegrees;

        private bool _known;
        private Vector3 _position;
        private Quaternion _rotation;
        private float _fov;
        private int _room;

        public ViewChangeGate(float moveMetres, float turnDegrees, float fovDegrees)
        {
            _sqrMoveMetres = moveMetres * moveMetres;
            _turnDegrees   = turnDegrees;
            _fovDegrees    = fovDegrees;
        }

        // True, and remembered as the view to compare with next, when it differs from the last
        // one that returned true (or after Invalidate).
        public bool HasChanged(Vector3 position, Quaternion rotation, float fov, int room)
        {
            bool same = _known
                && room == _room
                && (position - _position).sqrMagnitude <= _sqrMoveMetres
                && Mathf.Abs(fov - _fov) <= _fovDegrees
                && Quaternion.Angle(rotation, _rotation) <= _turnDegrees;
            if (same) return false;

            _known    = true;
            _position = position;
            _rotation = rotation;
            _fov      = fov;
            _room     = room;
            return true;
        }

        // The next view counts as changed, whatever it is (the culling was off, or the camera was).
        public void Invalidate() => _known = false;
    }
}
