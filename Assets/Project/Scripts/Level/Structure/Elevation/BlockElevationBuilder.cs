using System.Collections.Generic;
using CGD.Algorithms;
using UnityEngine;
using CGD.Core;

namespace CGD.Level
{
    // Platforms, islands and sunken floors for ElevationStructureRule, in as many tiers as asked
    // for and as fit: a block of floor a level up (a platform, its back to a wall; an island, floor
    // all round it) or down (a sunken floor, floor all round it), then each further tier a smaller block on the one before, a level
    // further up or down, so a stage can climb in steps or a pit deepen like an amphitheatre.
    // A tier may climb several levels at once (`rise`: a mezzanine a storey up, a deep pit), its
    // flights then long straight ones, a step a level (StairFlight.Rise), its ledges too high to mantle.
    // Every tier is reached by its own flights from the tier below it (the room's floor for the
    // first). An inner tier keeps a flight's length and its landing in from the one below on its
    // open sides (TierInset at one level a tier), and a platform's one tile in from either end. One
    // tier is the plain feature. Each tier is guarded and reached as its role asks (ElevationAccess).
    // A raised block may have its corners cut at 45° (GroundCorner.Sheer): a platform's two front
    // corners, an island's four; the corner tiles turn solid, half up and half down.
    // A platform can also be built at a raisable entrance (RaisableEntrance): centred on it, its
    // back row against the doorway's wall, so the doorway opens onto its top tier; it then takes
    // the route from the doorway and the floor in front of it, which an entrance lifted with it
    // may (RoomStructure.TryAddElevations), its flights keeping off the doorway's own landing.
    internal sealed partial class BlockElevationBuilder
    {
        // Flights of one tier keep at least this many tiles apart, so two don't stand side by side.
        private const int StairSpacing = 3;
        // How far in from the walls a sunken floor's tiles keep: a ring of floor round it, off the room's edge tiles.
        private const int SunkenMargin = 2;
        // A bridge needs this many tiles of sunken floor along its length: two either side of it.
        private const int BridgedLength = 5;
        // Shrinking never takes a side below this: a flight's landing and something beside it.
        private const int SmallestSide = 2;
        // Tiles each tier keeps in from the open sides of the one below it at one level a tier: a
        // flight and its landing. A tier climbing more levels keeps a tile more for each.
        private const int TierInset = 2;
        // The chance a stage backs onto the wall across from the way in; the rest take any wall, so
        // a doorway in that wall doesn't leave the room without one. Either way it is centred on it.
        private const float StageOnAxis = 0.8f;
        // An island takes one of this many spots nearest the room's middle, so it varies from room to room.
        private const int IslandChoices = 3;
        // The chance a stage is climbed by one wide flight up its middle rather than a pair at its ends.
        private const float WideStageStairs = 0.5f;
        // A block's corners are cut only when it is at least this many tiles along its long side
        // and CutShortSide along its short one, so it keeps a flat top worth standing on.
        private const int CutLongSide  = 4;
        private const int CutShortSide = 2;

        private readonly ElevationKind _kind;
        private readonly IntRange _depth;
        private readonly IntRange _length;
        private readonly IntRange _stairs;
        private readonly bool _bridge;
        private readonly ElevationRole _role;
        private readonly LedgeGuard _wall;
        private readonly float _cutChance;

        // `wall`: what a perch's front or a bastion's ledges carry. `cutChance`: the chance a raised
        // block's corners are cut at 45°, drawn only when above 0.
        public BlockElevationBuilder(ElevationKind kind, IntRange depth, IntRange length, IntRange stairs, bool bridge,
                                     ElevationRole role = ElevationRole.SplitLevel, LedgeGuard wall = LedgeGuard.HalfWall, float cutChance = 0f)
        {
            _cutChance = cutChance;
            _kind   = kind;
            _depth  = depth;
            _length = length;
            _stairs = stairs;
            _bridge = bridge;
            _role   = role;
            _wall   = wall;
        }

        private int Direction => IsRaised ? 1 : -1;

        // Levels the block being built climbs a tier (Build), and the tiles an inner tier keeps in for its flights.
        private int _rise = 1;
        private int Inset => TierInset + _rise - 1;

