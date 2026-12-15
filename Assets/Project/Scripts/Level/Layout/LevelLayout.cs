using System.Collections.Generic;
using UnityEngine;
using CGD.Map;

namespace CGD.Level
{
    // The level as tiles: rooms, the corridors between them and their doorways, on one or more
    // decks stacked one over another (MapNode.Deck; 0 is the Start room's). Each deck is a floor
    // plan of its own, so rooms on different decks may stand over the same tiles; decks are joined
    // by stairwells (LevelStairwell), a shaft reserved at the same tiles on both. Plain data,
    // produced by LevelLayoutBuilder and turned into geometry by LevelGeometryBuilder.
    // Tile (x, y) covers world x and z from tile * TileSize, relative to the level's origin; a
    // deck's floor stands DeckHeight over the one below it.
    //
    // The tile lookups without a deck (RoomAt(tile), IsWalkable(tile), WalkableTiles…) read the
    // plan deck (PlanDeck), and heights are counted from its floor: the Start deck for the level's
    // own layout, one deck for a view of it (ViewOf), which is how the geometry builds one deck at
    // a time. Whatever reads the whole level passes the deck it means: a room's own (LevelRoom.Deck)
    // or the one a height falls in (DeckAt).
    public class LevelLayout
    {
        public const int StartDeck = MapNode.StartDeck;

        private static readonly Vector2 TileMiddle = new(0.5f, 0.5f);

        // What stands on one deck's tiles.
        private sealed class DeckTiles
        {
            public readonly HashSet<Vector2Int> Walkable = new();
            public readonly HashSet<Vector2Int> Corridor = new();
            // Corridor tiles off the deck's floor or carrying a flight (LevelCorridor.Steps): their
            // level (a flight's lower one) and the way the flight climbs (zero on flat floor).
            public readonly Dictionary<Vector2Int, (int level, Vector2Int up)> Steps = new();
            public readonly Dictionary<Vector2Int, LevelRoom> Rooms = new();
            // The open thresholds inside areas (AreaThresholds).
            public readonly Dictionary<Vector2Int, LevelThreshold> Thresholds = new();
            // The tiles cut out of an outdoor room for a keep standing on them (LevelKeep).
            public readonly Dictionary<Vector2Int, LevelKeep> Keeps = new();
            // The corridor and stairwell tiles of a stairwell link to a room on a keep, with that keep:
            // its stair tower and wall-walks (CastleKeeps.MarkTowers).
            public readonly Dictionary<Vector2Int, LevelKeep> Castle = new();
        }

        // Shared with every view of the layout.
        private readonly SortedDictionary<int, DeckTiles> _decks;

        public LevelLayout(float tileSize, float deckHeight = DefaultDeckHeight)
        {
            TileSize   = tileSize;
            DeckHeight = deckHeight;
            _decks     = new SortedDictionary<int, DeckTiles> { [StartDeck] = new DeckTiles() };
            _areas     = new List<LevelArea>();
        }

        private LevelLayout(LevelLayout whole, int deck)
        {
            TileSize   = whole.TileSize;
            DeckHeight = whole.DeckHeight;
            PlanDeck   = deck;
            _decks     = whole._decks;
            _areas     = whole._areas;
            Warnings   = whole.Warnings;
            Direction  = whole.Direction;
            DirectorFindings = whole.DirectorFindings;
        }

