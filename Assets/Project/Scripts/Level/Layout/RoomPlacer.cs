using System.Collections.Generic;
using UnityEngine;
using CGD.Core;
using CGD.Factions;
using CGD.Map;

namespace CGD.Level
{
    // Turns map nodes into rooms:
    //   1. Each node gets a grid cell from its editor position (the generator already lays
    //      nodes out on a column/lane grid; hand-moved nodes snap to the nearest free cell).
    //   2. It uses the function pinned on the node (MapNode.Place), or picks one (lobby,
    //      park…) of its category, favouring functions that
    //      prefer the room's ship section, and one of the function's layouts (the node's
    //      pinned one, MapNode.Layout, if it has one). A function spanning several cells
    //      claims free neighbouring cells; with none free it stays in one.
    //   3. The room fills its cells minus a gap for corridors — a single-cell room may be
    //      smaller and centred — and gets a hand-built landmark or a generated floor plan.
    public class RoomPlacer
    {
        // Smallest room a function may ask for: room for a doorway on each side.
        private const int MinRoomTiles = 4;

        private readonly LevelBuildSettings _settings;
        private readonly RoomShapeSelector _shapes;

        public RoomPlacer(LevelBuildSettings settings)
        {
            _settings = settings;
            _shapes   = new RoomShapeSelector(settings.MinRoomWidthTiles);
        }