        // Raised floor is climbed onto from the floor round it; a sunken floor is climbed out of.
        private bool IsRaised => _kind == ElevationKind.Platform || _kind == ElevationKind.Island;

        private bool IsStage => _role == ElevationRole.Stage && _kind == ElevationKind.Platform;

        // One area per tier, lowest step first, up to `tiers` of them (fewer where the block is too
        // small for more); null when not even the first fits. `shrink`: tiles taken off the size
        // drawn, off the length first and off the depth half as fast. `open`: the guard on ledges
        // the role leaves open (a split level's or a pit's: None or Railing).
        // `entrance`: a platform's raisable entrance to stand at, its doorway opening onto the top
        // tier, which is then as high as the entrance's rank in the block reaches (null: anywhere).
        // `rise`: levels each tier climbs, each flight a long one of as many steps.
        public List<ElevatedArea> Build(RoomStructure structure, RandomStream random, int tiers, LedgeGuard open, int shrink = 0,
                                        RaisableEntrance? entrance = null, int rise = 1)
        {
            _rise = Mathf.Max(1, rise);
            int depth  = Shrunk(Mathf.Max(1, _depth.Evaluate(random)), shrink / 2);
            int length = Mathf.Max(depth, Shrunk(_length.Evaluate(random), shrink));

            _entrance = _kind == ElevationKind.Platform ? entrance : null;
            List<(Vector2Int tile, int rank)> block = _kind == ElevationKind.Platform
                ? AgainstAWall(structure, random, depth, length, out Vector2Int back)
                : OutInTheRoom(structure, random, depth, length, _bridge && _kind == ElevationKind.SunkenFloor, out back);
            if (block == null) return null;

            HashSet<Vector2Int> cuts = IsRaised && _cutChance > 0f && random.Chance(_cutChance)
                ? CutCorners(structure, block, back)
                : new HashSet<Vector2Int>();
            block.RemoveAll(entry => cuts.Contains(entry.tile));

            // At an entrance no more tiers than reach its tile, so it is on the top one.
            int most = _entrance.HasValue ? RankOf(block, _entrance.Value.Tile) : HighestRank(block);
            for (int count = Mathf.Min(tiers, most); count >= 1; count--)
            {
                List<ElevatedArea> areas = Tiers(structure, random, block, back, count, open, cuts);
                if (areas != null) return areas;
            }
            return null;
        }

        // The entrance the block being built stands at (Build), if any.
        private RaisableEntrance? _entrance;

        private static int RankOf(List<(Vector2Int tile, int rank)> block, Vector2Int tile)
        {
            foreach (var (t, rank) in block)
                if (t == tile) return rank;
            return 0;
        }

        // `count` tiers of the block: a tile is on the highest tier its rank reaches. Each tier's
        // flights stand on the tier below it; a tier left without the flights its role needs sinks
        // the whole try. `cuts`: the block's cut corners, the first tier's, where no flight stands.
        private List<ElevatedArea> Tiers(RoomStructure structure, RandomStream random, List<(Vector2Int tile, int rank)> block,
                                         Vector2Int back, int count, LedgeGuard open, HashSet<Vector2Int> cuts)
        {
            var areas = new List<ElevatedArea>(count);
            HashSet<Vector2Int> below = null;
            for (int tier = 1; tier <= count; tier++)
            {
                var region = new List<Vector2Int>();
                var own = new List<Vector2Int>();
                foreach ((Vector2Int tile, int rank) in block)
                {
                    int top = Mathf.Min(rank, count);
                    if (top >= tier) region.Add(tile);
                    if (top == tier) own.Add(tile);
                }

                List<StairFlight> stairs = ChooseStairs(structure, region, back, below, cuts, random);
                LedgeGuards? guards = ElevationAccess.Fit(_role, ElevationAccess.Guards(_role, structure, own, open, _wall), stairs.Count);
                if (guards == null) return null;
                areas.Add(new ElevatedArea(_kind, Direction * tier * _rise, own, stairs, guards.Value, tier == 1 ? Sheer(cuts, region) : null));
                below = new HashSet<Vector2Int>(own);
            }
            return areas;
        }

