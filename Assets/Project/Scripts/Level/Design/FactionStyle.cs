using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // A faction's design as one room shows it: at full strength in the core of its territory,
    // thinned toward a plain room on its frontier (TerritoryDepth). Every number moves from
    // its neutral value toward the design's by the strength; the design's additions and
    // dressing swaps happen with the strength as their chance. A style without a design is a
    // plain room. A room built as one of the faction's worlds leans as that world does where it
    // has leanings of its own (WorldForm › Leanings), as its faction otherwise.
    public readonly struct FactionStyle
    {
        public FactionStyle(FactionDesign design, float strength = 1f, WorldForm form = null)
        {
            Design   = design;
            Strength = Mathf.Clamp01(strength);
            Form     = form;
        }

        public FactionDesign Design   { get; }
        // The world the room is built as, or null.
        public WorldForm     Form     { get; }
        // What the room leans into: its world's own leanings where it has them, else the design's
        // (null without a design).
        public FactionLeanings Leanings => Design == null ? null : Form?.Leanings ?? Design.Leanings;
        public float         Strength { get; }
        public bool          HasDesign => Design != null;
        // At full strength nothing is drawn by chance, so the room builds as the design alone would.
        public bool          IsFull    => Strength >= 1f;

        public float RoomSizeScale => Toward(1f, Design != null ? Design.RoomSizeScale : 1f);
        public float FillShare     => Toward(RoomPropPlanner.DefaultFillShare, Design != null ? Design.FillShare : RoomPropPlanner.DefaultFillShare);
        public float PropScale     => Toward(1f, Design != null ? Design.PropScale : 1f);

        // A shape the design never uses stays unused; others move toward their plain weight.
        public float ShapeWeight(RoomShape shape)
        {
            float weight = Design != null ? Design.ShapeWeight(shape) : 1f;
            return weight <= 0f ? 0f : Toward(1f, weight);
        }

        // A layout the design never uses stays unused; others move toward their plain weight.
        public float LayoutWeight(RoomLayout layout)
        {
            float weight = Design != null ? Design.LayoutWeight(layout) : 1f;
            return weight <= 0f ? 0f : Toward(1f, weight);
        }

        public float ConcealmentScale(TraitPriority priority) => Toward(1f, ConceptShare.ScaleOf(priority));

        // What its hazards' counts are multiplied by: its Hazards priority's share against Medium's,
        // at the room's strength (as its own props come in), so the frontier has fewer.
        public float HazardScale => Design == null ? 0f : ConceptShare.ScaleOf(Design.Priorities.Of(RoomTrait.Hazards)) * Strength;

        // Which way the floor it tops up leans (its high ground), moved toward neutral.
        public ElevationLean ElevationLean => Design == null ? ElevationLean.Neutral : ElevationLean.For(Leanings.HighGround, Strength);

        // The barrier inside its doorways, and the share of doorways that get it: fewer on the frontier.
        public EntranceBarrierStructureRule EntranceBarrier => Design != null ? Design.EntranceBarrier : null;
        public float FortifiedShare => Design == null ? 0f : Toward(0f, ConceptShare.Of(Leanings.Fortification));

        // The wall to circle by the main lane, and the chance a room gets one: fewer on the frontier.
        public LoopStructureRule Loop => Design != null ? Design.Loop : null;
        public float LoopShare => Design == null ? 0f : Toward(0f, ConceptShare.Of(Leanings.Loops));

        // The pocket off the routes, and the chance of one per 64 tiles of floor: fewer on the frontier.
        public DeadEndStructureRule DeadEnd => Design != null ? Design.DeadEnd : null;
        public float DeadEndShare => Design == null ? 0f : Toward(0f, ConceptShare.Of(Leanings.DeadEnds));

        // The share of its floor lit from above (its Light leaning): less on the frontier.
        public RoomLightingProfile Lighting => Design != null ? Design.Lighting : null;
        public float LitShare => Design == null || Design.Lighting == null ? 0f : Toward(0f, ConceptShare.Of(Leanings.Light));

        // What hangs in its rooms' air; how much of it is the strength's share (AmbientEffectsProfile.CountFor).
        public AmbientEffectsProfile AmbientEffects => Design != null ? Design.AmbientEffects : null;

        // The design's post preference, moved toward plain floor.
        public PostPreference Posts => Design == null ? null : IsFull ? Design.Posts : Design.Posts.Toward(Strength);

        // The world the room is built as: one of the design's forms by weight, in as many rooms as
        // the strength says, so frontier rooms are more often plain ship. Null without forms. Both
        // draws are taken whatever comes of the first, so a room's form rolls the same at any strength.
        public WorldForm PickForm(RandomStream random)
        {
            bool shows = random.Value < Strength;
            if (Design == null || Design.Forms.Count == 0) return null;
            FormPreference picked = random.PickWeighted(Design.Forms, preference => preference?.Form == null ? 0f : preference.Weight);
            return shows ? picked?.Form : null;
        }

        // Whether a chance-based part of the design (an addition, a swap) shows in this room.
        public bool Shows(RandomStream random) => IsFull || random.Chance(Strength);

        private float Toward(float neutral, float full) => IsFull ? full : Mathf.Lerp(neutral, full, Strength);
    }
}