        public void Place(MapGraph graph, Vector2 nodeSpacing, Seed seed, LevelLayout layout, MapContentSettings content)
        {
            Dictionary<int, Vector2Int> cells = AssignCells(graph, nodeSpacing);
            Dictionary<int, int> connections = CountConnections(graph);
            Dictionary<int, List<Vector2Int>> toward = ConnectionDirections(graph, cells);
            // Per deck: rooms on different decks may claim the same cells.
            var claimed = new DeckTileSets();
            foreach (MapNode node in graph.Nodes) claimed.On(node.Deck).Add(cells[node.Id]);
            HashSet<RoomFunction> usedUnique = PinnedUniquePlaces(graph);
            MapDirection direction = layout.Direction;
            var neighbours = new List<int>();
            var placedTiles = new Dictionary<int, int>();
            var decks = new HashSet<int>();
            foreach (MapNode node in graph.Nodes) decks.Add(node.Deck);
            // Every room's world first, so neighbouring rooms of an open one can be grouped into
            // areas before any is placed; each is drawn from its own seed layer, as it always was.
            var forms = new Dictionary<int, WorldForm>();
            foreach (MapNode node in graph.Nodes)
            {
                FactionDefinition holder = FactionOf(node, content);
                forms[node.Id] = FormOf(node, StyleOf(holder, StrengthOf(holder, node)), seed);
            }
            foreach (LevelArea area in AreaPlanner.Plan(graph, forms, _settings.Areas, seed.Derive("areas"))) layout.AddArea(area);

            foreach (MapNode node in MapDirector.PlacementOrder(graph, direction))
            {
                RandomStream random = seed.Derive(node.Id).Stream();
                MapSectionDefinition section = content != null && node.HasSection ? content.GetSection(node.Section) : null;
                RoomFunction function = node.Place as RoomFunction;
                LevelArea inArea = layout.AreaOf(node.Id);
                if (function == null)
                {
                    List<RoomFunction> candidates = FunctionsInCategory(node, layout, usedUnique);
                    if (inArea != null) candidates = SitedIn(inArea.Form, candidates);
                    HashSet<RoomFunction> beside = NeighbourPlaces(graph, node, layout, neighbours);
                    float repeat = _settings.Director != null ? _settings.Director.RepeatNeighbour : 1f;
                    function = random.PickWeighted(candidates, f => f == null ? 0f : f.WeightIn(section) * (beside.Contains(f) ? repeat : 1f));
                }
                FactionDefinition faction = FactionOf(node, content);
                float strength = StrengthOf(faction, node);
                FactionStyle style = StyleOf(faction, strength);
                // Its own seed layer, so a function without layouts rolls exactly as before. The
                // holder's own takes on the place join the choice (RoomFunction.PickLayout).
                RoomLayout roomLayout = function != null
                    ? function.PickLayout(seed.Derive(node.Id).Derive("layout").Stream(), faction, style, node.Layout as RoomLayout) : null;
                WorldForm form = forms[node.Id];
                bool outdoors = IsOutdoors(graph, node, function, form, layout, seed, inArea != null);
                // Beside a set piece already placed, an ordinary fight spans one cell rather than
                // come out bigger than it.
                int tileLimit = MapDirector.AreaLimit(graph, node.Id, direction, placedTiles, neighbours);
                Vector2Int span = function != null ? function.CellsWith(roomLayout) : Vector2Int.one;
                // Streets need room for a few buildings.
                if (outdoors) span = Vector2Int.Max(span, form.OutdoorCells);
                if (TilesOf(BlockArea(new RectInt(Vector2Int.zero, span))) > tileLimit) span = Vector2Int.one;
                RectInt block = ClaimBlock(cells[node.Id], span, claimed.On(node.Deck), random);
                // Held to less than its world's outside needs (beside a set piece, or with its neighbouring
                // cells taken), it stays an interior, where its place has the room to itself, unless pinned outdoors.
                if (outdoors && !PinnedOutdoors(node) && !Holds(block.size, form.OutdoorCells))
                    outdoors = false;
                // A site of an area stands out in its world; one that won't (its place has no site
                // there, or it was held too small) leaves the area, and the area's edge moves.
                if (inArea != null && !outdoors) layout.LeaveArea(node.Id);
                connections.TryGetValue(node.Id, out int count);
                RoomBeat beat = direction.BeatOf(node.Id);

                float height = _settings.WallHeightOf(function);
                if (outdoors) height = Mathf.Max(height, form.OutdoorWallHeight);
                // Under a deck its ceiling keeps below the floor above; one with nothing of that deck over
                // it gets its own height back once every room is in place (DeckClearance.LiftCeilings).
                if (decks.Contains(node.Deck + 1)) height = Mathf.Min(height, _settings.MostHeightUnderADeck);
                FactionDefinition breach  = content != null && node.HasBreachFaction ? content.GetFaction(node.BreachFaction) : null;
                ShipSide side = function != null ? function.SideIn(section) : section != null ? section.Side : ShipSide.None;
                LandmarkRoomDefinition landmark = function != null ? function.Landmark : null;
                if (function != null && function.IsUnique) usedUnique.Add(function);
                if (landmark != null && TryPlaceLandmark(landmark, BlockArea(block), count, toward[node.Id], seed.Derive(node.Id).Derive("turn").Stream(),
                                                         out RoomFootprint landmarkFootprint, out int landmarkTurns))
                {
                    layout.AddRoom(new LevelRoom(node, landmarkFootprint, function, height, landmark, faction, breach, side: side,
                                                 designStrength: strength, landmarkTurns: landmarkTurns, beat: beat));
                    placedTiles[node.Id] = landmarkFootprint.Count;
                    continue;
                }
                if (landmark != null)
                    layout.Warnings.Add($"Landmark '{landmark.name}' doesn't fit {node.Type} #{node.Id} (too big, or fewer doorways than its {count} connections); generated instead.");

                RectInt area = WithinLimit(RoomArea(block, function, roomLayout, random, style, _settings.DesignFor(side), direction.SizeScaleOf(node.Id)), tileLimit);
                IReadOnlyList<RoomShape> functionShapes = function != null ? function.ShapesWith(roomLayout) : null;
                IReadOnlyList<RoomShape> shapeList = functionShapes != null && functionShapes.Count > 0 ? functionShapes : _settings.DefaultShapes;
                RoomFootprint footprint = _shapes.Build(shapeList, count, area, random, style);
                layout.AddRoom(new LevelRoom(node, footprint, function, height, faction: faction, breachFaction: breach,
                                             chamfer: function != null ? function.ChamferOr(_settings.RoomChamfer) : _settings.RoomChamfer, side: side,
                                             designStrength: strength, roomLayout: roomLayout, beat: beat, form: form, outdoors: outdoors,
                                             pocket: outdoors ? PocketOf(node, form, seed) : null));
                placedTiles[node.Id] = footprint.Count;
            }

            // The areas are settled once every room has stood or left: each room learns its own.
            foreach (LevelArea area in layout.Areas)
                foreach (int room in area.Rooms)
                    layout.Rooms[room].JoinArea(area);
        }

