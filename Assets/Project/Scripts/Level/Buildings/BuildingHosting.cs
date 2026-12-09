using UnityEngine;

namespace CGD.Level
{
    // Gives a room's place one of a planned building's rooms (IPlaceHost): the room across the far
    // end of its hall (BuildingBlueprint.BackRoom), or the largest when the plan has none. The hall
    // stays the hall. Shared by a building that is the whole room (BIO's dungeons and castle halls)
    // and one standing on a site (a highland keep).
    public static class BuildingHosting
    {
        // False, with nothing changed, when the blueprint has no room but its hall.
        public static bool TryHostInBackRoom(BuildingBlueprint blueprint, HostedPlace place)
        {
            int chosen = -1;
            for (int i = 0; i < blueprint.Spaces.Count; i++)
            {
                PlannedSpace space = blueprint.Spaces[i];
                if (space.IsHall) continue;
                if (chosen < 0 || IsBack(blueprint, space) || (!IsBack(blueprint, blueprint.Spaces[chosen]) && Area(space) > Area(blueprint.Spaces[chosen])))
                    chosen = i;
            }
            if (chosen < 0) return false;

            RectInt rect = blueprint.Spaces[chosen].Rect;
            blueprint.Spaces[chosen] = new PlannedSpace(rect, place.Function, place.Function.DisplayName, isHall: false, layout: place.Layout);
            return true;
        }

        private static int Area(PlannedSpace space) => space.Rect.width * space.Rect.height;

        private static bool IsBack(BuildingBlueprint blueprint, PlannedSpace space) => blueprint.BackRoom.HasValue && space.Rect.Equals(blueprint.BackRoom.Value);
    }
}