        // The layout as one deck sees it, for building that deck on its own: its rooms, the
        // doorways and windows of its rooms, its corridors and the stairwells it is an end of; the
        // deckless lookups read that deck, and heights count from its floor. It shares the tiles
        // (and warnings) of the whole, and is meant for once the layout is complete. A layout of one
        // deck is its own view of that deck.
        public LevelLayout ViewOf(int deck)
        {
            if (!HasSeveralDecks && deck == PlanDeck) return this;

            var view = new LevelLayout(this, deck);
            foreach (LevelRoom room in Rooms.Values)
                if (room.Deck == deck) view.Rooms[room.Node.Id] = room;
            view.Doorways.AddRange(Doorways.FindAll(doorway => doorway.Room.Deck == deck));
            view.DoorwaysFromBelow.AddRange(Doorways.FindAll(doorway => doorway.CorridorDeck == deck && doorway.Room.Deck != deck));
            view.Windows.AddRange(Windows.FindAll(window => window.A.Deck == deck));
            view._corridors.AddRange(_corridors.FindAll(corridor => corridor.Deck == deck));
            view.Stairwells.AddRange(Stairwells.FindAll(stairwell => stairwell.Joins(deck)));
            view.Ladders.AddRange(Ladders.FindAll(ladder => ladder.Joins(deck)));
            view.Keeps.AddRange(Keeps.FindAll(keep => keep.Lower.Deck == deck));
            return view;
        }

        // The deck the deckless lookups read and heights count from: the Start deck, or a view's own.
        public int PlanDeck { get; } = StartDeck;

        public const float DefaultDeckHeight = 8f;

        public float TileSize   { get; }
        // Metres from one deck's floor to the next one's.
        public float DeckHeight { get; }

        public Dictionary<int, LevelRoom> Rooms     { get; } = new();
        public List<LevelDoorway>          Doorways  { get; } = new();
        // In a deck's view: the doorways a deck up the walls of halls on the deck below whose
        // corridors run on this one (LevelDoorway.OpensOnDeckAbove), where its corridors stay open.
        public List<LevelDoorway>          DoorwaysFromBelow { get; } = new();
        // Windows between rooms that stand one solid tile apart (RoomWindowPlanner).
        public List<RoomWindow>            Windows   { get; } = new();
        // The shafts joining rooms on neighbouring decks, one per connection between decks.
        public List<LevelStairwell>        Stairwells { get; } = new();
        // Hatch ladders between rooms stacked one over the other (LadderPlanner).
        public List<LevelLadder>           Ladders   { get; } = new();
        // Rooms standing on solid stone over an outdoor room of the deck below (CastleKeeps).
        public List<LevelKeep>             Keeps     { get; } = new();
        public List<string>                Warnings  { get; } = new();
        // The map director's plan for the map (MapDirector), set before any room is placed.
        public MapDirection Direction { get; private set; } = MapDirection.None;
        // What the director changed and found: its pacing pass, then its checks of the built rooms (BeatReview).
        public List<DirectorFinding> DirectorFindings { get; } = new();

        public void AttachDirection(MapDirection direction)
        {
            Direction = direction ?? MapDirection.None;
            DirectorFindings.AddRange(Direction.Findings);
        }

        // Every deck with something on it, lowest first; the Start deck always.
        public IEnumerable<int> Decks => _decks.Keys;
        public bool HasSeveralDecks => _decks.Count > 1;
        public bool HasDeck(int deck) => _decks.ContainsKey(deck);

        // What the player calls a deck: the Start room's is the main deck, those over it upper
        // decks, those under it lower decks, numbered outward when there are several.
        public static string DeckName(int deck) => (deck - StartDeck) switch
        {
            0              => "Main deck",
            1              => "Upper deck",
            -1             => "Lower deck",
            > 0 and var up => $"Upper deck {up}",
            var down       => $"Lower deck {-down}",
        };

        // Whether a room has the sky over it (RoomFunction.OpenCeiling: a park, a town; or a room out
        // in its world's streets, LevelRoom.Outdoors, unless that world's outside is underground): not when a
        // deck above has floor anywhere over its bounds, which its sky (SkyDomeBuilder) would rise into.
        public bool IsOpenToTheSky(LevelRoom room)
        {
            bool outside = room.Outdoors && room.Form.OutsideOpenToSky;
            if (!outside && (room.Function == null || !room.Function.OpenCeiling)) return false;
            foreach (int deck in _decks.Keys)
                if (deck > room.Deck && HasFloorWithin(deck, room.Footprint.Bounds)) return false;
            return true;
        }

