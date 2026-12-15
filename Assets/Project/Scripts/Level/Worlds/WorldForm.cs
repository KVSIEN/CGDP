using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;

namespace CGD.Level
{
    // One of the worlds a reality builds (GDD › Three Worlds Aboard): BIO's highlands or its
    // depths, TECH's vertical city or its shrine grounds, VOID's city or its town. The holder's
    // design lists its forms (FactionDesign › Forms), and each room it holds is built as one of
    // them, with the room's place inside it. Rooms without a form are built as before: the ship's
    // place, restyled by the reality.
    //
    // So far a form sets its air and light (Atmosphere), whether its rooms are roofed, props of
    // its own, and its outside: a share of its rooms built as its streets, plazas or grounds, with
    // the room's place as one of their sites (Outside; places it has no site for are kept
    // indoors), a pocket of the sibling world in some of them (Pocket), and what covers their ground. A world's
    // "outside" may lie underground (Outside Open To Sky off): BIO's caves and dungeons. What else it builds is added step by step
    // (Documentation/Plans/faction_room_rework.md).
    [CreateAssetMenu(fileName = "WorldForm", menuName = "CGD/Level/World Form")]
    public class WorldForm : ScriptableObject
    {
        [Tooltip("Shown in the Room Lab and on room placards (City, Highlands)")]
        [SerializeField] private string _displayName = "Form";
        [Tooltip("Fog, sun, ambient light and sky of this world, blended in as the player enters one of its rooms. Empty = the scene's own")]
        [SerializeField] private AtmosphereProfile _atmosphere;
        [Tooltip("Roof its rooms even when the level builds no ceilings, so no sun reaches in (VOID's interiors). Rooms open to the sky (a town square) keep their sky")]
        [SerializeField] private bool _roofed;
        [Tooltip("How the inside of its buildings is lit, in place of the build settings' one even light: a pool from a fixture hanging under each room's roof, a row of them down a hall, some faulty. Empty = the build settings' light (Level Build Settings › Light Buildings)")]
        [SerializeField] private RoomLightingProfile _buildingLighting;
        [Tooltip("Props every room of this world gets, after its faction's own (VOID's street lamps, candles and fires). Empty = none")]
        [SerializeField] private RoomDressing _dressing;

        [Header("Outdoors")]
        [Tooltip("The world's outside, built in place of the room's own structure: VOID's street grid (a Town rule), TECH's city plaza (a Layered rule). A rule that can host (Town, Pavilions, Layered) gives the room's place a site of its own. Empty = every room is an interior")]
        [SerializeField, FormerlySerializedAs("_streets")] private RoomStructureRule _outside;
        [Tooltip("Share of the world's rooms built outside. A room beside an outdoor room of the world is always an interior, so the two take turns")]
        [SerializeField, Range(0f, 1f)] private float _outdoorShare = 0.5f;
        [Tooltip("Grid cells an outdoor room spans at least, so its streets have room for a few buildings")]
        [SerializeField] private Vector2Int _outdoorCells = new(2, 2);
        [Tooltip("Metres high an outdoor room's walls, and so its buildings, rise; under a deck it is held to the space there. 0 = the place's own")]
        [SerializeField, Min(0f)] private float _outdoorWallHeight;
        [Tooltip("Whether its outdoor rooms are open to the sky (streets, a plaza, grounds). Off: underground, roofed as the world says (BIO's caves and dungeons)")]
        [SerializeField] private bool _outsideOpenToSky = true;
        [Tooltip("How an outdoor room of this world is named in labels and placards (City streets, Shrine grounds). Empty = its name and \"outside\"")]
        [SerializeField] private string _outsideName;
        [Tooltip("What covers the ground of its outdoor rooms outside their buildings, in place of its faction's overgrowth (TECH's raked gravel). Empty = the faction's")]
        [SerializeField] private OvergrowthProfile _outdoorGround;
        [Tooltip("Grass drawn over its rolling ground (BIO's highlands), instanced; decoration only. Empty = none")]
        [SerializeField] private GroundCoverProfile _groundCover;
        [Tooltip("The railing along its railed ledges, decks and galleries (TECH shrine's vermilion fences), made as Level Build Settings › Railing Prefab is. Empty = that one")]
        [SerializeField] private GameObject _railing;
        [Tooltip("Places its outside has no site for (yet): a room of one of them is always one of this world's interiors, never out in it (weight 0 outdoors). Pinning a room outdoors still builds it there. The Room Lab's Coverage… lists every place's site in every world")]
        [SerializeField] private RoomFunction[] _keptIndoors = Array.Empty<RoomFunction>();