        private static FactionDefinition FactionOf(MapNode node, MapContentSettings content) =>
            content != null && node.HasFaction ? content.GetFaction(node.Faction) : null;

        private float StrengthOf(FactionDefinition faction, MapNode node) =>
            faction != null ? _settings.TerritoryDepth.StrengthOf(node.FactionInfluence) : 1f;

        private FactionStyle StyleOf(FactionDefinition faction, float strength) => new(_settings.DesignFor(faction), strength);

        // Of `candidates`, the places an area's world can stand outside (WorldForm.BuildsOutside), so
        // the room stays a site of the area; all of them when none would be left (it then leaves it).
        private static List<RoomFunction> SitedIn(WorldForm form, List<RoomFunction> candidates)
        {
            List<RoomFunction> sited = candidates.FindAll(f => f != null && form.BuildsOutside(f));
            return sited.Count > 0 ? sited : candidates;
        }

        // The holder's world for the room: the node's pinned form when the holder's design lists it,
        // otherwise one picked from the design's forms when the build makes forms. From its own seed
        // layer, so whether forms are on never changes what the room's other rolls come to.
        private WorldForm FormOf(MapNode node, FactionStyle style, Seed seed)
        {
            if (!style.HasDesign) return null;
            if (node.Form is WorldForm pinned && style.Design.HasForm(pinned)) return pinned;
            return _settings.BuildWorldForms ? style.PickForm(seed.Derive(node.Id).Derive("form").Stream()) : null;
        }

        // The sibling world to nest in an outdoor room: always when the node pins one, otherwise by
        // the world's pocket chance, drawn from a seed layer of its own.
        private static WorldPocket PocketOf(MapNode node, WorldForm form, Seed seed)
        {
            WorldPocket pocket = form.Pocket;
            if (pocket == null) return null;
            if (node.FormSetting == FormSetting.OutdoorsWithPocket) return pocket;
            return seed.Derive(node.Id).Derive("pocket").Stream().Chance(pocket.Chance) ? pocket : null;
        }

        private static bool PinnedOutdoors(MapNode node) =>
            node.FormSetting == FormSetting.Outdoors || node.FormSetting == FormSetting.OutdoorsWithPocket;

        // Whether a block of `cells` holds `wanted` either way round.
        private static bool Holds(Vector2Int cells, Vector2Int wanted) =>
            (cells.x >= wanted.x && cells.y >= wanted.y) || (cells.x >= wanted.y && cells.y >= wanted.x);

        // Whether the room is out in its world's streets: never a landmark (it brings its own
        // interior); as the node pins it; otherwise never for a place the world keeps indoors (it has
        // no site for it), always for a site of an area (`inArea`: the turns between streets and
        // interiors are the area's edge), else by the world's outdoor share but never beside a room
        // of the same world that is already outdoors, so interiors and streets take turns (in, out,
        // in). The share is drawn from a seed layer of its own.
        private static bool IsOutdoors(MapGraph graph, MapNode node, RoomFunction function, WorldForm form, LevelLayout layout, Seed seed,
                                       bool inArea)
        {
            if (form == null || form.Outside == null || (function != null && function.Landmark != null)) return false;
            switch (node.FormSetting)
            {
                case FormSetting.Indoors:  return false;
                case FormSetting.Outdoors:
                case FormSetting.OutdoorsWithPocket: return true;
            }
            if (!form.BuildsOutside(function)) return false;
            if (inArea) return true;
            foreach (MapConnection connection in graph.Connections)
            {
                if (!connection.Connects(node.Id)) continue;
                if (layout.Rooms.TryGetValue(connection.Other(node.Id), out LevelRoom neighbour) && neighbour.Outdoors && neighbour.Form == form)
                    return false;
            }
            return seed.Derive(node.Id).Derive("outdoors").Stream().Chance(form.OutdoorShare);
        }