        // Whether the deck below has floor under any of a room's bounds: how far its own floor may
        // sink there is then up to the ceilings under it (DeckClearance).
        public bool StandsOverTheDeckBelow(LevelRoom room) => HasFloorWithin(room.Deck - 1, room.Footprint.Bounds);

        private bool HasFloorWithin(int deck, RectInt area)
        {
            if (Tiles(deck) is not { } tiles) return false;
            foreach (Vector2Int tile in area.allPositionsWithin)
                if (tiles.Walkable.Contains(tile)) return true;
            return false;
        }

        // How high a deck's floor stands over the plan deck's, in metres.
        public float DeckBase(int deck) => (deck - PlanDeck) * DeckHeight;

        // How much of a deck's height its storey reaches below its floor, so someone a little under
        // it (on a sunken floor, at the foot of a stairwell's flight) still counts as on that deck.
        private const float StoreyBelowFloor = 0.25f;

        // The heights a deck's storey takes (x: bottom, y: top, metres over the plan deck's
        // floor): the heights DeckAt reads as that deck.
        public Vector2 StoreyOf(int deck) =>
            new(DeckBase(deck) - DeckHeight * StoreyBelowFloor, DeckBase(deck) + DeckHeight * (1f - StoreyBelowFloor));

        // The heights a room's storey takes: its deck's (StoreyOf), stretched down to a step under its
        // lowest floor and up to its ceiling where its levels or walls reach past that.
        public Vector2 StoreyOf(LevelRoom room)
        {
            Vector2 storey = StoreyOf(room.Deck);
            float floor = DeckBase(room.Deck) + RoomElevation.HeightOf(LowestFloorOf(room)) - RoomElevation.StepHeight;
            return new Vector2(Mathf.Min(storey.x, floor), Mathf.Max(storey.y, DeckBase(room.Deck) + room.WallHeight));
        }

        private static int LowestFloorOf(LevelRoom room)
        {
            int lowest = 0;
            if (room.Structure == null) return lowest;
            foreach (Vector2Int tile in room.Footprint.Tiles) lowest = Mathf.Min(lowest, room.Structure.LevelOf(tile));
            return lowest;
        }

        // A stairwell's two storeys together, from the bottom of its lower deck's to the top of its upper deck's.
        public Vector2 StoreysOf(LevelStairwell stairwell) => new(StoreyOf(stairwell.LowerDeck).x, StoreyOf(stairwell.UpperDeck).y);

        // The deck whose storey a height (metres over the plan deck's floor) falls in.
        public int DeckAt(float height) => PlanDeck + Mathf.FloorToInt(height / DeckHeight + StoreyBelowFloor);

        // How far over a floor a point may stand and still be on it: a step, for feet on a flight or a
        // jump's start.
        private const float StandingSlack = RoomElevation.StepHeight;

        // The deck whose floor a point (the level's own space) stands on: of the decks with floor at
        // its tile, the highest whose floor there is under the point, give or take a step. A room's
        // levels may take its floor past where its deck's storey ends by height alone (a floor sunk
        // over a short room below, a raised one in a tall hall); off every floor (a stairwell's
        // shaft, mid-air) the height decides, as DeckAt. Allocates nothing: it runs every frame.
        public int DeckAtLocal(Vector3 local)
        {
            Vector2Int tile = TileAtLocal(local);
            int byHeight = DeckAt(local.y), found = int.MinValue;
            float highest = float.NegativeInfinity;
            for (int deck = byHeight - 1; deck <= byHeight + 1; deck++)
            {
                if (Tiles(deck) is not { } tiles || !tiles.Walkable.Contains(tile)) continue;
                float floor = FloorHeight(deck, tile);
                if (floor > local.y + StandingSlack || floor <= highest || local.y > TopOf(deck, tiles, tile)) continue;
                highest = floor;
                found = deck;
            }
            return found != int.MinValue ? found : byHeight;
        }

