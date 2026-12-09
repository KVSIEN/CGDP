using System.Collections.Generic;
using CGD.Algorithms;
using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // The whole room is one building: a hall with rooms along it, each walled in with a doorway
    // onto the hall and furnished by its own place (BuildingPlan). The hall runs in from the
    // side of the room nearest its first doorway, so the way in from the corridor leads into it.
    // A room too small for the plan is left bare.
    //
    // As a world's outside (IPlaceHost: BIO's dungeons and castle halls) the room's own place
    // takes the room across the far end of the hall, or the largest room when the plan has none.
    [CreateAssetMenu(fileName = "BuildingStructureRule", menuName = "CGD/Level/Structure/Building")]
    public class BuildingStructureRule : RoomStructureRule, IPlaceHost
    {
        [SerializeField] private BuildingPlan _plan;

        public override void Apply(RoomStructure structure, RandomStream random) => Build(structure, random, null);

        public void Apply(RoomStructure structure, RandomStream random, HostedPlace place) => Build(structure, random, place);

        private void Build(RoomStructure structure, RandomStream random, HostedPlace? place)
        {
            if (_plan == null) return;

            var planner = new BuildingLayoutPlanner(_plan);
            RectInt bounds = structure.Footprint.Bounds;
            foreach (Vector2Int front in FrontsNearestFirst(structure, bounds, random))
            {
                BuildingBlueprint blueprint = planner.Plan(bounds, front, random);
                if (blueprint != null && place.HasValue && place.Value.Function != null) Host(blueprint, place.Value);
                if (blueprint != null && BuildingBlueprintWriter.Write(structure, blueprint, shell: false, keepRoutesOpen: true)) return;
            }
        }

        // The place takes the back room, or the largest room; the hall stays the hall.
        private static void Host(BuildingBlueprint blueprint, HostedPlace place)
        {
            int chosen = -1;
            for (int i = 0; i < blueprint.Spaces.Count; i++)
            {
                PlannedSpace space = blueprint.Spaces[i];
                if (space.IsHall) continue;
                if (chosen < 0 || IsBack(blueprint, space) || (!IsBack(blueprint, blueprint.Spaces[chosen]) && Area(space) > Area(blueprint.Spaces[chosen])))
                    chosen = i;
            }
            if (chosen < 0) return;

            RectInt rect = blueprint.Spaces[chosen].Rect;
            blueprint.Spaces[chosen] = new PlannedSpace(rect, place.Function, place.Function.DisplayName, isHall: false, layout: place.Layout);
        }

        private static int Area(PlannedSpace space) => space.Rect.width * space.Rect.height;

        private static bool IsBack(BuildingBlueprint blueprint, PlannedSpace space) => blueprint.BackRoom.HasValue && space.Rect.Equals(blueprint.BackRoom.Value);

        // The sides of the room, nearest the first doorway first (random order without one).
        private static List<Vector2Int> FrontsNearestFirst(RoomStructure structure, RectInt bounds, RandomStream random)
        {
            var fronts = new List<Vector2Int>(GridNeighbours.Four);
            random.Shuffle(fronts);
            if (structure.Entrances.Count == 0) return fronts;

            Vector2Int door = structure.Entrances[0];
            fronts.Sort((a, b) => DistanceToSide(door, bounds, a).CompareTo(DistanceToSide(door, bounds, b)));
            return fronts;
        }

        private static int DistanceToSide(Vector2Int tile, RectInt bounds, Vector2Int side) =>
            side.x > 0 ? bounds.xMax - 1 - tile.x
          : side.x < 0 ? tile.x - bounds.xMin
          : side.y > 0 ? bounds.yMax - 1 - tile.y
          :              tile.y - bounds.yMin;
    }
}
