using System.Collections.Generic;
using UnityEngine;
using CGD.Core;
using CGD.Impacts;

namespace CGD.Combat
{
    // Swept-raycast projectile that advances per frame (not per FixedUpdate) for smooth
    // motion. Pool-friendly: always releases, never destroys.
    //
    // Its ProjectileProfile (the prefab's, or one the launch passes) decides how it flies and
    // turns (ProjectileMotion works that out), what it does on meeting scenery, and what sets
    // it off; its profile's Payload does the going off. Fire one with Projectile.Spawn.
    public class Projectile : MonoBehaviour
    {
        private const float SearchInterval    = 0.2f;  // seconds between looks for a new homing target
        private const float ProximityInterval = 0.1f;  // seconds between checks of a proximity trigger
        private const float RestSpeed      = 1f;    // below this a bounce comes to rest instead
        private const float SurfaceGap     = 0.02f; // metres it sits off a surface it bounced off or rests on

        private static readonly RaycastHit[] _hitBuffer = new RaycastHit[16];
        private static readonly HitDistanceComparer _distanceComparer = new();

        [Tooltip("How this projectile behaves unless its launch passes another. Empty = a plain round")]
        [SerializeField] private ProjectileProfile _profile;

        private readonly ProjectileMotion _motion = new();
        private ProjectileLaunch  _launch;
        private ProjectileProfile _active;
        private float         _age;
        private float         _distance;
        private Transform     _owner;
        private Vector3       _origin;
        private TrailRenderer _trail;
        private int           _piercesLeft;
        private int           _bouncesLeft;
        // Who it has already passed through this flight: hit once each, then ignored.
        private readonly List<IDamageable> _pierced = new();

        // Resting: lying where it stopped, or riding along with what it stuck to, until its fuse,
        // a target coming close, or its lifetime ends it.
        private bool       _resting;
        private Transform  _stuckTo;
        private Vector3    _stuckPosition;
        private Quaternion _stuckRotation;

        private Collider _target;
        private float    _nextTargetSearch;
        private float    _nextProximityCheck;

        // It struck something, at this point with this surface normal — for effects on the shot
        // itself (a burst where it lands). Raised for each target it passes through, each bounce,
        // and the hit that ends its flight.
        public event System.Action<Vector3, Vector3> Impacted;

        private void Awake()
        {
            if (TryGetComponent<Rigidbody>(out var rb))     rb.isKinematic = true;
            if (TryGetComponent<Collider>(out var col))     col.isTrigger  = true;
            TryGetComponent(out _trail);
        }

        // How it behaves when a launch passes no profile of its own.
        public ProjectileProfile DefaultProfile => _profile != null ? _profile : ProjectileProfile.Plain;

        // Spawns a pooled projectile at `position` facing its launch velocity and starts its flight.
        // Null (with the instance released again) when the prefab has no Projectile.
        public static Projectile Spawn(GameObject prefab, Vector3 position, in ProjectileLaunch launch)
        {
            if (prefab == null) return null;

            Quaternion facing = launch.Velocity.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(launch.Velocity) : Quaternion.identity;
            GameObject go     = PrefabPool.Spawn(prefab, position, facing);
            if (!go.TryGetComponent(out Projectile projectile))
            {
                Debug.LogWarning($"{prefab.name} has no Projectile component, so it can't be fired.", prefab);
                PrefabPool.Release(go);
                return null;
            }

            projectile.Launch(launch);
            return projectile;
        }

        // Starts a flight. The projectile passes through its own shooter and any trigger
        // colliders, and stops on the first non-trigger it hits — or, with Pierce, carries on
        // through that many targets first.
        public void Launch(in ProjectileLaunch launch)
        {
            _launch      = launch;
            _active      = launch.Profile != null ? launch.Profile : DefaultProfile;
            _age         = 0f;
            _distance    = launch.DistanceTravelled;
            _owner       = OwnerBody(launch.Damage.Source.Owner);
            _origin      = transform.position;
            _piercesLeft = launch.Pierce;
            _bouncesLeft = _active.Contact.MaxBounces;
            _pierced.Clear();
            _resting     = false;
            _stuckTo     = null;
            _target      = null;
            _nextTargetSearch   = 0f;
            _nextProximityCheck = 0f;

            // A pooled instance still holds the trail of its last flight, which would
            // otherwise streak across the map from wherever that round died.
            if (_trail != null) _trail.Clear();

            _motion.Begin(_active, launch.Velocity, launch.Gravity, transform.position, Anchor);
            transform.rotation = _motion.Facing(transform.rotation, 0f);
        }

        // What an orbit circles: the shooter, or where it was fired from when it has none.
        private Vector3 Anchor => _owner != null ? _owner.position : _origin;