        // How high a deck's space reaches at a walkable tile: its room's ceiling, or a corridor's
        // storey; a point above it (a camera over the roofs) is on no floor there.
        private float TopOf(int deck, DeckTiles tiles, Vector2Int tile) =>
            tiles.Rooms.TryGetValue(tile, out LevelRoom room) ? DeckBase(deck) + room.WallHeight : StoreyOf(deck).y;

        public Vector2Int TileAtLocal(Vector3 local) => new(Mathf.FloorToInt(local.x / TileSize), Mathf.FloorToInt(local.z / TileSize));

        public IEnumerable<Vector2Int> WalkableTiles => WalkableOn(PlanDeck);
        public IEnumerable<Vector2Int> WalkableOn(int deck) => Tiles(deck)?.Walkable ?? (IEnumerable<Vector2Int>)System.Array.Empty<Vector2Int>();

        public bool IsWalkable(Vector2Int tile) => IsWalkable(PlanDeck, tile);
        public bool IsCorridor(Vector2Int tile) => IsCorridor(PlanDeck, tile);
        public LevelRoom RoomAt(Vector2Int tile) => RoomAt(PlanDeck, tile);

        public bool IsWalkable(int deck, Vector2Int tile) => Tiles(deck)?.Walkable.Contains(tile) ?? false;
        public bool IsCorridor(int deck, Vector2Int tile) => Tiles(deck)?.Corridor.Contains(tile) ?? false;
        public LevelRoom RoomAt(int deck, Vector2Int tile) =>
            Tiles(deck) is { } tiles && tiles.Rooms.TryGetValue(tile, out LevelRoom room) ? room : null;

        // The keep standing on a tile of the plan deck (or of `deck`), or null.
        public LevelKeep KeepAt(Vector2Int tile) => KeepAt(PlanDeck, tile);
        public LevelKeep KeepAt(int deck, Vector2Int tile) =>
            Tiles(deck) is { } tiles && tiles.Keeps.TryGetValue(tile, out LevelKeep keep) ? keep : null;

        // The keep whose stair tower or wall-walk stands on this deck's tile (CastleKeeps.MarkTowers), or null.
        public LevelKeep CastleAt(int deck, Vector2Int tile) =>
            Tiles(deck) is { } tiles && tiles.Castle.TryGetValue(tile, out LevelKeep keep) ? keep : null;

        internal void AddToCastle(LevelKeep keep, int deck, IEnumerable<Vector2Int> tiles)
        {
            DeckTiles onDeck = TilesOrNew(deck);
            foreach (Vector2Int tile in tiles) onDeck.Castle[tile] = keep;
        }

        // The room at a point in the level's own space (metres from its origin), on the deck whose
        // floor it stands on (DeckAtLocal); null in a corridor.
        public LevelRoom RoomAtLocal(Vector3 local) => RoomAt(DeckAtLocal(local), TileAtLocal(local));

        public void AddRoom(LevelRoom room)
        {
            Rooms[room.Node.Id] = room;
            DeckTiles tiles = TilesOrNew(room.Deck);
            foreach (Vector2Int tile in room.Footprint.Tiles)
            {
                tiles.Walkable.Add(tile);
                tiles.Rooms[tile] = room;
            }
        }

        // Takes `tiles` out of a room's floor (a stair core, LevelLayoutBuilder), before any corridor
        // claims them: they are no longer the room's, nor floor, until something else is put there.
        internal void CutFromRoom(LevelRoom room, IReadOnlyList<Vector2Int> tiles)
        {
            DeckTiles onDeck = TilesOrNew(room.Deck);
            foreach (Vector2Int tile in tiles)
            {
                if (!onDeck.Rooms.TryGetValue(tile, out LevelRoom owner) || owner != room) continue;
                onDeck.Rooms.Remove(tile);
                onDeck.Walkable.Remove(tile);
            }
            room.Cut(tiles);
        }

