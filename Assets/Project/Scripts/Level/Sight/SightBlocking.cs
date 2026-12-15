using System.Collections.Generic;
using CGD.Algorithms;
using UnityEngine;

namespace CGD.Level
{
    // What stops a person seeing across a room, in one place so every way of reading sight
    // (the runs along rows and columns, a straight line over the floor plan, who sees whom)
    // agrees. Sight is read at an eye height above the floor (standing by default, or
    // crouching), and stopped by whatever stands taller than the line at that point:
    //   - the room's own walls and its pillars, always;
    //   - props as tall as their colliders (PropHeights; a prop of unknown height as tall as the
    //     room), so a standing eye sees over counters, crates and low walls and a crouching one
    //     hides behind them;
    //   - inner walls as tall as they are built (one of no height reaches the ceiling), but for
    //     a window or crawlspace cut through one (WallGaps): a line at its height passes;
    //   - the floor itself: the face of a raised platform, the rim of a sunken floor, and the
    //     solid corner pieces round a mound or a crater and on a platform's cut corners, as high
    //     as the ground they climb to (and a cut corner's half wall on top);
    //   - a half wall along a ledge, RoomElevation.GuardHeight over its higher floor (a railing
    //     is seen through);
    //   - a diagonal wall across a tile, as tall as it is built (one of no height reaches the ceiling),
    //     for a line that crosses it; a line that comes into the tile and leaves it on the same
    //     side of the wall passes through that open half, over the prop standing in it if any;
    //   - an overpass's deck, a slab in the air: seen under from the floor beneath it and over
    //     from above, but it hides the floor under it from someone looking down across it, and
    //     its flights stand as high as the deck.
    // So an eye up on a platform sees over furniture that hides someone below it, and someone
    // crouched on a sunken floor is hidden by its rim.
    //
    // Tiles are asked live, so it follows props as they go down; inner walls and levels never
    // change once the room is built, so they are read once. CanSee walks a straight line
    // between two tiles over those rules: the one place a line of sight is traced.
    internal sealed class SightBlocking
    {
        // Tiles with one of these tags are stood on by nobody: no eye is ever there.
        public const RoomTileTags Tiles = RoomTileTags.Structure | RoomTileTags.Prop;
        // How high above the floor a standing and a crouching person's eyes are. Crouched, the
        // player is a 1 m body (PlayerMovementSettings.CrouchHeight) whose head enemies look for
        // 0.15 m below its top (EnemySenses), so cover that reaches 0.85 m hides them.
        public const float EyeHeight          = 1.6f;
        public const float CrouchingEyeHeight = 0.85f;

        private readonly RoomStructure _structure;
        private readonly float _eye;
        // Inner walls by the tiles either side (lower or left first) and the height they stand to.
        private readonly Dictionary<(Vector2Int, Vector2Int), float> _edges = new();
        // Solid pieces of ground that are lower than a pillar (the corners of mounds and craters,
        // an overpass's flights), and how high their tops stand.
        private readonly Dictionary<Vector2Int, float> _cornerTops = new();
        // The slab over each tile an overpass crosses: its underside and its top.
        private readonly Dictionary<Vector2Int, (float bottom, float top)> _decks = new();
        // The windows and crawlspaces cut through inner walls, by edge.
        private readonly Dictionary<(Vector2Int, Vector2Int), WallGap> _gaps = new();
        // The diagonal walls by tile.
        private readonly Dictionary<Vector2Int, DiagonalWall> _diagonals = new();

