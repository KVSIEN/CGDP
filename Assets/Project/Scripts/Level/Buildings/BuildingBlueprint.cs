using System.Collections.Generic;
using UnityEngine;

namespace CGD.Level
{
    // Where a building's rooms go: rectangles that tile the whole lot, the doorways between
    // them and the front door. Plain data, no walls yet (BuildingBlueprintWriter builds those).
    public sealed class BuildingBlueprint
    {
        public BuildingBlueprint(BuildingPlan plan)
        {
            Plan       = plan;
            DoorHeight = plan.DoorHeight;
        }

        // A building with no plan behind it (a lot's one-room building, BuildingLayoutPlanner.OneRoom).
        public BuildingBlueprint(float doorHeight) => DoorHeight = doorHeight;

        // Null for a building made without a plan.
        public BuildingPlan Plan { get; }
        // Metres of clear height under the lintel of every doorway.
        public float DoorHeight { get; }
        public List<PlannedSpace> Spaces { get; } = new();
        // Between rooms and the hall (and the hall and the room across its end), and between neighbouring rooms.
        public List<BuildingDoor> Doors { get; } = new();
        // Tile inside the building, then the tile outside it.
        public BuildingDoor FrontDoor { get; set; }
        // Doors that lead nowhere: the hall's tile, then the room's tile behind the wall it stands on.
        public List<BuildingDoor> BlindDoors { get; } = new();
        // A way out the back, onto the street or alley behind: the tile inside, then the tile outside. Null for none.
        public BuildingDoor? RearDoor { get; set; }
        // The room across the far end of the hall (BuildingSpacePlacement.Back), if the plan has one.
        public RectInt? BackRoom { get; set; }
        // Rooms the plan asked for that didn't fit.
        public List<string> Missing { get; } = new();
    }
}