        // Cuts `tiles` out of the keep's lower room (CutFromRoom) and stands the keep on them; the
        // first tiles given add the keep to the level.
        internal void AddToKeep(LevelKeep keep, IReadOnlyList<Vector2Int> tiles)
        {
            CutFromRoom(keep.Lower, tiles);
            DeckTiles onDeck = TilesOrNew(keep.Lower.Deck);
            foreach (Vector2Int tile in tiles) onDeck.Keeps[tile] = keep;
            keep.Add(tiles);
            if (!Keeps.Contains(keep)) Keeps.Add(keep);
        }

        // Shifts rooms that are already placed, together, before any corridor is built. All are
        // lifted before any is put down, so rooms moving into each other's old tiles stay whole.
        public void MoveRooms(IReadOnlyList<LevelRoom> rooms, Vector2Int offset)
        {
            foreach (LevelRoom room in rooms)
            {
                DeckTiles tiles = TilesOrNew(room.Deck);
                foreach (Vector2Int tile in room.Footprint.Tiles)
                {
                    tiles.Walkable.Remove(tile);
                    tiles.Rooms.Remove(tile);
                }
            }
            foreach (LevelRoom room in rooms) AddRoom(room.Translated(offset));
        }

        // The corridors, each on its deck: one per connection, two for a connection between decks
        // (from each room to its stairwell).
        private readonly List<LevelCorridor> _corridors = new();

        // --- Areas (rework step 10) ------------------------------------------------------

        private readonly List<LevelArea> _areas;

        // Neighbouring rooms of one open world run together (AreaPlanner); shared with every view.
        public IReadOnlyList<LevelArea> Areas => _areas;

        public void AddArea(LevelArea area) => _areas.Add(area);

        // Takes a room out of its area (one that won't stand out in the area's world after all): the
        // area gives way to what is left of it (LevelArea.Without), maybe nothing.
        public void LeaveArea(int room)
        {
            int index = _areas.FindIndex(area => area.Holds(room));
            if (index < 0) return;
            List<LevelArea> parts = _areas[index].Without(room);
            _areas.RemoveAt(index);
            _areas.InsertRange(index, parts);
        }

        // The area a room is a site of, or null.
        public LevelArea AreaOf(int room)
        {
            foreach (LevelArea area in _areas)
                if (area.Holds(room)) return area;
            return null;
        }

        // The area whose threshold a connection is, or null for an ordinary doorway or hallway.
        public LevelArea AreaJoinedBy(MapConnection connection)
        {
            foreach (LevelArea area in _areas)
                if (area.Joins(connection)) return area;
            return null;
        }

        // Whether a connection's two rooms are put together (DirectRoomAligner): a direct link on
        // the map, or a threshold inside an area.
        public bool JoinsDirectly(MapConnection connection) => connection.Direct || AreaJoinedBy(connection) != null;

        public void AddThreshold(int deck, Vector2Int tile, LevelThreshold threshold) => TilesOrNew(deck).Thresholds[tile] = threshold;

        public bool TryGetThreshold(Vector2Int tile, out LevelThreshold threshold) => TryGetThreshold(PlanDeck, tile, out threshold);

        public bool TryGetThreshold(int deck, Vector2Int tile, out LevelThreshold threshold)
        {
            threshold = default;
            return Tiles(deck) is { } tiles && tiles.Thresholds.TryGetValue(tile, out threshold);
        }

        // Metres a corridor tile's walls and ceiling stand over its deck's floor: `corridorHeight`
        // over its rise (CorridorRise), or a threshold's own height.
        public float CorridorTop(Vector2Int tile, float corridorHeight) =>
            TryGetThreshold(tile, out LevelThreshold threshold) ? threshold.Height : corridorHeight + CorridorRise(tile);

        // Every corridor's tiles, from one doorway to the other (or to its stairwell).
        public IEnumerable<LevelCorridor> Corridors => _corridors;