        [Tooltip("Open enough that neighbouring rooms out in it run together as one area (Level Build Settings › Areas): the highlands, a city's plazas and streets. Enclosed worlds (caves, shrine halls) keep a room to each map node")]
        [SerializeField] private bool _makesAreas;
        [Tooltip("A room of the deck above standing over one of its outdoor rooms stands on a solid stone keep cut out of that room, rather than in the air, and a link between the two climbs the keep's wall on an outside stair (BIO's highland castles). Off: the room hangs over the outdoor room as it falls")]
        [SerializeField] private bool _keepsUnderRooms;

        [Header("Leanings")]
        [Tooltip("Lean as this world rather than as its faction: a cave is full of pockets to wait in, the highlands of crags to circle (rework step 11). Off = the faction design's Leanings")]
        [SerializeField] private bool _ownLeanings;
        [Tooltip("This world's high ground, fortified entrances, loops, dead ends, light and ground cover, by the 60-30-10 rule among the realities' worlds of its rank (first forms, second forms)")]
        [SerializeField] private FactionLeanings _leanings = new();

        [Header("Pocket")]
        [Tooltip("A part of some of its outdoor rooms built as the reality's other world: a cave mouth in the highlands, a town street in the city (WorldPocketBuilder)")]
        [SerializeField] private WorldPocket _pocket = new();

        [Header("The ship beneath")]
        [Tooltip("The one place in each of its outdoor rooms where the ship shows through, against the room's outer wall: a hull plate in a cave wall, a viewport, a sealed bulkhead (GDD › The Ship Beneath)")]
        [SerializeField] private ShipMoment _shipMoment = new();

        public string DisplayName => string.IsNullOrEmpty(_displayName) ? name : _displayName;
        public AtmosphereProfile Atmosphere => _atmosphere;
        public bool Roofed => _roofed;
        public RoomDressing Dressing => _dressing;
        public RoomLightingProfile BuildingLighting => _buildingLighting;
        public RoomStructureRule Outside => _outside;
        public bool HasOutdoors => _outside != null && _outdoorShare > 0f;
        public float OutdoorShare => _outdoorShare;
        public Vector2Int OutdoorCells => Vector2Int.Max(_outdoorCells, Vector2Int.one);
        public float OutdoorWallHeight => _outdoorWallHeight;
        public OvergrowthProfile OutdoorGround => _outdoorGround;
        public GroundCoverProfile GroundCover => _groundCover;
        public GameObject Railing => _railing;
        public bool OutsideOpenToSky => _outsideOpenToSky;
        public IReadOnlyList<RoomFunction> KeptIndoors => _keptIndoors;
        public bool MakesAreas => _makesAreas && HasOutdoors;
        public bool KeepsUnderRooms => _keepsUnderRooms && HasOutdoors;
        // Its own leanings, or null to lean as its faction (FactionStyle.Leanings).
        public FactionLeanings Leanings => _ownLeanings ? _leanings : null;
        // The other world nested in its outdoor rooms, or null when it has none.
        public WorldPocket Pocket => _pocket != null && _pocket.IsUsed ? _pocket : null;
        // Where its outdoor rooms show the ship, or null when they don't.
        public ShipMoment ShipMoment => _shipMoment != null && _shipMoment.IsUsed ? _shipMoment : null;

        // Whether a room of `place` may be built out in this world's outside, rather than only as
        // one of its interiors (null = no place: streets alone). Never a landmark, which brings its
        // own hand-built interior, nor a place it keeps indoors.
        public bool BuildsOutside(RoomFunction place) =>
            HasOutdoors && (place == null || (place.Landmark == null && Array.IndexOf(_keptIndoors, place) < 0));

        // The name shown for one of its rooms: its outdoor rooms' own, or the world's.
        public string NameOf(bool outdoors) =>
            !outdoors ? DisplayName : string.IsNullOrEmpty(_outsideName) ? DisplayName + " outside" : _outsideName;
    }
}