        // One-of-a-kind places pinned anywhere are spoken for before any room picks, so a room
        // earlier in the graph can't take the bridge a later room is pinned to.
        private static HashSet<RoomFunction> PinnedUniquePlaces(MapGraph graph)
        {
            var pinned = new HashSet<RoomFunction>();
            foreach (MapNode node in graph.Nodes)
                if (node.Place is RoomFunction { IsUnique: true } place) pinned.Add(place);
            return pinned;
        }

        // The places of the room's category (any place for an uncategorised room), whatever
        // its node type. A unique place (any hand-built landmark) is used once per map at most. A category with
        // no place keeps every place, so a hand-set category never leaves a room bare.
        private List<RoomFunction> FunctionsInCategory(MapNode node, LevelLayout layout, HashSet<RoomFunction> usedUnique)
        {
            List<RoomFunction> matching = Matching(node.Category, usedUnique);
            if (matching.Count > 0 || node.Category == RoomCategory.None) return matching;

            layout.Warnings.Add($"No {node.Category} room function for {node.Type} #{node.Id}; picked any.");
            return Matching(RoomCategory.None, usedUnique);
        }

        // RoomCategory.None matches every place.
        private List<RoomFunction> Matching(RoomCategory category, HashSet<RoomFunction> usedUnique)
        {
            var matching = new List<RoomFunction>();
            foreach (RoomFunction function in _settings.Functions)
            {
                if (function == null || (category != RoomCategory.None && function.Category != category)) continue;
                if (usedUnique.Contains(function)) continue;
                matching.Add(function);
            }
            return matching;
        }

        // --- Cells ---------------------------------------------------------------------

        // Each node's cell, from its editor position, the nearest free one on its deck. A room on
        // another deck than the Start room's is moved, with the rooms on its deck it is linked to,
        // so that the room it climbs from or comes down from stands right under or over it: the
        // decks stack, rather than spread side by side as the editor draws them.
        private static Dictionary<int, Vector2Int> AssignCells(MapGraph graph, Vector2 nodeSpacing)
        {
            var cells = new Dictionary<int, Vector2Int>();
            var taken = new DeckTileSets();
            Vector2 spacing = new(Mathf.Max(1f, nodeSpacing.x), Mathf.Max(1f, nodeSpacing.y));
            Dictionary<int, Vector2Int> stacked = DeckStacking.Offsets(graph, node => PreferredCell(node, spacing));

            foreach (MapNode node in graph.Nodes)
            {
                Vector2Int preferred = PreferredCell(node, spacing) + stacked[node.Id];
                HashSet<Vector2Int> onDeck = taken.On(node.Deck);
                Vector2Int coords = NearestFreeCell(preferred, onDeck);
                onDeck.Add(coords);
                cells[node.Id] = coords;
            }
            return cells;
        }

        // The editor's y grows downward; the level's tile y is world +z.
        private static Vector2Int PreferredCell(MapNode node, Vector2 spacing) =>
            new(Mathf.RoundToInt(node.Position.x / spacing.x), -Mathf.RoundToInt(node.Position.y / spacing.y));

        private static Vector2Int NearestFreeCell(Vector2Int preferred, HashSet<Vector2Int> taken)
        {
            if (!taken.Contains(preferred)) return preferred;

            for (int radius = 1; ; radius++)
                for (int dx = -radius; dx <= radius; dx++)
                    for (int dy = -radius; dy <= radius; dy++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != radius) continue;
                        var candidate = preferred + new Vector2Int(dx, dy);
                        if (!taken.Contains(candidate)) return candidate;
                    }
        }

