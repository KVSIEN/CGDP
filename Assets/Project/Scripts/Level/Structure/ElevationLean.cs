using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // Which way a faction leans the floor it tops up (ElevationBudget): the share of the budget's
    // picks that raise the floor rather than sink it, by its high ground's 60-30-10 share
    // (ConceptShare). TECH (High) raises six picks in ten, VOID (Medium) three, BIO (Low) one.
    // At less than full strength the share moves back toward the budget's own weights, and
    // Neutral (strength 0) keeps them, so a room built with it draws exactly as before.
    public readonly struct ElevationLean
    {
        public static readonly ElevationLean Neutral = new(0f, 0f);

        public ElevationLean(float raiseShare, float strength)
        {
            RaiseShare = Mathf.Clamp01(raiseShare);
            Strength   = Mathf.Clamp01(strength);
        }

        // The share of raising picks it asks for, among those that raise or sink.
        public float RaiseShare { get; }
        public float Strength   { get; }

        public bool IsNeutral => Strength <= 0f;

        public static ElevationLean For(TraitPriority highGround, float strength) => new(ConceptShare.Of(highGround), strength);

        // The raising share once blended with what the options' own weights give (`natural`).
        public float RaiseShareFrom(float natural) => IsNeutral ? natural : Mathf.Lerp(natural, RaiseShare, Strength);

        // +1 for a rule that raises the floor, -1 for one that sinks it, 0 for either or neither.
        public static int DirectionOf(RoomStructureRule rule) => rule is IElevationRule elevation ? System.Math.Sign(elevation.Direction) : 0;
    }
}
