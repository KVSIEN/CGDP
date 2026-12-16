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
            var run = new PlacementRun(graph, nodeSpacing, seed, layout, content, PinnedUniquePlaces(graph));
            // Every room's world first, so neighbouring rooms of an open one can be grouped into
            // areas before any is placed; each is drawn from its own seed layer, as it always was.
            foreach (MapNode node in graph.Nodes)
            {
                FactionDefinition holder = FactionOf(node, content);
                run.Forms[node.Id] = FormOf(node, StyleOf(holder, StrengthOf(holder, node)), seed);
            }
            foreach (LevelArea area in AreaPlanner.Plan(graph, run.Forms, _settings.Areas, seed.Derive("areas"))) layout.AddArea(area);

            foreach (MapNode node in MapDirector.PlacementOrder(graph, run.Direction)) PlaceRoom(run, node);

            // The areas are settled once every room has stood or left: each room learns its own.
            foreach (LevelArea area in layout.Areas)
                foreach (int room in area.Rooms)
                    layout.Rooms[room].JoinArea(area);
        }

        private void PlaceRoom(PlacementRun run, MapNode node)
        {
            RandomStream random = run.Seed.Derive(node.Id).Stream();
            MapSectionDefinition section = run.Content != null && node.HasSection ? run.Content.GetSection(node.Section) : null;
            LevelArea inArea = run.Layout.AreaOf(node.Id);
            RoomFunction function = node.Place as RoomFunction ?? PickFunction(run, node, section, inArea, random);

            FactionDefinition faction = FactionOf(node, run.Content);
            float strength = StrengthOf(faction, node);
            FactionStyle style = StyleOf(faction, strength);
            // Its own seed layer, so a function without layouts rolls exactly as before. The
            // holder's own takes on the place join the choice (RoomFunction.PickLayout).
            RoomLayout roomLayout = function != null
                ? function.PickLayout(run.Seed.Derive(node.Id).Derive("layout").Stream(), faction, style, node.Layout as RoomLayout) : null;
            WorldForm form = run.Forms[node.Id];
            bool outdoors = IsOutdoors(run.Graph, node, function, form, run.Layout, run.Seed, inArea != null);

            // Beside a set piece already placed, an ordinary fight spans one cell rather than
            // come out bigger than it.
            int tileLimit = MapDirector.AreaLimit(run.Graph, node.Id, run.Direction, run.PlacedTiles, run.Neighbours);
            Vector2Int span = function != null ? function.CellsWith(roomLayout) : Vector2Int.one;
            // Streets need room for a few buildings.
            if (outdoors) span = Vector2Int.Max(span, form.OutdoorCells);
            if (TilesOf(BlockArea(new RectInt(Vector2Int.zero, span))) > tileLimit) span = Vector2Int.one;
            RectInt block = RoomCells.ClaimBlock(run.Cells[node.Id], span, run.Claimed.On(node.Deck), random);
            // Held to less than its world's outside needs (beside a set piece, or with its neighbouring
            // cells taken), it stays an interior, where its place has the room to itself, unless pinned outdoors.
            if (outdoors && !PinnedOutdoors(node) && !Holds(block.size, form.OutdoorCells))
                outdoors = false;
            // A site of an area stands out in its world; one that won't (its place has no site
            // there, or it was held too small) leaves the area, and the area's edge moves.
            if (inArea != null && !outdoors) run.Layout.LeaveArea(node.Id);

            FactionDefinition breach = run.Content != null && node.HasBreachFaction ? run.Content.GetFaction(node.BreachFaction) : null;
            var brief = new RoomBrief
            {
                Node = node, Function = function, RoomLayout = roomLayout, Form = form, Outdoors = outdoors,
                Faction = faction, Breach = breach, Style = style, Strength = strength,
                Side = function != null ? function.SideIn(section) : section != null ? section.Side : ShipSide.None,
                Beat = run.Direction.BeatOf(node.Id), Height = HeightOf(run, node, function, form, outdoors),
                DoorCount = run.Graph.Degree(node.Id),
            };
            if (function != null && function.IsUnique) run.UsedUnique.Add(function);

            if (function != null && function.Landmark != null)
            {
                if (TryPlaceLandmark(run, brief, block)) return;
                run.Layout.Warnings.Add($"Landmark '{function.Landmark.name}' doesn't fit {node.Type} #{node.Id} (too big, or fewer doorways than its {brief.DoorCount} connections); generated instead.");
            }
            PlaceGenerated(run, brief, block, tileLimit, random);
        }

        // The place a node holds: the one pinned on it, or one of its category, favouring functions its
        // ship section prefers, and a different one from the neighbours' (the director's RepeatNeighbour).
        private RoomFunction PickFunction(PlacementRun run, MapNode node, MapSectionDefinition section, LevelArea inArea, RandomStream random)
        {
            List<RoomFunction> candidates = FunctionsInCategory(node, run.Layout, run.UsedUnique);
            if (inArea != null) candidates = SitedIn(inArea.Form, candidates);
            HashSet<RoomFunction> beside = NeighbourPlaces(run.Graph, node, run.Layout, run.Neighbours);
            float repeat = _settings.Director != null ? _settings.Director.RepeatNeighbour : 1f;
            return random.PickWeighted(candidates, f => f == null ? 0f : f.WeightIn(section) * (beside.Contains(f) ? repeat : 1f));
        }

        private float HeightOf(PlacementRun run, MapNode node, RoomFunction function, WorldForm form, bool outdoors)
        {
            float height = _settings.WallHeightOf(function);
            if (outdoors) height = Mathf.Max(height, form.OutdoorWallHeight);
            // Under a deck its ceiling keeps below the floor above; one with nothing of that deck over
            // it gets its own height back once every room is in place (DeckClearance.LiftCeilings).
            if (run.Decks.Contains(node.Deck + 1)) height = Mathf.Min(height, _settings.MostHeightUnderADeck);
            return height;
        }

        // A hand-built landmark in the block; false when it doesn't fit.
        private bool TryPlaceLandmark(PlacementRun run, RoomBrief brief, RectInt block)
        {
            LandmarkRoomDefinition landmark = brief.Function.Landmark;
            MapNode node = brief.Node;
            if (!LandmarkPlacement.TryPlace(landmark, BlockArea(block), brief.DoorCount, run.Toward[node.Id], run.Seed.Derive(node.Id).Derive("turn").Stream(),
                                            out RoomFootprint footprint, out int turns))
                return false;

            run.Layout.AddRoom(new LevelRoom(node, footprint, brief.Function, brief.Height, landmark, brief.Faction, brief.Breach, side: brief.Side,
                                             designStrength: brief.Strength, landmarkTurns: turns, beat: brief.Beat));
            run.PlacedTiles[node.Id] = footprint.Count;
            return true;
        }

        // A floor plan drawn for the room inside its block.
        private void PlaceGenerated(PlacementRun run, RoomBrief brief, RectInt block, int tileLimit, RandomStream random)
        {
            RoomFunction function = brief.Function;
            RectInt area = WithinLimit(RoomArea(block, function, brief.RoomLayout, random, brief.Style, _settings.DesignFor(brief.Side), run.Direction.SizeScaleOf(brief.Node.Id)), tileLimit);
            IReadOnlyList<RoomShape> functionShapes = function != null ? function.ShapesWith(brief.RoomLayout) : null;
            IReadOnlyList<RoomShape> shapeList = functionShapes != null && functionShapes.Count > 0 ? functionShapes : _settings.DefaultShapes;
            RoomFootprint footprint = _shapes.Build(shapeList, brief.DoorCount, area, random, brief.Style);
            run.Layout.AddRoom(new LevelRoom(brief.Node, footprint, function, brief.Height, faction: brief.Faction, breachFaction: brief.Breach,
                                             chamfer: function != null ? function.ChamferOr(_settings.RoomChamfer) : _settings.RoomChamfer, side: brief.Side,
                                             designStrength: brief.Strength, roomLayout: brief.RoomLayout, beat: brief.Beat, form: brief.Form, outdoors: brief.Outdoors,
                                             pocket: brief.Outdoors ? PocketOf(brief.Node, brief.Form, run.Seed) : null));
            run.PlacedTiles[brief.Node.Id] = footprint.Count;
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

        // What one placement pass shares between its rooms.
        private sealed class PlacementRun
        {
            public readonly MapGraph Graph;
            public readonly Seed Seed;
            public readonly LevelLayout Layout;
            public readonly MapContentSettings Content;
            public readonly MapDirection Direction;
            public readonly Dictionary<int, Vector2Int> Cells;
            public readonly Dictionary<int, List<Vector2Int>> Toward;
            // Per deck: rooms on different decks may claim the same cells.
            public readonly DeckTileSets Claimed = new();
            public readonly HashSet<RoomFunction> UsedUnique;
            public readonly HashSet<int> Decks = new();
            public readonly Dictionary<int, WorldForm> Forms = new();
            public readonly Dictionary<int, int> PlacedTiles = new();
            public readonly List<int> Neighbours = new();

            public PlacementRun(MapGraph graph, Vector2 nodeSpacing, Seed seed, LevelLayout layout, MapContentSettings content,
                                HashSet<RoomFunction> usedUnique)
            {
                Graph = graph;
                Seed = seed;
                Layout = layout;
                Content = content;
                Direction = layout.Direction;
                UsedUnique = usedUnique;
                Cells = RoomCells.Assign(graph, nodeSpacing);
                Toward = RoomCells.DirectionsOf(graph, Cells);
                foreach (MapNode node in graph.Nodes)
                {
                    Claimed.On(node.Deck).Add(Cells[node.Id]);
                    Decks.Add(node.Deck);
                }
            }
        }

        // What is settled about a room before its footprint is: its place, world, faction and height.
        private sealed class RoomBrief
        {
            public MapNode Node;
            public RoomFunction Function;
            public RoomLayout RoomLayout;
            public WorldForm Form;
            public bool Outdoors;
            public FactionDefinition Faction;
            public FactionDefinition Breach;
            public FactionStyle Style;
            public float Strength;
            public ShipSide Side;
            public RoomBeat Beat;
            public float Height;
            public int DoorCount;
        }
    }
}