        // A block of `size` cells (either way round) containing `home` whose other cells are
        // unclaimed — every node's own cell is claimed from the start, so a big room never
        // pushes a neighbour out. Tried in random order; one cell when nothing fits.
        private static RectInt ClaimBlock(Vector2Int home, Vector2Int size, HashSet<Vector2Int> claimed, RandomStream random)
        {
            var single = new RectInt(home, Vector2Int.one);
            if (size == Vector2Int.one) return single;

            var candidates = new List<RectInt>();
            foreach (Vector2Int s in size.x == size.y ? new[] { size } : new[] { size, new Vector2Int(size.y, size.x) })
                for (int ox = home.x - s.x + 1; ox <= home.x; ox++)
                    for (int oy = home.y - s.y + 1; oy <= home.y; oy++)
                        candidates.Add(new RectInt(new Vector2Int(ox, oy), s));
            random.Shuffle(candidates);

            foreach (RectInt block in candidates)
            {
                if (!IsFree(block, home, claimed)) continue;
                foreach (Vector2Int cell in block.allPositionsWithin) claimed.Add(cell);
                return block;
            }
            return single;
        }

        private static bool IsFree(RectInt block, Vector2Int home, HashSet<Vector2Int> claimed)
        {
            foreach (Vector2Int cell in block.allPositionsWithin)
                if (cell != home && claimed.Contains(cell)) return false;
            return true;
        }

        // --- Areas -----------------------------------------------------------------------

        // The tiles a block of cells offers: all of it but half a gap on each side.
        private RectInt BlockArea(RectInt block)
        {
            int cell = _settings.CellTiles, inset = _settings.GapTiles / 2;
            return new RectInt(block.xMin * cell + inset, block.yMin * cell + inset,
                block.width * cell - _settings.GapTiles, block.height * cell - _settings.GapTiles);
        }

        // The places of the rooms already given one next to `node`, so it can be told apart from them.
        private static HashSet<RoomFunction> NeighbourPlaces(MapGraph graph, MapNode node, LevelLayout layout, List<int> neighbours)
        {
            var places = new HashSet<RoomFunction>();
            graph.GetNeighbors(node.Id, neighbours);
            foreach (int id in neighbours)
                if (layout.Rooms.TryGetValue(id, out LevelRoom room) && room.Function != null) places.Add(room.Function);
            return places;
        }

        // Multi-cell rooms fill their block; single-cell rooms may be smaller, centred.
        // `directorScale`: the map director's size for the room's beat and depth (MapDirection).
        private RectInt RoomArea(RectInt block, RoomFunction function, RoomLayout roomLayout, RandomStream random, FactionStyle style,
                                 ShipSideDesign sideDesign, float directorScale)
        {
            RectInt area = BlockArea(block);
            if (function == null || block.width * block.height > 1) return area;

            int size = function.RollSize(random, MinRoomTiles, _settings.RoomTiles, roomLayout);
            float scale = _settings.RoomSizeScale * style.RoomSizeScale * (sideDesign != null ? sideDesign.RoomSizeScale : 1f) * directorScale;
            if (!Mathf.Approximately(scale, 1f)) size = Mathf.Clamp(Mathf.RoundToInt(size * scale), MinRoomTiles, _settings.RoomTiles);
            int inset = (_settings.RoomTiles - size) / 2;
            return new RectInt(area.xMin + inset, area.yMin + inset, size, size);
        }

        private static int TilesOf(RectInt area) => area.width * area.height;

        // `area`, or the centred square no bigger than `tileLimit` tiles inside it (never under
        // MinRoomTiles a side). A footprint lies within its area, so it is no bigger either.
        private static RectInt WithinLimit(RectInt area, int tileLimit)
        {
            if (TilesOf(area) <= tileLimit) return area;
            int side = Mathf.Max(MinRoomTiles, Mathf.Min(Mathf.Min(area.width, area.height), Mathf.FloorToInt(Mathf.Sqrt(tileLimit))));
            return new RectInt(area.xMin + (area.width - side) / 2, area.yMin + (area.height - side) / 2, side, side);
        }

