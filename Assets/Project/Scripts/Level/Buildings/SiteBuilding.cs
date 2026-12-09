using System.Collections.Generic;
using CGD.Algorithms;
using UnityEngine;

namespace CGD.Level
{
    // A walled, roofed building of one room on a spot of floor all of one level, furnished by its
    // place: a shrine's hall on a terrace, a keep or a cottage on a highland's plateau. Its front
    // door opens onto floor of the same level, on the side facing `toward` where it can.
    public static class SiteBuilding
    {
        // `doorStep`: the floor just outside the front door. False, with nothing built, when no
        // side's door opens onto such floor or the walls would cut floor off.
        public static bool TryBuild(RoomStructure structure, RectInt spot, RoomFunction function, RoomLayout layout, string name,
                                    Vector2 toward, out Vector2Int doorStep)
        {
            doorStep = default;
            var fronts = new List<Vector2Int>(GridNeighbours.Four);
            Vector2 way = toward - spot.center;
            fronts.Sort((a, b) => Vector2.Dot(b, way).CompareTo(Vector2.Dot(a, way)));
            int level = structure.LevelOf(spot.min);
            foreach (Vector2Int front in fronts)
            {
                BuildingBlueprint blueprint = BuildingLayoutPlanner.OneRoom(spot, front, function, layout, name: name);
                if (blueprint == null) continue;
                Vector2Int step = blueprint.FrontDoor.B;
                if (!structure.Contains(step) || structure.LevelOf(step) != level || structure.Has(step, RoomTileTags.Structure)) continue;
                if (!BuildingBlueprintWriter.Write(structure, blueprint, shell: true, keepRoutesOpen: false)) continue;
                doorStep = step;
                return true;
            }
            return false;
        }
    }
}