        // `eyeHeight`: how high the eyes are above the floor (EyeHeight standing, CrouchingEyeHeight crouched).
        public SightBlocking(RoomStructure structure, float eyeHeight = EyeHeight)
        {
            _structure = structure;
            _eye       = eyeHeight;
            // An edge walled twice stands as tall as the taller of the two.
            foreach (PartitionEdge edge in structure.Partitions)
            {
                var key = Ordered(edge.Tile, edge.Other);
                float height = edge.Height > 0f ? edge.Height : float.PositiveInfinity;
                _edges[key] = _edges.TryGetValue(key, out float before) ? Mathf.Max(before, height) : height;
                if (edge.Gap != WallGap.None) _gaps[key] = edge.Gap;
            }
            // A cut corner's half wall stands across it, so the corner reaches its top.
            foreach (ElevatedArea area in structure.Elevations)
            foreach (GroundCorner corner in area.Corners)
                _cornerTops[corner.Tile] = HighestFloorBeside(corner.Tile)
                                         + (corner.Sheer && area.GuardAcross(corner) == LedgeGuard.HalfWall ? RoomElevation.GuardHeight : 0f);
            foreach (DiagonalWall wall in structure.Diagonals)
            {
                _diagonals[wall.Tile] = wall;
                if (wall.Height > 0f) _cornerTops[wall.Tile] = Level(wall.Tile) + wall.Height;
            }
            foreach (Overpass overpass in structure.Overpasses)
            {
                float top = RoomElevation.HeightOf(overpass.Level);
                foreach (Vector2Int tile in overpass.Deck) _decks[tile] = (top - RoomElevation.DeckThickness, top);
                foreach (StairFlight flight in overpass.Stairs) _cornerTops[flight.Tile] = top;
            }
            foreach (Skybridge bridge in structure.Skybridges)
            {
                float top = RoomElevation.HeightOf(bridge.Level);
                foreach (Vector2Int tile in bridge.Deck) _decks[tile] = (top - RoomElevation.DeckThickness, top);
            }
            foreach (Gallery gallery in structure.Galleries)
            {
                float top = RoomElevation.HeightOf(gallery.Level);
                // An approach's deck is solid to its top, and its landings to theirs; a balcony is seen under.
                foreach (Vector2Int tile in gallery.Deck)
                    if (gallery.Approaches) _cornerTops[tile] = top;
                    else _decks[tile] = (top - RoomElevation.DeckThickness, top);
                foreach (Vector2Int tile in gallery.Landings) _cornerTops[tile] = RoomElevation.HeightOf(gallery.LandingLevel);
                foreach (GalleryFlight flight in gallery.Stairs) _cornerTops[flight.Tile] = RoomElevation.HeightOf(flight.Step + 1);
                // A lift's shaft is seen across over its fence; the cab, wherever it is, is open-sided.
                if (gallery.HasLift) _cornerTops[gallery.LiftTile] = RoomElevation.GuardHeight;
            }
            // A lift on its own (a tower core's) likewise, over the fence round its foot.
            foreach (LiftShaft lift in structure.Lifts)
                _cornerTops[lift.Tile] = RoomElevation.HeightOf(lift.Bottom) + RoomElevation.GuardHeight;
        }

        // Nobody stands here: off the floor plan, or taken by a pillar or a prop.
        public bool IsTaken(Vector2Int tile) => !_structure.Contains(tile) || _structure.Has(tile, Tiles);

        // Sight along the floor stops at this tile: off the floor plan, a pillar, or a prop that
        // reaches the eye. A lower prop takes the tile (IsTaken) but is seen over.
        public bool BlocksTile(Vector2Int tile) =>
            TopOf(tile) - FloorAt(tile) >= _eye || DeckIn(tile, FloorAt(tile) + _eye, FloorAt(tile) + _eye);

        // Sight along the floor stops between two neighbouring tiles: an inner wall that reaches
        // the eye, a change of level at least as big (a crouching eye doesn't see over a ledge),
        // or a half wall on a ledge that does from the floor below it.
        public bool BlocksEdge(Vector2Int a, Vector2Int b)
        {
            if (_structure.IsPartitioned(a, b) && WallHeight(a, b) >= _eye && !SeenThroughGap(a, b, Mathf.Max(FloorAt(a), FloorAt(b)) + _eye)) return true;
            float rise = Mathf.Abs(FloorAt(a) - FloorAt(b));
            if (_structure.GuardOn(a, b) == LedgeGuard.HalfWall) rise += RoomElevation.GuardHeight;
            return rise >= _eye;
        }

