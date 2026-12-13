using System;
using UnityEngine;

namespace CGD.Combat
{
    // Circling its shooter instead of flying away: a ring of blades or orbs that hits whatever it
    // passes through, then (optionally) flies off along the way it was going. It circles at the
    // height it was launched from, easing out to its radius at the launch speed. A projectile
    // with no shooter circles the point it was launched from.
    [Serializable]
    public class ProjectileOrbit
    {
        [Tooltip("Metres from the shooter it circles at (0 = no orbit)")]
        [Min(0f)] public float Radius = 0f;
        [Tooltip("Degrees per second around the shooter; negative circles the other way")]
        public float Rate = 180f;
        [Tooltip("Seconds it circles before flying off along its path at launch speed (0 = circles for its whole lifetime)")]
        [Min(0f)] public float Duration = 0f;

        public bool Enabled => Radius > 0f && !Mathf.Approximately(Rate, 0f);
    }
}
