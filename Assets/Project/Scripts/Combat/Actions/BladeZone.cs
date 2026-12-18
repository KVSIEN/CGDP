using System;
using UnityEngine;

namespace CGD.Combat
{
    // A stretch of a swinging blade that hits harder or softer than the rest: a sword's tip, an
    // axe's bit, the weak part near the hilt. From and To are fractions of the blade's length,
    // 0 at its near end and 1 at its far end.
    [Serializable]
    public struct BladeZone
    {
        [Range(0f, 1f)] public float From;
        [Range(0f, 1f)] public float To;
        [Tooltip("× the swing's damage for a hit landing in this stretch")]
        [Min(0f)] public float Damage;

        public BladeZone(float from, float to, float damage)
        {
            From   = from;
            To     = to;
            Damage = damage;
        }

        public bool Contains(float along) => along >= Mathf.Min(From, To) && along <= Mathf.Max(From, To);

        // The multiplier for a hit `along` the blade: the first zone holding it, else 1.
        public static float DamageAt(BladeZone[] zones, float along)
        {
            if (zones == null) return 1f;
            foreach (BladeZone zone in zones)
                if (zone.Contains(along)) return zone.Damage;
            return 1f;
        }
    }
}