        // The tiles of a connection's corridor on the plan deck (see CorridorsOf for every deck).
        public IReadOnlyList<Vector2Int> CorridorOf(MapConnection connection)
        {
            foreach (LevelCorridor corridor in _corridors)
                if (corridor.Connection == connection && corridor.Deck == PlanDeck) return corridor.Tiles;
            return System.Array.Empty<Vector2Int>();
        }

        // A connection's corridors, on whichever decks they run.
        public IEnumerable<LevelCorridor> CorridorsOf(MapConnection connection)
        {
            foreach (LevelCorridor corridor in _corridors)
                if (corridor.Connection == connection) yield return corridor;
        }

        public void AddCorridor(MapConnection connection, IReadOnlyList<Vector2Int> tiles) => AddCorridor(connection, PlanDeck, tiles);

        public void AddCorridor(MapConnection connection, int deck, IReadOnlyList<Vector2Int> tiles)
        {
            _corridors.Add(new LevelCorridor(connection, deck, tiles));
            DeckTiles onDeck = TilesOrNew(deck);
            foreach (Vector2Int tile in tiles)
            {
                onDeck.Walkable.Add(tile);
                onDeck.Corridor.Add(tile);
            }
        }

        // A stairwell's shaft is floor on both of its decks, part of neither deck's rooms.
        public void AddStairwell(LevelStairwell stairwell)
        {
            Stairwells.Add(stairwell);
            AddShaft(stairwell.Shaft, stairwell.LowerDeck);
            AddShaft(stairwell.Shaft, stairwell.UpperDeck);
        }

        private void AddShaft(RectInt shaft, int deck)
        {
            DeckTiles onDeck = TilesOrNew(deck);
            foreach (Vector2Int tile in shaft.allPositionsWithin)
            {
                onDeck.Walkable.Add(tile);
                onDeck.Corridor.Add(tile);
            }
        }

        // Sets how a corridor climbs between its doorways' levels (CorridorSteps, one per tile).
        internal void SetCorridorSteps(LevelCorridor corridor, CorridorSteps steps)
        {
            if (steps != null && steps.Count != corridor.Tiles.Count)
                throw new System.ArgumentException("One step per corridor tile.", nameof(steps));
            corridor.SetSteps(steps);
            if (steps == null) return;

            DeckTiles onDeck = TilesOrNew(corridor.Deck);
            for (int i = 0; i < steps.Count; i++)
                if (steps.LevelAt(i) != 0 || steps.HasFlight(i))
                    onDeck.Steps[corridor.Tiles[i]] = (steps.LevelAt(i), steps.UpAt(i));
        }

        // A corridor tile's floor level (a flight's lower one); 0 for a flat corridor and off the corridors.
        public int CorridorLevelOf(int deck, Vector2Int tile) =>
            Tiles(deck) is { } tiles && tiles.Steps.TryGetValue(tile, out var step) ? step.level : 0;

        // The way the flight on a corridor tile climbs, if one stands there.
        public bool TryGetCorridorFlight(int deck, Vector2Int tile, out Vector2Int up)
        {
            up = Tiles(deck) is { } tiles && tiles.Steps.TryGetValue(tile, out var step) ? step.up : Vector2Int.zero;
            return up != Vector2Int.zero;
        }

        public bool TryGetCorridorFlight(Vector2Int tile, out Vector2Int up) => TryGetCorridorFlight(PlanDeck, tile, out up);

        // Metres a corridor tile's floor reaches over its deck's at its top: a flight's head end,
        // which its walls and ceiling stand over; 0 off the corridors.
        public float CorridorRise(Vector2Int tile)
        {
            if (!IsCorridor(tile)) return 0f;
            int level = CorridorLevelOf(PlanDeck, tile);
            return RoomElevation.HeightOf(TryGetCorridorFlight(tile, out _) ? level + 1 : level);
        }