        private void Update()
        {
            float dt = Time.deltaTime;

            _age += dt;
            if (_age >= _launch.Lifetime)
            {
                Expire();
                return;
            }

            if (TriggeredInPlace())
            {
                GoOff(transform.position, Vector3.zero, null);
                return;
            }

            if (_resting) FollowWhatItStuckTo();
            else          Fly(dt);
        }

        private void Fly(float dt)
        {
            bool    seeking = TrySeek(out Vector3 aim);
            Vector3 step    = _motion.Step(dt, _age, transform.position, Anchor, seeking, aim);
            float   length    = step.magnitude;
            float   remaining = _launch.MaxDistance - _distance;

            // Stop at max range itself rather than wherever the next frame boundary lands.
            bool spent = length >= remaining;
            if (spent && length > 0f) step *= remaining / length;

            // Each target it passes through is struck in turn along this step, until something stops it.
            Vector3 start = transform.position;
            Vector3 rest  = step;
            while (TrySweep(start, rest, out RaycastHit hit))
            {
                Vector3 direction = rest.normalized;
                float   along     = step.magnitude - rest.magnitude + hit.distance;
                Strike(hit, _distance + along, direction);

                IDamageable struck = Hitbox.FindDamageable(hit.collider);
                Impacted?.Invoke(hit.point, hit.normal);

                if (!TryPassThrough(struck))
                {
                    _distance += along;
                    Land(hit, start + direction * hit.distance, struck);
                    return;
                }

                start += direction * hit.distance;
                rest  -= direction * hit.distance;
            }

            transform.position += step;
            _distance          += spent ? remaining : length;
            transform.rotation  = _motion.Facing(transform.rotation, dt);

            if (spent) Expire();
        }

        // The round's own hit on whatever it met: damage scaled by how far it had flown, the impact
        // report, and a shove for a loose body.
        private void Strike(RaycastHit hit, float distance, Vector3 direction)
        {
            Hitbox.ApplyHit(hit.collider, _launch.Damage.WithDamageScale(_launch.Falloff.Evaluate(distance)), hit.point);
            ImpactEvents.Report(hit.point, hit.normal, hit.collider, ImpactKind.Bullet, _launch.Damage.Source);

            float force = _active.Contact.ImpactForce;
            Rigidbody body = hit.rigidbody;
            if (force > 0f && body != null && !body.isKinematic)
                body.AddForceAtPosition(direction * force, hit.point, ForceMode.Impulse);
        }

        // Its flight met something it doesn't pass through. `centre` is where the round itself was
        // at the moment of contact. Scenery can be bounced off; otherwise it goes off, or comes to
        // rest to wait for its fuse, or is gone.
        private void Land(RaycastHit hit, Vector3 centre, IDamageable struck)
        {
            ProjectileContact contact = _active.Contact;
            bool onCharacter = struck != null;

            if (!onCharacter && contact.On == ProjectileContact.Mode.Bounce && _bouncesLeft > 0 &&
                _motion.TryBounce(hit.normal, RestSpeed))
            {
                _bouncesLeft--;
                transform.position = centre + hit.normal * SurfaceGap;
                return;
            }

            if (_active.Fuse.OnImpact)
            {
                GoOff(hit.point, hit.normal, struck);
                return;
            }

            bool sticks = contact.On == ProjectileContact.Mode.Stick;
            if (!sticks && !_active.Fuse.WaitsAtRest)
            {
                Despawn();
                return;
            }

            // Lying on a character means riding along with them, not hanging in the air where they were.
            Rest(centre + hit.normal * SurfaceGap, sticks || onCharacter ? hit.collider.transform : null);
        }

        private void Rest(Vector3 position, Transform stickTo)
        {
            _motion.Stop();
            _resting           = true;
            transform.position = position;
            _stuckTo           = stickTo;
            if (stickTo == null) return;

            _stuckPosition = stickTo.InverseTransformPoint(position);
            _stuckRotation = Quaternion.Inverse(stickTo.rotation) * transform.rotation;
        }

        // Once what it stuck to is gone (a body returned to the pool), it stays where it last was.
        private void FollowWhatItStuckTo()
        {
            if (_stuckTo == null) return;
            if (!_stuckTo.gameObject.activeInHierarchy)
            {
                _stuckTo = null;
                return;
            }

            transform.SetPositionAndRotation(_stuckTo.TransformPoint(_stuckPosition), _stuckTo.rotation * _stuckRotation);
        }

