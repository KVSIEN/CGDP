using System;
using System.Collections.Generic;
using UnityEngine;
using CGD.Factions;
using CGD.Map;

namespace CGD.Level
{
    // A map node turned into floor tiles of some shape, what it is on the ship, and (once
    // doorways are known) its structure.
    public class LevelRoom
    {
        public LevelRoom(MapNode node, RoomFootprint footprint, RoomFunction function, float wallHeight,
            LandmarkRoomDefinition landmark = null, FactionDefinition faction = null,
            FactionDefinition breachFaction = null, int chamfer = 0, ShipSide side = ShipSide.None, float designStrength = 1f,
            RoomLayout roomLayout = null, int landmarkTurns = 0, RoomBeat beat = RoomBeat.None, WorldForm form = null,
            bool outdoors = false, WorldPocket pocket = null)
        {
            Form          = form;
            Outdoors      = outdoors && form != null && form.Outside != null;
            Pocket        = Outdoors ? pocket : null;
            Beat          = beat;
            LandmarkTurns = landmarkTurns;
            RoomLayout    = roomLayout;
            DesignStrength = Mathf.Clamp01(designStrength);
            Side          = side;
            Chamfer       = chamfer;
            Faction       = faction;
            BreachFaction = breachFaction;
            Landmark   = landmark;
            Node       = node;
            Footprint  = footprint;
            Function   = function;
            WallHeight = wallHeight;
        }

        // The same room shifted by `offset` tiles. Only before its structure and outline are
        // planned, which depend on where the doorways end up.
        public LevelRoom Translated(Vector2Int offset) =>
            new(Node, Footprint.Translated(offset), Function, WallHeight, Landmark, Faction, BreachFaction, Chamfer, Side, DesignStrength, RoomLayout, LandmarkTurns, Beat, Form, Outdoors, Pocket) { Area = Area };

        public MapNode       Node       { get; }
        // The deck it stands on (MapNode.Deck): 0 is the Start room's, each one up DeckHeight higher.
        public int           Deck       => Node.Deck;
        public RoomFootprint Footprint  { get; private set; }
        public RoomFunction  Function   { get; }    // null for a plain room
        // Which of the function's arrangements this room is (null = the function has none).
        public RoomLayout    RoomLayout { get; }
        // The holder's world the room is built as (FactionDesign › Forms); null for a room built as the ship's place.
        public WorldForm     Form       { get; }
        // Out in its world's outside (WorldForm › Outside: VOID's streets, TECH's city plaza) rather
        // than one of its interiors: open to the sky, its place one of the outside's sites.
        public bool          Outdoors   { get; }
        // The sibling world to build a pocket of in its outside (WorldPocketBuilder); null for none.
        // Whether one was built, and where, is the structure's (RoomStructure.Pockets).
        public WorldPocket   Pocket     { get; }
        // The area it is a site of (LevelArea: neighbouring rooms of an open world as one space), or
        // null. Set once every room is placed and the areas are settled (JoinArea).
        public LevelArea     Area       { get; private set; }

        // The world a tile is built as: a pocket's inside one (RoomStructure.Pockets), else the room's.
        public WorldForm FormAt(Vector2Int tile) => Structure?.PocketAt(tile)?.Form ?? Form;

        // How its world reads on labels and placards: "Highlands", "City streets", and with a pocket
        // built in it, "Highlands round Caves and halls", and as a site of an area "(area of 3)".
        // Null for a room built as the ship's place.
        public string WorldName
        {
            get
            {
                if (Form == null) return null;
                string name = Form.NameOf(Outdoors);
                if (Structure != null)
                    foreach (StructurePocket pocket in Structure.Pockets) name += " round " + pocket.Name;
                return Area != null ? $"{name} (area of {Area.Rooms.Count})" : name;
            }
        }
        public float         WallHeight { get; private set; }    // metres
        public RoomStructure Structure  { get; private set; }
        // The growth lying on its floor (OvergrowthPlanner): its own, and its pockets' ground; none
        // when it isn't overgrown. Each covers its own tiles.
        public IReadOnlyList<OvergrowthField> Overgrowths => _overgrowths;
        private readonly List<OvergrowthField> _overgrowths = new();

