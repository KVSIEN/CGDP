using System.Collections.Generic;

namespace CGD.Map
{
    // Everything measured in one example map.
    internal sealed class MapMeasures
    {
        public int  PathRooms, Optional, BossDepth, Spread, MaxDegree, HubBranches, Groups;
        public int  Loops, Shortcuts, OneWayShortcuts, Locked, Secret, TerminalLocks;
        public int  GateMinDepth = int.MaxValue;
        public int  PathTurns, PathSteps, BranchTurns, BranchSteps, Chains, Forks;
        public int  Direct, DirectEligible, MaxCombatRun;
        public bool AnyDirection;
        public readonly List<int> ChainLengths = new();
        public readonly List<int> TerminalCounts = new();
        public readonly Dictionary<MapNodeType, int> TypeCounts = new();
    }
}