        // The highest corridor rise among the tiles touching a point on the floor plan (tile units):
        // for the floor and ceiling a diagonal corridor's notch fills (LevelWallPlan.Fills).
        public float CorridorRiseNear(Vector2 point)
        {
            float rise = 0f;
            for (int dx = -1; dx <= 1; dx += 2)
                for (int dy = -1; dy <= 1; dy += 2)
                    rise = Mathf.Max(rise, CorridorRise(new Vector2Int(Mathf.FloorToInt(point.x + dx * 0.49f), Mathf.FloorToInt(point.y + dy * 0.49f))));
            return rise;
        }

        // The stairwell whose shaft takes `tile` on `deck`, either of its ends; null for any other tile.
        public LevelStairwell StairwellAt(int deck, Vector2Int tile)
        {
            foreach (LevelStairwell stairwell in Stairwells)
                if (stairwell.Joins(deck) && stairwell.Shaft.Contains(tile)) return stairwell;
            return null;
        }

        public void AddLadder(LevelLadder ladder) => Ladders.Add(ladder);

        // The hatch ladder on `tile` of `deck`, either end: the lower deck builds no ceiling there,
        // the upper deck no floor. Null for any other tile.
        public LevelLadder LadderAt(int deck, Vector2Int tile)
        {
            foreach (LevelLadder ladder in Ladders)
                if (ladder.Tile == tile && ladder.Joins(deck)) return ladder;
            return null;
        }

        // The stairwell a connection between decks climbs (its own, or one it shares); null for a
        // connection on one deck or through a hall.
        public LevelStairwell StairwellOf(MapConnection connection)
        {
            foreach (LevelStairwell stairwell in Stairwells)
                if (stairwell.Serves(connection)) return stairwell;
            return null;
        }

        public LevelStairwell StairwellAt(Vector2Int tile) => StairwellAt(PlanDeck, tile);

        private DeckTiles Tiles(int deck) => _decks.TryGetValue(deck, out DeckTiles tiles) ? tiles : null;

        private DeckTiles TilesOrNew(int deck)
        {
            if (!_decks.TryGetValue(deck, out DeckTiles tiles)) _decks[deck] = tiles = new DeckTiles();
            return tiles;
        }

        // A doorway's middle on the floor it opens onto (its room's deck, up its level) and the way
        // out of the room it faces, in the level's space (LevelDoorway.Middle, Level, Facing).
        public Vector3 DoorwayMiddle(LevelDoorway doorway) =>
            new(doorway.Middle.x * TileSize, DeckBase(doorway.Room.Deck) + RoomElevation.HeightOf(doorway.Level), doorway.Middle.y * TileSize);

        // How high a doorway's opening is clear over its floor: the corridor's height, or less under
        // a room ceiling that comes lower than the corridor's over a raised doorway.
        public static float DoorwayClearHeight(LevelDoorway doorway, float corridorHeight) =>
            Mathf.Min(corridorHeight, doorway.Room.WallHeight - RoomElevation.HeightOf(doorway.Level));
        public static Vector3 DoorwayOutward(LevelDoorway doorway) => new(doorway.Facing.x, 0f, doorway.Facing.y);

        // The floor a window's sill stands on: the higher of the floors either side (a window
        // joins rooms on one deck).
        public float WindowFloor(RoomWindow window) =>
            Mathf.Max(FloorHeight(window.A.Deck, window.TileA), FloorHeight(window.B.Deck, window.TileB));

        // One tile's rectangle on the floor plan (x, z), in the level's space.
        public Rect TileLocalRect(Vector2Int tile) => new(tile.x * TileSize, tile.y * TileSize, TileSize, TileSize);

        // Centre of a tile on the floor plan, at the plan deck's floor height (0).
        public Vector3 TileToLocal(Vector2Int tile) => new((tile.x + 0.5f) * TileSize, 0f, (tile.y + 0.5f) * TileSize);

