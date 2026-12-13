using UnityEngine;

namespace CGD.Combat
{
    // How one projectile moves and turns, frame by frame, from its profile: ballistic flight
    // (gravity, drag, thrust, a speed cap, steering toward a target) or circling an anchor.
    // It only works out where the round wants to go; Projectile sweeps that path for hits and
    // decides what happens when it meets something.
    public sealed class ProjectileMotion
    {
        private ProjectileProfile _profile;
        private float   _gravity;
        private float   _launchSpeed;
        private bool    _orbiting;
        private float   _orbitAngle;    // degrees around the anchor
        private float   _orbitRadius;   // metres, easing out toward the profile's radius
        private float   _orbitHeight;   // metres above the anchor
        private float   _roll;          // degrees rolled so far (Spiral)
        private Vector3 _tumbleAxis;

        public Vector3 Velocity { get; private set; }
        public bool    Orbiting => _orbiting;

        // Starts a flight at `position`, launched with `velocity`; `anchor` is what an orbit circles.
        public void Begin(ProjectileProfile profile, Vector3 velocity, float launchGravity, Vector3 position, Vector3 anchor)
        {
            _profile     = profile;
            _gravity     = profile.Flight.GravityFor(launchGravity);
            _launchSpeed = velocity.magnitude;
            _roll        = 0f;
            _tumbleAxis  = TumbleAxis(velocity);
            Velocity     = velocity;

            _orbiting = profile.Orbit.Enabled;
            if (_orbiting) BeginOrbit(position - anchor, velocity);
        }

        // Where it moves this frame. `target` is a point it steers toward, if it has one.
        public Vector3 Step(float dt, float age, Vector3 position, Vector3 anchor, bool hasTarget, Vector3 target)
        {
            if (_orbiting)
            {
                ProjectileOrbit orbit = _profile.Orbit;
                if (orbit.Duration <= 0f || age < orbit.Duration) return OrbitStep(dt, position, anchor);
                Release();
            }

            ProjectileFlight flight   = _profile.Flight;
            Vector3          velocity = Velocity;

            if (hasTarget)
                velocity = Vector3.RotateTowards(velocity, target - position, _profile.Homing.TurnRate * Mathf.Deg2Rad * dt, 0f);
            if (flight.ThrustsAt(age))
                velocity += Heading(velocity) * (flight.Thrust * dt);
            if (flight.Drag > 0f)
                velocity *= Mathf.Exp(-flight.Drag * dt);
            if (flight.MaxSpeed > 0f)
                velocity = Vector3.ClampMagnitude(velocity, flight.MaxSpeed);

            // Semi-implicit Euler: apply gravity first, then move by the new velocity.
            // Simpler than the exact ballistic formula and stable at the step sizes we use.
            velocity += Vector3.down * (_gravity * dt);
            Velocity  = velocity;
            return velocity * dt;
        }

        // Rebounds off a surface, keeping the profile's share of its speed, unless that leaves it
        // slower than `minSpeed`. An orbiting round is knocked out of its orbit.
        public bool TryBounce(Vector3 normal, float minSpeed)
        {
            Vector3 rebound = Vector3.Reflect(Velocity, normal) * _profile.Contact.Bounciness;
            if (rebound.sqrMagnitude < minSpeed * minSpeed) return false;

            _orbiting = false;
            Velocity  = rebound;
            return true;
        }

        public void Stop()
        {
            _orbiting = false;
            Velocity  = Vector3.zero;
        }

        // Which way the body points after this frame, from the way it was pointing.
        public Quaternion Facing(Quaternion current, float dt)
        {
            ProjectileSpin spin = _profile.Spin;
            switch (spin.Facing)
            {
                case ProjectileSpin.Mode.Fixed:
                    return current;
                case ProjectileSpin.Mode.Tumble:
                    return Quaternion.AngleAxis(spin.Rate * dt, _tumbleAxis) * current;
                case ProjectileSpin.Mode.Spiral:
                    _roll += spin.Rate * dt;
                    return Moving ? Quaternion.LookRotation(Velocity) * Quaternion.Euler(0f, 0f, _roll) : current;
                default:
                    return Moving ? Quaternion.LookRotation(Velocity) : current;
            }
        }

        private bool Moving => Velocity.sqrMagnitude > 0.0001f;

        private void BeginOrbit(Vector3 offset, Vector3 velocity)
        {
            var flat = new Vector2(offset.x, offset.z);
            // Launched from (almost) the anchor itself: start on the side it was aimed at.
            if (flat.sqrMagnitude < 0.0001f) flat = new Vector2(velocity.x, velocity.z);

            _orbitHeight = offset.y;
            _orbitRadius = new Vector2(offset.x, offset.z).magnitude;
            _orbitAngle  = Mathf.Atan2(flat.y, flat.x) * Mathf.Rad2Deg;
        }

        // Around the anchor at its rate, easing out to its radius at launch speed.
        private Vector3 OrbitStep(float dt, Vector3 position, Vector3 anchor)
        {
            ProjectileOrbit orbit = _profile.Orbit;
            _orbitAngle += orbit.Rate * dt;
            _orbitRadius = Mathf.MoveTowards(_orbitRadius, orbit.Radius, Mathf.Max(_launchSpeed, 1f) * dt);

            float   angle = _orbitAngle * Mathf.Deg2Rad;
            Vector3 next  = anchor + new Vector3(Mathf.Cos(angle) * _orbitRadius, _orbitHeight, Mathf.Sin(angle) * _orbitRadius);
            Vector3 step  = next - position;
            if (dt > 0f) Velocity = step / dt;
            return step;
        }

        // Leaves the orbit along the way it was circling, at launch speed.
        private void Release()
        {
            _orbiting = false;
            float   angle   = _orbitAngle * Mathf.Deg2Rad;
            Vector3 tangent = new Vector3(-Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * Mathf.Sign(_profile.Orbit.Rate);
            Velocity = tangent * _launchSpeed;
        }

        private static Vector3 Heading(Vector3 velocity) =>
            velocity.sqrMagnitude > 0.0001f ? velocity.normalized : Vector3.forward;

        // Any axis across its flight, so it turns end over end rather than spinning like a drill.
        private static Vector3 TumbleAxis(Vector3 velocity)
        {
            Vector3 axis = Vector3.Cross(Heading(velocity), Random.onUnitSphere);
            return axis.sqrMagnitude > 0.0001f ? axis.normalized : Vector3.right;
        }
    }
}
