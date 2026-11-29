using CGD.Core;
using CGD.Level;
using UnityEngine;

namespace CGD.Tests
{
    // A structure rule that builds nothing and records the arrival the room had when it ran, so a
    // test can tell what the rules are told about the way in.
    internal sealed class ArrivalProbeRule : RoomStructureRule
    {
        public bool Ran { get; private set; }
        public Vector2Int? SeenArrival { get; private set; }

        public override void Apply(RoomStructure structure, RandomStream random)
        {
            Ran = true;
            SeenArrival = structure.Arrival;
        }
    }
}