        // How high the floor of a tile is, in metres above the doorways' level: halfway up a flight
        // on a tile of stairs.
        public float FloorAt(Vector2Int tile)
        {
            if (_structure.TryGetStairs(tile, out StairFlight stairs))
                return (Level(stairs.Foot) + Level(stairs.Head)) * 0.5f;
            return Level(tile);
        }

        // Whether an eye in the middle of `from` sees an eye in the middle of `to`: the straight
        // line between them, at eye height over each one's floor, passes over everything in
        // between. `from` must be open (nobody stands inside a pillar); `to` may be taken, since
        // the face of a prop is seen like any other floor. Between two open tiles the answer is
        // the same both ways.
        //
        // Walks the tiles the line passes through and checks its height where it crosses from one
        // to the next (the lowest it is over a flat tile is at one of its edges). Where it leaves a
        // tile exactly through a corner, the diagonal step is open if either way round the corner
        // is: a line grazes a pillar's corner but doesn't squeeze between two.
        public bool CanSee(Vector2Int from, Vector2Int to)
        {
            if (IsTaken(from) || !_structure.Contains(to)) return false;

            float startHeight = FloorAt(from) + _eye, rise = FloorAt(to) + _eye - startHeight;
            int nx = Mathf.Abs(to.x - from.x), ny = Mathf.Abs(to.y - from.y);
            int stepX = to.x >= from.x ? 1 : -1, stepY = to.y >= from.y ? 1 : -1;
            Vector2Int tile = from, previous = from;
            // The line's height where it came into the tile it is crossing, and whether through a corner.
            float entered = startHeight;
            bool cornerIn = false;
            int doneX = 0, doneY = 0;
            while (doneX < nx || doneY < ny)
            {
                // Which edge the line crosses first: a vertical one at (doneX + ½) / nx of the way,
                // or a horizontal one at (doneY + ½) / ny. Both at once is a corner.
                long order = (1L + 2 * doneX) * ny - (1L + 2 * doneY) * nx;
                float along = order <= 0 ? (doneX + 0.5f) / nx : (doneY + 0.5f) / ny;
                float height = startHeight + rise * along;
                Vector2Int next;
                bool corner = order == 0;
                if (corner)
                {
                    next = new Vector2Int(tile.x + stepX, tile.y + stepY);
                    if (!CanCutCorner(tile, next, height)) return false;
                    doneX++;
                    doneY++;
                }
                else
                {
                    bool acrossX = order < 0;
                    next = acrossX ? new Vector2Int(tile.x + stepX, tile.y) : new Vector2Int(tile.x, tile.y + stepY);
                    if (acrossX) doneX++; else doneY++;
                    if (EdgeStops(tile, next, height)) return false;
                }
                if (tile != from)
                {
                    if (_diagonals.TryGetValue(tile, out DiagonalWall wall))
                    {
                        if (!PassesDiagonal(wall, previous, next, cornerIn || corner, Mathf.Min(entered, height))) return false;
                    }
                    else if (TopOf(tile) >= height) return false;
                }
                if (DeckIn(tile, entered, height)) return false;
                // A diagonal's tile is judged on the way out, once it is known which half the line took.
                if (next == to ? FloorAt(next) >= height : !_diagonals.ContainsKey(next) && TopOf(next) >= height) return false;
                previous = tile;
                tile = next;
                entered = height;
                cornerIn = corner;
            }
            return !DeckIn(to, entered, startHeight + rise);
        }

        // Whether a line through a diagonal wall's tile, from `previous` to `next` and at least
        // `lowest` high over it, gets past: on one side of the wall (in and out through that
        // half's two sides) over the prop standing in the half; across it over the wall itself.
        // A line through one of the tile's corners is taken to cross the wall.
        private bool PassesDiagonal(DiagonalWall wall, Vector2Int previous, Vector2Int next, bool throughCorner, float lowest)
        {
            Vector2Int inSide = previous - wall.Tile, outSide = next - wall.Tile;
            if (throughCorner || !wall.SameHalf(inSide, outSide)) return TopOf(wall.Tile) < lowest;
            Vector2Int normal = wall.NormalToward(next);
            return FloorAt(wall.Tile) + _structure.HalfPropHeight(wall.Tile, normal) < lowest;
        }

