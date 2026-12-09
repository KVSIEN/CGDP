using System.Collections.Generic;
using CGD.Algorithms;
using UnityEngine;

namespace CGD.Level
{
    // A walled, roofed building of one room on a spot of floor all of one level, furnished by its
    // place: a shrine's hall on a terrace, a cottage on a highland's plateau. Its front door opens
    // onto floor of the same level, on the side facing `toward` where it can.
    public static class SiteBuilding
    {
        // `doorStep`: the floor just outside the front door. False, with nothing built, when no
        // side's door opens onto such floor or the walls would cut floor off.
        public static bool TryBuild(RoomStructure structure, RectInt spot, RoomFunction function, RoomLayout layout, string name,
                                    Vector2 toward, out Vector2Int doorStep)
        {
            doorStep = default;
            foreach (Vector2Int front in FrontsToward(spot, toward))
            {
                BuildingBlueprint blueprint = BuildingLayoutPlanner.OneRoom(spot, front, function, layout, name: name);
                if (blueprint == null || !OpensOntoItsLevel(structure, spot, blueprint)) continue;
                if (!BuildingBlueprintWriter.Write(structure, blueprint, shell: true, keepRoutesOpen: false)) continue;
                doorStep = blueprint.FrontDoor.B;
                return true;
            }
            return false;
        }

        // The four sides of a spot, the one facing `toward` first.
        public static List<Vector2Int> FrontsToward(RectInt spot, Vector2 toward)
        {
            var fronts = new List<Vector2Int>(GridNeighbours.Four);
            Vector2 way = toward - spot.center;
            fronts.Sort((a, b) => Vector2.Dot(b, way).CompareTo(Vector2.Dot(a, way)));
            return fronts;
        }

        // Whether a building planned on `spot` has its front door onto floor of the spot's own level,
        // not built over: somewhere to step out onto.
        public static bool OpensOntoItsLevel(RoomStructure structure, RectInt spot, BuildingBlueprint blueprint)
        {
            Vector2Int step = blueprint.FrontDoor.B;
            return structure.Contains(step) && structure.LevelOf(step) == structure.LevelOf(spot.min) && !structure.Has(step, RoomTileTags.Structure);
        }
    }
}
