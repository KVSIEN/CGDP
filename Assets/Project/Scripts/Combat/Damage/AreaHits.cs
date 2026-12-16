using System.Collections.Generic;
using UnityEngine;

namespace CGD.Combat
{
    // What a blast or burst around a point reaches: every damageable inside the sphere once, however
    // many hitboxes it has there, through its collider nearest the centre. The raw colliders stay
    // readable for pushing loose bodies.
    //
    // With a cover mask, only a target wholly behind cover is spared: its body (every hitbox of it
    // inside the sphere) is looked at from the centre by CoverCheck, the rule hit shapes share.
    //
    // Whatever the cover mask, a body behind a shield wall the blast meets the front of is spared
    // (ShieldBarrier.Shelters).
    //
    // One instance per caller, reused every query, so a blast allocates nothing.
    public sealed class AreaHits
    {
        private readonly Collider[] _colliders;
        private readonly CoverCheck _cover = new();
        private readonly List<AreaHit> _hits = new();
        // Per hit: the bounds of every collider of it inside the sphere.
        private readonly List<Bounds> _bodies = new();
        private readonly Dictionary<IDamageable, int> _indexOf = new();

        private Vector3 _center;

        public AreaHits(int capacity = 64) => _colliders = new Collider[capacity];

        public IReadOnlyList<AreaHit> Hits => _hits;

        // Every collider the last query overlapped, damageable or not, covered or not.
        public int ColliderCount { get; private set; }
        public Collider ColliderAt(int index) => _colliders[index];

        // coverMask: what blocks the blast (nothing = it reaches through walls).
        // ignore: a body never caught, with everything under it (the blast's own owner).
        // shelterFrom: where the hit comes from for shield walls (ShieldBarrier.Shelters), if not
        // the centre — a blow's attacker rather than the spot it lands on.
        public void Gather(Vector3 center, float radius, LayerMask mask, LayerMask coverMask = default, Transform ignore = null,
                           Vector3? shelterFrom = null)
        {
            _hits.Clear();
            _bodies.Clear();
            _indexOf.Clear();
            _center = center;
            _cover.Begin(center, coverMask);
            ColliderCount = Physics.OverlapSphereNonAlloc(center, radius, _colliders, mask, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < ColliderCount; i++)
            {
                Collider collider = _colliders[i];
                if (ignore != null && collider.transform.IsChildOf(ignore)) continue;

                IDamageable target = Hitbox.FindDamageable(collider);
                if (target == null) continue;

                Vector3 point = collider.ClosestPoint(center);
                float distance = Vector3.Distance(center, point);
                if (distance > radius) continue;

                if (_indexOf.TryGetValue(target, out int index))
                {
                    Bounds body = _bodies[index];
                    body.Encapsulate(collider.bounds);
                    _bodies[index] = body;
                    if (distance < _hits[index].Distance) _hits[index] = new AreaHit(target, collider, point, distance);
                    continue;
                }

                _indexOf[target] = _hits.Count;
                _hits.Add(new AreaHit(target, collider, point, distance));
                _bodies.Add(collider.bounds);
            }

            DropSheltered(shelterFrom ?? center);
            if (!_cover.IsActive) return;

            for (int i = _hits.Count - 1; i >= 0; i--)
            {
                if (_cover.IsExposed(_hits[i].Point, _bodies[i])) continue;
                _hits.RemoveAt(i);
                _bodies.RemoveAt(i);
            }
        }

        // Bodies behind a shield wall the hit comes at the front of. The wall itself is still hit.
        private void DropSheltered(Vector3 from)
        {
            for (int i = _hits.Count - 1; i >= 0; i--)
            {
                if (_hits[i].Target is ShieldBarrier || !ShieldBarrier.Shelters(from, _bodies[i].center)) continue;
                _hits.RemoveAt(i);
                _bodies.RemoveAt(i);
            }
        }

        // Whether the last query's blast reaches this collider past its cover (always, without a
        // cover mask): for pushing the loose bodies it overlapped.
        public bool Reaches(Collider collider) =>
            _cover.IsExposed(collider.ClosestPoint(_center), collider.bounds);
    }
}
