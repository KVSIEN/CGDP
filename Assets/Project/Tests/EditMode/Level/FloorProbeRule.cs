using System.Collections.Generic;
using CGD.Core;
using CGD.Level;
using UnityEngine;

namespace CGD.Tests
{
    // A structure rule that builds nothing and records the floor and entrances it was given, so a
    // test can tell which part of a room a rule built on.
    internal sealed class FloorProbeRule : RoomStructureRule
    {
        public HashSet<Vector2Int> Floor { get; } = new();
        public List<Vector2Int> Entrances { get; } = new();

        public override void Apply(RoomStructure structure, RandomStream random)
        {
            Floor.Clear();
            Entrances.Clear();
            foreach (Vector2Int tile in structure.Footprint.Tiles)
                if (structure.Contains(tile)) Floor.Add(tile);
            Entrances.AddRange(structure.Entrances);
        }
    }
}