        // The growth lying on a tile, or null.
        public OvergrowthField OvergrowthAt(Vector2Int tile)
        {
            foreach (OvergrowthField field in _overgrowths)
                if (field.Covers(tile)) return field;
            return null;
        }
        // Tiles cut off each outside corner at 45° (0 = sharp corners).
        public int           Chamfer    { get; }
        // The wall line when it leaves the tile edges (curved or chamfered rooms); null otherwise.
        public RoomOutlinePlan Outline  { get; private set; }
        // The hand-built interior placed in this room, if any.
        public LandmarkRoomDefinition Landmark { get; }
        // Quarter turns, clockwise, the landmark was placed with (LandmarkTurn).
        public int LandmarkTurns { get; }
        // The faction that holds this room, if any (from the map graph).
        public FactionDefinition Faction { get; }
        // Breach rooms: the second faction bleeding in, whose enemies fight here too.
        public FactionDefinition BreachFaction { get; }
        // Who the room is for: guests in first class or steerage, or the crew.
        public ShipSide Side { get; }
        // How strongly the holding faction's design shows here: 1 in the core of its territory,
        // less toward the frontier (TerritoryDepth). See LevelBuildSettings.StyleFor.
        public float DesignStrength { get; }
        // The part it plays in the level's pacing (MapDirector); None without a director.
        public RoomBeat Beat { get; private set; }
        // Breach rooms: the floor tiles inside the doorways whose corridors lead from a room
        // the breach faction holds. Its side of the room is the one they open into.
        public IReadOnlyList<Vector2Int> BreachEntrances { get; private set; } = Array.Empty<Vector2Int>();

        // Middle of the room's bounds, in tile units.
        public Vector2 Center => Footprint.Center;
        // A point on the floor near the middle (see RoomFootprint.Anchor).
        public Vector2 Anchor => Footprint.Anchor;

        public string DisplayName => Function != null ? Function.DisplayName : Node.Type.ToString();
        // The place and its arrangement, "Casino: Table Pits", or just the place.
        public string LayoutName => RoomLayout != null ? $"{DisplayName}: {RoomLayout.DisplayName}" : DisplayName;

        // What this room's structure rules, set pieces and furniture come from.
        // Outdoors, its world's outside, which gives the place a site of its own.
        public IReadOnlyList<RoomStructureRule> StructureRules =>
            Outdoors ? new RoomStructureRule[] { Form.Outside }
            : Function != null ? Function.StructureWith(RoomLayout) : Array.Empty<RoomStructureRule>();

        // What this room is furnished with, in order (RoomFunction.PropsWith).
        public IEnumerable<RoomPropPlacement> FunctionProps =>
            Function != null ? Function.PropsWith(RoomLayout) : Array.Empty<RoomPropPlacement>();

        // Set once by LevelLayoutBuilder once the doorways are known (no chamfer cuts a doorway).
        // Short notes the overview label shows under the room's details (an encounter's hazard).
        public IReadOnlyList<string> Tags => _tags;
        private readonly List<string> _tags = new();

        public void AddTag(string tag)
        {
            if (!string.IsNullOrEmpty(tag) && !_tags.Contains(tag)) _tags.Add(tag);
        }

        // Placed under a deck at a capped height, and nothing of that deck turned out to stand over
        // it: its own height back (DeckClearance.LiftCeilings), before its structure is planned.
        internal void LiftCeilingTo(float height) => WallHeight = Mathf.Max(WallHeight, height);

        // A stair core cut out of its floor (StairCorePlaces), before its outline and structure are
        // planned. LevelLayout.CutFromRoom keeps the deck's tiles in step.
        internal void Cut(IEnumerable<Vector2Int> tiles)
        {
            if (Structure != null) throw new InvalidOperationException("The room's structure is already planned.");
            Footprint = Footprint.Without(tiles);
        }

        public void AttachOutline(RoomOutlinePlan outline) => Outline = outline;

        public void AttachBreachEntrances(IReadOnlyList<Vector2Int> entrances) => BreachEntrances = entrances ?? Array.Empty<Vector2Int>();

        // A site of `area` (RoomPlacer, once the areas are settled); an area's rooms are out in its world.
        public void JoinArea(LevelArea area)
        {
            if (Area != null) throw new InvalidOperationException("Room is already in an area.");
            if (!Outdoors || area.Form != Form) throw new ArgumentException("An area's rooms stand out in its world.", nameof(area));
            Area = area;
        }

        public void AttachStructure(RoomStructure structure)
        {
            if (Structure != null) throw new InvalidOperationException("Room structure is already set.");
            Structure = structure;
        }

        // Added once the room is furnished, so the growth knows which floor its furniture stands on.
        public void AttachOvergrowth(OvergrowthField overgrowth)
        {
            if (overgrowth == null) throw new ArgumentNullException(nameof(overgrowth));
            _overgrowths.Add(overgrowth);
        }
    }
}
