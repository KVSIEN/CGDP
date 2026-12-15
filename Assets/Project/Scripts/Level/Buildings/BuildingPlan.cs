using System;
using UnityEngine;

namespace CGD.Level
{
    // A floor plan for a whole building: one hall running in from the front door, with rooms on
    // either side and, optionally, one big room across the far end. It says what the rooms are
    // (a school's classrooms, a hospital's wards), not where: BuildingLayoutPlanner places them
    // inside whatever lot it is given, so the same plan fills a small lot or a large one.
    //
    // Plans exist for towns: a TownStructureRule puts one on each lot among its streets, and a
    // plan that hosts a place is that place's own building when a room of it stands in the
    // streets (a police station, a school). A library, hospital or school met on its own is an
    // ordinary single room of its place.
    [CreateAssetMenu(fileName = "BuildingPlan", menuName = "CGD/Level/Building Plan")]
    public class BuildingPlan : ScriptableObject
    {
        // The smallest a room is, hall to wall, and along the hall.
        public const int MinRoomTiles = 2;
        // Clear height under the lintel of a building's doorways, unless a plan says otherwise.
        public const float DefaultDoorHeight = 2.6f;

        [SerializeField] private string _displayName = "Building";
        [Tooltip("Tiles wide the hall is (1 = 3 m with the default tiles)")]
        [SerializeField, Min(1)] private int _hallTiles = 1;
        [Tooltip("Wants a bigger lot than the plain ones: a town's rule that merges lots (TownStructureRule › Merge Chance) gives its merged lots to these plans only")]
        [SerializeField] private bool _largeLot;
        [Tooltip("What hangs on the wall beside the front door, so the street tells a hospital from a bar (a town's rule that takes signs, TownStructureRule › Signs). Empty = none")]
        [SerializeField] private GameObject _frontSign;
        [Tooltip("Chance the hall has one door too many: a door in a wall that has no door, shut, with nothing behind it (VOID: Architecture, 'one more door than there should be'). 0 = never")]
        [SerializeField, Range(0f, 1f)] private float _blindDoorChance;
        [Tooltip("The door it stands, its +Z into the hall")]
        [SerializeField] private GameObject _blindDoor;
        [Tooltip("Chance the building has a back door, in the middle of the wall opposite its front: out onto the street or alley behind it, so the building is a way through and not a dead end. 0 = never")]
        [SerializeField, Range(0f, 1f)] private float _rearDoorChance;
        [Tooltip("Chance each pair of neighbouring rooms along the hall is joined by a door of their own (wards, offices, a bar and its stock room), a way round the hall. 0 = never")]
        [SerializeField, Range(0f, 1f)] private float _connectingDoorChance;
        [Tooltip("What furnishes the hall (lockers, benches, a front desk). Empty = a bare hall")]
        [SerializeField] private RoomFunction _hallFunction;
        [Tooltip("Metres of clear height under the lintel over every doorway")]
        [SerializeField, Min(1f)] private float _doorHeight = DefaultDoorHeight;
        [Tooltip("The rooms of the building. Required ones first, then the rest, side by side along the hall")]
        [SerializeField] private BuildingSpaceSpec[] _spaces = Array.Empty<BuildingSpaceSpec>();
        [Tooltip("Places this is the building of: a room of one of them out in a town's streets is this building when the town's lots list it, the place in its own room (the first furnished by it, else the back room). Empty = the building of no place")]
        [SerializeField] private RoomFunction[] _hosts = Array.Empty<RoomFunction>();

        public string DisplayName => _displayName;
        public int HallTiles => Mathf.Max(1, _hallTiles);
        public RoomFunction HallFunction => _hallFunction;
        public float DoorHeight => _doorHeight;
        public float BlindDoorChance => _blindDoor != null ? _blindDoorChance : 0f;
        public GameObject BlindDoor => _blindDoor;
        public bool LargeLot => _largeLot;
        public GameObject FrontSign => _frontSign;
        public float RearDoorChance => _rearDoorChance;
        public float ConnectingDoorChance => _connectingDoorChance;
        public BuildingSpaceSpec[] Spaces => _spaces;

        public bool Hosts(RoomFunction place) => place != null && Array.IndexOf(_hosts, place) >= 0;

        // Whether a lot `depth` tiles from the front door inward and `across` tiles wide has room
        // for the hall and rooms on at least one side of it.
        public bool Fits(int depth, int across) =>
            depth >= MinRoomTiles * 2 && across >= HallTiles + MinRoomTiles;
    }
}
