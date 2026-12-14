using UnityEngine;

namespace CGD.Combat
{
    // How a projectile behaves once it leaves the launcher: how it flies (weight, drag, thrust),
    // how it turns, whether it orbits or seeks, what it does on contact (stops, bounces, sticks),
    // what sets it off (impact, fuse, proximity, running out) and what it does then (its Payload:
    // a blast, a lingering patch of ground, a cluster of smaller rounds). The launcher still decides damage, aim, speed and range.
    //
    // A Projectile prefab carries a default profile; a launch can pass another to override it.
    // A projectile with neither flies as a plain round: straight-line drag-free flight under the
    // launch's gravity, stopping (and splashing, when the launch has a blast radius) on the first hit.
    [CreateAssetMenu(fileName = "ProjectileProfile", menuName = "CGD/Combat/Projectile Profile")]
    public class ProjectileProfile : ScriptableObject
    {
        public ProjectileFlight  Flight  = new();
        public ProjectileSpin    Spin    = new();
        public ProjectileOrbit   Orbit   = new();
        public ProjectileHoming  Homing  = new();
        public ProjectileContact Contact = new();
        public ProjectileFuse    Fuse    = new();
        [Tooltip("What it does when it goes off: blast, lingering ground, cluster")]
        public Payload           Payload = new();

        private static ProjectileProfile _plain;

        // The profile of a projectile that has none: every group left at its defaults.
        public static ProjectileProfile Plain
        {
            get
            {
                if (_plain != null) return _plain;
                _plain = CreateInstance<ProjectileProfile>();
                _plain.name      = "Plain";
                _plain.hideFlags = HideFlags.HideAndDontSave;
                return _plain;
            }
        }
    }
}
