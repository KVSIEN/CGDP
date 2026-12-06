using UnityEngine;

namespace CGD.Level
{
    // Which way a faction leans the floor it tops up (ElevationBudget): how much of the room to
    // take off level, and how much likelier raising options are than sinking ones. Neutral keeps
    // the budget's own share and weights, so a room built with it draws exactly as before.
    public readonly struct ElevationLean
    {
        public static readonly ElevationLean Neutral = new(1f, 1f, 1f);

        // High ground at its full level: TECH holds perches, BIO digs hollows.
        private static readonly ElevationLean High = new(1.5f, 1.5f, 0.25f);
        private static readonly ElevationLean Low  = new(1f, 0.25f, 3f);

        public ElevationLean(float shareScale, float raiseWeight, float sinkWeight)
        {
            ShareScale  = shareScale;
            RaiseWeight = raiseWeight;
            SinkWeight  = sinkWeight;
        }

        // Multiplies the share of the floor the budget tops a room up to.
        public float ShareScale  { get; }
        public float RaiseWeight { get; }
        public float SinkWeight  { get; }

        // The lean of a high-ground level, moved toward neutral by `strength` (1 = the level's own).
        public static ElevationLean For(TraitPriority highGround, float strength)
        {
            ElevationLean full = highGround switch
            {
                TraitPriority.High => High,
                TraitPriority.Low  => Low,
                _                  => Neutral,
            };
            if (strength >= 1f) return full;

            float t = Mathf.Clamp01(strength);
            return new ElevationLean(Mathf.Lerp(1f, full.ShareScale, t), Mathf.Lerp(1f, full.RaiseWeight, t), Mathf.Lerp(1f, full.SinkWeight, t));
        }

        // What an option's weight is multiplied by: by the way its rule takes the floor (an
        // IElevationRule's direction); a rule that may go either way keeps its weight.
        public float WeightOf(RoomStructureRule rule)
        {
            int direction = rule is IElevationRule elevation ? elevation.Direction : 0;
            return direction > 0 ? RaiseWeight : direction < 0 ? SinkWeight : 1f;
        }
    }
}
