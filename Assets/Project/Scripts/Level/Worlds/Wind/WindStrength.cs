using System;
using UnityEngine;

namespace CGD.Level
{
    // How hard the wind blows at one end of a WindProfile (its breeze or its storm). Shares are of
    // each element's own length, so a reed sways further than a lawn in the same wind.
    [Serializable]
    public struct WindStrength
    {
        [Tooltip("How far everything leans downwind all the time, as a share of its length")]
        [Range(0f, 1f)] public float Lean;
        [Tooltip("How much further it leans at the peak of a gust, as a share of its length")]
        [Range(0f, 1f)] public float Gust;
        [Tooltip("Metres a second the gusts travel across the ground")]
        [Min(0f)] public float GustSpeed;
        [Tooltip("How hard leaves and tips shiver (each element's own Flutter times this)")]
        [Range(0f, 1f)] public float Flutter;

        public WindStrength(float lean, float gust, float gustSpeed, float flutter)
        {
            Lean      = lean;
            Gust      = gust;
            GustSpeed = gustSpeed;
            Flutter   = flutter;
        }

        public static readonly WindStrength Still = new(0f, 0f, 0f, 0f);

        public static WindStrength Lerp(WindStrength from, WindStrength to, float t) => new(
            Mathf.Lerp(from.Lean, to.Lean, t),
            Mathf.Lerp(from.Gust, to.Gust, t),
            Mathf.Lerp(from.GustSpeed, to.GustSpeed, t),
            Mathf.Lerp(from.Flutter, to.Flutter, t));
    }
}
