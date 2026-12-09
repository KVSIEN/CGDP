using UnityEngine;

namespace CGD.Level
{
    // Gives a room's place one of a planned building's rooms (IPlaceHost): the room across the far
    // end of its hall (BuildingBlueprint.BackRoom), or the largest when the plan has none. The hall
    // stays the hall. Shared by a building that is the whole room (BIO's dungeons and castle halls),
    // one standing on a site (a highland keep) and the place's own building on a town's lot.
    public static class BuildingHosting
    {
        // False, with nothing changed, when the blueprint has no room but its hall.
        public static bool TryHostInBackRoom(BuildingBlueprint blueprint, HostedPlace place) =>
            TryHostIn(blueprint, BackRoomOf(blueprint), place, place.Function.DisplayName);

        // In a building made for the place (BuildingPlan.Hosts): the first room the plan already
        // furnishes as the place (a bar's saloon), else the back room, named as the building (the
        // player is in the police station). False, with nothing changed, when it has neither.
        public static bool TryHostInOwnBuilding(BuildingBlueprint blueprint, HostedPlace place, string name)
        {
            int own = blueprint.Spaces.FindIndex(space => !space.IsHall && space.Function == place.Function);
            return TryHostIn(blueprint, own >= 0 ? own : BackRoomOf(blueprint), place, name);
        }

        private static bool TryHostIn(BuildingBlueprint blueprint, int chosen, HostedPlace place, string name)
        {
            if (chosen < 0) return false;

            RectInt rect = blueprint.Spaces[chosen].Rect;
            blueprint.Spaces[chosen] = new PlannedSpace(rect, place.Function, name, isHall: false, layout: place.Layout);
            return true;
        }

        // The back room, else the largest; -1 when there is only the hall.
        private static int BackRoomOf(BuildingBlueprint blueprint)
        {
            int chosen = -1;
            for (int i = 0; i < blueprint.Spaces.Count; i++)
            {
                PlannedSpace space = blueprint.Spaces[i];
                if (space.IsHall) continue;
                if (chosen < 0 || IsBack(blueprint, space) || (!IsBack(blueprint, blueprint.Spaces[chosen]) && Area(space) > Area(blueprint.Spaces[chosen])))
                    chosen = i;
            }
            return chosen;
        }

        private static int Area(PlannedSpace space) => space.Rect.width * space.Rect.height;

        private static bool IsBack(BuildingBlueprint blueprint, PlannedSpace space) => blueprint.BackRoom.HasValue && space.Rect.Equals(blueprint.BackRoom.Value);
    }
}