        // The block's corner tiles to cut: those of its first tier with the block on two sides at
        // right angles, but not a platform's back corners (against the wall) nor one in front of a
        // doorway (RoomStructure keeps those free). None when the block is too small to cut.
        private static HashSet<Vector2Int> CutCorners(RoomStructure structure, List<(Vector2Int tile, int rank)> block, Vector2Int back)
        {
            var cuts = new HashSet<Vector2Int>();
            var tiles = new HashSet<Vector2Int>();
            var min = new Vector2Int(int.MaxValue, int.MaxValue);
            var max = new Vector2Int(int.MinValue, int.MinValue);
            foreach ((Vector2Int tile, _) in block)
            {
                tiles.Add(tile);
                min = Vector2Int.Min(min, tile);
                max = Vector2Int.Max(max, tile);
            }
            Vector2Int size = max - min + Vector2Int.one;
            if (Mathf.Max(size.x, size.y) < CutLongSide || Mathf.Min(size.x, size.y) < CutShortSide) return cuts;

            foreach ((Vector2Int tile, int rank) in block)
            {
                if (rank != 1 || structure.Has(tile, RoomTileTags.NearDoor)) continue;
                Vector2Int outward = Vector2Int.zero;
                int open = 0;
                bool againstTheWall = false;
                foreach (Vector2Int side in GridNeighbours.Four)
                    if (!tiles.Contains(tile + side))
                    {
                        againstTheWall |= side == back;
                        outward += side;
                        open++;
                    }
                // Two open sides at right angles sum to a diagonal.
                if (open == 2 && !againstTheWall && outward.x != 0 && outward.y != 0) cuts.Add(tile);
            }
            // Two corners side by side (a block two tiles across) would leave each other nothing to rise onto.
            cuts.RemoveWhere(tile =>
            {
                foreach (Vector2Int side in GridNeighbours.Four)
                    if (cuts.Contains(tile + side)) return true;
                return false;
            });
            return cuts;
        }

        // The cut corners as sheer corner pieces, each rising toward the block across its inner
        // corner (the two sides it has the block on). `region`: the first tier and every tier above it.
        private static List<GroundCorner> Sheer(HashSet<Vector2Int> cuts, List<Vector2Int> region)
        {
            if (cuts.Count == 0) return null;
            var inside = new HashSet<Vector2Int>(region);
            var corners = new List<GroundCorner>(cuts.Count);
            foreach (Vector2Int tile in cuts)
            {
                Vector2Int up = Vector2Int.zero;
                foreach (Vector2Int side in GridNeighbours.Four)
                    if (inside.Contains(tile + side)) up += side;
                corners.Add(new GroundCorner(tile, up, sheer: true));
            }
            return corners;
        }

        // The side of the room across from its way in: the one facing away from the arrival most.
        private static Vector2Int FarSide(RoomStructure structure)
        {
            Vector2 away = structure.Footprint.Anchor - ((Vector2)structure.Arrival.Value + Vector2.one * 0.5f);
            Vector2Int far = GridNeighbours.Four[0];
            float best = float.NegativeInfinity;
            foreach (Vector2Int side in GridNeighbours.Four)
            {
                float facing = Vector2.Dot(side, away);
                if (facing > best)
                {
                    best = facing;
                    far = side;
                }
            }
            return far;
        }

        // Of the tiles along a wall, the one a block `length` long running `along` from it starts at
        // to stand centred on `middle`. Ties go to the first found, so the choice is seeded.
        private static Vector2Int Centred(List<Vector2Int> starts, Vector2 middle, Vector2Int along, int length)
        {
            Vector2Int best = starts[0];
            float nearest = float.PositiveInfinity;
            foreach (Vector2Int start in starts)
            {
                Vector2 blockMiddle = start + (Vector2)along * ((length - 1) * 0.5f) + Vector2.one * 0.5f;
                float off = Mathf.Abs(Vector2.Dot(blockMiddle - middle, along));
                if (off < nearest)
                {
                    nearest = off;
                    best = start;
                }
            }
            return best;
        }

        private static int Shrunk(int side, int by) => Mathf.Max(Mathf.Min(side, SmallestSide), side - by);

        private static int HighestRank(List<(Vector2Int tile, int rank)> block)
        {
            int highest = 0;
            foreach (var (_, rank) in block) highest = Mathf.Max(highest, rank);
            return highest;
        }

    }
}