        // Whether the line, between two heights over a tile, passes through a deck above it.
        private bool DeckIn(Vector2Int tile, float a, float b)
        {
            if (!_decks.TryGetValue(tile, out (float bottom, float top) deck)) return false;
            return Mathf.Max(a, b) >= deck.bottom && Mathf.Min(a, b) <= deck.top;
        }

        // How high whatever stands on a tile reaches, in metres above the doorways' level: its
        // floor, the top of a prop or a corner piece on it, or infinitely high for a pillar or
        // anywhere off the floor plan.
        private float TopOf(Vector2Int tile)
        {
            if (!_structure.Contains(tile)) return float.PositiveInfinity;
            if (_structure.Has(tile, RoomTileTags.Structure))
                return _cornerTops.TryGetValue(tile, out float top) ? top : float.PositiveInfinity;

            float floor = FloorAt(tile);
            return _structure.Has(tile, RoomTileTags.Prop) ? floor + _structure.PropHeightAt(tile) : floor;
        }

        // How high an inner wall or a half wall between two tiles reaches above the doorways'
        // level (nothing there: no height at all).
        private float EdgeTop(Vector2Int a, Vector2Int b)
        {
            if (_structure.IsPartitioned(a, b)) return Mathf.Max(FloorAt(a), FloorAt(b)) + WallHeight(a, b);
            if (_structure.GuardOn(a, b) == LedgeGuard.HalfWall) return Mathf.Max(FloorAt(a), FloorAt(b)) + RoomElevation.GuardHeight;
            return float.NegativeInfinity;
        }

        // Whether a line `height` metres above the doorways' level is stopped between two
        // neighbouring tiles: by an inner wall or half wall reaching it, unless it passes through
        // a window or crawlspace cut in that wall.
        private bool EdgeStops(Vector2Int a, Vector2Int b, float height) =>
            EdgeTop(a, b) >= height && !SeenThroughGap(a, b, height);

        // Whether a line at `height` (above the doorways' level) goes through the opening cut in
        // the inner wall between two tiles.
        private bool SeenThroughGap(Vector2Int a, Vector2Int b, float height) =>
            _gaps.TryGetValue(Ordered(a, b), out WallGap gap) && WallGaps.Passes(gap, height - Mathf.Max(FloorAt(a), FloorAt(b)));

        // An inner wall's own height; one the planners never recorded reaches the ceiling.
        private float WallHeight(Vector2Int a, Vector2Int b) =>
            _edges.TryGetValue(Ordered(a, b), out float height) ? height : float.PositiveInfinity;

        private bool CanCutCorner(Vector2Int from, Vector2Int to, float height) =>
            OpenVia(from, new Vector2Int(to.x, from.y), to, height) || OpenVia(from, new Vector2Int(from.x, to.y), to, height);

        private bool OpenVia(Vector2Int from, Vector2Int via, Vector2Int to, float height) =>
            TopOf(via) < height && !DeckIn(via, height, height) && !EdgeStops(from, via, height) && !EdgeStops(via, to, height);

        private float Level(Vector2Int tile) => RoomElevation.HeightOf(_structure.LevelOf(tile));

        private float HighestFloorBeside(Vector2Int tile)
        {
            float highest = Level(tile);
            foreach (Vector2Int side in GridNeighbours.Four)
                if (_structure.Contains(tile + side)) highest = Mathf.Max(highest, Level(tile + side));
            return highest;
        }

        private static (Vector2Int, Vector2Int) Ordered(Vector2Int a, Vector2Int b) =>
            a.x < b.x || a.y < b.y ? (a, b) : (b, a);
    }
}
