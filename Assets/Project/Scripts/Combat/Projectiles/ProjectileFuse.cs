using System;
using UnityEngine;

namespace CGD.Combat
{
    // What sets a projectile off. Going off means its payload: its blast, any lingering zone the
    // launch carries, and its cluster. Without any of those it just disappears.
    //
    // A round that comes to rest without going off (no impact trigger) waits where it lies, or where
    // it stuck, for its fuse or a target to come close; with neither it disappears.
    [Serializable]
    public class ProjectileFuse
    {
        [Tooltip("Goes off where its flight ends: on a character, or on scenery once it stops, sticks or runs out of bounces")]
        public bool OnImpact = true;
        [Tooltip("Seconds after launch it goes off wherever it is — in the air, lying still or stuck (0 = no timer)")]
        [Min(0f)] public float Timer = 0f;
        [Tooltip("Goes off when a character it can hurt comes this many metres close (0 = off)")]
        [Min(0f)] public float Proximity = 0f;
        [Tooltip("Seconds after launch before the proximity trigger arms, so it doesn't go off on the shooter's allies")]
        [Min(0f)] public float ProximityArmTime = 0.3f;
        [Tooltip("Goes off when its lifetime or range runs out instead of just disappearing")]
        public bool OnExpire = false;

        public bool HasTimer     => Timer > 0f;
        public bool HasProximity => Proximity > 0f;
        // Something other than the impact itself can still set it off once it rests.
        public bool WaitsAtRest  => HasTimer || HasProximity;
    }
}