        // Its timer ran out, or (once armed) a target came close enough.
        private bool TriggeredInPlace()
        {
            ProjectileFuse fuse = _active.Fuse;
            if (fuse.HasTimer && _age >= fuse.Timer) return true;
            if (!fuse.HasProximity || _age < fuse.ProximityArmTime || _age < _nextProximityCheck) return false;

            _nextProximityCheck = _age + ProximityInterval;
            return ProjectileTargeting.TryFind(transform.position, Vector3.zero, fuse.Proximity, 180f,
                _launch.HitMask, _launch.Damage.Source, _owner, out _);
        }

        // Homing: keeps its target while it lives, looking for a new one now and then once it's lost.
        private bool TrySeek(out Vector3 aim)
        {
            aim = default;
            ProjectileHoming homing = _active.Homing;
            if (!homing.Enabled || _motion.Orbiting || _age < homing.Delay) return false;

            if (!ProjectileTargeting.IsHostile(_target, _launch.Damage.Source))
            {
                _target = null;
                if (_age < _nextTargetSearch) return false;

                _nextTargetSearch = _age + SearchInterval;
                if (!ProjectileTargeting.TryFind(transform.position, _motion.Velocity, homing.Range, homing.Cone,
                        _launch.HitMask, _launch.Damage.Source, _owner, out _target))
                    return false;
            }

            aim = _target.bounds.center;
            return true;
        }

        private void GoOff(Vector3 point, Vector3 normal, IDamageable direct)
        {
            _active.Payload.GoOff(new PayloadHit
            {
                Point          = point,
                Normal         = normal,
                Heading        = _motion.Velocity,
                Damage         = _launch.Damage,
                HitMask        = _launch.HitMask,
                Owner          = _owner,
                Spared         = direct,
                FallbackRadius = _launch.BlastRadius,
                Gravity        = _launch.Gravity,
                HitRadius      = _launch.HitRadius,
                Generation     = _launch.Generation,
            });
            // The launcher's own patch of ground (an enemy's poison spit), besides any the payload leaves.
            PayloadZone.Leave(_launch.ZonePrefab, _launch.Zone, point, _launch.HitMask, _launch.Damage);
            Despawn();
        }

        // Its lifetime or range ran out.
        private void Expire()
        {
            if (_active.Fuse.OnExpire) GoOff(transform.position, Vector3.zero, null);
            else                       Despawn();
        }

        // A target (not scenery) with pierces left: it carries on, and won't strike that target again.
        private bool TryPassThrough(IDamageable target)
        {
            if (_piercesLeft <= 0 || target == null) return false;

            _pierced.Add(target);
            _piercesLeft--;
            return true;
        }

        private bool AlreadyPierced(Collider collider)
        {
            if (_pierced.Count == 0) return false;
            IDamageable target = Hitbox.FindDamageable(collider);
            return target != null && _pierced.Contains(target);
        }

        private void Despawn() => PrefabPool.Release(gameObject);

        // The shooter's whole character (its HealthManager and everything under it), so a
        // round fired from a weapon or hand never hits its own body. Not the hierarchy root:
        // characters grouped under a shared parent (a scene's Enemies object) must still be
        // able to hit each other.
        private static Transform OwnerBody(GameObject owner)
        {
            if (owner == null) return null;
            var health = owner.GetComponentInParent<HealthManager>();
            return health != null ? health.transform : owner.transform;
        }

        // Casts along the intended step and returns the first hit that is not the shooter,
        // ignoring trigger volumes so pickups and interaction zones don't stop the round, and
        // flying on through a one-way barrier it was fired from behind.
        private bool TrySweep(Vector3 start, Vector3 step, out RaycastHit hit)
        {
            hit = default;
            float distance = step.magnitude;
            if (distance <= 0f) return false;

            int count = _launch.HitRadius > 0f
                ? Physics.SphereCastNonAlloc(start, _launch.HitRadius, step / distance, _hitBuffer, distance, _launch.HitMask, QueryTriggerInteraction.Ignore)
                : Physics.RaycastNonAlloc(start, step / distance, _hitBuffer,
                distance, _launch.HitMask, QueryTriggerInteraction.Ignore);
            if (count == 0) return false;

            System.Array.Sort(_hitBuffer, 0, count, _distanceComparer);

            for (int i = 0; i < count; i++)
            {
                if (_owner != null && _hitBuffer[i].collider.transform.IsChildOf(_owner))
                    continue;
                if (AlreadyPierced(_hitBuffer[i].collider))
                    continue;
                if (ShieldBarrier.PassesThrough(_hitBuffer[i].collider, step, start))
                    continue;
                hit = _hitBuffer[i];
                // A sphere that starts inside something reports no point: use where it was.
                if (hit.distance <= 0f)
                {
                    hit.point  = start;
                    hit.normal = -step / distance;
                }
                return true;
            }
            return false;
        }

        private class HitDistanceComparer : IComparer<RaycastHit>
        {
            public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
        }
    }
}
