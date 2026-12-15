using System.Collections.Generic;
using CGD.Core;
using UnityEngine;

namespace CGD.Level
{
    // Lays skybridges across a tall room between galleries facing each other (Skybridge): a deck
    // at their level straight across the room from a deck tile of one to a deck tile of the other,
    // over floor with standing room under it all the way (TECH's city: a bridge between the plaza's
    // two balconies, a second way between them and a perch over its middle). Spans nearest the
    // middle of the room come first, a few tiles apart along the galleries. List it after the
    // galleries and anything that rises tall (a tower core), so it never crosses one; it takes no
    // floor, and draws from a stream of its own, so the rules after it build as they would without it.
    //
    // Does nothing, and draws no random number, in a room without two facing galleries.
    [CreateAssetMenu(fileName = "SkybridgeStructureRule", menuName = "CGD/Level/Structure/Skybridge")]
    public class SkybridgeStructureRule : RoomStructureRule
    {
        // Bridges keep at least this many tiles apart along the galleries they join.
        private const int Apart = 3;
        // Picked at random among this many of the spans nearest the middle.
        private const int Choices = 3;

        [Tooltip("The chance a room with two facing galleries gets a bridge between them")]
        [SerializeField, Range(0f, 1f)] private float _chance = 0.6f;
        [Tooltip("Most bridges a room gets")]
        [SerializeField, Range(1, 3)] private int _count = 1;

        public override void Apply(RoomStructure structure, RandomStream random)
        {
            List<Skybridge> spans = Spans(structure);
            if (spans.Count == 0) return;

            RandomStream bridges = random.Fork("skybridges");
            if (!bridges.Chance(_chance)) return;

            Vector2 middle = structure.Footprint.Bounds.center;
            spans.Sort((a, b) => DistanceTo(a, middle).CompareTo(DistanceTo(b, middle)));
            int laid = 0;
            while (laid < _count && spans.Count > 0)
            {
                int pick = bridges.Range(0, Mathf.Min(Choices, spans.Count));
                Skybridge bridge = spans[pick];
                spans.RemoveAt(pick);
                if (!NearAnother(structure, bridge) && structure.TryAddSkybridge(bridge)) laid++;
            }
        }

        // Every straight run from a gallery's deck tile out across the room to a deck tile of
        // another gallery at its level facing back, each once (eastward or northward).
        private static List<Skybridge> Spans(RoomStructure structure)
        {
            var spans = new List<Skybridge>();
            foreach (Gallery gallery in structure.Galleries)
            {
                Vector2Int along = -gallery.Wall;
                // An approach is a stair, not a balcony to bridge from.
                if (along.x + along.y < 0 || gallery.Approaches) continue;
                foreach (Vector2Int start in gallery.Deck)
                    for (Vector2Int tile = start + along; structure.Contains(tile); tile += along)
                    {
                        Gallery other = structure.GalleryAbove(tile);
                        if (other == null) continue;
                        if (other != gallery && !other.Approaches && other.Level == gallery.Level && other.Wall == along && tile != start + along)
                            spans.Add(new Skybridge(gallery.Level, start, tile));
                        break;
                    }
            }
            return spans;
        }

        // Too close beside a bridge already laid, along the galleries both join.
        private static bool NearAnother(RoomStructure structure, Skybridge bridge)
        {
            foreach (Skybridge other in structure.Skybridges)
            {
                var across = new Vector2Int(Mathf.Abs(other.Along.y), Mathf.Abs(other.Along.x));
                Vector2Int apart = bridge.Start - other.Start;
                if (Mathf.Abs(apart.x * across.x + apart.y * across.y) < Apart) return true;
            }
            return false;
        }

        private static float DistanceTo(Skybridge bridge, Vector2 point) =>
            Vector2.Distance(((Vector2)bridge.Start + bridge.End) * 0.5f + Vector2.one * 0.5f, point);
    }
}