        // How high a tile's floor stands, in metres: its deck's floor plus its level in a room
        // with raised or sunken floor (RoomElevation), or a corridor tile's up to a raised doorway
        // (CorridorSteps); a flat corridor's or a flat room's is its deck's. A flight of stairs
        // counts as its lower level.
        public float FloorHeight(Vector2Int tile) => FloorHeight(PlanDeck, tile);

        public float FloorHeight(int deck, Vector2Int tile)
        {
            LevelRoom room = RoomAt(deck, tile);
            if (room == null) return DeckBase(deck) + RoomElevation.HeightOf(CorridorLevelOf(deck, tile));
            return DeckBase(deck) + (room.Structure != null ? RoomElevation.HeightOf(room.Structure.LevelOf(tile)) : 0f);
        }

        // How high the ground stands at a point on the floor plan (tile units), in metres: its
        // tile's floor plus any overgrowth lying on it (LevelRoom.OvergrowthAt), or the surface of
        // rolling ground (GroundSurface), which passes through each tile's floor at its middle,
        // give or take its relief.
        public float GroundHeight(Vector2 point) => GroundHeight(PlanDeck, point);

        public float GroundHeight(int deck, Vector2 point)
        {
            var tile = new Vector2Int(Mathf.FloorToInt(point.x), Mathf.FloorToInt(point.y));
            LevelRoom room = RoomAt(deck, tile);
            if (room?.Structure != null && room.Structure.IsGround(tile))
                return DeckBase(deck) + GroundSurface.HeightAt(room.Structure, point);
            OvergrowthField overgrowth = room?.OvergrowthAt(tile);
            return FloorHeight(deck, tile) + (overgrowth != null ? overgrowth.HeightAt(point) : 0f);
        }

        // The middle of a tile, standing on its ground: where things put on that tile go.
        public Vector3 TileToFloor(Vector2Int tile) => TileToFloor(PlanDeck, tile);

        public Vector3 TileToFloor(int deck, Vector2Int tile) => TileToLocal(tile) + Vector3.up * GroundHeight(deck, tile + TileMiddle);

        // Where someone stands at a spot: on its tile's floor, or on the overpass deck over it.
        public Vector3 SpotToFloor(StandSpot spot) => SpotToFloor(PlanDeck, spot);

        public Vector3 SpotToFloor(int deck, StandSpot spot)
        {
            Overpass overpass = spot.OnDeck ? RoomAt(deck, spot.Tile)?.Structure?.OverpassAbove(spot.Tile) : null;
            return overpass != null ? TileToLocal(spot.Tile) + Vector3.up * (DeckBase(deck) + RoomElevation.HeightOf(overpass.Level))
                                    : TileToFloor(deck, spot.Tile);
        }

        // The room's centre, on the ground of the tile it falls in.
        public Vector3 RoomCenterLocal(LevelRoom room) =>
            new(room.Anchor.x * TileSize, GroundHeight(room.Deck, room.Anchor), room.Anchor.y * TileSize);

        // The room's bounding rectangle on the floor plan (x, z), in the level's space.
        public Rect RoomLocalRect(LevelRoom room)
        {
            RectInt bounds = room.Footprint.Bounds;
            return Rect.MinMaxRect(bounds.xMin * TileSize, bounds.yMin * TileSize, bounds.xMax * TileSize, bounds.yMax * TileSize);
        }

        // World-space footprint of everything walkable on every deck, for fitting the world map to the level.
        public Rect LocalBounds()
        {
            Vector2Int min = new(int.MaxValue, int.MaxValue), max = new(int.MinValue, int.MinValue);
            bool any = false;
            foreach (DeckTiles tiles in _decks.Values)
                foreach (Vector2Int tile in tiles.Walkable)
                {
                    min = Vector2Int.Min(min, tile);
                    max = Vector2Int.Max(max, tile);
                    any = true;
                }
            return any ? Rect.MinMaxRect(min.x * TileSize, min.y * TileSize, (max.x + 1) * TileSize, (max.y + 1) * TileSize) : Rect.zero;
        }
    }
}
