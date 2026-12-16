using UnityEngine;

namespace CGD.Combat
{
    // A shot's straight line: the first thing it hits, flying on through any one-way barrier it
    // was fired from behind (ShieldBarrier). Every hitscan shot goes through here so a shield
    // wall treats the player's and the enemies' fire alike.
    public static class ShotRay
    {
        public static bool Cast(Vector3 origin, Vector3 direction, out RaycastHit hit, float range, int mask) =>
            new ShotTrace(origin, direction, range, mask).Next(out hit);
    }

    // Walks a shot's line hit by hit, nearest first, skipping barriers the shot passes through.
    // Each hit is one physics ray that resumes just past the last, so the nearest hit is always
    // the nearest (a fixed-size buffer filled in no particular order can miss it on a long ray
    // through a crowded level), a shot that stops at its first hit costs a single ray, and
    // nothing is allocated or shared between shots.
    public struct ShotTrace
    {
        // How far past a hit the next ray starts, so it can't hit the same surface again.
        private const float Resume = 0.001f;

        private readonly Vector3 _origin;
        private readonly Vector3 _direction;
        private readonly float   _range;
        private readonly int     _mask;
        private Vector3 _from;
        private float   _travelled;

        public ShotTrace(Vector3 origin, Vector3 direction, float range, int mask)
        {
            _origin    = origin;
            _direction = direction;
            _range     = range;
            _mask      = mask;
            _from      = origin;
            _travelled = 0f;
        }

        // The next thing the shot hits, its distance measured from where the shot began.
        // False once nothing more lies within range.
        public bool Next(out RaycastHit hit)
        {
            while (_travelled < _range &&
                   Physics.Raycast(_from, _direction, out hit, _range - _travelled, _mask, QueryTriggerInteraction.Ignore))
            {
                hit.distance += _travelled;
                _from         = hit.point + _direction * Resume;
                _travelled    = hit.distance + Resume;
                if (!ShieldBarrier.PassesThrough(hit.collider, _direction, _origin)) return true;
            }

            hit = default;
            return false;
        }
    }
}
