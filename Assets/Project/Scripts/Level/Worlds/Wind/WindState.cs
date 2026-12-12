using UnityEngine;

namespace CGD.Level
{
    // The wind as the CGD/Level/Scatter shader reads it: which way it blows across the ground, how
    // hard (WindStrength) and how big its gusts are. Blended as the player walks between worlds.
    public readonly struct WindState
    {
        public WindState(Vector2 direction, WindStrength strength, float gustSize)
        {
            Direction = direction.sqrMagnitude > 1e-6f ? direction.normalized : Vector2.up;
            Strength  = strength;
            GustSize  = gustSize;
        }

        public static readonly WindState Still = new(Vector2.up, WindStrength.Still, 8f);

        // Unit length, across the ground (x, z).
        public Vector2      Direction { get; }
        public WindStrength Strength  { get; }
        // Metres across a gust.
        public float        GustSize  { get; }

        // The direction turns rather than shrinking through nothing, so a wind changing round
        // swings across.
        public static WindState Lerp(WindState from, WindState to, float t)
        {
            t = Mathf.Clamp01(t);
            float fromAngle = Mathf.Atan2(from.Direction.x, from.Direction.y) * Mathf.Rad2Deg;
            float toAngle   = Mathf.Atan2(to.Direction.x, to.Direction.y) * Mathf.Rad2Deg;
            float angle     = Mathf.LerpAngle(fromAngle, toAngle, t) * Mathf.Deg2Rad;
            return new WindState(new Vector2(Mathf.Sin(angle), Mathf.Cos(angle)),
                WindStrength.Lerp(from.Strength, to.Strength, t), Mathf.Lerp(from.GustSize, to.GustSize, t));
        }
    }
}
