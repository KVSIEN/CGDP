using UnityEngine;

namespace CGD.Combat
{
    // Whether a collider is fixed scenery — something that stays put and shelters or blocks
    // a view — rather than a target or a loose object. Anything that can be hurt (characters,
    // destructibles, shield walls) and anything physics moves around doesn't count; kinematic
    // bodies (doors, lifts) do, since they hold their place under physics.
    public static class Scenery
    {
        public static bool IsSolid(Collider collider)
        {
            if (Hitbox.FindDamageable(collider) != null) return false;
            Rigidbody body = collider.attachedRigidbody;
            return body == null || body.isKinematic;
        }
    }
}