        // The landmark's footprint, turned by whichever quarter turns fit the area and leave a
        // doorway for every connection; of those, the one whose doorways face the most connected
        // rooms (`toward`: the side each connection leaves by). Ties are rolled from `random`,
        // which a landmark with one best turn never touches.
        private static bool TryPlaceLandmark(LandmarkRoomDefinition landmark, RectInt area, int connections, IReadOnlyList<Vector2Int> toward,
                                             RandomStream random, out RoomFootprint footprint, out int turns)
        {
            footprint = null;
            turns = 0;
            Vector2Int size = landmark.SizeTiles;
            if (size.x < 1 || size.y < 1) return false;

            var best = new List<(int turns, RoomFootprint footprint)>();
            int bestScore = -1;
            for (int turn = 0; turn < (landmark.CanTurn ? 4 : 1); turn++)
            {
                Vector2Int turned = LandmarkTurn.Size(size, turn);
                if (turned.x > area.width || turned.y > area.height) continue;

                RoomFootprint candidate = TurnedFootprint(landmark, area, turn);
                if (candidate.Sockets.Count < connections) continue;

                int score = DoorsFacing(candidate, toward);
                if (score > bestScore)
                {
                    bestScore = score;
                    best.Clear();
                }
                if (score == bestScore) best.Add((turn, candidate));
            }
            if (best.Count == 0) return false;

            (turns, footprint) = best.Count == 1 ? best[0] : random.Pick(best);
            return true;
        }

        private static RoomFootprint TurnedFootprint(LandmarkRoomDefinition landmark, RectInt area, int turns)
        {
            Vector2Int size = LandmarkTurn.Size(landmark.SizeTiles, turns);
            var origin = new Vector2Int(area.xMin + (area.width - size.x) / 2, area.yMin + (area.height - size.y) / 2);
            var sockets = new List<DoorSocket>();
            foreach (LandmarkDoorway doorway in landmark.Doorways)
            {
                Vector2Int tile = LandmarkTurn.Tile(doorway.Tile, landmark.SizeTiles, turns);
                sockets.Add(new DoorSocket(origin + tile, LandmarkDoorway.OutwardOf(LandmarkTurn.Side(doorway.Side, turns))));
            }
            return RoomFootprint.Rectangle(new RectInt(origin, size), sockets);
        }

        // How many of the connections have a doorway on the side they leave by.
        private static int DoorsFacing(RoomFootprint footprint, IReadOnlyList<Vector2Int> toward)
        {
            int score = 0;
            var used = new List<DoorSocket>();
            foreach (Vector2Int direction in toward)
                foreach (DoorSocket socket in footprint.Sockets)
                {
                    if (socket.Outward != direction || used.Contains(socket)) continue;
                    used.Add(socket);
                    score++;
                    break;
                }
            return score;
        }

        // For each node, the side each of its connections leaves by: toward the other room's
        // cell, along the axis they are further apart on.
        private static Dictionary<int, List<Vector2Int>> ConnectionDirections(MapGraph graph, Dictionary<int, Vector2Int> cells)
        {
            var directions = new Dictionary<int, List<Vector2Int>>();
            foreach (MapNode node in graph.Nodes) directions[node.Id] = new List<Vector2Int>();
            foreach (MapConnection connection in graph.Connections)
            {
                if (!cells.TryGetValue(connection.A, out Vector2Int a) || !cells.TryGetValue(connection.B, out Vector2Int b)) continue;
                directions[connection.A].Add(Toward(b - a));
                directions[connection.B].Add(Toward(a - b));
            }
            return directions;
        }

        private static Vector2Int Toward(Vector2Int delta) => Mathf.Abs(delta.x) >= Mathf.Abs(delta.y)
            ? new Vector2Int(delta.x >= 0 ? 1 : -1, 0)
            : new Vector2Int(0, delta.y >= 0 ? 1 : -1);

        private static Dictionary<int, int> CountConnections(MapGraph graph)
        {
            var counts = new Dictionary<int, int>();
            foreach (MapConnection connection in graph.Connections)
            {
                counts.TryGetValue(connection.A, out int a);
                counts.TryGetValue(connection.B, out int b);
                counts[connection.A] = a + 1;
                counts[connection.B] = b + 1;
            }
            return counts;
        }
    }
}
